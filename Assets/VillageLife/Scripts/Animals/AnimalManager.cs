using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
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
        const double CarcassMinutes = 2160.0;   // Stage 48: carcasses remain for 1.5 days for butchering or divine resurrection
        /// <summary>Stage 48: animal currently possessed by the god (-1 = none).</summary>
        public int PossessedAnimalId48 = -1;

        public bool ResurrectAnimal48(Vector3 dir, float radius, out string message)
        {
            message = null;
            if (_planet == null) return false;
            float R = _planet.Data.Radius;
            AnimalData best = null;
            float bestD = radius;
            foreach (var a in _all)
            {
                if (a == null || a.Alive) continue;
                float d = SphericalMath.ArcDistance(a.Position, dir, R);
                if (d < bestD) { bestD = d; best = a; }
            }
            if (best == null) return false;
            best.Alive = true;
            best.Health = best.Info.MaxHealth;
            best.State = AnimalState.Idle;
            best.DeathCause = null;
            // Stage 67: if owner prayed for their loyal dog's resurrection, celebrate & reward faith!
            if (best.Kind == AnimalKind.Dog && best.OwnerVillagerId67 >= 0 && _settlements != null)
            {
                var owner = _settlements.GetVillager(best.OwnerVillagerId67);
                if (owner != null && owner.Alive)
                {
                    owner.Happiness = Mathf.Min(100f, owner.Happiness + 28f);
                    VillagerView.Play(owner.Id, Gesture.Cheer, 0f);
                    if (best.OwnerPrayedResurrect67)
                    {
                        best.OwnerPrayedResurrect67 = false;
                        _settlements.FaithSink?.Invoke(25f);
                        message = "Диво! Ви воскресили вірного пса " + owner.FirstName + " — господар у сльозах радості дякує Творцю (+25 віри)!";
                        return true;
                    }
                    message = "Воскресіння! Вірний пес " + owner.FirstName + " повернувся до життя!";
                    return true;
                }
            }
            message = "Воскресіння! " + AnimalInfo.Name(best.Kind) + " повернулася до життя";
            return true;
        }

        /// <summary>Stage 68: counts living tamed horses belonging to a settlement (horses must be tamed before villagers can ride!).</summary>
        public int CountTameHorses68(int settlementId)
        {
            int n = 0;
            for (int i = 0; i < _all.Count; i++)
            {
                var a = _all[i];
                if (a != null && a.Alive && a.Kind == AnimalKind.Horse && a.Tame && a.OwnerSettlementId == settlementId) n++;
            }
            return n;
        }

        /// <summary>Stage 68: finds the nearest wild horse for a HorseTamer («Коневод») to tame.</summary>
        public AnimalData FindWildHorse68(Vector3 from, float maxDist)
        {
            if (_planet == null) return null;
            float R = _planet.Data.Radius;
            AnimalData best = null;
            float bestD = maxDist;
            for (int i = 0; i < _all.Count; i++)
            {
                var a = _all[i];
                if (a == null || !a.Alive || a.Tame || a.Kind != AnimalKind.Horse) continue;
                float d = SphericalMath.ArcDistance(from, a.Position, R);
                if (d < bestD) { bestD = d; best = a; }
            }
            return best;
        }

        public void TogglePossessAnimal48(AnimalData a)
        {
            if (a == null || !a.Alive) { PossessedAnimalId48 = -1; return; }
            PossessedAnimalId48 = PossessedAnimalId48 == a.Id ? -1 : a.Id;
        }

        void TickPossessedAnimal48()
        {
            if (PossessedAnimalId48 < 0) return;
            var a = Get(PossessedAnimalId48);
            var kb = Keyboard.current;
            if (a == null || !a.Alive || (kb != null && kb.escapeKey.wasPressedThisFrame)) { PossessedAnimalId48 = -1; return; }
            var cam = _camera != null && _camera.Cam != null ? _camera.Cam : UnityEngine.Camera.main;
            if (cam == null || kb == null) return;
            float h = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float v = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            Vector3 up = a.Position.normalized;
            if (Mathf.Abs(h) > 0.01f || Mathf.Abs(v) > 0.01f)
            {
                Vector3 fwd = SphericalMath.ProjectTangent(cam.transform.forward, up, cam.transform.up).normalized;
                Vector3 right = Vector3.Cross(up, fwd).normalized;
                Vector3 move = (fwd * v + right * h).normalized;
                float speed = Mathf.Max(3.5f, a.Info.RunSpeed);
                Vector3 next = SphericalMath.Rotate(up, move, speed * Time.deltaTime / _planet.Data.Radius);
                if (!_planet.Data.IsWater(next))
                {
                    a.PreviousPosition = a.Position;
                    a.Position = next;
                    a.Destination = next;
                    a.Speed = speed;
                    a.State = AnimalState.Wander;
                }
            }
            else
            {
                a.Speed = 0f;
                a.State = AnimalState.Idle;
            }
            if (_camera != null) _camera.FocusOn(a.Position, Mathf.Min(_camera.Altitude, 24f));
        }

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
        public IEnumerable<AnimalView> ActiveViews52 => _views.Values;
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
            _brain.Areas40 = _areaList;   // Stage 40: wild animals keep out of EVERY inhabited village
            _brain.VillagerKilled += OnVillagerKilled;
            _brain.AnimalKilled += OnAnimalKilled;
            _brain.DrivenOff += OnDrivenOff30;   // Stage 30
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
            bool wasAlive = a.Alive;
            AnimalBrain.Die(a, Now, string.IsNullOrEmpty(cause) ? "невідомо" : cause);
            if (wasAlive) HandleLoyalDogDeath67(a);
        }

        /// <summary>Stage 67: when a loyal domesticated dog dies, its owner grieves and often prays to God to resurrect it!</summary>
        void HandleLoyalDogDeath67(AnimalData dog)
        {
            if (dog == null || dog.Kind != AnimalKind.Dog || !dog.Tame || dog.OwnerVillagerId67 < 0 || _settlements == null) return;
            var owner = _settlements.GetVillager(dog.OwnerVillagerId67);
            if (owner == null || !owner.Alive) return;
            owner.Happiness = Mathf.Max(0f, owner.Happiness - 18f);
            if (_rng != null && _rng.NextDouble() < 0.65)
            {
                dog.OwnerPrayedResurrect67 = true;
                VillagerView.Play(owner.Id, Gesture.PrayKneel, 3.5f);
                Notifications.Post("МОЛИТВА: " + owner.FullName + " плаче за загиблим вірним псом і благає Творця воскресити його (сила «Воскресіння» біля собаки)!", dog.Position);
            }
        }

        /// <summary>Stage 30: game minutes now (the animal card shows how long a banished animal stays away).</summary>
        public double NowMinutes => Now;

        /// <summary>Stage 30: «Вбити» on the animal card: the usual death (carcass, threats rebuilt, the view goes with it).</summary>
        public bool GodKill(AnimalData a, out string message)
        {
            if (a == null || !a.Alive) { message = "Цієї тварини вже немає"; return false; }
            bool tame = a.Tame;
            Kill(a, "волі бога");
            message = "Тварина «" + KindName(a.Kind) + "»" + (tame ? " (свійська)" : "") + " загинула з волі бога";
            return true;
        }

        /// <summary>Stage 30: «Прогнати» on the animal card (see AnimalBrain.DriveAway).</summary>
        public bool DriveAway(AnimalData a, out string message)
        {
            if (a == null || !a.Alive) { message = "Цієї тварини вже немає"; return false; }
            _areas.TryGetValue(a.AreaId, out var area);
            _brain.DriveAway(a, area, Now);
            var s = area != null && _settlements != null ? _settlements.GetSettlement(area.SettlementId) : null;
            message = a.Tame ? "Тварина «" + KindName(a.Kind) + "» заспокоїлася й повернулася до череди"
                             : "Тварину «" + KindName(a.Kind) + "» прогнано" + (s != null ? " від «" + s.Name + "»" : "") + ": кілька днів вона триматиметься далеко";
            return true;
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

        /// <summary>Stage 34: the god's power «Знищити диких звірів»: every wild animal in the circle dies, the tame ones live.</summary>
        public int KillWildInRadius34(Vector3 dir, float radius)
        {
            dir.Normalize();
            int n = 0;
            for (int i = 0; i < _all.Count; i++)
            {
                var a = _all[i];
                if (!a.Alive || a.Tame || Dist(dir, a.Position) > radius) continue;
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
                a.PackSize = count;   // Stage 30: the pack goes home when it is broken (AnimalBrain.PackBroken30)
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
            return TryRandomLand68(center, minDist, maxDist, out var p) ? p : center;
        }

        /// <summary>Stage 68 (report 223949): finds dry land in [minDist, maxDist] without ever falling back to center on tiny islands.</summary>
        bool TryRandomLand68(Vector3 center, float minDist, float maxDist, out Vector3 result, float keepOutRadius = 0f, Vector3 keepOutCenter = default)
        {
            float r = _planet.Data.Radius;
            SphericalMath.TangentBasis(center, out var t1, out var t2);
            for (int i = 0; i < 12; i++)
            {
                float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                float d = Mathf.Lerp(minDist, maxDist, (float)_rng.NextDouble());
                Vector3 p = SphericalMath.Rotate(center, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), d / r);
                if (_planet.Data.IsWater(p)) continue;
                if (keepOutRadius > 0f && keepOutCenter.sqrMagnitude > 0.5f && Dist(p, keepOutCenter) < keepOutRadius) continue;
                result = p;
                return true;
            }
            result = center;
            return false;
        }

        // ---------- wild fauna ----------

        /// <summary>Spawns wild fauna around every settlement and across the whole planet's wild continents (Stage 49).</summary>
        /// <summary>Stage 90 (report 132710): removes any animals stranded in water after terraforming raises sea level.</summary>
        public void CullUnderwaterAnimals90()
        {
            if (_planet == null || _planet.Data == null) return;
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var a = _all[i];
                if (a == null) continue;
                if (_planet.Data.IsWater(a.Position))
                {
                    a.Alive = false;
                    if (_views.TryGetValue(a.Id, out var vw) && vw != null) Destroy(vw.gameObject);
                    _views.Remove(a.Id);
                    _all.RemoveAt(i);
                }
            }
        }

        public void SpawnAroundAll()
        {
            if (VillageLife.Rocketry.MultiPlanetManager90.Instance != null && !VillageLife.Rocketry.MultiPlanetManager90.Instance.CanSpawnWildAnimals90())
                return;
            if (_settlements != null)
            {
                foreach (var s in _settlements.Settlements)
                {
                    if (_areas.TryGetValue(s.Id, out var area) && area.Animals.Count > 0) continue;
                    SpawnAround(s, 25 + _rng.Next(21));
                }
            }
            SpawnPlanetWide49();
        }

        /// <summary>Stage 49: populates wild roaming herds across ALL land continents of the planet, not only near villages.</summary>
        void SpawnPlanetWide49()
        {
            if (_planet == null || _planet.Data == null) return;
            var wildArea = EnsureArea(0);
            if (wildArea.Animals.Count >= 90) return;
            int target = 130 - wildArea.Animals.Count;
            int made = 0, attempts = 0;
            while (made < target && attempts++ < 180 && _all.Count < MaxAnimals)
            {
                // Uniform random point on sphere
                float u = (float)_rng.NextDouble() * 2f - 1f;
                float phi = (float)_rng.NextDouble() * Mathf.PI * 2f;
                float sr = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                Vector3 dir = new Vector3(sr * Mathf.Cos(phi), u, sr * Mathf.Sin(phi));
                if (_planet.Data.IsWater(dir)) continue;
                var kind = PickKind(dir);
                if (kind == null) continue;
                var info = AnimalInfo.Get(kind.Value);
                int herd = Mathf.Clamp(info.HerdMin + _rng.Next(info.HerdMax - info.HerdMin + 1), 2, 5);
                made += SpawnHerd(kind.Value, dir, herd, 0);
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
            if (VillageLife.Rocketry.MultiPlanetManager90.Instance != null && !VillageLife.Rocketry.MultiPlanetManager90.Instance.CanSpawnWildAnimals90())
                return 0;
            EnsureArea(s.Id);
            // Stage 68 (report 223949): measure actual dry land around the village so tiny islands NEVER get 25 animals dumped on the campfire!
            float minR = s.Radius * 2.2f, maxR = s.Radius * 5.2f;
            float keepOut = s.Radius * 1.55f;
            int landHits = 0;
            SphericalMath.TangentBasis(s.Center, out var t1, out var t2);
            float pr = _planet.Data.Radius;
            for (int si = 0; si < 24; si++)
            {
                float ang = si * Mathf.PI * 2f / 24f;
                float dist = Mathf.Lerp(minR, maxR, (si % 3) * 0.45f + 0.05f);
                Vector3 probe = SphericalMath.Rotate(s.Center, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), dist / pr);
                if (!_planet.Data.IsWater(probe)) landHits++;
            }
            float landFrac = landHits / 24f;
            if (landFrac < 0.04f) return 0;   // tiny island with no surrounding mainland: spawn 0 wild herds
            target = Mathf.RoundToInt(target * Mathf.Clamp01(landFrac * 1.35f));
            bool tinyIsland = landFrac < 0.16f;
            if (tinyIsland) target = Mathf.Min(target, 4);

            int made = 0, bears = 0, attempts = 0;
            while (made < target && attempts++ < 50 && _all.Count < MaxAnimals)
            {
                if (!TryRandomLand68(s.Center, minR, maxR, out var c, keepOut, s.Center)) continue;
                var kind = PickKind(c);
                if (kind == null) continue;
                var k = kind.Value;
                if (tinyIsland && (k == AnimalKind.Bear || k == AnimalKind.Wolf || k == AnimalKind.Boar)) continue;
                if (k == AnimalKind.Bear && bears++ > 0) continue;
                var info = AnimalInfo.Get(k);
                int herd = info.HerdMin + _rng.Next(info.HerdMax - info.HerdMin + 1);
                if (k == AnimalKind.Wolf) herd = Mathf.Min(herd, 2 + _rng.Next(3));
                herd = Mathf.Min(herd, target - made + 1);
                made += SpawnHerd(k, c, herd, s.Id);
            }
            // dens around the village (danger zones) hold a few predators (only if den is actually outside camp & on land)
            if (!tinyIsland)
            {
                foreach (var z in s.Dangers)
                {
                    if (_all.Count >= MaxAnimals) break;
                    if (_planet.Data.IsWater(z.Center) || Dist(z.Center, s.Center) < keepOut * 0.85f) continue;
                    bool bear = !string.IsNullOrEmpty(z.Name) && z.Name.IndexOf("ведм", StringComparison.OrdinalIgnoreCase) >= 0;
                    made += SpawnHerd(bear ? AnimalKind.Bear : AnimalKind.Wolf, z.Center, bear ? 1 : 2 + _rng.Next(2), s.Id);
                }
            }
            return made;
        }

        int SpawnHerd(AnimalKind k, Vector3 center, int count, int areaId)
        {
            int herd = _nextHerd++;
            int made = 0;
            Vector3 camp = Vector3.zero;
            float keep = 0f;
            if (areaId > 0 && _settlements != null)
            {
                var st = _settlements.GetSettlement(areaId);
                if (st != null) { camp = st.Center; keep = st.Radius * 1.35f; }
            }
            for (int i = 0; i < count; i++)
            {
                if (!TryRandomLand68(center, 2.5f, 8.5f, out var pos, keep, camp) &&
                    !TryRandomLand68(center, 0.8f, 4.0f, out pos, keep, camp)) continue;
                var a = Create(k, pos, areaId, herd);   // Stage 51 + 68: scatter herd members, never clump at center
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
            using var perf = new PerfScope(PerfProbe.Animals);   // Stage 30: profiling
            _tick++;
            var time = _clock.State;
            for (int i = 0; i < _areaList.Count; i++)
            {
                var area = _areaList[i];
                if (area.Runtime == null && _settlements != null) area.Runtime = _settlements.GetRuntime(area.SettlementId);
                area.UtcHour = time.HourOfDay;
                area.Now = time.TotalMinutes;
                // Stage 64 + Stage 68 (report 223343): areas near the camera (including wilderness herds area 0!) tick at every=1 for silky smooth movement
                var detail = area.Runtime != null ? area.Runtime.Data.Detail : SimulationDetail.Simplified;
                bool nearCam = false;
                if (_camera != null && _camera.Cam != null && area.Animals.Count > 0)
                {
                    Vector3 camPos = _camera.Cam.transform.position;
                    float vd2 = ViewDistance * ViewDistance;
                    if (area.Camp.sqrMagnitude > 0.5f && (camPos - _planet.ApproxSurfacePoint(area.Camp)).sqrMagnitude < vd2)
                        nearCam = true;
                    else
                    {
                        for (int k = 0; k < area.Animals.Count; k++)
                        {
                            var ak = area.Animals[k];
                            if (ak != null && ak.Alive && (camPos - _planet.ApproxSurfacePoint(ak.Position)).sqrMagnitude < vd2)
                            {
                                nearCam = true;
                                break;
                            }
                        }
                    }
                }
                int every = (detail == SimulationDetail.Full || nearCam) ? 1 : detail == SimulationDetail.Simplified ? 4 : 8;
                area.PendingMinutes += minutes;
                area.RespawnMinutes += minutes;
                if ((_tick + area.SettlementId) % every != 0) continue;
                float step = area.PendingMinutes;
                area.PendingMinutes = 0f;
                if (((_tick / every) + area.SettlementId) % 20 == 0 || area.Herder != null) RefreshArea(area);
                if (detail == SimulationDetail.Aggregated && !nearCam)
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
                        for (int j = 0; j < area.Animals.Count; j++)
                        {
                            var a = area.Animals[j];
                            if (a.Id == PossessedAnimalId48) continue;   // Stage 68 (report 222405): possessed animals (including tame dogs bound to an owner) never move by AI
                            _brain.Tick(a, area, part);
                        }
                    BuildThreats(area);
                }
                if (area.RespawnMinutes >= SimulationTime.MinutesPerDay)
                {
                    area.RespawnMinutes = 0f;
                    Cleanup(area, true);
                    Respawn(area);
                    ManageHerd30(area, true);   // Stage 30: surplus sold or slaughtered
                }
                else if ((_tick + area.SettlementId) % 40 == 0) { Cleanup(area, false); ManageHerd30(area, false); }   // Stage 30: hunger
            }
        }

        void RefreshArea(AnimalArea area)
        {
            var rt = area.Runtime;
            area.Herder = null;
            if (rt == null) return;
            area.HasPen = false;
            area.Pen = rt.Camp;
            area.HasPen = false;
            area.Pens.Clear();
            area.Barns.Clear();
            area.Coops.Clear();
            foreach (var b in rt.Data.Buildings)
            {
                if (b == null || !b.Usable || b.Burned) continue;
                if (b.Type == BuildingType.Pen) { if (!area.HasPen) area.Pen = b.Position; area.HasPen = true; area.Pens.Add(b.Position); }
                else if (b.Type == BuildingType.Barn) { area.Barns.Add(b.Position); }
                else if (b.Type == BuildingType.Coop) area.Coops.Add(b.Position);
            }
            AssignPens(area);   // Stage 14
            // Stage 70: Ensure every finished Chicken Coop actually has chickens (even in cool biomes where wild chickens don't spawn)
            if (area.Coops.Count > 0)
            {
                int birds = 0;
                foreach (var a in area.Animals)
                    if (a != null && a.Alive && a.Tame && a.OwnerSettlementId == area.SettlementId && AnimalInfo.Get(a.Kind).Bird) birds++;
                int wantBirds = Mathf.Min(12, area.Coops.Count * 3);
                if (birds < wantBirds)
                {
                    int add = wantBirds - birds;
                    for (int i = 0; i < add; i++)
                    {
                        Vector3 coopPos = area.Coops[(birds + i) % area.Coops.Count];
                        Vector3 sp = RandomLand(coopPos, 0.5f, 1.6f);
                        var bird = Create(AnimalKind.Chicken, sp, area.SettlementId, 0);
                        if (bird != null)
                        {
                            bird.Tame = true;
                            bird.OwnerSettlementId = area.SettlementId;
                            bird.Male = (birds + i) % 3 == 0;
                            bird.Home = coopPos;
                        }
                    }
                }
            }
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
                    int slot = ki + K * (j / 6); // Stage 73 (report 175507): max 6 animals per pen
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
                if (!TryRandomLand68(s.Center, s.Radius * 2.2f, s.Radius * 4.5f, out var c, s.Radius * 1.55f, s.Center)) continue;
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

        readonly Dictionary<int, double> _driveNotice30 = new Dictionary<int, double>();
        readonly Dictionary<int, double> _lastCull30 = new Dictionary<int, double>();

        /// <summary>Stage 73 (reports 175236, 175507): strict max 6 animals per pen + 6 per barn (scaled to population so herds stay compact and realistic).</summary>
        static int HerdCapacity30(AnimalArea area)
        {
            var rt = area.Runtime;
            int pop = rt != null ? Mathf.Max(2, rt.Population) : 6;
            int cap = area.Pens.Count * 6 + area.Barns.Count * 6;
            if (cap <= 0) cap = 6;
            return Mathf.Min(cap, Mathf.Max(6, pop * 2));
        }

        /// <summary>
        /// Stage 30 (owner's request): the herd of a village.
        /// Hunger: when the stores are almost empty (less than 2 per person) and people are hungry, an animal is slaughtered
        /// every game hour (a breeding pair of each kind is kept unless people starve).
        /// Daily: animals beyond what the pens and the pasture hold (+2) are sold with a caravan to a trading partner; what
        /// cannot be sold is slaughtered for meat (up to 3 a day).
        /// </summary>
        void ManageHerd30(AnimalArea area, bool daily)
        {
            var rt = area.Runtime;
            if (rt == null || rt.Population == 0 || rt.Data.Erased || _settlements == null) return;
            var herd = new List<AnimalData>();
            foreach (var a in area.Animals)
                if (a.Alive && a.Tame && a.Kind != AnimalKind.Dog && a.OwnerSettlementId == area.SettlementId && a.TamerId < 0) herd.Add(a);
            if (herd.Count == 0) return;
            int id = area.SettlementId;
            float need = rt.AverageNeed(NeedType.Food);
            if (rt.Stock.Food < rt.Population * 2f && need < 55f)
            {
                if (_lastCull30.TryGetValue(id, out var last) && Now - last < 60.0) return;
                var a = PickForCull30(herd, need >= 25f);
                if (a == null) return;
                _lastCull30[id] = Now;
                float meat = Slaughter30(a, rt);
                Notifications.Post("«" + rt.Data.Name + "»: люди голодують — забили " + KindName(a.Kind).ToLowerInvariant() + " (+" + meat.ToString("0") + " м'яса)", a.Position);
                return;
            }
            if (!daily) return;
            int surplus = herd.Count - HerdCapacity30(area);
            if (surplus <= 0) return;
            int batchMax = surplus > 20 ? Mathf.Min(surplus, 60) : Mathf.Min(surplus, 12);
            var sale = new List<AnimalData>();
            for (int i = 0; i < batchMax; i++)
            {
                var a = PickForCull30(herd, true);
                if (a == null) break;
                herd.Remove(a);
                sale.Add(a);
            }
            if (sale.Count == 0) return;
            int sold = _settlements.SellLivestock30(rt, sale);
            int killed = 0;
            float total = 0f;
            for (int i = sold; i < sale.Count; i++) { total += Slaughter30(sale[i], rt); killed++; }
            if (killed > 0)
                Notifications.Post("«" + rt.Data.Name + "»: у загонах затісно — забили на м'ясо " + killed + " гол. (+" + total.ToString("0") + " м'яса)", rt.Camp);
        }

        /// <summary>Stage 30: the animal to sell or slaughter: an extra male first, then the oldest, then one that gives no produce.
        /// keepBreeders keeps two of every kind (a male and a female).</summary>
        static AnimalData PickForCull30(List<AnimalData> herd, bool keepBreeders)
        {
            AnimalData best = null;
            float bestScore = float.MinValue;
            foreach (var a in herd)
            {
                if (!a.Alive) continue;
                int same = 0, males = 0;
                foreach (var o in herd) if (o.Alive && o.Kind == a.Kind) { same++; if (o.Male) males++; }
                if (keepBreeders && (same <= 2 || (a.Male && males <= 1) || (!a.Male && same - males <= 1))) continue;
                float score = a.AgeDays * 0.01f + (a.Male && males > 1 ? 2f : 0f) + (a.Info.Product == AnimalProduct.None ? 1f : 0f);
                if (score > bestScore) { bestScore = score; best = a; }
            }
            return best;
        }

        /// <summary>Stage 30 + 73 (report 175507): slaughter yields 2.5x more meat per animal so smaller herds feed the village well.</summary>
        public float Slaughter30(AnimalData a, SettlementRuntime rt)
        {
            if (a == null || !a.Alive || rt == null) return 0f;
            float meat = Mathf.Max(6f, a.Info.Meat * 2.5f);
            rt.Stock.Meat += meat;
            AnimalBrain.Die(a, Now, "забій");
            a.DiedAt = Now - CarcassMinutes - 1.0;   // removed at the next cleanup
            return meat;
        }

        /// <summary>Stage 30: a sold animal belongs to the buyer at once and walks to the buyer's pen.</summary>
        public void TransferTame30(AnimalData a, int toSettlementId)
        {
            if (a == null || !a.Alive) return;
            a.OwnerSettlementId = toSettlementId;
            a.TargetAnimalId = -1;
            a.TargetVillagerId = -1;
            a.TamerId = -1;
            MoveToArea(a, toSettlementId);
            var to = _settlements != null ? _settlements.GetSettlement(toSettlementId) : null;
            if (to == null) return;
            a.Home = to.Center;
            a.Destination = to.Center;
            a.State = AnimalState.Follow;
            a.StateMinutes = 0f;
            a.StateDuration = 600f;
        }

        /// <summary>Stage 30: the village fought the beast off together (one message per village per game hour).</summary>
        void OnDrivenOff30(AnimalData a, AnimalArea area)
        {
            if (a == null || area == null || area.Runtime == null) return;
            int id = area.SettlementId;
            if (_driveNotice30.TryGetValue(id, out var t) && Now - t < 60.0) return;
            _driveNotice30[id] = Now;
            Notifications.Post("«" + area.Runtime.Data.Name + "»: люди гуртом відбили напад — " + KindName(a.Kind).ToLowerInvariant() + " тікає з села", a.Position);
        }

        void OnAnimalKilled(AnimalData killer, AnimalData victim)
        {
            if (victim != null && victim.Kind == AnimalKind.Dog && victim.Tame) HandleLoyalDogDeath67(victim);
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
            TickPossessedAnimal48();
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
