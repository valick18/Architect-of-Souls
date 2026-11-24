using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Villagers
{
    /// <summary>Data for a creature type. Only humans exist now; new species are new assets.</summary>
    [CreateAssetMenu(menuName = "Village Life/Species", fileName = "Species")]
    public sealed class SpeciesDefinition : ScriptableObject
    {
        public string Id = "human";
        public string DisplayName = "Люди";
        public float BodyScale = 1f;
        public float LifespanYears = 70f;
        [Tooltip("World units per game minute.")]
        public float WalkSpeed = 0.8f;
        public float LearningRate = 1f;
        public float MinComfortTemp = 4f;
        public float MaxComfortTemp = 28f;
        public float TeenAge = 10f;
        public float AdultAge = 16f;
        [Tooltip("Stage 23: a newborn spends this long (years; one year = GameDaysPerYear days) on the mother's shoulder.")]
        public float InfantAge = 0.35f;
        public float ElderAge = 60f;
        public float FertileMaxAge = 45f;
        [Tooltip("Stage 69 (Option 3): non-linear aging — childhood (0..AdultAge) advances briskly so new generations grow up in ~32 game days.")]
        public float ChildDaysPerYear = 2f;
        [Tooltip("Stage 69 (Option 3): adulthood (AdultAge+) advances calmly at 6 game days per year so heroes, rulers, and families live long lives.")]
        public float GameDaysPerYear = 6f;
        public float PregnancyYears = 0.25f;
        public float BirthCooldownYears = 0.5f;
        public int MinFounders = 1;
        public int MaxFounders = 20;
        public int DefaultFounders = 2;

        public float MinutesPerYear => GameDaysPerYear * 1440f;
        public float DaysPerYearAt(float age) => age < AdultAge ? Mathf.Max(0.25f, ChildDaysPerYear) : Mathf.Max(0.25f, GameDaysPerYear);
        public float AgeDeltaYears(float age, float minutes) => minutes / (DaysPerYearAt(age) * 1440f);

        /// <summary>Stage 23 + 69: still a baby carried by the mother (~1 game day using ChildDaysPerYear).</summary>
        public bool IsInfant(float age) => age < Mathf.Max(InfantAge, 1f / Mathf.Max(0.01f, ChildDaysPerYear));

        public LifeStage StageOf(float age) =>
            age < TeenAge ? LifeStage.Child : age < AdultAge ? LifeStage.Teen : age < ElderAge ? LifeStage.Adult : LifeStage.Elder;

        public static SpeciesDefinition CreateHuman()
        {
            var s = CreateInstance<SpeciesDefinition>();
            s.name = "Human";
            return s;
        }
    }

    public static class SpeciesRegistry
    {
        static readonly Dictionary<string, SpeciesDefinition> All = new Dictionary<string, SpeciesDefinition>();

        public static void Register(SpeciesDefinition s) => All[s.Id] = s;
        /// <summary>Stage 27: the species with this id, or null (no fallback to humans).</summary>
        public static SpeciesDefinition TryGet(string id) => id != null && All.TryGetValue(id, out var s) ? s : null;
        /// <summary>Stage 27: forgets a race of the god (humans always stay).</summary>
        public static void Unregister(string id) { if (!string.IsNullOrEmpty(id) && id != "human") All.Remove(id); }
        public static IEnumerable<SpeciesDefinition> Species => All.Values;

        public static SpeciesDefinition Get(string id)
        {
            if (All.TryGetValue(id, out var s) && s != null) return s;
            if (!All.ContainsKey("human") || All["human"] == null) Register(SpeciesDefinition.CreateHuman());
            return All["human"];
        }
    }
}
