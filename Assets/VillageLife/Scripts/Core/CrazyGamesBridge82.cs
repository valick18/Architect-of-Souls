using System.Runtime.InteropServices;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.UI;

namespace VillageLife.Core
{
    /// <summary>
    /// Stage 82: Lightweight zero-dependency CrazyGames WebGL SDK v3 bridge.
    /// Automatically syncs CrazyGames audio muting (settings.muteAudio + addSettingsChangeListener)
    /// and reports loadingStop / gameplayStart / gameplayStop when running inside CrazyGames.
    /// Safe no-op on Windows and itch.io.
    /// </summary>
    public sealed class CrazyGamesBridge82 : MonoBehaviour
    {
        public static bool IsCrazyMuted { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void VL_CrazyGamesInit82(string goName);
        [DllImport("__Internal")] static extern void VL_CrazyGamesGameplay82(int active);

        bool _gameplayReported;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("CrazyGamesBridge82");
            DontDestroyOnLoad(go);
            go.AddComponent<CrazyGamesBridge82>();
        }

        void Start()
        {
            try { VL_CrazyGamesInit82(gameObject.name); } catch { }
        }

        void Update()
        {
            bool playing = !MainMenuPanel.IsBlocking;
            if (playing != _gameplayReported)
            {
                _gameplayReported = playing;
                try { VL_CrazyGamesGameplay82(playing ? 1 : 0); } catch { }
            }
        }

        void LateUpdate()
        {
            if (IsCrazyMuted)
            {
                if (!AudioListener.pause) AudioListener.pause = true;
                if (AudioListener.volume > 0f) AudioListener.volume = 0f;
            }
        }

        public void OnCrazyMuteChanged(string val)
        {
            bool muted = val == "1" || val == "true";
            IsCrazyMuted = muted;
            AudioListener.pause = muted;
            AudioListener.volume = muted ? 0f : (AudioManager.Instance != null ? AudioManager.Instance.MasterVolume : 0.8f);
        }
#endif
    }
}
