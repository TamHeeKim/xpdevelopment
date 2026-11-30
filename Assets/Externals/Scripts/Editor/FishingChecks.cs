using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishingPrototype.Editor
{
    public static class FishingChecks
    {
        const string hudPath = "Assets/Externals/Prefabs/Prefab_Hud.prefab";
        const string panelPath = "Assets/Externals/Resources/Panel_Fishing.asset";

        [MenuItem("XP/낚시/HUD 프리팹 연결")]
        public static void Configure()
        {
            var root = PrefabUtility.LoadPrefabContents(hudPath);
            try
            {
                var doc = root.GetComponent<UIDocument>() ?? root.AddComponent<UIDocument>();
                var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
                if (!panel)
                {
                    panel = ScriptableObject.CreateInstance<PanelSettings>();
                    panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                    panel.referenceResolution = new Vector2Int(1280,720);
                    panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                    panel.match = .5f;
                    AssetDatabase.CreateAsset(panel, panelPath);
                }
                panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("FishingTheme");
                EditorUtility.SetDirty(panel);
                AssetDatabase.SaveAssets();
                doc.panelSettings = panel;
                doc.visualTreeAsset = Resources.Load<VisualTreeAsset>("FishingHud");
                doc.sortingOrder = 110;
                PrefabUtility.SaveAsPrefabAsset(root, hudPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void CheckWhip()
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var root = new GameObject("Test_Fishing");
            try
            {
                var player = UnityEngine.Object.Instantiate(CombatSceneBuilder.Prefab("Player"), root.transform);
                var rod = player.GetComponentInChildren<FishingRodController>();
                typeof(PlayerController).GetMethod("Awake", flags).Invoke(rod.player, null);
                typeof(FishingRodController).GetMethod("Start", flags).Invoke(rod, null);
                var bag = (FishingInventory)typeof(FishingRodController).GetField("inventory", flags).GetValue(rod);
                rod.statDefinition = null;
                rod.attack = 10;
                var menu = typeof(FishingRodController).GetMethod("OpenMenu", flags);
                var close = typeof(FishingRodController).GetMethod("CloseMenu", flags);
                var equip = typeof(FishingRodController).GetMethod("Equip", flags);
                var original = new CaughtFish(bag.rules.fish[0]);
                var other = new CaughtFish(bag.rules.fish[1]);
                bag.equipped = original;
                bag.bag.Add(other);
                try
                {
                    menu.Invoke(rod, new object[]{true});
                    equip.Invoke(rod, new object[]{other});
                    if (bag.equipped != original) throw new Exception("공간 부족 선택 중 장착 변경");
                    close.Invoke(rod, null);
                    bag.bag.Clear();
                    for (int i = 0; i < 11; i++)
                        bag.bag.Add(new CaughtFish(new FishData { id = "TEST" + i, durability = 1 }));
                    menu.Invoke(rod, new object[]{false});
                    equip.Invoke(rod, new object[]{original});
                    var warning = (float)typeof(FishingRodController).GetField("bagWarningUntil", flags).GetValue(rod);
                    if (bag.equipped != original || warning <= Time.unscaledTime) throw new Exception("가방 안의 공간 부족 안내");
                }
                finally { close.Invoke(rod, null); bag.bag.Clear(); }
                var origin = new Vector2(300, 300);
                HookableBody Enemy(float x)
                {
                    var enemy = UnityEngine.Object.Instantiate(CombatSceneBuilder.Prefab("PoisonEnemy"), root.transform).GetComponent<HookableBody>();
                    typeof(HookableBody).GetMethod("Awake", flags).Invoke(enemy, null);
                    enemy.statDefinition = null;
                    enemy.Configure(enemy.kind, Color.white, 100, false);
                    enemy.transform.position = origin + Vector2.right * x;
                    enemy.Body.position = enemy.transform.position;
                    return enemy;
                }
                var far = Enemy(-4); var near = Enemy(0); var bystander = Enemy(1);
                Physics2D.SyncTransforms();
                typeof(FishingRodController).GetField("attackEnd", flags).SetValue(rod, origin);
                var apply = typeof(FishingRodController).GetMethod("ApplyWhipHits", flags);
                void Hit(params HookableBody[] targets) => apply.Invoke(rod, new object[]{ new System.Collections.Generic.HashSet<HookableBody>(targets) });
                bag.equipped = new CaughtFish(new FishData { id = "F002", damage = .7f, blastDamage = 1.5f, blastRadius = 1.615f, durability = 5 }) { durability = 2 };
                Hit();
                if (bag.equipped.durability != 2) throw new Exception("빗나간 공격의 내구도");
                Hit(far, near);
                if (bag.equipped.durability != 1 || near.Health != 93) throw new Exception("다중 적중 내구도 및 일반 피해");
                Hit(far, near);
                if (bag.equipped != null || far.Health != 86 || near.Health != 71 || bystander.Health != 85)
                    throw new Exception("당가복 마지막 적중 폭발 위치 및 피해");
                bag.equipped = new CaughtFish(new FishData { id = "F003", damage = 1, rootTime = 3, durability = 3 });
                Hit(near);
                var until = (float)typeof(TangEnemyAI).GetField("rootedUntil", flags).GetValue(near.GetComponent<TangEnemyAI>());
                if (until < Time.time + 2.9f || near.Health != 61) throw new Exception("메기 이동 제한");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [MenuItem("XP/낚시/데이터 및 프리팹 검사")]
        public static void Run()
        {
            var rules = FishingData.Load();
            var bag = new FishingInventory(rules);
            var fish = new CaughtFish(rules.fish.First());
            bag.equipped = fish;
            if (!bag.Store() || bag.equipped != null || !bag.Store(fish) || bag.bag.Count != 0) throw new Exception("장착 슬롯 분리");
            bag.bag.Add(new CaughtFish(fish.data) { durability = 1 });
            bag.quick[1] = fish;
            bag.Discard();
            if (bag.equipped != null || bag.quick[1]?.durability != 1) throw new Exception("내구도 소진 시 퀵슬롯 대체");
            bag.bag.Clear();
            for (int i = 0; i < 11; i++) bag.bag.Add(new CaughtFish(new FishData { id = "TEST" + i, durability = 1 }));
            bag.equipped = new CaughtFish(rules.fish.Last());
            if (bag.Store() || bag.equipped == null || bag.bag.Count != 11) throw new Exception("가득 찬 가방에서 장착 보호");
            bag.equipped = new CaughtFish(bag.bag[0].data) { durability = bag.bag[0].durability };
            if (!bag.Store() || bag.Stacks.Count() != 11) throw new Exception("빈칸 없이 같은 내구도 중첩");
            bag.SyncSlots();
            var stack = bag.slots[0];
            bag.SwapSlots(0, 11);
            bag.SyncSlots();
            if (bag.slots[11] != stack || bag.Stacks.Count() != 11)
                throw new Exception("가방 칸을 바꾼 뒤에도 위치와 중첩을 유지해야 한다.");
            var updated = JsonUtility.FromJson<FishingData>(JsonUtility.ToJson(rules));
            var owned = new CaughtFish(rules.fish[0]) { durability = 2 };
            bag.bag.Clear(); bag.equipped = owned; bag.quick[0] = owned;
            updated.fish[0].damage = 2.25f;
            updated.fish[0].durability = 1;
            updated.baitConsumption = bag.bait[0] + 1;
            bag.ApplyBalance(updated);
            if (bag.quick[0] != owned || owned.data.damage != 2.25f || owned.durability != 1 || bag.selected >= 0)
                throw new Exception("시트 자동 반영 및 장착 개체 보존");
            int before = bag.bait[0];
            bag.SpendBait(0, 1);
            if (bag.bait[0] != before - 1) throw new Exception("진행 중인 낚시의 미끼 비용 보존");
            if (bag.bait.Any(n => n < 0)) throw new Exception("미끼 소진");
            foreach (var f in rules.fish)
                if (!Resources.Load<Texture2D>(f.id) || string.IsNullOrWhiteSpace(CombatText.Get(f.id+".effect"))) throw new Exception(f.id);
            var doc = AssetDatabase.LoadAssetAtPath<GameObject>(hudPath).GetComponent<UIDocument>();
            var tree = doc.visualTreeAsset.CloneTree();
            if (doc.transform.childCount != 0 || tree.Q<Label>("poison") == null || !doc.panelSettings || tree.Query<Button>(className:"slot").ToList().Count != 19 ||
                !AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Externals/Prefabs/Prefab_Level.prefab").GetComponentInChildren<FishingZone>())
                throw new Exception("낚시 HUD 또는 지면 연결 오류");
            CheckWhip();
            PlayerCombatChecks.Run();
            Debug.Log("FishingChecks PASS");
        }
    }
}
