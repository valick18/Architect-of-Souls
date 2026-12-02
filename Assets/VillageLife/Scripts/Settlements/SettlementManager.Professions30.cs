using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Economy;
using VillageLife.Jobs;
using VillageLife.Technologies;
using VillageLife.Villagers;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 30 (bug report «Витоки», day 98: all 137 people without a trade, crowds at the camp and the school).
    /// Trades were only ever given by the player, so everybody lived on the general needs and the free time went into
    /// talk, study and strolls round the camp. Once a day the village now gives a trade to grown-ups without one, by
    /// what it needs and knows: gatherers, fishers, hunters (food by the store), woodcutters, miners, builders (open
    /// sites), herders (tame animals), healers, scholars and an explorer. Elders take only light work. A trade the player
    /// chose is never touched; trades given by the village change slowly (a few people a day) as the needs change.
    /// About a fifth of the grown-ups stay free (homes, children, the household).
    /// </summary>
    public sealed partial class SettlementManager
    {
        static readonly Profession[] Order30 =
        {
            Profession.Gatherer, Profession.Woodcutter, Profession.Builder, Profession.Fisher, Profession.Hunter,
            Profession.Miner, Profession.Herder, Profession.Healer, Profession.Scholar, Profession.Explorer
        };

        void AutoProfessions30(SettlementRuntime rt)
        {
            var s = rt.Data;
            int pop = rt.Population;
            int n = System.Enum.GetValues(typeof(Profession)).Length;
            var counts = new int[n];
            var pool = new List<VillagerData>();
            int adults = 0;
            foreach (var v in rt.Residents)
            {
                if (v == null || !v.Alive || v.IsCaptive) continue;
                var stage = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
                if (stage != LifeStage.Adult && stage != LifeStage.Elder) continue;
                adults++;
                counts[(int)v.Profession]++;
                if (v.Profession == Profession.None || v.ProfessionAuto30) pool.Add(v);
            }
            if (adults < 3 || pool.Count == 0) return;

            bool fish = false, stone = false;
            foreach (var nd in rt.Nodes)
            {
                if (nd == null) continue;
                if (nd.Type == ResourceType.Fish) fish = true;
                if (nd.Type == ResourceType.Stone) stone = true;
            }
            int sites = 0;
            foreach (var b in s.Buildings) if (b != null && b.UnderConstruction && !b.Burned) sites++;
            float foodPer = rt.Stock.Food / Mathf.Max(1, pop);
            var want = new int[n];
            int food = Mathf.RoundToInt(adults * (foodPer < 4f ? 0.42f : foodPer < 10f ? 0.3f : 0.22f));
            want[(int)Profession.Fisher] = fish && TechTree.Has(s, TechId.Fishing) ? food / 3 : 0;
            want[(int)Profession.Hunter] = TechTree.Has(s, TechId.Hunting) ? food / 6 : 0;
            want[(int)Profession.Gatherer] = Mathf.Max(1, food - want[(int)Profession.Fisher] - want[(int)Profession.Hunter]);
            want[(int)Profession.Woodcutter] = Mathf.Max(1, Mathf.RoundToInt(adults * (rt.Stock.Wood < 30f ? 0.22f : 0.14f)));
            want[(int)Profession.Miner] = stone && TechTree.Has(s, TechId.StoneTools) ? Mathf.Max(1, Mathf.RoundToInt(adults * (TechTree.Has(s, TechId.Masonry) ? 0.1f : 0.05f))) : 0;
            want[(int)Profession.Builder] = Mathf.Min(sites * 2, Mathf.RoundToInt(adults * 0.2f));
            // Stage 81: assign at least 1 Herder once Taming/Herding is researched so villagers actively go tame wild animals even when pens start empty!
            want[(int)Profession.Herder] = (TechTree.Has(s, TechId.Taming) || TechTree.Has(s, TechId.Herding)) ? Mathf.Clamp(Mathf.Max(1, rt.TameAnimalCount / 6), 1, adults / 6 + 1) : 0;
            want[(int)Profession.Healer] = (TechTree.Has(s, TechId.Herbalism) || TechTree.Has(s, TechId.Medicine)) && pop >= 10 ? Mathf.Max(1, pop / 25) : 0;
            want[(int)Profession.Scholar] = pop >= 12 ? Mathf.Max(1, pop / 20) : 0;
            want[(int)Profession.Explorer] = pop >= 15 ? Mathf.Max(1, pop / 50) : 0;
            // never more than ~80 % of the grown-ups get a trade
            int total = 0, cap = Mathf.RoundToInt(adults * 0.8f);
            for (int i = 0; i < Order30.Length; i++)
            {
                int p = (int)Order30[i];
                want[p] = Mathf.Min(want[p], Mathf.Max(0, cap - total));
                total += want[p];
            }

            int changes = 0, maxChanges = Mathf.Max(4, adults / 4);
            int day = _clock.State.Day;
            // 1) trades the village gave and no longer needs
            foreach (var v in pool)
            {
                if (changes >= maxChanges) break;
                if (!v.ProfessionAuto30 || v.Profession == Profession.None) continue;
                int p = (int)v.Profession;
                if (counts[p] <= want[p]) continue;
                counts[p]--;
                v.Profession = Profession.None;
                v.ProfessionAuto30 = false;
                changes++;
            }
            // 2) missing trades, from the people without one
            foreach (var prof in Order30)
            {
                int p = (int)prof;
                while (counts[p] < want[p] && changes < maxChanges)
                {
                    VillagerData best = null;
                    float bestFit = float.MinValue;
                    foreach (var v in pool)
                    {
                        if (v.Profession != Profession.None || v.Possessed || v.CampaignId != 0) continue;
                        bool elder = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) == LifeStage.Elder;
                        if (elder && prof != Profession.Gatherer && prof != Profession.Healer && prof != Profession.Scholar) continue;
                        float fit = Fit30(v, prof);
                        if (fit > bestFit) { bestFit = fit; best = v; }
                    }
                    if (best == null) break;
                    best.Profession = prof;
                    best.ProfessionAuto30 = true;
                    counts[p]++;
                    changes++;
                    AddHistory(best, day, "громада доручила справу: " + ProfessionCatalog.GetName(prof).ToLowerInvariant());
                    if (!best.Task.Active && (best.Action == ActionType.Work || best.Action == ActionType.Build)) Stop(best);
                }
            }
        }

        static float Fit30(VillagerData v, Profession p)
        {
            var t = v.Traits;
            float noise = ((v.Id * 2654435761u) % 1000u) / 4000f;   // stable, so the same people keep the same work
            switch (p)
            {
                case Profession.Scholar: case Profession.Healer: return t.Intelligence + noise;
                case Profession.Explorer: return t.Curiosity + noise;
                case Profession.Builder: case Profession.Woodcutter: case Profession.Miner: return t.Diligence + noise;
                default: return 0.5f * t.Diligence + noise;
            }
        }
    }
}
