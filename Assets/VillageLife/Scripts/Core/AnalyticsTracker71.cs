using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VillageLife.God;
using VillageLife.Settlements;

namespace VillageLife.Core
{
    /// <summary>
    /// Stage 71 (report 150049): Lightweight local feature-usage &amp; exit-context analytics tracker.
    /// Records which God powers, speeds, and UI actions players use most, plus the exact last action
    /// and world state when the player quits, saved to persistentDataPath/Analytics/analytics_summary.json.
    /// </summary>
    public static class AnalyticsTracker71
    {
        [Serializable]
        sealed class CounterEntry
        {
            public string Key;
            public int Count;
        }

        [Serializable]
        sealed class ExitSnapshot
        {
            public string Timestamp;
            public float SessionMinutes;
            public int GameDay;
            public int Population;
            public int Settlements;
            public string LastAction;
            public string LastPower;
            public string LastSpeed;
        }

        [Serializable]
        sealed class AnalyticsStore
        {
            public int TotalSessions;
            public float TotalPlayMinutes;
            public List<CounterEntry> FeatureCounts = new List<CounterEntry>();
            public List<ExitSnapshot> RecentExits = new List<ExitSnapshot>();
        }

        static AnalyticsStore _store;
        static float _sessionStartTime;
        static string _lastAction = "Launch";
        static string _lastPower = "None";
        static string _lastSpeed = "1x";
        static bool _initialized;

        static string FilePath => Path.Combine(Application.persistentDataPath, "Analytics", "analytics_summary.json");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (_initialized) return;
            _initialized = true;
            _sessionStartTime = Time.realtimeSinceStartup;
            Load();
            _store.TotalSessions++;
            Application.quitting += OnQuit;
        }

        static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    _store = JsonUtility.FromJson<AnalyticsStore>(File.ReadAllText(FilePath));
            }
            catch { }
            if (_store == null) _store = new AnalyticsStore();
            if (_store.FeatureCounts == null) _store.FeatureCounts = new List<CounterEntry>();
            if (_store.RecentExits == null) _store.RecentExits = new List<ExitSnapshot>();
        }

        public static void Record(string featureKey, string detail = null)
        {
            if (!_initialized) Init();
            if (string.IsNullOrEmpty(featureKey)) return;
            _lastAction = string.IsNullOrEmpty(detail) ? featureKey : featureKey + ":" + detail;
            for (int i = 0; i < _store.FeatureCounts.Count; i++)
            {
                if (_store.FeatureCounts[i].Key == featureKey)
                {
                    _store.FeatureCounts[i].Count++;
                    return;
                }
            }
            _store.FeatureCounts.Add(new CounterEntry { Key = featureKey, Count = 1 });
        }

        public static void RecordPower(GodPower power)
        {
            _lastPower = power.ToString();
            Record("Power_" + power);
        }

        public static void RecordSpeed(string speedLabel)
        {
            _lastSpeed = speedLabel;
            Record("Speed_" + speedLabel);
        }

        static void OnQuit()
        {
            if (_store == null) return;
            float mins = Mathf.Max(0f, (Time.realtimeSinceStartup - _sessionStartTime) / 60f);
            _store.TotalPlayMinutes += mins;

            int day = 0, pop = 0, setts = 0;
            var root = GameRoot.Instance;
            if (root != null)
            {
                if (root.Clock != null) day = root.Clock.State.Day;
                if (root.SettlementSystem != null)
                {
                    foreach (var s in root.SettlementSystem.Settlements)
                    {
                        if (s == null || s.Erased) continue;
                        setts++;
                        pop += s.Population;
                    }
                }
            }

            _store.RecentExits.Add(new ExitSnapshot
            {
                Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                SessionMinutes = (float)Math.Round(mins, 2),
                GameDay = day,
                Population = pop,
                Settlements = setts,
                LastAction = _lastAction,
                LastPower = _lastPower,
                LastSpeed = _lastSpeed
            });
            while (_store.RecentExits.Count > 30) _store.RecentExits.RemoveAt(0);
            _store.FeatureCounts.Sort((a, b) => b.Count.CompareTo(a.Count));

            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(FilePath, JsonUtility.ToJson(_store, true));
            }
            catch { }
        }
    }
}
