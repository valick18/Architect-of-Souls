using UnityEngine;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 28: shapes the REAL relief (TerrainEdit.KindFlatten edits: the planet mesh and its colliders are rebuilt,
    /// everything standing on the ground follows it). A plateau is perfectly flat inside its flat radius and falls off
    /// in a smooth S-curve (smoothstep) over the slope width down to the natural ground, so there are no walls, steps or
    /// holes. Used when a settlement is founded (its building ground is levelled), when a village grows, and by the
    /// god's tool «Розширити плато».
    /// </summary>
    public static class TerrainShaper
    {
        /// <summary>Median height and spread (highest minus lowest) of the ground in a disc (rings of samples).</summary>
        public static float MedianHeight(PlanetData data, Vector3 dir, float radius, out float spread, out float lowest, out float highest)
        {
            dir.Normalize();
            SphericalMath.TangentBasis(dir, out var t1, out var t2);
            var hs = new System.Collections.Generic.List<float>(64);
            lowest = float.MaxValue; highest = float.MinValue;
            for (int ring = 0; ring <= 4; ring++)
            {
                int steps = ring == 0 ? 1 : 6 + ring * 4;
                for (int k = 0; k < steps; k++)
                {
                    float a = k * Mathf.PI * 2f / steps + ring * 0.37f;
                    Vector3 d = SphericalMath.Rotate(dir, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), radius * ring / 4f / data.Radius);
                    if (data.IsWaterRaw(d)) continue;
                    float e = data.ElevationAt(d);
                    hs.Add(e);
                    lowest = Mathf.Min(lowest, e);
                    highest = Mathf.Max(highest, e);
                }
            }
            if (hs.Count == 0) { spread = 0f; lowest = highest = data.ElevationAt(dir); return lowest; }
            hs.Sort();
            spread = highest - lowest;
            return hs[hs.Count / 2];
        }

        /// <summary>Distance to the nearest water (ignoring decks) up to max (max when there is none).</summary>
        public static float WaterDistance(PlanetData data, Vector3 dir, float max)
        {
            dir.Normalize();
            SphericalMath.TangentBasis(dir, out var t1, out var t2);
            for (float r = 2f; r <= max; r += 2f)
                for (int k = 0; k < 20; k++)
                {
                    float a = k * Mathf.PI * 2f / 20f;
                    if (data.IsWaterRaw(SphericalMath.Rotate(dir, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / data.Radius))) return r;
                }
            return max;
        }

        /// <summary>A plateau edit: flat inside flatRadius, a smooth slope of slopeWidth around it, at the given height.</summary>
        public static TerrainEdit Plateau(Vector3 dir, float flatRadius, float slopeWidth, float height)
        {
            float total = Mathf.Max(1f, flatRadius + Mathf.Max(1f, slopeWidth));
            return new TerrainEdit(TerrainEdit.KindFlatten, dir, total, height) { Inner = Mathf.Clamp(flatRadius / total, 0.06f, 0.96f) };
        }

        /// <summary>The height the ground at 'at' would have with the edit added (edits are applied in order).</summary>
        public static float HeightWith(PlanetData data, TerrainEdit e, Vector3 at)
        {
            float now = data.ElevationAt(at);
            float w = e.PlateauWeight(at.normalized, data.Radius);
            return w > 0f ? Mathf.Lerp(now, e.Amount, w) : now;
        }

        /// <summary>Adds the edit, rebuilds the touched chunks and puts everything standing there back on the ground.</summary>
        public static void Apply(Planet planet, TerrainEdit e)
        {
            var data = planet.Data;
            if (data.Edits == null) data.Edits = new System.Collections.Generic.List<TerrainEdit>();
            data.Edits.Add(e);
            Vector3 dir = e.Center.normalized;
            TerrainFollower.Capture(planet, dir, e.Radius);
            PlanetBuilder.RebuildRegions(planet, dir, e.Radius);
            TerrainFollower.Apply(planet);
        }

        /// <summary>
        /// Stage 29: several edits already added to PlanetData.Edits (one drag of the brush in one frame): the touched
        /// chunks are rebuilt ONCE for all of them instead of once per imprint.
        /// </summary>
        public static void ApplyMany(Planet planet, System.Collections.Generic.List<TerrainEdit> edits)
        {
            if (planet == null || edits == null || edits.Count == 0) return;
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < edits.Count; i++) sum += edits[i].Center.normalized;
            Vector3 c = sum.sqrMagnitude > 1e-8f ? sum.normalized : edits[0].Center.normalized;
            float reach = 0f;
            for (int i = 0; i < edits.Count; i++)
                reach = Mathf.Max(reach, SphericalMath.ArcDistance(c, edits[i].Center.normalized, planet.Data.Radius) + edits[i].Radius);
            TerrainFollower.Capture(planet, c, reach);
            PlanetBuilder.RebuildRegions(planet, c, reach);
            TerrainFollower.Apply(planet);
        }
    }
}
