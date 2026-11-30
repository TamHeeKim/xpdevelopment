using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FishingPrototype
{
    public sealed partial class FishingRodController
    {
        enum FishingPhase { Idle, Cast, Wait, Bite, Return }
        FishingPhase phase;
        FishingInventory inventory;
        static FishingInventory nextMapInventory;
        int castBaitIndex, castBaitCost;

        public void ApplyFishingBalance(FishingData values)
        {
            inventory?.ApplyBalance(values);
            baitMenu = false;
        }
        FishingData Rules => inventory.rules;
        float originX, phaseEnd, wait, facingAtCast, messageUntil;
        const float bridgeWaterY = -3.49f, bridgeFishingZ = -3.6f;
        Vector3 floatPoint, fromPoint;
        string message;
        bool bagOpen, storageChoice, baitMenu;
        float previousScale;
        CaughtFish selection;
        Color originalTipColor;
        Sprite originalTip;
        Vector3 originalTipScale;
        readonly Dictionary<string, Sprite> icons = new();

        public bool Fishing => phase != FishingPhase.Idle;
        public bool Returning => phase == FishingPhase.Return;
        public float CastFacing => facingAtCast;
        bool MenuOpen => bagOpen || storageChoice;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFishingSession() => nextMapInventory = null;
        public void CarryInventoryToNextMap() => nextMapInventory = inventory;

        void SetupFishing()
        {
            var latest = FishingData.Load();
            inventory = nextMapInventory ?? new FishingInventory(latest);
            if (nextMapInventory != null) inventory.ApplyBalance(latest);
            nextMapInventory = null;
            originalTip = tipVisual.sprite;
            originalTipColor = tipVisual.color;
            originalTipScale = tipVisual.transform.localScale;
            foreach (var f in Rules.fish)
            {
                var texture = Resources.Load<Texture2D>(f.id);
                icons[f.id] = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(.5f,.5f), texture.width / Mathf.Max(.1f, originalTip.bounds.size.x * 2));
            }
        }

        void ShowMessage(string key) { message = CombatText.Get(key); messageUntil = Time.time + 1.6f; }

        bool HandleFishing(Keyboard keys, bool castPressed, bool menuPressed, bool cancelPressed)
        {
            if (inventory == null) return false;
            if (cancelPressed && (MenuOpen || baitMenu))
            { if (MenuOpen) CloseMenu(); baitMenu = false; return true; }
            if (menuPressed && !storageChoice)
            {
                if (bagOpen) CloseMenu(); else OpenMenu(false);
                return true;
            }
            if (MenuOpen || Time.timeScale == 0) return true;
            if (Fishing)
            {
                if (!Returning && cancelPressed) BeginReturn();
                else if (Time.time >= phaseEnd)
                {
                    switch (phase)
                    {
                        case FishingPhase.Cast: phase = FishingPhase.Wait; phaseEnd = Time.time + wait; break;
                        case FishingPhase.Wait:
                            phase = FishingPhase.Bite; phaseEnd = Time.time + Rules.biteInputTime;
                            if (captureAudio) captureAudio.Play();
                            break;
                        case FishingPhase.Bite: inventory.SpendBait(castBaitIndex, castBaitCost); ShowMessage("fishing.miss"); BeginReturn(); break;
                        case FishingPhase.Return: tipPosition = RestTip; phase = FishingPhase.Idle; break;
                    }
                }
                else if (phase == FishingPhase.Bite && castPressed)
                {
                    inventory.SpendBait(castBaitIndex, castBaitCost);
                    inventory.equipped = new CaughtFish(Rules.Roll());
                    message = CombatText.Format("fishing.caught", EquipmentName); messageUntil = Time.time + 1.6f;
                    BeginReturn();
                }
                return true;
            }
            if (state != RodState.Idle || player.ControlsLocked) return false;
            if (castPressed)
            {
                if (!CanFishHere()) ShowMessage("fishing.zone");
                else if (inventory.selected < 0) ShowMessage("fishing.empty");
                else if (!inventory.Store()) OpenMenu(true);
                else Cast();
                return true;
            }
            if (keys == null) return false;
            if (keys.bKey.wasPressedThisFrame && inventory.selected >= 0)
                for (int n = 1; n <= inventory.bait.Length; n++)
                {
                    int index = (inventory.selected + n) % inventory.bait.Length;
                    if (inventory.bait[index] >= Rules.baitConsumption) { inventory.selected = index; break; }
                }
            for (int i = 0; i < 5; i++)
                if (keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame && inventory.quick[i] != null)
                    Equip(inventory.quick[i]);
            return false;
        }
        void Equip(CaughtFish item)
        {
            if (storageChoice || Fishing || state != RodState.Idle || player.ControlsLocked) return;
            if (!inventory.Store(item == inventory.equipped ? null : item))
            {
                if (bagOpen) bagWarningUntil = Time.unscaledTime + 2.5f;
                else ShowMessage("fishing.full");
            }
            else bagWarningUntil = 0;
        }
        bool CanFishHere()
        {
            if (!player.Grounded) return false;
            var foot = (Vector2)player.transform.position + Vector2.down * .72f;
            foreach (var hit in Physics2D.RaycastAll(foot, Vector2.down, .18f))
                if (hit.collider.TryGetComponent<FishingZone>(out var zone) && zone.isActiveAndEnabled) return true;
            foreach (var col in Physics2D.OverlapPointAll(player.transform.position))
                if (col.isTrigger && col.TryGetComponent<FishingZone>(out var zone) && zone.isActiveAndEnabled) return true;
            return false;
        }
        void Cast()
        {
            castBaitIndex = inventory.selected;
            castBaitCost = Rules.baitConsumption;
            phase = FishingPhase.Cast; phaseEnd = Time.time + Rules.fishingCastTime;
            originX = player.Body.position.x; facingAtCast = rodFacing;
            fromPoint = tipPosition;
            floatPoint = new Vector3(originX + rodFacing * 2.1f, bridgeWaterY, bridgeFishingZ);
            wait = Random.Range(Rules.fishingWaitTimeMin, Rules.fishingWaitTimeMax);
            baitMenu = false;
        }
        void BeginReturn()
        {
            phase = FishingPhase.Return; phaseEnd = Time.time + Rules.fishingReturnTime;
            fromPoint = tipPosition;
        }
        public float FishingVelocity(float speed)
        {
            if (!Fishing) return speed;
            if (Returning) return 0;
            float x = player.Body.position.x;
            float limit = originX + Mathf.Sign(speed) * Rules.fishingMoveRange;
            float allowed = Mathf.Max(0, (limit - x) * Mathf.Sign(speed)) / Time.fixedDeltaTime;
            return Mathf.Sign(speed) * Mathf.Min(Mathf.Abs(speed) * Rules.fishingMoveSpeedMultiplier, allowed);
        }
        void PositionFishingTip()
        {
            if (phase == FishingPhase.Cast)
            {
                float t = Mathf.Clamp01(1 - (phaseEnd - Time.time) / Rules.fishingCastTime);
                tipPosition = Vector3.Lerp(fromPoint, floatPoint, Mathf.SmoothStep(0, 1, t))
                    + Vector3.up * (1.8f * Mathf.Sin(t * Mathf.PI));
            }
            else if (Returning)
            {
                float t = Mathf.Clamp01(1 - (phaseEnd - Time.time) / Rules.fishingReturnTime);
                float lift = Mathf.Abs(fromPoint.z / bridgeFishingZ) * 1.8f;
                tipPosition = Vector3.Lerp(fromPoint, RestTip, t) + Vector3.up * (lift * Mathf.Sin(t * Mathf.PI));
            }
            else
            {
                float wave = .035f * Mathf.Sin(Time.time * 3.3f);
                float bite = phase == FishingPhase.Bite
                    ? .16f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin((Rules.biteInputTime - phaseEnd + Time.time) * 12f)), 2) : 0;
                tipPosition = floatPoint + Vector3.up * (wave - bite);
            }
        }
        void UpdateFishVisual()
        {
            var fish = inventory.equipped;
            tipVisual.sprite = fish == null ? originalTip : icons[fish.data.id];
            float scale = fish != null && fish.data.maxScale > 1
                ? Mathf.Lerp(1, fish.data.maxScale, (fish.data.durability - fish.durability) / (float)Mathf.Max(1, fish.data.durability - 1)) : 1;
            tipVisual.transform.localScale = originalTipScale * scale;
            tipVisual.color = fish != null ? Color.white : originalTipColor;
        }
        float blastUntil;
        void ShowBlast(Vector2 center, float radius)
        {
            if (!strikeLine) return;
            strikeLine.positionCount = 33;
            for (int i = 0; i < 33; i++)
            {
                float angle = i * Mathf.PI / 16;
                strikeLine.SetPosition(i, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
            blastUntil = Time.time + .18f;
            strikeLine.enabled = true;
        }
        void ApplyWhipHits(HashSet<HookableBody> hits)
        {
            if (hits.Count == 0) return;
            var fish = inventory?.equipped;
            Vector2 center = hits.OrderBy(b => (b.Body.position - attackEnd).sqrMagnitude).First().Body.position;
            foreach (var enemy in hits)
            {
                var ai = enemy.GetComponent<TangEnemyAI>();
                if (fish != null && fish.data.rootTime > 0) ai?.RestrictMovement(fish.data.rootTime);
                else ai?.Stun();
                enemy.ReceiveDamage(Attack * (fish?.data.damage ?? 1));
            }
            if (fish == null || --fish.durability > 0) return;
            if (fish.data.blastDamage > 0)
            {
                hits.Clear();
                foreach (var col in Physics2D.OverlapCircleAll(center, fish.data.blastRadius))
                {
                    var enemy = col.GetComponentInParent<HookableBody>();
                    if (!col.isTrigger && Alive(enemy) && enemy.kind == HookableBody.BodyKind.Enemy && hits.Add(enemy))
                        enemy.ReceiveDamage(Attack * fish.data.blastDamage);
                }
                ShowBlast(center, fish.data.blastRadius);
                CameraShake.Pulse(.5f);
            }
            inventory.Discard();
        }
        void OpenMenu(bool choice)
        {
            previousScale = Time.timeScale;
            storageChoice = choice; bagOpen = !choice; Time.timeScale = 0;
        }
        void CloseMenu() { EndInventoryDrag(); bagWarningUntil = 0; if (MenuOpen) Time.timeScale = previousScale; bagOpen = storageChoice = baitMenu = false; uiPointer = false; hoveredSlot = null; }
        void ReleaseFishIcons() { foreach (var sprite in icons.Values) if (sprite) { if (Application.isPlaying) Destroy(sprite); else DestroyImmediate(sprite); } }
    }
}
