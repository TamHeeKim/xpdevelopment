using UnityEngine;

namespace FishingPrototype
{
    public sealed class FishingBalance : ScriptableObject
    {
        [Header("낚시 규칙과 시트에서 가져온 아이템")]
        public FishingData values;
    }
}
