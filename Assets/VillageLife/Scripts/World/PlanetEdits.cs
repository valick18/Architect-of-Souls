using System;
using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.World
{
    /// <summary>
    /// One divine change of the planet (design doc 25.11 "Changing the planet"): a smooth bump added to the
    /// height, temperature or moisture field inside a spherical cap. Stage 29: once committed it is kept by the tiles
    /// of TerrainTileStore it reaches (and merged there with other edits of the same area); saved through the store.
    /// Falloff: Amount * (1 - (d/R)^2)^2, d = chord distance on the sea-level sphere (equals the arc distance
    /// for the small radii used by god powers).
    /// </summary>
    [Serializable]
    public sealed class TerrainEdit
    {
        public const int KindHeight = 0;
        public const int KindTemperature = 1;
        public const int KindMoisture = 2;
        /// <summary>Stage 17: pulls the ground towards a target height (Amount = target elevation, units).
        /// Flat plateau over the inner 55% of the radius, smooth shore / slope outside it.</summary>
        public const int KindFlatten = 3;
        /// <summary>Stage 21: still water above sea level (lakes in the hills, rivers): Amount = water surface height.</summary>
        public const int KindLake = 4;

        public int Kind;           // 0 height (units), 1 temperature (°C), 2 moisture (0..1), 3 flatten (target height)
        public Vector3 Center;     // unit direction on the planet
        public float Radius;       // world units
        public float Amount;       // value added at the centre
        /// <summary>Stage 28: flatten edits only — the share of the radius that is perfectly flat (0 = the old 55%); the
        /// rest is a smooth slope down to the natural ground. A wider slope (smaller share) for big height differences.</summary>
        public float Inner;

        // Cached evaluation data (not saved). Call Invalidate() after changing Center / Radius in place.
        [NonSerialized] bool _ready;
        [NonSerialized] float _forPlanetRadius;
        [NonSerialized] Vector3 _dir;
        [NonSerialized] float _minDot;      // dot(dir, centre) threshold: outside the cap -> weight 0
        [NonSerialized] float _invRadiusSq; // planetRadius^2 / radius^2

        public TerrainEdit() { }

        public TerrainEdit(int kind, Vector3 center, float radius, float amount)
        {
            Kind = kind;
            Center = center.sqrMagnitude > 1e-12f ? center.normalized : Vector3.up;
            Radius = radius;
            Amount = amount;
        }

        public TerrainEdit Clone() => new TerrainEdit(Kind, Center, Radius, Amount) { Inner = Inner };

        public void Invalidate() => _ready = false;

        /// <summary>Unit direction of the centre (normalised copy of Center).</summary>
        public Vector3 Direction(float planetRadius)
        {
            if (!_ready || _forPlanetRadius != planetRadius) Prepare(planetRadius);
            return _dir;
        }

        /// <summary>Smooth falloff weight in [0,1] for a UNIT direction; 0 outside the cap (cheap dot-product early-out).</summary>
        public float Weight(Vector3 unitDir, float planetRadius)
        {
            if (!_ready || _forPlanetRadius != planetRadius) Prepare(planetRadius);
            float dot = unitDir.x * _dir.x + unitDir.y * _dir.y + unitDir.z * _dir.z;
            if (dot <= _minDot) return 0f;
            float q = (2f - 2f * dot) * _invRadiusSq; // (chord / radius)^2
            if (q >= 1f) return 0f;
            float w = 1f - q;
            return w * w;
        }

        /// <summary>Stage 17: flat-topped weight for flatten edits: 1 inside 55% of the radius, smooth to 0 at the edge.</summary>
        public float PlateauWeight(Vector3 unitDir, float planetRadius)
        {
            float w = Weight(unitDir, planetRadius);
            if (w <= 0f) return 0f;
            float q = 1f - Mathf.Sqrt(w);           // (d / R)^2
            float t = Mathf.Sqrt(Mathf.Max(0f, q)); // d / R
            float inner = Inner > 0.05f && Inner < 0.97f ? Inner : 0.55f;   // Stage 28: an adjustable flat share
            float x = Mathf.Clamp01((1f - t) / (1f - inner));
            return x * x * (3f - 2f * x);
        }

        void Prepare(float planetRadius)
        {
            float rp = Mathf.Max(1e-3f, planetRadius);
            float r = Mathf.Max(0.01f, Radius);
            _dir = Center.sqrMagnitude > 1e-12f ? Center.normalized : Vector3.up;
            float rel = r / rp;
            // Chord distance d satisfies d^2 = (2 - 2 dot) * rp^2, so d < r  <=>  dot > 1 - (r/rp)^2 / 2.
            _minDot = Mathf.Max(-1.0001f, 1f - 0.5f * rel * rel);
            _invRadiusSq = 1f / (rel * rel);
            _forPlanetRadius = planetRadius;
            _ready = true;
        }
    }

    /// <summary>Helpers for evaluating and copying lists of terrain edits.</summary>
    public static class PlanetEdits
    {
        // Stage 29: the cap of 3000 edits (MaxEdits) is gone: committed edits live per area in TerrainTileStore, so the
        // cost of a terrain query no longer grows with the number of edits made on the planet.
        /// <summary>Total temperature change any point can receive from edits, °C.</summary>
        public const float MaxTemperatureShift = 30f;

        /// <summary>Summed weighted amount of all edits of one kind at a UNIT direction.</summary>
        public static float Sum(List<TerrainEdit> edits, int kind, Vector3 unitDir, float planetRadius)
        {
            if (edits == null) return 0f;
            float sum = 0f;
            for (int i = 0; i < edits.Count; i++)
            {
                var e = edits[i];
                if (e == null || e.Kind != kind || e.Amount == 0f) continue;
                float w = e.Weight(unitDir, planetRadius);
                if (w > 0f) sum += e.Amount * w;
            }
            return sum;
        }

        /// <summary>
        /// Stage 17: the edited height at a UNIT direction. Height bumps and flatten edits are applied in the order
        /// they were made, so a lake dug after raising the land stays a lake and land raised over a lake fills it.
        /// Returns false when no height edit touches the point (height unchanged).
        /// </summary>
        public static bool ApplyHeight(List<TerrainEdit> edits, Vector3 unitDir, float planetRadius, ref float height)
        {
            if (edits == null) return false;
            bool touched = false;
            for (int i = 0; i < edits.Count; i++)
            {
                var e = edits[i];
                if (e == null) continue;
                if (e.Kind == TerrainEdit.KindHeight)
                {
                    if (e.Amount == 0f) continue;
                    float w = e.Weight(unitDir, planetRadius);
                    if (w <= 0f) continue;
                    height += e.Amount * w;
                    touched = true;
                }
                else if (e.Kind == TerrainEdit.KindFlatten)
                {
                    float w = e.PlateauWeight(unitDir, planetRadius);
                    if (w <= 0f) continue;
                    height = Mathf.Lerp(height, e.Amount, w);
                    touched = true;
                }
            }
            return touched;
        }

        /// <summary>Stage 21: the highest lake / river water surface covering a UNIT direction (NegativeInfinity = none).</summary>
        public static float LakeLevel(List<TerrainEdit> edits, Vector3 unitDir, float planetRadius)
        {
            float level = float.NegativeInfinity;
            if (edits == null) return level;
            for (int i = 0; i < edits.Count; i++)
            {
                var e = edits[i];
                if (e == null || e.Kind != TerrainEdit.KindLake) continue;
                if (e.Amount > level && e.Weight(unitDir, planetRadius) > 0f) level = e.Amount;
            }
            return level;
        }

        public static bool HasKind(List<TerrainEdit> edits, int kind)
        {
            if (edits == null) return false;
            for (int i = 0; i < edits.Count; i++) if (edits[i] != null && edits[i].Kind == kind) return true;
            return false;
        }

        /// <summary>Deep copy (null-safe; drops null entries and entries with invalid numbers).</summary>
        public static List<TerrainEdit> Copy(List<TerrainEdit> edits)
        {
            var list = new List<TerrainEdit>();
            if (edits == null) return list;
            for (int i = 0; i < edits.Count; i++)
            {
                var e = edits[i];
                if (e == null || !IsValid(e)) continue;
                list.Add(e.Clone());
            }
            return list;
        }

        /// <summary>Stage 29: the same test for one edit (loading the store keeps the saved indices).</summary>
        public static bool IsValidEdit(TerrainEdit e) => e != null && IsValid(e);

        static bool IsValid(TerrainEdit e)
        {
            if (e.Kind < TerrainEdit.KindHeight || e.Kind > TerrainEdit.KindLake) return false;
            if (float.IsNaN(e.Radius) || float.IsInfinity(e.Radius) || e.Radius <= 0f) return false;
            if (float.IsNaN(e.Amount) || float.IsInfinity(e.Amount)) return false;
            var c = e.Center;
            if (float.IsNaN(c.x) || float.IsNaN(c.y) || float.IsNaN(c.z) || c.sqrMagnitude < 1e-12f) return false;
            return true;
        }
    }
}
