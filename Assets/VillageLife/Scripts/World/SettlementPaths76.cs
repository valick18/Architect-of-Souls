using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Settlements;
using VillageLife.Technologies;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 76B: Beautiful era-evolving footpaths and streets inside every settlement.
    /// - Connects Camp/Storehouse to all buildings via Prim's MST + organic loop edges on the sphere.
    /// - Evolves visually by Era: Dirt Trails (0-1) -> Cobblestone with curbs (2-4) -> Asphalt with sidewalks (5-8).
    /// - 100% batched into ONE single Mesh per settlement for smooth Desktop & WebGL FPS.
    /// - Provides a walking speed multiplier for villagers inside settlements with paths.
    /// </summary>
    public sealed class SettlementPaths76 : MonoBehaviour
    {
        public static SettlementPaths76 Instance { get; private set; }

        sealed class PathEntry
        {
            public int SettlementId;
            public int Signature;
            public int EraTier; // 0 = dirt, 1 = cobble, 2 = asphalt
            public GameObject Go;
            public Mesh Mesh;
        }

        readonly Dictionary<int, PathEntry> _entries = new Dictionary<int, PathEntry>();
        float _timer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("SettlementPaths76");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<SettlementPaths76>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public static float SpeedMultiplierFor(SettlementData s)
        {
            if (s == null || s.Buildings == null || s.Buildings.Count < 2) return 1f;
            int era = TechTree.EraOf(s);
            if (era >= 5) return 1.35f;
            if (era >= 2) return 1.25f;
            return 1.15f;
        }

        void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 2.5f;

            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null || root.World == null) return;
            var list = root.SettlementSystem.Settlements;
            var activeIds = new HashSet<int>();

            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Population <= 0 || s.Buildings == null || s.Buildings.Count < 2) continue;
                activeIds.Add(s.Id);
                int era = TechTree.EraOf(s);
                int tier = era >= 5 ? 2 : era >= 2 ? 1 : 0;
                int sig = ComputeSignature(s, tier);

                if (_entries.TryGetValue(s.Id, out var existing) && existing.Signature == sig && existing.Go != null)
                    continue;

                RebuildSettlementPaths(root.World, s, tier, sig);
            }

            // Cleanup vanished settlements
            var toRemove = new List<int>();
            foreach (var kv in _entries)
                if (!activeIds.Contains(kv.Key)) toRemove.Add(kv.Key);
            for (int i = 0; i < toRemove.Count; i++)
            {
                var e = _entries[toRemove[i]];
                if (e.Go != null) Destroy(e.Go);
                if (e.Mesh != null) Destroy(e.Mesh);
                _entries.Remove(toRemove[i]);
            }
        }

        static int ComputeSignature(SettlementData s, int tier)
        {
            int h = tier * 397 ^ s.Buildings.Count;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || b.UnderConstruction) continue;
                h = (h * 31) ^ b.Id;
            }
            return h;
        }

        void RebuildSettlementPaths(Planet planet, SettlementData s, int tier, int sig)
        {
            if (_entries.TryGetValue(s.Id, out var old))
            {
                if (old.Go != null) Destroy(old.Go);
                if (old.Mesh != null) Destroy(old.Mesh);
            }

            // Collect hub (Camp) + completed building anchor points
            var nodes = new List<Vector3>(s.Buildings.Count + 1);
            nodes.Add(s.Center.normalized);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || b.UnderConstruction) continue;
                if (b.Type == BuildingType.Shipyard) continue;
                nodes.Add(b.Position.normalized);
            }
            if (nodes.Count < 2) return;

            // Prim's Minimum Spanning Tree for clean organic settlement street layout
            int n = nodes.Count;
            bool[] inTree = new bool[n];
            inTree[0] = true;
            var edges = new List<(int a, int b)>(n + 4);
            for (int step = 1; step < n; step++)
            {
                int bestA = -1, bestB = -1;
                float bestDot = -2f;
                for (int a = 0; a < n; a++)
                {
                    if (!inTree[a]) continue;
                    for (int b = 0; b < n; b++)
                    {
                        if (inTree[b]) continue;
                        float d = Vector3.Dot(nodes[a], nodes[b]);
                        if (d > bestDot) { bestDot = d; bestA = a; bestB = b; }
                    }
                }
                if (bestA >= 0 && bestB >= 0)
                {
                    inTree[bestB] = true;
                    // Skip very distant outlier fields/mines
                    float arc = Mathf.Acos(Mathf.Clamp(bestDot, -1f, 1f)) * planet.Data.Radius;
                    if (arc <= 26f) edges.Add((bestA, bestB));
                }
            }

            // Add 1-2 short cross-links for medium/large settlements so paths form pleasant blocks
            if (n >= 6)
            {
                int added = 0;
                for (int a = 1; a < n && added < 2; a += 3)
                {
                    int b = (a + 2) % n;
                    if (b == 0) b = 1;
                    float arc = SphericalMath.ArcDistance(nodes[a], nodes[b], planet.Data.Radius);
                    if (arc > 3f && arc < 14f) { edges.Add((a, b)); added++; }
                }
            }

            if (edges.Count == 0) return;

            // Build ONE single batched mesh for all paths in this settlement
            var mb = new MeshBuilder();
            int mainCol, edgeCol;
            float halfW, curbW;
            if (tier == 0)
            {
                mainCol = mb.Col(new Color(0.56f, 0.45f, 0.30f), 0.08f);
                edgeCol = mb.Col(new Color(0.46f, 0.37f, 0.24f), 0.06f);
                halfW = 0.40f; curbW = 0.08f;
            }
            else if (tier == 1)
            {
                mainCol = mb.Col(new Color(0.58f, 0.56f, 0.52f), 0.14f);
                edgeCol = mb.Col(new Color(0.44f, 0.43f, 0.41f), 0.12f);
                halfW = 0.50f; curbW = 0.11f;
            }
            else
            {
                mainCol = mb.Col(new Color(0.24f, 0.25f, 0.28f), 0.12f);
                edgeCol = mb.Col(new Color(0.72f, 0.73f, 0.76f), 0.14f);
                halfW = 0.56f; curbW = 0.16f;
            }

            Vector3 origin = planet.ApproxSurfacePoint(nodes[0]);
            for (int e = 0; e < edges.Count; e++)
            {
                Vector3 dA = nodes[edges[e].a];
                Vector3 dB = nodes[edges[e].b];
                float arc = SphericalMath.ArcDistance(dA, dB, planet.Data.Radius);
                int segs = Mathf.Clamp(Mathf.CeilToInt(arc / 1.4f), 2, 16);

                // Slight organic midpoint curve
                Vector3 midDir = (dA + dB).normalized;
                Vector3 tang = Vector3.Cross(dA, dB);
                if (tang.sqrMagnitude > 1e-6f)
                    midDir = (midDir + tang.normalized * (0.002f * ((e & 1) == 0 ? 1f : -1f))).normalized;

                Vector3 prevL = Vector3.zero, prevR = Vector3.zero, prevCL = Vector3.zero, prevCR = Vector3.zero;
                for (int k = 0; k <= segs; k++)
                {
                    float t = k / (float)segs;
                    float omt = 1f - t;
                    Vector3 dir = (omt * omt * dA + 2f * omt * t * midDir + t * t * dB).normalized;
                    Vector3 nextDir = k < segs
                        ? (((1f - (t + 0.05f)) * (1f - (t + 0.05f)) * dA + 2f * (1f - (t + 0.05f)) * (t + 0.05f) * midDir + (t + 0.05f) * (t + 0.05f) * dB).normalized)
                        : dir;
                    Vector3 fwd = (nextDir - dir);
                    if (fwd.sqrMagnitude < 1e-8f) fwd = (dB - dA);
                    Vector3 side = Vector3.Cross(dir, fwd).normalized;
                    if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(dir, Vector3.up).normalized;

                    Vector3 surf = planet.ApproxSurfacePoint(dir) + dir * 0.055f - origin;
                    Vector3 pL = surf - side * halfW;
                    Vector3 pR = surf + side * halfW;
                    Vector3 cL = surf - side * (halfW + curbW) - dir * 0.01f;
                    Vector3 cR = surf + side * (halfW + curbW) - dir * 0.01f;

                    if (k > 0)
                    {
                        Vector3 inside = surf - dir * 2f;
                        mb.Quad(prevL, prevR, pR, pL, mainCol, inside);
                        mb.Quad(prevCL, prevL, pL, cL, edgeCol, inside);
                        mb.Quad(prevR, prevCR, cR, pR, edgeCol, inside);
                    }
                    prevL = pL; prevR = pR; prevCL = cL; prevCR = cR;
                }
            }

            // Central plaza disc around Camp
            {
                Vector3 up = nodes[0];
                Vector3 right = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 fwd = Vector3.Cross(right, up).normalized;
                float pr = tier == 2 ? 2.2f : tier == 1 ? 1.85f : 1.45f;
                int sides = 12;
                Vector3 centerPt = up * 0.06f;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides;
                    float a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 dir0 = (up + (right * Mathf.Cos(a0) + fwd * Mathf.Sin(a0)) * (pr / planet.Data.Radius)).normalized;
                    Vector3 dir1 = (up + (right * Mathf.Cos(a1) + fwd * Mathf.Sin(a1)) * (pr / planet.Data.Radius)).normalized;
                    Vector3 v0 = planet.ApproxSurfacePoint(dir0) + dir0 * 0.06f - origin;
                    Vector3 v1 = planet.ApproxSurfacePoint(dir1) + dir1 * 0.06f - origin;
                    mb.Tri(centerPt, v1, v0, mainCol, centerPt - up * 2f);
                }
            }

            var am = mb.Build("SettlementPaths_" + s.Id);
            var go = am.Spawn("SettlementPaths_" + s.Id, transform, origin, Quaternion.identity, Vector3.one, false);
            _entries[s.Id] = new PathEntry
            {
                SettlementId = s.Id,
                Signature = sig,
                EraTier = tier,
                Go = go,
                Mesh = am.Mesh
            };
        }
    }
}
