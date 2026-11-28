using UnityEngine;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// What the god can do to the world. Creating people is the core act: the first human founds a settlement,
    /// the next one of the opposite sex nearby becomes the partner, and from there the couple lives on its own.
    /// Other powers help (food, harvest, rain, healing, fertility, inspiration, forests, lightning on predators).
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float JoinDistance = 120f;

        public VillagerData CreateHuman(Vector3 dir, Gender gender, SpeciesDefinition sp, out string message)
        {
            dir.Normalize();
            message = null;
            var near = NearestSettlement(dir, JoinDistance);
            if (_planet.Data.IsWater(dir))
            {
                // Stage 28: next to a village the person appears on its dry ground (or its deck); far from villages a shallow
                // shore water takes a new village on stilts; deep water stays forbidden
                if (near != null) dir = FindLandNear(near.Center, 6f);
                else if (!WaterSiteOk(dir, out string why)) { message = why ?? "Людину не можна створити у воді"; return null; }
            }
            SettlementRuntime rt;
            bool founded = false;
            if (near != null) rt = GetRuntime(near.Id);
            else
            {
                rt = CreateSettlement(dir, null, sp);
                founded = true;
            }
            var v = _factory.Create(rt.Data.Id, sp.Id, gender, 19f + (float)_rng.NextDouble() * 5f, dir);
            v.CreatedByGod = true;
            v.Needs = new[] { 95f, 95f, 95f, 100f, 60f, 95f };
            AddVillager(v, rt);

            // The god gives a partner: pair with the nearest single adult of the opposite sex.
            VillagerData partner = null;
            float best = 40f;
            foreach (var o in rt.Residents)
            {
                if (o == v || !SocialUtil.GodMayPair(v, o) || SpeciesRegistry.Get(o.SpeciesId).StageOf(o.AgeYears) < LifeStage.Adult) continue;   // Stage 28
                float d = SphericalMath.ArcDistance(o.Position, dir, _planet.Data.Radius);
                if (d < best) { best = d; partner = o; }
            }
            if (partner != null)
            {
                SocialUtil.Change(v, partner, 50f);
                Marry(rt, v, partner, false);
                message = "Створено " + (gender == Gender.Male ? "чоловіка " : "жінку ") + v.FirstName + ". " + partner.FirstName + " і " +
                          v.FirstName + " стали парою, тепер вони житимуть разом.";
            }
            else if (founded)
                message = "Створено першу людину: " + v.FullName + ". Поруч виникло поселення «" + rt.Data.Name + "». Створіть їй пару!";
            else
                message = "Створено " + (gender == Gender.Male ? "чоловіка " : "жінку ") + v.FullName + " у поселенні «" + rt.Data.Name + "»";
            return v;
        }

        SettlementRuntime RuntimeNear(Vector3 dir, float max, out string message)
        {
            var s = NearestSettlement(dir, max);
            message = s == null ? "Поруч немає поселення" : null;
            return s != null ? GetRuntime(s.Id) : null;
        }

        public bool GiftFood(Vector3 dir, out string message)
        {
            var rt = RuntimeNear(dir, 90f, out message);
            if (rt == null) return false;
            float amount = 12f + rt.Population * 2f;
            rt.Stock.Berries += amount * 0.6f;
            rt.Stock.Fish += amount * 0.4f;
            message = "«" + rt.Data.Name + "» отримало дар: " + amount.ToString("0") + " їжі";
            return true;
        }

        public bool GiftWood(Vector3 dir, out string message)
        {
            var rt = RuntimeNear(dir, 90f, out message);
            if (rt == null) return false;
            rt.Stock.Wood += 15f;
            message = "«" + rt.Data.Name + "» отримало 15 деревини";
            return true;
        }

        /// <summary>Stage 30: the god's gift of stone (12), like the gift of wood.</summary>
        public bool GiftStone30(Vector3 dir, out string message)
        {
            var rt = RuntimeNear(dir, 90f, out message);
            if (rt == null) return false;
            rt.Stock.Stone += 12f;
            message = "«" + rt.Data.Name + "» отримало 12 каменю";
            return true;
        }

        public bool BlessHarvest(Vector3 dir, float radius, out string message)
        {
            var rt = RuntimeNear(dir, 90f, out message);
            if (rt == null) return false;
            int refilled = 0;
            foreach (var n in rt.Nodes)
            {
                if (n.Infinite || SphericalMath.ArcDistance(n.Position, dir, _planet.Data.Radius) > radius) continue;
                n.Amount = n.MaxAmount;
                refilled++;
            }
            int planted = 0;
            var rng = new System.Random(_rng.Next());
            for (int i = 0; i < 20 && planted < 5; i++)
            {
                Vector3 d = SphericalMath.RandomNearby(dir, radius * 0.7f / _planet.Data.Radius, rng);
                if (_planet.Data.IsWater(d) || rt.NearestNode(d, 2.5f) != null || IsBuiltUp(rt, d)) continue;   // Stage 24: not on built ground
                WorldDecorator.SpawnBerryBush(NatureOf30(rt), _planet, d, rng, CreateNode(rt, ResourceType.Berries, d, 8f, 5f));
                planted++;
            }
            message = "Благословення врожаю: відновлено " + refilled + " джерел їжі та деревини, виросло " + planted + " кущів ягід";
            return true;
        }

        public bool PlantForest(Vector3 dir, out string message)
        {
            // Stage 51: allow planting trees anywhere on dry land across the planet (even far from any settlement!)
            var rt = RuntimeNear(dir, 110f, out _);
            Transform parent = rt != null ? NatureOf30(rt) : _planet.transform;
            var rng = new System.Random(_rng.Next());
            int planted = 0;
            for (int i = 0; i < 36 && planted < 10; i++)
            {
                Vector3 d = SphericalMath.RandomNearby(dir, 12f / _planet.Data.Radius, rng);
                var s = _planet.Data.Sample(d);
                if (s.IsWater) continue;
                if (rt != null)
                {
                    if (rt.NearestNode(d, 2.8f) != null || SphericalMath.ArcDistance(d, rt.Camp, _planet.Data.Radius) < 8f) continue;
                    bool blocked = false;
                    foreach (var b in rt.Data.Buildings) if (SphericalMath.ArcDistance(d, b.Position, _planet.Data.Radius) < 5f) blocked = true;
                    if (blocked || IsBuiltUp(rt, d) || StatueBlocks27(rt, d, 3.8f)) continue;
                }
                var biome = s.Biome == Biome.Desert || s.Biome == Biome.Beach ? Biome.Grassland : s.Biome;
                ResourceNode node = rt != null ? CreateNode(rt, ResourceType.Wood, d, 26f, 1.4f) : null;
                WorldDecorator.SpawnTree(parent, _planet, d, rng, node, biome);
                planted++;
            }
            message = planted > 0 ? "Виріс новий гай: " + planted + " дерев" : "Тут немає місця для лісу (вода або забудова)";
            return planted > 0;
        }

        public int Heal(Vector3 dir, float radius)
        {
            int n = 0;
            foreach (var v in _villagerList)
            {
                if (SphericalMath.ArcDistance(v.Position, dir, _planet.Data.Radius) > radius) continue;
                v.Health = 100f;
                v.SetNeed(NeedType.Food, v.Need(NeedType.Food) + 40f);
                v.SetNeed(NeedType.Water, v.Need(NeedType.Water) + 40f);
                v.SetNeed(NeedType.Rest, 100f);
                v.SetNeed(NeedType.Safety, 100f);
                v.Happiness = Mathf.Min(100f, v.Happiness + 20f);
                n++;
            }
            return n;
        }

        public int BlessFertility(Vector3 dir, float radius)
        {
            int n = 0;
            foreach (var rt in _runtimes)
                foreach (var v in rt.Residents)
                {
                    if (!v.Alive || v.Gender != Gender.Female || SphericalMath.ArcDistance(v.Position, dir, _planet.Data.Radius) > radius) continue;
                    var sp = SpeciesRegistry.Get(v.SpeciesId);
                    if (v.Pregnant) { v.PregnancyYears = Mathf.Max(v.PregnancyYears, sp.PregnancyYears * 0.9f); n++; }
                    else if (v.IsMarried) { v.BirthCooldownYears = 0f; if (TryConceive(rt, v, sp, 10f)) n++; }
                    else if (TryBlessedConception(rt, v, sp)) n++;   // Fix pack 6: a single adult woman: no husband needed, no father
                }
            return n;
        }

        public int Inspire(Vector3 dir, float radius)
        {
            int n = 0;
            double until = _clock.State.TotalMinutes + SimulationTime.MinutesPerDay;
            foreach (var v in _villagerList)
            {
                if (SphericalMath.ArcDistance(v.Position, dir, _planet.Data.Radius) > radius) continue;
                v.InspiredUntil = until;
                v.Happiness = Mathf.Min(100f, v.Happiness + 10f);
                n++;
            }
            return n;
        }

        /// <summary>Lets children in the area grow up faster (+3 years).</summary>
        public int Grow(Vector3 dir, float radius)
        {
            int n = 0;
            foreach (var v in _villagerList)
            {
                if (v.AgeYears >= 16f || SphericalMath.ArcDistance(v.Position, dir, _planet.Data.Radius) > radius) continue;
                v.AgeYears = Mathf.Min(16f, v.AgeYears + 3f);
                n++;
            }
            return n;
        }

        public bool Smite(Vector3 dir, out string message)
        {
            message = "Поруч немає хижаків";
            foreach (var rt in _runtimes)
            {
                for (int i = rt.Data.Dangers.Count - 1; i >= 0; i--)
                {
                    var z = rt.Data.Dangers[i];
                    if (SphericalMath.ArcDistance(z.Center, dir, _planet.Data.Radius) > z.Radius + 12f) continue;
                    rt.Data.Dangers.RemoveAt(i);
                    if (_dangerObjects.TryGetValue(z.Id, out var go) && go != null) Destroy(go);
                    _dangerObjects.Remove(z.Id);
                    message = "Блискавка вигнала вовків із лігва біля «" + rt.Data.Name + "». Тепер там безпечно.";
                    return true;
                }
            }
            return false;
        }

        public bool SendRain(Vector3 dir, out string message)
        {
            var rt = RuntimeNear(dir, 120f, out message);
            if (rt == null) return false;
            rt.Data.RainMinutesLeft = Mathf.Max(rt.Data.RainMinutesLeft, 240f);
            foreach (var v in rt.Residents) v.SetNeed(NeedType.Water, v.Need(NeedType.Water) + 50f);
            message = "Над «" + rt.Data.Name + "» пішов благодатний дощ";
            return true;
        }
    }
}
