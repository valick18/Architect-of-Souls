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
        public const float MarriageRelationship = 55f;

        void HourlyLife(SettlementRuntime rt)
        {
            HourlyInfants(rt);   // Stage 23: babies on the shoulders of their mothers
            var residents = rt.Residents;
            for (int i = 0; i < residents.Count; i++)
            {
                var v = residents[i];
                if (!v.Alive) continue;
                var sp = SpeciesRegistry.Get(v.SpeciesId);

                // Old age: rising hourly chance after elder age, certain shortly after the lifespan.
                float lifespan = sp.LifespanYears + Technologies.TechTree.LifespanBonus(rt.Data);
                if (v.AgeYears > sp.ElderAge)
                {
                    float over = (v.AgeYears - sp.ElderAge) / Mathf.Max(1f, lifespan - sp.ElderAge);
                    float perHour = 0.02f * over * over / Mathf.Max(0.1f, sp.GameDaysPerYear);
                    if (v.AgeYears > lifespan + 12f || _rng.NextDouble() < perHour)
                    {
                        _brain.Kill(v, rt, "старості");
                        continue;
                    }
                }

                // Courtship -> marriage
                if (!v.IsMarried && v.Gender == Gender.Male && sp.StageOf(v.AgeYears) >= LifeStage.Adult)
                {
                    foreach (var r in v.Relationships)
                    {
                        if (r.Value < MarriageRelationship) continue;
                        var o = rt.GetVillager(r.OtherId);
                        if (o == null || !o.Alive || !SocialUtil.CanCourt(v, o)) continue;
                        if (sp.StageOf(o.AgeYears) < LifeStage.Adult) continue;
                        Marry(rt, v, o, true);
                        break;
                    }
                }

                // Conception (checked on the wife)
                if (v.Gender == Gender.Female && v.IsMarried && !v.Pregnant) TryConceive(rt, v, sp, 1f);
            }
        }

        public void Marry(SettlementRuntime rt, VillagerData man, VillagerData woman, bool announce)
        {
            if (man == null || woman == null || man.IsCaptive || woman.IsCaptive) return;   // prisoners never marry
            if (man.Gender == Gender.Female) { var t = man; man = woman; woman = t; }
            man.SpouseId = woman.Id;
            woman.SpouseId = man.Id;
            AddHistory(man, _clock.State.Day, "одружився з " + woman.FirstName);   // Stage 18: life story
            AddHistory(woman, _clock.State.Day, "вийшла заміж за " + man.FirstName);
            woman.FamilyName = man.FamilyName;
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
            if (announce) Notifications.Post("«" + rt.Data.Name + "»: " + man.FirstName + " і " + woman.FirstName + " створили сім'ю " + man.FamilyName + "!" +
                                             (newClan ? " Вони заснували новий рід." : ""));
        }

        /// <summary>Chance per game hour; boost &gt; 1 from the god's blessing. Returns true if she conceived.</summary>
        bool TryConceive(SettlementRuntime rt, VillagerData wife, SpeciesDefinition sp, float boost)
        {
            if (wife.Pregnant || wife.BirthCooldownYears > 0f || wife.IsCaptive) return false;   // never a prisoner
            if (wife.AgeYears < sp.AdultAge || wife.AgeYears > sp.FertileMaxAge) return false;
            var wifeHome = rt.GetBuilding(wife.HomeBuildingId);
            if (wifeHome != null && wifeHome.Residents.Count >= BuildingCatalog.HouseCapacity) return false;   // Stage 23: no room for a baby
            foreach (var o in rt.Residents) if (o.Alive && IsParentOf(wife, o) && SpeciesRegistry.Get(o.SpeciesId).IsInfant(o.AgeYears)) return false;   // still nursing
            var husband = rt.GetVillager(wife.SpouseId);
            if (husband == null || !husband.Alive || husband.AgeYears < sp.AdultAge || husband.IsCaptive) return false;
            float food = rt.Stock.Food / Mathf.Max(1, rt.Population);
            float wellbeing = Mathf.Clamp01((wife.Need(NeedType.Food) - 25f) / 50f) * Mathf.Clamp01(wife.Health / 70f);
            float housing = rt.Data.Beds > rt.Population || wife.HomeBuildingId >= 0 ? 1f : rt.Population < 4 ? 0.8f : 0.4f;
            float chance = 0.035f * wellbeing * housing * (food > 1.5f ? 1.2f : 0.7f) * boost / sp.GameDaysPerYear;
            if (_rng.NextDouble() >= chance && boost < 5f) return false;
            if (wellbeing <= 0f && boost < 5f) return false;
            wife.Pregnant = true;
            wife.PregnancyYears = 0f;
            wife.PregnancyFatherId = husband.Id;
            Notifications.Post("«" + rt.Data.Name + "»: " + wife.FirstName + " чекає на дитину!");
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
                var father = GetVillager(m.PregnancyFatherId) ?? rt.GetVillager(m.SpouseId) ?? m;
                m.Pregnant = false;
                m.PregnancyYears = 0f;
                m.BirthCooldownYears = sp.BirthCooldownYears;
                var child = _factory.CreateChild(m, father, m.Position, _clock.State.Day);
                m.ChildrenIds.Add(child.Id);
                if (father != m) father.ChildrenIds.Add(child.Id);
                SocialUtil.Change(child, m, 60f);
                if (father != m) SocialUtil.Change(child, father, 50f);
                var home = rt.GetBuilding(m.HomeBuildingId);
                if (home != null && home.Residents.Count < BuildingCatalog.HouseCapacity) home.Residents.Add(child.Id);   // Stage 23: five at most
                else child.HomeBuildingId = -1;
                child.CarrierId = m.Id;   // Stage 23: the first day on the mother's shoulder
                rt.Data.Births++;
                _scratch.Add(child);
                Notifications.Post("«" + rt.Data.Name + "»: народ" + (child.Gender == Gender.Female ? "илася донька " : "ився син ") + child.FirstName +
                                   " у " + m.FirstName + (father != m ? " і " + father.FirstName : "") + " (покоління " + child.Generation + ")");
            }
            if (_scratch.Count == 0) return;
            foreach (var c in _scratch) { AddVillager(c, rt); Audio.AudioManager.PlayAt(Audio.AudioManager.Sfx.Birth, _planet.ApproxSurfacePoint(c.Position)); }
            _scratch.Clear();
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
