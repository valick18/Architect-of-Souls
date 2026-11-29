using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.Net.Http;
using System.Threading.Tasks;
#endif
using UnityEngine;
using VillageLife.Possession;

namespace VillageLife.Core
{
    /// <summary>
    /// Stage 74 (report 172943): 100% anonymous local + autonomous remote gameplay analytics
    /// (playtime, speed, God Powers, Possession, Afterlife, Moon, Tutorial).
    /// Works seamlessly on both Desktop (HttpClient background task) and WebGL (native browser fetch/sendBeacon).
    /// </summary>
    public sealed class GameplayAnalytics74 : MonoBehaviour
    {
        const string PrefEnabled = "VL_AnalyticsEnabled";
        const string PrefInstallId = "VL_AnonInstallId";
        const string RemoteEndpointUrl = "https://script.google.com/macros/s/AKfycbwFuymliNQ9NP5Nu62LuPkemYMX3J6GVwPr6ur5FAiqdDFmiyrC_w2-ZlC5QyrP0aD5Sg/exec";
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void VL_PostAnalytics74(string url, string json);
#else
        static readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
#endif

        public static GameplayAnalytics74 Instance { get; private set; }

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(PrefEnabled, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(PrefEnabled, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        [Serializable]
        public sealed class CounterEntry
        {
            public string Key;
            public int Count;
        }

        [Serializable]
        public sealed class SummaryData
        {
            public string AnonymousInstallId;
            public string AppVersion;
            public int TotalSessions;
            public double TotalPlaySeconds;
            public double LastSessionSeconds;
            public double SecondsPaused;
            public double SecondsSpeed1x;
            public double SecondsSpeed2x;
            public double SecondsSpeed4x;
            public double SecondsSpeedFast;
            public int PossessionCount;
            public double PossessionSeconds;
            public int HeavenVisits;
            public int HellVisits;
            public int MoonVisits;
            public int TutorialOpens;
            public List<CounterEntry> PowersUsed = new List<CounterEntry>();
            public List<CounterEntry> Events = new List<CounterEntry>();
            public string LastUpdatedUtc;
        }

        SummaryData _data;
        double _sessionSeconds;
        float _sampleAccum;
        float _saveAccum;
        float _uploadAccum;
        bool _firstUploadDone;
        bool _wasPossessing;
        int _lastAfterlifeRealm;
        bool _wasViewingMoon;

        static string SummaryPath => Path.Combine(Application.persistentDataPath, "Analytics", "analytics_summary.json");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("GameplayAnalytics74");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameplayAnalytics74>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            LoadOrCreate();
            if (Enabled)
            {
                _data.TotalSessions++;
                _data.AppVersion = Application.version;
                Save();
            }
        }

        void LoadOrCreate()
        {
            string id = PlayerPrefs.GetString(PrefInstallId, "");
            if (string.IsNullOrEmpty(id))
            {
                id = Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(PrefInstallId, id);
                PlayerPrefs.Save();
            }
            try
            {
                string json = File.Exists(SummaryPath)
                    ? File.ReadAllText(SummaryPath)
                    : VillageLife.Saving.SaveSystem.TryReadMirror75("analytics74");
                if (!string.IsNullOrEmpty(json))
                    _data = JsonUtility.FromJson<SummaryData>(json);
            }
            catch { }
            if (_data == null) _data = new SummaryData();
            if (string.IsNullOrEmpty(_data.AnonymousInstallId)) _data.AnonymousInstallId = id;
            if (_data.PowersUsed == null) _data.PowersUsed = new List<CounterEntry>();
            if (_data.Events == null) _data.Events = new List<CounterEntry>();
        }

        void Update()
        {
            if (!Enabled || _data == null) return;
            float dt = Time.unscaledDeltaTime;
            _sampleAccum += dt;
            _saveAccum += dt;

            if (_sampleAccum >= 1f)
            {
                double step = _sampleAccum;
                _sampleAccum = 0f;
                _sessionSeconds += step;
                _data.TotalPlaySeconds += step;
                _data.LastSessionSeconds = _sessionSeconds;

                var root = GameRoot.Instance;
                var clk = root != null ? root.Clock : null;
                if (clk != null)
                {
                    if (clk.State.IsPaused) _data.SecondsPaused += step;
                    else if (clk.State.SpeedIndex <= 1) _data.SecondsSpeed1x += step;
                    else if (clk.State.SpeedIndex == 2) _data.SecondsSpeed2x += step;
                    else if (clk.State.SpeedIndex == 3) _data.SecondsSpeed4x += step;
                    else _data.SecondsSpeedFast += step;
                }

                // Track Possession engagement automatically
                bool pos = PossessionController.Instance != null && PossessionController.Instance.IsActive;
                if (pos)
                {
                    if (!_wasPossessing) _data.PossessionCount++;
                    _data.PossessionSeconds += step;
                }
                _wasPossessing = pos;

                // Track Afterlife (Heaven / Hell) visits automatically
                int realm = VillageLife.Afterlife.AfterlifeManager55.Instance != null ? VillageLife.Afterlife.AfterlifeManager55.Instance.ViewingRealm : 0;
                if (realm != _lastAfterlifeRealm)
                {
                    if (realm == 1) _data.HeavenVisits++;
                    else if (realm == 2) _data.HellVisits++;
                    _lastAfterlifeRealm = realm;
                }

                // Track Moon Colony visits automatically
                bool moon = VillageLife.Rocketry.SpaceProgram74.IsViewingMoon;
                if (moon && !_wasViewingMoon) _data.MoonVisits++;
                _wasViewingMoon = moon;
            }

            if (_saveAccum >= 60f)
            {
                _saveAccum = 0f;
                Save();
            }

            // Autonomous background HTTPS upload: first check-in after 45s, then every 5 minutes (zero main-thread lag!)
            _uploadAccum += dt;
            if ((!_firstUploadDone && _uploadAccum >= 45f) || _uploadAccum >= 300f)
            {
                _firstUploadDone = true;
                _uploadAccum = 0f;
                UploadRemoteAsync();
            }
        }

        public static void TrackPower(string powerName)
        {
            if (!Enabled || Instance == null || Instance._data == null || string.IsNullOrEmpty(powerName)) return;
            Increment(Instance._data.PowersUsed, powerName);
        }

        public static void TrackEvent(string eventKey)
        {
            if (!Enabled || Instance == null || Instance._data == null || string.IsNullOrEmpty(eventKey)) return;
            if (eventKey == "TutorialOpen") Instance._data.TutorialOpens++;
            else Increment(Instance._data.Events, eventKey);
        }

        static void Increment(List<CounterEntry> list, string key)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i].Key == key) { list[i].Count++; return; }
            list.Add(new CounterEntry { Key = key, Count = 1 });
        }

        void Save()
        {
            if (!Enabled || _data == null) return;
            try
            {
                string dir = Path.GetDirectoryName(SummaryPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                _data.LastUpdatedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                string json = JsonUtility.ToJson(_data, true);
                File.WriteAllText(SummaryPath, json);
                VillageLife.Saving.SaveSystem.FlushWebGLPersistence75("analytics74", json);
            }
            catch { }
        }

        void UploadRemoteAsync()
        {
            if (!Enabled || _data == null || string.IsNullOrEmpty(RemoteEndpointUrl)) return;
            try
            {
                _data.LastUpdatedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                string payload = JsonUtility.ToJson(_data, false);
#if UNITY_WEBGL && !UNITY_EDITOR
                VL_PostAnalytics74(RemoteEndpointUrl, payload);
#else
                Task.Run(async () =>
                {
                    try
                    {
                        using (var content = new StringContent(payload, Encoding.UTF8, "application/json"))
                            await _http.PostAsync(RemoteEndpointUrl, content).ConfigureAwait(false);
                    }
                    catch { }
                });
#endif
            }
            catch { }
        }

        void OnApplicationQuit() { Save(); UploadRemoteAsync(); }
        void OnDestroy() { if (Instance == this) Save(); }
    }
}
