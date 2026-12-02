using System.Collections.Generic;
using UnityEngine;
using VillageLife.Animals;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.God;
using VillageLife.Jobs;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Live simulation state of one settlement: residents, resource nodes, buildings, stock, dangers, weather
    /// and local time. Implements the village context for villager brains. No MonoBehaviour: simulated whether
    /// rendered or not. Queries scan only this settlement's own registries (region-based search).
    /// </summary>
    public sealed class SettlementRuntime : IVillageContext
    {
        public readonly SettlementData Data;
        readonly PlanetData _planet;
        public readonly List<VillagerData> Residents = new List<VillagerData>();
        public readonly List<ResourceNode> Nodes = new List<ResourceNode>();
        readonly Dictionary<int, ResourceNode> _nodeById = new Dictionary<int, ResourceNode>();
        readonly Dictionary<int, VillagerData> _villagerById = new Dictionary<int, VillagerData>();
        readonly Dictionary<int, BuildingData> _buildingById = new Dictionary<int, BuildingData>();

        /// <summary>Hour at longitude 0; set every tick by the manager.</summary>
        public float UtcHour = 12f;
        public double Now;
        /// <summary>Raised when an explorer reaches the target point (the manager rolls a discovery).</summary>
        public System.Action<SettlementRuntime, VillagerData, Vector3> Explored;
        readonly System.Random _rng = new System.Random();

        public SettlementRuntime(SettlementData data, PlanetData planet)
        {
            Data = data;
            _planet = planet;
            foreach (var b in data.Buildings) _buildingById[b.Id] = b;
        }

        public int SettlementId => Data.Id;
        public Vector3 Camp => Data.Center;
        public float Radius => Data.Radius;
        public int Population => Residents.Count;
        public Stockpile Stock => Data.Stock;
        public double NowMinutes => Now;
        public bool IsRaining => Data.IsRaining;
        public PlanetData Planet => _planet;

        public float WoodDemand
        {
            get
            {
                float sum = 0f;
                foreach (var b in Data.Buildings) sum += b.WoodNeeded;
                return sum;
            }
        }

        public void AddNode(ResourceNode n) { Nodes.Add(n); _nodeById[n.Id] = n; }
        /// <summary>Stage 19: a node destroyed for good (meteor).</summary>
        public void RemoveNode(ResourceNode n) { if (n == null) return; Nodes.Remove(n); _nodeById.Remove(n.Id); }

        public void AddBuilding(BuildingData b)
        {
            Data.Buildings.Add(b);
            _buildingById[b.Id] = b;
        }

        public void AddResident(VillagerData v)
        {
            Residents.Add(v);
            _villagerById[v.Id] = v;
            if (!Data.Residents.Contains(v.Id)) Data.Residents.Add(v.Id);
        }

        public void RemoveResident(VillagerData v)
        {
            Residents.Remove(v);
            _villagerById.Remove(v.Id);
            Data.Residents.Remove(v.Id);
            foreach (var b in Data.Buildings) b.Residents.Remove(v.Id);
        }

        public float LocalHour(Vector3 dir) => SphericalMath.LocalSolarHour(UtcHour, dir);

        public bool IsNightAt(Vector3 dir)
        {
            float h = LocalHour(dir);
            return h < 6f || h >= 21f;
        }

        public float DangerAt(Vector3 dir)
        {
            float best = 0f;
            for (int i = 0; i < Data.Dangers.Count; i++)
            {
                var z = Data.Dangers[i];
                float d = SphericalMath.ArcDistance(dir, z.Center, _planet.Radius);
                if (d < z.Radius) best = Mathf.Max(best, 1f - 0.5f * d / z.Radius);
            }
            // predators attacking the village (pack raids) are a moving danger
            var threats = AnimalManager.Instance != null ? AnimalManager.Instance.ThreatsOf(Data.Id) : null;
            if (threats != null)
                for (int i = 0; i < threats.Count; i++)
                {
                    var a = threats[i];
                    if (a == null || !a.Alive) continue;
                    float d = SphericalMath.ArcDistance(dir, a.Position, _planet.Radius);
                    if (d < ThreatRadius) best = Mathf.Max(best, 1f - 0.5f * d / ThreatRadius);
                }
            return best;
        }

        public TaskPriority PriorityFor(WorkCategory category) =>
            category == WorkCategory.Food ? Data.FoodPriority : category == WorkCategory.Wood ? Data.WoodPriority : Data.BuildPriority;

        public ResourceNode GetNode(int id) => id >= 0 && _nodeById.TryGetValue(id, out var n) ? n : null;
        public VillagerData GetVillager(int id) => id >= 0 && _villagerById.TryGetValue(id, out var v) ? v : null;
        public BuildingData GetBuilding(int id) => id >= 0 && _buildingById.TryGetValue(id, out var b) ? b : null;

        public ResourceNode FindNode(ResourceType type, Vector3 from, float maxDistance, VillagerData forVillager, bool forWork)
        {
            ResourceNode best = null;
            float bestDist = maxDistance;
            bool brave = forVillager != null && forVillager.Traits.Bravery > 0.7f;
            for (int i = 0; i < Nodes.Count; i++)
            {
                var n = Nodes[i];
                if (n.Type != type || !n.Available) continue;
                if (forWork && n.Workers >= n.MaxWorkers) continue;
                if (!brave && DangerAt(n.Position) > 0f) continue;
                float d = SphericalMath.ArcDistance(from, n.Position, _planet.Radius);
                if (d < bestDist) { best = n; bestDist = d; }
            }
            return best;
        }

        public ResourceNode NearestNode(Vector3 from, float maxDistance)
        {
            ResourceNode best = null;
            float bestDist = maxDistance;
            foreach (var n in Nodes)
            {
                float d = SphericalMath.ArcDistance(from, n.Position, _planet.Radius);
                if (d < bestDist) { best = n; bestDist = d; }
            }
            return best;
        }

        public VillagerData FindSocialPartner(VillagerData v, float maxDistance)
        {
            VillagerData best = null;
            float bestDist = maxDistance;
            for (int i = 0; i < Residents.Count; i++)
            {
                var o = Residents[i];
                if (o == v || !o.Alive || o.PartnerId >= 0 || o.Carried || o.Possessed || o.IsBound) continue;
                if (o.Action != ActionType.Idle && o.Action != ActionType.Wander && o.Action != ActionType.Rest && o.Action != ActionType.Play) continue;
                if (o.Need(NeedType.Social) > 85f) continue;
                float d = SphericalMath.ArcDistance(v.Position, o.Position, _planet.Radius);
                d -= SocialUtil.ValueOf(v, o.Id) * 0.1f;          // prefer friends
                if (o.Id == v.SpouseId) d -= 15f;                 // and family
                else if (SocialUtil.CanCourt(v, o))                 // and possible partners
                {
                    d -= 6f;
                    // Fix pack 5: a single adult seeks out a partner of a fitting age first, the more so the more it likes him / her
                    if (Mathf.Abs(o.AgeYears - v.AgeYears) <= 15f && (v.LoverId < 0 || v.LoverId == o.Id) && (o.LoverId < 0 || o.LoverId == v.Id))
                        d -= 6f + Mathf.Clamp(SocialUtil.ValueOf(v, o.Id), 0f, 60f) * 0.1f;
                }
                if (d < bestDist) { best = o; bestDist = d; }
            }
            return best;
        }

        /// <summary>Stage 23: (villager, site): the site is the home of the villager's family (set by SettlementManager).</summary>
        public static System.Func<VillagerData, BuildingData, bool> FamilyHome;

        public BuildingData FindBuildSite(VillagerData v)
        {
            BuildingData best = null;
            float bestScore = float.MinValue;
            foreach (var b in Data.Buildings)
            {
                if (!b.UnderConstruction) continue;
                bool family = FamilyHome != null && FamilyHome(v, b);   // Stage 23: the family and the parents build their home first
                if (b.Builders >= BuildingCatalog.MaxBuilders + (family ? 3 : 0)) continue;
                if (b.WoodNeeded > 0.01f && Stock.Wood < 1f) continue;
                float d = SphericalMath.ArcDistance(v.Position, b.Position, _planet.Radius);
                float score = b.Progress01 * 40f - d - b.Builders * 8f + (b.OrderedByGod ? 30f : 0f) + (b.Type == BuildingType.Hut && b.Level == 0 ? 10f : 0f) + (family ? 80f : 0f) +
                              (b.Type == BuildingType.Well ? 25f : 0f);   // Fix pack 6B: a well is built first
                if (score > bestScore) { bestScore = score; best = b; }
            }
            return best;
        }

        /// <summary>
        /// Where goods are delivered and food is taken. Fix pack 3: with a usable storehouse always the nearest store; it
        /// used to be the campfire whenever the fire was nearer than the store door, so harvests, meat and wood were left
        /// by the fire, out on the street, although the stock is kept and shown in the store. The campfire only without a store.
        /// </summary>
        public Vector3 StockPoint(Vector3 from)
        {
            Vector3 best = Camp;
            float bestDist = float.MaxValue;
            foreach (var b in Data.Buildings)
            {
                if (b == null || b.Type != BuildingType.Storehouse || !b.Usable || b.Burned) continue;
                Vector3 door = b.DoorPosition.sqrMagnitude > 0.5f ? b.DoorPosition : b.Position;
                float d = SphericalMath.ArcDistance(from, door, _planet.Radius);
                if (d < bestDist) { bestDist = d; best = door; }
            }
            return best;
        }

        /// <summary>
        /// Stage 30: the place to eat from the stock. Cause of "they crowd at one point and starve beside a full store": the
        /// eaters were sent to a ring of 1.8..3.6 around the store DOOR, chosen by their id (always the same point); the door
        /// is only 0.9 outside the wall, so about half of the ring lay inside the storehouse. Those walkers could never
        /// arrive (walls block), gave up after a while, chose to eat again, got the very same point and stood pressing on
        /// the wall until they starved, while deliverers and other eaters crowded the same door. Now the spots fan out in
        /// front of the door (a half circle facing away from the store, wider for a bigger village) and change every half
        /// hour, and the brain eats as soon as the walker is close to the store (VillagerBrain.NearStock30).
        /// </summary>
        public Vector3 EatSpot30(VillagerData v)
        {
            float R = _planet.Radius;
            int seed = v.Id * 7 + (int)(Now / 30.0);
            // Stage 34 (report «люди мають ходити в пекарню за хлібом»): while there is bread, every third meal is fetched at the bakery
            if (seed % 3 == 0 && Stock != null && Stock.GetFood(VillageLife.Economy.FoodKind.Bread) >= 1f)
                foreach (var bk in Data.Buildings)
                    if (bk != null && bk.Type == BuildingType.Bakery && bk.Usable && !bk.Burned && bk.DoorPosition.sqrMagnitude > 0.5f)
                        return SphericalMath.MoveTowards(bk.DoorPosition.normalized, bk.Position.normalized, -(1.1f + (seed % 4) * 0.45f) / R);
            int rings = Mathf.Clamp(1 + Population / 14, 2, 10);
            float r = 1.4f + (seed % rings) * 0.8f;
            BuildingData store = null;
            float bestDist = float.MaxValue;
            foreach (var b in Data.Buildings)
            {
                if (b == null || b.Type != BuildingType.Storehouse || !b.Usable || b.Burned) continue;
                Vector3 door = b.DoorPosition.sqrMagnitude > 0.5f ? b.DoorPosition : b.Position;
                float d = SphericalMath.ArcDistance(v.Position, door, R);
                if (d < bestDist) { bestDist = d; store = b; }
            }
            Vector3 center, outward;
            float spread;
            if (store != null)
            {
                center = store.DoorPosition.sqrMagnitude > 0.5f ? store.DoorPosition : store.Position;
                outward = SphericalMath.ProjectTangent(center - store.Position, center.normalized, Vector3.forward);
                spread = 75f;   // a half circle in front of the door
            }
            else
            {
                center = Camp;
                SphericalMath.TangentBasis(Camp, out outward, out _);
                spread = 180f;  // the whole ring round the campfire
                r += 0.4f;
            }
            Vector3 up = center.normalized;
            float frac = ((seed * 0.6180339f) % 1f + 1f) % 1f;
            for (int k = 0; k < 6; k++)
            {
                float ang = (frac * 2f - 1f) * spread + k * 37f * (k % 2 == 0 ? 1f : -1f);
                Vector3 dir = Quaternion.AngleAxis(ang, up) * outward;
                Vector3 p = SphericalMath.Rotate(center, dir.normalized, r / R);
                if (!_planet.IsWater(p) && (store == null || SphericalMath.ArcDistance(p, store.Position, R) > BuildingCatalog.Footprint(BuildingType.Storehouse) + 0.6f) && !Blocked30(p, R)) return p;
            }
            return center;
        }

        /// <summary>Stage 30: a point inside a field or a building (an eating spot there could not be reached).</summary>
        bool Blocked30(Vector3 p, float R)
        {
            foreach (var b in Data.Buildings)
            {
                if (b == null) continue;
                float d = SphericalMath.ArcDistance(p, b.Position, R);
                if (b.Type == BuildingType.Farm ? d < 4.3f : d < BuildingCatalog.Footprint(b.Type) * 0.75f) return true;
            }
            return false;
        }

        public Vector3 SleepSpot(VillagerData v)
        {
            var home = GetBuilding(v.HomeBuildingId);
            if (home != null && home.Usable)
            {
                // Stage 74 (report 141429): if a stilt house sits over water, sleep safely inside the house center so sleepers never float in mid-air over water!
                if (_planet.IsWaterRaw(home.DoorPosition)) return home.Position;
                return home.DoorPosition;
            }
            // Stage 74 (reports 011428, 141455): spread homeless sleepers across unique dry spots in wide rings so they NEVER pile on top of each other!
            SphericalMath.TangentBasis(Camp, out var t1, out var t2);
            int seedSlot = v.Id * 13 + v.CampSlot;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                float a = (seedSlot + attempt * 5) * 2.399963f;
                float r = 4.2f + ((seedSlot + attempt * 3) % 12) * 1.15f;
                Vector3 d = SphericalMath.Rotate(Camp, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / _planet.Radius);
                if (!_planet.IsWaterRaw(d)) return d;
            }
            return Camp;
        }

        // ---------- Fix pack 6B: water and school ----------

        public ResourceNode FindWaterAnywhere(Vector3 from, float maxDistance)
        {
            ResourceNode best = null;
            float bestDist = maxDistance;
            for (int i = 0; i < Nodes.Count; i++)
            {
                var n = Nodes[i];
                if (n == null || n.Type != ResourceType.Water || !n.Available) continue;
                float d = SphericalMath.ArcDistance(from, n.Position, _planet.Radius);
                if (d < bestDist) { best = n; bestDist = d; }
            }
            return best;
        }

        public BuildingData FindSchool(Vector3 from, float maxDistance)
        {
            BuildingData best = null;
            float bestDist = maxDistance;
            foreach (var b in Data.Buildings)
            {
                if (b == null || b.Type != BuildingType.School || !b.Usable || b.Burned) continue;
                float d = SphericalMath.ArcDistance(from, b.Position, _planet.Radius);
                if (d >= maxDistance) continue;
                // Stage 31: with several schools the pupils spread out: each pupil already there counts as 3 units of way
                d += 3f * PupilsAt31(b);
                if (d < bestDist || best == null) { best = b; bestDist = d; }
            }
            return best;
        }

        /// <summary>Stage 31: how many are studying at this school right now.</summary>
        int PupilsAt31(BuildingData school)
        {
            int n = 0;
            foreach (var o in Residents)
                if (o != null && o.Alive && o.Action == ActionType.Study && SphericalMath.ArcDistance(o.Position, school.Position, _planet.Radius) < 6f) n++;
            return n;
        }

        public bool IsSchoolHours(Vector3 dir)
        {
            float h = LocalHour(dir);
            return h >= 8f && h < 16f;
        }

        public int TeachersNear(Vector3 at, float radius)
        {
            int n = 0;
            foreach (var o in Residents)
            {
                if (o == null || !o.Alive || o.Profession != Profession.Scholar || o.Action != ActionType.Study) continue;
                if (SpeciesRegistry.Get(o.SpeciesId).StageOf(o.AgeYears) < LifeStage.Adult) continue;
                if (SphericalMath.ArcDistance(o.Position, at, _planet.Radius) < radius) n++;
            }
            return n;
        }

        public bool IsFestival => Data.IsFestival;
        public float WorkBonus(SkillType skill) => TechTree.WorkBonus(Data, skill);
        public float FoodBonus => TechTree.FoodBonus(Data);
        public void AddResearch(float points) => Data.ResearchPoints += points * TechTree.ResearchBonus(Data);
        public void OnExplored(VillagerData v, Vector3 at) => Explored?.Invoke(this, v, at);

        public VillagerData FindSick(VillagerData healer, float maxDistance)
        {
            VillagerData best = null;
            float bestDist = maxDistance;
            foreach (var o in Residents)
            {
                if (o == healer || !o.Alive || !o.Sick || o.Carried) continue;
                float d = SphericalMath.ArcDistance(healer.Position, o.Position, _planet.Radius);
                if (d < bestDist) { bestDist = d; best = o; }
            }
            return best;
        }

        public Vector3 ExploreTarget(VillagerData v)
        {
            SphericalMath.TangentBasis(Camp, out var t1, out var t2);
            for (int i = 0; i < 12; i++)
            {
                float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
                float dist = Radius * (1.8f + (float)_rng.NextDouble() * 2.6f);
                Vector3 d = SphericalMath.Rotate(Camp, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), dist / _planet.Radius);
                if (!_planet.IsWater(d) && (DangerAt(d) <= 0f || v.Traits.Bravery > 0.7f)) return d;
            }
            return Camp;
        }

        public void Regenerate(float minutes, Season season)
        {
            float days = minutes / SimulationTime.MinutesPerDay * (IsRaining ? 2.5f : 1f);
            bool inhabited = Population > 0;
            float R = _planet != null ? _planet.Radius : 120f;
            float villageZone = Mathf.Max(Radius * 1.15f, 16f);
            for (int i = 0; i < Nodes.Count; i++)
            {
                var n = Nodes[i];
                // Stage 81: Wild trees & bushes felled/cleared inside an inhabited village NEVER regrow while residents live there!
                // (Villager-planted Garden/orchard trees have FloraInfo.IsGarden == true and continue growing normally.)
                if (n.Amount <= 0.01f
                    && (n.Type == ResourceType.Wood || n.Type == ResourceType.Berries || n.Type == ResourceType.Stone)
                    && !FloraInfo.IsGarden(n.Flora))
                {
                    bool isGroveTree = false;
                    if (Data.Groves40 != null)
                        for (int g = 0; g < Data.Groves40.Count; g++)
                            if (Data.Groves40[g]?.Plots != null && Data.Groves40[g].Plots.Contains(n.Id)) { isGroveTree = true; break; }
                    if (!isGroveTree)
                    {
                        if (WildNature.Instance != null && WildNature.Instance.IsCleared81(n.Position))
                            continue;
                        if (inhabited && (n.Type == ResourceType.Wood || n.Type == ResourceType.Berries))
                        {
                            if (SphericalMath.ArcDistance(n.Position, Camp, R) < villageZone)
                                continue;
                            bool nearBuilding = false;
                            if (Data.Buildings != null)
                            {
                                for (int b = 0; b < Data.Buildings.Count; b++)
                                {
                                    var bd = Data.Buildings[b];
                                    if (bd != null && !bd.Burned && SphericalMath.ArcDistance(n.Position, bd.Position, R) < 9.5f)
                                    { nearBuilding = true; break; }
                                }
                            }
                            if (nearBuilding) continue;
                        }
                    }
                }
                n.Regenerate(days, ResourceInfo.SeasonalRegen(n.Type, season) *
                                  (n.Flora != 0 ? FloraInfo.SeasonFactor(n.Flora, season) : 1f));   // Stage 27
            }
        }

        // ---------- Stage 7: animals ----------

        /// <summary>Distance at which an attacking predator scares villagers.</summary>
        public const float ThreatRadius = 14f;

        public bool KnowsTech(TechId id) => TechTree.Has(Data, id);

        public AnimalData NearestAnimal(Vector3 from, float max, bool wild, bool prey) =>
            AnimalManager.Instance != null ? AnimalManager.Instance.FindFor(Data.Id, from, max, wild, prey) : null;

        public AnimalData FindTameable(VillagerData tamer, float max) =>
            AnimalManager.Instance != null && tamer != null ? AnimalManager.Instance.FindTameable(Data.Id, tamer.Position, max, tamer.Id) : null;

        public AnimalData GetAnimal(int id) => AnimalManager.Instance != null ? AnimalManager.Instance.Get(id) : null;

        public AnimalData NearestThreat(Vector3 from, float max)
        {
            var threats = AnimalManager.Instance != null ? AnimalManager.Instance.ThreatsOf(Data.Id) : null;
            if (threats == null) return null;
            AnimalData best = null;
            float bestDist = max;
            for (int i = 0; i < threats.Count; i++)
            {
                var a = threats[i];
                if (a == null || !a.Alive) continue;
                float d = SphericalMath.ArcDistance(from, a.Position, _planet.Radius);
                if (d < bestDist) { bestDist = d; best = a; }
            }
            return best;
        }

        public bool UnderAttack
        {
            get
            {
                var threats = AnimalManager.Instance != null ? AnimalManager.Instance.ThreatsOf(Data.Id) : null;
                return threats != null && threats.Count > 0;
            }
        }

        public bool DamageAnimal(VillagerData v, AnimalData a, float amount) =>
            AnimalManager.Instance != null && AnimalManager.Instance.Damage(a, amount, v);

        public bool TameAnimal(VillagerData v, AnimalData a)
        {
            var am = AnimalManager.Instance;
            if (am == null || a == null) return false;
            bool wolf = a.Kind == AnimalKind.Wolf;
            string acc = a.Info.Accusative;
            if (!am.Tame(a, Data.Id)) return false;
            string who = v != null ? v.FirstName + (v.Gender == Gender.Female ? " приручила " : " приручив ") : "Люди приручили ";
            Notifications.Post(who + acc + (wolf ? " - тепер у «" + Data.Name + "» є собака!" : " («" + Data.Name + "»)"));
            return true;
        }

        public int TameAnimalCount => AnimalManager.Instance != null ? AnimalManager.Instance.TameCount(Data.Id) : 0;
        public float AnimalProduce => AnimalManager.Instance != null ? AnimalManager.Instance.StoredProduce(Data.Id) : 0f;
        public float CollectAnimalProduce() => AnimalManager.Instance != null ? AnimalManager.Instance.CollectProduce(Data.Id, Stock) : 0f;

        public Vector3 PenPoint
        {
            get
            {
                foreach (var b in Data.Buildings)
                    if (b.Type == BuildingType.Pen && b.Usable) return b.Position;
                if (Data.HasPasture) return Data.Pasture;   // Stage 12: herders take the animals to the pasture
                return Camp;
            }
        }

        public bool HasOpenPrayer => PrayerInfo.Of(Data) != PrayerType.None;

        /// <summary>Praying villagers slowly strengthen the faith in the god.</summary>
        public void OnPrayed(VillagerData v, float minutes)
        {
            var powers = GameRoot.Instance != null ? GameRoot.Instance.Powers : null;
            if (powers != null) powers.AddFaith(minutes * 0.004f * (TechTree.HasBuilding(Data, BuildingType.Shrine) ? 1.6f : 1f));   // Stage 13: a shrine
        }

        public float AverageNeed(NeedType need)
        {
            if (Residents.Count == 0) return 100f;
            float sum = 0f;
            foreach (var v in Residents) sum += v.Need(need);
            return sum / Residents.Count;
        }
    }
}
