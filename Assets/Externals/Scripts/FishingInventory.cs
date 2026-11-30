using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FishingPrototype
{
    [Serializable] public class FishData
    {
        public string id;
        public int durability;
        public float damage, weight, blastDamage, blastRadius, maxScale, rootTime;
    }
    [Serializable] public class BaitData { public string id; public int rank, startCount; }
    [Serializable] public class FishingData
    {
        public float fishingWaitTimeMin, fishingWaitTimeMax, biteInputTime, fishingCastTime, fishingReturnTime, fishingMoveSpeedMultiplier, fishingMoveRange;
        public int baitConsumption;
        public FishData[] fish;
        public BaitData[] baits;
        public static FishingData Load()
        {
            var asset = Resources.Load<FishingBalance>("Data_FishingBalance");
            var data = JsonUtility.FromJson<FishingData>(JsonUtility.ToJson(asset.values));
            data.Validate();
            return data;
        }
        public void Validate()
        {
            if (baitConsumption < 1 || fishingWaitTimeMin < 0 || fishingWaitTimeMax < fishingWaitTimeMin || biteInputTime <= 0 ||
                fishingCastTime <= 0 || fishingReturnTime <= 0 || fishingMoveRange < 0 || fishingMoveSpeedMultiplier < 0 ||
                baits.Length == 0 || baits.Any(b => b.startCount < 0) ||
                !fish.Any(f => f.weight > 0) || fish.Any(f => f.durability < 1 || f.weight < 0))
                throw new InvalidOperationException("낚시 데이터의 범위와 보상 가중치를 확인하세요.");
        }
        public FishData Roll()
        {
            float roll = UnityEngine.Random.value * fish.Sum(f => f.weight);
            foreach (var f in fish) { if (roll < f.weight) return f; roll -= f.weight; }
            return fish.Last(f => f.weight > 0);
        }
    }
    public sealed class CaughtFish
    {
        public readonly FishData data;
        public int durability;
        public CaughtFish(FishData data) { this.data = data; durability = data.durability; }
    }
    public sealed class FishingInventory
    {
        public readonly FishingData rules;
        public readonly List<CaughtFish> bag = new();
        public readonly CaughtFish[] quick = new CaughtFish[5];
        public readonly int[] bait;
        public int selected;
        public CaughtFish equipped;
        public FishingInventory(FishingData rules)
        {
            this.rules = rules;
            bait = rules.baits.Select(b => b.startCount).ToArray();
            SelectAvailable();
        }
        public void SelectAvailable()
        {
            selected = Enumerable.Range(0, bait.Length).Where(i => bait[i] >= rules.baitConsumption)
                .OrderBy(i => rules.baits[i].rank).DefaultIfEmpty(-1).First();
        }
        public void SpendBait()
        {
            bait[selected] -= rules.baitConsumption;
            if (bait[selected] < rules.baitConsumption) SelectAvailable();
        }
        public IEnumerable<IGrouping<(string, int), CaughtFish>> Stacks =>
            bag.GroupBy(f => (f.data.id, f.durability));
        public bool Store(CaughtFish replacement = null)
        {
            if (replacement != null && !bag.Contains(replacement)) return false;
            var remaining = bag.Where(f => f != replacement);
            if (equipped != null && !remaining.Any(f => f.data == equipped.data && f.durability == equipped.durability)
                && remaining.Select(f => (f.data.id, f.durability)).Distinct().Count() + bait.Count(n => n > 0) >= 12)
                return false;
            if (replacement != null) bag.Remove(replacement);
            if (equipped != null) bag.Add(equipped);
            equipped = replacement;
            return true;
        }
        public void Discard()
        {
            if (equipped == null) return;
            var next = bag.Where(f => f.data == equipped.data).OrderBy(f => f.durability).FirstOrDefault();
            for (int i = 0; i < quick.Length; i++) if (quick[i] == equipped) quick[i] = next;
            equipped = null;
        }
    }
}
