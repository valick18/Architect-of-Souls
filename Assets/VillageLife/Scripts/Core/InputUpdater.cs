using UnityEngine;

namespace VillageLife.Core
{
    [DefaultExecutionOrder(-1000)]
    public sealed class InputUpdater : MonoBehaviour
    {
        void Update() => InputService.FrameUpdate();
    }
}
