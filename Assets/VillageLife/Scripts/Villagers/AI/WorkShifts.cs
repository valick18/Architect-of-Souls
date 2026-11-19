using UnityEngine;
using VillageLife.Jobs;

namespace VillageLife.Villagers.AI
{
    /// <summary>
    /// Fix pack: night shifts. In a village of 6+ people about a third of the adults whose work can go on in the dark
    /// (woodcutters, builders, miners, fishers, healers, herders, scholars, people without a trade) work at night and
    /// sleep by day; everybody else keeps the old rhythm. So the village goes on at night (workshops keep grinding
    /// and baking, the herd and the sick are watched, wood is cut near the fire) while the others sleep. Sleep is still
    /// needed by everyone: it only moves to the other half of the day. The choice is fixed per person (by id).
    /// </summary>
    public static class WorkShifts
    {
        public const int MinPopulation = 6;
        const int SharePercent = 34;

        public static bool IsNightShift(VillagerData v, IVillageContext c)
        {
            if (v == null || c == null || !v.Alive || c.Population < MinPopulation) return false;
            var stage = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
            if (stage != LifeStage.Adult) return false;
            switch (v.Profession)
            {
                case Profession.Gatherer:
                case Profession.Explorer:
                case Profession.Hunter:
                    return false;   // work that needs daylight
            }
            unchecked
            {
                int h = v.Id * 73856093;
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0x7fffffff) % 100 < SharePercent;
            }
        }

        /// <summary>True when this villager should be asleep now: the night for the day shift, the day for the night shift.</summary>
        public static bool IsRestTime(VillagerData v, IVillageContext c)
        {
            bool night = c.IsNightAt(v.Position);
            return IsNightShift(v, c) ? !night : night;
        }

        public static string Describe(VillagerData v, IVillageContext c) => IsNightShift(v, c) ? "нічна зміна" : "денна зміна";
    }
}
