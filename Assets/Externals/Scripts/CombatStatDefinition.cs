using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FishingPrototype.Integration
{
    [Serializable]
    public struct CombatStatValues
    {
        [Header("공통 수치")]
        public string actorId;
        public float hp, attack, defense, moveSpeed;
        public float attackWidth, catchRange;
        [HideInInspector] public bool revisedCombat;
        [Header("플레이어 기본 채찍")]
        public float minAttackRange, maxAttackRange, minAttackTime, maxAttackTime;
        [Header("플레이어 포획과 기술")]
        public float catchInputTimeout, holdDistance, holdHeight, slamRange, throwAngle, throwRange;
        [Header("이동과 피격")]
        public float jumpPower, invulnTime, hitLock, hitStunTime;
        [Header("적 행동")]
        public float detectionRange, attackRange, attackWindupTime, attackRecoveryTime, sprayDuration, gasRange;
        public float minKeepDistance, maxKeepDistance;
        [HideInInspector] public bool extendedBalance;
        [Tooltip("접촉 중 중독 시간을 갱신합니다.")] public bool refreshDurationOnContact;
        [Tooltip("줄 전개 속도 (거리/초)")] public float lineSpeed;
        [Tooltip("보정 없는 일반 투척 속도 (거리/초)")] public float throwSpeed;
        [Tooltip("내려찍기 시작부터 착지까지 (초)")] public float slamDuration;
        [Tooltip("연결된 대상을 당기는 속도 (거리/초)")] public float pullSpeed;
        [Tooltip("채찍 판정 전 준비 시간 (초)")] public float attackWindup;
        [Tooltip("투척 후 다시 행동하기까지 (초)")] public float throwRecoveryTime;
        [Tooltip("던져진 적 자신이 충돌할 때 받는 피해")] public float thrownSelfDamage;
        [Tooltip("던진 대상에 맞은 적이 받는 피해")] public float thrownHitDamage;
        [Tooltip("보정 투척의 추가 정점 높이 (거리)")] public float throwArcHeight;
        [Tooltip("내려찍힌 포획 대상 피해 / 플레이어 공격력")] public float slamSelfMultiplier;
        [Tooltip("내려찍기에 맞은 다른 적 피해 / 플레이어 공격력")] public float slamHitMultiplier;
        [Tooltip("동시 생존 적 상한 (마리, 정수)")] public float maxLivingEnemies;
        [Tooltip("출현 예고 시간 (초)")] public float warningTime;
        [Tooltip("적 출현 시도 간격 (초)")] public float spawnInterval;
        [Tooltip("플레이어 앞 출현 거리")] public float spawnAheadDistance;
        [Tooltip("플레이어와 출현 지점 사이 최소 거리")] public float minimumSpawnDistance;
        [Tooltip("플레이어 뒤에서 적을 정리하는 거리")] public float cleanupBehindDistance;
        [Tooltip("적 사이 간격을 조절하는 거리")] public float separationDistance;
        [Tooltip("서로 떨어지는 속도 (거리/초)")] public float separationSpeed;
        [Tooltip("되던진 수리검 속도 / 원래 비행 속도")] public float returnSpeedMultiplier;
        [Tooltip("되던진 수리검 피해 / 원래 피해")] public float returnDamageMultiplier;
        [Tooltip("수리검 명중 피해")] public float attackDamage;
        [Tooltip("수리검 비행 속도")] public float flySpeed;
        [Tooltip("중독 1회 피해")] public float damagePerTick;
        [Tooltip("중독 피해 주기 (초)")] public float damageTickInterval;
        [Tooltip("마지막 접촉 후 중독 지속 시간 (초)")] public float poisonDuration;
        [Tooltip("중독 시 이동속도 감소 비율")] public float moveSpeedReduction;
        [Tooltip("사망 동작이 끝난 뒤 체크포인트 복귀까지 기다리는 시간 (초)")] public float reviveTime;
        [Tooltip("수리검 명중 시 가로 방향 충격량")] public float knockbackX;
        [Tooltip("수리검 명중 시 위 방향 충격량")] public float knockbackY;
        [Tooltip("몇 번째 출현마다 수리검병을 배치할지 지정합니다. 0이면 독가스병만 출현합니다.")] public int shurikenSpawnEvery;
        public int chapter;
        public string faction, sourceName;

        public static CombatStatValues Parse(Dictionary<string, string> row, bool enemy)
        {
            var result = new CombatStatValues
            {
                actorId = row[enemy ? "enemyId" : "playerId"],
                hp = Number(row, "hp"), attack = Number(row, "attack"),
                defense = Number(row, "defense"), moveSpeed = Number(row, "moveSpeed"),
                attackWidth = row.ContainsKey("attackWidth") ? Number(row, "attackWidth") : 0f,
                catchRange = row.ContainsKey("catchRange") ? Number(row, "catchRange") : 0f,
                reviveTime = Optional(row, "reviveTime", 0.8f),
                knockbackX = Optional(row, "knockbackX", 3f), knockbackY = Optional(row, "knockbackY", 1f),
                shurikenSpawnEvery = OptionalInt(row, "shurikenSpawnEvery", 2),
                extendedBalance = true,
                refreshDurationOnContact = !row.TryGetValue("refreshDurationOnContact", out string refresh) || bool.Parse(refresh),
                lineSpeed = Optional(row, "lineSpeed", 24f),
                throwSpeed = Optional(row, "throwSpeed", 12f),
                slamDuration = Optional(row, "slamDuration", 0.4f),
                pullSpeed = Optional(row, "pullSpeed", 12f),
                attackWindup = Optional(row, "attackWindup", 0.1f),
                throwRecoveryTime = Optional(row, "throwRecoveryTime", 0.2f),
                thrownSelfDamage = Optional(row, "thrownSelfDamage", 12f),
                thrownHitDamage = Optional(row, "thrownHitDamage", 11f),
                throwArcHeight = Optional(row, "throwArcHeight", 0.7f),
                slamSelfMultiplier = Optional(row, "slamSelfMultiplier", 1.2f),
                slamHitMultiplier = Optional(row, "slamHitMultiplier", 1.1f),
                maxLivingEnemies = Optional(row, "maxLivingEnemies", 4f),
                warningTime = Optional(row, "warningTime", 1.2f),
                spawnInterval = Optional(row, "spawnInterval", 2f),
                spawnAheadDistance = Optional(row, "spawnAheadDistance", 14f),
                minimumSpawnDistance = Optional(row, "minimumSpawnDistance", 3f),
                cleanupBehindDistance = Optional(row, "cleanupBehindDistance", 20f),
                separationDistance = Optional(row, "separationDistance", 1.2f),
                separationSpeed = Optional(row, "separationSpeed", 1.5f),
                returnSpeedMultiplier = Optional(row, "returnSpeedMultiplier", 2f),
                returnDamageMultiplier = Optional(row, "returnDamageMultiplier", 1.5f),
                attackDamage = Optional(row, "attackDamage", 20f),
                flySpeed = Optional(row, "flySpeed", 10f),
                damagePerTick = Optional(row, "damagePerTick", 3f),
                damageTickInterval = Optional(row, "damageTickInterval", 0.5f),
                poisonDuration = Optional(row, "poisonDuration", 2f),
                moveSpeedReduction = Optional(row, "moveSpeedReduction", 0.4f),
                revisedCombat = true,
                minAttackRange = Optional(row, "minAttackRange", 2f), maxAttackRange = Optional(row, "maxAttackRange", 10f),
                minAttackTime = Optional(row, "minAttackTime", 0.35f), maxAttackTime = Optional(row, "maxAttackTime", 0.8f),
                catchInputTimeout = Optional(row, "catchInputTimeout", 2f),
                holdDistance = Optional(row, "holdDistance", 2.5f), holdHeight = Optional(row, "holdHeight", 1f),
                slamRange = Optional(row, "slamRange", 4f), throwAngle = Optional(row, "throwAngle", 60f), throwRange = Optional(row, "throwRange", 10f),
                jumpPower = Optional(row, "jumpPower", 10.5f), invulnTime = Optional(row, "invulnTime", 0.5f), hitLock = Optional(row, "hitLock", 0.15f),
                hitStunTime = Optional(row, "hitStunTime", 0.18f), detectionRange = Optional(row, "detectionRange", 12f),
                attackRange = Optional(row, "attackRange", 4f), attackWindupTime = Optional(row, "attackWindupTime", 0.6f),
                attackRecoveryTime = Optional(row, "attackRecoveryTime", 1.5f), sprayDuration = Optional(row, "sprayDuration", 2f), gasRange = Optional(row, "gasRange", 4f),
                minKeepDistance = Optional(row, "minKeepDistance", 3f), maxKeepDistance = Optional(row, "maxKeepDistance", 5f),
                faction = enemy ? row["faction"] : "", sourceName = enemy ? row["name"] : ""
            };
            if (result.maxLivingEnemies < 1 || result.maxLivingEnemies != Mathf.Floor(result.maxLivingEnemies)
                || result.spawnInterval <= 0 || result.slamDuration <= 0 || result.damageTickInterval <= 0
                || result.flySpeed <= 0 || result.pullSpeed <= 0 || result.lineSpeed <= 0 || result.moveSpeedReduction > 1)
                throw new FormatException("출현 수, 속도, 지속 시간 또는 감속 비율을 확인하세요: " + result.actorId);
            if (result.hp <= 0) throw new FormatException("hp must be positive: " + result.actorId);
            if (enemy && (!int.TryParse(row["chapter"], NumberStyles.Integer | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out result.chapter) || result.chapter < 0))
                throw new FormatException("Invalid chapter: " + result.actorId);
            if (result.maxAttackRange <= result.minAttackRange || result.minAttackTime <= 0 || result.maxAttackTime < result.minAttackTime
                || result.maxKeepDistance < result.minKeepDistance || result.throwAngle > 360)
                throw new FormatException("Invalid combat ranges/times: " + result.actorId);
            return result;
        }

        private static int OptionalInt(Dictionary<string, string> row, string key, int fallback)
        {
            if (!row.TryGetValue(key, out var cell) || string.IsNullOrWhiteSpace(cell)) return fallback;
            if (!int.TryParse(cell, NumberStyles.Integer | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out int value) || value < 0)
                throw new FormatException("0 이상의 정수가 필요합니다: " + key);
            return value;
        }

        private static float Optional(Dictionary<string, string> row, string key, float fallback) =>
            row.TryGetValue(key, out string value) && !string.IsNullOrWhiteSpace(value) ? Number(row, key) : fallback;

        private static float Number(Dictionary<string, string> row, string key)
        {
            string raw = row[key].Trim();
            bool percent = key == "moveSpeedReduction" && raw.EndsWith("%");
            if (!float.TryParse(percent ? raw.TrimEnd('%') : raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)
                || float.IsNaN(number) || float.IsInfinity(number) || number < 0)
                throw new FormatException("Invalid " + key + ": " + row[key]);
            return percent ? number / 100f : number;
        }
    }

    [CreateAssetMenu(menuName = "Fishing Combat/Sheet Stats", fileName = "Data_Stats")]
    public sealed class CombatStatDefinition : ScriptableObject
    {
        [Header("시트 원본")]
        [SerializeField, Tooltip("적 테이블이면 활성화합니다. 가져오기 시 자동 설정됩니다.")]
        private bool enemyTable;
        [Header("가져온 스탯")]
        [SerializeField, Tooltip("시트 원본 스탯입니다. 현재 체력은 적 인스턴스에서 관리합니다.")]
        private CombatStatValues values;

        public bool IsEnemy => enemyTable;
        public CombatStatValues Values => values;
        public event Action Changed;

        public bool Apply(CombatStatValues incoming, bool enemy)
        {
            if (enemyTable == enemy && values.Equals(incoming)) return false;
            enemyTable = enemy;
            values = incoming;
            Changed?.Invoke();
            return true;
        }
    }
}
