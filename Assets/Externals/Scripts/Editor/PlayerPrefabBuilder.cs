#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishingPrototype.Editor
{
    // 최초 프리팹 이관용. 이미 존재하는 프리팹과 아트는 덮어쓰지 않는다.
    public static class PlayerPrefabBuilder
    {
        public const string playerPath = "Assets/Externals/Prefabs/Prefab_Player.prefab";
        private const string wfScene = "Assets/Externals/Models/WF/WF.unity";
        private const string artPath = "Assets/Externals/Textures/Combat";
        private const string scenePath = "Assets/Externals/Scenes/FishingPrototype.unity";

        [MenuItem("낚싯대 전투/플레이어 프리팹 생성 및 씬 배치")]
        public static void CreateAndPlace()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("플레이를 종료한 뒤 프리팹을 배치하세요.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory("Assets/Externals/Prefabs");
            Directory.CreateDirectory(artPath);
            AssetDatabase.Refresh();
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                if (!AssetDatabase.LoadAssetAtPath<GameObject>(playerPath)) CreatePlayer(preview);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            bool hasPlayer = false;
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponentInChildren<PlayerController>(true)) hasPlayer = true;
            if (!hasPlayer)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(playerPath), scene);
                instance.name = "Player_Fisher";
                instance.transform.position = new Vector3(-8f, -1.15f, 0f);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            CombatSceneBuilder.UpgradePlayer();
            PlayerCombatSetup.UpgradePrefabs();
            AssetDatabase.SaveAssets();
            Check();
        }

        private static void CreatePlayer(Scene preview)
        {
            var player = CombatAuthoring.CreateVisual("Player_Fisher", Vector2.zero,
                new Vector2(0.85f, 1.55f), new Color(0.2f, 0.72f, 0.95f));
            SceneManager.MoveGameObjectToScene(player, preview);
            var body = player.AddComponent<Rigidbody2D>();
            body.mass = 1.2f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            player.AddComponent<BoxCollider2D>().size = new Vector2(0.9f, 1f);
            var controller = player.AddComponent<PlayerController>();
            player.AddComponent<PlayerHealth>();
            var appearance = player.AddComponent<PlayerAppearance>();
            var model = new GameObject("Model_FisherMan").transform;
            model.SetParent(player.transform, false);
            model.localPosition = Vector3.down * .5f;
            model.localScale = new Vector3(1f, .85f / 1.55f, .85f);
            player.transform.localScale = new Vector3(.85f, 1.55f, 1);
            player.GetComponent<SpriteRenderer>().sprite = null;
            appearance.model = model;
            var source = EditorSceneManager.OpenPreviewScene(wfScene);
            Transform stick;
            try
            {
                var actor = Array.Find(source.GetRootGameObjects(), go => go.name == "FisherMan");
                var mesh = UnityEngine.Object.Instantiate(actor, model, false).transform;
                mesh.name = "Mesh_FisherMan";
                mesh.localPosition = Vector3.zero;
                mesh.localScale = Vector3.one;
                mesh.localRotation = actor.transform.localRotation;
                stick = Array.Find(mesh.GetComponentsInChildren<MeshFilter>(), filter => filter.name == "FisherStick").transform;
            }
            finally { EditorSceneManager.ClosePreviewScene(source); }
            var tip = new GameObject("Point_RodTip").transform;
            tip.SetParent(stick, false);
            tip.localPosition = new Vector3(-.030755f, -.005709f, 1.859815f);
            var system = new GameObject("System_FishingRod");
            system.transform.SetParent(player.transform, false);
            var combat = system.AddComponent<FishingRodController>();
            combat.player = controller;
            combat.rodTip = tip;
            if (!PrefabUtility.SaveAsPrefabAsset(player, playerPath)) throw new InvalidOperationException("플레이어 프리팹 저장 실패");
            UnityEngine.Object.DestroyImmediate(player);
        }

        public static void BakeSprites(GameObject root, string group)
        {
            var saved = new Dictionary<Sprite, Sprite>();
            foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                var source = renderer.sprite;
                if (!source || EditorUtility.IsPersistent(source)) continue;
                if (!saved.TryGetValue(source, out var sprite))
                {
                    string path = artPath + "/Sprite_" + group + "_" + saved.Count.ToString("00") + ".png";
                    if (!File.Exists(path))
                    {
                        File.WriteAllBytes(path, source.texture.EncodeToPNG());
                        AssetDatabase.ImportAsset(path);
                        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                        importer.textureType = TextureImporterType.Sprite;
                        importer.spriteImportMode = SpriteImportMode.Single;
                        importer.spritePixelsPerUnit = source.pixelsPerUnit;
                        importer.alphaIsTransparency = true;
                        importer.textureCompression = TextureImporterCompression.Uncompressed;
                        importer.filterMode = source.texture.filterMode;
                        importer.SaveAndReimport();
                    }
                    sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    if (!sprite) throw new InvalidOperationException("스프라이트 저장 실패: " + path);
                    saved.Add(source, sprite);
                }
                renderer.sprite = sprite;
            }
        }

        [MenuItem("낚싯대 전투/플레이어 프리팹 검사")]
        public static void Check()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(playerPath);
            if (!prefab) throw new Exception("플레이어 프리팹이 없습니다.");
            var player = prefab.GetComponent<PlayerController>();
            var appearance = prefab.GetComponent<PlayerAppearance>();
            var rod = prefab.GetComponentInChildren<FishingRodController>(true);
            if (!player || !prefab.GetComponent<PlayerHealth>() || !appearance || !appearance.model ||
                !rod || rod.player != player || !rod.rodTip || !rod.rodTip.IsChildOf(appearance.model))
                throw new Exception("플레이어 프리팹 연결이 누락되었습니다.");
            foreach (var behaviour in prefab.GetComponentsInChildren<MonoBehaviour>(true))
                if (!behaviour || !MonoScript.FromMonoBehaviour(behaviour)) throw new Exception("저장되지 않은 플레이어 컴포넌트가 있습니다.");
            foreach (var renderer in prefab.GetComponentsInChildren<SpriteRenderer>(true))
                if (renderer.sprite && !EditorUtility.IsPersistent(renderer.sprite)) throw new Exception("임시 스프라이트가 프리팹에 남았습니다.");
            CheckEditablePose();
            Debug.Log("PLAYER PREFAB CHECKS PASSED");
        }
        private static void CheckEditablePose()
        {
            var root = PrefabUtility.LoadPrefabContents(playerPath);
            try
            {
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var player = root.GetComponent<PlayerController>();
                typeof(PlayerController).GetMethod("Awake", flags).Invoke(player, null);
                var appearance = root.GetComponent<PlayerAppearance>();
                var rod = root.GetComponentInChildren<FishingRodController>(true);
                var bindings = new SerializedObject(rod);
                var line = (LineRenderer)bindings.FindProperty("line").objectReferenceValue;
                var bobber = (Rigidbody2D)bindings.FindProperty("tipBody").objectReferenceValue;
                var stick = rod.rodTip.parent;
                if (!stick.TryGetComponent<MeshFilter>(out _) || stick.name != "FisherStick" || root.transform.Find("Prefab_Rod"))
                    throw new Exception("손에 든 낚싯대 모델 연결을 확인하세요.");
                typeof(PlayerAppearance).GetMethod("Start", flags).Invoke(appearance, null);
                typeof(FishingRodController).GetMethod("Start", flags).Invoke(rod, null);
                foreach (var velocity in new[] { Vector2.right, Vector2.left })
                {
                    player.Body.linearVelocity = velocity;
                    typeof(PlayerAppearance).GetMethod("LateUpdate", flags).Invoke(appearance, null);
                    typeof(FishingRodController).GetMethod("LateUpdate", flags).Invoke(rod, null);
                    if ((line.GetPosition(0) - rod.rodTip.position).sqrMagnitude > .000001f)
                        throw new Exception("줄 시작점이 모델 끝과 일치하지 않습니다.");
                    if ((line.GetPosition(line.positionCount - 1) - bobber.transform.position).sqrMagnitude > .000001f)
                        throw new Exception("줄 끝이 찌와 일치하지 않습니다.");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
#endif
