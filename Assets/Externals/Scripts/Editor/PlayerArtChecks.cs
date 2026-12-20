#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace FishingPrototype.Editor
{
    public static class PlayerArtChecks
    {
        private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);

        [MenuItem("낚싯대 전투/플레이어 아트 연결 검사")]
        public static void Run()
        {
            foreach (var prefab in new[] { "Player", "PoisonEnemy", "ShurikenEnemy" })
            {
                var animator = CombatSceneBuilder.Prefab(prefab).GetComponentInChildren<Animator>();
                if (!animator || !animator.runtimeAnimatorController) throw new Exception(prefab + " 애니메이터 연결 오류");
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                    foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                        if (!animator.transform.Find(binding.path))
                            throw new Exception(clip.name + " 본 경로 오류 " + binding.path);
            }
            var player = UnityEngine.Object.Instantiate(CombatSceneBuilder.Prefab("Player"));
            try
            {
                var appearance = player.GetComponent<PlayerAppearance>();
                var body = player.GetComponent<Rigidbody2D>();
                var model = appearance.model;
                if (!model || Mathf.Abs(player.transform.localScale.z) < 0.001f
                    || model.GetComponentsInChildren<SkinnedMeshRenderer>().Length == 0
                    || model.GetComponentsInChildren<Collider>().Length != 0
                    || model.GetComponentsInChildren<Collider2D>().Length != 0)
                    throw new Exception("플레이어 모델/충돌 연결을 확인하세요.");
                Call(player.GetComponent<PlayerController>(), "Awake");
                Call(appearance, "Start");
                var right = model.localRotation;
                body.linearVelocity = Vector2.left;
                Call(appearance, "LateUpdate");
                if (Quaternion.Angle(model.localRotation, Quaternion.Euler(0, 180, 0) * right) > 0.1f)
                    throw new Exception("플레이어 좌향 회전 오류");
                body.linearVelocity = Vector2.zero;
                Call(appearance, "LateUpdate");
                if (Quaternion.Angle(model.localRotation, Quaternion.Euler(0, 180, 0) * right) > 0.1f)
                    throw new Exception("정지 시 바라보는 방향 유지 오류");
                body.simulated = false;
                Call(appearance, "LateUpdate");
                if (model.gameObject.activeSelf) throw new Exception("사망 시 외형 숨김 오류");
                body.simulated = true;
                Call(appearance, "LateUpdate");
                if (!model.gameObject.activeSelf) throw new Exception("부활 시 외형 표시 오류");
                var controller = (UnityEditor.Animations.AnimatorController)model.GetComponentInChildren<Animator>().runtimeAnimatorController;
                foreach (var reaction in new[] { "Hit", "Die" })
                {
                    var state = Array.Find(controller.layers[0].stateMachine.states, s => s.state.name == reaction).state;
                    if (!state || !state.motion || state.motion.name != "FisherMan_" + reaction || state.motion.isLooping)
                        throw new Exception(reaction + " 단발 애니메이션 연결 오류");
                }
                var cameraObject = new GameObject("Camera_ProjectionCheck");
                try
                {
                    var camera = cameraObject.AddComponent<Camera>();
                    camera.transform.position = new Vector3(0, 0.35f, -10);
                    camera.fieldOfView = 54.948f;
                    camera.pixelRect = new Rect(0, 0, 1280, 720);
                    var rod = player.GetComponentInChildren<FishingRodController>();
                    var project = typeof(FishingRodController).GetMethod("GetCursorWorldPosition", BindingFlags.Instance | BindingFlags.NonPublic);
                    foreach (bool orthographic in new[] { false, true })
                    {
                        camera.orthographic = orthographic;
                        foreach (var point in new[] { Vector3.zero, new Vector3(3, 2, 0), new Vector3(-5, -1, 0) })
                        {
                            Vector2 screen = camera.WorldToScreenPoint(point);
                            var actual = (Vector2)project.Invoke(rod, new object[] { camera, screen });
                            if (Vector2.Distance(actual, point) > 0.001f)
                                throw new Exception("카메라 투영 방식에 따른 조준 좌표 불일치");
                        }
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(cameraObject); }
                Debug.Log("플레이어 아트·카메라 조준 검사 통과");
            }
            finally { UnityEngine.Object.DestroyImmediate(player); }
        }
    }
}
#endif
