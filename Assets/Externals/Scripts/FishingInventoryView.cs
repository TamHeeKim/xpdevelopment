using System;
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
            foreach (var pair in new[] { ("bagTitle","bag"), ("mouseHint","mouse_hint"), ("equippedTitle","equipped"), ("baitTitle","bait"), ("itemsTitle","items"),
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
            Click("sort", () =>
            {
                inventory.bag.Sort((a,b) => a.data.id == b.data.id ? a.durability.CompareTo(b.durability) : string.CompareOrdinal(a.data.id,b.data.id));
                Array.Clear(inventory.slots, 0, inventory.slots.Length);
            });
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
            BindInventoryMouse();
            foreach (var panel in new[] {"hotbar","bag","detail","choice"})
            {
                var box = screen.Q(panel);
                box.RegisterCallback<PointerEnterEvent>(_ => uiPointer = true);
                box.RegisterCallback<PointerLeaveEvent>(_ => uiPointer = false);
            }
        }
        Button dragSource;
        Vector2 pointerStart;
        VisualElement dragIcon;
        int dragPointer = -1;
        bool dragging;

        Button SlotAt(Vector2 position)
        {
            var element = screen.panel.Pick(position);
            var button = element as Button ?? element?.GetFirstAncestorOfType<Button>();
            return button != null && button.ClassListContains("slot") ? button : null;
        }

        void BindInventoryMouse()
        {
            dragIcon = new VisualElement { name = "dragIcon", pickingMode = PickingMode.Ignore };
            screen.Add(dragIcon);
            Visible(dragIcon, false);
            screen.RegisterCallback<PointerDownEvent>(e =>
            {
                if (!bagOpen || storageChoice || dragPointer >= 0) return;
                var slot = SlotAt(e.position);
                if (slot == null) return;
                var fish = slot.userData as CaughtFish;
                int cell = Array.IndexOf(cells, slot);
                if (e.button == 1)
                {
                    if (fish != null) { selection = fish; Equip(fish); }
                    else if (cell >= 0) SelectBagBait(cell);
                    e.StopPropagation();
                    return;
                }
                if (e.button != 0 || (fish == null && (cell < 0 || !inventory.slots[cell].HasValue))) return;
                dragSource = slot;
                pointerStart = e.position;
                dragPointer = e.pointerId;
                screen.CapturePointer(dragPointer);
                e.StopPropagation();
            }, TrickleDown.TrickleDown);
            screen.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (e.pointerId != dragPointer || dragSource == null) return;
                if (!dragging)
                {
                    if (((Vector2)e.position - pointerStart).sqrMagnitude < 25f) return;
                    dragging = true;
                    dragIcon.style.backgroundImage = dragSource.Q("icon").style.backgroundImage;
                    Visible(dragIcon, true);
                }
                Vector2 point = screen.WorldToLocal(e.position);
                dragIcon.style.left = point.x + 8;
                dragIcon.style.top = point.y + 8;
            }, TrickleDown.TrickleDown);
            screen.RegisterCallback<PointerUpEvent>(e =>
            {
                if (e.pointerId != dragPointer || e.button != 0) return;
                var destination = SlotAt(e.position);
                if (dragging || ((Vector2)e.position - pointerStart).sqrMagnitude >= 25f)
                    DropSlot(dragSource, destination);
                else if (destination == dragSource)
                {
                    int quick = Array.IndexOf(quickButtons, dragSource);
                    if (quick >= 0) inventory.quick[quick] = selection;
                    else selection = dragSource.userData as CaughtFish;
                }
                e.StopPropagation();
                EndInventoryDrag();
            }, TrickleDown.TrickleDown);
            screen.RegisterCallback<PointerCancelEvent>(e => { if (e.pointerId == dragPointer) EndInventoryDrag(); });
            screen.RegisterCallback<PointerCaptureOutEvent>(e =>
            {
                if (e.target == screen && e.pointerId == dragPointer) EndInventoryDrag();
            });
        }

        void EndInventoryDrag()
        {
            int pointer = dragPointer;
            dragPointer = -1;
            dragSource = null;
            dragging = false;
            if (screen != null && pointer >= 0 && screen.HasPointerCapture(pointer)) screen.ReleasePointer(pointer);
            if (dragIcon != null) Visible(dragIcon, false);
        }

        void SelectBagBait(int cell)
        {
            var key = inventory.slots[cell];
            if (Fishing || !key.HasValue || key.Value.durability >= 0) return;
            int index = Array.FindIndex(Rules.baits, bait => bait.id == key.Value.id);
            if (index >= 0 && inventory.bait[index] >= Rules.baitConsumption) inventory.selected = index;
        }

        void DropSlot(Button source, Button destination)
        {
            if (destination == null || source == destination) return;
            int from = Array.IndexOf(cells, source), to = Array.IndexOf(cells, destination);
            int fromQuick = Array.IndexOf(quickButtons, source), toQuick = Array.IndexOf(quickButtons, destination);
            var fish = source.userData as CaughtFish;
            if (from >= 0 && to >= 0) inventory.SwapSlots(from, to);
            else if (from >= 0 && destination == baitButton) SelectBagBait(from);
            else if (fish == null) return;
            else if (destination == equippedButton && fish != inventory.equipped) Equip(fish);
            else if (source == equippedButton && to >= 0)
            {
                Equip(fish);
                if (inventory.equipped == fish) return;
                inventory.SyncSlots();
                int stored = Array.IndexOf(inventory.slots, (fish.data.id, fish.durability));
                inventory.SwapSlots(stored, to);
            }
            else if (fromQuick >= 0 && toQuick >= 0)
                (inventory.quick[fromQuick], inventory.quick[toQuick]) = (inventory.quick[toQuick], inventory.quick[fromQuick]);
            else if (toQuick >= 0) inventory.quick[toQuick] = fish;
            else if (fromQuick >= 0 && to >= 0) inventory.quick[fromQuick] = null;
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
                inventory.SyncSlots();
                var stacks = inventory.Stacks.ToDictionary(group => group.Key);
                for (int i = 0; i < cells.Length; i++)
                {
                    var key = inventory.slots[i];
                    if (!key.HasValue) Slot(cells[i], null, "");
                    else if (key.Value.durability < 0)
                    {
                        int index = Array.FindIndex(Rules.baits, bait => bait.id == key.Value.id);
                        Slot(cells[i], null, inventory.bait[index].ToString(), false, true);
                    }
                    else
                    {
                        var group = stacks[key.Value];
                        Slot(cells[i], group.First(), group.Count().ToString(), selection != null && group.Contains(selection));
                    }
                }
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
