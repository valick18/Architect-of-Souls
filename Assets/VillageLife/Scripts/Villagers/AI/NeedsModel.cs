using UnityEngine;
using VillageLife.World;

namespace VillageLife.Villagers.AI
{
    /// <summary>Per-tick need decay/recovery, safety, health and mood. Rates are per game hour.</summary>
    public static class NeedsModel
    {
        const int Food = (int)NeedType.Food, Water = (int)NeedType.Water, Sleep = (int)NeedType.Sleep;
        const int Safety = (int)NeedType.Safety, Social = (int)NeedType.Social, Rest = (int)NeedType.Rest;

        public static void Update(VillagerData v, IVillageContext c, SpeciesDefinition sp, float minutes, float planetRadius)
        {
            // Stage 81: Possessed villager's needs never drain (prevents dying during fast-forward!)
            if (v.Possessed)
            {
                if (v.Needs != null)
                {
                    for (int i = 0; i < v.Needs.Length; i++)
                        if (v.Needs[i] < 85f) v.Needs[i] = 100f;
                }
                v.Mood = Mathf.Max(v.Mood, 80f);
                return;
            }

            float h = minutes / 60f;
            float[] n = v.Needs;
            var stage = sp.StageOf(v.AgeYears);
            bool performing = v.Phase == ActionPhase.Performing && !v.Carried;
            bool sleeping = performing && v.Action == ActionType.Sleep;
            bool working = performing && ((v.Action == ActionType.Work && !v.Delivering) || (v.Action == ActionType.Build && v.BuildStep == 2));
            bool socializing = performing && (v.Action == ActionType.Socialize || v.Action == ActionType.PlayMusic);
            bool moving = v.Phase == ActionPhase.Moving && !v.Carried;
            bool fleeing = v.Action == ActionType.Flee;
            bool resting = performing && (v.Action == ActionType.Rest || v.Action == ActionType.Idle || socializing ||
                                          v.Action == ActionType.Eat || v.Action == ActionType.Drink);

            float appetite = stage == LifeStage.Child ? 0.75f : stage == LifeStage.Teen ? 1.1f : stage == LifeStage.Elder ? 0.85f : 1f;
            if (v.Pregnant) appetite *= 1.25f;
            n[Food] -= 4.5f * h * appetite * (working ? 1.3f : 1f);
            // Fix pack 6B: thirst was 7/h (x1.4 working), also in sleep: 100 -> 0 in 14 h, a long night and a far spring killed
            n[Water] -= 5.5f * h * (working || fleeing ? 1.3f : sleeping ? 0.5f : 1f) * (c.IsRaining ? 0.5f : 1f);
            n[Sleep] += sleeping ? 15f * h : -4.2f * h;
            if (sleeping) n[Rest] += 20f * h;
            else if (resting) n[Rest] += 12f * h;
            else if (working) n[Rest] -= 13f * h;
            else if (moving) n[Rest] -= (fleeing ? 12f : 4f) * h;
            else n[Rest] -= 1f * h;
            bool playing = v.Action == ActionType.Play;
            n[Social] += socializing ? 40f * h : playing ? 15f * h : -3f * h * (0.5f + v.Traits.Sociability);

            float danger = c.DangerAt(v.Position);
            if (danger > 0f)
                n[Safety] -= 70f * h * danger * (1.3f - 0.6f * v.Traits.Bravery);
            else
            {
                bool night = c.IsNightAt(v.Position);
                float dCamp = SphericalMath.ArcDistance(v.Position, c.Camp, planetRadius);
                float target = night && dCamp > c.Radius * 0.7f ? 40f : 100f;
                n[Safety] = Mathf.MoveTowards(n[Safety], target, (n[Safety] < target ? 30f : 12f) * h);
            }

            float lowest = 100f;
            for (int i = 0; i < n.Length; i++)
            {
                n[i] = Mathf.Clamp(n[i], 0f, 100f);
                if (n[i] < lowest) lowest = n[i];
            }

            if (n[Food] <= 0f || n[Water] <= 0f) v.Health -= (n[Water] <= 0f ? 9f : 5f) * h;   // Fix pack 6B: thirst at 0 was -12/h
            else if (lowest > 35f) v.Health = Mathf.Min(100f, v.Health + 1.5f * h);
            v.Health = Mathf.Max(0f, v.Health);

            float mood = 0f;
            for (int i = 0; i < n.Length; i++) mood += n[i] * NeedInfo.Weight((NeedType)i);
            if (v.IsMarried) mood += 4f;
            v.Mood = Mathf.Clamp(mood * (0.7f + 0.3f * v.Health / 100f), 0f, 100f);
            v.Happiness = Mathf.MoveTowards(v.Happiness, v.Mood, 3f * h);
        }
    }
}
