using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Animals
{
    /// <summary>
    /// Owns every animal on the planet: spawns wild fauna around settlements by biome, ticks them on the simulation
    /// clock with the settlements' level of detail, handles pack raids, taming, products, god powers and saving,
    /// and keeps views only for animals near the camera.
    /// </summary>
    public sealed class AnimalManager : MonoBehaviour
    {
        public static AnimalManager Instance { get; private set; }

        public const int MaxAnimals = 1600;
        public const float ViewDistance = 300f;
        const float ViewDestroyDistance = 380f;
        const double CarcassMinutes = 120.0;

        /// <summary>Raised when a wild animal becomes tame (animal, settlement id).</summary>
        public event Action<AnimalData, int> AnimalTamed;

        SettlementManager _settlements;
        Planet _planet;
        SimulationClock _clock;
        PlanetCamera _camera;
        AnimalBrain _brain;
        System.Random _rng;
        Transform _root;

        readonly List<AnimalData> _all = new List<AnimalData>();
        readonly Dictionary<int, AnimalData> _byId = new Dictionary<int, AnimalData>();
        readonly Dictionary<int, AnimalArea> _areas = new Dictionary<int, AnimalArea>();
        readonly List<AnimalArea> _areaList = new List<AnimalArea>();
        readonly Dictionary<int, AnimalView> _views = new Dictionary<int, AnimalView>();
        readonly Dictionary<int, int> _lastLossNotice = new Dictionary<int, int>();
        readonly List<int> _scratchIds = new List<int>();
        int _nextId = 1;
        int _nextHerd = 1;
        long _tick;
        float _viewTimer;

        public IReadOnlyList<AnimalData> Animals => _all;
        public static string KindName(AnimalKind k) => AnimalInfo.Name(k);
        public AnimalBrain Brain => _brain;

        public void Init(SettlementManager settlements, Planet planet, SimulationClock clock, PlanetCamera camera)
        {
            Instance = this;
            _settlements = settlements;
            _planet = planet;
            _clock = clock;
            _camera = camera;
            _rng = new System.Random(planet != null && planet.Settings != null ? planet.Settings.Seed + 77 : 77);
            _brain = new AnimalBrain(planet.Data, _rng.Next());
            _brain.VillagerKilled += OnVillagerKilled;
            _brain.AnimalKilled += OnAnimalKilled;
            _root = new GameObject("Animals").transform;
            _clock.Tick += OnTick;
            if (_settlements != null) _settlements.SettlementFounded += OnFounded;
            SpawnAroundAll();
        }

        void OnDestroy()
        {
            if (_clock != null) _clock.Tick -= OnTick;
            if (_settlements != null) _settlements.SettlementFounded -= OnFounded;
            if (Instance == this) Instance = null;
        }

        // ---------- queries ----------

        public AnimalData Get(int id) => id >= 0 && _byId.TryGetValue(id, out var a) ? a : null;
        public AnimalView GetView(int id) => _views.TryGetValue(id, out var v) ? v : null;

        float Dist(Vector3 a, Vector3 b) => SphericalMath.ArcDistance(a, b, _planet.Data.Radius);

        public AnimalData Nearest(Vector3 dir, float maxDistance, bool wildOnly)
        {
            dir.Normalize();
            AnimalData best = null;
            float bestD = maxDistance;
            for (int i = 0; i < _all.Count; i++)
            {
                var a = _all[i];
                if (!a.Alive || (wildOnly && a.Tame)) continue;
                float d = Dist(dir, a.Position);
                if (d < bestD) { bestD = d; best = a; }
            }
            return best;
        }

        /// <summary>Nearest animal of a settlement's area: wild (or this settlement's tame ones), prey or predators.</summary>
        public AnimalData FindFor(int settlementId, Vector3 from, float max, bool wild, bool prey)
        {
            if (!_areas.TryGetValue(settlementId, out var area)) return null;
            AnimalData best = null;
            float bestD = max;
            for (int i = 0; i < area.Animals.Count; i++)
            {
                var a = area.Animals[i];
                if (!a.Alive) continue;
                if (wild ? a.Tame : !a.Tame || a.OwnerSettlementId != settlementId) continue;
                if (AnimalInfo.IsPrey(a.Kind) != prey) continue;
                float d = Dist(from, a.Position);
                if (d < bestD) { bestD = d; best = a; }
            }
            return best;
        }

        /// <summary>Nearest wild animal that can be tamed and nobody else is taming right now.</summary>
        public AnimalData FindTameable(int settlementId, Vector3 from, float max, int tamerId)
        {
            if (!_areas.TryGetValue(settlementId, out var area)) return null;
            AnimalData best = null;
            float bestD = max;
            for (int i = 0; i < area.Animals.Count; i++)
            {
                var a = area.Animals[i];
                if (!a.Alive || a.Tame || a.Raider || !a.Info.Tameable) continue;
                if (a.TamerId >= 0 && a.TamerId != tamerId) continue;
                if (a.State == AnimalState.Chase || a.State == AnimalState.Attack) continue;
                float d = Dist(from, a.Position) + (a.Kind == AnimalKind.Wolf ? 15f : 0f);
                if (d < bestD) { bestD = d; best = a; }
            }
            return best;
        }

        public List<AnimalData> ThreatsOf(int settlementId) => _areas.TryGetValue(settlementId, out var a) ? a.Threats : null;

        public int TameCount(int settlementId)
        {
            if (!_areas.TryGetValue(settlementId, out var area)) return 0;
            int n = 0;
            foreach (var a in area.Animals) if (a.Alive && a.Tame && a.OwnerSettlementId == settlementId) n++;
            return n;
        }

        public float StoredProduce(int settlementId)
        {
            if (!_areas.TryGetValue(settlementId, out var area)) return 0f;
            float sum = 0f;
            foreach (var a in area.Animals) if (a.Alive && a.Tame && a.OwnerSettlementId == settlementId) sum += a.Produce + a.Produce2;
            return sum;
        }

        /// <summary>Herder's work: moves the milk, eggs and wool waiting on the tame animals into the stock.</summary>
        public float CollectProduce(int settlementId, Stockpile stock)
        {
            if (stock == null || !_areas.TryGetValue(settlementId, out var area)) return 0f;
            float total = 0f;
            foreach (var a in area.Animals)
            {
                if (!a.Alive || !a.Tame || a.OwnerSettlementId != settlementId) continue;
                var info = a.Info;
                total += AddProduct(stock, info.Product, a.Produce) + AddProduct(stock, info.Product2, a.Produce2);
                a.Produce = 0f;
                a.Produce2 = 0f;
                a.Hunger = Mathf.Min(100f, a.Hunger + 20f);
            }
            return total;
        }

        static float AddProduct(Stockpile s, AnimalProduct p, float amount)
        {
            if (amount <= 0f) return 0f;
            switch (p)
            {
                case AnimalProduct.Milk: s.Milk += amount; return amount;
                case AnimalProduct.Eggs: s.Eggs += amount; return amount;
                case AnimalProduct.Wool: s.Wool += amount; return amount;
                default: return 0f;
            }
        }

        // ---------- actions ----------

        public bool Tame(AnimalData a, int settlementId)
        {
            if (a == null || !a.Alive || a.Tame || !a.Info.Tameable) return false;
            if (a.Kind == AnimalKind.Wolf) a.Kind = AnimalKind.Dog;   // a tamed wolf becomes the first dog
            MoveToArea(a, settlementId);
            a.Tame = true;
            a.OwnerSettlementId = settlementId;
            a.Raider = false;
            a.ProvokerId = -1;
            a.TamerId = -1;
            a.TargetAnimalId = -1;
            a.TargetVillagerId = -1;
            a.HerdId = -1 - settlementId;
            a.Health = Mathf.Max(a.Health, a.Info.MaxHealth * 0.6f);
            a.State = AnimalState.Idle;
            a.StateMinutes = 0f;
            a.StateDuration = 1f;
            AnimalTamed?.Invoke(a, settlementId);
            return true;
        }

        /// <summary>A villager hurts an animal (hunting, fighting); returns true when it died.</summary>
        public bool Damage(AnimalData a, float amount, VillagerData by)
        {
            if (a == null || !a.Alive) return false;
            _areas.TryGetValue(a.AreaId, out var area);
            return _brain.Damage(a, amount, by, area);
        }

        public void Kill(AnimalData a, string cause)
        {
            if (a == null) return;
            AnimalBrain.Die(a, Now, string.IsNullOrEmpty(cause) ? "невідомо" : cause);
        }

        public int KillInRadius(Vector3 dir, float radius)
        {
            dir.Normalize();
            int n = 0;
            for (int i = 0; i < _all.Count; i++)
            {
                var a = _all[i];
                if (!a.Alive || Dist(dir, a.Position) > radius) continue;
                AnimalBrain.Die(a, Now, "божа кара");
                n++;
            }
            return n;
        }

        double Now => _clock != null ? _clock.State.TotalMinutes : 0.0;

        public int SpawnAnimals(Vector3 dir, AnimalKind kind, int count, bool tame, int settlementId)
        {
            dir.Normalize();
            if (count <= 0) return 0;
            int areaId = settlementId;
            if (areaId < 0)
            {
                var s = _settlements != null ? _settlements.NearestSettlement(dir, float.MaxValue) : null;
                areaId = s != null ? s.Id : -1;
            }
            int herd = _nextHerd++;
            int made = 0;
            for (int i = 0; i < count && _all.Count < MaxAnimals; i++)
            {
                var a = Create(kind, RandomLand(dir, 0f, 3.5f), areaId, herd);
                if (a == null) continue;
                a.Home = dir;
                made++;
                if (tame && a.Info.Tameable && settlementId >= 0) Tame(a, settlementId);
            }
            return made;
        }

        /// <summary>Wild pack raid: wolves (4-8) or bears (1-2) appear 60 units away and charge into the village.</summary>
        public int StartPackAttack(SettlementData s, AnimalKind kind, int count)
        {
            if (s == null) return 0;
            if (count <= 0) count = kind == AnimalKind.Bear ? 1 + _rng.Next(2) : kind == AnimalKind.Wolf ? 4 + _rng.Next(5) : 3 + _rng.Next(3);
            count = Mathf.Max(1, Mathf.RoundToInt(count * VillageLife.Technologies.TechTree.DefenseFactor(s)));
            Vector3 origin = s.Center;
            SphericalMath.TangentBasis(s.Center, out var t1, out var t2);
            for (int i = 0; i < 10; i++)
            {
                float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                Vector3 d = SphericalMath.Rotate(s.Center, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), 60f / _planet.Data.Radius);
                if (!_planet.Data.IsWater(d)) { origin = d; break; }
            }
            int herd = _nextHerd++;
            int made = 0;
            double until = Now + 240.0;
            for (int i = 0; i < count && _all.Count < MaxAnimals + 20; i++)
            {
                var a = Create(kind, RandomLand(origin, 0f, 4f), s.Id, herd);
                if (a == null) continue;
                a.Raider = true;
                a.RaidUntil = until;
                a.Hunger = 20f;
                a.Home = origin;
                a.State = AnimalState.Raid;
                a.Destination = s.Center;
                a.StateDuration = 20f;
                made++;
            }
            if (made > 0)
            {
                string text;
                if (kind == AnimalKind.Wolf) text = "На «" + s.Name + "» напала зграя вовків!";
                else if (kind == AnimalKind.Bear) text = made == 1 ? "На «" + s.Name + "» напав ведмідь!" : "На «" + s.Name + "» напали ведмеді!";
                else if (kind == AnimalKind.Boar) text = "На «" + s.Name + "» напали дикі кабани!";
                else text = "На «" + s.Name + "» напали дикі звірі!";
                Notifications.Post(text);
            }
            return made;
        }

        // ---------- save ----------

        public List<AnimalData> Capture()
        {
            var list = new List<AnimalData>(_all.Count);
            foreach (var a in _all) if (a.Alive) list.Add(a);
            return list;
        }

        public void Restore(List<AnimalData> list)
        {
            ClearAll();
            if (list == null || list.Count == 0) { SpawnAroundAll(); return; }
            foreach (var a in list)
            {
                if (a == null || !a.Alive) continue;
                if ((int)a.Kind < 0 || (int)a.Kind >= AnimalInfo.KindCount) continue;
                a.ResetRuntime();
                if (a.Tame) a.AreaId = a.OwnerSettlementId;
                if (a.Home.sqrMagnitude < 0.5f) a.Home = a.Position;
                Register(a);
                _nextId = Mathf.Max(_nextId, a.Id + 1);
                _nextHerd = Mathf.Max(_nextHerd, a.HerdId + 1);
            }
        }

        public void ClearAll()
        {
            foreach (var v in _views.Values) if (v != null) Destroy(v.gameObject);
            _views.Clear();
            _all.Clear();
            _byId.Clear();
            _areas.Clear();
            _areaList.Clear();
            _lastLossNotice.Clear();
            _nextId = 1;
            _nextHerd = 1;
        }
        // ---------- registry ----------

        AnimalData Create(AnimalKind kind, Vector3 pos, int areaId, int herd)
        {
            if (_planet.Data.IsWater(pos)) return null;
            var info = AnimalInfo.Get(kind);
            var a = new AnimalData
            {
                Id = _nextId++,
                Kind = kind,
                Variant = _rng.Next(AnimalInfo.Variants),
                Male = _rng.NextDouble() < 0.5,
                Position = pos,
                Destination = pos,
                Home = pos,
                HerdId = herd,
                AreaId = areaId,
                Health = info.MaxHealth,
                Hunger = 60f + (float)_rng.NextDouble() * 40f,
                AgeDays = (float)_rng.NextDouble() * 60f,
                State = AnimalState.Idle,
                StateDuration = 1f + (float)_rng.NextDouble() * 6f
            };
            a.ResetRuntime();
            Register(a);
            return a;
        }

        void Register(AnimalData a)
        {
            _all.Add(a);
            _byId[a.Id] = a;
            EnsureArea(a.AreaId).Animals.Add(a);
        }

        void Unregister(AnimalData a)
        {
            _all.Remove(a);
            _byId.Remove(a.Id);
            if (_areas.TryGetValue(a.AreaId, out var area)) area.Animals.Remove(a);
            if (_views.TryGetValue(a.Id, out var v)) { if (v != null) Destroy(v.gameObject); _views.Remove(a.Id); }
        }

        void MoveToArea(AnimalData a, int areaId)
        {
            if (a.AreaId == areaId) return;
            if (_areas.TryGetValue(a.AreaId, out var old)) old.Animals.Remove(a);
            a.AreaId = areaId;
            EnsureArea(areaId).Animals.Add(a);
        }

        AnimalArea EnsureArea(int id)
        {
            if (_areas.TryGetValue(id, out var area)) return area;
            area = new AnimalArea { SettlementId = id };
            area.Runtime = _settlements != null ? _settlements.GetRuntime(id) : null;
            area.Pen = area.Runtime != null ? area.Runtime.Camp : Vector3.up;
            _areas[id] = area;
            _areaList.Add(area);
            return area;
        }

        Vector3 RandomLand(Vector3 center, float minDist, float maxDist)
        {
            float r = _planet.Data.Radius;
            SphericalMath.TangentBasis(center, out var t1, out var t2);
            for (int i = 0; i < 8; i++)
            {
                float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                float d = Mathf.Lerp(minDist, maxDist, (float)_rng.NextDouble());
                Vector3 p = SphericalMath.Rotate(center, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), d / r);
                if (!_planet.Data.IsWater(p)) return p;
            }
            return center;
        }

        // ---------- wild fauna ----------

        /// <summary>Spawns wild fauna around every settlement that has none yet (new game, old saves).</summary>
        public void SpawnAroundAll()
        {
            if (_settlements == null) return;
            foreach (var s in _settlements.Settlements)
            {
                if (_areas.TryGetValue(s.Id, out var area) && area.Animals.Count > 0) continue;
                SpawnAround(s, 25 + _rng.Next(21));
            }
        }

        void OnFounded(SettlementData s)
        {
            if (s == null) return;
            // a colony next to an existing village shares its fauna
            int near = 0;
            foreach (var a in _all) if (a.Alive && Dist(a.Position, s.Center) < s.Radius * 3f) near++;
            int target = 25 + _rng.Next(21) - near;
            if (target > 6) SpawnAround(s, target);
        }

        static readonly AnimalKind[] WildKinds =
        {
            AnimalKind.Rabbit, AnimalKind.Deer, AnimalKind.Boar, AnimalKind.Wolf, AnimalKind.Bear, AnimalKind.Fox,
            AnimalKind.Goat, AnimalKind.Sheep, AnimalKind.Cow, AnimalKind.Horse, AnimalKind.Chicken, AnimalKind.Duck
        };
        readonly float[] _weights = new float[12];

        int SpawnAround(SettlementData s, int target)
        {
            EnsureArea(s.Id);
            int made = 0, bears = 0, attempts = 0;
            while (made < target && attempts++ < 50 && _all.Count < MaxAnimals)
            {
                Vector3 c = RandomLand(s.Center, s.Radius * 1.9f, s.Radius * 4.2f);   // Stage 17: herds live around the village, not in it
                var kind = PickKind(c);
                if (kind == null) continue;
                var k = kind.Value;
                if (k == AnimalKind.Bear && bears++ > 0) continue;
                var info = AnimalInfo.Get(k);
                int herd = info.HerdMin + _rng.Next(info.HerdMax - info.HerdMin + 1);
                if (k == AnimalKind.Wolf) herd = Mathf.Min(herd, 2 + _rng.Next(3));
                herd = Mathf.Min(herd, target - made + 1);
                made += SpawnHerd(k, c, herd, s.Id);
            }
            // dens around the village (danger zones) hold a few predators
            foreach (var z in s.Dangers)
            {
                if (_all.Count >= MaxAnimals) break;
                bool bear = !string.IsNullOrEmpty(z.Name) && z.Name.IndexOf("ведм", StringComparison.OrdinalIgnoreCase) >= 0;
                made += SpawnHerd(bear ? AnimalKind.Bear : AnimalKind.Wolf, z.Center, bear ? 1 : 2 + _rng.Next(2), s.Id);
            }
            return made;
        }

        int SpawnHerd(AnimalKind k, Vector3 center, int count, int areaId)
        {
            int herd = _nextHerd++;
            int made = 0;
            for (int i = 0; i < count; i++)
            {
                var a = Create(k, RandomLand(center, 0f, 4f), areaId, herd);
                if (a == null) continue;
                a.Home = center;
                made++;
            }
            return made;
        }

        AnimalKind? PickKind(Vector3 dir)
        {
            var data = _planet.Data;
            var sample = data.Sample(dir);
            if (sample.IsWater) return null;
            float elev01 = sample.Elevation / Mathf.Max(1f, data.Settings.LandHeight);
            bool nearWater = false;
            SphericalMath.TangentBasis(dir, out var t1, out var t2);
            for (int i = 0; i < 4 && !nearWater; i++)
            {
                float ang = i * Mathf.PI * 0.5f;
                nearWater = data.IsWater(SphericalMath.Rotate(dir, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), 9f / data.Radius));
            }
            float sum = 0f;
            for (int i = 0; i < WildKinds.Length; i++)
            {
                _weights[i] = AnimalInfo.SpawnWeight(WildKinds[i], sample.Biome, elev01, sample.TemperatureC, nearWater);
                sum += _weights[i];
            }
            if (sum <= 0f) return null;
            float roll = (float)_rng.NextDouble() * sum;
            for (int i = 0; i < WildKinds.Length; i++)
            {
                roll -= _weights[i];
                if (roll <= 0f) return WildKinds[i];
            }
            return WildKinds[0];
        }

        // ---------- simulation ----------

        void OnTick(float minutes)
        {
            _tick++;
            var time = _clock.State;
            for (int i = 0; i < _areaList.Count; i++)
            {
                var area = _areaList[i];
                if (area.Runtime == null && _settlements != null) area.Runtime = _settlements.GetRuntime(area.SettlementId);
                area.UtcHour = time.HourOfDay;
                area.Now = time.TotalMinutes;
                var detail = area.Runtime != null ? area.Runtime.Data.Detail : SimulationDetail.Aggregated;
                int every = detail == SimulationDetail.Full ? 1 : detail == SimulationDetail.Simplified ? 4 : 8;
                area.PendingMinutes += minutes;
                area.RespawnMinutes += minutes;
                if ((_tick + area.SettlementId) % every != 0) continue;
                float step = area.PendingMinutes;
                area.PendingMinutes = 0f;
                if (((_tick / every) + area.SettlementId) % 20 == 0 || area.Herder != null) RefreshArea(area);
                if (detail == SimulationDetail.Aggregated)
                {
                    for (int j = 0; j < area.Animals.Count; j++) _brain.TickAggregated(area.Animals[j], step);
                    area.Threats.Clear();
                }
                else
                {
                    area.RebuildLeaders();
                    // sub-steps keep chases and bites stable when a far area gets several ticks at once
                    int sub = Mathf.Clamp(Mathf.CeilToInt(step / 1f), 1, 4);
                    float part = step / sub;
                    for (int s = 0; s < sub; s++)
                        for (int j = 0; j < area.Animals.Count; j++) _brain.Tick(area.Animals[j], area, part);
                    BuildThreats(area);
                }
                if (area.RespawnMinutes >= SimulationTime.MinutesPerDay)
                {
                    area.RespawnMinutes = 0f;
                    Cleanup(area, true);
                    Respawn(area);
                }
                else if ((_tick + area.SettlementId) % 40 == 0) Cleanup(area, false);
            }
        }

        void RefreshArea(AnimalArea area)
        {
            var rt = area.Runtime;
            area.Herder = null;
            if (rt == null) return;
            area.HasPen = false;
            area.Pen = rt.Camp;
            area.Pens.Clear();
            foreach (var b in rt.Data.Buildings)
                if (b.Type == BuildingType.Pen && b.Usable && !b.Burned) { if (!area.HasPen) area.Pen = b.Position; area.HasPen = true; area.Pens.Add(b.Position); }
            AssignPens(area);   // Stage 14
            area.HasPasture = rt.Data.HasPasture;   // Stage 12
            area.Pasture = rt.Data.Pasture;
            area.PastureRadius = SettlementManager.PastureRadiusOf(rt.Data);
            foreach (var v in rt.Residents)
                if (v.Alive && v.Action == ActionType.Herd) { area.Herder = v; break; }
        }

        /// <summary>Stage 14: each kind of tame animal gets its own pen; a big herd of one kind is shared out (10 per pen).</summary>
        void AssignPens(AnimalArea area)
        {
            area.PenOf.Clear();
            int pens = area.Pens.Count;
            if (pens == 0) return;
            var kinds = new List<AnimalKind>();
            var byKind = new Dictionary<AnimalKind, List<AnimalData>>();
            foreach (var a in area.Animals)
            {
                if (a == null || !a.Alive || !a.Tame || a.Kind == AnimalKind.Dog || a.OwnerSettlementId != area.SettlementId) continue;
                if (!byKind.TryGetValue(a.Kind, out var list)) { list = new List<AnimalData>(); byKind[a.Kind] = list; kinds.Add(a.Kind); }
                list.Add(a);
            }
            kinds.Sort();
            int K = Mathf.Max(1, kinds.Count);
            for (int ki = 0; ki < kinds.Count; ki++)
            {
                var list = byKind[kinds[ki]];
                list.Sort((x, y) => x.Id.CompareTo(y.Id));
                for (int j = 0; j < list.Count; j++)
                {
                    int slot = ki + K * (j / 10);
                    area.PenOf[list[j].Id] = slot < pens ? slot : ki % pens;
                }
            }
        }

        /// <summary>Stage 14: number of different kinds of tame animals of a settlement (dogs not counted).</summary>
        public int TameKinds(int settlementId)
        {
            var seen = new HashSet<AnimalKind>();
            foreach (var a in Animals) if (a != null && a.Alive && a.Tame && a.OwnerSettlementId == settlementId && a.Kind != AnimalKind.Dog) seen.Add(a.Kind);
            return seen.Count;
        }

        void BuildThreats(AnimalArea area)
        {
            area.Threats.Clear();
            if (area.Runtime == null) return;
            float near = area.Radius * 0.9f;
            for (int i = 0; i < area.Animals.Count; i++)
            {
                var a = area.Animals[i];
                if (!a.Alive || a.Tame) continue;
                var info = a.Info;
                if (!info.Dangerous) continue;
                bool threat = a.Raider || a.TargetVillagerId >= 0 ||
                              (info.AttacksVillagers && Dist(a.Position, area.Camp) < near);
                if (threat) area.Threats.Add(a);
            }
        }

        void Cleanup(AnimalArea area, bool daily)
        {
            double now = area.Now;
            _scratchIds.Clear();
            foreach (var a in area.Animals)
                if (!a.Alive && now - a.DiedAt > CarcassMinutes) _scratchIds.Add(a.Id);
            foreach (int id in _scratchIds) { var a = Get(id); if (a != null) Unregister(a); }
            if (!daily) return;
            // raiders that survived and went home slowly scatter; keep at most a normal pack near the village
            foreach (var a in area.Animals)
                if (a.Alive && !a.Tame && a.Raider && now > a.RaidUntil + 60.0) a.Raider = false;
        }

        void Respawn(AnimalArea area)
        {
            if (area.Runtime == null || _all.Count >= MaxAnimals) return;
            int wild = 0;
            foreach (var a in area.Animals) if (a.Alive && !a.Tame) wild++;
            if (wild >= 24 || _rng.NextDouble() > 0.6) return;
            var s = area.Runtime.Data;
            for (int i = 0; i < 6; i++)
            {
                Vector3 c = RandomLand(s.Center, s.Radius * 2.4f, s.Radius * 4f);
                var kind = PickKind(c);
                if (kind == null || kind.Value == AnimalKind.Bear && _rng.NextDouble() < 0.7) continue;
                var info = AnimalInfo.Get(kind.Value);
                SpawnHerd(kind.Value, c, Mathf.Min(info.HerdMax, info.HerdMin + _rng.Next(2)), s.Id);
                return;
            }
        }

        void OnVillagerKilled(AnimalData a, VillagerData v, SettlementRuntime rt)
        {
            if (v == null || !v.Alive || _settlements == null) return;
            _settlements.Brain.Kill(v, _settlements.GetRuntime(v.SettlementId) ?? rt, AnimalInfo.DeathCause(a.Kind));
        }

        void OnAnimalKilled(AnimalData killer, AnimalData victim)
        {
            if (victim == null || !victim.Tame || killer == null || killer.Tame) return;
            int sid = victim.OwnerSettlementId;
            var s = _settlements != null ? _settlements.GetSettlement(sid) : null;
            if (s == null) return;
            int day = _clock.State.Day;
            if (_lastLossNotice.TryGetValue(sid, out int last) && last == day) return;
            _lastLossNotice[sid] = day;
            string verb = killer.Kind == AnimalKind.Fox ? "Лисиця вкрала " : killer.Kind == AnimalKind.Bear ? "Ведмідь задер " : "Вовки задерли ";
            Notifications.Post(verb + victim.Info.Accusative + " у «" + s.Name + "»");
        }

        // ---------- views ----------

        void Update()
        {
            if (_planet == null) return;
            _viewTimer -= Time.unscaledDeltaTime;
            if (_viewTimer > 0f) return;
            _viewTimer = 0.4f;
            var cam = _camera != null && _camera.Cam != null ? _camera.Cam : UnityEngine.Camera.main;
            if (cam == null) return;
            Vector3 camPos = cam.transform.position;
            float createSq = ViewDistance * ViewDistance, destroySq = ViewDestroyDistance * ViewDestroyDistance;
            for (int i = 0; i < _all.Count; i++)
            {
                var a = _all[i];
                Vector3 p = _planet.ApproxSurfacePoint(a.Position);
                float dsq = (p - camPos).sqrMagnitude;
                bool has = _views.TryGetValue(a.Id, out var view);
                if (!has && dsq < createSq)
                {
                    var go = new GameObject("Animal_" + a.Kind + "_" + a.Id);
                    go.transform.SetParent(_root, false);
                    view = go.AddComponent<AnimalView>();
                    view.Init(a, _planet, _clock, cam);
                    _views[a.Id] = view;
                }
                else if (has && dsq > destroySq)
                {
                    if (view != null) Destroy(view.gameObject);
                    _views.Remove(a.Id);
                }
            }
        }
    }
}
