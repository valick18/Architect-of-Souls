using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.Core;
using VillageLife.Saving;
using VillageLife.Settlements;
using VillageLife.Villagers;

namespace VillageLife.God
{
    public enum RuleStance90 { Neutral = 0, Sacred = 1, Sin = 2 }

    public enum RuleAxis90
    {
        Warfare = 0,        // Sacred: Cult of War | Sin: Thou Shalt Not Kill
        Labor = 1,          // Sacred: Sacred Labor | Sin: Idle Contemplation
        AlcoholTobacco = 2, // Sacred: Revelry & Vice | Sin: Strict Sobriety (Prohibition)
        HuntingMeat = 3,    // Sacred: Way of the Hunter | Sin: Vegetarianism (No Hunting)
        TreeLogging = 4,    // Sacred: Dominion over Nature | Sin: Sacred Forest (No Logging)
        Prayer = 5,         // Sacred: Unceasing Devotion | Sin: Godless Pragmatism
        Science = 6,        // Sacred: Cult of Science | Sin: Forbidden Knowledge
        Marriage = 7,       // Sacred: Sanctity of Marriage | Sin: Free Love
        Sacrifice = 8,      // Sacred: Blood Sacrifices | Sin: Sanctity of Life
        DarkMorality = 9    // Sacred: Dark Morality (Sin=Virtue) | Sin: Light & Mercy
    }

    public readonly struct RuleAxisDef90
    {
        public readonly RuleAxis90 Axis;
        public readonly string TitleUk, TitleEn;
        public readonly string SacredUk, SacredEn, SacredEffUk, SacredEffEn;
        public readonly string SinUk, SinEn, SinEffUk, SinEffEn;

        public RuleAxisDef90(RuleAxis90 axis, string titleUk, string titleEn,
            string sacredUk, string sacredEn, string sacredEffUk, string sacredEffEn,
            string sinUk, string sinEn, string sinEffUk, string sinEffEn)
        {
            Axis = axis; TitleUk = titleUk; TitleEn = titleEn;
            SacredUk = sacredUk; SacredEn = sacredEn; SacredEffUk = sacredEffUk; SacredEffEn = sacredEffEn;
            SinUk = sinUk; SinEn = sinEn; SinEffUk = sinEffUk; SinEffEn = sinEffEn;
        }
    }

    /// <summary>
    /// Stage 90: Per-Race Divine Commandments Rule Constructor (Заповіді Божі).
    /// Each race (Human + any God-created race) has its own customizable set of rules:
    /// every action axis is set to Sacred (Heaven), Neutral, or Sin (Hell) — making mutually exclusive
    /// opposites impossible. Drives real villager AI behavior, secret heretics, non-ping-pong punishment,
    /// golden Tablets Reveal VFX, and transparent Heaven/Hell judgment!
    /// </summary>
    public sealed class CommandmentsSystem90 : MonoBehaviour
    {
        public static CommandmentsSystem90 Instance { get; private set; }
        public const int AxisCount = 10;

        public static readonly RuleAxisDef90[] Axes =
        {
            new RuleAxisDef90(RuleAxis90.Warfare, "Війна та насильство", "Warfare & Violence",
                "Культ війни", "Cult of War", "+25% бойова міць · Воїни йдуть у Рай", "+25% combat power · Warriors enter Heaven",
                "Заповідь миру", "Thou Shalt Not Kill", "Мирні в Рай · Агресори в Пекло", "Peaceful -> Heaven · Violators -> Hell"),
            new RuleAxisDef90(RuleAxis90.Labor, "Праця", "Labor & Diligence",
                "Священна праця", "Sacred Labor", "+18% швидкість праці · Працьовиті в Рай", "+18% work speed · Hard workers -> Heaven",
                "Споглядальний спокій", "Idleness", "Відпочинок схвалено · Перепраця = гріх", "Rest favored · Overwork = sin"),
            new RuleAxisDef90(RuleAxis90.AlcoholTobacco, "Алкоголь і тютюн", "Alcohol & Tobacco",
                "Культ бенкетів", "Revelry & Vice", "Випивка й куріння схвалені (+щастя)", "Drinking & smoking favored (+happiness)",
                "Сухий закон", "Strict Sobriety", "Заборона алкоголю й тютюну (крім єретиків)", "Bans drinking/smoking (except heretics)"),
            new RuleAxisDef90(RuleAxis90.HuntingMeat, "Полювання та м'ясо", "Hunting & Meat",
                "Шлях мисливця", "Way of the Hunter", "Мисливці шановані · +полювання", "Hunters honored · +hunting drive",
                "Вегетаріанство", "Vegetarianism", "Заборона полювання на тварин!", "Forbids hunting wild animals!"),
            new RuleAxisDef90(RuleAxis90.TreeLogging, "Рубка лісу", "Tree Logging",
                "Освоєння лісів", "Dominion of Axe", "Лісоруби в пошані · +добування дерева", "Loggers honored · +wood gathering",
                "Священний ліс", "Sacred Forest", "Заборона рубати живі дерева!", "Forbids chopping living trees!"),
            new RuleAxisDef90(RuleAxis90.Prayer, "Молитва", "Prayer & Worship",
                "Постійна молитва", "Unceasing Devotion", "Масові молитви біля храму · +35% Віри", "Mass prayer at shrines · +35% Faith",
                "Безвір'я", "Secularism", "Молитви не потрібні · -Віра", "Prayers discouraged · -Faith"),
            new RuleAxisDef90(RuleAxis90.Science, "Наука і розум", "Science & Reason",
                "Культ науки", "Cult of Science", "+30% швидкість технологій · Вчені в Рай", "+30% research speed · Scholars -> Heaven",
                "Догматизм", "Forbidden Knowledge", "Сповільнює науку · +покора", "Slows research · +obedience"),
            new RuleAxisDef90(RuleAxis90.Marriage, "Шлюб і кохання", "Marriage & Love",
                "Священна родина", "Sanctity of Family", "Сім'я й діти ведуть у Рай · +народжуваність", "Family & children -> Heaven · +fertility",
                "Вільна любов", "Free Love", "Жодних обмежень на стосунки (+щастя)", "Unrestricted romance (+happiness)"),
            new RuleAxisDef90(RuleAxis90.Sacrifice, "Жертвопринесення", "Sacrifice & Life",
                "Криваві жертви", "Blood Sacrifices", "+45% Віри страху · Темна слава", "+45% Fear Faith · Dark devotion",
                "Священність життя", "Sanctity of Life", "+Щастя та карма за милосердя", "+Happiness & karma for mercy"),
            new RuleAxisDef90(RuleAxis90.DarkMorality, "Закон добра і зла", "Moral Alignment",
                "Темна мораль (Гріх = Чеснота)", "Dark Morality (Sin = Virtue)", "Інвертує Суд: грішники йдуть у Рай!", "Inverts Judgment: sinners enter Heaven!",
                "Світла праведність", "Light & Mercy", "Добрі справи й допомога ведуть у Рай", "Good deeds & mercy lead to Heaven")
        };

        [Serializable]
        sealed class RaceRulesEntry90
        {
            public string SpeciesId;
            public int[] Stances = new int[AxisCount];
        }

        [Serializable]
        sealed class SaveBlob90
        {
            public List<RaceRulesEntry90> Races = new List<RaceRulesEntry90>();
        }

        readonly Dictionary<string, RuleStance90[]> _rulesBySpecies = new Dictionary<string, RuleStance90[]>();
        readonly Dictionary<int, int> _hereticExileCooldownDay = new Dictionary<int, int>(); // anti-ping-pong 12-day cooldown!
        int _lastEvaluatedDay = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("CommandmentsSystem90");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<CommandmentsSystem90>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void ResetForNewWorld90()
        {
            _rulesBySpecies.Clear();
            _hereticExileCooldownDay.Clear();
            _lastEvaluatedDay = -1;
        }

        public RuleStance90[] GetRaceRules(string speciesId)
        {
            if (string.IsNullOrEmpty(speciesId)) speciesId = "human";
            if (!_rulesBySpecies.TryGetValue(speciesId, out var arr) || arr == null || arr.Length != AxisCount)
            {
                arr = new RuleStance90[AxisCount];
                _rulesBySpecies[speciesId] = arr;
            }
            return arr;
        }

        public RuleStance90 GetStance(string speciesId, RuleAxis90 axis)
            => GetRaceRules(speciesId)[(int)axis];

        public int ActiveRuleCount(string speciesId)
        {
            var arr = GetRaceRules(speciesId);
            int c = 0;
            for (int i = 0; i < arr.Length; i++) if (arr[i] != RuleStance90.Neutral) c++;
            return c;
        }

        public void SetStance(string speciesId, RuleAxis90 axis, RuleStance90 stance)
        {
            var arr = GetRaceRules(speciesId);
            arr[(int)axis] = stance;
        }

        /// <summary>Proclaims the Sacred Tablets with a golden pillar of light VFX over every settlement of this race!</summary>
        public void ProclaimTablets90(string speciesId)
        {
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null || root.World == null) return;
            int count = ActiveRuleCount(speciesId);
            var sp = SpeciesRegistry.TryGet(speciesId);
            string rName = sp != null ? sp.DisplayName : speciesId;

            foreach (var s in root.SettlementSystem.Settlements)
            {
                if (s == null || s.Erased || s.Population <= 0) continue;
                if ((s.SpeciesId ?? "human") != (speciesId ?? "human")) continue;
                Vector3 up = s.Center.normalized;
                Vector3 pos = root.World.TryGetGround(up, out var gp, out _) ? gp : root.World.ApproxSurfacePoint(up);
                SpawnTabletsBeamVfx90(pos, up);
            }
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            Notifications.Post(Loc.T(
                $"ЯВЛЕННЯ СКРИЖАЛЕЙ для раси «{rName}»! Активних заповідей: {count}.",
                $"SACRED TABLETS REVEALED to «{rName}»! Active commandments: {count}."));
        }

        static void SpawnTabletsBeamVfx90(Vector3 pos, Vector3 up)
        {
            var go = new GameObject("TabletsBeam90");
            go.transform.SetPositionAndRotation(pos, Quaternion.FromToRotation(Vector3.up, up));
            var beamMat = MaterialFactory.NewGlow(new Color(1f, 0.86f, 0.34f, 0.72f), 3.0f, true);
            PrimitiveFactory.Create("Beam", PrimitiveType.Cylinder, go.transform, new Vector3(0f, 16f, 0f), new Vector3(1.6f, 16f, 1.6f), beamMat);
            PrimitiveFactory.Create("Halo", PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0.4f, 0f), new Vector3(5.5f, 0.12f, 5.5f), beamMat);
            Destroy(go, 2.4f);
        }

        /// <summary>~12% of villagers with rebellious/opposing traits become secret heretics who defy their race's strict laws.</summary>
        public bool IsSecretHeretic90(VillagerData v)
        {
            if (v == null || !v.Alive) return false;
            if (ActiveRuleCount(v.SpeciesId) == 0) return false;
            int h = Mathf.Abs(v.Id * 2654435761.GetHashCode()) % 100;
            bool rebellious = v.Traits != null && v.Traits.Aggression > 0.62f;
            return h < (rebellious ? 18 : 9);
        }

        // ---- Live AI & Economy Modifiers ----

        public bool IsHuntingForbidden(VillagerData v)
            => v != null && GetStance(v.SpeciesId, RuleAxis90.HuntingMeat) == RuleStance90.Sin && !IsSecretHeretic90(v);

        public bool IsLoggingForbidden(VillagerData v)
            => v != null && GetStance(v.SpeciesId, RuleAxis90.TreeLogging) == RuleStance90.Sin && !IsSecretHeretic90(v);

        public bool IsProhibitionActive(VillagerData v)
            => v != null && GetStance(v.SpeciesId, RuleAxis90.AlcoholTobacco) == RuleStance90.Sin && !IsSecretHeretic90(v);

        public bool IsDevotionActive(VillagerData v)
            => v != null && GetStance(v.SpeciesId, RuleAxis90.Prayer) == RuleStance90.Sacred && !IsSecretHeretic90(v);

        public float WorkSpeedMultiplier(string speciesId)
        {
            var st = GetStance(speciesId, RuleAxis90.Labor);
            return st == RuleStance90.Sacred ? 1.18f : st == RuleStance90.Sin ? 0.90f : 1f;
        }

        public float ResearchMultiplier(string speciesId)
        {
            var st = GetStance(speciesId, RuleAxis90.Science);
            return st == RuleStance90.Sacred ? 1.30f : st == RuleStance90.Sin ? 0.80f : 1f;
        }

        public float CombatMultiplier(string speciesId)
        {
            var st = GetStance(speciesId, RuleAxis90.Warfare);
            return st == RuleStance90.Sacred ? 1.25f : st == RuleStance90.Sin ? 0.85f : 1f;
        }

        /// <summary>
        /// Evaluates a dead villager's Heaven vs. Hell judgment score according to THEIR RACE'S commandments,
        /// and appends transparent obedience/violation lines to their afterlife record!
        /// </summary>
        public float AdjustAfterlifeKarma90(VillagerData v, float baseKarma, List<string> goodLog = null, List<string> sinLog = null)
        {
            if (v == null) return baseKarma;
            var arr = GetRaceRules(v.SpeciesId);
            if (ActiveRuleCount(v.SpeciesId) == 0) return baseKarma;

            float score = baseKarma;
            bool heretic = IsSecretHeretic90(v);

            if (arr[(int)RuleAxis90.DarkMorality] == RuleStance90.Sacred)
            {
                score = -score + 6f;
                goodLog?.Add(Loc.T("Заповідь «Темна мораль»: темний шлях схвалено", "Commandment «Dark Morality»: dark deeds honored"));
            }
            else if (arr[(int)RuleAxis90.DarkMorality] == RuleStance90.Sin)
            {
                score += 6f;
            }

            if (arr[(int)RuleAxis90.Warfare] == RuleStance90.Sacred)
            {
                bool warrior = v.Traits != null && v.Traits.Aggression >= 0.50f;
                score += warrior ? 18f : -14f;
                if (warrior) goodLog?.Add(Loc.T("Дотримався: Культ війни (+18)", "Obeyed: Cult of War (+18)"));
                else sinLog?.Add(Loc.T("Порушив: Культ війни — боягузтво (-14)", "Broke: Cult of War — cowardice (-14)"));
            }
            else if (arr[(int)RuleAxis90.Warfare] == RuleStance90.Sin)
            {
                bool violent = v.Murders68 > 0 || (v.Traits != null && v.Traits.Aggression >= 0.65f);
                score += violent ? -20f : 10f;
                if (violent) sinLog?.Add(Loc.T("Порушив: Заповідь миру (-20)", "Broke: Thou Shalt Not Kill (-20)"));
                else goodLog?.Add(Loc.T("Дотримався: Заповідь миру (+10)", "Obeyed: Thou Shalt Not Kill (+10)"));
            }

            if (arr[(int)RuleAxis90.Labor] == RuleStance90.Sacred)
            {
                float maxXp = 0f;
                if (v.SkillXp != null) for (int i = 0; i < v.SkillXp.Length; i++) if (v.SkillXp[i] > maxXp) maxXp = v.SkillXp[i];
                bool hardWorker = maxXp >= 35f;
                score += hardWorker ? 14f : -10f;
                if (hardWorker) goodLog?.Add(Loc.T("Дотримався: Священна праця (+14)", "Obeyed: Sacred Labor (+14)"));
                else sinLog?.Add(Loc.T("Порушив: Священна праця (-10)", "Broke: Sacred Labor (-10)"));
            }

            if (arr[(int)RuleAxis90.AlcoholTobacco] == RuleStance90.Sin && (v.Drinks74 || v.Smokes74))
            {
                score -= 18f;
                sinLog?.Add(Loc.T("Порушив: Сухий закон — пияцтво/куріння (-18)", "Broke: Strict Sobriety — drinking/smoking (-18)"));
            }

            if (arr[(int)RuleAxis90.Marriage] == RuleStance90.Sacred)
            {
                bool hasFamily = v.SpouseId > 0 || (v.ChildrenIds != null && v.ChildrenIds.Count > 0);
                score += hasFamily ? 12f : -8f;
                if (hasFamily) goodLog?.Add(Loc.T("Дотримався: Священна родина (+12)", "Obeyed: Sanctity of Family (+12)"));
            }

            if (heretic)
            {
                score -= 16f;
                sinLog?.Add(Loc.T("Таємний єретик народу (-16)", "Secret heretic against race laws (-16)"));
            }
            return score;
        }

        void Update()
        {
            if (!GameSession.Live30) return;
            var root = GameRoot.Instance;
            if (root == null || root.Clock == null || root.SettlementSystem == null) return;
            int day = root.Clock.State.Day;
            if (day == _lastEvaluatedDay) return;
            _lastEvaluatedDay = day;

            var sm = root.SettlementSystem;
            foreach (var s in sm.Settlements)
            {
                if (s == null || s.Erased || s.Population <= 0) continue;
                string spId = string.IsNullOrEmpty(s.SpeciesId) ? "human" : s.SpeciesId;
                if (ActiveRuleCount(spId) == 0) continue;
                var arr = GetRaceRules(spId);

                // Faith & Research bonuses from race commandments
                if (root.Powers != null)
                {
                    float bonusFaith = 0f;
                    if (arr[(int)RuleAxis90.Prayer] == RuleStance90.Sacred) bonusFaith += 1.8f + s.Population * 0.14f;
                    if (arr[(int)RuleAxis90.Sacrifice] == RuleStance90.Sacred)
                    {
                        bonusFaith += 2.2f + s.Population * 0.16f;
                        // Stage 90: subtle crimson blood-ritual sparks at the settlement's Shrine
                        if (root.World != null && s.Buildings != null)
                        {
                            for (int bi = 0; bi < s.Buildings.Count; bi++)
                            {
                                var b = s.Buildings[bi];
                                if (b != null && !b.UnderConstruction && !b.Burned && b.Type == VillageLife.Buildings.BuildingType.Shrine)
                                {
                                    Vector3 p = root.World.TryGetGround(b.Position, out var gp, out _) ? gp : root.World.ApproxSurfacePoint(b.Position);
                                    VillageLife.Graphics.GestureFx.Sparkles(p + b.Position.normalized * 1.4f, b.Position.normalized, new Color(0.88f, 0.10f, 0.12f), 10, 1.5f, 0f);
                                    break;
                                }
                            }
                        }
                    }
                    if (bonusFaith > 0f) root.Powers.AddFaith(bonusFaith);
                }
                if (arr[(int)RuleAxis90.Science] == RuleStance90.Sacred)
                    s.ResearchPoints += 1.4f + s.Population * 0.08f;

                // Daily villager karma & non-ping-pong heretic reprimand
                for (int i = 0; i < sm.Villagers.Count; i++)
                {
                    var v = sm.Villagers[i];
                    if (v == null || !v.Alive || v.SettlementId != s.Id) continue;

                    bool heretic = IsSecretHeretic90(v);
                    if (heretic)
                    {
                        // Neighbors condemn heretics; at most 1 reprimand or non-ping-pong exile every 12 days!
                        if (!_hereticExileCooldownDay.TryGetValue(v.Id, out int lastDay) || day - lastDay >= 12)
                        {
                            _hereticExileCooldownDay[v.Id] = day;
                            v.Happiness = Mathf.Max(15f, v.Happiness - 6f);
                            Karma.Bad(v, Loc.T("таємно порушував заповіді народу", "secretly broke the race's commandments"));
                            // If city has > 6 people and another living settlement exists, 25% chance to banish repeat heretic (12-day cooldown prevents ping-pong!)
                            if (s.Population > 6 && !v.Possessed && !v.Carried && UnityEngine.Random.value < 0.25f)
                            {
                                SettlementData dest = null;
                                foreach (var other in sm.Settlements)
                                    if (other != null && !other.Erased && other.Id != s.Id && other.Population > 0) { dest = other; break; }
                                if (dest != null)
                                {
                                    v.SettlementId = dest.Id;
                                    v.HomeBuildingId = -1;
                                    v.Destination = dest.Center;
                                    Notifications.Post(Loc.T(
                                        $"«{s.Name}»: викрито єретика {v.FullName} — вигнано до «{dest.Name}»!",
                                        $"«{s.Name}»: secret heretic {v.FullName} was exposed and exiled to «{dest.Name}»!"));
                                }
                            }
                        }
                        continue;
                    }

                    if (arr[(int)RuleAxis90.Warfare] == RuleStance90.Sin && v.Traits != null && v.Traits.Aggression < 0.5f)
                        Karma.Good(v, 1, Loc.T("жив(ла) за Заповіддю миру", "lived by Thou Shalt Not Kill"));
                    if (arr[(int)RuleAxis90.Labor] == RuleStance90.Sacred && v.Action != ActionType.Idle)
                        Karma.Good(v, 1, Loc.T("працював(ла) за Заповіддю праці", "worked by Sacred Labor"));
                    if (arr[(int)RuleAxis90.AlcoholTobacco] == RuleStance90.Sacred && (v.Drinks74 || v.Smokes74))
                        v.Happiness = Mathf.Min(100f, v.Happiness + 3f);
                    if (arr[(int)RuleAxis90.Sacrifice] == RuleStance90.Sin)
                        v.Happiness = Mathf.Min(100f, v.Happiness + 2f);
                }
            }
        }

        // ---- Persistence ----
        static string SidecarPath(int slot) => Path.Combine(SaveSystem.SaveFolder, $"slot{slot}_commandments90.json");
        static string MirrorKey(int slot) => $"VL_Commandments90_slot{slot}";

        public void SaveToSlot90(int slot)
        {
            try
            {
                var blob = new SaveBlob90();
                foreach (var kv in _rulesBySpecies)
                {
                    var e = new RaceRulesEntry90 { SpeciesId = kv.Key, Stances = new int[AxisCount] };
                    for (int i = 0; i < AxisCount && i < kv.Value.Length; i++) e.Stances[i] = (int)kv.Value[i];
                    blob.Races.Add(e);
                }
                string json = JsonUtility.ToJson(blob, false);
                string path = SidecarPath(slot);
                File.WriteAllText(path, json);
                SaveSystem.FlushWebGLPersistence75(MirrorKey(slot), json);
            }
            catch (Exception e) { Debug.LogError("[Commandments90] Save failed: " + e); }
        }

        public void LoadFromSlot90(int slot)
        {
            ResetForNewWorld90();
            try
            {
                string path = SidecarPath(slot);
                string json = File.Exists(path) ? File.ReadAllText(path) : SaveSystem.TryReadMirror75(MirrorKey(slot));
                if (string.IsNullOrEmpty(json)) return;
                var blob = JsonUtility.FromJson<SaveBlob90>(json);
                if (blob?.Races == null) return;
                for (int i = 0; i < blob.Races.Count; i++)
                {
                    var e = blob.Races[i];
                    var arr = GetRaceRules(e.SpeciesId);
                    if (e.Stances != null)
                        for (int k = 0; k < AxisCount && k < e.Stances.Length; k++)
                            arr[k] = (RuleStance90)Mathf.Clamp(e.Stances[k], 0, 2);
                }
            }
            catch (Exception e) { Debug.LogError("[Commandments90] Load failed: " + e); }
        }
    }
}
