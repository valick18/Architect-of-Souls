using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Saving;
using VillageLife.Settlements;
using VillageLife.Technologies;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 76C: Automobiles, Outskirts Parking Lots, and 2-Lane Inter-City Highways!
    /// - When a settlement researches TechId.Automobiles, it builds an asphalt Parking Lot outside its residential ring.
    /// - Two settlements with Parking Lots on the same landmass automatically plan & progressively construct a 2-lane
    ///   asphalt highway between their Parking Lots (curving around steep peaks, bridging narrow rivers, never crossing oceans).
    /// - Sedans (passenger trips) and Cargo Trucks (fast inter-city trade) drive with right-hand 2-lane traffic,
    ///   rotating wheels, seated drivers, night headlights, safe following distance, and full Pause freeze!
    /// </summary>
    public sealed class RoadAndCars76 : MonoBehaviour
    {
        public static RoadAndCars76 Instance { get; private set; }

        [Serializable]
        public sealed class ParkingLotData76
        {
            public int SettlementId;
            public Vector3 Dir;
            public float YawDeg;
        }

        [Serializable]
        public sealed class HighwaySave76
        {
            public int FromId, ToId;
            public float BuildProgress; // 0..1
            public List<Vector3> Waypoints = new List<Vector3>();
        }

        [Serializable]
        sealed class RoadSaveBlob76
        {
            public List<ParkingLotData76> Lots = new List<ParkingLotData76>();
            public List<HighwaySave76> Highways = new List<HighwaySave76>();
        }

        sealed class HighwayRuntime
        {
            public HighwaySave76 Data;
            public GameObject Go;
            public Mesh Mesh;
            public float ShownProgress = -1f;
            public float TotalArcLength;
        }

        sealed class CarAgent
        {
            public HighwayRuntime Road;
            public bool Forward; // true = A->B (+right lane), false = B->A (-right lane)
            public bool IsTruck;
            public float T; // 0..1 along road
            public float Speed;
            public GameObject Go;
            public Transform[] Wheels;
            public GameObject Headlights;
            public float WheelAngle;
        }

        readonly Dictionary<int, ParkingLotData76> _lots = new Dictionary<int, ParkingLotData76>();
        readonly Dictionary<int, GameObject> _lotViews = new Dictionary<int, GameObject>();
        readonly List<HighwayRuntime> _highways = new List<HighwayRuntime>();
        readonly List<CarAgent> _cars = new List<CarAgent>();
        readonly HashSet<long> _noLandRoute = new HashSet<long>();

        static AssetMesh _parkingLotMesh;
        static readonly AssetMesh[] _sedanMeshes = new AssetMesh[4];
        static AssetMesh _truckMesh;

        float _scanTimer;
        float _spawnTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("RoadAndCars76");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<RoadAndCars76>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        static long PairKey(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        public void ResetForNewWorld76()
        {
            foreach (var kv in _lotViews) if (kv.Value != null) Destroy(kv.Value);
            _lotViews.Clear();
            _lots.Clear();
            for (int i = 0; i < _highways.Count; i++)
            {
                if (_highways[i].Go != null) Destroy(_highways[i].Go);
                if (_highways[i].Mesh != null) Destroy(_highways[i].Mesh);
            }
            _highways.Clear();
            for (int i = 0; i < _cars.Count; i++)
                if (_cars[i].Go != null) Destroy(_cars[i].Go);
            _cars.Clear();
            _noLandRoute.Clear();
        }

        static string SlotPath76(int slot) => Path.Combine(Application.persistentDataPath, "road76_slot" + slot + ".json");

        public void SaveToSlot76(int slot)
        {
            try
            {
                var blob = new RoadSaveBlob76();
                foreach (var kv in _lots) blob.Lots.Add(kv.Value);
                for (int i = 0; i < _highways.Count; i++) blob.Highways.Add(_highways[i].Data);
                string json = JsonUtility.ToJson(blob, false);
                File.WriteAllText(SlotPath76(slot), json);
                SaveSystem.FlushWebGLPersistence75("road76_slot" + slot, json);
            }
            catch (Exception e) { Debug.LogWarning("[RoadAndCars76] Save failed: " + e.Message); }
        }

        public void LoadFromSlot76(int slot)
        {
            ResetForNewWorld76();
            string path = SlotPath76(slot);
            string json = File.Exists(path) ? File.ReadAllText(path) : SaveSystem.TryReadMirror75("road76_slot" + slot);
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var blob = JsonUtility.FromJson<RoadSaveBlob76>(json);
                if (blob == null) return;
                var root = GameRoot.Instance;
                var planet = root != null ? root.World : null;
                if (blob.Lots != null)
                {
                    for (int i = 0; i < blob.Lots.Count; i++)
                    {
                        var l = blob.Lots[i];
                        _lots[l.SettlementId] = l;
                        if (planet != null) SpawnParkingLotVisual(planet, l);
                    }
                }
                if (blob.Highways != null)
                {
                    for (int i = 0; i < blob.Highways.Count; i++)
                    {
                        var hw = new HighwayRuntime { Data = blob.Highways[i] };
                        if (planet != null) hw.TotalArcLength = ComputeLength(planet, hw.Data.Waypoints);
                        _highways.Add(hw);
                        if (planet != null) RebuildHighwayMesh(planet, hw);
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[RoadAndCars76] Load failed: " + e.Message); }
        }

        void Update()
        {
            var root = GameRoot.Instance;
            if (root == null || root.Clock == null || root.SettlementSystem == null || root.World == null) return;
            if (root.Clock.State.IsPaused) return; // Full pause freeze!

            float dt = Time.deltaTime * Mathf.Clamp(root.Clock.State.Speed, 0.25f, 8f);
            _scanTimer -= Time.deltaTime;
            if (_scanTimer <= 0f)
            {
                _scanTimer = 3.0f;
                EnsureParkingLotsAndHighways(root.World, root.SettlementSystem);
            }

            TickHighwayConstruction(root.World, dt);
            TickCars(root.World, root.SettlementSystem, dt);
        }

        void EnsureParkingLotsAndHighways(Planet planet, SettlementManager sm)
        {
            var list = sm.Settlements;
            // 1. Spawn Parking Lot outside every settlement that unlocked TechId.Automobiles
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Population <= 0 || !TechTree.Has(s, TechId.Automobiles)) continue;
                if (_lots.ContainsKey(s.Id)) continue;

                Vector3 lotDir = FindOutskirtsLotDir(planet, s);
                if (lotDir.sqrMagnitude < 0.5f) continue;
                var lot = new ParkingLotData76 { SettlementId = s.Id, Dir = lotDir.normalized, YawDeg = (s.Id * 53) % 360 };
                _lots[s.Id] = lot;
                SpawnParkingLotVisual(planet, lot);
                Notifications.Post("«" + s.Name + "»: збудовано Автостоянку за межами поселення!", lot.Dir);
            }

            // 2. Plan 2-lane highways between pairs of settlements with Parking Lots on the same landmass
            var lotList = new List<ParkingLotData76>(_lots.Values);
            for (int i = 0; i < lotList.Count; i++)
            {
                for (int j = i + 1; j < lotList.Count; j++)
                {
                    var a = lotList[i];
                    var b = lotList[j];
                    long key = PairKey(a.SettlementId, b.SettlementId);
                    if (_noLandRoute.Contains(key)) continue;
                    bool exists = false;
                    for (int h = 0; h < _highways.Count; h++)
                        if (PairKey(_highways[h].Data.FromId, _highways[h].Data.ToId) == key) { exists = true; break; }
                    if (exists) continue;

                    float directArc = SphericalMath.ArcDistance(a.Dir, b.Dir, planet.Data.Radius);
                    if (directArc > 210f) { _noLandRoute.Add(key); continue; }

                    var pts = PlanLandHighway(planet, a.Dir, b.Dir);
                    if (pts == null || pts.Count < 3)
                    {
                        _noLandRoute.Add(key);
                        continue;
                    }

                    var hw = new HighwayRuntime
                    {
                        Data = new HighwaySave76 { FromId = a.SettlementId, ToId = b.SettlementId, BuildProgress = 0.05f, Waypoints = pts },
                        TotalArcLength = ComputeLength(planet, pts)
                    };
                    _highways.Add(hw);
                    RebuildHighwayMesh(planet, hw);
                    var sa = sm.GetRuntime(a.SettlementId)?.Data;
                    var sb = sm.GetRuntime(b.SettlementId)?.Data;
                    if (sa != null && sb != null)
                        Notifications.Post("Розпочато будівництво 2-смугової дороги між «" + sa.Name + "» та «" + sb.Name + "»!", a.Dir);
                }
            }
        }

        static Vector3 FindOutskirtsLotDir(Planet planet, SettlementData s)
        {
            Vector3 center = s.Center.normalized;
            float maxDist = 11f;
            if (s.Buildings != null)
            {
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b == null) continue;
                    float d = SphericalMath.ArcDistance(center, b.Position, planet.Data.Radius);
                    if (d > maxDist && d < 32f) maxDist = d;
                }
            }
            float targetArc = maxDist + 5.5f;
            Vector3 right = Vector3.Cross(center, Mathf.Abs(center.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 fwd = Vector3.Cross(right, center).normalized;

            for (int ring = 0; ring < 3; ring++)
            {
                float r = (targetArc + ring * 3.5f) / planet.Data.Radius;
                for (int k = 0; k < 16; k++)
                {
                    float ang = (k * 22.5f + s.Id * 17f) * Mathf.Deg2Rad;
                    Vector3 cand = (center + (right * Mathf.Cos(ang) + fwd * Mathf.Sin(ang)) * r).normalized;
                    var samp = planet.Data.Sample(cand);
                    if (samp.IsWater || samp.Elevation > 0.65f) continue;
                    return cand;
                }
            }
            return Vector3.zero;
        }

        /// <summary>
        /// Plans a land-hugging route on the sphere between two Parking Lots.
        /// Allows bridging narrow rivers/inlets (<= 3 consecutive water samples ~9 units), rejects ocean crossings.
        /// </summary>
        static List<Vector3> PlanLandHighway(Planet planet, Vector3 dirA, Vector3 dirB)
        {
            float arc = SphericalMath.ArcDistance(dirA, dirB, planet.Data.Radius);
            int steps = Mathf.Clamp(Mathf.CeilToInt(arc / 3.0f), 6, 80);
            var pts = new List<Vector3>(steps + 1);
            Vector3 axis = Vector3.Cross(dirA, dirB);
            if (axis.sqrMagnitude < 1e-6f) return null;
            Vector3 sideAxis = axis.normalized;

            int waterStreak = 0;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector3 baseDir = Vector3.Slerp(dirA, dirB, t).normalized;
                if (i == 0 || i == steps)
                {
                    pts.Add(baseDir);
                    waterStreak = 0;
                    continue;
                }

                var s0 = planet.Data.Sample(baseDir);
                if (!s0.IsWater && s0.Elevation < 0.68f)
                {
                    pts.Add(baseDir);
                    waterStreak = 0;
                    continue;
                }

                // Try steering laterally around water/mountain
                Vector3 chosen = Vector3.zero;
                for (int off = 1; off <= 5 && chosen.sqrMagnitude < 0.5f; off++)
                {
                    float delta = off * 3.2f / planet.Data.Radius;
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        Vector3 c = (baseDir + sideAxis * (delta * sign)).normalized;
                        var sc = planet.Data.Sample(c);
                        if (!sc.IsWater && sc.Elevation < 0.68f) { chosen = c; break; }
                    }
                }

                if (chosen.sqrMagnitude > 0.5f)
                {
                    pts.Add(chosen);
                    waterStreak = 0;
                }
                else
                {
                    // Stage 80: Bridges across rivers & narrow straits up to ~16 units (6 steps)
                    waterStreak++;
                    if (waterStreak > 6) return null; // Open ocean -> use ships/helicopters instead.
                    pts.Add(baseDir);
                }
            }

            // Smooth waypoints with 2 passes of Laplacian relaxation
            for (int pass = 0; pass < 2; pass++)
                for (int i = 1; i < pts.Count - 1; i++)
                    pts[i] = (pts[i - 1] * 0.25f + pts[i] * 0.5f + pts[i + 1] * 0.25f).normalized;

            return pts;
        }

        static float ComputeLength(Planet planet, List<Vector3> pts)
        {
            float sum = 0f;
            for (int i = 1; i < pts.Count; i++) sum += SphericalMath.ArcDistance(pts[i - 1], pts[i], planet.Data.Radius);
            return Mathf.Max(1f, sum);
        }

        void TickHighwayConstruction(Planet planet, float dt)
        {
            for (int i = 0; i < _highways.Count; i++)
            {
                var hw = _highways[i];
                if (hw.Data.BuildProgress >= 1f) continue;
                // Progressive construction by villagers (~25-45 real seconds depending on length)
                float rate = 1.6f / Mathf.Max(12f, hw.TotalArcLength);
                hw.Data.BuildProgress = Mathf.Min(1f, hw.Data.BuildProgress + rate * dt);
                if (hw.Data.BuildProgress - hw.ShownProgress >= 0.08f || hw.Data.BuildProgress >= 1f)
                    RebuildHighwayMesh(planet, hw);
            }
        }

        void RebuildHighwayMesh(Planet planet, HighwayRuntime hw)
        {
            if (hw.Go != null) Destroy(hw.Go);
            if (hw.Mesh != null) Destroy(hw.Mesh);
            hw.ShownProgress = hw.Data.BuildProgress;

            var pts = hw.Data.Waypoints;
            if (pts == null || pts.Count < 2) return;
            int maxIdx = Mathf.Clamp(Mathf.CeilToInt((pts.Count - 1) * hw.Data.BuildProgress), 1, pts.Count - 1);

            var mb = new MeshBuilder();
            int asphalt = mb.Col(new Color(0.19f, 0.20f, 0.23f), 0.10f);
            int shoulder = mb.Col(new Color(0.46f, 0.46f, 0.48f), 0.10f);
            int stripe = mb.Col(new Color(0.95f, 0.95f, 0.92f), 0.14f);
            int bridgeDeck = mb.Col(new Color(0.55f, 0.56f, 0.58f), 0.18f);

            const float halfW = 1.18f;
            const float edgeW = 0.14f;
            Vector3 origin = planet.ApproxSurfacePoint(pts[0]);

            Vector3 prevL = Vector3.zero, prevR = Vector3.zero, prevSL = Vector3.zero, prevSR = Vector3.zero;
            for (int i = 0; i <= maxIdx; i++)
            {
                Vector3 dir = pts[i];
                Vector3 fwd = (i < maxIdx ? pts[i + 1] - dir : dir - pts[i - 1]);
                Vector3 side = Vector3.Cross(dir, fwd).normalized;
                if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(dir, Vector3.up).normalized;

                var samp = planet.Data.Sample(dir);
                float lift = samp.IsWater ? 0.42f : 0.078f;
                Vector3 surf = planet.ApproxSurfacePoint(dir) + dir * lift - origin;

                Vector3 pL = surf - side * halfW;
                Vector3 pR = surf + side * halfW;
                Vector3 sL = surf - side * (halfW + edgeW) - dir * 0.015f;
                Vector3 sR = surf + side * (halfW + edgeW) - dir * 0.015f;

                if (i > 0)
                {
                    Vector3 inside = surf - dir * 2f;
                    mb.Quad(prevL, prevR, pR, pL, asphalt, inside);
                    int shCol = samp.IsWater ? bridgeDeck : shoulder;
                    mb.Quad(prevSL, prevL, pL, sL, shCol, inside);
                    mb.Quad(prevR, prevSR, sR, pR, shCol, inside);

                    // White dashed center divider line between the 2 lanes!
                    if ((i & 1) == 1)
                    {
                        Vector3 d0 = (prevL + prevR) * 0.5f + dir * 0.012f;
                        Vector3 d1 = (pL + pR) * 0.5f + dir * 0.012f;
                        Vector3 sw = side * 0.065f;
                        mb.Quad(d0 - sw, d0 + sw, d1 + sw, d1 - sw, stripe, inside);
                    }
                }
                prevL = pL; prevR = pR; prevSL = sL; prevSR = sR;
            }

            var am = mb.Build("Highway76_" + hw.Data.FromId + "_" + hw.Data.ToId);
            hw.Go = am.Spawn("Highway76_" + hw.Data.FromId + "_" + hw.Data.ToId, transform, origin, Quaternion.identity, Vector3.one, false);
            hw.Mesh = am.Mesh;
        }

        void TickCars(Planet planet, SettlementManager sm, float dt)
        {
            // Spawn regular sedans & trucks on completed highways (max 2-3 per highway)
            _spawnTimer -= dt;
            if (_spawnTimer <= 0f)
            {
                _spawnTimer = 4.5f;
                for (int i = 0; i < _highways.Count; i++)
                {
                    var hw = _highways[i];
                    if (hw.Data.BuildProgress < 1f) continue;
                    int activeOnRoad = 0;
                    for (int c = 0; c < _cars.Count; c++)
                        if (_cars[c].Road == hw) activeOnRoad++;
                    if (activeOnRoad < 3)
                        SpawnCar(planet, hw, activeOnRoad % 2 == 0, activeOnRoad == 2);
                }
            }

            bool isNight = GameRoot.Instance != null && GameRoot.Instance.Clock != null &&
                           (GameRoot.Instance.Clock.State.HourOfDay < 6f || GameRoot.Instance.Clock.State.HourOfDay >= 20f);

            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                var car = _cars[i];
                if (car.Go == null || car.Road == null) { _cars.RemoveAt(i); continue; }

                // Safe following distance from cars ahead on the same lane
                float spdFactor = 1f;
                for (int j = 0; j < _cars.Count; j++)
                {
                    if (i == j) continue;
                    var other = _cars[j];
                    if (other.Road != car.Road || other.Forward != car.Forward) continue;
                    float gap = car.Forward ? (other.T - car.T) : (car.T - other.T);
                    if (gap > 0f && gap * car.Road.TotalArcLength < 4.5f) { spdFactor = 0.2f; break; }
                }

                // Fuel bonus: runs full speed if settlement has oil/fuel, 0.65x eco-speed otherwise (never deadlocks)
                var srcRt = sm.GetRuntime(car.Forward ? car.Road.Data.FromId : car.Road.Data.ToId);
                float fuelMul = (srcRt != null && srcRt.Stock.Stone + srcRt.Stock.Wood > 10f) ? 1f : 0.7f;

                float stepT = (car.Speed * spdFactor * fuelMul * dt) / Mathf.Max(4f, car.Road.TotalArcLength);
                car.T += car.Forward ? stepT : -stepT;

                if (car.T >= 1f || car.T <= 0f)
                {
                    // Arrived at destination Parking Lot! Trade/passenger delivery + reverse trip
                    if (car.IsTruck)
                    {
                        var dstRt = sm.GetRuntime(car.Forward ? car.Road.Data.ToId : car.Road.Data.FromId);
                        if (dstRt != null) dstRt.Stock.AddFood(FoodKind.Bread, 1.5f);
                    }
                    car.Forward = !car.Forward;
                    car.T = Mathf.Clamp01(car.T);
                }

                PositionCarOnLane(planet, car, dt, isNight);
            }
        }

        void SpawnCar(Planet planet, HighwayRuntime hw, bool forward, bool isTruck)
        {
            var mesh = isTruck ? GetTruckMesh() : GetSedanMesh(_cars.Count % _sedanMeshes.Length);
            var go = mesh.Spawn(isTruck ? "CargoTruck76" : "SedanCar76", transform, Vector3.zero, Quaternion.identity, Vector3.one, false);

            var car = new CarAgent
            {
                Road = hw,
                Forward = forward,
                IsTruck = isTruck,
                T = forward ? 0.02f : 0.98f,
                Speed = isTruck ? 4.4f : 5.8f,
                Go = go
            };
            PositionCarOnLane(planet, car, 0f, false);
            _cars.Add(car);
        }

        static void PositionCarOnLane(Planet planet, CarAgent car, float dt, bool isNight)
        {
            var pts = car.Road.Data.Waypoints;
            float fIdx = Mathf.Clamp01(car.T) * (pts.Count - 1);
            int idx = Mathf.Clamp(Mathf.FloorToInt(fIdx), 0, pts.Count - 2);
            float frac = fIdx - idx;

            Vector3 dir = Vector3.Slerp(pts[idx], pts[idx + 1], frac).normalized;
            Vector3 rawFwd = (pts[idx + 1] - pts[idx]).normalized;
            Vector3 travelFwd = car.Forward ? rawFwd : -rawFwd;
            Vector3 rightLane = Vector3.Cross(dir, travelFwd).normalized;

            var samp = planet.Data.Sample(dir);
            float lift = samp.IsWater ? 0.56f : 0.22f;
            // Right-hand 2-lane offset: +0.58f to the right of travel direction
            Vector3 pos = planet.ApproxSurfacePoint(dir) + dir * lift + rightLane * 0.58f;
            Vector3 projFwd = Vector3.ProjectOnPlane(travelFwd, dir).normalized;
            if (projFwd.sqrMagnitude < 1e-6f) projFwd = Vector3.Cross(rightLane, dir).normalized;

            car.Go.transform.position = pos;
            car.Go.transform.rotation = Quaternion.LookRotation(projFwd, dir);
        }

        void SpawnParkingLotVisual(Planet planet, ParkingLotData76 lot)
        {
            if (_lotViews.TryGetValue(lot.SettlementId, out var old) && old != null) Destroy(old);
            Vector3 pos = planet.ApproxSurfacePoint(lot.Dir) + lot.Dir * 0.08f;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, lot.Dir) * Quaternion.Euler(0f, lot.YawDeg, 0f);
            var go = GetParkingLotMesh().Spawn("ParkingLot76_" + lot.SettlementId, transform, pos, rot, Vector3.one, false);
            _lotViews[lot.SettlementId] = go;
        }

        static AssetMesh GetParkingLotMesh()
        {
            if (_parkingLotMesh != null && _parkingLotMesh.Mesh != null) return _parkingLotMesh;
            var b = new MeshBuilder();
            int asphalt = b.Col(new Color(0.20f, 0.21f, 0.24f), 0.12f);
            int curb = b.Col(new Color(0.70f, 0.71f, 0.74f), 0.15f);
            int line = b.Col(new Color(0.95f, 0.95f, 0.90f), 0.14f);
            int booth = b.Col(new Color(0.84f, 0.86f, 0.88f), 0.18f);
            int roof = b.Col(new Color(0.24f, 0.42f, 0.68f), 0.25f);
            int barrier = b.Col(new Color(0.90f, 0.22f, 0.18f), 0.2f);
            int lamp = b.Col(new Color(1f, 0.92f, 0.68f), 0.2f, 2.0f);

            // Asphalt pad + curb border
            b.Box(new Vector3(0f, 0.04f, 0f), new Vector3(5.6f, 0.09f, 4.4f), curb);
            b.Box(new Vector3(0f, 0.07f, 0f), new Vector3(5.2f, 0.07f, 4.0f), asphalt);

            // 4 painted parking bay lines
            for (int i = -2; i <= 2; i++)
                b.Box(new Vector3(i * 1.1f, 0.112f, -1.0f), new Vector3(0.08f, 0.015f, 1.6f), line);

            // Guard booth + striped barrier gate
            b.Box(new Vector3(-2.1f, 0.55f, 1.35f), new Vector3(0.75f, 0.95f, 0.75f), booth);
            b.Box(new Vector3(-2.1f, 1.08f, 1.35f), new Vector3(0.90f, 0.12f, 0.90f), roof);
            b.Box(new Vector3(-1.1f, 0.48f, 1.35f), new Vector3(1.4f, 0.07f, 0.07f), barrier);

            // 2 parking streetlamps
            for (int sx = -1; sx <= 1; sx += 2)
            {
                b.Cylinder(new Vector3(sx * 2.4f, 0.95f, -1.85f), 0.05f, 0.04f, 1.8f, 6, curb);
                b.Ellipsoid(new Vector3(sx * 2.4f, 1.88f, -1.85f), new Vector3(0.14f, 0.10f, 0.14f), 4, 6, lamp);
            }

            _parkingLotMesh = b.Build("ParkingLot76");
            return _parkingLotMesh;
        }

        static AssetMesh GetSedanMesh(int variant)
        {
            if (_sedanMeshes[variant] != null && _sedanMeshes[variant].Mesh != null) return _sedanMeshes[variant];
            Color[] palette =
            {
                new Color(0.18f, 0.42f, 0.82f),
                new Color(0.82f, 0.18f, 0.16f),
                new Color(0.88f, 0.90f, 0.94f),
                new Color(0.95f, 0.72f, 0.12f)
            };
            var b = new MeshBuilder();
            int body = b.Col(palette[variant % palette.Length], 0.55f);
            int darkBody = b.Col(palette[variant % palette.Length] * 0.72f, 0.45f);
            int glass = b.Col(new Color(0.22f, 0.36f, 0.48f), 0.78f);
            int chrome = b.Col(new Color(0.82f, 0.85f, 0.88f), 0.85f);
            int tire = b.Col(new Color(0.10f, 0.10f, 0.12f), 0.12f);
            int driver = b.Col(new Color(0.24f, 0.20f, 0.18f), 0.15f);
            int head = b.Col(new Color(1f, 0.96f, 0.74f), 0.2f, 2.4f);
            int tail = b.Col(new Color(0.96f, 0.16f, 0.12f), 0.2f, 1.8f);

            // Sculpted lower chassis + sloped hood + trunk
            b.Box(new Vector3(0f, 0.24f, 0f), new Vector3(0.76f, 0.22f, 1.62f), body);
            b.Box(new Vector3(0f, 0.33f, 0.52f), new Vector3(0.70f, 0.12f, 0.52f), body);
            b.Box(new Vector3(0f, 0.32f, -0.58f), new Vector3(0.70f, 0.12f, 0.40f), body);

            // Front & rear chrome bumpers + dark grille
            b.Box(new Vector3(0f, 0.16f, 0.83f), new Vector3(0.78f, 0.09f, 0.08f), chrome);
            b.Box(new Vector3(0f, 0.16f, -0.83f), new Vector3(0.78f, 0.09f, 0.08f), chrome);
            b.Box(new Vector3(0f, 0.25f, 0.82f), new Vector3(0.36f, 0.09f, 0.04f), tire);

            // Cabin roof + tinted wrap-around glass + visible seated driver silhouette
            b.Box(new Vector3(0f, 0.56f, -0.06f), new Vector3(0.58f, 0.06f, 0.72f), body);
            b.Box(new Vector3(0f, 0.45f, -0.04f), new Vector3(0.62f, 0.18f, 0.80f), glass);
            b.Ellipsoid(new Vector3(-0.14f, 0.46f, 0.02f), new Vector3(0.08f, 0.09f, 0.08f), 4, 6, driver);

            // Side mirrors
            for (int sx = -1; sx <= 1; sx += 2)
                b.Box(new Vector3(sx * 0.42f, 0.39f, 0.24f), new Vector3(0.09f, 0.06f, 0.07f), darkBody);

            // 4 cylindrical wheels with silver hubcaps
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    b.SetTRS(new Vector3(sx * 0.39f, 0.16f, sz * 0.48f), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                    b.Cylinder(Vector3.zero, 0.16f, 0.16f, 0.12f, 10, tire);
                    b.Cylinder(new Vector3(0f, sx * -0.055f, 0f), 0.09f, 0.09f, 0.03f, 8, chrome);
                }
            }
            b.SetTRS(Vector3.zero, Quaternion.identity, Vector3.one);

            // Headlights & taillights
            for (int sx = -1; sx <= 1; sx += 2)
            {
                b.Box(new Vector3(sx * 0.25f, 0.27f, 0.82f), new Vector3(0.15f, 0.08f, 0.04f), head);
                b.Box(new Vector3(sx * 0.25f, 0.27f, -0.82f), new Vector3(0.16f, 0.08f, 0.04f), tail);
            }

            _sedanMeshes[variant] = b.Build("Sedan76_" + variant);
            return _sedanMeshes[variant];
        }

        static AssetMesh GetTruckMesh()
        {
            if (_truckMesh != null && _truckMesh.Mesh != null) return _truckMesh;
            var b = new MeshBuilder();
            int cab = b.Col(new Color(0.20f, 0.48f, 0.36f), 0.42f);
            int cargo = b.Col(new Color(0.90f, 0.89f, 0.85f), 0.18f);
            int rib = b.Col(new Color(0.76f, 0.77f, 0.80f), 0.30f);
            int glass = b.Col(new Color(0.22f, 0.38f, 0.52f), 0.78f);
            int chrome = b.Col(new Color(0.80f, 0.82f, 0.86f), 0.85f);
            int tire = b.Col(new Color(0.10f, 0.10f, 0.12f), 0.12f);
            int head = b.Col(new Color(1f, 0.96f, 0.75f), 0.2f, 2.4f);
            int tail = b.Col(new Color(0.95f, 0.18f, 0.14f), 0.2f, 1.8f);

            // Chassis + cab + windshield + bumper + exhaust pipe
            b.Box(new Vector3(0f, 0.22f, 0.04f), new Vector3(0.76f, 0.12f, 1.92f), tire);
            b.Box(new Vector3(0f, 0.46f, 0.66f), new Vector3(0.78f, 0.48f, 0.60f), cab);
            b.Box(new Vector3(0f, 0.54f, 0.78f), new Vector3(0.70f, 0.22f, 0.38f), glass);
            b.Box(new Vector3(0f, 0.20f, 1.00f), new Vector3(0.84f, 0.12f, 0.08f), chrome);
            b.Cylinder(new Vector3(-0.42f, 0.64f, 0.34f), 0.035f, 0.035f, 0.62f, 6, chrome);

            // Detailed cargo container with vertical metallic ribs
            b.Box(new Vector3(0f, 0.62f, -0.32f), new Vector3(0.86f, 0.72f, 1.28f), cargo);
            for (int r = -1; r <= 1; r++)
                b.Box(new Vector3(0f, 0.62f, -0.32f + r * 0.42f), new Vector3(0.89f, 0.74f, 0.06f), rib);

            // 6 cylindrical wheels with rims
            float[] zWheels = { 0.66f, -0.18f, -0.66f };
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int w = 0; w < zWheels.Length; w++)
                {
                    b.SetTRS(new Vector3(sx * 0.42f, 0.18f, zWheels[w]), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                    b.Cylinder(Vector3.zero, 0.18f, 0.18f, 0.14f, 10, tire);
                    b.Cylinder(new Vector3(0f, sx * -0.065f, 0f), 0.10f, 0.10f, 0.03f, 8, chrome);
                }
            }
            b.SetTRS(Vector3.zero, Quaternion.identity, Vector3.one);

            for (int sx = -1; sx <= 1; sx += 2)
            {
                b.Box(new Vector3(sx * 0.26f, 0.30f, 0.99f), new Vector3(0.15f, 0.09f, 0.04f), head);
                b.Box(new Vector3(sx * 0.30f, 0.28f, -0.97f), new Vector3(0.14f, 0.08f, 0.04f), tail);
            }

            _truckMesh = b.Build("CargoTruck76");
            return _truckMesh;
        }
    }
}
