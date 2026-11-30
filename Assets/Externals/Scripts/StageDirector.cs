using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishingPrototype
{
    public sealed class StageDirector : MonoBehaviour
    {
        [Header("씬 연결")]
        public PlayerController player;
        public FishingRodController rod;
        public Transform mapEntry, mapExit;
        public BridgeCourse bridgeCourse;
        int nextSection;
        public string nextScene = "Road_02";
        [Header("출현 프리팹")]
        public HookableBody poisonEnemyPrefab, shurikenEnemyPrefab;
        public GameObject warningPrefab;
        [Header("연속 출현 (임시값)")]
        [Min(1)] public int maxLivingEnemies = 4;
        [Min(0.1f)] public float warningTime = 1.2f, spawnInterval = 2f;
        [Min(3f)] public float spawnAheadDistance = 14f;
        [Min(1f)] public float minimumSpawnDistance = 3f;
        [Min(5f)] public float cleanupBehindDistance = 20f;
        int shurikenSpawnEvery = 2;
        public Vector2 warningOffset = new Vector2(0, -0.85f);
        public float heavySpawnOffset = 0.2f;
        public bool IsTransitioning { get; private set; }
        public int MapNumber => mapNumber;
        static int mapNumber = 1;
        static float incomingHealth = -1;
        readonly List<HookableBody> enemies = new List<HookableBody>();
        GameObject spawnWarning;
        int spawnedCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() { mapNumber = 1; incomingHealth = -1; }

        void Start()
        {
            if (!player || !rod || !mapEntry || !mapExit || mapExit.position.x <= mapEntry.position.x
                || !poisonEnemyPrefab || !shurikenEnemyPrefab || !warningPrefab
                || !Application.CanStreamedLevelBeLoaded(nextScene))
                throw new System.InvalidOperationException("맵 입구·출구·출현 프리팹과 빌드 목록의 다음 씬을 확인하세요.");
            player.transform.position = mapEntry.position;
            player.Body.position = mapEntry.position;
            player.Body.linearVelocity = Vector2.zero;
            var health = player.GetComponent<PlayerHealth>();
            health.SetCheckpoint(mapEntry.position);
            if (incomingHealth >= 0) { health.RestoreHealth(incomingHealth); incomingHealth = -1; }
            var camera = Camera.main;
            if (camera && camera.TryGetComponent<SmoothCameraFollow>(out var follow))
                camera.transform.position = new Vector3(player.transform.position.x + follow.offset.x, follow.offset.y, follow.offset.z);
            if (player.statDefinition) player.statDefinition.Changed += ApplySpawnBalance;
            ApplySpawnBalance();
            if (!bridgeCourse) StartCoroutine(SpawnContinuously());
        }

        void ApplySpawnBalance()
        {
            if (!player.statDefinition || !player.statDefinition.Values.extendedBalance) return;
            var v = player.statDefinition.Values;
            shurikenSpawnEvery = v.shurikenSpawnEvery;
            maxLivingEnemies = (int)v.maxLivingEnemies;
            warningTime = v.warningTime;
            spawnInterval = v.spawnInterval;
            spawnAheadDistance = v.spawnAheadDistance;
            minimumSpawnDistance = v.minimumSpawnDistance;
            cleanupBehindDistance = v.cleanupBehindDistance;
        }
        void OnDestroy()
        {
            if (player && player.statDefinition) player.statDefinition.Changed -= ApplySpawnBalance;
        }

        void Update()
        {
            if (IsTransitioning || !player.Body.simulated) return;
            if (bridgeCourse)
            {
                while (nextSection < bridgeCourse.sections.Length &&
                       player.Body.position.x >= bridgeCourse.sections[nextSection].entry.position.x)
                {
                    var section = bridgeCourse.sections[nextSection++];
                    foreach (var point in section.poisonPoints) SpawnEnemy(poisonEnemyPrefab, point.position);
                    foreach (var point in section.shurikenPoints) SpawnEnemy(shurikenEnemyPrefab, point.position);
                }
            }
            CleanupEnemies();
            if (player.transform.position.x >= mapExit.position.x) GoToNextMap();
        }

        void GoToNextMap()
        {
            if (IsTransitioning || !player.Body.simulated) return;
            IsTransitioning = true;
            StopAllCoroutines();
            if (spawnWarning) Destroy(spawnWarning);
            rod.CarryInventoryToNextMap();
            rod.Interrupt();
            incomingHealth = player.GetComponent<PlayerHealth>().Health;
            mapNumber++;
            player.ControlsLocked = true;
            SceneManager.LoadSceneAsync(nextScene, LoadSceneMode.Single);
        }

        public void ResetEncounter()
        {
            if (IsTransitioning) return;
            StopAllCoroutines();
            if (spawnWarning) Destroy(spawnWarning);
            foreach (var enemy in enemies) if (enemy) Destroy(enemy.gameObject);
            enemies.Clear();
            foreach (var cloud in FindObjectsByType<PoisonCloud>(FindObjectsSortMode.None)) Destroy(cloud.gameObject);
            foreach (var star in FindObjectsByType<Shuriken>(FindObjectsSortMode.None)) Destroy(star.gameObject);
            nextSection = 0;
            spawnedCount = 0;
            if (!bridgeCourse) StartCoroutine(SpawnContinuously());
        }

        IEnumerator SpawnContinuously()
        {
            yield return new WaitForSeconds(spawnInterval);
            while (!IsTransitioning)
            {
                Vector2 point = ChooseSpawnPoint();
                if (!player.Body.simulated || LivingCount() >= Mathf.Max(1, maxLivingEnemies) || !CanSpawnAt(point))
                { yield return new WaitForSeconds(.25f); continue; }
                spawnWarning = Instantiate(warningPrefab, point + warningOffset, Quaternion.identity);
                yield return new WaitForSeconds(warningTime);
                if (spawnWarning) Destroy(spawnWarning);
                spawnWarning = null;
                // 예고 중 플레이어가 출현 지점을 지나거나 접근하면 새 위치에서 다시 예고한다.
                if (!player.Body.simulated || !CanSpawnAt(point)) continue;
                spawnedCount++;
                bool heavy = shurikenSpawnEvery > 0 && spawnedCount % shurikenSpawnEvery == 0;
                SpawnEnemy(heavy ? shurikenEnemyPrefab : poisonEnemyPrefab,
                    point + Vector2.up * (heavy ? heavySpawnOffset : 0));
                yield return new WaitForSeconds(spawnInterval);
            }
        }

        void SpawnEnemy(HookableBody prefab, Vector2 point)
        {
            var enemy = Instantiate(prefab, point, Quaternion.identity);
            enemy.respawnOnDeath = false;
            enemy.GetComponent<TangEnemyAI>().player = player;
            enemies.Add(enemy);
            foreach (var star in FindObjectsByType<Shuriken>(FindObjectsSortMode.None)) star.ConfigureEnemy(enemy.GetComponent<Collider2D>());
        }

        Vector2 ChooseSpawnPoint() => new Vector2(
            Mathf.Min(player.transform.position.x + Mathf.Max(spawnAheadDistance, minimumSpawnDistance), mapExit.position.x - 2f), mapEntry.position.y);
        bool CanSpawnAt(Vector2 point) => point.x - player.transform.position.x >= minimumSpawnDistance;
        int LivingCount()
        {
            int count = 0;
            foreach (var enemy in enemies) if (enemy && enemy.Health > 0 && enemy.Body.simulated) count++;
            return count;
        }
        void CleanupEnemies()
        {
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                var enemy = enemies[i];
                if (!enemy) { enemies.RemoveAt(i); continue; }
                if (!enemy.IsHooked && (enemy.transform.position.y < -12f
                    || (!enemy.IsThrown && enemy.transform.position.x < player.transform.position.x - cleanupBehindDistance)))
                { Destroy(enemy.gameObject); enemies.RemoveAt(i); }
            }
        }
    }
}
