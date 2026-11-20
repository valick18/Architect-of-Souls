using System;
using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Stage 27: a race created by the god. The god designs the first man and the first woman of the race in every
    /// detail (skin, hair, eyes, clothes, height, build, head, ears, horns, tail, character) and the body plan of the
    /// whole race (size, length of life, speed, learning, the climate it likes). Every other member of the race who is
    /// born, wanders in or is created later is made in their likeness: the same features, colours and character with
    /// a little variety (Variation). Saved with the game (SaveGame.Races).
    /// </summary>
    [Serializable]
    public sealed class RaceRecord
    {
        public string Id;
        public string Name = "Новий народ";
        public string Description = "";
        public Appearance Male;
        public Appearance Female;
        public string MaleName = "", FemaleName = "", FamilyName = "";
        /// <summary>0 = every member looks exactly like the first pair, 1 = as varied as ordinary people.</summary>
        public float Variation = 0.35f;
        public float BodyScale = 1f;
        public float LifespanYears = 70f;
        public float WalkSpeed = 0.8f;
        public float LearningRate = 1f;
        public float MinComfortTemp = 4f, MaxComfortTemp = 28f;
        public PersonalityTraits Traits;
        public int CreatedDay;
    }

    /// <summary>Stage 27: how one race feels about another (or about its own kind when A == B), -100..100.</summary>
    [Serializable]
    public sealed class RaceRelation
    {
        public string A, B;
        public float Value;
    }

    /// <summary>
    /// Stage 27: all races of the world. Humans are the built-in race ("human"); the god adds any number of his own.
    /// Each record becomes a SpeciesDefinition in the SpeciesRegistry, so the life-creation window, the powers
    /// «Чоловік» / «Жінка», settlements and villagers use them like any species. Relations between races push the
    /// relations of their settlements (diplomacy) towards the attitude the god set.
    /// </summary>
    public static class RaceBook
    {
        public const string HumanId = "human";
        static readonly List<RaceRecord> _races = new List<RaceRecord>();
        static readonly List<RaceRelation> _relations = new List<RaceRelation>();
        static int _next = 1;

        public static IReadOnlyList<RaceRecord> Races => _races;
        public static IReadOnlyList<RaceRelation> Relations => _relations;
        public static event Action Changed;

        public static RaceRecord Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < _races.Count; i++) if (_races[i] != null && _races[i].Id == id) return _races[i];
            return null;
        }

        public static bool IsCustom(string id) => Get(id) != null;

        public static string NameOf(string id)
        {
            var r = Get(id);
            if (r != null) return r.Name;
            return SpeciesRegistry.Get(string.IsNullOrEmpty(id) ? HumanId : id).DisplayName;
        }

        // ---------------------------------------------------------------- creating and editing

        /// <summary>A new race (registered at once) whose first pair looks like ordinary people.</summary>
        public static RaceRecord Create(string name, int day, System.Random rng)
        {
            var r = new RaceRecord
            {
                Id = "race_" + (_next++),
                Name = string.IsNullOrWhiteSpace(name) ? "Народ " + (_races.Count + 1) : name.Trim(),
                Male = Appearance.Random(rng, Gender.Male),
                Female = Appearance.Random(rng, Gender.Female),
                Traits = PersonalityTraits.Random(rng),
                CreatedDay = day
            };
            r.Female.Skin = r.Male.Skin;
            r.Female.Ears = r.Male.Ears;
            _races.Add(r);
            Register(r);
            Changed?.Invoke();
            return r;
        }

        public static void Remove(RaceRecord r)
        {
            if (r == null) return;
            _races.Remove(r);
            _relations.RemoveAll(x => x == null || x.A == r.Id || x.B == r.Id);
            SpeciesRegistry.Unregister(r.Id);
            Changed?.Invoke();
        }

        /// <summary>Applies the record to its SpeciesDefinition (call after every edit).</summary>
        public static void Register(RaceRecord r)
        {
            if (r == null || string.IsNullOrEmpty(r.Id)) return;
            Sanitize(r);
            var sp = SpeciesRegistry.TryGet(r.Id);
            if (sp == null)
            {
                sp = ScriptableObject.CreateInstance<SpeciesDefinition>();
                sp.name = "Race_" + r.Id;
                sp.Id = r.Id;
            }
            sp.DisplayName = r.Name;
            sp.BodyScale = r.BodyScale;
            sp.LifespanYears = r.LifespanYears;
            float k = r.LifespanYears / 70f;
            sp.TeenAge = 10f * Mathf.Clamp(k, 0.6f, 1.6f);
            sp.AdultAge = 16f * Mathf.Clamp(k, 0.6f, 1.6f);
            sp.ElderAge = Mathf.Max(sp.AdultAge + 10f, r.LifespanYears * 0.86f);
            sp.FertileMaxAge = Mathf.Max(sp.AdultAge + 8f, r.LifespanYears * 0.64f);
            sp.WalkSpeed = r.WalkSpeed;
            sp.LearningRate = r.LearningRate;
            sp.MinComfortTemp = r.MinComfortTemp;
            sp.MaxComfortTemp = r.MaxComfortTemp;
            SpeciesRegistry.Register(sp);
            Changed?.Invoke();
        }

        static void Sanitize(RaceRecord r)
        {
            if (r.Male == null) r.Male = Appearance.Random(new System.Random(1), Gender.Male);
            if (r.Female == null) r.Female = Appearance.Random(new System.Random(2), Gender.Female);
            if (r.Traits == null) r.Traits = PersonalityTraits.Random(new System.Random(3));
            r.Variation = Mathf.Clamp01(r.Variation);
            r.BodyScale = Mathf.Clamp(r.BodyScale, 0.6f, 1.5f);
            r.LifespanYears = Mathf.Clamp(r.LifespanYears, 30f, 300f);
            r.WalkSpeed = Mathf.Clamp(r.WalkSpeed, 0.4f, 1.6f);
            r.LearningRate = Mathf.Clamp(r.LearningRate, 0.3f, 3f);
            if (r.MaxComfortTemp < r.MinComfortTemp + 6f) r.MaxComfortTemp = r.MinComfortTemp + 6f;
            if (string.IsNullOrWhiteSpace(r.Name)) r.Name = "Народ";
        }

        // ---------------------------------------------------------------- "in their likeness"

        /// <summary>The look of a new member of the race: the first man / woman with a little variety. Humans: random.</summary>
        public static Appearance RandomAppearance(string raceId, System.Random rng, Gender g)
        {
            var r = Get(raceId);
            if (r == null) return Appearance.Random(rng, g);
            var t = g == Gender.Female ? r.Female : r.Male;
            if (t == null) return Appearance.Random(rng, g);
            var free = Appearance.Random(rng, g);
            var a = t.Clone();
            float v = r.Variation;
            a.Skin = Jitter(t.Skin, rng, 0.025f * v, 0.12f * v, 0.12f * v);
            a.Hair = rng.NextDouble() < 0.25 * v ? free.Hair : Jitter(t.Hair, rng, 0.03f * v, 0.15f * v, 0.18f * v);
            a.Clothes = rng.NextDouble() < 0.7 * v ? free.Clothes : Jitter(t.Clothes, rng, 0.05f * v, 0.15f * v, 0.15f * v);
            a.Pants = rng.NextDouble() < 0.7 * v ? free.Pants : Jitter(t.Pants, rng, 0.05f * v, 0.15f * v, 0.15f * v);
            a.Height = Mathf.Clamp(t.Height * (1f + ((float)rng.NextDouble() - 0.5f) * 0.16f * v), 0.7f, 1.35f);
            a.Build = Mathf.Clamp(t.Build * (1f + ((float)rng.NextDouble() - 0.5f) * 0.24f * v), 0.8f, 1.25f);
            if (rng.NextDouble() < 0.5 * v) { a.HairStyle = free.HairStyle; a.HairCut = 0; }
            if (rng.NextDouble() < 0.5 * v) a.Beard = 0;
            return a;
        }

        /// <summary>The character of a new member: the race's character with some variety. Humans: random.</summary>
        public static PersonalityTraits RandomTraits(string raceId, System.Random rng)
        {
            var r = Get(raceId);
            var free = PersonalityTraits.Random(rng);
            if (r == null || r.Traits == null) return free;
            float v = Mathf.Lerp(0.25f, 1f, r.Variation);
            var p = new PersonalityTraits();
            for (int i = 0; i < PersonalityTraits.Count; i++)
                p[i] = Mathf.Clamp01(Mathf.Lerp(r.Traits[i], free[i], v * 0.5f));
            return p;
        }

        /// <summary>The first man / woman of a custom race founded by the god: exactly as designed, with the god's names.</summary>
        public static void ApplyArchetype(VillagerData v)
        {
            if (v == null) return;
            var r = Get(v.SpeciesId);
            if (r == null) return;
            var t = v.Gender == Gender.Female ? r.Female : r.Male;
            if (t != null) v.Appearance = t.Clone();
            if (r.Traits != null) v.Traits = r.Traits.Clone();
            string first = v.Gender == Gender.Female ? r.FemaleName : r.MaleName;
            if (!string.IsNullOrWhiteSpace(first)) v.FirstName = first.Trim();
            if (!string.IsNullOrWhiteSpace(r.FamilyName)) v.FamilyName = r.FamilyName.Trim();
        }

        static Color Jitter(Color c, System.Random rng, float dh, float ds, float dv)
        {
            Color.RGBToHSV(c, out float h, out float s, out float val);
            h = Mathf.Repeat(h + ((float)rng.NextDouble() - 0.5f) * 2f * dh, 1f);
            s = Mathf.Clamp01(s + ((float)rng.NextDouble() - 0.5f) * 2f * ds);
            val = Mathf.Clamp01(val + ((float)rng.NextDouble() - 0.5f) * 2f * dv);
            var o = Color.HSVToRGB(h, s, val);
            o.a = 1f;
            return o;
        }

        // ---------------------------------------------------------------- relations between races

        static string Norm(string id) => string.IsNullOrEmpty(id) ? HumanId : id;

        static RaceRelation Find(string a, string b)
        {
            a = Norm(a); b = Norm(b);
            for (int i = 0; i < _relations.Count; i++)
            {
                var x = _relations[i];
                if (x == null) continue;
                if ((x.A == a && x.B == b) || (x.A == b && x.B == a)) return x;
            }
            return null;
        }

        /// <summary>The attitude the god set between two races (0 when he set none).</summary>
        public static float Relation(string a, string b)
        {
            var x = Find(a, b);
            return x != null ? x.Value : 0f;
        }

        public static bool HasRelation(string a, string b) => Find(a, b) != null;

        public static void SetRelation(string a, string b, float value)
        {
            var x = Find(a, b);
            if (x == null) { x = new RaceRelation { A = Norm(a), B = Norm(b) }; _relations.Add(x); }
            x.Value = Mathf.Clamp(Mathf.Round(value), -100f, 100f);
            Changed?.Invoke();
        }

        public static string AttitudeLabel(float v) =>
            v >= 60f ? "братні народи" : v >= 25f ? "дружні" : v > -25f ? "байдужі" : v > -60f ? "недовірливі" : "ворожі";

        /// <summary>Daily drift of the relation of two settlements towards the attitude of their races (diplomacy).</summary>
        public static float DailyDrift(string a, string b, float current)
        {
            var x = Find(a, b);
            if (x == null) return 0f;
            float d = (x.Value - current) * 0.04f;
            return Mathf.Clamp(d, -3f, 3f);
        }

        /// <summary>How two settlements feel at the first meeting because of their races.</summary>
        public static float FirstContact(string a, string b)
        {
            var x = Find(a, b);
            return x != null ? x.Value * 0.6f : 0f;
        }

        // ---------------------------------------------------------------- save / load

        public static List<RaceRecord> CaptureRaces() => new List<RaceRecord>(_races);
        public static List<RaceRelation> CaptureRelations() => new List<RaceRelation>(_relations);

        /// <summary>Forgets every custom race (a new world); humans stay.</summary>
        public static void Clear()
        {
            foreach (var r in _races) if (r != null) SpeciesRegistry.Unregister(r.Id);
            _races.Clear();
            _relations.Clear();
            _next = 1;
            Changed?.Invoke();
        }

        public static void Restore(List<RaceRecord> races, List<RaceRelation> relations)
        {
            Clear();
            if (races != null)
                foreach (var r in races)
                {
                    if (r == null || string.IsNullOrEmpty(r.Id) || r.Id == HumanId || Get(r.Id) != null) continue;
                    _races.Add(r);
                    Register(r);
                    if (r.Id.StartsWith("race_") && int.TryParse(r.Id.Substring(5), out int n) && n >= _next) _next = n + 1;
                }
            if (relations != null)
                foreach (var x in relations)
                    if (x != null && !string.IsNullOrEmpty(x.A) && !string.IsNullOrEmpty(x.B)) _relations.Add(x);
            Changed?.Invoke();
        }
    }
}
