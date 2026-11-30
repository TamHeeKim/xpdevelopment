using UnityEngine;
namespace FishingPrototype
{
    public sealed class PoisonCloud : MonoBehaviour
    {
        float expires, nextTick;
        bool paused;
        public bool Paused
        {
            get => paused;
            set
            {
                paused = value;
                if (!sprayParticles) return;
                if (paused) sprayParticles.Pause(); else sprayParticles.Play();
            }
        }
        public void ExtendLifetime(float duration) { expires += duration; }
        [Header("독가스 효과")]
        public bool damagesEnemies;
        public ParticleSystem sprayEffect;
        ParticleSystem sprayParticles;
        public float duration = 3f;
        public float damage = 8f;
        public float tickInterval = 0.5f;
        public float radius = 2f;
        public Vector2 area = new Vector2(3f, 2f);
        [Header("플레이어 중독")]
        [Min(0)] public float poisonDuration = 2f;
        [Min(0)] public float damagePerTick = 3f;
        [Min(0.01f)] public float damageTickInterval = 0.5f;
        [Range(0, 1), Tooltip("기본 이동속도 감소 비율. 0.4는 40% 감소입니다.")]
        public float moveSpeedReduction = 0.4f;
        public bool refreshDurationOnContact = true;
        private Vector3[] smokePositions, smokeScales;
        private SpriteRenderer[] smokeRenderers;
        public void SetSprayShape(Vector2 origin, Vector2 direction, float length)
        {
            length = Mathf.Max(0.01f, length);
            area.x = length;
            transform.SetPositionAndRotation(origin + direction * length * 0.5f, Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
            // WF 원본의 최대 입자 크기(10)를 분사 거리에 맞춰 균일하게 줄인다.
            transform.localScale = sprayEffect ? Vector3.one * (length / 10f) : new Vector3(length, area.y, 1f);
        }
        readonly System.Collections.Generic.HashSet<HookableBody> damaged = new System.Collections.Generic.HashSet<HookableBody>();
        public static PoisonCloud Spawn(PoisonCloud prefab, Vector2 position)
        {
            if (!prefab) throw new System.InvalidOperationException("독가스 프리팹이 연결되지 않았습니다.");
            return Instantiate(prefab, position, Quaternion.identity);
        }
        void Update() { if (!Paused && smokePositions != null) AnimateSmoke(); }
        void AnimateSmoke()
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                var puff = transform.GetChild(i);
                if (!damagesEnemies)
                {
                    float flow = Mathf.Repeat(Time.time * 0.6f + i / (float)transform.childCount, 1f);
                    puff.localPosition = new Vector3(Mathf.Lerp(-0.35f, 0.35f, flow), smokePositions[i].y + Mathf.Sin(flow * Mathf.PI * 2f) * 0.03f, 0f);
                    if (smokeRenderers[i])
                    {
                        Color color = smokeRenderers[i].color;
                        color.a = Mathf.Sin(flow * Mathf.PI) * 0.55f; smokeRenderers[i].color = color;
                    }
                    continue;
                }
                float phase = Time.time * 1.8f + i * 1.7f;
                puff.localPosition = smokePositions[i] + new Vector3(Mathf.Sin(phase) * 0.035f, Mathf.Cos(phase) * 0.07f, 0f);
                puff.localScale = smokeScales[i] * (1f + Mathf.Sin(phase) * 0.1f);
            }
        }
        void Start()
        {
            expires = Time.time + duration;
            if (sprayEffect)
            {
                sprayParticles = Instantiate(sprayEffect, transform, false);
                var playback = sprayParticles.main;
                playback.simulationSpeed = playback.duration / Mathf.Max(.01f, duration);
                // 판정의 뒤쪽 끝이 적의 분사구이며 로컬 +X가 공격 방향이다.
                sprayParticles.transform.localPosition = Vector3.left * 5f;
                playback.simulationSpace = ParticleSystemSimulationSpace.Local;
                var flow = sprayParticles.velocityOverLifetime;
                flow.enabled = true;
                flow.space = ParticleSystemSimulationSpace.Local;
                flow.x = 5f / playback.duration;
                flow.y = 0f;
                flow.z = 0f;
                if (paused) sprayParticles.Pause();
                return;
            }
            smokePositions = new Vector3[transform.childCount];
            smokeScales = new Vector3[transform.childCount];
            smokeRenderers = new SpriteRenderer[transform.childCount];
            for (int i = 0; i < transform.childCount; i++)
            { smokePositions[i] = transform.GetChild(i).localPosition; smokeScales[i] = transform.GetChild(i).localScale; smokeRenderers[i] = transform.GetChild(i).GetComponent<SpriteRenderer>(); }
        }
        void FixedUpdate()
        {
            if (Paused) return;
            if (Time.time >= expires) { Destroy(gameObject); return; }
            if (damagesEnemies)
            {
                if (Time.time < nextTick) return;
                nextTick = Time.time + tickInterval;
                damaged.Clear();
                foreach (var col in Physics2D.OverlapCircleAll(transform.position, radius))
                {
                    var target = col.GetComponent<HookableBody>();
                    if (target && target.kind == HookableBody.BodyKind.Enemy && target.Body.simulated && damaged.Add(target))
                        target.ReceiveDamage(damage);
                }
                return;
            }
            foreach (var col in Physics2D.OverlapBoxAll(transform.position, area, transform.eulerAngles.z))
            {
                var bottle = col.GetComponent<PoisonBottle>();
                if (bottle && bottle.GetComponent<HookableBody>().IsHooked && !bottle.Filled)
                { bottle.Fill(); Destroy(gameObject); return; }
                var player = col.GetComponent<PlayerController>();
                if (player && player.Body.simulated)
                {
                    var status = player.GetComponent<PoisonStatus>();
                    if (status)
                        status.Apply(poisonDuration, damagePerTick, damageTickInterval, moveSpeedReduction, refreshDurationOnContact);
                }
            }
        }
    }
}
