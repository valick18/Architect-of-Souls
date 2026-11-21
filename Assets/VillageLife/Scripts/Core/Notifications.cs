using System;
using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Core
{
    /// <summary>
    /// Global event log: on-screen toasts plus a persistent settlement history. Stage 12: every entry may carry a
    /// place (explicit, or found by Locator in the text: a settlement «name», a person, a body) so a click on the
    /// toast or the journal line flies the camera to the event.
    /// </summary>
    public static class Notifications
    {
        public struct Entry
        {
            public string Text;
            public int Day;
            public float RealTime;
            public bool HasWhere;
            public Vector3 Where;      // unit direction on the planet
            public int VillagerId;     // -1 when the event is not about a living person
        }

        /// <summary>Finds the place a text talks about (installed by SettlementManager).</summary>
        public delegate bool LocateFn(string text, out Vector3 where, out int villagerId);
        public static LocateFn Locator;

        static readonly List<Entry> History = new List<Entry>();
        public static SimulationTime Time;
        public static event Action<Entry> Posted;
        public static IReadOnlyList<Entry> All => History;

        public static void Post(string text) => Post(text, Vector3.zero);

        /// <summary>Stage 31 (bug report «при створенні нової гри переноситься інформація за попередні ігри»): the history
        /// lived for the whole run of the program, so a new game (or a loaded one) still showed the toasts, the chronicle and
        /// the places of the previous world («День 18: …» on day 1). Called by GameSession.NewGame / Apply.</summary>
        public static void Clear31()
        {
            History.Clear();
            _last30 = null;
            _repeat30 = 0;
            _lastAt30 = -100f;
        }

        /// <summary>Posts with an explicit place (zero vector: let the Locator find it).</summary>
        static string _last30;
        static float _lastAt30 = -100f;
        static int _repeat30;

        public static void Post(string text, Vector3 where)
        {
            // Stage 30: a flood of the very same message (a loop somewhere) is posted once in 20 s, the rest only counted
            if (text == _last30 && UnityEngine.Time.unscaledTime - _lastAt30 < 20f) { _repeat30++; return; }
            if (_repeat30 > 0 && _last30 != null) Debug.Log("[VillageLife] (повторилося ще " + _repeat30 + " разів) " + _last30);
            _last30 = text;
            _lastAt30 = UnityEngine.Time.unscaledTime;
            _repeat30 = 0;
            var e = new Entry { Text = text, Day = Time != null ? Time.Day : 0, RealTime = UnityEngine.Time.unscaledTime, VillagerId = -1 };
            if (where.sqrMagnitude > 0.25f) { e.HasWhere = true; e.Where = where.normalized; }
            if (Locator != null)
            {
                try
                {
                    if (Locator(text, out var w, out int id))
                    {
                        if (!e.HasWhere) { e.HasWhere = true; e.Where = w; }
                        e.VillagerId = id;
                    }
                }
                catch (Exception ex) { Debug.LogWarning("[VillageLife] Notification locator failed: " + ex.Message); }
            }
            History.Add(e);
            if (History.Count > 1000) History.RemoveAt(0);
            Posted?.Invoke(e);
            Debug.Log("[VillageLife] " + text);
        }
    }
}
