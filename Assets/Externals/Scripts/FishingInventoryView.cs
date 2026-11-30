using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishingPrototype
{
    public sealed partial class FishingRodController
    {
        VisualElement screen, hoveredSlot;
        CaughtFish hoveredFish;
        Texture2D baitIcon;
        readonly Button[] quickButtons = new Button[5], cells = new Button[12];
        Button equippedButton, baitButton;
        PlayerHealth playerHealth;
        PoisonStatus poisonStatus;
        Label poisonLabel;
        bool uiPointer;
        float nextZoneCheck, bagWarningUntil;
        bool inZone;
        int ignoreMouseFrame = -1;

        public void BindHud(UIDocument document)
        {
            screen = document.rootVisualElement.Q("screen");
            baitIcon = Resources.Load<Texture2D>("Bait");
            screen.style.unityFontDefinition = FontDefinition.FromFont(Resources.Load<Font>("KoreanUI"));
            playerHealth = player.GetComponent<PlayerHealth>();
            poisonStatus = player.GetComponent<PoisonStatus>();
            poisonLabel = screen.Q<Label>("poison");
            foreach (var pair in new[] { ("bagTitle","bag"), ("equippedTitle","equipped"), ("baitTitle","bait"), ("itemsTitle","items"),
                ("warning","full"), ("bagWarning","full"), ("powerTitle","power"), ("durabilityTitle","durability"), ("effectTitle","effect"), ("sort","sort"), ("equip","equip"), ("keep","keep"), ("discard","discard") })
                screen.Q<TextElement>(pair.Item1).text = CombatText.Get("fishing." + pair.Item2);
            Button Click(string name, System.Action action)
            {
                var b = screen.Q<Button>(name);
                b.clicked += () =>
                {
                    if (storageChoice && name != "keep" && name != "discard") return;
                    ignoreMouseFrame = Time.frameCount;
                    action();
                };
                return b;
            }
            Click("close", CloseMenu); Click("keep", CloseMenu);
            Click("discard", () =>
            {
                CloseMenu();
                if (inventory.selected < 0) { ShowMessage("fishing.empty"); return; }
                inventory.Discard();
                Cast();
            });
            Click("sort", () => inventory.bag.Sort((a,b) => a.data.id == b.data.id ? a.durability.CompareTo(b.durability) : string.CompareOrdinal(a.data.id,b.data.id)));
            Click("equip", () => { if (selection != null) Equip(selection); });
            equippedButton = Click("equipped0", () => selection = inventory.equipped);
            baitButton = Click("bait0", () => { if (!Fishing) baitMenu = !baitMenu; });
            for (int i = 0; i < quickButtons.Length; i++)
            {
                int index = i;
                quickButtons[i] = Click("quick" + i, () =>
                {
                    if (bagOpen) inventory.quick[index] = selection;
                    else if (inventory.quick[index] != null) Equip(inventory.quick[index]);
                });
            }
            for (int i = 0; i < cells.Length; i++)
            {
                var cell = screen.Q<Button>("cell" + i);
                cells[i] = Click("cell" + i, () => selection = cell.userData as CaughtFish);
            }
            foreach (var button in quickButtons.Concat(cells).Append(equippedButton))
            {
                button.RegisterCallback<PointerEnterEvent>(_ => hoveredSlot = button);
                button.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredSlot == button) hoveredSlot = null; });
            }
            foreach (var panel in new[] {"hotbar","bag","detail","choice"})
            {
                var box = screen.Q(panel);
                box.RegisterCallback<PointerEnterEvent>(_ => uiPointer = true);
                box.RegisterCallback<PointerLeaveEvent>(_ => uiPointer = false);
            }
        }
        bool PointerOverFishingHud() => uiPointer || Time.frameCount == ignoreMouseFrame;
        static void Visible(VisualElement element, bool value) =>
            element.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
        void Slot(Button b, CaughtFish fish, string count, bool active = false, bool bait = false)
        {
            b.userData = fish;
            b.Q<Label>("count").text = count;
            var image = b.Q("icon");
            image.style.backgroundImage = fish == null ? (bait ? baitIcon : null) : icons[fish.data.id].texture;
            var bar = b.Q("bar");
            Visible(bar, fish != null);
            if (fish != null)
            {
                float fraction = (float)fish.durability / fish.data.durability;
                bar.style.width = Length.Percent(88 * fraction);
                bar.style.backgroundColor = fraction <= .3f ? new Color(.85f,.34f,.45f) : new Color(.48f,.76f,.58f);
            }
            b.EnableInClassList("active", active);
        }
        void RefreshFishingHud()
        {
            if (screen == null || inventory == null) return;
            bool poisoned = poisonStatus && poisonStatus.until > Time.time;
            Visible(poisonLabel, poisoned);
            if (poisoned) poisonLabel.text = CombatText.Format("hud.poison", poisonStatus.until - Time.time);
            var current = inventory.equipped;
            if (selection != null && selection != current && !inventory.bag.Contains(selection)) selection = null;
            screen.Q<Label>("health").text = CombatText.Format("hud.health_value", Mathf.CeilToInt(playerHealth.Health), Mathf.CeilToInt(playerHealth.maxHealth));
            screen.Q("fill").style.width = Length.Percent(100 * Mathf.Clamp01(playerHealth.Health / playerHealth.maxHealth));
            Visible(screen.Q("bag"), bagOpen); Visible(screen.Q("modal"), storageChoice);
            screen.Q("hotbar").SetEnabled(!storageChoice);
            Visible(screen.Q("bagWarning"), bagOpen && Time.unscaledTime < bagWarningUntil);
            for (int i = 0; i < quickButtons.Length; i++)
                Slot(quickButtons[i], inventory.quick[i], (i+1).ToString(), current != null && inventory.quick[i] == current);
            if (bagOpen)
            {
                Slot(equippedButton, current, current?.durability.ToString() ?? "");
                int selected = inventory.selected;
                screen.Q<Label>("baitTitle").text = selected < 0 ? CombatText.Get("fishing.bait") : CombatText.Get("bait." + Rules.baits[selected].id);
                Slot(baitButton, null, selected < 0 ? "0" : inventory.bait[selected].ToString(), false, selected >= 0);
                var list = screen.Q("baits");
                Visible(list, baitMenu);
                if (baitMenu && list.childCount == 0)
                {
                    for (int i = 0; i < inventory.bait.Length; i++)
                    {
                        if (inventory.bait[i] < Rules.baitConsumption) continue;
                        int index = i;
                        list.Add(new Button(() => { inventory.selected = index; baitMenu = false; })
                            { text = CombatText.Get("bait." + Rules.baits[i].id) + " ×" + inventory.bait[i] });
                    }
                }
                if (!baitMenu && list.childCount > 0) list.Clear();
                int pos = 0;
                foreach (var group in inventory.Stacks)
                    Slot(cells[pos++], group.First(), group.Count().ToString(), selection != null && group.Contains(selection));
                foreach (int n in inventory.bait) if (n > 0) Slot(cells[pos++], null, n.ToString(), false, true);
                while (pos < cells.Length) Slot(cells[pos++], null, "");
            }
            hoveredFish = hoveredSlot?.userData as CaughtFish;
            var detail = hoveredFish ?? (bagOpen ? selection : null);
            Visible(screen.Q("detail"), detail != null && !storageChoice);
            if (detail != null)
            {
                string id = detail.data.id;
                screen.Q<Label>("fishName").text = CombatText.Get(id);
                screen.Q<Label>("grade").text = CombatText.Format("fishing.grade", CombatText.Get(id+".grade"));
                screen.Q<Label>("description").text = CombatText.Get(id+".description");
                screen.Q<Label>("power").text = "×" + detail.data.damage.ToString("0.##");
                screen.Q<Label>("durability").text = detail.durability + "/" + detail.data.durability;
                screen.Q<Label>("effect").text = CombatText.Get(id+".effect");
                Visible(screen.Q("equip"), bagOpen && !Fishing && selection == detail);
            }
            if (!Fishing && !MenuOpen && Time.time >= nextZoneCheck)
            { inZone = CanFishHere(); nextZoneCheck = Time.time + .15f; }
            var notice = screen.Q<Label>("notice");
            string txt = phase == FishingPhase.Bite ? CombatText.Get("fishing.bite") :
                Time.time < messageUntil ? message : HeldName.Length > 0 ? CombatText.Format("hud.held", HeldName) : Fishing ? CombatText.Get("fishing.wait") :
                !player.ControlsLocked && state == RodState.Idle && inventory.selected >= 0 && inZone ? CombatText.Get("fishing.start") : "";
            notice.text = txt; Visible(notice, !MenuOpen && txt.Length > 0);
        }
    }
}
