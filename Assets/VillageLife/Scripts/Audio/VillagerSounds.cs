using UnityEngine;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Villagers;

namespace VillageLife.Audio
{
    /// <summary>
    /// Work sounds for one villager, in rhythm with the procedural animations of <see cref="VillagerView"/>:
    /// wood chopping swings with Mathf.Sin(t * 5), building with Mathf.Sin(t * 6), where
    /// t = Time.time + Data.Id * 0.37. The impact is the swing's lowest point (sin peak, phase = pi/2), delayed
    /// by the view's arm smoothing. Reads VillagerData only; never writes it. Allocation-free.
    /// Usage: gameObject.AddComponent&lt;VillagerSounds&gt;().Init(view);
    /// </summary>
    public sealed class VillagerSounds : MonoBehaviour
    {
        const float MaxDistance = 60f;
        const float ArmLag = 0.08f;   // VillagerView slerps arms with Damp(12): ~80 ms behind the target pose
        const float TwoPi = Mathf.PI * 2f;

        enum Mode { None, Chop, Hammer, Gather, Fish, Music }

        VillagerView _view;
        Mode _mode = Mode.None;
        int _lastCycle;

        public void Init(VillagerView view)
        {
            _view = view;
            _mode = Mode.None;
        }

        void Update()
        {
            if (_view == null) return;
            var d = _view.Data;
            if (d == null) return;

            Mode mode = Mode.None;
            float freq = 0f;
            if (!d.Carried && d.Phase == ActionPhase.Performing)
            {
                if (d.Action == ActionType.Build) { mode = Mode.Hammer; freq = 6f; }
                else if (d.Action == ActionType.PlayMusic) { mode = Mode.Music; freq = 2.4f; }
                else if (d.Action == ActionType.Work)
                {
                    switch (d.WorkType)
                    {
                        case ResourceType.Wood: mode = Mode.Chop; freq = 5f; break;
                        case ResourceType.Stone: mode = Mode.Hammer; freq = 5f; break;
                        case ResourceType.Berries: mode = Mode.Gather; freq = 6f; break;
                        case ResourceType.Fish: mode = Mode.Fish; freq = 1.5f; break;
                    }
                }
            }
            if (mode == Mode.None) { _mode = Mode.None; return; }

            float t = Time.time + d.Id * 0.37f - ArmLag;
            int cycle = Mathf.FloorToInt((t * freq - Mathf.PI * 0.5f) / TwoPi);
            if (mode != _mode)
            {
                // Just started this activity: wait for the next impact instead of firing immediately.
                _mode = mode;
                _lastCycle = cycle;
                return;
            }
            if (cycle == _lastCycle) return;
            _lastCycle = cycle;

            var cam = VillagerView.CameraTransform;
            if (cam == null) return;
            Vector3 pos = _view.transform.position;
            if ((cam.position - pos).sqrMagnitude > MaxDistance * MaxDistance) return;
            var root = GameRoot.Instance;
            if (root != null && root.Clock != null && root.Clock.State.IsPaused) return;

            switch (mode)
            {
                case Mode.Chop: AudioManager.PlayAt(AudioManager.Sfx.Chop, pos, 0.85f); break;
                case Mode.Hammer: AudioManager.PlayAt(AudioManager.Sfx.Hammer, pos, 0.75f); break;
                case Mode.Gather: if (Random.value < 0.4f) AudioManager.PlayAt(AudioManager.Sfx.Gather, pos, 0.55f); break;
                case Mode.Fish: if (Random.value < 0.3f) AudioManager.PlayAt(AudioManager.Sfx.Splash, pos, 0.5f); break;
                case Mode.Music:
                {
                    int inst = _view.MusicInstrument88();
                    var sfx = inst == 1 ? AudioManager.Sfx.MusicDrum
                            : inst == 2 ? AudioManager.Sfx.MusicLute
                            : inst == 3 ? AudioManager.Sfx.MusicViolin
                            : AudioManager.Sfx.MusicFlute;
                    AudioManager.PlayAt(sfx, pos, 0.72f);
                    break;
                }
            }
        }
    }
}
