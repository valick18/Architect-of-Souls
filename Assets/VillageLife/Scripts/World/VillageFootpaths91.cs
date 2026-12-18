using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Saving;
using VillageLife.Settlements;
using VillageLife.Technologies;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 91: Organic Curved Village Footpaths &amp; Warm Path Lanterns (evolving across eras!).
    /// - Era 0 (Early Village): winding sandy-brown dirt footpaths + worn central plaza + warm wooden lantern posts.
    /// - Era 1 (Medieval): warm cobblestone paved paths + stone/iron lantern posts.
    /// - Era 2 (Modern/Space): clean asphalt/paved walkways + modern streetlamps.
    /// All paths are organically curved Bezier ribbons projected cleanly onto the spherical terrain,
    /// connecting the central well/plaza to every building, farm, pen, and neighbor!
    /// </summary>
    public sealed class VillageFootpaths91 : MonoBehaviour
    {
        public static VillageFootpaths91 Instance { get; private set; }

        sealed class SettlementPaths91
        {
            public int SettlementId;
            public int BuiltSig;
            public int Era;
            public GameObject Root;
            public Mesh PathMesh;
            public Mesh PlazaMesh;
            public readonly List<Light> Lights = new List<Light>();
        }

        readonly Dictionary<int, SettlementPaths91> _map = new Dictionary<int, SettlementPaths91>();
        float _timer;
        static AssetMesh _lanternWood91, _lanternStone91, _lanternModern91;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("VillageFootpaths91");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<VillageFootpaths91>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            ClearAll91();
            if (Instance == this) Instance = null;
        }

        public void ClearAll91()
        {
            foreach (var kv in _map)
            {
                if (kv.Value.PathMesh != null) Destroy(kv.Value.PathMesh);
                if (kv.Value.PlazaMesh != null) Destroy(kv.Value.PlazaMesh);
                if (kv.Value.Root != null) Destroy(kv.Value.Root);
            }
            _map.Clear();
        }

        static int EraOf(SettlementData s)
        {
            if (TechTree.Has(s, TechId.Electricity) || TechTree.Has(s, TechId.Modernism)) return 2;
            if (TechTree.Has(s, TechId.Masonry) && s.Buildings.Count >= 6) return 1;
            return 0;
        }

        static AssetMesh LanternMesh(int era)
        {
            if (era == 2)
            {
                if (_lanternModern91 != null && _lanternModern91.Mesh != null) return _lanternModern91;
                var b = new MeshBuilder();
                int metal = b.Col(new Color(0.26f, 0.30f, 0.36f), 0.35f);
                int glow = b.Col(new Color(1.0f, 0.90f, 0.62f), 0.90f);
                b.Cylinder(new Vector3(0f, 0f, 0f), 0.14f, 0.10f, 0.18f, 6, metal);
                b.Cylinder(new Vector3(0f, 0.16f, 0f), 0.055f, 0.045f, 2.15f, 6, metal);
                b.Box(new Vector3(0.18f, 2.26f, 0f), new Vector3(0.46f, 0.08f, 0.16f), metal);
                b.Box(new Vector3(0.28f, 2.20f, 0f), new Vector3(0.24f, 0.06f, 0.12f), glow);
                _lanternModern91 = b.Build("LanternModern91");
                return _lanternModern91;
            }
            if (era == 1)
            {
                if (_lanternStone91 != null && _lanternStone91.Mesh != null) return _lanternStone91;
                var b = new MeshBuilder();
                int stone = b.Col(new Color(0.48f, 0.46f, 0.43f), 0.12f);
                int iron = b.Col(new Color(0.20f, 0.21f, 0.24f), 0.32f);
                int glow = b.Col(new Color(1.0f, 0.78f, 0.34f), 0.90f);
                b.Cylinder(new Vector3(0f, 0f, 0f), 0.20f, 0.16f, 0.42f, 6, stone);
                b.Cylinder(new Vector3(0f, 0.40f, 0f), 0.07f, 0.06f, 1.35f, 6, iron);
                b.Box(new Vector3(0f, 1.88f, 0f), new Vector3(0.24f, 0.28f, 0.24f), glow);
                b.Cylinder(new Vector3(0f, 2.04f, 0f), 0.24f, 0.04f, 0.20f, 6, iron);
                _lanternStone91 = b.Build("LanternStone91");
                return _lanternStone91;
            }
            if (_lanternWood91 != null && _lanternWood91.Mesh != null) return _lanternWood91;
            {
                var b = new MeshBuilder();
                int wood = b.Col(new Color(0.42f, 0.28f, 0.16f), 0.08f);
                int iron = b.Col(new Color(0.20f, 0.21f, 0.24f), 0.30f);
                int flame = b.Col(new Color(1.0f, 0.78f, 0.30f), 0.95f);
                // Cozy medieval wooden post with cross-arm & hanging warm lantern
                b.Cylinder(new Vector3(0f, 0f, 0f), 0.11f, 0.08f, 1.95f, 8, wood);
                b.Box(new Vector3(0.20f, 1.88f, 0f), new Vector3(0.52f, 0.09f, 0.09f), wood);
                b.Box(new Vector3(0.38f, 1.72f, 0f), new Vector3(0.04f, 0.22f, 0.04f), iron);
                b.Box(new Vector3(0.38f, 1.52f, 0f), new Vector3(0.22f, 0.24f, 0.22f), flame);
                b.Cylinder(new Vector3(0.38f, 1.64f, 0f), 0.20f, 0.04f, 0.14f, 6, iron);
                b.Box(new Vector3(0.38f, 1.38f, 0f), new Vector3(0.24f, 0.05f, 0.24f), iron);
                _lanternWood91 = b.Build("LanternWood91");
                return _lanternWood91;
            }
        }

        void Update()
        {
            if (!GameSession.Live30) return;
            var root = GameRoot.Instance;
            if (root == null || root.World == null || root.SettlementSystem == null) return;

            // Update lantern warmth based on time-of-day (bright warm golden glow at dusk/night, subtle at midday!)
            float hour = root.Clock != null ? root.Clock.State.HourOfDay : 12f;
            bool nightish = hour < 6.5f || hour > 18.0f;
            float targetIntensity = nightish ? 3.2f : 0.45f;
            foreach (var kv in _map)
            {
                var ls = kv.Value.Lights;
                for (int i = 0; i < ls.Count; i++)
                    if (ls[i] != null) ls[i].intensity = Mathf.Lerp(ls[i].intensity, targetIntensity, Time.deltaTime * 2f);
            }

            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 2.5f;

            var aliveIds = new HashSet<int>();
            foreach (var s in root.SettlementSystem.Settlements)
            {
                if (s == null || s.Erased || s.Population <= 0 || s.Buildings == null || s.Buildings.Count == 0) continue;
                aliveIds.Add(s.Id);

                int era = EraOf(s);
                int sig = s.Buildings.Count * 31 + era * 7;
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b != null && !b.Burned) sig = sig * 17 + b.Id + (b.UnderConstruction ? 1 : 3);
                }

                if (_map.TryGetValue(s.Id, out var sp) && sp.BuiltSig == sig && sp.Era == era && sp.Root != null)
                    continue;

                RebuildSettlementPaths91(root.World, s, era, sig);
            }

            // Cleanup erased settlements
            var toRemove = new List<int>();
            foreach (var kv in _map) if (!aliveIds.Contains(kv.Key)) toRemove.Add(kv.Key);
            for (int i = 0; i < toRemove.Count; i++)
            {
                var sp = _map[toRemove[i]];
                if (sp.PathMesh != null) Destroy(sp.PathMesh);
                if (sp.PlazaMesh != null) Destroy(sp.PlazaMesh);
                if (sp.Root != null) Destroy(sp.Root);
                _map.Remove(toRemove[i]);
            }
        }

        static bool IsDryLand91(Planet world, Vector3 dir)
        {
            if (world == null || world.Data == null) return true;
            var samp = world.Data.Sample(dir);
            return !samp.IsWater && samp.Elevation > 0.045f;
        }

        void RebuildSettlementPaths91(Planet world, SettlementData s, int era, int sig)
        {
            if (_map.TryGetValue(s.Id, out var old))
            {
                if (old.PathMesh != null) Destroy(old.PathMesh);
                if (old.PlazaMesh != null) Destroy(old.PlazaMesh);
                if (old.Root != null) Destroy(old.Root);
            }

            var sp = new SettlementPaths91 { SettlementId = s.Id, BuiltSig = sig, Era = era };
            sp.Root = new GameObject($"VillagePaths91_{s.Id}");
            sp.Root.transform.SetParent(transform, false);

            var verts = new List<Vector3>(1024);
            var norms = new List<Vector3>(1024);
            var tris = new List<int>(2048);
            var lanternDirs = new List<Vector3>();

            Vector3 center = s.Center.normalized;
            float R = world.Data != null ? world.Data.Radius : 220f;

            // Collect built target buildings (skip coastal Shipyards so paths never run into the sea!)
            var targets = new List<BuildingData>();
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || b.Burned || b.UnderConstruction) continue;
                if (b.Type == BuildingType.Shipyard) continue;
                if (!IsDryLand91(world, b.Position.normalized)) continue;
                targets.Add(b);
            }

            // 1. Stage 92 (report 125047): Progressive villager-laid cobblestone settlement paving across the settlement radius!
            //    Grows stone-by-stone as buildings & population increase (skipping farms, pens, cemeteries & water).
            float maxBuildR = 7.5f;
            for (int i = 0; i < targets.Count; i++)
            {
                float d = Vector3.Angle(center, targets[i].Position.normalized) * Mathf.Deg2Rad * R;
                if (d > maxBuildR && d < 32f) maxBuildR = d;
            }
            float targetPaveR = Mathf.Clamp(maxBuildR + 2.5f, 7.0f, 28.0f);
            // Progressive stone-by-stone paving count: starts small in young hamlets, expands across the whole town in Masonry/Modern eras!
            float paveRatio = era == 0 ? Mathf.Clamp01((targets.Count - 2) / 14f) * 0.48f
                            : era == 1 ? Mathf.Clamp01(0.45f + targets.Count / 22f)
                                       : Mathf.Clamp01(0.65f + targets.Count / 18f);
            float plazaR = Mathf.Clamp(5.5f + targetPaveR * paveRatio * 0.82f, 5.8f, targetPaveR);

            var pVerts = new List<Vector3>(1024);
            var pNorms = new List<Vector3>(1024);
            var pTris = new List<int>(2048);
            AddPlazaCobbles92(world, center, plazaR, s, targets, pVerts, pNorms, pTris);
            if (pVerts.Count > 0 && pTris.Count > 0)
            {
                var pMesh = new Mesh { name = $"VillagePlazaMesh91_{s.Id}" };
                pMesh.SetVertices(pVerts);
                pMesh.SetNormals(pNorms);
                pMesh.SetTriangles(pTris, 0);
                pMesh.RecalculateBounds();
                sp.PlazaMesh = pMesh;

                var plazaGo = new GameObject("Plaza");
                plazaGo.transform.SetParent(sp.Root.transform, false);
                plazaGo.AddComponent<MeshFilter>().sharedMesh = pMesh;
                var pmr = plazaGo.AddComponent<MeshRenderer>();
                Color plazaCol = era == 2 ? new Color(0.74f, 0.76f, 0.80f)
                               : era == 1 ? new Color(0.79f, 0.75f, 0.66f)
                                          : new Color(0.81f, 0.72f, 0.56f);
                pmr.sharedMaterial = MaterialFactory.GetTerrain91(plazaCol, era == 2 ? 0.14f : 0.06f);
                pmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pmr.receiveShadows = true;
            }

            // 2. Clean, slender Prim's MST footpath network (ZERO overcrowded spiderweb spokes!)
            float pathHalfW = era == 2 ? 0.56f : era == 1 ? 0.52f : 0.48f;
            var outer = new List<BuildingData>();
            for (int i = 0; i < targets.Count; i++)
            {
                float d = Vector3.Angle(center, targets[i].Position.normalized) * Mathf.Deg2Rad * R;
                if (d > plazaR + 1.0f && d < 46f) outer.Add(targets[i]);
            }

            // Nodes: index 0 = plaza center; 1..outer.Count = outer buildings
            int nNodes = outer.Count + 1;
            var connected = new bool[nNodes];
            var nodeDirs = new Vector3[nNodes];
            nodeDirs[0] = center;
            for (int i = 0; i < outer.Count; i++) nodeDirs[i + 1] = outer[i].Position.normalized;
            connected[0] = true;

            int edgesAdded = 0;
            for (int step = 0; step < outer.Count && edgesAdded < 18; step++)
            {
                int bestU = -1, bestV = -1;
                float bestCost = 999f;
                for (int v = 1; v < nNodes; v++)
                {
                    if (connected[v]) continue;
                    for (int u = 0; u < nNodes; u++)
                    {
                        if (!connected[u]) continue;
                        float d = Vector3.Angle(nodeDirs[u], nodeDirs[v]) * Mathf.Deg2Rad * R;
                        // Slightly prefer connecting to a nearby neighbor over a long spoke all the way from center
                        float cost = u == 0 ? Mathf.Max(0f, d - plazaR * 0.75f) + 2.2f : d;
                        if (cost < bestCost && d < 28f)
                        {
                            bestCost = cost;
                            bestU = u;
                            bestV = v;
                        }
                    }
                }
                if (bestU < 0 || bestV < 0) break;
                connected[bestV] = true;
                Vector3 aDir = nodeDirs[bestU];
                Vector3 bDir = nodeDirs[bestV];
                // Start center spokes cleanly at the plaza rim so they never streak across the plaza
                if (bestU == 0)
                {
                    float fullD = Vector3.Angle(center, bDir) * Mathf.Deg2Rad * R;
                    float frac = Mathf.Clamp01((plazaR * 0.85f) / Mathf.Max(0.1f, fullD));
                    aDir = Vector3.Slerp(center, bDir, frac).normalized;
                }
                float distM = Vector3.Angle(aDir, bDir) * Mathf.Deg2Rad * R;
                if (distM >= 2.2f)
                {
                    float bendSign = ((edgesAdded % 2 == 0) ? 1f : -1f);
                    float bendMag = Mathf.Clamp(distM * 0.11f, 0.45f, 1.8f) * bendSign;
                    AddCurvedPathRibbon(world, aDir, bDir, pathHalfW, bendMag, R, s, targets, verts, norms, tris, lanternDirs, edgesAdded % 3 == 0);
                    edgesAdded++;
                }
            }

            if (verts.Count > 0)
            {
                var mesh = new Mesh { name = $"VillagePathMesh91_{s.Id}" };
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                sp.PathMesh = mesh;

                var pathGo = new GameObject("Paths");
                pathGo.transform.SetParent(sp.Root.transform, false);
                pathGo.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = pathGo.AddComponent<MeshRenderer>();
                Color pathCol = era == 2 ? new Color(0.62f, 0.64f, 0.67f)
                              : era == 1 ? new Color(0.71f, 0.67f, 0.59f)
                                         : new Color(0.76f, 0.66f, 0.48f); // warm sunlit sandy-earth footpath!
                mr.sharedMaterial = MaterialFactory.GetTerrain91(pathCol, era == 2 ? 0.12f : 0.04f);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }

            // 3. Warm path lanterns along outer footpaths — well outside the central plaza's own lamps (>= 11.5m) & widely spaced (>= 14m)!
            var lMesh = LanternMesh(era);
            int maxPosts = Mathf.Min(5, lanternDirs.Count);
            var placed = new List<Vector3>();
            int lightsAdded = 0;
            for (int i = 0; i < lanternDirs.Count && placed.Count < maxPosts; i++)
            {
                Vector3 ld = lanternDirs[i].normalized;
                if (world.Data != null && world.Data.IsWater(ld)) continue;
                if (Vector3.Angle(ld, center) * Mathf.Deg2Rad * R < 11.5f) continue; // keep well clear of central plaza lamps!
                if (HitsAnyBuilding91(ld, targets, -1, -1, 1.8f, R)) continue;
                if (InsideOpenYard91(ld, s, targets, R)) continue;
                bool tooClose = false;
                for (int p = 0; p < placed.Count; p++)
                    if (Vector3.Angle(ld, placed[p]) * Mathf.Deg2Rad * R < 14.0f) { tooClose = true; break; }
                if (tooClose) continue;
                placed.Add(ld);

                Vector3 gp = world.TryGetGround(ld, out var hit, out _) ? hit : world.ApproxSurfacePoint(ld);
                var post = lMesh.Spawn("PathLantern91", sp.Root.transform, gp, Quaternion.FromToRotation(Vector3.up, ld), Vector3.one, false);
                if (lightsAdded < 4)
                {
                    var lgo = new GameObject("WarmGlow");
                    lgo.transform.SetParent(post.transform, false);
                    lgo.transform.localPosition = new Vector3(0f, 1.95f, 0f);
                    var lt = lgo.AddComponent<Light>();
                    lt.type = LightType.Point;
                    lt.color = era == 2 ? new Color(1.0f, 0.90f, 0.68f) : new Color(1.0f, 0.68f, 0.26f);
                    lt.range = 10.5f;
                    lt.intensity = 1.4f;
                    lt.shadows = LightShadows.None;
                    sp.Lights.Add(lt);
                    lightsAdded++;
                }
            }

            _map[s.Id] = sp;
        }

        /// <summary>Stage 92 (report 125047): Lays crisp individual stone pavers in concentric rings across the settlement radius,
        /// conforming smoothly to spherical terrain while keeping farms, pens, cemeteries &amp; beaches completely clear!</summary>
        static void AddPlazaCobbles92(Planet world, Vector3 centerDir, float radiusM,
            SettlementData s, List<BuildingData> buildings, List<Vector3> verts, List<Vector3> norms, List<int> tris)
        {
            float R = world.Data != null ? world.Data.Radius : 220f;
            Vector3 up = centerDir.normalized;
            if (!IsDryLand91(world, up)) return;
            Vector3 refV = Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right;
            Vector3 tx = Vector3.Cross(up, refV).normalized;
            Vector3 tz = Vector3.Cross(up, tx).normalized;

            // Place concentric rings of individual hand-laid flagstones (spacing ~1.75m, crisp visible gaps between stones!)
            const float ringStep = 1.72f;
            int ringCount = Mathf.Clamp(Mathf.FloorToInt(radiusM / ringStep), 2, 16);
            int seed = s != null ? s.Id * 97 : 13;

            for (int r = 2; r <= ringCount; r++)
            {
                float rad = r * ringStep;
                float circ = 2f * Mathf.PI * rad;
                int stonesInRing = Mathf.Clamp(Mathf.RoundToInt(circ / 1.78f), 10, 72);
                float ringOffset = (r % 2) * (Mathf.PI / stonesInRing);

                for (int k = 0; k < stonesInRing; k++)
                {
                    float a = ringOffset + (k / (float)stonesInRing) * Mathf.PI * 2f;
                    int h = ((r * 73 + k * 31 + seed) & 0xFF);
                    // Organic tapering at outer rim so it looks hand-laid by villagers (not a harsh stencil!)
                    if (r == ringCount && (h % 3 == 0)) continue;

                    float jitterR = rad + ((h % 9) - 4) * 0.045f;
                    Vector3 tangDir = tx * Mathf.Cos(a) + tz * Mathf.Sin(a);
                    Vector3 stoneDir = (up + tangDir * (jitterR / R)).normalized;
                    if (!IsDryLand91(world, stoneDir)) continue;
                    if (InsideOpenYard91(stoneDir, s, buildings, R)) continue;
                    // Skip inside Farms & Gardens so stones never cover crop rows
                    bool onCrop = false;
                    for (int bi = 0; bi < buildings.Count; bi++)
                    {
                        var b = buildings[bi];
                        if (b == null) continue;
                        if (b.Type == BuildingType.Farm || b.Type == BuildingType.Garden)
                        {
                            float bd = Vector3.Angle(stoneDir, b.Position.normalized) * Mathf.Deg2Rad * R;
                            if (bd < 4.8f) { onCrop = true; break; }
                        }
                    }
                    if (onCrop) continue;

                    Vector3 gp = (world.TryGetGround(stoneDir, out var hit, out _) ? hit : world.ApproxSurfacePoint(stoneDir)) + stoneDir * 0.055f;
                    Vector3 sRef = Mathf.Abs(stoneDir.y) < 0.9f ? Vector3.up : Vector3.right;
                    Vector3 sX = Vector3.Cross(stoneDir, sRef).normalized;
                    Vector3 sZ = Vector3.Cross(stoneDir, sX).normalized;
                    float rotA = a + ((h % 7) - 3) * 0.08f;
                    Vector3 uAxis = sX * Mathf.Cos(rotA) + sZ * Mathf.Sin(rotA);
                    Vector3 vAxis = -sX * Mathf.Sin(rotA) + sZ * Mathf.Cos(rotA);

                    float hw = 0.64f + (h % 5) * 0.03f;
                    float hh = 0.56f + ((h >> 3) % 5) * 0.03f;
                    int baseIdx = verts.Count;
                    verts.Add(gp - uAxis * hw - vAxis * hh); norms.Add(stoneDir);
                    verts.Add(gp + uAxis * hw - vAxis * hh); norms.Add(stoneDir);
                    verts.Add(gp + uAxis * hw + vAxis * hh); norms.Add(stoneDir);
                    verts.Add(gp - uAxis * hw + vAxis * hh); norms.Add(stoneDir);
                    tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                    tris.Add(baseIdx); tris.Add(baseIdx + 3); tris.Add(baseIdx + 2);
                }
            }
        }

        static float FootprintRadius91(BuildingType bt)
        {
            switch (bt)
            {
                case BuildingType.Farm:
                case BuildingType.Pen:
                case BuildingType.Spaceport:
                case BuildingType.Castle:
                    return 4.6f;
                case BuildingType.Garden:
                case BuildingType.Barn:
                case BuildingType.Storehouse:
                case BuildingType.Granary:
                case BuildingType.Hospital:
                case BuildingType.School:
                case BuildingType.Library:
                    return 3.4f;
                default:
                    return 2.6f;
            }
        }

        static bool HitsAnyBuilding91(Vector3 dir, List<BuildingData> buildings, int ignoreA, int ignoreB, float padM, float R)
        {
            for (int i = 0; i < buildings.Count; i++)
            {
                var b = buildings[i];
                if (b == null || b.Id == ignoreA || b.Id == ignoreB) continue;
                float d = Vector3.Angle(dir, b.Position.normalized) * Mathf.Deg2Rad * R;
                if (d < FootprintRadius91(b.Type) + padM) return true;
            }
            return false;
        }

        static bool InsideOpenYard91(Vector3 dir, SettlementData s, List<BuildingData> buildings, float R)
        {
            // Keep footpaths strictly out of open ground-level animal pens, village pastures, and cemeteries!
            if (s != null)
            {
                if (s.HasPasture)
                {
                    float pr = 7.4f + s.PastureLevel * 1.4f;
                    if (Vector3.Angle(dir, s.Pasture.normalized) * Mathf.Deg2Rad * R < pr) return true;
                }
                if (s.HasCemetery)
                {
                    float cr = Mathf.Max(6.4f, s.CemeteryRadius) + 0.6f;
                    if (Vector3.Angle(dir, s.Cemetery.normalized) * Mathf.Deg2Rad * R < cr) return true;
                }
            }
            for (int i = 0; i < buildings.Count; i++)
            {
                var b = buildings[i];
                if (b == null || b.Type != BuildingType.Pen) continue;
                float d = Vector3.Angle(dir, b.Position.normalized) * Mathf.Deg2Rad * R;
                if (d < 4.55f) return true;
            }
            return false;
        }

        static void AddCurvedPathRibbon(Planet world, Vector3 aDir, Vector3 bDir, float halfWidthM, float bendM, float R,
            SettlementData s, List<BuildingData> buildings, List<Vector3> verts, List<Vector3> norms, List<int> tris, List<Vector3> lanternDirs, bool placeLantern)
        {
            float distM = Vector3.Angle(aDir, bDir) * Mathf.Deg2Rad * R;
            int steps = Mathf.Clamp(Mathf.RoundToInt(distM / 1.6f), 4, 22);

            Vector3 mid = (aDir + bDir).normalized;
            Vector3 fwd = (bDir - aDir).normalized;
            Vector3 side = Vector3.Cross(mid, fwd).normalized;
            Vector3 ctrl = (mid + side * (bendM / R)).normalized;

            int validRows = 0;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float u = 1f - t;
                Vector3 pDir = (u * u * aDir + 2f * u * t * ctrl + t * t * bDir).normalized;
                Vector3 tang = (2f * u * (ctrl - aDir) + 2f * t * (bDir - ctrl)).normalized;
                Vector3 perp = Vector3.Cross(pDir, tang).normalized;
                float wVar = halfWidthM * (0.90f + 0.16f * Mathf.Sin(t * Mathf.PI * 2.5f + bendM));

                Vector3 lDir = (pDir - perp * (wVar / R)).normalized;
                Vector3 rDir = (pDir + perp * (wVar / R)).normalized;
                // Stage 91 (reports 122328, 122730): verify center AND both left/right edges are dry inland (NEVER bleed onto beach/water!)
                if (!IsDryLand91(world, pDir) || !IsDryLand91(world, lDir) || !IsDryLand91(world, rDir) || InsideOpenYard91(pDir, s, buildings, R))
                {
                    if (validRows > 0) validRows = 0;
                    continue;
                }
                // Stage 91: sit cleanly at +0.078m above ground (just above plaza +0.065m, never buried under terrain chords!)
                Vector3 lPos = (world.TryGetGround(lDir, out var lg, out _) ? lg : world.ApproxSurfacePoint(lDir)) + lDir * 0.078f;
                Vector3 rPos = (world.TryGetGround(rDir, out var rg, out _) ? rg : world.ApproxSurfacePoint(rDir)) + rDir * 0.078f;

                int rowIdx = verts.Count;
                verts.Add(lPos); norms.Add(lDir);
                verts.Add(rPos); norms.Add(rDir);

                if (validRows > 0)
                {
                    int p0 = rowIdx - 2, p1 = rowIdx - 1, c0 = rowIdx, c1 = rowIdx + 1;
                    tris.Add(p0); tris.Add(c0); tris.Add(p1);
                    tris.Add(p1); tris.Add(c0); tris.Add(c1);
                }
                validRows++;

                if (placeLantern && i == steps / 2)
                {
                    Vector3 postDir = (pDir + perp * ((wVar + 0.65f) / R)).normalized;
                    lanternDirs.Add(postDir);
                }
            }
        }
    }
}
