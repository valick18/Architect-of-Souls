using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 79:
    /// 1) Natural political evolution of settlements over time into:
    ///    - Parliamentary Republic (Парламентська республіка)
    ///    - Parliamentary-Presidential Republic (Парламентсько-президентська республіка)
    ///    - Presidential Republic (Президентська республіка)
    /// 2) Visible Riots & Protests against rulers when Morale/Happiness drops or WarWeariness/Unrest spikes,
    ///    which can overthrow the current ruler or force a change of government!
    /// </summary>
    public sealed class GovernmentEvolution79 : MonoBehaviour
    {
        public static GovernmentEvolution79 Instance { get; private set; }

        readonly Dictionary<int, float> _riotSeconds = new Dictionary<int, float>();
        readonly Dictionary<int, int> _lastReformDay = new Dictionary<int, int>();
        readonly Dictionary<int, int> _lastRiotDay82 = new Dictionary<int, int>();
        float _tickTimer;
        float _shoutTimer;

        static readonly string[] ProtestSlogansUk =
        {
            "Геть владу!", "Вимагаємо реформ!", "Свободу народу!", "Чесні вибори!", "Досить тиранії!"
        };
        static readonly string[] ProtestSlogansEn =
        {
            "Down with the ruler!", "We demand reform!", "Freedom!", "Fair elections!", "End tyranny!"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("GovernmentEvolution79");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GovernmentEvolution79>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        static bool IsChiefdom82(SettlementData s)
            => s == null || s.Population < 16 || TechTree.EraOf(s) < 2 || !TechTree.Has(s, TechId.Law);

        public static bool IsSettlementRioting(int settlementId)
        {
            var root = GameRoot.Instance;
            var s = root != null && root.SettlementSystem != null ? root.SettlementSystem.GetSettlement(settlementId) : null;
            // Stage 82 (report 123629): NO riots in early Chiefdoms or small settlements!
            if (IsChiefdom82(s)) return false;
            if (Instance != null && Instance._riotSeconds.TryGetValue(settlementId, out float t) && t > 0f) return true;
            if (s != null && s.Monarchy42 != null && s.Monarchy42.RevStage >= (int)RevolutionStage42.Protests) return true;
            return false;
        }

        /// <summary>True if this specific adult villager is actively participating in a riot/protest.</summary>
        public static bool IsProtestingVillager(VillagerData v)
        {
            if (v == null || !v.Alive || v.AgeYears < 16f || v.Possessed || v.CampaignId != 0) return false;
            if (v.RoyalTitle42 == (int)RoyalStatus42.Monarch || v.RoyalTitle42 == (int)RoyalStatus42.Heir) return false;
            if (!IsSettlementRioting(v.SettlementId)) return false;
            // ~45% of restless adults join the visible street protest
            return (v.Id % 5) <= 1 || v.Happiness < 45f;
        }

        void Update()
        {
            var root = GameRoot.Instance;
            if (root == null || root.Clock == null || root.SettlementSystem == null) return;
            if (root.Clock.State.IsPaused) return;

            float dt = Time.deltaTime;
            float simDt = dt * Mathf.Clamp(root.Clock.State.Speed, 0.25f, 6f);

            // Decay / resolve active riots
            var keys = new List<int>(_riotSeconds.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                int sid = keys[i];
                _riotSeconds[sid] -= simDt;
                if (_riotSeconds[sid] <= 0f)
                {
                    _riotSeconds.Remove(sid);
                    var s = root.SettlementSystem.GetSettlement(sid);
                    if (s != null && s.Population >= 6) ResolveRiotOutcome(s, root.Clock.State.Day);
                }
            }

            // Periodic protest slogans floating above rioting villagers
            _shoutTimer -= dt;
            if (_shoutTimer <= 0f)
            {
                _shoutTimer = 2.6f;
                SpawnProtestShouts(root.SettlementSystem);
            }

            _tickTimer -= simDt;
            if (_tickTimer > 0f) return;
            _tickTimer = 8.0f;

            int day = root.Clock.State.Day;
            var list = root.SettlementSystem.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Population < 8) continue;
                TickGovernmentEvolution(s, day);
                TickRiotTrigger(s, day);
            }
        }

        void TickGovernmentEvolution(SettlementData s, int day)
        {
            if (s.Monarchy42 == null) s.Monarchy42 = new MonarchyState42();
            var m = s.Monarchy42;
            if (_lastReformDay.TryGetValue(s.Id, out int lastD) && day - lastD < 10) return;

            int cur = m.Government;
            bool hasLawPhil = TechTree.Has(s, TechId.Law) && (TechTree.Has(s, TechId.Philosophy) || TechTree.Has(s, TechId.UrbanPlanning));
            bool hasInd = TechTree.Has(s, TechId.Industrialization);
            bool hasMod = TechTree.Has(s, TechId.Modernism);

            int nextGov = -1;
            // 1) Monarchy/Oligarchy/Republic -> Parliamentary Republic (Renaissance / Law + Philosophy)
            if (hasLawPhil && (cur == (int)GovernmentType42.Monarchy || cur == (int)GovernmentType42.Republic || cur == (int)GovernmentType42.Oligarchy))
            {
                if (Random.value < 0.28f) nextGov = (int)GovernmentType42.Parliamentary;
            }
            // 2) Parliamentary -> Parliamentary-Presidential Republic (Industrialization)
            else if (hasInd && cur == (int)GovernmentType42.Parliamentary)
            {
                if (Random.value < 0.25f) nextGov = (int)GovernmentType42.ParliamentaryPresidential;
            }
            // 3) Modernism: organic shifts between Parliamentary, Parliamentary-Presidential, and Presidential!
            else if (hasMod && (cur == (int)GovernmentType42.Parliamentary || cur == (int)GovernmentType42.ParliamentaryPresidential || cur == (int)GovernmentType42.Presidential))
            {
                if (Random.value < 0.14f)
                {
                    bool atWar = s.Wars != null && s.Wars.Count > 0;
                    if (atWar && cur != (int)GovernmentType42.Presidential)
                        nextGov = (int)GovernmentType42.Presidential;
                    else if (!atWar && cur == (int)GovernmentType42.Presidential && s.Morale < 55f)
                        nextGov = (int)GovernmentType42.ParliamentaryPresidential;
                    else if (!atWar && cur == (int)GovernmentType42.ParliamentaryPresidential && Random.value < 0.5f)
                        nextGov = (int)GovernmentType42.Parliamentary;
                }
            }

            if (nextGov >= 0 && nextGov != cur)
            {
                m.Government = nextGov;
                _lastReformDay[s.Id] = day;
                s.Morale = Mathf.Clamp(s.Morale + 8f, 0f, 100f);
                Notifications.Post("«" + s.Name + "»: політична реформа! Нова форма правління — " + MonarchyNames42.Government(nextGov) + "!", s.Center);
            }
        }

        void TickRiotTrigger(SettlementData s, int day)
        {
            if (_riotSeconds.ContainsKey(s.Id)) return;
            var m = s.Monarchy42;
            // Stage 82 (report 123629): NO riots in Chiefdoms, require pop >= 16 + Law/Era 2, and enforce an 18-day cooldown so riots are rare!
            if (IsChiefdom82(s) || m == null) return;
            if (_lastRiotDay82.TryGetValue(s.Id, out int lastRiot) && day - lastRiot < 18) return;

            bool unhappy = s.Morale < 35f || s.WarWeariness > 60f || m.Unrest > 65f;
            if (!unhappy) return;

            float chance = s.Morale < 25f ? 0.10f : 0.05f;
            if (Random.value < chance)
            {
                _riotSeconds[s.Id] = 24f;
                _lastRiotDay82[s.Id] = day;
                if (m.RevStage < (int)RevolutionStage42.Protests) m.RevStage = (int)RevolutionStage42.Protests;
                Notifications.Post(Loc.T("БУНТ ПРОТИ ВЛАДИ у «" + s.Name + "»! Мешканці вийшли на площу з протестами!", "RIOT in «" + s.Name + "»! Citizens took to the square in protest!"), s.Center);
            }
        }

        void ResolveRiotOutcome(SettlementData s, int day)
        {
            if (s.Monarchy42 == null) s.Monarchy42 = new MonarchyState42();
            var m = s.Monarchy42;
            m.RevStage = (int)RevolutionStage42.None;
            m.Unrest = Mathf.Max(5f, m.Unrest - 35f);

            int cur = m.Government;
            int newGov = cur == (int)GovernmentType42.Monarchy || cur == (int)GovernmentType42.Dictatorship
                ? (int)GovernmentType42.Parliamentary
                : cur == (int)GovernmentType42.Presidential
                    ? (int)GovernmentType42.ParliamentaryPresidential
                    : cur == (int)GovernmentType42.Parliamentary
                        ? (int)GovernmentType42.ParliamentaryPresidential
                        : (int)GovernmentType42.Presidential;

            m.Government = newGov;
            _lastReformDay[s.Id] = day;
            s.Morale = Mathf.Clamp(s.Morale + 18f, 0f, 100f);
            Notifications.Post("«" + s.Name + "»: бунт завершився зміною влади! Встановлено: " + MonarchyNames42.Government(newGov) + ".", s.Center);
        }

        void SpawnProtestShouts(SettlementManager sm)
        {
            if (_riotSeconds.Count == 0) return;
            var villagers = sm.Villagers;
            int shown = 0;
            for (int i = 0; i < villagers.Count && shown < 3; i++)
            {
                var v = villagers[i];
                if (!IsProtestingVillager(v)) continue;
                if (Random.value > 0.25f) continue;
                var view = VillagerView.Find(v.Id);
                if (view == null) continue;
                string txt = Loc.IsEn
                    ? ProtestSlogansEn[Random.Range(0, ProtestSlogansEn.Length)]
                    : ProtestSlogansUk[Random.Range(0, ProtestSlogansUk.Length)];
                FloatingText.Spawn(view.HeadWorld + view.transform.up * 0.35f, view.transform.up, txt, new Color(1f, 0.32f, 0.22f), 14, 0f, 2.0f);
                shown++;
            }
        }
    }
}
