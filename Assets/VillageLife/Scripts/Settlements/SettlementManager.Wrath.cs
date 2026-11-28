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

        /// <summary>Stage 68: Hurricane wrath disaster — spawns a spinning 3D funnel vortex that sweeps through a zone, partially breaks buildings so builders must reconstruct them, swirls and flings villagers, animals, and trees through the air, and inflicts fall damage/death on landing!</summary>
        public bool WrathHurricane68(Vector3 dir, out string message, out float harm)
        {
            dir.Normalize();
            harm = 0f;
            float radius = GodPowerInfo.Radius(GodPower.Hurricane);
            float rp = _planet.Data.Radius;

            // Spawn dramatic 3D spinning funnel vortex that moves across the zone and continuously damages buildings & swirls people/animals/trees!
            Vector3 gPos = WrathGround(dir);
            var vortex = new GameObject("HurricaneVortex68");
            vortex.transform.SetPositionAndRotation(gPos, Quaternion.FromToRotation(Vector3.up, dir));
            var fx = vortex.AddComponent<HurricaneVortexFx68>();
            fx.Init(this, _planet, dir);
            AudioManager.PlayAt(AudioManager.Sfx.Thunder, gPos, 0.90f);

            // Immediate initial sweep at the touch-down center so the player gets instant feedback & fear faith
            fx.SweepStep68(true, out int roofs, out int flungPeople, out int flungAnimals, out int uprootedTrees, out float stepHarm);
            harm += stepHarm;
            int scared = WrathFrighten(dir, radius * 2.2f, 14f);
            harm += scared * 0.5f;

            message = "УРАГАН! Смерч проноситься землею: пошкоджено будівель — " + roofs +
                      ", підхоплено у вихор людей — " + flungPeople +
                      (flungAnimals > 0 ? ", тварин — " + flungAnimals : "") +
                      (uprootedTrees > 0 ? ", вирвано дерев — " + uprootedTrees : "") + "!";
            return true;
        }

        internal bool HurricaneDamageBuilding68(BuildingData b)
        {
            if (b == null || b.Burned || b.Type == BuildingType.Well || b.Type == BuildingType.Farm || b.Type == BuildingType.Garden) return false;
            if (b.UnderConstruction)
            {
                if (b.WorkDone <= b.WorkRequired * 0.35f) return false;
                b.WorkDone = Mathf.Max(0f, b.WorkDone * 0.42f);
                return true;
            }
            if (!b.Usable || b.Level <= 0) return false;
            int curLv = Mathf.Max(1, b.Level);
            b.TargetLevel = curLv;
            b.Level = curLv - 1;
            b.WoodDelivered = b.WoodRequired; // framework & materials remain on site; builders only need to reconstruct the broken upper half!
            b.WorkDone = b.WorkRequired * 0.46f;
            var view = GetBuildingView(b.Id);
            if (view != null) view.SendMessage("Refresh", SendMessageOptions.DontRequireReceiver);
            return true;
        }

        internal void HurricaneLandVillager68(VillagerData v, Vector3 landDir)
        {
            if (v == null || !v.Alive) return;
            v.Carried = false;
            if (!_planet.Data.IsWater(landDir))
            {
                v.PreviousPosition = landDir;
                v.Position = landDir;
            }
            v.SetNeed(NeedType.Safety, 0f);
            v.Happiness = Mathf.Max(0f, v.Happiness - 22f);
            var rt = GetRuntime(v.SettlementId);
            double roll = _rng.NextDouble();
            // ~14% chance of fatal fall from the hurricane vortex; ~56% chance of fall injury + heavy fall damage; ~30% light bruising
            if (roll < 0.14 && rt != null)
            {
                _brain.Kill(v, rt, "падіння з висоти після урагану");
                Notifications.Post("УРАГАН: " + v.FullName + " розбив" + (v.Gender == Gender.Female ? "лася" : "ся") + " насмерть при падінні після урагану!", v.Position);
            }
            else if (roll < 0.70)
            {
                float dmg = 22f + (float)_rng.NextDouble() * 26f;
                if (v.Health - dmg <= 1f && rt != null)
                {
                    _brain.Kill(v, rt, "падіння з висоти після урагану");
                    Notifications.Post("УРАГАН: " + v.FullName + " не пережив" + (v.Gender == Gender.Female ? "ла" : "") + " падіння після урагану!", v.Position);
                }
                else
                {
                    v.Health = Mathf.Max(8f, v.Health - dmg);
                    if (v.Injuries61 == null) v.Injuries61 = new List<InjuryRecord61>();
                    v.Injuries61.Add(new InjuryRecord61 { Kind = _rng.Next(4), HealHoursLeft = 36f, Cause = "падіння під час урагану", Day = _clock.State.Day });
                }
            }
            else
            {
                v.Health = Mathf.Max(15f, v.Health - (8f + (float)_rng.NextDouble() * 10f));
            }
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

    /// <summary>Stage 68: Interactive 3D hurricane funnel cloud sweeping across the planet surface for 8.5s, partially breaking buildings along its path and swirling/flinging villagers, animals, and uprooted trees!</summary>
    public sealed class HurricaneVortexFx68 : MonoBehaviour
    {
        sealed class AirborneVillager68
        {
            public VillagerData Data;
            public Vector3 StartDir, LandDir;
            public float Age, Duration, Angle0, MaxHeight;
        }

        sealed class AirborneAnimal68
        {
            public VillageLife.Animals.AnimalData Data;
            public Vector3 StartDir, LandDir;
            public float Age, Duration, Angle0, MaxHeight;
        }

        sealed class AirborneTree68
        {
            public Transform Tf;
            public Vector3 StartDir, LandDir;
            public float Age, Duration, Angle0, MaxHeight;
        }

        SettlementManager _sm;
        Planet _planet;
        Vector3 _dir, _travel;
        float _age, _sweepTimer;
        const float Duration = 8.5f;
        const float TravelSpeed = 4.2f;
        const float FunnelActionRadius = 11.5f;
        Transform _funnel;

        readonly HashSet<int> _hitBuildings = new HashSet<int>();
        readonly HashSet<int> _hitVillagers = new HashSet<int>();
        readonly HashSet<int> _hitAnimals = new HashSet<int>();
        readonly HashSet<int> _hitTrees = new HashSet<int>();

        readonly List<AirborneVillager68> _airVillagers = new List<AirborneVillager68>();
        readonly List<AirborneAnimal68> _airAnimals = new List<AirborneAnimal68>();
        readonly List<AirborneTree68> _airTrees = new List<AirborneTree68>();

        static AssetMesh s_flyingTreeMesh68;

        public void Init(SettlementManager sm, Planet planet, Vector3 dir)
        {
            _sm = sm;
            _planet = planet;
            _dir = dir.normalized;
            SphericalMath.TangentBasis(_dir, out var t1, out var t2);
            float a = Random.Range(0f, Mathf.PI * 2f);
            _travel = (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)).normalized;

            // Aim travel direction toward nearest settlement buildings if one is close by so the hurricane sweeps visibly through the zone
            if (_sm != null)
            {
                var near = _sm.NearestSettlement(_dir, 55f);
                if (near != null && SphericalMath.ArcDistance(_dir, near.Center, _planet.Data.Radius) > 3.5f)
                {
                    Vector3 toCenter = SphericalMath.ProjectTangent(near.Center - _dir, _dir, _travel);
                    if (toCenter.sqrMagnitude > 1e-4f) _travel = toCenter.normalized;
                }
            }

            var b = new MeshBuilder { TwoSided = true };
            int dark = b.Col(new Color(0.24f, 0.27f, 0.31f, 0.72f), 0.1f);
            int mist = b.Col(new Color(0.45f, 0.48f, 0.54f, 0.55f), 0.08f);
            int wood = b.Col(new Color(0.46f, 0.32f, 0.20f), 0.1f);
            for (int r = 0; r < 6; r++)
            {
                float y = r * 2.8f;
                float rBot = 1.1f + r * 1.15f;
                float rTop = 1.1f + (r + 1) * 1.25f;
                b.Cylinder(new Vector3(Mathf.Sin(r * 0.8f) * 0.45f, y, Mathf.Cos(r * 0.8f) * 0.45f), rBot, rTop, 2.95f, 10, (r & 1) == 0 ? dark : mist);
            }
            for (int d = 0; d < 12; d++)
            {
                float da = d * 0.52f;
                float dy = 1.5f + (d % 5) * 2.6f;
                float dr = 2.6f + (d % 5) * 1.1f;
                b.Box(new Vector3(Mathf.Cos(da) * dr, dy, Mathf.Sin(da) * dr), new Vector3(0.75f, 0.18f, 0.28f), wood);
            }
            _funnel = b.Build("HurricaneFunnel68").Spawn("Funnel", transform).transform;
        }

        static AssetMesh FlyingTreeMesh68()
        {
            if (s_flyingTreeMesh68 != null && s_flyingTreeMesh68.Mesh != null) return s_flyingTreeMesh68;
            var b = new MeshBuilder();
            int bark = b.Col(new Color(0.42f, 0.27f, 0.15f), 0.1f);
            int leaf = b.Col(new Color(0.24f, 0.52f, 0.22f), 0.1f);
            b.Cylinder(new Vector3(0f, -0.8f, 0f), 0.22f, 0.15f, 1.8f, 6, bark);
            b.Cylinder(new Vector3(0f, 0.7f, 0f), 1.05f, 0.04f, 1.9f, 7, leaf);
            b.Cylinder(new Vector3(0f, 1.5f, 0f), 0.78f, 0.03f, 1.5f, 7, leaf);
            s_flyingTreeMesh68 = b.Build("HurricaneFlyingTree68");
            return s_flyingTreeMesh68;
        }

        Vector3 PickFlingLandingDir68(Vector3 fromDir, float minDist, float maxDist)
        {
            float R = _planet.Data.Radius;
            SphericalMath.TangentBasis(_dir, out var t1, out var t2);
            for (int k = 0; k < 8; k++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(minDist, maxDist);
                Vector3 tan = t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang);
                Vector3 cand = SphericalMath.Rotate(_dir, tan, dist / R).normalized;
                if (!_planet.Data.IsWater(cand)) return cand;
            }
            return fromDir;
        }

        public void SweepStep68(bool initial, out int brokenBuildings, out int flungVillagers, out int flungAnimals, out int uprootedTrees, out float harm)
        {
            brokenBuildings = 0;
            flungVillagers = 0;
            flungAnimals = 0;
            uprootedTrees = 0;
            harm = 0f;
            if (_sm == null || _planet == null) return;
            float R = _planet.Data.Radius;
            float rad = initial ? FunnelActionRadius * 1.15f : FunnelActionRadius;

            // 1. Buildings in the hurricane's path: break roofs & upper walls (must be reconstructed by builders)
            foreach (var s in _sm.Settlements)
            {
                if (s == null || s.Erased) continue;
                if (SphericalMath.ArcDistance(s.Center, _dir, R) > rad + s.Radius * 3f + 25f) continue;
                var rt = _sm.GetRuntime(s.Id);
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b == null || _hitBuildings.Contains(b.Id)) continue;
                    if (SphericalMath.ArcDistance(b.Position, _dir, R) > rad) continue;
                    _hitBuildings.Add(b.Id);
                    if (_sm.HurricaneDamageBuilding68(b))
                    {
                        brokenBuildings++;
                        harm += 3.5f;
                    }
                }

                // Stage 71 (reports 154359, 161124): tornado uproots ALL wild trees inside its radius AND visually lifts/swirls them in the funnel!
                if (WildNature.Instance != null && !_planet.Data.IsWater(_dir))
                {
                    WildNature.Instance.AddClearing(_dir, rad * 0.90f);
                    SphericalMath.TangentBasis(_dir, out var wt1, out var wt2);
                    int spawnWild = Mathf.Min(3, 22 - _airTrees.Count);
                    for (int wt = 0; wt < spawnWild; wt++)
                    {
                        float wa = Random.Range(0f, Mathf.PI * 2f);
                        float wd = Random.Range(2f, rad * 0.78f);
                        Vector3 treeDir = SphericalMath.Rotate(_dir, wt1 * Mathf.Cos(wa) + wt2 * Mathf.Sin(wa), wd / R);
                        if (_planet.Data.IsWater(treeDir)) continue;
                        var go = FlyingTreeMesh68().Spawn("FlungWildTree71", null);
                        _airTrees.Add(new AirborneTree68
                        {
                            Tf = go.transform,
                            StartDir = treeDir,
                            LandDir = PickFlingLandingDir68(treeDir, 10f, 20f),
                            Duration = Random.Range(1.2f, 1.9f),
                            Angle0 = Random.Range(0f, Mathf.PI * 2f),
                            MaxHeight = Random.Range(5.0f, 9.5f)
                        });
                    }
                }

                // 2. Trees (ResourceType.Wood nodes) in the hurricane's path: uproot, swirl in the funnel, and fling!
                if (rt != null)
                {
                    for (int i = 0; i < rt.Nodes.Count; i++)
                    {
                        var n = rt.Nodes[i];
                        if (n == null || n.Type != ResourceType.Wood || n.Felled || _hitTrees.Contains(n.Id)) continue;
                        if (SphericalMath.ArcDistance(n.Position, _dir, R) > rad * 0.92f) continue;
                        _hitTrees.Add(n.Id);
                        n.Felled = true;
                        n.Growth = 0f;
                        n.Amount = Mathf.Min(n.Amount, 6f); // leaves a few scattered logs on the ground
                        uprootedTrees++;
                        if (_airTrees.Count < 18)
                        {
                            var go = FlyingTreeMesh68().Spawn("FlungTree68", null);
                            _airTrees.Add(new AirborneTree68
                            {
                                Tf = go.transform,
                                StartDir = n.Position.normalized,
                                LandDir = PickFlingLandingDir68(n.Position.normalized, 10f, 19f),
                                Duration = Random.Range(1.15f, 1.75f),
                                Angle0 = Random.Range(0f, Mathf.PI * 2f),
                                MaxHeight = Random.Range(4.5f, 8.5f)
                            });
                        }
                    }
                }
            }

            // 3. Villagers in the hurricane's path: swirl in the vortex and fling 8..16m away!
            var vList = _sm.Villagers;
            for (int i = 0; i < vList.Count; i++)
            {
                var v = vList[i];
                if (v == null || !v.Alive || v.Possessed || v.InArms || v.Carried || _hitVillagers.Contains(v.Id)) continue;
                if (SphericalMath.ArcDistance(v.Position, _dir, R) > rad) continue;
                _hitVillagers.Add(v.Id);
                v.Carried = true;
                v.Mounted67 = false;
                var view = _sm.GetView(v.Id);
                if (view != null) view.CarryWorldPosition = _planet.ApproxSurfacePoint(v.Position);
                _airVillagers.Add(new AirborneVillager68
                {
                    Data = v,
                    StartDir = v.Position.normalized,
                    LandDir = PickFlingLandingDir68(v.Position.normalized, 8.5f, 16.5f),
                    Duration = Random.Range(1.10f, 1.65f),
                    Angle0 = Random.Range(0f, Mathf.PI * 2f),
                    MaxHeight = Random.Range(3.8f, 6.8f)
                });
                flungVillagers++;
                harm += 4f;
            }

            // 4. Animals in the hurricane's path: swirl in the vortex and fling 9..17m away!
            var am = VillageLife.Animals.AnimalManager.Instance;
            if (am != null)
            {
                var aList = am.Animals;
                for (int i = 0; i < aList.Count; i++)
                {
                    var a = aList[i];
                    if (a == null || !a.Alive || a.Id == am.PossessedAnimalId48 || _hitAnimals.Contains(a.Id)) continue;
                    if (SphericalMath.ArcDistance(a.Position, _dir, R) > rad) continue;
                    _hitAnimals.Add(a.Id);
                    _airAnimals.Add(new AirborneAnimal68
                    {
                        Data = a,
                        StartDir = a.Position.normalized,
                        LandDir = PickFlingLandingDir68(a.Position.normalized, 9f, 17f),
                        Duration = Random.Range(1.10f, 1.60f),
                        Angle0 = Random.Range(0f, Mathf.PI * 2f),
                        MaxHeight = Random.Range(3.5f, 6.5f)
                    });
                    flungAnimals++;
                }
            }
        }

        Vector3 EvaluateSwirlWorldPos68(Vector3 startDir, Vector3 landDir, float t01, float angle0, float maxHeight)
        {
            float R = _planet.Data.Radius;
            SphericalMath.TangentBasis(_dir, out var t1, out var t2);
            // First 55% of trajectory: spiral tightly around the moving funnel while rising; last 45%: flung outward to LandDir!
            Vector3 baseDir;
            if (t01 < 0.55f)
            {
                float s = t01 / 0.55f;
                float ang = angle0 + s * Mathf.PI * 3.2f;
                float swirlR = Mathf.Lerp(2.2f, 4.8f, s);
                Vector3 ringDir = SphericalMath.Rotate(_dir, (t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang)).normalized, swirlR / R).normalized;
                baseDir = Vector3.Slerp(startDir, ringDir, Mathf.SmoothStep(0f, 1f, s)).normalized;
            }
            else
            {
                float s = (t01 - 0.55f) / 0.45f;
                float ang = angle0 + Mathf.PI * 3.2f + s * Mathf.PI * 1.4f;
                Vector3 ringDir = SphericalMath.Rotate(_dir, (t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang)).normalized, 4.8f / R).normalized;
                baseDir = Vector3.Slerp(ringDir, landDir, Mathf.SmoothStep(0f, 1f, s)).normalized;
            }
            Vector3 ground = _planet.TryGetGround(baseDir, out var gp, out _) ? gp : _planet.ApproxSurfacePoint(baseDir);
            float h = Mathf.Sin(t01 * Mathf.PI) * maxHeight;
            return ground + baseDir * h;
        }

        void UpdateAirborne68(float dt)
        {
            // Villagers
            for (int i = _airVillagers.Count - 1; i >= 0; i--)
            {
                var av = _airVillagers[i];
                if (av.Data == null || !av.Data.Alive)
                {
                    if (av.Data != null) av.Data.Carried = false;
                    _airVillagers.RemoveAt(i);
                    continue;
                }
                av.Age += dt;
                float t01 = Mathf.Clamp01(av.Age / Mathf.Max(0.1f, av.Duration));
                Vector3 wp = EvaluateSwirlWorldPos68(av.StartDir, av.LandDir, t01, av.Angle0, av.MaxHeight);
                Vector3 curDir = _planet.DirectionOf(wp);
                if (!_planet.Data.IsWater(curDir))
                {
                    av.Data.PreviousPosition = curDir;
                    av.Data.Position = curDir;
                }
                var view = _sm != null ? _sm.GetView(av.Data.Id) : null;
                if (view != null)
                {
                    view.CarryWorldPosition = wp;
                    view.transform.Rotate(0f, 540f * dt, 0f, Space.Self);
                }
                if (av.Age >= av.Duration)
                {
                    _sm?.HurricaneLandVillager68(av.Data, av.LandDir);
                    _airVillagers.RemoveAt(i);
                }
            }

            // Animals
            var am = VillageLife.Animals.AnimalManager.Instance;
            for (int i = _airAnimals.Count - 1; i >= 0; i--)
            {
                var aa = _airAnimals[i];
                if (aa.Data == null || !aa.Data.Alive)
                {
                    _airAnimals.RemoveAt(i);
                    continue;
                }
                aa.Age += dt;
                float t01 = Mathf.Clamp01(aa.Age / Mathf.Max(0.1f, aa.Duration));
                Vector3 wp = EvaluateSwirlWorldPos68(aa.StartDir, aa.LandDir, t01, aa.Angle0, aa.MaxHeight);
                Vector3 curDir = _planet.DirectionOf(wp);
                if (!_planet.Data.IsWater(curDir))
                {
                    aa.Data.PreviousPosition = curDir;
                    aa.Data.Position = curDir;
                    aa.Data.Destination = curDir;
                }
                var aView = am != null ? am.GetView(aa.Data.Id) : null;
                if (aView != null)
                {
                    aView.transform.position = wp;
                    aView.transform.Rotate(0f, 520f * dt, 0f, Space.Self);
                }
                if (aa.Age >= aa.Duration)
                {
                    if (!_planet.Data.IsWater(aa.LandDir))
                    {
                        aa.Data.PreviousPosition = aa.LandDir;
                        aa.Data.Position = aa.LandDir;
                        aa.Data.Destination = aa.LandDir;
                    }
                    // Animals also take fall damage and occasionally die from the fall
                    if (Random.value < 0.14f && am != null)
                        am.Kill(aa.Data, "падіння після урагану");
                    else
                        aa.Data.Health = Mathf.Max(5f, aa.Data.Health - aa.Data.Info.MaxHealth * Random.Range(0.22f, 0.48f));
                    _airAnimals.RemoveAt(i);
                }
            }

            // Uprooted trees
            for (int i = _airTrees.Count - 1; i >= 0; i--)
            {
                var at = _airTrees[i];
                if (at.Tf == null) { _airTrees.RemoveAt(i); continue; }
                at.Age += dt;
                float t01 = Mathf.Clamp01(at.Age / Mathf.Max(0.1f, at.Duration));
                Vector3 wp = EvaluateSwirlWorldPos68(at.StartDir, at.LandDir, t01, at.Angle0, at.MaxHeight);
                Vector3 up = _planet.DirectionOf(wp);
                at.Tf.position = wp;
                at.Tf.rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(at.Age * 320f, at.Age * 480f, at.Age * 210f);
                if (t01 > 0.8f) at.Tf.localScale = Vector3.one * Mathf.Clamp01((1f - t01) / 0.2f);
                if (at.Age >= at.Duration)
                {
                    Destroy(at.Tf.gameObject);
                    _airTrees.RemoveAt(i);
                }
            }
        }

        void OnDestroy()
        {
            for (int i = 0; i < _airVillagers.Count; i++)
            {
                var av = _airVillagers[i];
                if (av.Data != null && av.Data.Alive) _sm?.HurricaneLandVillager68(av.Data, av.LandDir);
            }
            _airVillagers.Clear();
            for (int i = 0; i < _airTrees.Count; i++)
                if (_airTrees[i].Tf != null) Destroy(_airTrees[i].Tf.gameObject);
            _airTrees.Clear();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            if (_planet == null) { Destroy(gameObject); return; }
            if (_age < Duration)
            {
                _dir = SphericalMath.Rotate(_dir, _travel, TravelSpeed * dt / _planet.Data.Radius).normalized;
                SphericalMath.TangentBasis(_dir, out var t1, out var t2);
                _travel = SphericalMath.ProjectTangent(_travel, _dir, t1).normalized;
                if (_planet.TryGetGround(_dir, out var g, out _))
                    transform.SetPositionAndRotation(g, Quaternion.FromToRotation(Vector3.up, _dir));
                _sweepTimer -= dt;
                if (_sweepTimer <= 0f)
                {
                    _sweepTimer = 0.22f;
                    SweepStep68(false, out _, out _, out _, out _, out _);
                }
            }
            UpdateAirborne68(dt);
            float fade = _age < 0.7f ? _age / 0.7f : (_age > Duration - 1.2f ? Mathf.Clamp01((Duration - _age) / 1.2f) : 1f);
            if (_funnel != null)
            {
                _funnel.Rotate(0f, 440f * dt, 0f, Space.Self);
                _funnel.localScale = Vector3.one * Mathf.Clamp01(fade);
            }
            if (_age >= Duration && _airVillagers.Count == 0 && _airAnimals.Count == 0 && _airTrees.Count == 0)
                Destroy(gameObject);
        }
    }
}
