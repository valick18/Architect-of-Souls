using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 38 (owner: «коли віддалена камера на планету, щоб відображались поселення та дерева і каміння, навіть якщо
    /// немає поблизу людей чи інших рас»).
    ///
    /// The real cause: Update() switched the WHOLE root of a settlement off (root.SetActive(false)) as soon as the camera
    /// was farther than FullDetailDistance (450 units). That root holds the houses, the campfire, the walkways AND the
    /// village nature made by WorldDecorator (trees, rocks, bushes, berries, the resource nodes within 3 x radius).
    /// WildNature leaves exactly that area out (the village has its own nature), so from the region view and from orbit
    /// every village became a bare hole: no houses, no trees, no rocks. Only when the camera came near (where the people
    /// are) did the root turn on again.
    ///
    /// Now: the simulation detail is unchanged (the root still goes off beyond 450 units, so far villages cost no
    /// Update calls), but a FAR VIEW of the root is drawn instead: a snapshot of its visible meshes (people, animals and
    /// corpses left out, transparent fire / glow left out, tiny props left out), drawn with GPU instancing, no shadows,
    /// no GameObjects. The snapshot is taken at the moment the root goes off and refreshed every few seconds (new houses
    /// built by the far simulation, felled trees). Like the wild nature, far objects grow with distance (same curve as
    /// WildNature: x1 to 380 units, x3 at 700, up to x9 from high orbit; houses grow half as much), each around its own
    /// base, so a village reads as a village and its forest as a forest from any height.
    /// </summary>
    public sealed partial class SettlementManager
    {
        sealed class FarPart38
        {
            public Mesh Mesh;
            public Material Mat;
            public int Sub, Layer;
            public Matrix4x4 Unit, Local;
            public float Strength;   // 0: never enlarged (combined meshes whose pivot is not at their base)
        }

        struct FarKey38 : IEquatable<FarKey38>
        {
            public Mesh Mesh;
            public Material Mat;
            public int Sub, Layer;
            public bool Equals(FarKey38 o) => ReferenceEquals(Mesh, o.Mesh) && ReferenceEquals(Mat, o.Mat) && Sub == o.Sub && Layer == o.Layer;
            public override bool Equals(object obj) => obj is FarKey38 k && Equals(k);
            public override int GetHashCode()
            {
                unchecked
                {
                    int h = Mesh != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Mesh) : 0;
                    h = h * 397 ^ (Mat != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Mat) : 0);
                    return (h * 31 + Sub) * 31 + Layer;
                }
            }
        }

        sealed class FarSnap38
        {
            public GameObject Root;
            public readonly List<FarPart38> Parts = new List<FarPart38>();
            public readonly Dictionary<FarKey38, List<Matrix4x4>> Batches = new Dictionary<FarKey38, List<Matrix4x4>>();
            public Bounds Bounds;
            public bool HasBounds;
            public float MaxSize, Boost = -1f, NextRefresh;
        }

        const float FarRefreshSeconds38 = 35f;   // Stage 68: was 5f (caused 300ms stutter every ~1s across 8 far settlements!)
        const float FarMinSize38 = 1.25f;        // Stage 68: skip tiny crop stalks, store props, logs, and small stones beyond 340 units
        const float HouseBoost38 = 0.5f, NatureBoost38 = 0.85f;

        readonly Dictionary<int, FarSnap38> _farSnaps38 = new Dictionary<int, FarSnap38>();
        readonly List<MeshRenderer> _farRenderers38 = new List<MeshRenderer>();
        readonly List<int> _farGone38 = new List<int>();
        readonly Plane[] _farPlanes38 = new Plane[6];
        readonly Matrix4x4[] _farBuffer38 = new Matrix4x4[1023];
        int _farFrame38;

        /// <summary>For the bug report: settlements drawn by their far view last frame and their parts.</summary>
        public int FarSettlementsDrawn38 { get; private set; }
        public int FarPartsDrawn38 { get; private set; }

        /// <summary>True 1x scale at every distance so settlements and trees never enlarge when zooming out.</summary>
        static float FarBoost38(float dist) => 1f;

        /// <summary>Takes the far view of a settlement root (works on an inactive root too).</summary>
        void FarSnapshot38(SettlementData s, GameObject root)
        {
            if (s == null || root == null) return;
            if (!_farSnaps38.TryGetValue(s.Id, out var snap) || snap == null) { snap = new FarSnap38(); _farSnaps38[s.Id] = snap; }
            snap.Root = root;
            snap.Parts.Clear();
            snap.Batches.Clear();
            snap.HasBounds = false;
            snap.MaxSize = 0f;
            snap.Boost = -1f;
            snap.NextRefresh = Time.unscaledTime + FarRefreshSeconds38 + (s.Id % 7) * 0.37f;   // staggered

            var rootT = root.transform;
            _natureRoots.TryGetValue(s.Id, out var nature);
            _farRenderers38.Clear();
            root.GetComponentsInChildren(true, _farRenderers38);
            for (int i = 0; i < _farRenderers38.Count; i++)
            {
                var r = _farRenderers38[i];
                if (r == null || !r.enabled) continue;
                var t = r.transform;
                if (!t.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                var mesh = mf.sharedMesh;
                Vector3 size = Vector3.Scale(mesh.bounds.size, t.lossyScale);
                float maxSize = Mathf.Max(Mathf.Abs(size.x), Mathf.Max(Mathf.Abs(size.y), Mathf.Abs(size.z)));
                if (maxSize < FarMinSize38) continue;
                Vector3 centre = t.TransformPoint(mesh.bounds.center);

                // Stage 68: skip tiny villager meshes in far snapshots (invisible at 250m+, cuts GetComponentsInChildren cost by >60%!)
                if (t.GetComponentInParent<VillagerView>() != null) continue;
                // would it be visible with the root on? which object is it part of (a house, a tree, a lamp)?
                bool ok = true, underNature = false;
                Transform unit = null;
                for (var a = t; a != null && a != rootT; a = a.parent)
                {
                    if (!a.gameObject.activeSelf) { ok = false; break; }
                    if (a.TryGetComponent<VillagerView>(out _) || a.TryGetComponent<CorpseView>(out _) ||
                        a.TryGetComponent<VillageLife.Animals.AnimalView>(out _) ||
                        a.TryGetComponent<VillageLife.Graphics.FieldView>(out _) ||
                        a.TryGetComponent<VillageLife.Graphics.StoreGoodsView>(out _) ||
                        a.TryGetComponent<VillageLife.Buildings.WoodYardFill51>(out _) ||
                        a.TryGetComponent<VillageLife.Buildings.StockpileView>(out _)) { ok = false; break; }   // people & tiny interior/crop props excluded from far view
                    if (nature != null && a == nature) underNature = true;
                    // the highest ancestor standing at the object itself is its base (containers sit at the planet centre)
                    if (a != nature && (a.position - centre).sqrMagnitude < 14f * 14f) unit = a;
                }
                if (!ok) continue;

                Matrix4x4 world = t.localToWorldMatrix;
                Matrix4x4 unitM = unit != null ? unit.localToWorldMatrix : Matrix4x4.identity;
                Matrix4x4 local = unit != null ? unit.worldToLocalMatrix * world : world;
                float strength = unit == null ? 0f : underNature ? NatureBoost38 : HouseBoost38;

                var mats = r.sharedMaterials;
                int subs = Mathf.Min(mesh.subMeshCount, mats.Length);
                bool added = false;
                for (int sub = 0; sub < subs; sub++)
                {
                    var m = mats[sub];
                    if (m == null || m.renderQueue >= 2900) continue;   // fire, glow, water: transparent, not for the far view
                    snap.Parts.Add(new FarPart38 { Mesh = mesh, Mat = m, Sub = sub, Layer = r.gameObject.layer, Unit = unitM, Local = local, Strength = strength });
                    added = true;
                }
                if (!added) continue;
                if (!snap.HasBounds) { snap.Bounds = new Bounds(centre, Vector3.one); snap.HasBounds = true; }
                else snap.Bounds.Encapsulate(centre);
                snap.MaxSize = Mathf.Max(snap.MaxSize, maxSize);
            }
            _farRenderers38.Clear();
        }

        void RebuildFarBatches38(FarSnap38 snap, float boost)
        {
            foreach (var l in snap.Batches.Values) l.Clear();
            for (int i = 0; i < snap.Parts.Count; i++)
            {
                var p = snap.Parts[i];
                float k = 1f + (boost - 1f) * p.Strength;
                Matrix4x4 m = k > 1.001f ? p.Unit * Matrix4x4.Scale(new Vector3(k, k * 1.05f, k)) * p.Local : p.Unit * p.Local;
                var key = new FarKey38 { Mesh = p.Mesh, Mat = p.Mat, Sub = p.Sub, Layer = p.Layer };
                if (!snap.Batches.TryGetValue(key, out var list)) { list = new List<Matrix4x4>(16); snap.Batches[key] = list; }
                list.Add(m);
            }
            snap.Boost = boost;
        }

        /// <summary>Draws every settlement whose root is off (too far for the full detail). Called from Update.</summary>
        void DrawFarSettlements38(Vector3 camPos)
        {
            FarSettlementsDrawn38 = 0;
            FarPartsDrawn38 = 0;
            var cam = _camera != null ? _camera.Cam : null;
            if (cam == null || _planet == null || _planet.Data == null) return;
            _farFrame38++;
            GeometryUtility.CalculateFrustumPlanes(cam, _farPlanes38);
            bool instancing = SystemInfo.supportsInstancing;
            int refreshed = 0;
            for (int i = 0; i < _settlements.Count; i++)
            {
                var s = _settlements[i];
                if (s == null) continue;
                if (!_roots.TryGetValue(s.Id, out var root) || root == null || root.activeSelf) continue;
                Vector3 toCam = camPos - s.SurfacePoint;
                // Stage 68: skip back-of-planet settlements BEFORE ever running FarSnapshot38!
                if (Vector3.Dot(toCam, s.Center.normalized) < -(s.Radius * 3f + 40f)) continue;
                _farSnaps38.TryGetValue(s.Id, out var snap);
                bool paused = _clock != null && _clock.State.IsPaused;
                if (snap == null || snap.Root != root) FarSnapshot38(s, root);   // first sight, or another world after a load
                else if (!paused && refreshed == 0 && Time.unscaledTime >= snap.NextRefresh) { FarSnapshot38(s, root); refreshed++; }
                snap = _farSnaps38[s.Id];
                if (!snap.HasBounds || snap.Parts.Count == 0) continue;

                float extent = (snap.Bounds.extents.magnitude + snap.MaxSize * 9f);
                if (Vector3.Dot(toCam, s.Center.normalized) < -extent) continue;   // beyond the horizon
                float boost = FarBoost38(toCam.magnitude);
                var b = snap.Bounds;
                b.Expand(snap.MaxSize * boost * 2.2f);
                if (!GeometryUtility.TestPlanesAABB(_farPlanes38, b)) continue;
                if (snap.Boost < 0f || Mathf.Abs(boost - snap.Boost) > 0.02f * boost) RebuildFarBatches38(snap, boost);

                foreach (var kv in snap.Batches)
                {
                    var list = kv.Value;
                    if (list.Count == 0) continue;
                    var key = kv.Key;
                    if (key.Mesh == null || key.Mat == null) continue;
                    if (instancing && key.Mat.enableInstancing)
                    {
                        for (int start = 0; start < list.Count; start += _farBuffer38.Length)
                        {
                            int n = Mathf.Min(_farBuffer38.Length, list.Count - start);
                            list.CopyTo(start, _farBuffer38, 0, n);
                            UnityEngine.Graphics.DrawMeshInstanced(key.Mesh, key.Sub, key.Mat, _farBuffer38, n, null, ShadowCastingMode.Off, true, key.Layer);
                        }
                    }
                    else
                    {
                        for (int k = 0; k < list.Count; k++)
                            UnityEngine.Graphics.DrawMesh(key.Mesh, list[k], key.Mat, key.Layer, null, key.Sub, null, ShadowCastingMode.Off, true);
                    }
                    FarPartsDrawn38 += list.Count;
                }
                FarSettlementsDrawn38++;
            }

            // snapshots of settlements that are gone (erased, another world loaded) are dropped
            if (_farFrame38 % 300 == 0 && _farSnaps38.Count > 0)
            {
                _farGone38.Clear();
                foreach (var kv in _farSnaps38)
                    if (!_roots.TryGetValue(kv.Key, out var r) || r == null || kv.Value == null || kv.Value.Root != r) _farGone38.Add(kv.Key);
                for (int i = 0; i < _farGone38.Count; i++) _farSnaps38.Remove(_farGone38[i]);
            }
        }
    }
}
