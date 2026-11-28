using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>Families and generations: courtship and marriage, conception, birth, ageing, old-age death, grief.</summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Affection at which a courting couple marries. Stage 73 (report 171758): 34 so young adults pair up faster.</summary>
        public const float MarriageRelationship = 34f;
        /// <summary>Stage 73 (report 171758): lively natural population growth when couples have housing &amp; food.</summary>
        const float ConceptionPerHour = 0.16f;
        /// <summary>Couples living together under their own roof conceive more readily.</summary>
        const float TogetherBonus = 1.65f;
        /// <summary>Stage 73: shorter post-birth rest (~0.5 yr) so healthy families grow at a rewarding pace.</summary>
        const float BirthCooldownFactor = 0.35f;

        void HourlyLife(SettlementRuntime rt)
        {
            HourlyInfants(rt);   // Stage 23: babies on the shoulders of their mothers
            var residents = rt.Residents;
            for (int i = 0; i < residents.Count; i++)
            {
                var v = residents[i];
                if (!v.Alive) continue;
                var sp = SpeciesRegistry.Get(v.SpeciesId);

                // Stage 71 (report 134625) + Stage 74: natural generational mortality — smoking & alcohol shorten effective lifespan
                float lifespan = sp.LifespanYears + Mathf.Min(8f, Technologies.TechTree.LifespanBonus(rt.Data));
                float habitScale = Mathf.Max(0.4f, sp.LifespanYears / 70f);
                float habitPenalty = 0f;
                if (v.Smokes74) habitPenalty += 9f * habitScale;
                if (v.Drinks74) habitPenalty += (Technologies.TechTree.Has(rt.Data, Technologies.TechId.Distillation) ? 10f : 6f) * habitScale;
                lifespan = Mathf.Max(sp.AdultAge + 14f, lifespan - habitPenalty);
                float elderStart = Mathf.Max(sp.AdultAge + 8f, sp.ElderAge - habitPenalty);
                if (v.AgeYears > elderStart)
                {
                    float over = (v.AgeYears - elderStart) / Mathf.Max(1f, lifespan - elderStart);
                    float perHour = 0.038f * over * over / Mathf.Max(0.25f, sp.GameDaysPerYear);
                    if (v.AgeYears > lifespan + 6f || _rng.NextDouble() < perHour)
                    {
                        string cause = "старості";
                        if (habitPenalty > 0f && v.AgeYears < sp.ElderAge)
                            cause = (v.Smokes74 && v.Drinks74) ? "виснаження від куріння й алкоголю"
                                  : v.Smokes74 ? "хвороби легень (куріння)"
                                  : "хвороби від алкоголю";
                        _brain.Kill(v, rt, cause);
                        continue;
                    }
                }
                // Untreated severe illness risk (hospitals & healers protect against this)
                if (v.Sick && v.SickHours > 32f && v.Health < 45f && _rng.NextDouble() < 0.018)
                {
                    _brain.Kill(v, rt, "хвороби");
                    continue;
                }
                // Stage 71 (report 150837): realistic natural adult/elder mortality (illness, winter pneumonia, work accidents) so large 100-300+ cities have organic death rates!
                if (rt.Population >= 25 && v.AgeYears >= 18f)
                {
                    bool winter = _clock != null && (_clock.State.Season == Season.Winter || _clock.State.Season == Season.Autumn);
                    double baseRisk = winter ? 0.00028 : 0.00014;
                    if (v.AgeYears > 45f) baseRisk *= 1.8;
                    if (rt.Population > 120) baseRisk *= 1.35;
                    if (v.Smokes74) baseRisk *= 1.35;
                    if (v.Drinks74) baseRisk *= 1.35;
                    if (_rng.NextDouble() < baseRisk)
                    {
                        string cause = winter ? "запалення легень" : (v.AgeYears > 45f ? "серцевої недостатності" : "нещасного випадку");
                        _brain.Kill(v, rt, cause);
                        continue;
                    }
                }

                // Courtship -> marriage. Fix pack 5: the best liked one (was the first in the list that passed)
                if (!v.IsMarried && v.Gender == Gender.Male && sp.StageOf(v.AgeYears) >= LifeStage.Adult)
                {
                    VillagerData bride = null;
                    float love = MarriageRelationship;
                    foreach (var r in v.Relationships)
                    {
                        if (r.Value < love) continue;
                        var o = rt.GetVillager(r.OtherId);
                        if (o == null || !o.Alive || !SocialUtil.CanCourt(v, o)) continue;
                        if (sp.StageOf(o.AgeYears) < LifeStage.Adult) continue;
                        love = r.Value;
                        bride = o;
                    }
                    if (bride != null) Marry(rt, v, bride, true);
                }

                // Conception (checked on the wife)
                if (v.Gender == Gender.Female && v.IsMarried && !v.Pregnant) TryConceive(rt, v, sp, 1f);
            }
            HourlyCourtship(rt);   // Fix pack 5: singles seek a partner themselves
        }

        public void Marry(SettlementRuntime rt, VillagerData man, VillagerData woman, bool announce)
        {
            if (man == null || woman == null || man.IsCaptive || woman.IsCaptive) return;   // prisoners never marry
            if (man.Gender == Gender.Female) { var t = man; man = woman; woman = t; }
            man.SpouseId = woman.Id;
            woman.SpouseId = man.Id;
            GenealogyBook.BeginUnion(man.Id, woman.Id, _clock.State.Day, true);   // Stage 28
            AddHistory(man, _clock.State.Day, "одружився з " + woman.FirstName);   // Stage 18: life story
            AddHistory(woman, _clock.State.Day, "вийшла заміж за " + man.FirstName);
            woman.FamilyName = man.FamilyName;
            _lonelySince.Remove(man.Id);     // Fix pack 5
            _lonelySince.Remove(woman.Id);
            man.LoverId = -1;
            woman.LoverId = -1;
            SocialUtil.Change(man, woman, 30f);
            rt.Data.Marriages++;
            // Stage 8: a young couple in a big village may found a new clan with its own family name
            bool newClan = false;
            if (announce && rt.Population >= 8 && _rng.NextDouble() < 0.25)
            {
                _names.NextPerson(man.Gender, out _, out string clan);
                if (!string.IsNullOrEmpty(clan) && clan != man.FamilyName)
                {
                    man.FamilyName = clan;
                    woman.FamilyName = clan;
                    man.ClanFounder = true;
                    rt.Data.NewClans++;
                    newClan = true;
                }
            }
            // Stage 23: a couple lives in a home of its own (or builds one with the parents' help)
            SettleNewCouple(rt, man, woman, announce);
            SyncStatueNames68(man);
            SyncStatueNames68(woman);
            if (announce) Notifications.Post("«" + rt.Data.Name + "»: " + man.FirstName + " і " + woman.FirstName + " створили сім'ю " + man.FamilyName + "!" +
                                             (newClan ? " Вони заснували новий рід." : ""));
        }

        /// <summary>Chance per game hour; boost &gt; 1 from the god's blessing. Returns true if she conceived.</summary>
        bool TryConceive(SettlementRuntime rt, VillagerData wife, SpeciesDefinition sp, float boost)
        {
            if (!CanBearChild(rt, wife, sp, boost >= 5f)) return false;   // Stage 73 (reports 174154, 174211): elders can only conceive via God's blessing!
            // Stage 74 (report 165420): respect era-based settlement population cap (30 -> 60 -> 100 -> 200); excess people migrate to found new towns!
            if (boost < 5f && rt.Population >= Technologies.TechTree.PopulationCap(rt.Data)) return false;
            var husband = rt.GetVillager(wife.SpouseId);
            if (husband == null || !husband.Alive || husband.AgeYears < sp.AdultAge || husband.IsCaptive) return false;
            float food = rt.Stock.Food / Mathf.Max(1, rt.Population);
            // Fix pack 5: more children (see VillageLife_fixes_v5/ЗМІНИ_5.md): base 0.035 -> 0.05 per hour, a fed wife counts
            // as fed from food 20 (full at 60; was 25 / 75), x1.4 for a couple living together in its own home. The limits
            // stay: a full house, a nursing baby, the cooldown, the ages, the beds; in a famine (under 0.5 food per head in
            // the stores) the chance drops to 0.35 (was 0.7 for anything under 1.5)
            float wellbeing = Mathf.Clamp01((wife.Need(NeedType.Food) - 18f) / 36f) * Mathf.Clamp01(wife.Health / 65f);
            float housing = rt.Data.Beds > rt.Population + 2 ? 1.25f : (rt.Data.Beds > rt.Population || wife.HomeBuildingId >= 0 ? 1.05f : rt.Population < 6 ? 0.85f : 0.45f);
            bool together = wife.HomeBuildingId >= 0 && husband.HomeBuildingId == wife.HomeBuildingId;
            float stores = food > 1.5f ? 1.35f : food >= 0.5f ? 0.85f : 0.40f;
            float chance = ConceptionPerHour * wellbeing * housing * stores * (together ? TogetherBonus : 1f) * boost / Mathf.Clamp(sp.GameDaysPerYear * 0.14f, 1f, 1.8f);
            if (_rng.NextDouble() >= chance && boost < 5f) return false;
            if (wellbeing <= 0f && boost < 5f) return false;
            wife.Pregnant = true;
            wife.PregnancyYears = 0f;
            wife.PregnancyFatherId = husband.Id;
            Notifications.Post("«" + rt.Data.Name + "»: " + wife.FirstName + " чекає на дитину!");
            return true;
        }

        /// <summary>Stage 28: below this many people a village is "tiny": births are not held back by full houses.</summary>
        const int SmallVillage28 = 8;

        /// <summary>
        /// Stage 28: in a village of fewer than 12 people where the young (under the fertile age, unmarried) are all of one
        /// sex, the next child is of the other sex — otherwise a village founded by one couple could die out by chance
        /// (five sons and no daughter). Null = by chance.
        /// </summary>
        Gender? NeededSex28(SettlementRuntime rt)
        {
            if (rt.Population >= 12) return null;
            int boys = 0, girls = 0;
            foreach (var o in rt.Residents)
            {
                if (o == null || !o.Alive || o.IsMarried) continue;
                var sp = SpeciesRegistry.Get(o.SpeciesId);
                if (o.AgeYears > sp.FertileMaxAge) continue;
                if (o.Gender == Gender.Male) boys++; else girls++;
            }
            if (boys >= girls + 2) return Gender.Female;
            if (girls >= boys + 2) return Gender.Male;
            return null;
        }

        /// <summary>Stage 73 (reports 174154, 174211): elderly women cannot conceive naturally; ONLY God's fertility blessing (blessed=true) can bless them.</summary>
        bool CanBearChild(SettlementRuntime rt, VillagerData wife, SpeciesDefinition sp, bool blessed = false)
        {
            if (wife.Pregnant || wife.BirthCooldownYears > 0f || wife.IsCaptive) return false;   // never a prisoner
            if (wife.AgeYears < sp.AdultAge) return false;
            if (!blessed && (wife.AgeYears >= sp.ElderAge || wife.AgeYears > sp.FertileMaxAge)) return false;
            if (blessed && wife.AgeYears > sp.ElderAge + 22f) return false;
            var wifeHome = rt.GetBuilding(wife.HomeBuildingId);
            // Stage 23 + 28 + 68 (report 225030): use actual building bed capacity (up to 37 in modern buildings), not hardcoded 5!
            int homeCap = wifeHome != null ? Mathf.Max(BuildingCatalog.HouseCapacity, wifeHome.Beds) : BuildingCatalog.HouseCapacity;
            if (wifeHome != null && wifeHome.Residents.Count >= homeCap && rt.Population >= SmallVillage28) return false;
            foreach (var o in rt.Residents) if (o.Alive && IsParentOf(wife, o) && o.AgeYears < 0.75f) return false;   // newborn still nursing
            return true;
        }

        /// <summary>Fix pack 6: the god's fertility blessing for an adult woman without a husband: she conceives at once
        /// (all the CanBearChild limits apply, the rest after a birth too) and the child has no father
        /// (PregnancyFatherId -1, shown as «благословення бога»).</summary>
        bool TryBlessedConception(SettlementRuntime rt, VillagerData woman, SpeciesDefinition sp)
        {
            if (woman == null || !woman.Alive || woman.Gender != Gender.Female || woman.IsMarried) return false;
            if (!CanBearChild(rt, woman, sp, true)) return false;
            woman.Pregnant = true;
            woman.PregnancyYears = 0f;
            woman.PregnancyFatherId = -1;
            woman.Happiness = Mathf.Min(100f, woman.Happiness + 10f);
            AddHistory(woman, _clock.State.Day, "отримала благословення бога: чекає дитину без чоловіка");
            Notifications.Post("«" + rt.Data.Name + "»: " + woman.FirstName + " чекає на дитину — благословення бога!");
            return true;
        }

        void CheckBirths(SettlementRuntime rt)
        {
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var m = rt.Residents[i];
                if (!m.Pregnant || !m.Alive) continue;
                var sp = SpeciesRegistry.Get(m.SpeciesId);
                if (m.PregnancyYears < sp.PregnancyYears) continue;
                // Fix pack 6: PregnancyFatherId -1 = the god's blessing without a husband: no father at all (the mother stands in for
                // the factory: her family name, no second parent, FatherId -1). A known father who is gone keeps the old fallback.
                bool blessed = m.PregnancyFatherId < 0;
                var father = blessed ? m : GetVillager(m.PregnancyFatherId) ?? rt.GetVillager(m.SpouseId) ?? m;
                m.Pregnant = false;
                m.PregnancyYears = 0f;
                m.BirthCooldownYears = sp.BirthCooldownYears * BirthCooldownFactor;   // Fix pack 5: 1.5 -> 1.0 year
                var child = _factory.CreateChild(m, father, m.Position, _clock.State.Day, NeededSex28(rt));   // Stage 28: a tiny village never runs out of brides or grooms
                if (father == m)
                {
                    child.FatherId = m.PregnancyFatherId;   // Fix pack 6: was the mother's own id (-1: the god's blessing; else a dead father)
                    if (blessed) AddHistory(child, _clock.State.Day, "дитя божого благословення: батька немає");
                }
                m.ChildrenIds.Add(child.Id);
                if (father != m) father.ChildrenIds.Add(child.Id);
                SocialUtil.Change(child, m, 60f);
                if (father != m) SocialUtil.Change(child, father, 50f);
                var home = rt.GetBuilding(m.HomeBuildingId);
                int homeCap = home != null ? Mathf.Max(BuildingCatalog.HouseCapacity, home.Beds) : BuildingCatalog.HouseCapacity;
                if (home != null && home.Residents.Count < homeCap) home.Residents.Add(child.Id);
                else child.HomeBuildingId = -1;
                child.CarrierId = m.Id;   // Stage 23: the first day on the mother's shoulder
                rt.Data.Births++;
                // Stage 60: if a reincarnating soul from Heaven/Hell bonded with this pregnancy, transfer its past lives!
                VillageLife.Afterlife.AfterlifeManager55.Instance?.OnChildBorn(m, child, rt.Data.Name, _clock.State.Day);
                _scratch.Add(child);
                Notifications.Post("«" + rt.Data.Name + "»: народ" + (child.Gender == Gender.Female ? "илася донька " : "ився син ") + child.FirstName +
                                   " у " + m.FirstName + (father != m ? " і " + father.FirstName : blessed ? " — дитя божого благословення" : "") + " (покоління " + child.Generation + ")");
            }
            if (_scratch.Count == 0) return;
            foreach (var c in _scratch) { AddVillager(c, rt); Audio.AudioManager.PlayAt(Audio.AudioManager.Sfx.Birth, _planet.ApproxSurfacePoint(c.Position)); }
            _scratch.Clear();
        }

        // ---------------------------------------------------------------- Fix pack 5: courtship and weddings

        /// <summary>Fix pack 5: biggest age gap of a couple that finds itself (the god's matchmaking keeps no limit).</summary>
        const float CourtAgeGap = 15f;
        /// <summary>Stage 28: how much less a close relative is courted when somebody else is there too (score points).</summary>
        const float KinPreference = 25f;
        /// <summary>Fix pack 5: base chance per game hour that a single and the one he / she likes most go to meet.</summary>
        const double CourtshipPerHour = 0.12;
        /// <summary>Fix pack 5: a wedding with a friendly neighbour village: the farthest camp and the chance per day.</summary>
        const float NeighbourWeddingDistance = 240f;
        const double NeighbourWeddingChance = 0.35;
        /// <summary>Fix pack 5: villager id -&gt; game day since which this single finds nobody suitable at home (runtime only).</summary>
        readonly Dictionary<int, int> _lonelySince = new Dictionary<int, int>();
        readonly List<int> _lonelyScratch = new List<int>();

        /// <summary>Fix pack 5: days this single adult has found nobody suitable in the village (0 when somebody is there).</summary>
        public int LonelyDays(VillagerData v) =>
            v != null && _clock != null && _lonelySince.TryGetValue(v.Id, out int since) ? _clock.State.Day - since : 0;

        /// <summary>Fix pack 5: an unmarried adult of a sensible age (16 .. FertileMaxAge + 10), free to court.</summary>
        static bool SeeksPartner(VillagerData v)
        {
            if (v == null || !v.Alive || v.IsMarried || v.IsCaptive || v.Possessed || v.Carried || v.Brawling || v.CampaignId != 0 || v.Undertaker) return false;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            return sp.StageOf(v.AgeYears) == LifeStage.Adult && v.AgeYears <= sp.FertileMaxAge + 10f;
        }

        /// <summary>Fix pack 5: idle enough for a date: not working, sleeping, mourning, obeying the god, hungry or afraid.</summary>
        static bool FreeToCourt(VillagerData v, double now) =>
            (v.Action == ActionType.Idle || v.Action == ActionType.Wander || v.Action == ActionType.Rest || v.Action == ActionType.Play) &&
            v.HoldUntil <= now && v.OrderUntil <= now && v.MourningFor < 0 && !v.Sick &&
            !VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(v) && v.Need(NeedType.Sleep) >= 25f && v.Need(NeedType.Safety) >= 30f;

        /// <summary>
        /// Fix pack 5: the one v would court: an unmarried lover first (existing rule: free lovers may marry), else the best
        /// liked single of the other sex, not related, at most CourtAgeGap years apart, not taken by another lover and not an
        /// enemy. Null when there is nobody (or v keeps a secret affair with a married one).
        /// </summary>
        VillagerData BestSweetheart(SettlementRuntime rt, VillagerData v)
        {
            if (v.LoverId >= 0)
            {
                var lover = rt.GetVillager(v.LoverId);
                return lover != null && SeeksPartner(lover) && SocialUtil.CanCourt(v, lover) ? lover : null;
            }
            float R = _planet.Data.Radius;
            VillagerData best = null;
            float bestScore = float.MinValue;
            foreach (var o in rt.Residents)
            {
                if (o == v || !SeeksPartner(o) || !SocialUtil.CanCourt(v, o)) continue;
                if (o.LoverId >= 0 && o.LoverId != v.Id) continue;
                float gap = Mathf.Abs(o.AgeYears - v.AgeYears);
                if (gap > CourtAgeGap) continue;
                float like = SocialUtil.ValueOf(v, o.Id);
                if (like <= -20f || SocialUtil.ValueOf(o, v.Id) <= -20f) continue;
                float score = like - gap * 0.8f - SphericalMath.ArcDistance(v.Position, o.Position, R) * 0.05f;
                if (SocialUtil.Related(v, o)) score -= KinPreference;   // Stage 28: a preference, never a ban
                if (score > bestScore) { bestScore = score; best = o; }
            }
            return best;
        }

        /// <summary>
        /// Fix pack 5: hourly. Every single adult picks the one he / she likes most and, when both are free, they meet and talk
        /// (12-27% per hour, more the more they like each other); talks between possible partners warm 2.2x (was 1.6x) and
        /// at affection 45 the couple marries (HourlyLife). Singles with nobody suitable at home are remembered: they may
        /// marry into a friendly neighbour village (DailyNeighbourWeddings) or, after two days, pray for a partner.
        /// </summary>
        void HourlyCourtship(SettlementRuntime rt)
        {
            if (_clock == null) return;
            int day = _clock.State.Day;
            double now = _clock.State.TotalMinutes;
            float R = _planet.Data.Radius;
            var res = rt.Residents;
            for (int i = 0; i < res.Count; i++)
            {
                var v = res[i];
                if (!SeeksPartner(v)) { _lonelySince.Remove(v.Id); continue; }
                var mate = BestSweetheart(rt, v);
                if (mate == null)
                {
                    if (v.LoverId >= 0) _lonelySince.Remove(v.Id);
                    else if (!_lonelySince.ContainsKey(v.Id)) _lonelySince[v.Id] = day;
                    continue;
                }
                _lonelySince.Remove(v.Id);
                if (!FreeToCourt(v, now) || !FreeToCourt(mate, now)) continue;
                if (SphericalMath.ArcDistance(v.Position, mate.Position, R) > Mathf.Max(30f, rt.Radius * 3f)) continue;
                double chance = CourtshipPerHour + 0.15 * Mathf.Clamp01(SocialUtil.ValueOf(v, mate.Id) / MarriageRelationship);
                if (_rng.NextDouble() >= chance) continue;
                _brain.StartCourtship(v, mate, rt);
            }
        }

        /// <summary>
        /// Fix pack 5: daily. A single who has found nobody suitable at home for a day may marry a single of a friendly
        /// (relation 20+ both ways) or allied neighbour village within 240 units, not at war (35% a day). As in dynastic
        /// marriages the bride moves to the groom; when that would leave her village with 3 people or fewer, or she raises
        /// children there, the groom moves to her; otherwise there is no wedding.
        /// </summary>
        void DailyNeighbourWeddings(int day)
        {
            if (_lonelySince.Count == 0 || _runtimes.Count < 2) return;
            _lonelyScratch.Clear();
            foreach (var kv in _lonelySince) { var lv = GetVillager(kv.Key); if (lv == null || !lv.Alive) _lonelyScratch.Add(kv.Key); }
            foreach (int id in _lonelyScratch) _lonelySince.Remove(id);
            float R = _planet.Data.Radius;
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var home = _runtimes[i];
                if (home.Population < 2) continue;
                VillagerData lonely = null;
                foreach (var v in home.Residents)
                    if (SeeksPartner(v) && v.LoverId < 0 && _lonelySince.TryGetValue(v.Id, out int since) && day - since >= 1) { lonely = v; break; }
                if (lonely == null || _rng.NextDouble() >= NeighbourWeddingChance) continue;
                SettlementRuntime other = null;
                VillagerData match = null;
                float best = float.MinValue;
                foreach (var o in _runtimes)
                {
                    if (o == home || o.Population < 2 || AtWar(home.Data, o.Data)) continue;
                    bool friends = IsAllied(home.Data, o.Data) ||
                                   (AreInContact(home.Data, o.Data) && Relation(home.Data, o.Data) >= 20f && Relation(o.Data, home.Data) >= 20f);
                    if (!friends) continue;
                    float dist = SphericalMath.ArcDistance(home.Camp, o.Camp, R);
                    if (dist > NeighbourWeddingDistance) continue;
                    foreach (var c in o.Residents)
                    {
                        if (!SeeksPartner(c) || c.LoverId >= 0 || !SocialUtil.CanCourt(lonely, c)) continue;
                        float gap = Mathf.Abs(c.AgeYears - lonely.AgeYears);
                        if (gap > CourtAgeGap) continue;
                        float score = -gap - dist / 40f + (float)_rng.NextDouble() * 4f + (_lonelySince.ContainsKey(c.Id) ? 5f : 0f);
                        if (score > best) { best = score; match = c; other = o; }
                    }
                }
                if (match == null) continue;
                bool lonelyMan = lonely.Gender == Gender.Male;
                VillagerData man = lonelyMan ? lonely : match, woman = lonelyMan ? match : lonely;
                SettlementRuntime manRt = lonelyMan ? home : other, womanRt = lonelyMan ? other : home;
                bool brideMoves = womanRt.Population > 3 && !HasYoungChildren(woman, womanRt, SpeciesRegistry.Get(woman.SpeciesId));
                bool groomMoves = !brideMoves && manRt.Population > 3 && !HasYoungChildren(man, manRt, SpeciesRegistry.Get(man.SpeciesId));
                if (!brideMoves && !groomMoves) continue;
                string manVillage = manRt.Data.Name, womanVillage = womanRt.Data.Name;
                var newHome = brideMoves ? manRt : womanRt;
                if (brideMoves) MoveVillagerTo(woman, womanRt, manRt);
                else MoveVillagerTo(man, manRt, womanRt);
                SocialUtil.Change(man, woman, MarriageRelationship);
                Marry(newHome, man, woman, false);
                ChangeRelation(manRt.Data, womanRt.Data, 3f);
                AddHistory(brideMoves ? woman : man, day, "переїхав(ла) до «" + newHome.Data.Name + "» після весілля");
                Notifications.Post("СУСІДСЬКЕ ВЕСІЛЛЯ: " + man.FirstName + " з «" + manVillage + "» і " + woman.FirstName + " з «" + womanVillage +
                                   "» познайомилися на ярмарку й побралися. " + (brideMoves ? "Наречена переїхала до чоловіка." : "Наречений переїхав до дружини."), newHome.Camp);
            }
        }

        void OnDeathOfRelative(SettlementRuntime rt, VillagerData dead)
        {
            foreach (var o in rt.Residents)
            {
                if (o == dead || !o.Alive) continue;
                bool close = o.Id == dead.SpouseId || o.MotherId == dead.Id || o.FatherId == dead.Id ||
                             dead.MotherId == o.Id || dead.FatherId == o.Id;
                if (close) { o.Happiness = Mathf.Max(0f, o.Happiness - 35f); o.SetNeed(NeedType.Social, o.Need(NeedType.Social) - 30f); }
                else if (SocialUtil.ValueOf(o, dead.Id) >= 60f) o.Happiness = Mathf.Max(0f, o.Happiness - 15f);
                if (o.SpouseId == dead.Id) o.SpouseId = -1; // widowed: may marry again
                if (o.LoverId == dead.Id) o.LoverId = -1;
            }
        }
    }
}
