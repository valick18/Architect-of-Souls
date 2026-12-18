using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Technologies;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 89: Procedural City Fortifications (wooden palisade -> stone battlement wall -> modern barrier)
    /// with 4 gates &amp; watchtowers around large settlements (>= 14 residents + Defense/Fortification tech),
    /// plus animated 3D Dynasty Banners fluttering at every settlement plaza and city gate.
    /// </summary>
    public sealed class CityFortifications89 : MonoBehaviour
    {
        public static CityFortifications89 Instance { get; private set; }

        sealed class FortVisual
        {
            public GameObject Root;
            public int Tier;        // 0 = banner only, 1 = palisade, 2 = stone wall, 3 = modern wall
            public float Radius;
            public float Integrity01 = 1f; // Stage 90: real siege wall integrity (0..1)
            public Color BannerColor;
            public readonly List<Transform> Flags = new List<Transform>();
        }

        public int GetWallTier(int settlementId) => _visuals.TryGetValue(settlementId, out var fv) ? fv.Tier : 0;
        public float GetWallIntegrity01(int settlementId) => _visuals.TryGetValue(settlementId, out var fv) ? fv.Integrity01 : 0f;

        /// <summary>Stage 90: real siege defense multiplier (up to 1.66x for intact modern walls).</summary>
        public float DefenseMultiplier(int settlementId)
        {
            if (!_visuals.TryGetValue(settlementId, out var fv) || fv.Tier <= 0) return 1f;
            return 1f + fv.Tier * 0.22f * Mathf.Clamp01(fv.Integrity01);
        }

        /// <summary>Stage 90: damages city walls during a siege battle and notifies the player.</summary>
        public void DamageWall(int settlementId, float amount01, string cityName)
        {
            if (!_visuals.TryGetValue(settlementId, out var fv) || fv.Tier <= 0) return;
            fv.Integrity01 = Mathf.Max(0.10f, fv.Integrity01 - amount01);
            int pct = Mathf.RoundToInt(fv.Integrity01 * 100f);
            Notifications.Post(Loc.T($"ОБЛОГА «{cityName}»: міські стіни пошкоджено (цілісність {pct}%)!",
                                     $"SIEGE OF «{cityName}»: city walls damaged (integrity {pct}%)!"));
        }

        readonly Dictionary<int, FortVisual> _visuals = new Dictionary<int, FortVisual>();
        float _checkTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("CityFortifications89");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<CityFortifications89>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            ClearAll();
            if (Instance == this) Instance = null;
        }

        void ClearAll()
        {
            foreach (var kv in _visuals)
                if (kv.Value.Root != null) Destroy(kv.Value.Root);
            _visuals.Clear();
        }

        void Update()
        {
            // Flutter dynasty flags smoothly in the wind
            float t = Time.time;
            foreach (var kv in _visuals)
            {
                var flags = kv.Value.Flags;
                for (int i = 0; i < flags.Count; i++)
                {
                    if (flags[i] == null) continue;
                    float wave = Mathf.Sin(t * 3.4f + i * 1.1f) * 14f;
                    flags[i].localRotation = Quaternion.Euler(0f, wave, 0f);
                }
            }

            _checkTimer -= Time.unscaledDeltaTime;
            if (_checkTimer > 0f) return;
            _checkTimer = 4.0f;

            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null || root.World == null || root.World.Data == null) return;
            if (!VillageLife.Saving.GameSession.Live30) { if (_visuals.Count > 0) ClearAll(); return; }

            var activeIds = new HashSet<int>();
            foreach (var s in root.SettlementSystem.Settlements)
            {
                if (s == null || s.Erased || s.Population <= 0) continue;
                activeIds.Add(s.Id);

                // Stage 90 (report_20261209_200254): auto-wall ring disabled so crooked walls never clip into trees/buildings;
                // only the settlement dynasty banner (tier 0) is shown until villager-built fortifications are added.
                int tier = 0;
                float ringR = ComputeWallRadius(s, root.World.Data.Radius);
                bool needRebuild = !_visuals.TryGetValue(s.Id, out var fv) || fv.Root == null
                                   || fv.Tier != tier
                                   || Mathf.Abs(fv.Radius - ringR) > 4.5f
                                   || fv.BannerColor != s.Banner;
                if (needRebuild)
                {
                    float prevInt = fv != null ? fv.Integrity01 : 1f;
                    if (fv != null && fv.Root != null) Destroy(fv.Root);
                    var built = BuildFortification(s, root.World, tier, ringR);
                    built.Integrity01 = prevInt;
                    _visuals[s.Id] = built;
                }
                else if (fv != null && fv.Tier > 0 && fv.Integrity01 < 0.999f && s.Stock != null)
                {
                    // Stage 90: auto-repair damaged siege walls using Stone/Wood/Concrete
                    bool paid = (fv.Tier == 1 && s.Stock.Wood >= 2f) ? (s.Stock.Wood -= 2f) >= 0f
                              : (fv.Tier == 2 && s.Stock.Stone >= 2f) ? (s.Stock.Stone -= 2f) >= 0f
                              : (fv.Tier >= 3 && s.Stock.Concrete >= 1.5f) ? (s.Stock.Concrete -= 1.5f) >= 0f : false;
                    if (paid) fv.Integrity01 = Mathf.Min(1f, fv.Integrity01 + 0.08f);
                }
            }

            // Cleanup erased/abandoned settlements
            var toRemove = new List<int>();
            foreach (var kv in _visuals)
                if (!activeIds.Contains(kv.Key)) toRemove.Add(kv.Key);
            for (int i = 0; i < toRemove.Count; i++)
            {
                if (_visuals[toRemove[i]].Root != null) Destroy(_visuals[toRemove[i]].Root);
                _visuals.Remove(toRemove[i]);
            }
        }

        static int DesiredWallTier(SettlementData s)
        {
            if (s.Population < 14) return 0; // plaza dynasty banner only
            if (TechTree.Has(s, TechId.Modernism) && s.Population >= 22) return 3;
            if (TechTree.Has(s, TechId.Fortification) || TechTree.Has(s, TechId.Castlecraft)) return 2;
            if (TechTree.Has(s, TechId.Defense)) return 1;
            return 0;
        }

        static float ComputeWallRadius(SettlementData s, float planetR)
        {
            float maxD = 16f;
            if (s.Buildings != null)
            {
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b == null || b.Burned) continue;
                    if (b.Type == BuildingType.Shipyard || b.Type == BuildingType.OilRig) continue;
                    float d = SphericalMath.ArcDistance(s.Center, b.Position, planetR) + BuildingCatalog.Footprint(b.Type) + 3.5f;
                    if (d > maxD && d < 46f) maxD = d;
                }
            }
            return Mathf.Clamp(maxD, 16f, 44f);
        }

        static FortVisual BuildFortification(SettlementData s, Planet planet, int tier, float wallR)
        {
            var fv = new FortVisual
            {
                Root = new GameObject("CityFort_" + s.Id),
                Tier = tier,
                Radius = wallR,
                BannerColor = s.Banner
            };

            var pd = planet.Data;
            float R = pd.Radius;
            Vector3 up = s.Center.normalized;
            SphericalMath.TangentBasis(up, out var t1, out var t2);

            Color bannerCol = s.Banner.a > 0.01f ? s.Banner : new Color(0.86f, 0.24f, 0.22f);
            var poleMat = MaterialFactory.GetLit(new Color(0.42f, 0.28f, 0.16f), 0.12f, 0f);
            var goldMat = MaterialFactory.GetLit(new Color(0.95f, 0.80f, 0.26f), 0.65f, 0.1f);
            var flagMat = MaterialFactory.GetLit(bannerCol, 0.08f, 0f);

            // Stage 90 (report_20261210_112149): removed blocky primitive plaza banner flag!
            return fv;

            // 2. Perimeter Wall / Palisade with 4 open gates & flanking towers
            int segments = Mathf.Clamp(Mathf.RoundToInt(wallR * 1.45f), 24, 48);
            float segArc = (2f * Mathf.PI * wallR) / segments;
            var wallMat = tier == 1 ? MaterialFactory.GetLit(new Color(0.46f, 0.30f, 0.16f), 0.08f, 0f)
                        : tier == 2 ? MaterialFactory.GetLit(new Color(0.60f, 0.59f, 0.56f), 0.10f, 0f)
                                    : MaterialFactory.GetLit(new Color(0.76f, 0.79f, 0.83f), 0.22f, 0f);
            var trimMat = tier == 1 ? MaterialFactory.GetLit(new Color(0.32f, 0.20f, 0.10f), 0.06f, 0f)
                        : tier == 2 ? MaterialFactory.GetLit(new Color(0.44f, 0.43f, 0.42f), 0.12f, 0f)
                                    : MaterialFactory.GetLit(new Color(0.26f, 0.84f, 1.0f), 0.25f, 1.6f);

            int gateStep = Mathf.Max(4, segments / 4);
            for (int i = 0; i < segments; i++)
            {
                bool isGate = (i % gateStep) == 0;
                bool isGateFlank = ((i + 1) % gateStep == 0) || ((i - 1 + segments) % gateStep == 0);
                float ang = (i / (float)segments) * Mathf.PI * 2f;
                Vector3 tangent = t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang);
                Vector3 dir = SphericalMath.Rotate(up, tangent, wallR / R);
                if (pd.IsWater(dir) || pd.ElevationAt(dir) < 0.2f) continue;

                Vector3 pos = planet.TryGetGround(dir, out var gp, out _) ? gp : planet.ApproxSurfacePoint(dir);
                Vector3 nrm = dir.normalized;
                Vector3 along = Vector3.Cross(nrm, (pos - planet.ApproxSurfacePoint(up)).normalized);
                if (along.sqrMagnitude < 1e-4f) along = Vector3.Cross(nrm, t1);
                along.Normalize();
                Quaternion rot = Quaternion.LookRotation(along, nrm);

                if (isGate)
                {
                    // Open gate archway + overhead dynasty flag
                    var arch = new GameObject("Gate_" + i);
                    arch.transform.SetParent(fv.Root.transform, false);
                    arch.transform.SetPositionAndRotation(pos, rot);
                    float gh = tier == 1 ? 2.4f : 3.2f;
                    PrimitiveFactory.Create("Lintel", PrimitiveType.Cube, arch.transform, new Vector3(0f, gh, 0f), new Vector3(0.65f, 0.42f, segArc * 1.05f), trimMat);
                    SpawnDynastyFlag(fv, planet, dir, poleMat, goldMat, flagMat, 0.95f, gh + 0.15f);
                    continue;
                }

                var segGo = new GameObject("WallSeg_" + i);
                segGo.transform.SetParent(fv.Root.transform, false);
                segGo.transform.SetPositionAndRotation(pos, rot);

                if (isGateFlank)
                {
                    // Flanking defense bastion tower
                    float th = tier == 1 ? 3.2f : tier == 2 ? 4.4f : 4.6f;
                    PrimitiveFactory.Create("Tower", PrimitiveType.Cylinder, segGo.transform, new Vector3(0f, th * 0.5f - 0.3f, 0f), new Vector3(1.55f, th * 0.55f, 1.55f), wallMat);
                    PrimitiveFactory.Create("Cap", PrimitiveType.Cylinder, segGo.transform, new Vector3(0f, th, 0f), new Vector3(1.75f, 0.22f, 1.75f), trimMat);
                }
                else
                {
                    float wh = tier == 1 ? 1.85f : tier == 2 ? 2.55f : 2.75f;
                    float wt = tier == 1 ? 0.38f : 0.68f;
                    PrimitiveFactory.Create("Wall", PrimitiveType.Cube, segGo.transform, new Vector3(0f, wh * 0.5f - 0.25f, 0f), new Vector3(wt, wh + 0.5f, segArc * 1.08f), wallMat);
                    if (tier >= 2)
                        PrimitiveFactory.Create("Crest", PrimitiveType.Cube, segGo.transform, new Vector3(0f, wh + 0.14f, 0f), new Vector3(wt * 1.15f, 0.24f, segArc * 0.52f), trimMat);
                }
            }

            foreach (var mr in fv.Root.GetComponentsInChildren<MeshRenderer>())
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return fv;
        }

        static void SpawnDynastyFlag(FortVisual fv, Planet planet, Vector3 dir, Material poleMat, Material goldMat, Material flagMat, float scale, float yOffset = 0f)
        {
            Vector3 pos = planet.TryGetGround(dir, out var gp, out _) ? gp : planet.ApproxSurfacePoint(dir);
            Vector3 nrm = dir.normalized;
            var go = new GameObject("DynastyBanner");
            go.transform.SetParent(fv.Root.transform, false);
            go.transform.SetPositionAndRotation(pos + nrm * yOffset, Quaternion.FromToRotation(Vector3.up, nrm));
            go.transform.localScale = Vector3.one * scale;

            PrimitiveFactory.Create("Pole", PrimitiveType.Cylinder, go.transform, new Vector3(0f, 1.6f, 0f), new Vector3(0.08f, 1.6f, 0.08f), poleMat);
            PrimitiveFactory.Create("Finial", PrimitiveType.Sphere, go.transform, new Vector3(0f, 3.25f, 0f), Vector3.one * 0.18f, goldMat);

            var pivot = new GameObject("FlagPivot").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0f, 2.75f, 0f);
            PrimitiveFactory.Create("Cloth", PrimitiveType.Cube, pivot, new Vector3(0.68f, 0f, 0f), new Vector3(1.32f, 0.72f, 0.05f), flagMat);
            PrimitiveFactory.Create("Stripe", PrimitiveType.Cube, pivot, new Vector3(0.68f, 0f, 0f), new Vector3(1.34f, 0.16f, 0.06f), goldMat);
            fv.Flags.Add(pivot);
        }
    }
}
