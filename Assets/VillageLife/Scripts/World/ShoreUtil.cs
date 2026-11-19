using UnityEngine;

namespace VillageLife.World
{
    /// <summary>Stage 12: shore helpers for fishing spots and anglers (where exactly the water starts).</summary>
    public static class ShoreUtil
    {
        /// <summary>Tangent direction from dir to the closest water within maxDist (false when there is none).</summary>
        public static bool NearestWater(PlanetData pd, Vector3 dir, float maxDist, out Vector3 tangent, out float distance)
        {
            tangent = Vector3.zero;
            distance = 0f;
            dir.Normalize();
            if (pd.IsWater(dir)) { distance = 0f; return false; }
            float R = pd.Radius;
            SphericalMath.TangentBasis(dir, out var t1, out var t2);
            for (float r = 0.5f; r <= maxDist; r += 0.5f)
            {
                Vector3 sum = Vector3.zero;
                int hits = 0;
                for (int k = 0; k < 24; k++)
                {
                    float a = k * Mathf.PI * 2f / 24f;
                    Vector3 t = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
                    if (pd.IsWater(SphericalMath.Rotate(dir, t, r / R))) { sum += t; hits++; }
                }
                if (hits > 0)
                {
                    tangent = sum.sqrMagnitude > 1e-6f ? sum.normalized : t1;
                    distance = r;
                    return true;
                }
            }
            return false;
        }

        /// <summary>A land point standing back from the water edge, close to the shore point (for docks and anglers).</summary>
        public static Vector3 SnapToShore(PlanetData pd, Vector3 dir, float search, float setback)
        {
            dir.Normalize();
            float R = pd.Radius;
            if (pd.IsWater(dir))
            {
                // walk back onto land
                for (float r = 0.5f; r <= search * 2f; r += 0.5f)
                {
                    SphericalMath.TangentBasis(dir, out var a1, out var a2);
                    for (int k = 0; k < 16; k++)
                    {
                        float a = k * Mathf.PI / 8f;
                        Vector3 q = SphericalMath.Rotate(dir, a1 * Mathf.Cos(a) + a2 * Mathf.Sin(a), r / R);
                        if (!pd.IsWater(q)) return SnapToShore(pd, q, search, setback);
                    }
                }
                return dir;
            }
            if (!NearestWater(pd, dir, search, out var t, out _)) return dir;
            // fine walk toward the water, keep the last land point
            Vector3 last = dir;
            for (float d = 0.2f; d <= search + 1f; d += 0.2f)
            {
                Vector3 q = SphericalMath.Rotate(dir, t, d / R);
                if (pd.IsWater(q)) break;
                last = q;
            }
            Vector3 back = SphericalMath.Rotate(last, -SphericalMath.ProjectTangent(t, last, t), setback / R);
            return pd.IsWater(back) ? last : back;
        }

        /// <summary>Stage 25: a drinking spot. On a SEA shore the spring is a fresh-water pool set back on land (never in the sea); lake / river shores keep the edge.</summary>
        public static Vector3 SpringSpot(PlanetData pd, Vector3 dir, float setback)
        {
            dir.Normalize();
            float R = pd.Radius;
            if (pd.IsWater(dir)) dir = SnapToShore(pd, dir, 8f, setback);
            if (pd.IsWater(dir)) return dir;
            if (!NearestWater(pd, dir, setback + 3f, out var t, out float dist)) return dir;
            Vector3 wp = SphericalMath.Rotate(dir, t, (dist + 0.5f) / R);
            if (pd.WaterLevelAt(wp) > 0.001f) return dir;          // lake / river: a drinking spot at the edge
            if (dist >= setback) return dir;                         // already set back (reloaded save)
            Vector3 back = SphericalMath.Rotate(dir, -t, (setback - dist) / R);
            if (pd.IsWater(back)) return dir;
            if (NearestWater(pd, back, setback - 1.5f, out _, out _)) return dir;
            return back;
        }

        /// <summary>A point on the water surface (sea level) ahead of a position.</summary>
        public static Vector3 WaterPoint(Vector3 planetCenter, PlanetData pd, Vector3 dir, Vector3 tangent, float ahead)
        {
            Vector3 q = SphericalMath.Rotate(dir.normalized, tangent, ahead / pd.Radius).normalized;
            return planetCenter + q * pd.Radius;
        }
    }
}
