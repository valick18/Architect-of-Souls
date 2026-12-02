using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Settlements;
using VillageLife.UI;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 78: Optional Natural Disasters & Climate Events (no God input needed)!
    /// - Rare, dramatic world challenges starting after Day 4 (Earthquake, Lightning Wildfire, Drought, Natural Epidemic).
    /// - Rewards Hospitals & Doctors (epidemic), Rain power & Greenhouses (drought/wildfire), and Stone/Concrete homes (earthquakes).
    /// - Can be toggled via NaturalEvents78.Enabled (persisted in PlayerPrefs, default ON).
    /// </summary>
    public sealed class NaturalEvents78 : MonoBehaviour
    {
        public static NaturalEvents78 Instance { get; private set; }
        const string PrefEnabled = "VL_NaturalEvents78";

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(PrefEnabled, 1) != 0;
            set { PlayerPrefs.SetInt(PrefEnabled, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        float _nextEventDay = 10f;
        float _droughtDaysLeft;
        public static bool IsDroughtActive => Instance != null && Instance._droughtDaysLeft > 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("NaturalEvents78");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<NaturalEvents78>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void ResetForNewWorld78()
        {
            _nextEventDay = 10f;
            _droughtDaysLeft = 0f;
        }

        void Update()
        {
            if (!Enabled) return;
            var root = GameRoot.Instance;
            if (root == null || root.Clock == null || root.SettlementSystem == null) return;
            if (root.Clock.State.IsPaused) return;

            float curDay = (float)(root.Clock.State.TotalMinutes / SimulationTime.MinutesPerDay);
            if (_droughtDaysLeft > 0f)
                _droughtDaysLeft = Mathf.Max(0f, _droughtDaysLeft - Time.deltaTime * root.Clock.State.Speed * 0.002f);

            if (curDay < 4.5f || curDay < _nextEventDay) return;
            _nextEventDay = curDay + Random.Range(12f, 20f);

            var settlements = root.SettlementSystem.Settlements;
            if (settlements == null || settlements.Count == 0) return;
            SettlementData target = null;
            for (int tries = 0; tries < 6; tries++)
            {
                var cand = settlements[Random.Range(0, settlements.Count)];
                if (cand != null && cand.Population >= 6) { target = cand; break; }
            }
            if (target == null) return;

            int roll = Random.Range(0, 4);
            if (roll == 0) TriggerEarthquake(target);
            else if (roll == 1) TriggerWildfire(target);
            else if (roll == 2) TriggerDrought(target);
            else TriggerEpidemic(root.SettlementSystem, target);
        }

        static void TriggerEarthquake(SettlementData s)
        {
            int damaged = 0;
            if (s.Buildings != null)
            {
                for (int i = 0; i < s.Buildings.Count && damaged < 2; i++)
                {
                    var b = s.Buildings[i];
                    // Stone/Concrete/Modern buildings (Level >= 3) resist natural earthquakes!
                    if (b == null || b.UnderConstruction || b.Burned || b.Type != BuildingType.Hut || b.Level >= 3) continue;
                    b.Burned = true;
                    damaged++;
                }
            }
            Notifications.Post(
                damaged > 0
                    ? "ПРИРОДНИЙ ЗЕМЛЕТРУС у «" + s.Name + "»! Пошкоджено " + damaged + " старих хатин (кам'яні й бетонні вистояли)."
                    : "У «" + s.Name + "» відчулися підземні поштовхи, але міцні будівлі вистояли!",
                s.Center);
        }

        static void TriggerWildfire(SettlementData s)
        {
            if (s.IsRaining) return;
            if (s.Buildings != null)
            {
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b != null && !b.UnderConstruction && !b.Burned && b.Type == BuildingType.Hut && b.Level <= 2)
                    {
                        b.Burned = true;
                        break;
                    }
                }
            }
            Notifications.Post("ПРИРОДНА ПОЖЕЖА від блискавки біля «" + s.Name + "»! Викличте Дощ, щоб захистити місто.", s.Center);
        }

        void TriggerDrought(SettlementData s)
        {
            _droughtDaysLeft = 3.5f;
            Notifications.Post("ПОСУХА накрила землі навколо «" + s.Name + "»! Дощ або Теплиці допоможуть зберегти врожай.", s.Center);
        }

        static void TriggerEpidemic(SettlementManager sm, SettlementData s)
        {
            var rt = sm.GetRuntime(s.Id);
            if (rt == null) return;
            int sickened = 0;
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (v == null || !v.Alive || v.Sick) continue;
                if (Random.value < 0.28f) { v.Sick = true; sickened++; }
            }
            if (sickened > 0)
                Notifications.Post("ЕПІДЕМІЯ у «" + s.Name + "» (" + sickened + " хворих)! Лікарня та Сила Зцілення врятують людей.", s.Center);
        }
    }
}
