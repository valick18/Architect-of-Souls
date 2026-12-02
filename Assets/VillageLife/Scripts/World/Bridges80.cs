using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Saving;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.UI;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 80: Bridges over Water (Rivers & Narrow Straits up to 16-22 units)!
    /// - Settlements automatically construct era-appropriate foot/caravan bridges over nearby rivers & narrow straits
    ///   (Wooden timber bridge with railings -> Stone arched bridge -> Modern concrete bridge with lamps).
    /// - God can also place a Bridge anywhere over water via GodPower.BuildBridge!
    /// - Persisted in bridges80_slot{N}.json with SaveSystem.FlushWebGLPersistence75 for WebGL/itch.io.
    /// </summary>
    public sealed class Bridges80 : MonoBehaviour
    {
        public static Bridges80 Instance { get; private set; }

        [Serializable]
        public sealed class BridgeRecord80
        {
            public Vector3 StartDir, EndDir;
            public int EraTier; // 0 = Wood, 1 = Stone, 2 = Concrete
        }

        [Serializable]
        sealed class BridgeSaveBlob80
        {
            public List<BridgeRecord80> Bridges = new List<BridgeRecord80>();
        }

        readonly List<BridgeRecord80> _records = new List<BridgeRecord80>();
        readonly List<GameObject> _views = new List<GameObject>();
        readonly List<Mesh> _meshes = new List<Mesh>();
        const int BridgeWalkwayOwner80 = -8080;
        float _scanTimer;
        int _scanIndex81;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("Bridges80");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<Bridges80>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void ResetForNewWorld80()
        {
            for (int i = 0; i < _views.Count; i++) if (_views[i] != null) Destroy(_views[i]);
            for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
            _views.Clear();
            _meshes.Clear();
            _records.Clear();
            Walkways.RemoveOwner(BridgeWalkwayOwner80);
        }

        static string SlotPath80(int slot) => Path.Combine(Application.persistentDataPath, "bridges80_slot" + slot + ".json");

        public void SaveToSlot80(int slot)
        {
            try
            {
                var blob = new BridgeSaveBlob80 { Bridges = new List<BridgeRecord80>(_records) };
                string json = JsonUtility.ToJson(blob, false);
                File.WriteAllText(SlotPath80(slot), json);
                SaveSystem.FlushWebGLPersistence75("bridges80_slot" + slot, json);
            }
            catch (Exception e) { Debug.LogWarning("[Bridges80] Save failed: " + e.Message); }
        }

        public void LoadFromSlot80(int slot)
        {
            ResetForNewWorld80();
            string path = SlotPath80(slot);
            string json = File.Exists(path) ? File.ReadAllText(path) : SaveSystem.TryReadMirror75("bridges80_slot" + slot);
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var blob = JsonUtility.FromJson<BridgeSaveBlob80>(json);
                var planet = GameRoot.Instance != null ? GameRoot.Instance.World : null;
                if (blob?.Bridges != null && planet != null)
                {
                    float R = planet.Data.Radius;
                    for (int i = 0; i < blob.Bridges.Count; i++)
                    {
                        var rec = blob.Bridges[i];
                        if (rec == null) continue;
                        // Stage 82 (report 092000): prune legacy broken bridges that cut straight through buildings or shipyards
                        if (HitsAnyBuilding82(rec.StartDir, rec.EndDir, R, 1.8f)) continue;
                        AddAndSpawnBridge(planet, rec);
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Bridges80] Load failed: " + e.Message); }
        }

        /// <summary>GodPower.BuildBridge: click any water point to span a bridge between the two nearest opposite shorelines!</summary>
        public bool GodBuildBridge80(Vector3 waterDir, out string message)
        {
            var root = GameRoot.Instance;
            if (root == null || root.World == null) { message = "Світ не готовий"; return false; }
            var planet = root.World;
            Vector3 up = waterDir.normalized;
            float R = planet.Data.Radius;
            // Stage 82 (report 124733): if player clicked near the riverbank instead of dead-center on water, snap to nearest water point!
            if (!planet.Data.IsWater(up))
            {
                Vector3 rTmp = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 fTmp = Vector3.Cross(rTmp, up).normalized;
                bool foundWater = false;
                for (float rad = 1.2f; rad <= 6.5f && !foundWater; rad += 1.3f)
                {
                    for (int k = 0; k < 12; k++)
                    {
                        float a = k * 30f * Mathf.Deg2Rad;
                        Vector3 cand = (up + (rTmp * Mathf.Cos(a) + fTmp * Mathf.Sin(a)) * (rad / R)).normalized;
                        if (planet.Data.IsWater(cand)) { up = cand; foundWater = true; break; }
                    }
                }
                if (!foundWater)
                {
                    message = Loc.T("Клацніть по воді (річці або вузькій протоці), щоб збудувати міст між берегами.", "Click on water (a river or narrow strait) to build a bridge between shores.");
                    return false;
                }
            }

            // Search 12 compass axes through water point for the shortest valid land-to-land span (<= 30 units)
            Vector3 right = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 fwd = Vector3.Cross(right, up).normalized;
            Vector3 bestA = Vector3.zero, bestB = Vector3.zero;
            float bestSpan = float.MaxValue;

            for (int k = 0; k < 12; k++)
            {
                float ang = k * 15f * Mathf.Deg2Rad;
                Vector3 axis = (right * Mathf.Cos(ang) + fwd * Mathf.Sin(ang)).normalized;
                Vector3 landA = Vector3.zero, landB = Vector3.zero;
                for (float d = 1.0f; d <= 16f; d += 0.75f)
                {
                    Vector3 c = (up + axis * (d / R)).normalized;
                    if (!planet.Data.IsWater(c)) { landA = c; break; }
                }
                for (float d = 1.0f; d <= 16f; d += 0.75f)
                {
                    Vector3 c = (up - axis * (d / R)).normalized;
                    if (!planet.Data.IsWater(c)) { landB = c; break; }
                }
                if (landA.sqrMagnitude > 0.5f && landB.sqrMagnitude > 0.5f)
                {
                    float span = SphericalMath.ArcDistance(landA, landB, R);
                    if (span >= 2.2f && span <= 30f && !HitsAnyBuilding82(landA, landB, R, 1.4f) && span < bestSpan)
                    {
                        bestSpan = span; bestA = landA; bestB = landB;
                    }
                }
            }

            if (bestSpan > 30f)
            {
                message = Loc.T("Занадто широке море для мосту (максимум ~30 од.). Оберіть вужчу протоку або річку.", "Water is too wide for a bridge (max ~30 units). Pick a narrower strait or river.");
                return false;
            }

            int tier = 0;
            var nearS = root.SettlementSystem != null ? root.SettlementSystem.NearestSettlement(up, 50f) : null;
            if (nearS != null)
            {
                int era = TechTree.EraOf(nearS);
                tier = era >= 5 ? 2 : era >= 2 ? 1 : 0;
            }
            AddAndSpawnBridge(planet, new BridgeRecord80 { StartDir = bestA, EndDir = bestB, EraTier = tier });
            message = "Міст через воду збудовано!";
            return true;
        }

        void Update()
        {
            var root = GameRoot.Instance;
            if (root == null || root.Clock == null || root.World == null || root.SettlementSystem == null) return;
            if (root.Clock.State.IsPaused) return;

            _scanTimer -= Time.deltaTime;
            if (_scanTimer > 0f) return;
            _scanTimer = 14f;

            // Stage 81: lightweight round-robin scan (1 settlement per 14s, max 4 residents + 3 neighbors) — zero frame stutter!
            if (_records.Count >= 12) return;
            var planet = root.World;
            var list = root.SettlementSystem.Settlements;
            if (list == null || list.Count == 0) return;
            float R = planet.Data.Radius;
            var s = list[_scanIndex81 % list.Count];
            _scanIndex81 = (_scanIndex81 + 1) % list.Count;
            if (s == null || s.Erased || s.Population < 10 || !TechTree.Has(s, TechId.Construction)) return;
            var rt = root.SettlementSystem.GetRuntime(s.Id);
            if (rt == null) return;

            Vector3 c = s.Center.normalized;
            int checkedRes = 0;
            int stepR = Mathf.Max(1, rt.Residents.Count / 4);
            for (int vi = 0; vi < rt.Residents.Count && checkedRes < 4; vi += stepR)
            {
                var v = rt.Residents[vi];
                if (v == null || !v.Alive || v.Destination.sqrMagnitude < 0.5f) continue;
                float dist = SphericalMath.ArcDistance(v.Position, v.Destination, R);
                if (dist >= 6f && dist <= 45f)
                {
                    checkedRes++;
                    if (CrossesRealWaterBarrier(planet, v.Position, v.Destination, out var sa, out var sb) && TryCommitBridge(planet, s, sa, sb, R))
                        return;
                }
            }

            int checkedNb = 0;
            for (int j = 0; j < list.Count && checkedNb < 3; j++)
            {
                var other = list[j];
                if (other == null || other == s || other.Erased || other.Population <= 0) continue;
                float dist = SphericalMath.ArcDistance(c, other.Center, R);
                if (dist < 16f || dist > 95f) continue;
                checkedNb++;
                if (CrossesRealWaterBarrier(planet, c, other.Center, out var sa, out var sb) && TryCommitBridge(planet, s, sa, sb, R))
                    return;
            }
        }

        bool CrossesRealWaterBarrier(Planet planet, Vector3 fromDir, Vector3 toDir, out Vector3 shoreA, out Vector3 shoreB)
        {
            shoreA = Vector3.zero; shoreB = Vector3.zero;
            float R = planet.Data.Radius;
            float total = SphericalMath.ArcDistance(fromDir, toDir, R);
            if (total < 4f) return false;
            int samples = Mathf.Clamp(Mathf.CeilToInt(total / 2.2f), 5, 22);
            bool sawWater = false;
            int waterCount = 0;
            for (int k = 0; k <= samples; k++)
            {
                Vector3 p = Vector3.Slerp(fromDir.normalized, toDir.normalized, k / (float)samples).normalized;
                // Stage 81: use IsWaterRaw (NOT IsWater) so wooden stilt platforms/piers are NEVER mistaken for dry shore!
                bool w = planet.Data.IsWaterRaw(p);
                if (!w && !sawWater) shoreA = p;
                else if (w && shoreA.sqrMagnitude > 0.5f) { sawWater = true; waterCount++; }
                else if (!w && sawWater) { shoreB = p; break; }
            }
            if (!sawWater || waterCount < 2 || shoreA.sqrMagnitude < 0.5f || shoreB.sqrMagnitude < 0.5f) return false;
            float span = SphericalMath.ArcDistance(shoreA, shoreB, R);
            if (span < 3.5f || span > 18f) return false;

            // Never build a bridge onto or overlapping an existing wooden stilt deck, pier, or ANY building/shipyard!
            Vector3 mid = (shoreA + shoreB).normalized;
            if (Walkways.Covers(shoreA, R) || Walkways.Covers(shoreB, R) || Walkways.Covers(mid, R)) return false;
            if (HitsAnyBuilding82(shoreA, shoreB, R, 3.2f)) return false;

            // Verify there is genuine raw dry land beyond BOTH shoreA and shoreB (not a tiny sandbar or harbor corner)
            Vector3 fwd = Vector3.ProjectOnPlane(shoreB - shoreA, shoreB).normalized;
            if (fwd.sqrMagnitude < 1e-4f) return false;
            int dryBeyondB = 0, dryBeyondA = 0;
            Vector3 backA = Vector3.ProjectOnPlane(shoreA - shoreB, shoreA).normalized;
            for (float d = 1.5f; d <= 5.0f; d += 1.5f)
            {
                Vector3 testB = (shoreB + fwd * (d / R)).normalized;
                if (!planet.Data.IsWaterRaw(testB) && !Walkways.Covers(testB, R)) dryBeyondB++;
                Vector3 testA = (shoreA + backA * (d / R)).normalized;
                if (!planet.Data.IsWaterRaw(testA) && !Walkways.Covers(testA, R)) dryBeyondA++;
            }
            if (dryBeyondB < 2 || dryBeyondA < 2) return false;

            // Stage 82 (report 092000): verify it's a real river/strait channel (BOTH flanks at ±6.5u perpendicular to midpoint are raw water,
            // never a random cove corner beside a shipyard!)
            Vector3 side = Vector3.Cross(mid, fwd).normalized;
            bool flankLeftWater = planet.Data.IsWaterRaw((mid + side * (6.5f / R)).normalized);
            bool flankRightWater = planet.Data.IsWaterRaw((mid - side * (6.5f / R)).normalized);
            return flankLeftWater && flankRightWater && span >= 4.2f;
        }

        /// <summary>Stage 82 (report 092000): true when any point along the bridge [a, b] intersects or crowds a building, shipyard, or plaza.</summary>
        static bool HitsAnyBuilding82(Vector3 a, Vector3 b, float R, float extraMargin)
        {
            var root = GameRoot.Instance;
            var sm = root != null ? root.SettlementSystem : null;
            if (sm == null || sm.Settlements == null) return false;
            var settlements = sm.Settlements;
            Vector3 aN = a.normalized, bN = b.normalized;
            const int samples = 8;
            for (int si = 0; si < settlements.Count; si++)
            {
                var s = settlements[si];
                if (s == null || s.Erased || s.Buildings == null) continue;
                if (SphericalMath.ArcDistance((aN + bN).normalized, s.Center, R) > s.Radius + 48f) continue;
                for (int bi = 0; bi < s.Buildings.Count; bi++)
                {
                    var bd = s.Buildings[bi];
                    if (bd == null || bd.Burned) continue;
                    float foot = VillageLife.Buildings.BuildingCatalog.Footprint(bd.Type);
                    // Shipyards have a long pier extending into the water — keep bridges well clear!
                    float clear = foot + extraMargin + (bd.Type == VillageLife.Buildings.BuildingType.Shipyard ? 4.5f : 0f);
                    for (int k = 0; k <= samples; k++)
                    {
                        Vector3 p = Vector3.Slerp(aN, bN, k / (float)samples).normalized;
                        if (SphericalMath.ArcDistance(p, bd.Position, R) < clear) return true;
                    }
                }
            }
            return false;
        }

        bool TryCommitBridge(Planet planet, SettlementData s, Vector3 shoreA, Vector3 shoreB, float R)
        {
            if (HasBridgeNear(shoreA, shoreB, R)) return false;
            int era = TechTree.EraOf(s);
            int tier = era >= 5 ? 2 : era >= 2 ? 1 : 0;
            AddAndSpawnBridge(planet, new BridgeRecord80 { StartDir = shoreA, EndDir = shoreB, EraTier = tier });
            Notifications.Post("«" + s.Name + "»: мешканці збудували міст, щоб перебиратися на інший берег!", (shoreA + shoreB).normalized);
            return true;
        }

        bool HasBridgeNear(Vector3 a, Vector3 b, float R)
        {
            Vector3 mid = (a + b).normalized;
            for (int i = 0; i < _records.Count; i++)
            {
                Vector3 em = (_records[i].StartDir + _records[i].EndDir).normalized;
                if (SphericalMath.ArcDistance(mid, em, R) < 22f) return true;
            }
            return false;
        }

        void AddAndSpawnBridge(Planet planet, BridgeRecord80 rec)
        {
            _records.Add(rec);
            float span = SphericalMath.ArcDistance(rec.StartDir, rec.EndDir, planet.Data.Radius);
            int segs = Mathf.Clamp(Mathf.CeilToInt(span / 1.2f), 4, 20);

            var mb = new MeshBuilder();
            int deckCol = rec.EraTier == 2 ? mb.Col(new Color(0.42f, 0.44f, 0.48f), 0.14f)
                        : rec.EraTier == 1 ? mb.Col(new Color(0.66f, 0.64f, 0.58f), 0.14f)
                        : mb.Col(new Color(0.54f, 0.36f, 0.18f), 0.12f);
            int railCol = rec.EraTier == 2 ? mb.Col(new Color(0.76f, 0.78f, 0.82f), 0.25f)
                        : rec.EraTier == 1 ? mb.Col(new Color(0.56f, 0.54f, 0.50f), 0.14f)
                        : mb.Col(new Color(0.42f, 0.26f, 0.12f), 0.12f);
            int pierCol = rec.EraTier == 0 ? railCol : mb.Col(new Color(0.48f, 0.48f, 0.50f), 0.16f);

            Vector3 midDir = (rec.StartDir + rec.EndDir).normalized;
            Vector3 origin = planet.Center + midDir * planet.Data.Radius;
            float halfW = rec.EraTier == 2 ? 0.92f : 0.72f;

            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs;
                float t1 = (i + 1) / (float)segs;
                float tm = (t0 + t1) * 0.5f;
                Vector3 d0 = Vector3.Slerp(rec.StartDir, rec.EndDir, t0).normalized;
                Vector3 d1 = Vector3.Slerp(rec.StartDir, rec.EndDir, t1).normalized;
                Vector3 dm = Vector3.Slerp(rec.StartDir, rec.EndDir, tm).normalized;

                float archH = Mathf.Sin(tm * Mathf.PI) * Mathf.Clamp(span * 0.08f, 0.45f, 1.35f) + 0.48f;
                Vector3 segVec = (d1 - d0) * planet.Data.Radius;
                float segLen = Mathf.Max(0.4f, segVec.magnitude) * 1.06f;
                Vector3 fwd = Vector3.ProjectOnPlane(segVec, dm).normalized;
                if (fwd.sqrMagnitude < 1e-5f) fwd = Vector3.Cross(dm, Vector3.up).normalized;

                Vector3 center = planet.Center + dm * (planet.Data.Radius + archH) - origin;
                Quaternion rot = Quaternion.LookRotation(fwd, dm);
                mb.SetTRS(center, rot, Vector3.one);

                // Bridge deck + left/right railings
                mb.Box(Vector3.zero, new Vector3(halfW * 2f, 0.16f, segLen), deckCol);
                mb.Box(new Vector3(-halfW + 0.06f, 0.34f, 0f), new Vector3(0.10f, 0.52f, segLen), railCol);
                mb.Box(new Vector3(halfW - 0.06f, 0.34f, 0f), new Vector3(0.10f, 0.52f, segLen), railCol);

                // Register each bridge span in Walkways so villagers walk over it and Possession walks on top of the deck!
                Walkways.AddPier(BridgeWalkwayOwner80, d0, d1, halfW + 0.35f, archH + 0.08f);

                // Deep support piers starting at -pierLen (baseCenter!) and ending cleanly right beneath the deck at y = 0!
                if (i == 1 || i == segs - 2 || (i > 0 && i % 3 == 0))
                {
                    float pierLen = archH + 5.5f;
                    mb.Cylinder(new Vector3(-halfW * 0.72f, -pierLen, 0f), 0.18f, 0.15f, pierLen, 7, pierCol);
                    mb.Cylinder(new Vector3(halfW * 0.72f, -pierLen, 0f), 0.18f, 0.15f, pierLen, 7, pierCol);
                }
            }
            mb.SetTRS(Vector3.zero, Quaternion.identity, Vector3.one);

            var am = mb.Build("Bridge80_" + _records.Count);
            var go = am.Spawn("Bridge80_" + _records.Count, transform, origin, Quaternion.identity, Vector3.one, false);
            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = am.Mesh;
            _views.Add(go);
            _meshes.Add(am.Mesh);
        }

        /// <summary>Stage 81: allows GodPower.Demolish to destroy a bridge cleanly (removes mesh, record, and walkway segments).</summary>
        public bool RemoveBridgeNear81(Vector3 dir, out string message)
        {
            message = null;
            var root = GameRoot.Instance;
            if (root == null || root.World == null || _records.Count == 0) return false;
            var planet = root.World;
            float R = planet.Data.Radius;
            Vector3 p = dir.normalized;

            int bestIdx = -1;
            float bestD = 4.2f;
            for (int i = 0; i < _records.Count; i++)
            {
                var r = _records[i];
                for (int k = 0; k <= 8; k++)
                {
                    Vector3 s = Vector3.Slerp(r.StartDir, r.EndDir, k / 8f).normalized;
                    float d = SphericalMath.ArcDistance(s, p, R);
                    if (d < bestD) { bestD = d; bestIdx = i; }
                }
            }
            if (bestIdx < 0) return false;

            var removed = _records[bestIdx];
            Vector3 midDir = (removed.StartDir + removed.EndDir).normalized;
            _records.RemoveAt(bestIdx);
            if (bestIdx < _views.Count)
            {
                if (_views[bestIdx] != null) Destroy(_views[bestIdx]);
                _views.RemoveAt(bestIdx);
            }
            if (bestIdx < _meshes.Count)
            {
                if (_meshes[bestIdx] != null) Destroy(_meshes[bestIdx]);
                _meshes.RemoveAt(bestIdx);
            }

            // Rebuild Walkways for remaining bridges cleanly
            Walkways.RemoveOwner(BridgeWalkwayOwner80);
            for (int i = 0; i < _records.Count; i++)
            {
                var rec = _records[i];
                float span = SphericalMath.ArcDistance(rec.StartDir, rec.EndDir, R);
                int segs = Mathf.Clamp(Mathf.CeilToInt(span / 1.2f), 4, 20);
                float halfW = rec.EraTier == 2 ? 0.92f : 0.72f;
                for (int j = 0; j < segs; j++)
                {
                    float t0 = j / (float)segs;
                    float t1 = (j + 1) / (float)segs;
                    float tm = (t0 + t1) * 0.5f;
                    Vector3 d0 = Vector3.Slerp(rec.StartDir, rec.EndDir, t0).normalized;
                    Vector3 d1 = Vector3.Slerp(rec.StartDir, rec.EndDir, t1).normalized;
                    float archH = Mathf.Sin(tm * Mathf.PI) * Mathf.Clamp(span * 0.08f, 0.45f, 1.35f) + 0.48f;
                    Walkways.AddPier(BridgeWalkwayOwner80, d0, d1, halfW + 0.35f, archH + 0.08f);
                }
            }

            Vector3 ground = planet.ApproxSurfacePoint(midDir);
            GestureFx.Dust(ground + midDir * 0.6f, midDir);
            VillageLife.Audio.AudioManager.PlayAt(VillageLife.Audio.AudioManager.Sfx.Stone, ground);
            message = Loc.T("Міст зруйновано.", "Bridge demolished.");
            return true;
        }
    }
}
