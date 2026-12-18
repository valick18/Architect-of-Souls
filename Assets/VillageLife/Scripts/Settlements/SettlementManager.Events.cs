using System;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Research and technologies, illness and healing, exploration discoveries, random events (wolves, travellers,
    /// omens, epidemics), festivals, the god's matchmaking, and the buildings unlocked by technologies.
    /// </summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Faith the god gains from events (ruins, omens, festivals). GodPowers subscribes.</summary>
        public event Action<float> FaithGained;

        // ---------- research ----------

        void HourlyResearch(SettlementRuntime rt)
        {
            var s = rt.Data;
            float bonus = TechTree.ResearchBonus(s);
            if (VillageLife.God.CommandmentsSystem90.Instance != null)
                bonus *= VillageLife.God.CommandmentsSystem90.Instance.ResearchMultiplier(s.SpeciesId);
            if (VillageLife.Rocketry.MultiPlanetManager90.Instance != null && VillageLife.Rocketry.MultiPlanetManager90.Instance.UpgradeCryo90)
                bonus *= 1.45f;
            foreach (var v in rt.Residents)
                if (v.AgeYears >= 16f) s.ResearchPoints += 0.015f * (0.5f + v.Traits.Intelligence) * bonus;   // Stage 61: slower, more rewarding tech pace
            var current = s.Researching >= 0 ? TechTree.Get((TechId)s.Researching) : null;
            if (current == null || TechTree.Has(s, current.Id))
            {
                current = CouncilResearch(s) ?? TechTree.Cheapest(s);
                s.Researching = current != null ? (int)current.Id : -1;
                s.PlayerResearch = false;
            }
            if (current == null || s.ResearchPoints < current.Cost) return;
            s.ResearchPoints -= current.Cost;
            s.Techs.Add((int)current.Id);
            s.Researching = -1;
            OnTechDiscovered27(rt, current);   // Stage 27: a statue for a great discovery
            Notifications.Post("«" + s.Name + "» відкрило технологію: " + current.Name + ". " + current.Description);
            s.PlayerResearch = false;
            var next = CouncilResearch(s) ?? TechTree.Cheapest(s);
            if (next != null) s.Researching = (int)next.Id;
        }

        public void SetResearch(SettlementData s, TechId id)
        {
            if (TechTree.Available(s, id)) { s.Researching = (int)id; s.PlayerResearch = true; }
        }

        public bool Enlighten(Vector3 dir, out string message)
        {
            var rt = RuntimeNear(dir, 120f, out message);
            if (rt == null) return false;
            rt.Data.ResearchPoints += 18f;
            message = "Осяяння: мудреці «" + rt.Data.Name + "» отримали 18 знань";
            return true;
        }

        // ---------- health ----------

        void HourlyHealth(SettlementRuntime rt)
        {
            float med = TechTree.MedicineFactor(rt.Data);
            foreach (var v in rt.Residents)
            {
                if (!v.Sick) continue;
                v.SickHours += 1f;
                v.Health -= IllnessDamage(rt.Data, v, med);   // Stage 26: knowledge of herbs and a remedy slow the illness down
                v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) - 4f);
                if (v.Health <= 0f) { _brain.Kill(v, rt, "хвороби"); continue; }
                if (_rng.NextDouble() < RecoveryChance(rt.Data, v, med) || v.SickHours > 72f)
                {
                    v.Sick = false;
                    v.SickHours = 0f;
                    Notifications.Post("«" + rt.Data.Name + "»: " + v.FirstName + (v.Gender == Gender.Female ? " одужала" : " одужав"));
                }
            }
        }

        void MakeSick(SettlementRuntime rt, VillagerData v)
        {
            if (v.Sick || !v.Alive) return;
            v.Sick = true;
            v.SickHours = 0f;
            Notifications.Post("«" + rt.Data.Name + "»: " + v.FirstName + (v.Gender == Gender.Female ? " захворіла" : " захворів") +
                               ". Лікуватиметься травами сам" + (v.Gender == Gender.Female ? "а" : "") + "; допоможуть і цілитель або сила «Зцілення».");
        }

        // ---------- daily events ----------

        void DailyEvents(SettlementRuntime rt, Season season)
        {
            var s = rt.Data;
            DailyTechEffects(rt, season);
            double sickChance = 0.015 * TechTree.MedicineFactor(s) * (season == Season.Winter ? 2.0 : 1.0);
            foreach (var v in rt.Residents) if (_rng.NextDouble() < sickChance) MakeSick(rt, v);

            if (_rng.NextDouble() > 0.4) return;
            int roll = _rng.Next(5);
            if (roll == 0 && rt.Population >= 4)
            {
                if (_rng.NextDouble() > TechTree.DefenseFactor(s) * 0.85f)
                {
                    Notifications.Post("«" + s.Name + "»: вартові помітили вовків біля села й відігнали їх");
                    return;
                }
                // Stage 70: trigger a real visible wild wolf pack raid (even without a pre-existing danger den)
                if (VillageLife.Animals.AnimalManager.Instance != null)
                {
                    VillageLife.Animals.AnimalManager.Instance.StartPackAttack(s, VillageLife.Animals.AnimalKind.Wolf, 0);
                    return;
                }
                if (s.Dangers.Count == 0) return;
                var victim = rt.Residents[_rng.Next(rt.Residents.Count)];
                if (victim.AgeYears < 12f) return;
                victim.Health = Mathf.Max(5f, victim.Health - 35f);
                victim.SetNeed(NeedType.Safety, 0f);
                Notifications.Post("«" + s.Name + "»: вовки напали на " + victim.FirstName + "! Вдарте блискавкою в лігво, щоб прогнати їх.");
            }
            else if (roll == 1 && rt.Population >= 3)   // Stage 26: travellers join villages of any size (was under 40)
            {
                var sp = SpeciesRegistry.Get(s.SpeciesId);
                Gender g = _rng.NextDouble() < 0.5 ? Gender.Male : Gender.Female;
                var v = _factory.Create(s.Id, sp.Id, g, 18f + (float)_rng.NextDouble() * 14f, FindLandNear(s.Center, s.Radius * 1.5f));
                AddVillager(v, rt);
                Notifications.Post("«" + s.Name + "»: до поселення прийш" + (g == Gender.Female ? "ла мандрівниця " : "ов мандрівник ") + v.FullName);
            }
            else if (roll == 2)
            {
                foreach (var v in rt.Residents) v.Happiness = Mathf.Min(100f, v.Happiness + 15f);
                FaithGained?.Invoke(10f);
                Notifications.Post("«" + s.Name + "»: над селом пролетіли журавлі. Люди вважають це добрим знаком (+10 віри).");
            }
            else if (roll == 3 && rt.Population >= 6)
            {
                int n = 0;
                foreach (var v in rt.Residents) if (_rng.NextDouble() < 0.25) { MakeSick(rt, v); n++; }
                if (n > 1) Notifications.Post("«" + s.Name + "»: почалася пошесть! Хворих: " + n);
            }
            else if (roll == 4 && season != Season.Winter)
            {
                SpawnBushes(rt, SphericalMath.RandomNearby(s.Center, s.Radius * 2f / _planet.Data.Radius, _rng), 3);
                Notifications.Post("«" + s.Name + "»: біля села виросли нові ягідні кущі");
            }
        }

        int SpawnBushes(SettlementRuntime rt, Vector3 around, int count)
        {
            var rng = new System.Random(_rng.Next());
            int planted = 0;
            for (int i = 0; i < count * 5 && planted < count; i++)
            {
                Vector3 d = SphericalMath.RandomNearby(around, 9f / _planet.Data.Radius, rng);
                if (_planet.Data.IsWater(d) || rt.NearestNode(d, 2.5f) != null) continue;
                if (WildNature.Instance != null && WildNature.Instance.IsCleared81(d)) continue;
                if (rt.Population > 0 && SphericalMath.ArcDistance(d, rt.Camp, _planet.Data.Radius) < Mathf.Max(rt.Radius * 1.15f, 16f)) continue;
                WorldDecorator.SpawnBerryBush(NatureOf30(rt), _planet, d, rng, CreateNode(rt, ResourceType.Berries, d, 8f, 5f));
                planted++;
            }
            return planted;
        }

        // ---------- exploration ----------

        void OnExplored(SettlementRuntime rt, VillagerData v, Vector3 at)
        {
            var s = rt.Data;
            s.ExploredCount++;
            double roll = _rng.NextDouble();
            string who = v.FirstName + (v.Gender == Gender.Female ? " знайшла" : " знайшов");
            if (roll < 0.3)
            {
                int n = SpawnBushes(rt, at, 3);
                if (n > 0) { s.Discoveries++; Notifications.Post("«" + s.Name + "»: " + who + " ягідну галявину (" + n + " кущі)"); }
            }
            else if (roll < 0.45)
            {
                s.Discoveries++;
                s.ResearchPoints += 25f;
                FaithGained?.Invoke(15f);
                Notifications.Post("«" + s.Name + "»: " + who + " стародавні руїни! +25 знань, +15 віри");
                ErectStatue(rt, v, 0, (v.Gender == Gender.Female ? "знайшла" : "знайшов") + " стародавні руїни");   // Stage 27
            }
            else if (roll < 0.6)
            {
                s.Discoveries++;
                s.Stock.Wood += 6f;
                s.Stock.Berries += 4f;
                Notifications.Post("«" + s.Name + "»: " + who + " покинутий табір і принесли трохи деревини та їжі");
            }
            else if (roll < 0.68 && s.Dangers.Count < 3)
            {
                var z = new DangerZone { Id = _nextDangerId++, Name = "Вовче лігво", Center = at, Radius = 11f };
                if (SphericalMath.ArcDistance(at, s.Center, _planet.Data.Radius) > 50f)
                {
                    s.Dangers.Add(z);
                    _dangerObjects[z.Id] = WorldDecorator.CreateDen(RootOf30(s.Id), _planet, at, new System.Random(z.Id));
                    v.SetNeed(NeedType.Safety, 10f);
                    Notifications.Post("«" + s.Name + "»: " + who + " вовче лігво. Обережно!");
                }
            }
            else v.Happiness = Mathf.Min(100f, v.Happiness + 5f);
        }

        // ---------- festivals and matchmaking ----------

        public bool StartFestival(Vector3 dir, out string message)
        {
            var rt = RuntimeNear(dir, 120f, out message);
            if (rt == null) return false;
            rt.Data.FestivalMinutesLeft = 150f;
            LaunchFestivalFireworks74(rt);
            message = "У «" + rt.Data.Name + "» почалося свято! Люди збираються біля вогнища.";
            FaithGained?.Invoke(5f);
            return true;
        }

        /// <summary>Stage 74 (report 002103): Launches real ascending skyrockets that explode into brilliant multi-color 3D fireworks high in the sky!</summary>
        public void LaunchFestivalFireworks74(SettlementRuntime rt, bool godOrdered = true)
        {
            if (rt == null || _planet == null) return;
            // Stage 81: Fireworks strictly require TechId.Fireworks to be unlocked!
            if (!Technologies.TechTree.Has(rt.Data, Technologies.TechId.Fireworks)) return;
            Vector3 up = rt.Camp.normalized;
            Vector3 center = _planet.ApproxSurfacePoint(rt.Camp);
            if (_planet.TryGetGround(rt.Camp, out var gp, out _)) center = gp;
            var go = new GameObject("FireworkShow74_" + rt.Data.Id);
            go.AddComponent<FireworkShow74>().StartShow(center, up, godOrdered ? 10 : 6);
        }

        sealed class FireworkShow74 : MonoBehaviour
        {
            Vector3 _origin, _up, _t1, _t2;
            int _remaining;
            float _nextDelay;
            readonly System.Collections.Generic.List<Rocket> _rockets = new System.Collections.Generic.List<Rocket>();
            readonly System.Collections.Generic.List<Spark> _sparks = new System.Collections.Generic.List<Spark>();
            static readonly Color[] Palette =
            {
                new Color(1.0f, 0.85f, 0.18f),
                new Color(1.0f, 0.24f, 0.34f),
                new Color(0.24f, 0.86f, 1.0f),
                new Color(0.95f, 0.36f, 1.0f),
                new Color(0.32f, 1.0f, 0.45f),
                new Color(1.0f, 0.56f, 0.14f)
            };

            sealed class Rocket { public GameObject Go; public Vector3 Start, Peak; public float T, Dur; public Color Col; }
            sealed class Spark { public GameObject Go; public Vector3 Vel; public float Age, Life; public float BaseScale; }

            public void StartShow(Vector3 origin, Vector3 up, int count)
            {
                _origin = origin; _up = up.normalized;
                SphericalMath.TangentBasis(_up, out _t1, out _t2);
                _remaining = count;
                _nextDelay = 0.05f;
            }

            void Update()
            {
                float dt = Time.deltaTime;
                if (_remaining > 0)
                {
                    _nextDelay -= dt;
                    if (_nextDelay <= 0f)
                    {
                        SpawnRocket();
                        _remaining--;
                        _nextDelay = UnityEngine.Random.Range(0.45f, 1.05f);
                    }
                }
                for (int i = _rockets.Count - 1; i >= 0; i--)
                {
                    var r = _rockets[i];
                    r.T += dt / r.Dur;
                    if (r.Go != null) r.Go.transform.position = Vector3.Lerp(r.Start, r.Peak, 1f - Mathf.Pow(1f - Mathf.Clamp01(r.T), 2f));
                    if (r.T >= 1f)
                    {
                        Explode(r.Peak, r.Col);
                        if (r.Go != null) Destroy(r.Go);
                        _rockets.RemoveAt(i);
                    }
                }
                for (int i = _sparks.Count - 1; i >= 0; i--)
                {
                    var sp = _sparks[i];
                    sp.Age += dt;
                    if (sp.Age >= sp.Life || sp.Go == null)
                    {
                        if (sp.Go != null) Destroy(sp.Go);
                        _sparks.RemoveAt(i);
                        continue;
                    }
                    sp.Vel -= _up * (4.2f * dt);
                    sp.Vel *= Mathf.Exp(-1.1f * dt);
                    sp.Go.transform.position += sp.Vel * dt;
                    float fade = 1f - sp.Age / sp.Life;
                    sp.Go.transform.localScale = Vector3.one * (sp.BaseScale * Mathf.Max(0.05f, fade));
                }
                if (_remaining <= 0 && _rockets.Count == 0 && _sparks.Count == 0) Destroy(gameObject);
            }

            void SpawnRocket()
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float rad = UnityEngine.Random.Range(1.5f, 6.5f);
                Vector3 off = (_t1 * Mathf.Cos(ang) + _t2 * Mathf.Sin(ang)) * rad;
                Vector3 start = _origin + off + _up * 1.4f;
                Vector3 peak = start + _up * UnityEngine.Random.Range(14f, 22f) + (_t1 * UnityEngine.Random.Range(-1.8f, 1.8f) + _t2 * UnityEngine.Random.Range(-1.8f, 1.8f));
                Color col = Palette[UnityEngine.Random.Range(0, Palette.Length)];
                var mat = MaterialFactory.NewGlow(new Color(1f, 0.92f, 0.55f), 4.0f, true, false, 0) ?? MaterialFactory.Get(col);
                // Stage 90 (report_20261210_114534): round glowing shell + tapering TrailRenderer streak (no square block!)
                var go = PrimitiveFactory.Create("FwRocket", PrimitiveType.Sphere, transform, start, Vector3.one * 0.13f, mat);
                go.transform.rotation = Quaternion.FromToRotation(Vector3.up, _up);
                var tr = go.AddComponent<TrailRenderer>();
                tr.time = 0.32f;
                tr.startWidth = 0.11f;
                tr.endWidth = 0.0f;
                tr.sharedMaterial = mat;
                tr.startColor = new Color(1f, 0.94f, 0.62f, 1f);
                tr.endColor = new Color(1f, 0.50f, 0.12f, 0f);
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _rockets.Add(new Rocket { Go = go, Start = start, Peak = peak, T = 0f, Dur = UnityEngine.Random.Range(0.65f, 0.95f), Col = col });
            }

            void Explode(Vector3 pos, Color col)
            {
                var mat = MaterialFactory.NewGlow(col, 4.5f, true, false, 0) ?? MaterialFactory.Get(col);
                Color col2 = Palette[UnityEngine.Random.Range(0, Palette.Length)];
                var mat2 = MaterialFactory.NewGlow(col2, 4.0f, true, false, 0) ?? MaterialFactory.Get(col2);
                var gold = MaterialFactory.NewGlow(new Color(1f, 0.92f, 0.45f), 4.8f, true, false, 0) ?? MaterialFactory.Get(Color.yellow);
                // Crisp spherical chrysanthemum burst (outer ring + golden inner core)
                int count = 34;
                for (int i = 0; i < count; i++)
                {
                    bool core = i < 10;
                    Vector3 dir = UnityEngine.Random.onUnitSphere;
                    float spd = core ? UnityEngine.Random.Range(2.4f, 4.2f) : UnityEngine.Random.Range(6.2f, 8.6f);
                    float sz = core ? UnityEngine.Random.Range(0.11f, 0.16f) : UnityEngine.Random.Range(0.13f, 0.21f);
                    var mUse = core ? gold : ((i % 3 == 0) ? mat2 : mat);
                    var go = PrimitiveFactory.Create("FwSpark", PrimitiveType.Sphere, transform, pos, Vector3.one * sz, mUse);
                    _sparks.Add(new Spark { Go = go, Vel = dir * spd, Age = 0f, Life = core ? UnityEngine.Random.Range(0.8f, 1.2f) : UnityEngine.Random.Range(1.3f, 2.0f), BaseScale = sz });
                }
                VillageLife.Audio.AudioManager.PlayAt(VillageLife.Audio.AudioManager.Sfx.Firework, pos, 0.85f);
            }
        }

        /// <summary>The god finds a partner for a single adult: the best liked possible partner in the village.</summary>
        public bool Matchmake(VillagerData v, out string message)
        {
            message = null;
            var rt = GetRuntime(v.SettlementId);
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            if (rt == null) return false;
            if (v.IsMarried) { message = v.FirstName + " вже має пару"; return false; }
            if (sp.StageOf(v.AgeYears) < LifeStage.Adult) { message = v.FirstName + " ще замолоде для сім'ї"; return false; }
            VillagerData best = null;
            float bestScore = float.MinValue;
            foreach (var o in rt.Residents)
            {
                if (o == v || !SocialUtil.GodMayPair(v, o) || sp.StageOf(o.AgeYears) < LifeStage.Adult) continue;   // Stage 28: the god may pair relatives
                float score = SocialUtil.ValueOf(v, o.Id) - Mathf.Abs(o.AgeYears - v.AgeYears) * 0.5f;
                if (score > bestScore) { bestScore = score; best = o; }
            }
            if (best == null) { message = "У поселенні немає вільної пари для " + v.FirstName + ". Створіть людину протилежної статі поруч."; return false; }
            SocialUtil.Change(v, best, 40f);
            Marry(rt, v, best, false);
            message = "Бог поєднав долі: " + v.FirstName + " і " + best.FirstName + " тепер сім'я";
            return true;
        }

        public bool HealOne(VillagerData v)
        {
            if (v == null || !v.Alive) return false;
            v.Sick = false;
            v.SickHours = 0f;
            v.Health = 100f;
            v.SetNeed(NeedType.Food, v.Need(NeedType.Food) + 40f);
            v.SetNeed(NeedType.Water, v.Need(NeedType.Water) + 40f);
            v.SetNeed(NeedType.Rest, 100f);
            return true;
        }

        // ---------- technology effects ----------

        /// <summary>
        /// Daily effects of technologies: food spoilage (slower with pottery and a granary), clothes from the
        /// weavers (happiness, uses wool), irrigated farm fields.
        /// </summary>
        void DailyTechEffects(SettlementRuntime rt, Season season)
        {
            var s = rt.Data;
            var st = s.Stock;
            float decay = TechTree.FoodDecayFactor(s) * (season == Season.Summer ? 1.5f : season == Season.Winter ? 0.5f : 1f);
            float spoiled = 0f;
            spoiled += Spoil(ref st.Berries, 0.03f * decay);
            spoiled += Spoil(ref st.Fish, 0.06f * decay);
            spoiled += Spoil(ref st.Meat, 0.05f * decay);
            spoiled += Spoil(ref st.Milk, 0.12f * decay);
            if (spoiled >= 3f && rt.Population > 0 && _rng.NextDouble() < 0.15)
                Notifications.Post("«" + s.Name + "»: зіпсувалося " + spoiled.ToString("0") + " од. їжі" +
                                   (TechTree.Has(s, TechId.Pottery) ? "" : ". Гончарство й комора збережуть запаси довше."));

            if (TechTree.Has(s, TechId.Weaving) && rt.Population > 0)
            {
                float woolUse = Mathf.Min(st.Wool, Mathf.Max(1f, rt.Population * 0.1f));
                bool hasWool = woolUse >= 1f;
                if (hasWool) st.Wool -= woolUse;
                float joy = TechTree.ClothingHappiness(s, hasWool);
                foreach (var v in rt.Residents) v.Happiness = Mathf.Min(100f, v.Happiness + joy);
            }

            // Stage 13: a tavern cheers people up and brings them together, a shrine strengthens the faith
            if (rt.Population > 0 && TechTree.HasBuilding(s, BuildingType.Tavern))
                foreach (var v in rt.Residents)
                {
                    v.Happiness = Mathf.Min(100f, v.Happiness + 2.5f);
                    v.SetNeed(NeedType.Social, Mathf.Min(100f, v.Need(NeedType.Social) + 15f));
                }
            if (rt.Population > 0 && TechTree.HasBuilding(s, BuildingType.Shrine))
            {
                foreach (var v in rt.Residents) v.Happiness = Mathf.Min(100f, v.Happiness + 1f);
                FaithSink?.Invoke(0.5f + rt.Population * 0.05f);
            }

            RefreshFarmNodes(rt);
        }

        /// <summary>Removes a share of a stock above a small untouched reserve; returns the spoiled amount.</summary>
        static float Spoil(ref float amount, float share)
        {
            const float reserve = 4f;
            if (amount <= reserve) return 0f;
            float loss = (amount - reserve) * Mathf.Clamp01(share);
            amount -= loss;
            return loss;
        }

        /// <summary>Irrigation makes fields regrow faster and hold more food (applied daily, so shared techs work too).</summary>
        void RefreshFarmNodes(SettlementRuntime rt)
        {
            float k = TechTree.FarmYieldFactor(rt.Data);
            foreach (var b in rt.Data.Buildings)
            {
                if (b.Type != BuildingType.Farm || b.NodeId < 0 || b.Crop >= 0) continue;   // Stage 18: crop fields grow by their own cycle
                var n = rt.GetNode(b.NodeId);
                if (n == null) continue;
                n.RegenPerDay = FarmRegen * k;
                n.MaxAmount = FarmAmount * (k > 1f ? 1.35f : 1f);
            }
        }

        const float FarmAmount = 30f, FarmRegen = 18f;

        // ---------- technology buildings ----------

        bool TryPlanTechBuilding(SettlementRuntime rt, int pop)
        {
            var s = rt.Data;
            int farms = 0, wells = 0, pens = 0, towers = 0, shops = 0, granaries = 0, shrines = 0, smithies = 0, taverns = 0, barns = 0, schools = 0;
            foreach (var b in s.Buildings)
            {
                switch (b.Type)
                {
                    case BuildingType.Farm: farms++; break;
                    case BuildingType.Well: wells++; break;
                    case BuildingType.Pen: pens++; break;
                    case BuildingType.Watchtower: towers++; break;
                    case BuildingType.Workshop: shops++; break;
                    case BuildingType.Granary: granaries++; break;
                    case BuildingType.Shrine: shrines++; break;
                    case BuildingType.Smithy: smithies++; break;
                    case BuildingType.Tavern: taverns++; break;
                    case BuildingType.Barn: barns++; break;
                    case BuildingType.School: schools++; break;   // Fix pack 6B
                }
            }
            BuildingType? type = null;
            if (WellWanted(rt, pop, wells)) type = BuildingType.Well;   // Fix pack 6B: was one well only (wells == 0 && (!HasWater || pop >= 8)); now 1 per ~10 people when water is far or people were thirsty
            else if (TechTree.Has(s, TechId.Farming) && pop >= 5 && farms < 1 + pop / 10) type = BuildingType.Farm;
            // Stage 31: an overcrowded school (more than 8 pupils for each) comes before the granary and the workshop
            else if (schools > 0 && BuildingCatalog.Unlocked(BuildingType.School, s) && SchoolWanted(rt, schools)) type = BuildingType.School;
            else if (pens == 0 && BuildingCatalog.Unlocked(BuildingType.Pen, s) && (TechTree.Has(s, TechId.Herding) || TameAnimals(s.Id) > 0))
                type = BuildingType.Pen;
            else if (pop >= 4 && BuildingCatalog.Unlocked(BuildingType.Watchtower, s) && (towers == 0 && s.Dangers.Count > 0 || towers < pop / 20))   // Stage 34: one per 20 people
                type = BuildingType.Watchtower;
            else if (granaries < 1 + pop / 35 && pop >= 8 && BuildingCatalog.Unlocked(BuildingType.Granary, s)) type = BuildingType.Granary;
            else if (shops < 1 + pop / 35 && pop >= 8 && BuildingCatalog.Unlocked(BuildingType.Workshop, s)) type = BuildingType.Workshop;
            else if (BuildingCatalog.Unlocked(BuildingType.School, s) && SchoolWanted(rt, schools)) type = BuildingType.School;   // Fix pack 6B: 4+ children
            else if (GardenWanted27(rt, pop)) type = BuildingType.Garden;   // Stage 27: an orchard
            // Stage 13: more kinds of buildings, and more (bigger) pens when the herd grows
            else if (shrines == 0 && pop >= 6) type = BuildingType.Shrine;
            else if (smithies < 1 + pop / 40 && pop >= 8 && BuildingCatalog.Unlocked(BuildingType.Smithy, s)) type = BuildingType.Smithy;
            else if (taverns < 1 + pop / 35 && pop >= 10 && BuildingCatalog.Unlocked(BuildingType.Tavern, s)) type = BuildingType.Tavern;
            else if (barns < Mathf.Min(6, 1 + TameAnimals(s.Id) / 4) && BuildingCatalog.Unlocked(BuildingType.Barn, s) && (TameAnimals(s.Id) >= 3 || pop >= 10))   // Stage 73: 4 animals per barn
                type = BuildingType.Barn;
            else if (pens > 0 && pens < 6 && BuildingCatalog.Unlocked(BuildingType.Pen, s) &&
                     (TameAnimals(s.Id) > pens * 4 || (VillageLife.Animals.AnimalManager.Instance != null && VillageLife.Animals.AnimalManager.Instance.TameKinds(s.Id) > pens)))
                type = BuildingType.Pen;   // Stage 73: 4 animals per pen so villages build more enclosures
            if (!type.HasValue) type = PlanFoodBuilding(rt, pop);   // Stage 18: stores, mills, bakeries...
            if (!type.HasValue) return false;
            var spot = FindBuildingSpot(rt, type.Value);
            if (!spot.HasValue && WidenLevelGround28(rt)) spot = FindBuildingSpot(rt, type.Value);   // Stage 28: more level ground
            if (!spot.HasValue) return false;
            PlaceBuilding(rt, type.Value, spot.Value, false);
            return true;
        }

        /// <summary>Number of living tame animals owned by the settlement (0 when the animal system is absent).</summary>
        static int TameAnimals(int settlementId)
        {
            var am = VillageLife.Animals.AnimalManager.Instance;
            if (am == null || am.Animals == null) return 0;
            int n = 0;
            foreach (var a in am.Animals) if (a != null && a.Alive && a.Tame && a.OwnerSettlementId == settlementId) n++;
            return n;
        }

        void OnTechBuildingCompleted(SettlementRuntime rt, BuildingData b)
        {
            if (b.NodeId >= 0) return;
            if (b.Type == BuildingType.Farm)
            {
                b.NodeId = CreateNode(rt, ResourceType.Berries, b.Position, FarmAmount, FarmRegen).Id;
                RefreshFarmNodes(rt);
            }
            else if (b.Type == BuildingType.Well)
            {
                b.NodeId = CreateNode(rt, ResourceType.Water, b.DoorPosition, 0f, 0f).Id;
                rt.Data.HasWater = true;
            }
            else if (b.Type == BuildingType.Watchtower)
                Notifications.Post(b.Level >= 2
                    ? Loc.T("«" + rt.Data.Name + "»: кам'яна вежа завершена — огляд і захист поселення значно посилено (+50%)!",
                            "«" + rt.Data.Name + "»: Stone Watchtower completed — settlement vision and defense greatly strengthened (+50%)!")
                    : "«" + rt.Data.Name + "»: з вартової вежі видно хижаків здалеку, напади стануть рідшими");
            else if (b.Type == BuildingType.Workshop)
                Notifications.Post("«" + rt.Data.Name + "»: у майстерні кращі знаряддя, уся робота +10%");
            else if (b.Type == BuildingType.Granary)
                Notifications.Post("«" + rt.Data.Name + "»: у коморі їжа псується значно повільніше");
            else if (b.Type == BuildingType.Pen)
                Notifications.Post("«" + rt.Data.Name + "»: загін для худоби готовий, приручені тварини мають дім");
            else if (b.Type == BuildingType.Shrine)
                Notifications.Post("«" + rt.Data.Name + "»: зведено святилище Творця: молитви тут дають більше віри", b.Position);
            else if (b.Type == BuildingType.Smithy)
                Notifications.Post("«" + rt.Data.Name + "»: у кузні кують знаряддя, уся робота +8%", b.Position);
            else if (b.Type == BuildingType.Tavern)
                Notifications.Post("«" + rt.Data.Name + "»: відкрилася корчма, люди вечорами збираються разом", b.Position);
            else if (b.Type == BuildingType.Barn)
                Notifications.Post("«" + rt.Data.Name + "»: збудовано хлів, на пасовищі вміщується більше худоби", b.Position);
            else if (b.Type == BuildingType.Garden)   // Stage 27
                CreateGardenPlots27(rt, b);
            else if (b.Type == BuildingType.School)   // Fix pack 6B
                Notifications.Post("«" + rt.Data.Name + "»: відкрилася школа! Удень діти вчитимуться грамоти й ремесел", b.Position);
        }
    }
}
