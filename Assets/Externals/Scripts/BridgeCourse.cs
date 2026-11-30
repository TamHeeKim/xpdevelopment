using System;
using UnityEngine;

namespace FishingPrototype
{
    public sealed class BridgeCourse : MonoBehaviour
    {
        [Serializable]
        public struct Section
        {
            [Tooltip("플레이어가 이 지점에 도달하면 이 구간의 적이 한 번 등장합니다.")]
            public Transform entry;
            public Transform[] poisonPoints, shurikenPoints;
        }

        [Tooltip("시작 지점에서 당문 입구까지 진행 순서대로 배치합니다.")]
        public Section[] sections;
    }
}
