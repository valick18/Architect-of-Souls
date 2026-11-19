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
    /// </summary>
    public sealed class GroundDetails : MonoBehaviour
    {
        public static readonly List<GroundDetails> All = new List<GroundDetails>();

        Mesh _mesh;
        Vector3[] _verts;
        Vector3[] _dirs;
        int[] _start, _end;
        bool[] _hidden;
        Vector3[] _orig;   // Fix pack 3: the untouched vertices, so tufts can grow back

        public void Init(Mesh mesh, List<Vector3> dirs, List<int> start, List<int> end)
        {
            _mesh = mesh;
            _verts = mesh != null ? mesh.vertices : new Vector3[0];
            _dirs = dirs.ToArray();
            _start = start.ToArray();
            _end = end.ToArray();
            _hidden = new bool[_dirs.Length];
            _orig = (Vector3[])_verts.Clone();
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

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

        /// <summary>Fix pack 3: shows again every hidden tuft whose direction passes the test (paving taken up); returns how many.</summary>
        public int Show(Func<Vector3, bool> test)
        {
            if (_mesh == null || _dirs == null || _orig == null) return 0;
            int n = 0;
            for (int i = 0; i < _dirs.Length; i++)
            {
                if (!_hidden[i] || !test(_dirs[i])) continue;
                _hidden[i] = false;
                n++;
                int s = _start[i], e = Mathf.Min(_end[i], Mathf.Min(_verts.Length, _orig.Length));
                for (int v = s; v < e; v++) _verts[v] = _orig[v];
            }
            if (n > 0) _mesh.vertices = _verts;
            return n;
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
                g.Hide(d => Vector3.Dot(d, dir) >= minDot);
            }
        }
    }
}
