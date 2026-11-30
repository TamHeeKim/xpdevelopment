using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FishingPrototype.Integration;
using UnityEditor;
using UnityEngine;

namespace FishingPrototype.Editor
{
    /// <summary>Editor-only spreadsheet to persistent SO import and Play mode polling.</summary>
    [InitializeOnLoad]
    public static class CombatSheetConnection
    {
        public const string assetFolder = "Assets/Externals/Data/Stats";
        private const double refreshSeconds = 5;
        private static bool downloading;
        private static bool connected;
        internal static bool pausePolling;
        internal static bool IsRefreshing => downloading;
        internal static int SuccessfulRefreshCount { get; private set; }
        private static double nextRefresh;
        private static CancellationTokenSource cancellation = new CancellationTokenSource();

        static CombatSheetConnection()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayState;
            AssemblyReloadEvents.beforeAssemblyReload += () => cancellation.Cancel();
        }

        private static void OnPlayState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                connected = false;
                SuccessfulRefreshCount = 0;
                nextRefresh = 0;
            }
            if (state == PlayModeStateChange.ExitingPlayMode)
            {
                cancellation.Cancel();
                cancellation = new CancellationTokenSource();
            }
        }

        private static void Tick()
        {
            if (pausePolling || (Application.isBatchMode && !EditorApplication.isPlaying) || EditorApplication.isPlayingOrWillChangePlaymode != EditorApplication.isPlaying || EditorApplication.isCompiling || downloading
                || EditorApplication.timeSinceStartup < nextRefresh) return;
            Download();
        }

        [MenuItem("낚싯대 전투/데이터 테이블/원본 시트 열기")]
        public static void OpenSheet() => Application.OpenURL(
            "https://docs.google.com/spreadsheets/d/" + CombatSheetData.spreadsheetId + "/edit");

        [MenuItem("낚싯대 전투/데이터 테이블/시트에서 SO 가져오기")]
        public static async void Download()
        {
            if (downloading) return;
            downloading = true;
            CancellationToken token = cancellation.Token;
            if (!connected) Debug.Log("[전투 시트] 원본 연결 중. 에디터에서 약 5초마다 확인합니다.");
            try
            {
                using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) })
                {
                    string nonce = "&refresh=" + DateTime.UtcNow.Ticks;
                    async Task<string> Fetch(int gid)
                    {
                        using var response = await client.GetAsync(CombatSheetData.ExportUrl(gid) + nonce, token);
                        response.EnsureSuccessStatusCode();
                        return await response.Content.ReadAsStringAsync();
                    }
                    var tables = await Task.WhenAll(Fetch(8201), Fetch(8202), Fetch(8203), Fetch(8220));
                    token.ThrowIfCancellationRequested();
                    string playerCsv = tables[0], enemyCsv = tables[1];
                    int changed = ImportCsv(playerCsv, enemyCsv, tables[2], tables[3]);
                    if (!connected && changed == 0)
                    {
                        CombatSheetData.LogStats("Player", CombatSheetData.Parse(playerCsv, CombatSheetData.playerHeader));
                        CombatSheetData.LogStats("Enemy", CombatSheetData.Parse(enemyCsv, CombatSheetData.enemyHeader));
                    }
                    if (!connected || changed > 0)
                        Debug.Log($"[전투 시트] 연결 완료. 스탯 SO {changed}개 갱신.");
                    connected = true;
                    SuccessfulRefreshCount++;
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception exception)
            {
                connected = false;
                Debug.LogWarning("[전투 시트] 갱신 실패. 마지막 정상값 유지 후 재시도합니다. " + exception.Message);
            }
            finally
            {
                downloading = false;
                nextRefresh = EditorApplication.timeSinceStartup + refreshSeconds;
            }
        }

        public static int ImportCsv(string playerCsv, string enemyCsv, string starCsv = null, string gasCsv = null)
        {
            var players = CombatSheetData.Parse(playerCsv, CombatSheetData.playerHeader);
            var enemies = CombatSheetData.Parse(enemyCsv, CombatSheetData.enemyHeader);
            void Merge(string id, string csv, string header)
            {
                if (csv == null) return;
                var rows = CombatSheetData.Parse(csv, header);
                var enemy = enemies.Find(row => row["enemyId"] == id);
                if (rows.Count != 1 || enemy == null) throw new FormatException("공격 탭 또는 대상 적 ID 확인: " + id);
                foreach (var pair in rows[0])
                    if (!string.IsNullOrWhiteSpace(pair.Value)) enemy[pair.Key] = pair.Value;
            }
            Merge("ENEMY_CH01_DANGGA_001", gasCsv, "damagePerTick");
            Merge("ENEMY_CH01_DANGGA_002", starCsv, "attackDamage");
            // Validate both complete tables before changing any SO.
            var playerValues = players.ConvertAll(row => CombatStatValues.Parse(row, false));
            var enemyValues = enemies.ConvertAll(row => CombatStatValues.Parse(row, true));
            int changed = ImportRows(playerValues, false) + ImportRows(enemyValues, true);
            return changed;
        }

        private static int ImportRows(List<CombatStatValues> rows, bool enemy)
        {
            string folder = assetFolder + (enemy ? "/Enemy" : "/Player");
            EnsureFolder(folder);
            int changed = 0;
            foreach (var row in rows)
            {
                string path = folder + "/Data_" + Uri.EscapeDataString(row.actorId) + ".asset";
                var asset = AssetDatabase.LoadAssetAtPath<CombatStatDefinition>(path);
                bool created = !asset;
                if (created) asset = ScriptableObject.CreateInstance<CombatStatDefinition>();
                if (!asset.Apply(row, enemy)) continue;
                if (created) AssetDatabase.CreateAsset(asset, path);
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
                changed++;
                Debug.Log($"[Sheet Stats] SO={asset.name}, id={row.actorId}, hp={row.hp}, attack={row.attack}, defense={row.defense}, moveSpeed={row.moveSpeed}, chapter={row.chapter}, faction={row.faction}, name={row.sourceName}", asset);
            }
            return changed;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int split = path.LastIndexOf('/');
            string parent = path.Substring(0, split);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(split + 1));
        }
    }
}
