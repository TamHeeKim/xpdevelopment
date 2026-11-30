using System;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using FishingPrototype.Integration;
using UnityEditor;
using UnityEngine;

namespace FishingPrototype.Editor
{
    [InitializeOnLoad]
    public static class FishingSheetConnection
    {
        public const string workbook = "https://docs.google.com/spreadsheets/d/1rO5iXG1XNS2CY8Js2cXDj8HNosyBWsU3dRWBumo3cZU";
        const string path = "Assets/Externals/Resources/Data_FishingBalance.asset";
        static bool busy;
        static double nextRefresh;
        static FishingSheetConnection()
        {
            if (!Application.isBatchMode) EditorApplication.delayCall += Refresh;
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if ((!Application.isBatchMode || EditorApplication.isPlaying) && EditorApplication.isPlayingOrWillChangePlaymode == EditorApplication.isPlaying && !EditorApplication.isCompiling && !busy &&
                EditorApplication.timeSinceStartup >= nextRefresh) Refresh();
        }
        [MenuItem("XP/낚시/원본 시트 열기")]
        static void Open() => Application.OpenURL(workbook + "/edit");

        [MenuItem("XP/낚시/물고기·미끼 시트 가져오기")]
        public static async void Refresh()
        {
            if (busy) return;
            busy = true;
            try { await Download(); }
            catch (Exception e) { Debug.LogWarning("낚시 시트 갱신 실패. 기존 데이터를 유지합니다. " + e.Message); }
            finally { nextRefresh = EditorApplication.timeSinceStartup + 5; busy = false; }
        }
        public static async Task Download()
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            string Url(string tab) => workbook + "/gviz/tq?tqx=out:csv&headers=1&sheet=" + Uri.EscapeDataString(tab) + "&refresh=" + DateTime.UtcNow.Ticks;
            var csv = await Task.WhenAll(http.GetStringAsync(Url("물고기")), http.GetStringAsync(Url("미끼")));
            Import(csv[0], csv[1]);
        }

        static float Number(string cell)
        {
            float value = float.Parse(cell, NumberStyles.Float, CultureInfo.InvariantCulture);
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0) throw new FormatException("잘못된 수치 " + cell);
            return value;
        }
        static int PositiveInt(string cell)
        {
            int value = int.Parse(cell, NumberStyles.Integer | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            if (value < 1) throw new FormatException("양의 정수가 필요합니다.");
            return value;
        }
        static float Radius(string cell)
        {
            if (cell == "-") return 0;
            const string prefix = "일반 적 가로 폭";
            if (!cell.StartsWith(prefix, StringComparison.Ordinal)) return Number(cell);
            var enemy = CombatSceneBuilder.Prefab("PoisonEnemy");
            var shape = enemy.GetComponent<BoxCollider2D>();
            string factor = cell.Substring(prefix.Length).TrimStart(' ', '×');
            return Number(factor) * shape.size.x * Mathf.Abs(enemy.transform.lossyScale.x);
        }
        public static void Import(string fishCsv, string baitCsv)
        {
            var rows = CombatSheetData.Parse(fishCsv, "ID");
            var bait = CombatSheetData.Parse(baitCsv, "ID").Single();
            if (bait["ID"] != "B001") throw new FormatException("기본 미끼 B001을 확인하세요.");
            int cost = PositiveInt(bait["소모 수량"]);
            var fish = rows.Select(r =>
            {
                float Optional(string key) => r[key] == "-" ? 0 : Number(r[key]);
                string chance = r["기본 미끼 출현 확률"].Trim();
                return new FishData {
                    id = r["ID"], damage = Number(r["공격력 배율"]), durability = PositiveInt(r["최대 내구도"]),
                    weight = chance.EndsWith("%") ? Number(chance.TrimEnd('%')) / 100f : Number(chance),
                    rootTime = Optional("효과 지속 시간(초)"), blastDamage = Optional("폭발 피해 배율"),
                    blastRadius = Radius(r["폭발 반경"]), maxScale = Optional("최대 크기 배율")
                };
            }).OrderBy(f => f.id, StringComparer.Ordinal).ToArray();
            if (!fish.Select(f => f.id).SequenceEqual(new[] {"F001","F002","F003"}) || Mathf.Abs(fish.Sum(f => f.weight) - 1) > .0001f)
                throw new FormatException("버티컬 어종 ID 또는 출현 확률 합계를 확인하세요.");
            var asset = AssetDatabase.LoadAssetAtPath<FishingBalance>(path);
            var values = JsonUtility.FromJson<FishingData>(JsonUtility.ToJson(asset.values));
            values.fish = fish;
            values.baitConsumption = cost;
            float Rule(string key, float current) =>
                bait.TryGetValue(key, out var cell) && !string.IsNullOrWhiteSpace(cell) ? Number(cell) : current;
            values.fishingWaitTimeMin = Rule(nameof(values.fishingWaitTimeMin), values.fishingWaitTimeMin);
            values.fishingWaitTimeMax = Rule(nameof(values.fishingWaitTimeMax), values.fishingWaitTimeMax);
            values.biteInputTime = Rule(nameof(values.biteInputTime), values.biteInputTime);
            values.fishingCastTime = Rule(nameof(values.fishingCastTime), values.fishingCastTime);
            values.fishingReturnTime = Rule(nameof(values.fishingReturnTime), values.fishingReturnTime);
            values.fishingMoveSpeedMultiplier = Rule(nameof(values.fishingMoveSpeedMultiplier), values.fishingMoveSpeedMultiplier);
            values.fishingMoveRange = Rule(nameof(values.fishingMoveRange), values.fishingMoveRange);
            if (bait.TryGetValue("startCount", out var startCount) && !string.IsNullOrWhiteSpace(startCount))
                values.baits.Single(b => b.id == "B001").startCount = int.Parse(startCount, NumberStyles.Integer | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            values.Validate();
            if (JsonUtility.ToJson(values) == JsonUtility.ToJson(asset.values)) return;
            asset.values = values;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            if (Application.isPlaying)
                foreach (var rod in UnityEngine.Object.FindObjectsByType<FishingRodController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    rod.ApplyFishingBalance(values);
        }
    }
}
