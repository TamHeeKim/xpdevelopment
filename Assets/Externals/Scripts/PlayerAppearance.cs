using UnityEngine;
namespace FishingPrototype
{
    public sealed class PlayerAppearance : MonoBehaviour
    {
        [Header("프리팹 외형 연결")]
        public Transform model;
        public Transform leftBoot;
        public Transform rightBoot;
        PlayerController player;
        Animator animator;
        string movementState = "Idle";
        bool wasAirborne;
        float landedAt;
        SpriteRenderer[] parts;
        SkinnedMeshRenderer[] meshes;
        Quaternion modelRotation;
        Color[] colors;
        Vector3 modelPosition, modelScale, leftBootPosition, rightBootPosition;
        float flashUntil, step;
        float facing = 1f;
        void Start()
        {
            player = GetComponent<PlayerController>();
            if (!model)
            {
                Debug.LogError("플레이어 프리팹의 외형 연결을 확인하세요.", this);
                enabled = false;
                return;
            }
            modelPosition = model.localPosition;
            modelScale = model.localScale;
            modelRotation = model.localRotation;
            animator = model.GetComponentInChildren<Animator>();
            // 클립마다 움직이는 본이 달라서 사망 자세가 다음 기본 자세로 남지 않게 한다.
            if (animator) animator.writeDefaultValuesOnDisable = true;
            meshes = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (leftBoot) leftBootPosition = leftBoot.localPosition;
            if (rightBoot) rightBootPosition = rightBoot.localPosition;
            parts = model.GetComponentsInChildren<SpriteRenderer>();
            colors = new Color[parts.Length];
            for (int i = 0; i < parts.Length; i++) colors[i] = parts[i].color;
        }
        void UpdateMovementAnimation(float speed)
        {
            if (!animator || !animator.isInitialized) return;
            float vertical = player.Body.linearVelocity.y;
            bool airborne = Mathf.Abs(vertical) > .1f || !player.Grounded;
            string next;
            if (airborne) next = vertical > 0f ? "Jump" : "Fall";
            else if (wasAirborne)
            {
                landedAt = Time.time;
                next = "Land";
            }
            else if (movementState == "Land" && Time.time - landedAt < .16f) next = "Land";
            else if (Mathf.Abs(speed) > .2f) next = "Run";
            else if (movementState == "Land" && (animator.IsInTransition(0) || animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f)) next = "Land";
            else next = "Idle";
            wasAirborne = airborne;
            if (next == movementState) return;
            // 물리 점프는 즉시 이륙하므로 클립의 지상 웅크리기를 건너뛴다.
            float startTime = next == "Jump" ? .3f : 0f;
            animator.CrossFadeInFixedTime("Base Layer." + next, next == "Jump" ? .06f : .1f, 0, startTime);
            movementState = next;
        }
        public bool IsPlayingDeath
        {
            get
            {
                if (!animator || !animator.isActiveAndEnabled || !animator.isInitialized || animator.speed <= 0f) return false;
                var state = animator.GetCurrentAnimatorStateInfo(0);
                return state.IsName("Base Layer.Die") && state.normalizedTime < 1f;
            }
        }

        public void PlayDamageReaction(bool lethal)
        {
            if (!animator || !animator.isInitialized)
            {
                flashUntil = Time.time + .1f;
                return;
            }
            wasAirborne = false;
            movementState = lethal ? "Die" : "Hit";
            animator.Play("Base Layer." + movementState, 0, 0f);
            animator.Update(0f);
        }

        void LateUpdate()
        {
            if (!model || !player.Body) return;
            if (!player.Body.simulated)
            {
                // 사망 중에는 물리만 멈추고 체크포인트 복귀까지 마지막 자세를 유지한다.
                if (movementState == "Die") return;
                model.gameObject.SetActive(false);
                movementState = "Idle";
                wasAirborne = false;
                return;
            }
            model.gameObject.SetActive(true);
            if (movementState == "Die")
            {
                movementState = "Idle";
                animator.Play("Base Layer.Idle", 0, 0f);
                animator.Update(0f);
            }
            if (movementState == "Hit" && animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f) return;
            float speed = player.Body.linearVelocity.x;
            if (Mathf.Abs(speed) > 0.2f) facing = Mathf.Sign(speed);
            if (player.Rod && player.Rod.Fishing && Mathf.Abs(speed) <= .2f) facing = player.Rod.CastFacing;
            if (meshes.Length > 0)
            {
                UpdateMovementAnimation(speed);
                model.localRotation = Quaternion.Euler(0f, facing < 0f ? 180f : 0f, 0f) * modelRotation;
                foreach (var mesh in meshes) mesh.enabled = Time.time >= flashUntil;
                return;
            }
            model.localScale = new Vector3(modelScale.x * facing, modelScale.y, modelScale.z);
            bool walking = player.Grounded && Mathf.Abs(speed) > 0.2f;
            if (walking) step += Mathf.Abs(speed) * Time.deltaTime * 2f;
            float stride = walking ? Mathf.Sin(step) * 0.055f : 0f;
            if (leftBoot) leftBoot.localPosition = leftBootPosition + Vector3.up * Mathf.Max(0f, stride);
            if (rightBoot) rightBoot.localPosition = rightBootPosition + Vector3.up * Mathf.Max(0f, -stride);
            model.localPosition = modelPosition + Vector3.up * (walking ? Mathf.Abs(Mathf.Sin(step)) * 0.015f : 0f);
            for (int i = 0; i < parts.Length; i++) parts[i].color = Time.time < flashUntil ? Color.white : colors[i];
        }
    }
}
