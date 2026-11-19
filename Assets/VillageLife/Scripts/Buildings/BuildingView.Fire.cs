using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Graphics;

namespace VillageLife.Buildings
{
    /// <summary>
    /// Stage 12: while a building burns its model chars (colours darken toward charcoal, glowing at the end) and
    /// sags; after the fire only a charred frame stands (blackened posts, fallen beams, ash with dying embers).
    /// The villagers clear the frame (it shrinks with the first 30% of the rebuild work) and build the house anew.
    /// </summary>
    public sealed partial class BuildingView
    {
        static readonly Color Charcoal = new Color(0.09f, 0.08f, 0.07f);
        static readonly Dictionary<string, AssetMesh> FrameCache = new Dictionary<string, AssetMesh>();

        GameObject _frame;
        float _charShown = -1f;
        Renderer[] _modelRenderers;
        Material[][] _originalMats;

        /// <summary>Returns true when the burnt state took over the visual this refresh.</summary>
        bool RefreshFire()
        {
            if (Data.Burned)
            {
                if (_frame == null)
                {
                    FoundationOf(Data.Type, 1, out float hx, out float hz, out bool round, out _);
                    _frame = BurnedFrame(Data.Type, hx, hz, round).Spawn("BurntFrame", transform);
                }
                if (_model != null) { Destroy(_model); _model = null; }
                _shownLevel = -2;   // a fresh model is spawned after the ruins are cleared
                _charShown = -1f;
                _modelRenderers = null;
                if (_site != null) _site.SetActive(Data.Progress01 > 0.02f);
                float clear = Mathf.Clamp01(Data.Progress01 / 0.3f);
                _frame.transform.localScale = Vector3.Lerp(_frame.transform.localScale, new Vector3(1f, Mathf.Lerp(1f, 0.12f, clear), 1f), 0.5f);
                return true;
            }
            if (_frame != null) { Destroy(_frame); _frame = null; }
            if (_model == null) return false;
            double now = GameRoot.Instance != null && GameRoot.Instance.Clock != null ? GameRoot.Instance.Clock.State.TotalMinutes : 0.0;
            float p = WrathState.FireProgress(Data.Id, now);
            float charK = p < 0f ? 0f : Mathf.Clamp01(p * 1.25f);
            if (Mathf.Abs(charK - _charShown) >= 0.08f || (charK == 0f && _charShown > 0f)) ApplyChar(charK);
            if (p >= 0f)
            {
                // the roof sags in the last third of the fire
                float sag = Mathf.Lerp(1f, 0.62f, Mathf.Clamp01((p - 0.6f) / 0.4f));
                _model.transform.localScale = Vector3.Lerp(_model.transform.localScale, new Vector3(1f, sag, 1f), 0.5f);
                return true;
            }
            return false;
        }

        void ApplyChar(float k)
        {
            _charShown = k;
            if (_modelRenderers == null || _modelRenderers.Length == 0 || _modelRenderers[0] == null)
            {
                _modelRenderers = _model.GetComponentsInChildren<Renderer>(true);
                _originalMats = new Material[_modelRenderers.Length][];
                for (int i = 0; i < _modelRenderers.Length; i++) _originalMats[i] = _modelRenderers[i].sharedMaterials;
            }
            for (int i = 0; i < _modelRenderers.Length; i++)
            {
                var r = _modelRenderers[i];
                if (r == null) continue;
                var orig = _originalMats[i];
                if (k <= 0f) { r.sharedMaterials = orig; continue; }
                var mats = new Material[orig.Length];
                for (int m = 0; m < orig.Length; m++)
                {
                    Color c = orig[m] != null && orig[m].HasProperty("_BaseColor") ? orig[m].GetColor("_BaseColor") : Color.gray;
                    Color q = Color.Lerp(c, Charcoal, k * 0.92f);
                    // step the colour so the material cache stays small
                    q = new Color(Mathf.Round(q.r * 32f) / 32f, Mathf.Round(q.g * 32f) / 32f, Mathf.Round(q.b * 32f) / 32f);
                    mats[m] = MaterialFactory.GetLit(q, 0.05f, k > 0.6f ? (k - 0.6f) * 0.6f : 0f);
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Charred posts and beams on the foundation, fallen planks, an ash heap with embers.</summary>
        static AssetMesh BurnedFrame(BuildingType type, float hx, float hz, bool round)
        {
            string key = type + "_" + hx.ToString("0.0") + "_" + hz.ToString("0.0") + round;
            if (FrameCache.TryGetValue(key, out var cached) && cached != null && cached.Mesh != null) return cached;
            var b = new MeshBuilder { TwoSided = true };
            int coal = b.Col(new Color(0.10f, 0.09f, 0.08f), 0.05f);
            int burnt = b.Col(new Color(0.22f, 0.16f, 0.11f), 0.05f);
            int ash = b.Col(new Color(0.42f, 0.40f, 0.38f), 0.02f);
            int ember = b.Col(new Color(1f, 0.35f, 0.08f), 0.1f, 2.5f);
            bool low = type == BuildingType.Farm || type == BuildingType.Pen || type == BuildingType.Well;
            float h = type == BuildingType.Watchtower ? 4.5f : low ? 0.7f : 2.2f;
            var corners = new List<Vector3>();
            if (round)
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI * 0.25f; corners.Add(new Vector3(Mathf.Cos(a) * hx * 0.9f, 0f, Mathf.Sin(a) * hx * 0.9f)); }
            else
            {
                corners.Add(new Vector3(-hx * 0.9f, 0f, -hz * 0.9f)); corners.Add(new Vector3(hx * 0.9f, 0f, -hz * 0.9f));
                corners.Add(new Vector3(hx * 0.9f, 0f, hz * 0.9f)); corners.Add(new Vector3(-hx * 0.9f, 0f, hz * 0.9f));
                corners.Add(new Vector3(0f, 0f, -hz * 0.9f)); corners.Add(new Vector3(0f, 0f, hz * 0.9f));
            }
            var rng = new System.Random(key.GetHashCode());
            for (int i = 0; i < corners.Count; i++)
            {
                float ph = h * (0.45f + 0.55f * (float)rng.NextDouble());   // broken off at different heights
                Vector3 c = corners[i];
                Vector3 top = c + new Vector3(((float)rng.NextDouble() - 0.5f) * 0.25f, ph, ((float)rng.NextDouble() - 0.5f) * 0.25f);
                b.Beam(c - Vector3.up * 0.1f, top, 0.11f, 5, i % 2 == 0 ? coal : burnt);
            }
            // a couple of beams still spanning, one fallen across
            if (corners.Count >= 4 && !low)
            {
                b.Beam(corners[0] + Vector3.up * h * 0.55f, corners[1] + Vector3.up * h * 0.5f, 0.09f, 5, coal);
                b.Beam(corners[2] + Vector3.up * h * 0.45f, corners[3] + Vector3.up * h * 0.3f, 0.09f, 5, burnt);
                b.Beam(corners[1] + Vector3.up * h * 0.7f, new Vector3(-hx * 0.3f, 0.1f, hz * 0.2f), 0.08f, 5, coal);
                b.Beam(new Vector3(-hx * 0.8f, 0.08f, -hz * 0.3f), new Vector3(hx * 0.5f, 0.35f, hz * 0.6f), 0.08f, 5, burnt);
            }
            // fallen planks and the ash heap with embers
            for (int i = 0; i < 7; i++)
            {
                float x = ((float)rng.NextDouble() - 0.5f) * hx * 1.4f, z = ((float)rng.NextDouble() - 0.5f) * hz * 1.4f;
                b.SetTRS(new Vector3(x, 0.06f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, (float)rng.NextDouble() * 12f), Vector3.one);
                b.Box(Vector3.zero, new Vector3(0.9f, 0.07f, 0.22f), i % 2 == 0 ? coal : burnt);
            }
            b.ResetTransform();
            b.Box(new Vector3(0f, 0.04f, 0f), new Vector3(hx * 1.6f, 0.08f, hz * 1.6f), ash);
            for (int i = 0; i < 6; i++)
            {
                float x = ((float)rng.NextDouble() - 0.5f) * hx, z = ((float)rng.NextDouble() - 0.5f) * hz;
                b.Box(new Vector3(x, 0.1f, z), new Vector3(0.12f, 0.06f, 0.12f), ember);
            }
            var mesh = b.Build("BurntFrame");
            FrameCache[key] = mesh;
            return mesh;
        }
    }
}
