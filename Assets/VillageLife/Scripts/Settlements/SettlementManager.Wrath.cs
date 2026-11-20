using System.Collections.Generic;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.God;
using VillageLife.Graphics;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// The god's wrath (stage 7): lightning at a person, meteor strike, fire, plague, drought, earthquake, curse,
    /// sending wild packs, and the damage helpers used by trials. Every method returns a "harm" score: the god
    /// gains fear faith = harm x 0.5 (GodPowers). Deaths always go through Brain.Kill so families grieve.
    /// Long effects (drought, curse, harsh winter, fires) live in God.WrathState and tick in WrathHourly.
    /// </summary>
    public sealed partial class SettlementManager
    {
        readonly Dictionary<int, WrathFireFx> _wrathFires = new Dictionary<int, WrathFireFx>();

        // ---------------------------------------------------------------- helpers

        Vector3 WrathGround(Vector3 dir)
        {
            dir.Normalize();
            return _planet.TryGetGround(dir, out var p, out _) ? p : _planet.ApproxSurfacePoint(dir);
        }

        float WrathDist(Vector3 a, Vector3 b) => SphericalMath.ArcDistance(a, b, _planet.Data.Radius);

        /// <summary>Kills (chance killChance) or badly wounds one villager. Returns harm: 10 dead, 4 wounded.</summary>
        public float WrathHurt(VillagerData v, float killChance, string cause)
        {
            if (v == null || !v.Alive) return 0f;
            var rt = GetRuntime(v.SettlementId);
            if (rt == null) return 0f;
            if (_rng.NextDouble() < killChance || v.Health < 25f)
            {
                _brain.Kill(v, rt, cause);
                return 10f;
            }
            v.Health = Mathf.Max(5f, v.Health - (40f + (float)_rng.NextDouble() * 30f));
            v.SetNeed(NeedType.Safety, 0f);
            v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) - 30f);
            v.Happiness = Mathf.Max(0f, v.Happiness - 25f);
            return 4f;
        }

        /// <summary>Villagers within radius lose safety (they flee) and happiness. Returns how many.</summary>
        public int WrathFrighten(Vector3 dir, float radius, float happinessLoss)
        {
            int n = 0;
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (!v.Alive || WrathDist(v.Position, dir) > radius) continue;
                v.SetNeed(NeedType.Safety, 0f);
                v.Happiness = Mathf.Max(0f, v.Happiness - happinessLoss);
                n++;
            }
            return n;
        }

        /// <summary>Frightens every resident of a settlement.</summary>
        public int WrathFrightenAll(SettlementRuntime rt, float happinessLoss)
        {
            int n = 0;
            foreach (var v in rt.Residents)
            {
                if (!v.Alive) continue;
                v.SetNeed(NeedType.Safety, 0f);
                v.Happiness = Mathf.Max(0f, v.Happiness - happinessLoss);
                n++;
            }
            return n;
        }

        /// <summary>
        /// Damages a building by severity 0..1: a construction site loses its progress (a fresh site is wiped),
        /// a finished building falls back one level and must be repaired (partly built again). Returns a text.
        /// </summary>
        public string WrathDamageBuilding(BuildingData b, float severity)
        {
            if (b == null) return null;
            severity = Mathf.Clamp01(severity);
            string name = b.Name;
            if (b.UnderConstruction)
            {
                if (b.Level == 0 && severity >= 0.5f)
                {
                    b.WorkDone = 0f;
                    b.WoodDelivered = 0f;
                    return "будівництво «" + name + "» зруйновано вщент";
                }
                b.WorkDone *= 1f - severity;
                b.WoodDelivered *= 1f - severity * 0.5f;
                return "будівництво «" + name + "» відкинуто назад";
            }
            if (b.Level <= 0) return null;
            // Fall back one level; the lost level becomes a repair site (wood mostly still there).
            b.Level -= 1;
            b.TargetLevel = b.Level + 1;
            b.WoodDelivered = b.WoodRequired * (1f - severity * 0.6f);
            b.WorkDone = b.WorkRequired * (1f - severity);
            return b.Level >= 1 ? "«" + name + "» пошкоджено, стало простішим" : "«" + name + "» зруйновано, треба відбудувати";
        }

        /// <summary>Damages up to max buildings within radius of dir. Returns how many and appends texts.</summary>
        int WrathDamageBuildings(Vector3 dir, float radius, int max, float severity, List<string> texts)
        {
            int n = 0;
            foreach (var rt in _runtimes)
                foreach (var b in rt.Data.Buildings)
                {
                    if (n >= max) return n;
                    if (b == null || WrathDist(b.Position, dir) > radius) continue;
                    string t = WrathDamageBuilding(b, severity);
                    if (t == null) continue;
                    texts?.Add(t);
                    n++;
                }
            return n;
        }

        static string JoinTexts(List<string> texts, int max)
        {
            string s = "";
            for (int i = 0; i < texts.Count && i < max; i++) s += (i > 0 ? "; " : "") + texts[i];
            if (texts.Count > max) s += " … (ще " + (texts.Count - max) + ")";
            return s;
        }

        static int AnimalsKilled(Vector3 dir, float radius) =>
            VillageLife.Animals.AnimalManager.Instance != null ? VillageLife.Animals.AnimalManager.Instance.KillInRadius(dir, radius) : 0;

        // ---------------------------------------------------------------- powers

        /// <summary>Lightning into the villager nearest to the click.</summary>
        public bool WrathStrikePerson(Vector3 dir, out string message, out float harm)
        {
            dir.Normalize();
            harm = 0f;
            VillagerData victim = null;
            float best = 16f;
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (!v.Alive || v.Carried || v.InArms) continue;   // Stage 29: the carrier, not the baby in her arms
                float d = WrathDist(v.Position, dir);
                if (d < best) { best = d; victim = v; }
            }
            if (victim == null) { message = "Поруч немає людей"; return false; }
            Vector3 at = WrathGround(victim.Position);
            DivineEffect.Lightning(at, victim.Position);
            AudioManager.PlayAt(AudioManager.Sfx.Thunder, at);
            bool female = victim.Gender == Gender.Female;
            string who = victim.FirstName;
            harm = WrathHurt(victim, 0.55f, "удару блискавки");
            bool died = harm >= 10f;
            int scared = WrathFrighten(victim.Position, 14f, 15f);
            harm += scared;
            var s = GetSettlement(victim.SettlementId);
            message = (s != null ? "«" + s.Name + "»: " : "") + "блискавка влучила в " + who + " — " +
                      (died ? WrathText.Died(female) : WrathText.Wounded(female)) +
                      (scared > 0 ? ". Налякано людей поруч: " + scared : "");
            return true;
        }

        /// <summary>True if the point is inside or near a settlement (no terrain edit allowed there).</summary>
        public bool WrathNearVillage(Vector3 dir)
        {
            foreach (var s in _settlements)
                if (WrathDist(dir, s.Center) < s.Radius * 3f + 10f) return true;
            return false;
        }

        /// <summary>Meteor impact: kills/wounds people within 6, damages buildings within 8, kills animals, flash.</summary>
        public bool WrathMeteorImpact(Vector3 dir, out string message, out float harm)
        {
            dir.Normalize();
            harm = 0f;
            Vector3 at = WrathGround(dir);
            DivineEffect.Lightning(at, dir);
            DivineEffect.Beam(at, dir, new Color(1f, 0.5f, 0.2f, 0.95f), 6f, 30f, 1.6f);
            DivineEffect.Beam(at, dir, new Color(1f, 0.9f, 0.6f, 0.7f), 10f, 8f, 1f);
            AudioManager.PlayAt(AudioManager.Sfx.Thunder, at);
            AudioManager.PlayAt(AudioManager.Sfx.Thunder, at, 0.7f);
            int dead = 0, hurt = 0;
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (!v.Alive) continue;
                float d = WrathDist(v.Position, dir);
                if (d > 6f) continue;
                float h = WrathHurt(v, d < 3f ? 0.85f : 0.4f, "падіння метеорита");
                if (h >= 10f) dead++; else if (h > 0f) hurt++;
                harm += h;
            }
            var texts = new List<string>();
            int broken = 0;
            foreach (var mrt in _runtimes)   // Stage 12: buildings near the impact catch fire and burn down
                foreach (var b in mrt.Data.Buildings)
                {
                    if (b == null || b.Burned || WrathDist(b.Position, dir) > 8f + BuildingCatalog.Footprint(b.Type) * 0.5f) continue;
                    if (b.Type == BuildingType.Well) { string wt = WrathDamageBuilding(b, 0.8f); if (wt != null) { texts.Add(wt); broken++; } continue; }
                    WrathIgnite(mrt, b, 90f + (float)_rng.NextDouble() * 60f);
                    texts.Add("загорілося «" + b.Name + "»");
                    broken++;
                    if (broken >= 8) break;
                }
            harm += broken * 5f;
            int beasts = AnimalsKilled(dir, 8f);
            int scared = WrathFrighten(dir, 40f, 10f);
            harm += scared * 0.5f;
            message = "Метеорит ударив у землю!" +
                      (dead > 0 ? " Загинуло: " + dead + "." : "") + (hurt > 0 ? " Поранено: " + hurt + "." : "") +
                      (broken > 0 ? " Зруйновано: " + JoinTexts(texts, 3) + "." : "") +
                      (beasts > 0 ? " Загинуло тварин: " + beasts + "." : "");
            return true;
        }

        /// <summary>Sets the building nearest to the click on fire for ~3 game hours.</summary>
        public bool WrathFire(Vector3 dir, out string message, out float harm)
        {
            dir.Normalize();
            harm = 0f;
            BuildingData target = null;
            SettlementRuntime owner = null;
            float best = 25f;
            double now = _clock.State.TotalMinutes;
            foreach (var rt in _runtimes)
                foreach (var b in rt.Data.Buildings)
                {
                    if (b == null || WrathState.IsBurning(b.Id, now)) continue;
                    float d = WrathDist(b.Position, dir);
                    if (d < best) { best = d; target = b; owner = rt; }
                }
            // Stage 14: a person right at the click catches fire instead
            VillagerData person = null;
            float pd = 3.5f;
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var pv = _villagerList[i];
                if (!pv.Alive || pv.BurnMinutes > 0f || pv.InArms) continue;   // Stage 29
                float d = WrathDist(pv.Position, dir);
                if (d < pd) { pd = d; person = pv; }
            }
            if (person != null && (target == null || pd < best))
            {
                IgniteVillager(person, PersonBurnMinutes);
                WrathFrighten(person.Position, 12f, 5f);
                harm = 8f;
                message = person.FullName + (person.Gender == Gender.Female ? " спалахнула" : " спалахнув") + "! Вода або допомога близьких ще можуть врятувати.";
                return true;
            }
            if (target == null) { message = "Поруч немає будівель чи людей, які могли б загорітися"; return false; }
            WrathIgnite(owner, target, 150f + (float)_rng.NextDouble() * 90f);
            harm = 6f;
            message = "«" + owner.Data.Name + "»: загорілося «" + target.Name + "»! Люди біжать гасити вогонь.";
            return true;
        }

        /// <summary>Starts a fire on a building (visual + villagers rushing to it). Used by fire and storms.</summary>
        public void WrathIgnite(SettlementRuntime rt, BuildingData b, float minutes)
        {
            if (rt == null || b == null) return;
            double now = _clock.State.TotalMinutes;
            if (!WrathState.IsBurning(b.Id, now)) WrathState.FireStarted[b.Id] = now;
            WrathState.Extend(WrathState.FireUntil, b.Id, now + minutes);
            var view = GetBuildingView(b.Id);
            Vector3 at = view != null ? view.transform.position : WrathGround(b.Position);
            if (!_wrathFires.TryGetValue(b.Id, out var fx) || fx == null)
            {
                float foot = BuildingCatalog.Footprint(b.Type);
                float height = b.Type == BuildingType.Watchtower ? 6.5f : b.Type == BuildingType.Farm ? 0.8f : b.Type == BuildingType.Pen ? 1.2f : foot * 1.15f;
                fx = WrathFireFx.Spawn(at, b.Position, foot, height);
                if (view != null) fx.transform.SetParent(view.transform, true);
                _wrathFires[b.Id] = fx;
            }
            AudioManager.PlayAt(AudioManager.Sfx.Thunder, at, 0.4f);
            // Adults rush to the fire (to put it out), children and the timid flee.
            int helpers = 0;
            foreach (var v in rt.Residents)
            {
                if (!v.Alive || v.Carried || WrathDist(v.Position, b.Position) > rt.Radius * 1.5f) continue;
                var sp = SpeciesRegistry.Get(v.SpeciesId);
                bool adult = sp.StageOf(v.AgeYears) >= LifeStage.Adult;
                if (adult && helpers < 5 && v.Traits.Bravery > 0.3f)
                {
                    Vector3 spot = SphericalMath.RandomNearby(b.Position, (BuildingCatalog.Footprint(b.Type) + 2.5f) / _planet.Data.Radius, _rng);
                    if (_brain.OrderMove(v, rt, spot)) helpers++;
                }
                else
                {
                    v.SetNeed(NeedType.Safety, Mathf.Min(v.Need(NeedType.Safety), 10f));
                }
                v.Happiness = Mathf.Max(0f, v.Happiness - 5f);
            }
        }

        void WrathFireBurnedOut(int buildingId)
        {
            if (_wrathFires.TryGetValue(buildingId, out var fx) && fx != null) fx.Stop();
            _wrathFires.Remove(buildingId);
            foreach (var rt in _runtimes)
            {
                var b = rt.GetBuilding(buildingId);
                if (b == null || !rt.Data.Buildings.Contains(b)) continue;
                WrathState.FireStarted.Remove(buildingId);
                BurnDown(rt, b);   // Stage 12: burnt to the ground, only a charred frame is left
                return;
            }
        }

        /// <summary>
        /// Stage 12: a building that burnt out is a charred frame (fields and pens: scorched ground). Its residents
        /// lose their home. The villagers clear the ruins (first part of the rebuild work) and build it anew.
        /// </summary>
        public void BurnDown(SettlementRuntime rt, BuildingData b)
        {
            if (rt == null || b == null) return;
            string name = b.Name;
            foreach (int id in b.Residents)
            {
                var v = GetVillager(id);
                if (v != null && v.HomeBuildingId == b.Id) { v.HomeBuildingId = -1; v.Happiness = Mathf.Max(0f, v.Happiness - 15f); }
            }
            b.Residents.Clear();
            b.Burned = true;
            b.Level = 0;
            b.TargetLevel = 1;
            b.WoodDelivered = 0f;
            b.WorkDone = 0f;
            Notifications.Post("«" + rt.Data.Name + "»: «" + name + "» згоріло дотла — лишився обгорілий каркас. Люди розберуть згарище й відбудують.", b.Position);
        }

        /// <summary>Plague: many villagers of the nearest settlement fall sick.</summary>
        public bool WrathPlague(Vector3 dir, out string message, out float harm)
        {
            harm = 0f;
            var rt = RuntimeNear(dir, 120f, out message);
            if (rt == null) return false;
            int n = WrathSicken(rt, 0.65f);
            if (n == 0) { message = "«" + rt.Data.Name + "»: тут нікому хворіти"; return false; }
            harm = n * 3f;
            foreach (var v in rt.Residents) v.Happiness = Mathf.Max(0f, v.Happiness - 10f);
            message = "«" + rt.Data.Name + "»: на село зійшов мор! Хворих: " + n;
            return true;
        }

        /// <summary>Makes a share of the residents sick (silently). Returns how many fell sick.</summary>
        public int WrathSicken(SettlementRuntime rt, float share)
        {
            int n = 0;
            foreach (var v in rt.Residents)
            {
                if (!v.Alive || v.Sick || _rng.NextDouble() > share) continue;
                v.Sick = true;
                v.SickHours = 0f;
                n++;
            }
            return n;
        }

        /// <summary>Drought for the nearest settlement: no rain, weaker water and fish, thirst (3 days).</summary>
        public bool WrathDrought(Vector3 dir, out string message, out float harm)
        {
            harm = 0f;
            var rt = RuntimeNear(dir, 140f, out message);
            if (rt == null) return false;
            WrathStartDrought(rt, 3f);
            harm = rt.Population * 2f;
            message = "«" + rt.Data.Name + "»: настала посуха на 3 дні. Дощу не буде, джерела міліють.";
            return true;
        }

        public void WrathStartDrought(SettlementRuntime rt, float days)
        {
            WrathState.Extend(WrathState.DroughtUntil, rt.Data.Id, _clock.State.TotalMinutes + days * SimulationTime.MinutesPerDay);
            rt.Data.RainMinutesLeft = 0f;
            foreach (var v in rt.Residents) v.SetNeed(NeedType.Water, v.Need(NeedType.Water) - 20f);
        }

        /// <summary>Harsh winter for a settlement: double food use, berries stop growing.</summary>
        public void WrathStartColdSpell(SettlementRuntime rt, float days)
        {
            WrathState.Extend(WrathState.ColdUntil, rt.Data.Id, _clock.State.TotalMinutes + days * SimulationTime.MinutesPerDay);
        }

        /// <summary>Earthquake: damages several buildings, wounds some, frightens everyone.</summary>
        public bool WrathEarthquake(Vector3 dir, out string message, out float harm)
        {
            harm = 0f;
            var rt = RuntimeNear(dir, 150f, out message);
            if (rt == null) return false;
            var s = rt.Data;
            var texts = new List<string>();
            var pool = new List<BuildingData>(s.Buildings);
            int count = Mathf.Min(pool.Count, 2 + _rng.Next(3));
            for (int i = 0; i < count; i++)
            {
                int k = _rng.Next(pool.Count);
                string t = WrathDamageBuilding(pool[k], 0.4f + (float)_rng.NextDouble() * 0.4f);
                pool.RemoveAt(k);
                if (t != null) texts.Add(t);
            }
            int dead = 0, hurt = 0;
            foreach (var v in rt.Residents)
            {
                if (!v.Alive || _rng.NextDouble() > 0.12) continue;
                float h = WrathHurt(v, 0.25f, "землетрусу");
                if (h >= 10f) dead++; else if (h > 0f) hurt++;
                harm += h;
            }
            int scared = WrathFrightenAll(rt, 15f);
            harm += texts.Count * 5f + scared * 0.5f;
            Vector3 at = WrathGround(s.Center);
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = SphericalMath.RandomNearby(s.Center, s.Radius / _planet.Data.Radius, _rng);
                DivineEffect.Beam(WrathGround(d), d, new Color(0.55f, 0.4f, 0.25f, 0.8f), 4f, 6f, 1.5f);
            }
            AudioManager.PlayAt(AudioManager.Sfx.Thunder, at);
            message = "«" + s.Name + "»: земля здригнулася!" + (texts.Count > 0 ? " " + JoinTexts(texts, 3) + "." : "") +
                      (dead > 0 ? " Загинуло: " + dead + "." : "") + (hurt > 0 ? " Поранено: " + hurt + "." : "") + " Усі налякані.";
            return true;
        }

        /// <summary>Sends a wild pack (wolves) or a bear at the nearest settlement through the AnimalManager.</summary>
        public bool WrathSendBeasts(Vector3 dir, VillageLife.Animals.AnimalKind kind, int count, out string message, out float harm)
        {
            harm = 0f;
            var rt = RuntimeNear(dir, 160f, out message);
            if (rt == null) return false;
            var am = VillageLife.Animals.AnimalManager.Instance;
            int n = am != null ? am.StartPackAttack(rt.Data, kind, count) : 0;
            if (n <= 0) { message = "Дикі звірі не прийшли: поблизу немає їхніх стежок"; return false; }
            harm = n * 4f;
            foreach (var v in rt.Residents) v.SetNeed(NeedType.Safety, Mathf.Min(v.Need(NeedType.Safety), 20f));
            string what = kind == VillageLife.Animals.AnimalKind.Bear ? (n > 1 ? "ведмеді (" + n + ")" : "ведмідь") : "зграя вовків (" + n + ")";
            message = "«" + rt.Data.Name + "»: на село суне " + what + "! Люди хапаються за палиці.";
            return true;
        }

        /// <summary>Curse: happiness down and slower work for a day.</summary>
        public bool WrathCurse(Vector3 dir, out string message, out float harm)
        {
            harm = 0f;
            var rt = RuntimeNear(dir, 140f, out message);
            if (rt == null) return false;
            if (rt.Population == 0) { message = "Тут нікого проклинати"; return false; }
            WrathState.Extend(WrathState.CurseUntil, rt.Data.Id, _clock.State.TotalMinutes + SimulationTime.MinutesPerDay);
            foreach (var v in rt.Residents)
            {
                v.Happiness = Mathf.Max(0f, v.Happiness - 20f);
                v.InspiredUntil = 0;
                v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) - 25f);
            }
            harm = rt.Population * 1.5f;
            Vector3 at = WrathGround(rt.Data.Center);
            DivineEffect.Beam(at, rt.Data.Center, new Color(0.45f, 0.1f, 0.5f, 0.85f), 8f, 40f, 2.5f);
            AudioManager.PlayAt(AudioManager.Sfx.Thunder, at, 0.5f);
            message = "«" + rt.Data.Name + "» проклято на добу: люди сумні, робота не йде.";
            return true;
        }

        /// <summary>Burns trees (wood nodes) within radius: they lose most of their wood. Returns trees burnt.</summary>
        public int WrathBurnForest(SettlementRuntime rt, Vector3 dir, float radius)
        {
            int n = 0;
            foreach (var node in rt.Nodes)
            {
                if (node.Type != ResourceType.Wood || WrathDist(node.Position, dir) > radius) continue;
                node.Amount = Mathf.Min(node.Amount, node.MaxAmount * 0.1f);
                n++;
                if (n <= 4) DivineEffect.Beam(WrathGround(node.Position), node.Position, new Color(1f, 0.45f, 0.1f, 0.8f), 1.5f, 10f, 3f);
            }
            return n;
        }

        // ---------------------------------------------------------------- hourly effects

        /// <summary>Ongoing disasters; call once per game hour (GodPowers does).</summary>
        public void WrathHourly()
        {
            var time = _clock.State;
            double now = time.TotalMinutes;
            foreach (var rt in _runtimes)
            {
                int id = rt.Data.Id;
                if (WrathState.IsDrought(id, now))
                {
                    rt.Data.RainMinutesLeft = 0f;
                    foreach (var v in rt.Residents) v.SetNeed(NeedType.Water, v.Need(NeedType.Water) - 3.5f);
                    foreach (var node in rt.Nodes)
                        if (node.Type == ResourceType.Fish || node.Type == ResourceType.Berries) node.Amount = Mathf.Max(0f, node.Amount - node.MaxAmount * 0.02f);
                }
                if (WrathState.IsHarshWinter(id, now))
                {
                    foreach (var v in rt.Residents)
                    {
                        v.SetNeed(NeedType.Food, v.Need(NeedType.Food) - 4.5f);   // = the base food decay: double use
                        v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) - 1.5f);
                    }
                    foreach (var node in rt.Nodes)
                        if (node.Type == ResourceType.Berries)   // cancel this hour's regrowth
                            node.Amount = Mathf.Max(0f, node.Amount - node.RegenPerDay * ResourceInfo.SeasonalRegen(node.Type, time.Season) / 24f * (rt.IsRaining ? 2.5f : 1f));
                }
                if (WrathState.IsCursed(id, now))
                    foreach (var v in rt.Residents)
                    {
                        v.Happiness = Mathf.Max(0f, v.Happiness - 0.8f);
                        v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) - 3f);
                    }
            }
            // Fires that burnt out.
            List<int> done = null;
            foreach (var kv in WrathState.FireUntil)
                if (kv.Value <= now) (done ??= new List<int>()).Add(kv.Key);
            if (done != null)
                foreach (int bid in done)
                {
                    WrathState.FireUntil.Remove(bid);
                    WrathFireBurnedOut(bid);
                }
        }

        /// <summary>Stops every disaster and fire visual (new game / load).</summary>
        public void WrathClear()
        {
            foreach (var kv in _wrathFires) if (kv.Value != null) Destroy(kv.Value.gameObject);
            _wrathFires.Clear();
            WrathState.ClearAll();
        }
    }
}
