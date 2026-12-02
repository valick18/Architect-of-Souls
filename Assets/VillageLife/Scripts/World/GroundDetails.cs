using System;
using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.World
{
    /// <summary>
    /// Fix pack: the grass tufts, flowers, pebbles and reeds of a settlement are merged into one mesh for speed, so they
    /// could not be removed one by one and grass stuck out of fields, pens, the paving and the paths. This component
    /// remembers where every tuft is (its direction and its vertex range in the mesh) and can hide single tufts by
    /// collapsing their vertices, without rebuilding the mesh.
    /// Stage 29: the tufts also follow the ground. The merged mesh sits at the planet centre, so TerrainFollower (which
    /// moves whole objects) never moved it: after raising, lowering or levelling the land the grass, flowers and pebbles
    /// stayed at the old height and hung in the air (or sank). Now every rebuild of the terrain (Planet.TerrainChanged)
    /// moves the tufts inside the changed area onto the new ground and hides those that ended up under water.
    /// </summary>
    public sealed class GroundDetails : MonoBehaviour
    {
        public static readonly List<GroundDetails> All = new List<GroundDetails>();

        Mesh _mesh;
        Vector3[] _verts;
        Vector3[] _dirs;
        int[] _start, _end;
        bool[] _hidden;
        bool[] _clearedByBrush81;   // Stage 81: tracks tufts cleared by ClearNature so they regrow gradually over days 2..10
        int _clearedCount81;        // Stage 81: O(1) early-out when no tufts are pending regrowth!
        static double _lastRegrowMin81 = -9999d;
        Vector3[] _orig;   // Fix pack 3: the untouched vertices, so tufts can grow back
        float[] _height;   // Stage 29: distance from the planet centre of the ground each tuft stands on
        Planet _planet;

        public void Init(Mesh mesh, List<Vector3> dirs, List<int> start, List<int> end, List<float> heights = null)
        {
            _height = heights != null && heights.Count == dirs.Count ? heights.ToArray() : null;
            _mesh = mesh;
            _verts = mesh != null ? mesh.vertices : new Vector3[0];
            _dirs = dirs.ToArray();
            _start = start.ToArray();
            _end = end.ToArray();
            _hidden = new bool[_dirs.Length];
            _clearedByBrush81 = new bool[_dirs.Length];
            _orig = (Vector3[])_verts.Clone();
            Subscribe();
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        // Stage 29: subscribed for the whole life of the mesh, also while the village is hidden (far from the camera),
        // so a change made meanwhile is not missed
        void Subscribe()
        {
            if (_planet != null) return;
            _planet = Planet.Instance;
            if (_planet != null) _planet.TerrainChanged += HandleTerrainChanged;
        }

        void OnDestroy()
        {
            if (_planet != null) _planet.TerrainChanged -= HandleTerrainChanged;
            _planet = null;
        }

        /// <summary>Stage 29: after a terrain rebuild the tufts in the changed cap stand on the new ground again.</summary>
        void HandleTerrainChanged(Vector3 center, float radius)
        {
            if (_mesh == null || _dirs == null || _height == null || _planet == null || _planet.Data == null) return;
            float R = _planet.Data.Radius;
            bool all = float.IsInfinity(radius);
            float minDot = all ? -2f : Mathf.Cos(Mathf.Min(Mathf.PI, (radius + 2f) / R));
            Vector3 c = all ? Vector3.up : center.normalized;
            int moved = 0;
            for (int i = 0; i < _dirs.Length; i++)
            {
                Vector3 d = _dirs[i];
                if (!all && Vector3.Dot(d, c) < minDot) continue;
                _planet.TryGetGround(d, out var g, out _);
                float h = (g - _planet.Center).magnitude;
                if (_planet.Data.IsWater(d))
                {
                    if (!_hidden[i])   // drowned: no grass on the lake bed (collapsed like Hide does)
                    {
                        _hidden[i] = true;
                        int hs = _start[i], he = Mathf.Min(_end[i], _verts.Length);
                        for (int v = hs; v < he; v++) _verts[v] = _verts[hs];
                        moved++;
                    }
                    continue;
                }
                float delta = h - _height[i];
                if (Mathf.Abs(delta) < 0.005f) continue;
                _height[i] = h;
                Vector3 shift = transform.InverseTransformDirection(d) * delta;
                int s = _start[i], e = Mathf.Min(_end[i], Mathf.Min(_verts.Length, _orig.Length));
                for (int v = s; v < e; v++)
                {
                    _orig[v] += shift;
                    if (!_hidden[i]) _verts[v] += shift;
                }
                moved++;
            }
            if (moved > 0) { _mesh.vertices = _verts; _mesh.RecalculateBounds(); }
        }

        /// <summary>Hides every tuft whose direction passes the test; returns how many were hidden now.</summary>
        public int Hide(Func<Vector3, bool> test)
        {
            if (_mesh == null || _dirs == null) return 0;
            int n = 0;
            for (int i = 0; i < _dirs.Length; i++)
            {
                if (_hidden[i] || !test(_dirs[i])) continue;
                _hidden[i] = true;
                n++;
                int s = _start[i], e = Mathf.Min(_end[i], _verts.Length);
                if (s >= e) continue;
                Vector3 a = _verts[s];
                for (int v = s; v < e; v++) _verts[v] = a;   // degenerate triangles: nothing is drawn
            }
            if (n > 0) _mesh.vertices = _verts;
            return n;
        }

        /// <summary>Stage 81: hides tufts cleared by ClearNature and marks them for gradual regrowth over days 2..10.</summary>
        public int HideCleared81(Func<Vector3, bool> test)
        {
            if (_mesh == null || _dirs == null) return 0;
            int n = 0;
            for (int i = 0; i < _dirs.Length; i++)
            {
                if (!test(_dirs[i])) continue;
                if (_clearedByBrush81 != null && !_clearedByBrush81[i]) { _clearedByBrush81[i] = true; _clearedCount81++; }
                if (_hidden[i]) continue;
                _hidden[i] = true;
                n++;
                int s = _start[i], e = Mathf.Min(_end[i], _verts.Length);
                for (int v = s; v < e; v++) _verts[v] = Vector3.zero;
            }
            if (n > 0) _mesh.vertices = _verts;
            return n;
        }

        /// <summary>Fix pack 3: shows again every hidden tuft whose direction passes the test (paving taken up); returns how many.</summary>
        public int Show(Func<Vector3, bool> test)
        {
            if (_mesh == null || _dirs == null || _orig == null) return 0;
            var root81 = VillageLife.Core.GameRoot.Instance;
            double nowMin = root81 != null && root81.Clock != null && root81.Clock.State != null
                ? root81.Clock.State.TotalMinutes : 0d;
            int n = 0;
            for (int i = 0; i < _dirs.Length; i++)
            {
                if (!_hidden[i] || !test(_dirs[i])) continue;
                if (WildNature.Instance != null && WildNature.Instance.ShouldHideGrass81(_dirs[i], nowMin, i)) continue;
                _hidden[i] = false;
                if (_clearedByBrush81 != null && _clearedByBrush81[i]) { _clearedByBrush81[i] = false; _clearedCount81 = Mathf.Max(0, _clearedCount81 - 1); }
                n++;
                int s = _start[i], e = Mathf.Min(_end[i], Mathf.Min(_verts.Length, _orig.Length));
                for (int v = s; v < e; v++) _verts[v] = _orig[v];
            }
            if (n > 0) _mesh.vertices = _verts;
            return n;
        }

        /// <summary>Stage 81: smoothly sprouts grass &amp; flowers from 0% -> 100% height over days 2..10 (O(1) skip when idle, throttled to every 3 in-game hours).</summary>
        public static void TickGradualRegrow81(double nowMinutes)
        {
            if (Mathf.Abs((float)(nowMinutes - _lastRegrowMin81)) < 180f) return;
            _lastRegrowMin81 = nowMinutes;
            var wn = WildNature.Instance;
            if (wn == null) return;
            for (int gIdx = 0; gIdx < All.Count; gIdx++)
            {
                var g = All[gIdx];
                if (g == null || g._clearedCount81 <= 0 || g._mesh == null || g._dirs == null || g._clearedByBrush81 == null || g._orig == null) continue;
                bool dirty = false;
                for (int i = 0; i < g._dirs.Length; i++)
                {
                    if (!g._clearedByBrush81[i]) continue;
                    float grow = wn.GrassGrowth01_81(g._dirs[i], nowMinutes, i);
                    int s = g._start[i], e = Mathf.Min(g._end[i], Mathf.Min(g._verts.Length, g._orig.Length));
                    if (s >= e) continue;
                    if (grow <= 0.01f) continue;
                    if (grow >= 0.99f)
                    {
                        for (int v = s; v < e; v++) g._verts[v] = g._orig[v];
                        g._hidden[i] = false;
                        g._clearedByBrush81[i] = false;
                        g._clearedCount81 = Mathf.Max(0, g._clearedCount81 - 1);
                        dirty = true;
                    }
                    else
                    {
                        Vector3 anchor = g._orig[s];
                        for (int v = s; v < e; v++) g._verts[v] = Vector3.Lerp(anchor, g._orig[v], grow);
                        g._hidden[i] = false;
                        dirty = true;
                    }
                }
                if (dirty) g._mesh.vertices = g._verts;
            }
        }

        /// <summary>Hides the tufts of every settlement within radius (world units) of dir.</summary>
        public static void HideAround(Vector3 dir, float radius, float planetRadius)
        {
            if (planetRadius <= 0f) return;
            dir.Normalize();
            float minDot = Mathf.Cos(Mathf.Min(Mathf.PI, radius / planetRadius));
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var g = All[i];
                if (g == null) { All.RemoveAt(i); continue; }
                g.HideCleared81(d => Vector3.Dot(d, dir) >= minDot);
            }
        }
    }
}
