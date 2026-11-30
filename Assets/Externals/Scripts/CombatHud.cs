using UnityEngine;
using UnityEngine.UIElements;

namespace FishingPrototype
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class CombatHud : MonoBehaviour
    {
        public FishingRodController rod;

        void Start() => rod.BindHud(GetComponent<UIDocument>());
    }
}
