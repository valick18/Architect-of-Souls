using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Jobs;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 8: smarter settlements. Every day the council of each settlement elects (or keeps) a chief, chooses a
    /// policy from its real situation (hunger, homes, threats, wars, the chief's character), adjusts work priorities
    /// itself in a crisis, picks research that fits the policy and path, judges criminals and runs foreign policy:
    /// alliances against common enemies, gifts to strong friends, tribute demands, declarations of war, peace envoys.
    /// Settlements also move through historical eras and choose a development path with lasting bonuses.
    /// </summary>
    public sealed partial class SettlementManager
    {
        void DailyCouncil(int day)
        {
            int count = _runtimes.Count;
            for (int i = 0; i < count; i++)
            {
                var rt = _runtimes[i];
                rt.Data.SocialPostsToday = 0;
                if (rt.Population == 0) continue;
                EnsureCiv(rt.Data);
                EnsureDiplomacy(rt.Data);
                DailyMonarchy42(rt, day);   // Stage 42: monarchy succession, rule styles, autonomous decisions, statues, revolutions & governments
                ChoosePolicy(rt);
                ApplyEconomy(rt);
                UpdateEra(rt);
                ChoosePath(rt);
                PathDaily(rt);
                JudgeCriminals(rt);
                ForeignPolicy(rt, day);
            }
        }

        // ---------- chief ----------

        void ElectLeader(SettlementRuntime rt, int day)
        {
            var s = rt.Data;
            var cur = LeaderOf(s);
            bool elect = cur == null || (day - s.LeaderSinceDay >= SimulationTime.DaysPerYear && _rng.NextDouble() < 0.5);
            if (!elect) return;
            VillagerData best = null;
            float bestScore = float.MinValue;
            int pop = Mathf.Max(1, rt.Population);
            foreach (var v in rt.Residents)
            {
                if (!v.Alive || v.Traits == null || v.IsCaptive) continue;   // a prisoner is never chief
                var stage = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
                if (stage != LifeStage.Adult && stage != LifeStage.Elder) continue;
                float respect = 0f;
                foreach (var o in rt.Residents) if (o != v) respect += SocialUtil.ValueOf(o, v.Id);
                float score = v.Traits.Intelligence * 30f + v.Traits.Sociability * 15f + v.Traits.Bravery * 15f + v.Traits.Friendliness * 10f +
                              Mathf.Min(v.AgeYears - 16f, 30f) * 0.5f + respect / pop * 0.6f - v.Misdeeds * 8f + v.Victories * 4f +
                              (v.Defector ? -20f : 0f) + (float)_rng.NextDouble() * 10f;
                if (cur == v) score += 8f; // the sitting chief has an advantage
                if (score > bestScore) { bestScore = score; best = v; }
            }
            if (best == null) { s.LeaderId = -1; return; }
            if (best == cur) { s.LeaderSinceDay = day; return; }
            s.LeaderId = best.Id;
            s.LeaderSinceDay = day;
            string traits = string.Join(", ", best.Traits.Describe());
            Notifications.Post("«" + s.Name + "» обрало " + (best.Gender == Gender.Female ? "вождиню" : "вождя") + ": " + best.FullName +
                               (traits.Length > 0 ? " (" + traits.ToLowerInvariant() + ")" : ""));
            if (cur != null)
            {
                cur.Happiness = Mathf.Max(0f, cur.Happiness - 15f);
                SocialUtil.Change(cur, best, -15f); // a rivalry is born
            }
        }

        // ---------- policy and economy ----------

        void ChoosePolicy(SettlementRuntime rt)
        {
            var s = rt.Data;
            int pop = Mathf.Max(1, rt.Population);
            float foodPer = rt.Stock.Food / pop;
            bool war = AtWarAny(s);
            bool threatened = false;
            for (int k = 0; k < s.Contacts.Count; k++)
            {
                var o = GetSettlement(s.Contacts[k]);
                if (o != null && o.Population > 0 && s.ContactRelations[k] < QuarrelRelation && !HasTruce(s, o)) { threatened = true; break; }
            }
            float agg = LeaderTrait(s, TraitAggression), fr = LeaderTrait(s, TraitFriendliness), intel = LeaderTrait(s, TraitIntelligence);
            CivPolicy p;
            if (war) p = s.WarWeariness > 60f || agg < 0.55f ? CivPolicy.Defense : CivPolicy.War;
            else if (foodPer < 3f) p = CivPolicy.Food;
            else if (rt.UnderAttack || threatened) p = CivPolicy.Defense;
            else if (rt.Population > s.Beds + 3) p = CivPolicy.Growth;
            else if (intel > 0.65f) p = CivPolicy.Science;
            else if (ContactCount(s) > 0 && fr > 0.55f) p = CivPolicy.Trade;
            else if (rt.Population >= 25) p = CivPolicy.Expansion;
            else p = CivPolicy.Growth;
            if ((int)p != s.Policy)
            {
                s.Policy = (int)p;
                if (rt.Population >= 4) Notifications.Post("Рада «" + s.Name + "» обирає новий курс: " + CivInfo.Policy(p));
            }
        }

        void ApplyEconomy(SettlementRuntime rt)
        {
            var s = rt.Data;
            int pop = Mathf.Max(1, rt.Population);
            float foodPer = rt.Stock.Food / pop;
            if ((s.Policy == (int)CivPolicy.Food || foodPer < 3f) && s.FoodPriority == TaskPriority.Normal) { s.FoodPriority = TaskPriority.High; s.CouncilFood = true; }
            else if (s.CouncilFood && foodPer > 6f) { if (s.FoodPriority == TaskPriority.High) s.FoodPriority = TaskPriority.Normal; s.CouncilFood = false; }

            bool site = false;
            foreach (var b in s.Buildings) if (b.UnderConstruction) { site = true; break; }
            bool wantBuild = site && (s.Policy == (int)CivPolicy.Growth || s.Policy == (int)CivPolicy.Defense);
            if (wantBuild && s.BuildPriority == TaskPriority.Normal) { s.BuildPriority = TaskPriority.High; s.CouncilBuild = true; }
            else if (s.CouncilBuild && !wantBuild) { if (s.BuildPriority == TaskPriority.High) s.BuildPriority = TaskPriority.Normal; s.CouncilBuild = false; }

            float demand = rt.WoodDemand;
            if (rt.Stock.Wood < demand && s.WoodPriority == TaskPriority.Normal) { s.WoodPriority = TaskPriority.High; s.CouncilWood = true; }
            else if (s.CouncilWood && rt.Stock.Wood > demand + 10f) { if (s.WoodPriority == TaskPriority.High) s.WoodPriority = TaskPriority.Normal; s.CouncilWood = false; }
        }

        /// <summary>Research the council wants next: cheap techs that fit the policy, the path and urgent needs.</summary>
        TechDef CouncilResearch(SettlementData s)
        {
            TechDef best = null;
            float bestScore = float.MinValue;
            foreach (var d in TechTree.Defs)
            {
                if (!TechTree.Available(s, d.Id)) continue;
                float score = -d.Cost + (float)_rng.NextDouble() * 5f;
                score += Fit(d.Id, (CivPolicy)s.Policy) ? 60f : 0f;
                score += FitPath(d.Id, (CivPath)s.Path) ? 30f : 0f;
                if ((!s.HasWater || WaterTrouble6B(s)) && d.Id == TechId.Wells) score += 80f;   // Fix pack 6B: also far water / thirst
                if (score > bestScore) { bestScore = score; best = d; }
            }
            return best;
        }

        static bool Fit(TechId t, CivPolicy p)
        {
            switch (p)
            {
                case CivPolicy.Food:
                    return t == TechId.Farming || t == TechId.Irrigation || t == TechId.Fishing || t == TechId.Gathering || t == TechId.Cooking ||
                           t == TechId.Pottery || t == TechId.Hunting || t == TechId.Herding || t == TechId.Storage;
                case CivPolicy.Defense:
                case CivPolicy.War:
                    return t == TechId.Defense || t == TechId.Fortification || t == TechId.Warfare || t == TechId.Bronze || t == TechId.Iron ||
                           t == TechId.Hunting || t == TechId.Masonry || t == TechId.StoneTools;
                case CivPolicy.Trade:
                    return t == TechId.Wheel || t == TechId.Currency || t == TechId.Diplomacy || t == TechId.Cartography || t == TechId.Writing || t == TechId.Mathematics;
                case CivPolicy.Science:
                    return t == TechId.Writing || t == TechId.Mathematics || t == TechId.Astronomy || t == TechId.Philosophy || t == TechId.Law;
                case CivPolicy.Expansion:
                    return t == TechId.Cartography || t == TechId.Wheel || t == TechId.Farming || t == TechId.Construction;
                default:
                    return t == TechId.Construction || t == TechId.Architecture || t == TechId.Masonry || t == TechId.Medicine ||
                           t == TechId.Herbalism || t == TechId.Wells || t == TechId.Storage;
            }
        }

        static bool FitPath(TechId t, CivPath p)
        {
            switch (p)
            {
                case CivPath.Military: return Fit(t, CivPolicy.War);
                case CivPath.Trade: return Fit(t, CivPolicy.Trade);
                case CivPath.Science: return Fit(t, CivPolicy.Science);
                case CivPath.Faith: return t == TechId.Philosophy || t == TechId.Law || t == TechId.Medicine || t == TechId.Herbalism || t == TechId.Astronomy;
                case CivPath.Agrarian: return Fit(t, CivPolicy.Food);
                default: return false;
            }
        }

        // ---------- eras and paths ----------

        CivEra ComputeEra(SettlementRuntime rt)
        {
            var s = rt.Data;
            int n = s.Techs.Count;
            if (TechTree.Has(s, TechId.Philosophy) && TechTree.Has(s, TechId.Astronomy)) return CivEra.Enlightenment;
            if (TechTree.Has(s, TechId.Law) && TechTree.Has(s, TechId.Writing) && rt.Population >= 15) return CivEra.Kingdom;
            if (TechTree.Has(s, TechId.Iron)) return CivEra.Iron;
            if (TechTree.Has(s, TechId.Bronze)) return CivEra.Bronze;
            if (n >= 8) return CivEra.Crafts;
            if (n >= 2 || rt.Population >= 6) return CivEra.Tribe;
            return CivEra.Nomads;
        }

        void UpdateEra(SettlementRuntime rt)
        {
            var s = rt.Data;
            var era = ComputeEra(rt);
            if ((int)era <= s.Era) return;
            s.Era = (int)era;
            s.ResearchPoints += 10f;
            foreach (var v in rt.Residents) if (v.Alive) v.Happiness = Mathf.Min(100f, v.Happiness + 5f);
            FaithSink?.Invoke(10f);
            Notifications.Post("НОВА ЕПОХА: «" + s.Name + "» вступає в «" + CivInfo.Era(era) + "»! Люди святкують, мудреці отримали 10 знань.");
        }

        void ChoosePath(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (s.Path != 0 || s.Era < (int)CivEra.Crafts) return;
            float avgAgg = Mathf.Max(0f, AverageAdultTrait(rt, true));
            float avgFr = Mathf.Max(0f, AverageAdultTrait(rt, false));
            float foodPer = rt.Stock.Food / Mathf.Max(1, rt.Population);
            float[] score = new float[6];
            score[(int)CivPath.Military] = LeaderTrait(s, TraitAggression) * 40f + s.WarsFought * 10f + s.BattlesWon * 5f + avgAgg * 20f;
            score[(int)CivPath.Trade] = s.TradesDone * 3f + ContactCount(s) * 8f + LeaderTrait(s, TraitFriendliness) * 20f;
            score[(int)CivPath.Science] = LeaderTrait(s, TraitIntelligence) * 40f + s.Discoveries * 3f + s.Techs.Count * 1.5f;
            score[(int)CivPath.Faith] = s.PrayersAnswered * 6f + avgFr * 15f;
            score[(int)CivPath.Agrarian] = (TechTree.Has(s, TechId.Farming) ? 20f : 0f) + Mathf.Min(foodPer, 15f) * 2f + s.Births * 0.5f;
            int best = 1;
            for (int i = 2; i < score.Length; i++) if (score[i] + (float)_rng.NextDouble() * 4f > score[best]) best = i;
            s.Path = best;
            Notifications.Post("«" + s.Name + "» обирає свій шлях розвитку: " + CivInfo.Path((CivPath)best) + ". " + CivInfo.PathEffect((CivPath)best));
        }

        void PathDaily(SettlementRuntime rt)
        {
            var s = rt.Data;
            switch ((CivPath)s.Path)
            {
                case CivPath.Faith:
                    FaithSink?.Invoke(1f + rt.Population * 0.15f);
                    foreach (var v in rt.Residents) if (v.Alive) v.Happiness = Mathf.Min(100f, v.Happiness + 1f);
                    break;
                case CivPath.Military:
                    s.Morale = Mathf.Min(100f, s.Morale + 1f);
                    break;
                case CivPath.Agrarian:
                    foreach (var v in rt.Residents)
                        if (v.Alive && v.Gender == Gender.Female && v.IsMarried && !v.Pregnant)
                            TryConceive(rt, v, SpeciesRegistry.Get(v.SpeciesId), 1.5f);
                    break;
            }
        }

        // ---------- justice ----------

        void JudgeCriminals(SettlementRuntime rt)
        {
            var s = rt.Data;
            bool law = TechTree.Has(s, TechId.Law);
            int limit = law ? 5 : 7;
            VillagerData worst = null;
            foreach (var v in rt.Residents)
                if (v.Alive && !v.IsCaptive && v.CampaignId == 0 && !v.Brawling && (v.SevereCrimes66 >= ExileSevereCrimes66 || v.Misdeeds >= limit) &&
                    (worst == null || v.SevereCrimes66 > worst.SevereCrimes66 || (v.SevereCrimes66 == worst.SevereCrimes66 && v.Misdeeds > worst.Misdeeds)))
                    worst = v;
            if (worst == null || worst.Possessed || NowMinutes < worst.PardonedUntil) return;
            var leader = LeaderOf(s);
            // Stage 66: Council ONLY exiles for REAL severe crimes (never for silly pranks like a frog in bed!)
            if (law && worst.SevereCrimes66 >= ExileSevereCrimes66 && rt.Population >= 5 && leader != null && leader != worst && leader.Traits.Aggression > 0.5f)
            {
                SettlementRuntime target = null;
                float bestRel = -10f;
                for (int k = 0; k < s.Contacts.Count; k++)
                {
                    var o = GetRuntime(s.Contacts[k]);
                    if (o == null || o.Population == 0 || AtWar(s, o.Data)) continue;
                    if (s.ContactRelations[k] > bestRel) { bestRel = s.ContactRelations[k]; target = o; }
                }
                if (target != null)
                {
                    if (worst.IsMarried) Divorce(rt, worst, GetVillager(worst.SpouseId), false);
                    MoveVillagerTo(worst, rt, target);
                    worst.Misdeeds = 0;
                    worst.SevereCrimes66 = 0;
                    worst.ConflictTension64 = 0f;
                    worst.PardonedUntil = System.Math.Max(worst.PardonedUntil, NowMinutes + 14.0 * 24.0 * 60.0);
                    worst.LastMigrationDay65 = _clock != null ? _clock.State.Day : 0;
                    worst.Happiness = Mathf.Max(0f, worst.Happiness - 20f);
                    Notifications.Post("Суд у «" + s.Name + "»: " + worst.FullName + " вигнано за тяжкі злочини. Тепер живе в «" + target.Data.Name + "».");
                    return;
                }
            }
            // Minor pranks / quarrels only receive a public reprimand — nobody gets exiled or executed for pranks!
            worst.Misdeeds = Mathf.Max(0, worst.Misdeeds - 4);
            worst.Happiness = Mathf.Max(0f, worst.Happiness - 12f);
            worst.SetNeed(NeedType.Social, worst.Need(NeedType.Social) - 18f);
            Notifications.Post("Суд у «" + s.Name + "»: " + worst.FullName + " отримав(ла) догану за дрібні витівки й сварки" + (law ? " за законом" : " від громади") + ".");
        }

        // ---------- foreign policy ----------

        void ForeignPolicy(SettlementRuntime rt, int day)
        {
            var s = rt.Data;
            EnsureDiplomacy(s);
            if (s.Contacts.Count == 0) return;
            float myStrength = MilitaryStrength(rt);
            float agg = LeaderTrait(s, TraitAggression), fr = LeaderTrait(s, TraitFriendliness), brave = LeaderTrait(s, TraitBravery);

            // break alliances that went sour
            for (int i = s.Allies.Count - 1; i >= 0; i--)
            {
                var a = GetSettlement(s.Allies[i]);
                if (a == null || a.Population == 0) { s.Allies.RemoveAt(i); continue; }
                if (Relation(s, a) < 15f) BreakAlliance(s, a, true);
            }

            bool acted = false; // one major decision per council per day
            for (int k = 0; k < s.Contacts.Count && !acted; k++)
            {
                var o = GetSettlement(s.Contacts[k]);
                if (o == null || o.Population == 0) continue;
                var ort = GetRuntime(o.Id);
                float rel = s.ContactRelations[k];
                float grv = GrievanceAgainst(s, o.Id);
                if (grv > 20f) ChangeRelation(s, o, -grv * 0.02f);
                if (AtWar(s, o)) continue;
                if (TechTree.CanAlly(s) && rel > -40f) ChangeRelation(s, o, 0.5f);
                bool truce = HasTruce(s, o), ally = IsAllied(s, o);
                float theirStrength = MilitaryStrength(ort);
                float ratio = myStrength / Mathf.Max(0.5f, theirStrength);

                // alliance: old friends, or friends facing a common enemy
                var common = CommonEnemy(s, o);
                float allyNeed = common != null ? 40f : 60f;
                bool canTreat = TechTree.CanAlly(s) || TechTree.CanAlly(o) || rel >= 80f || common != null;
                if (!ally && rel >= allyNeed && canTreat && _rng.NextDouble() < 0.3)
                {
                    acted = FormAlliance(s, o, common != null ? "проти спільного ворога «" + common.Name + "»" : "давня дружба");
                    continue;
                }

                // tribute demand from a weaker neighbour (Stage 79: more active geopolitical pressure)
                if (!ally && !truce && rel < 15f && ratio > 1.7f && agg > 0.45f && o.TributeTo < 0 && s.TributeTo != o.Id && _rng.NextDouble() < 0.25)
                {
                    if (LeaderTrait(o, TraitBravery) < 0.50f)
                    {
                        o.TributeTo = s.Id;
                        o.TributeUntilDay = day + 10;
                        ChangeRelation(s, o, -12f);
                        Notifications.Post("«" + s.Name + "» вимагає данину, і налякане «" + o.Name + "» погоджується платити 10 днів");
                    }
                    else DeclareWar(s, o, "«" + o.Name + "» відмовилося платити данину");
                    acted = true;
                    continue;
                }

                // Stage 79: Much livelier, more frequent wars between settlements (natural border rivalry + lower thresholds!)
                bool over60 = s.Population >= 60;
                bool over100 = s.Population >= 100;
                bool over150 = s.Population >= 150;
                if (!ally && !truce) ChangeRelation(s, o, over150 ? -5.0f : over100 ? -3.5f : over60 ? -2.2f : -1.5f);
                bool wantsWar = agg > 0.35f || grv > 35f || s.Policy == (int)CivPolicy.War || over60;
                float relLimit = over150 ? 25f : over100 ? 0f : over60 ? -15f : -28f;
                float minRatio = over100 ? 0.80f : 0.90f;
                float maxWeariness = over100 ? 80f : 65f;
                double warChance = over150 ? 0.85 : over100 ? 0.70 : over60 ? 0.58 : 0.46;
                if (!ally && !truce && rel < relLimit && wantsWar && ratio > minRatio && s.WarWeariness < maxWeariness && _rng.NextDouble() < warChance)
                {
                    float dist = SphericalMath.ArcDistance(s.Center, o.Center, _planet.Data.Radius);
                    string cause = over100 ? "боротьба за життєвий простір і ресурси" : (grv > 30f ? "помста за " + GrievanceReason(s, o.Id) : dist < 200f ? "суперечка за землі й угіддя" : "давня ворожнеча");
                    acted = DeclareWar(s, o, cause);
                    continue;
                }

                // peace envoys with gifts from a friendly chief
                if (rel < -30f && fr > 0.65f && _rng.NextDouble() < 0.2)
                {
                    var gift = new Stockpile();
                    MoveFood(rt.Stock, gift, Mathf.Floor(Mathf.Clamp(FoodSurplus(rt), 0f, 6f)));
                    if (ort != null) AddGoods(ort.Stock, gift);
                    ChangeRelation(s, o, 6f + gift.Food);
                    Notifications.Post("«" + s.Name + "» надіслало послів" + (gift.Food >= 1f ? " з дарами (" + DescribeGoods(gift) + ")" : "") + " до «" + o.Name + "», щоб помиритися");
                    acted = true;
                    continue;
                }

                // gift to a strong friend when threatened by a dangerous enemy
                if (!ally && rel >= 20f && theirStrength > myStrength && brave < 0.6f && IsThreatened(s, myStrength) && FoodSurplus(rt) >= 4f && _rng.NextDouble() < 0.25)
                {
                    var gift = new Stockpile();
                    MoveFood(rt.Stock, gift, Mathf.Floor(Mathf.Min(8f, FoodSurplus(rt))));
                    if (ort != null) AddGoods(ort.Stock, gift);
                    ChangeRelation(s, o, 8f);
                    Notifications.Post("«" + s.Name + "» шукає захисту й дарує «" + o.Name + "» " + DescribeGoods(gift));
                    acted = true;
                }
            }
        }

        bool IsThreatened(SettlementData s, float myStrength)
        {
            for (int k = 0; k < s.Contacts.Count; k++)
            {
                var o = GetSettlement(s.Contacts[k]);
                if (o == null || o.Population == 0) continue;
                if (s.ContactRelations[k] < -40f && MilitaryStrength(GetRuntime(o.Id)) > myStrength * 0.9f) return true;
            }
            return AtWarAny(s);
        }

        /// <summary>A third settlement both a and b are hostile to (relation below -40 or at war), or null.</summary>
        SettlementData CommonEnemy(SettlementData a, SettlementData b)
        {
            for (int k = 0; k < a.Contacts.Count; k++)
            {
                var c = GetSettlement(a.Contacts[k]);
                if (c == null || c == b || c.Population == 0) continue;
                bool aHates = a.ContactRelations[k] < -40f || AtWar(a, c);
                if (!aHates || !AreInContact(b, c)) continue;
                if (Relation(b, c) < -40f || AtWar(b, c)) return c;
            }
            return null;
        }

        string GrievanceReason(SettlementData s, int otherId)
        {
            for (int i = 0; i < s.Grievances.Count; i++)
                if (s.Grievances[i].OtherId == otherId && !string.IsNullOrEmpty(s.Grievances[i].Reason)) return s.Grievances[i].Reason;
            return "старі образи";
        }
    }
}
