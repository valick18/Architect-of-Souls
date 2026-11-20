using System.Collections.Generic;
using UnityEngine;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>Pure terrain analysis around a settlement: shore access points and wild-animal dens.</summary>
    public static class SiteSurvey
    {
        /// <summary>Last land points before water along 24 rays from the centre (water access + fishing).</summary>
        public static List<Vector3> FindShorePoints(PlanetData p, Vector3 center, float maxDistance, int max)
        {
            var result = new List<Vector3>();
            SphericalMath.TangentBasis(center, out var t1, out var t2);
            for (int k = 0; k < 24 && result.Count < max; k++)
            {
                float a = k * Mathf.PI * 2f / 24f;
                Vector3 tangent = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
                Vector3 lastLand = center;
                bool hit = false;
                for (float d = 6f; d <= maxDistance; d += 3f)
                {
                    Vector3 q = SphericalMath.Rotate(center, tangent, d / p.Radius);
                    if (p.IsWater(q)) { hit = true; break; }
                    lastLand = q;
                }
                if (!hit || lastLand == center) continue;
                bool farEnough = true;
                foreach (var r in result) if (SphericalMath.ArcDistance(r, lastLand, p.Radius) < 12f) { farEnough = false; break; }
                if (farEnough) result.Add(lastLand);
            }
            return result;
        }

        public static List<DangerZone> PlaceDangers(PlanetData p, Vector3 center, System.Random rng, List<Vector3> avoid)
        {
            var zones = new List<DangerZone>();
            int count = 1 + rng.Next(2);
            for (int attempt = 0; attempt < 80 && zones.Count < count; attempt++)
            {
                Vector3 d = SphericalMath.RandomNearby(center, 110f / p.Radius, rng);
                float dist = SphericalMath.ArcDistance(d, center, p.Radius);
                if (dist < 55f || p.IsWater(d)) continue;
                bool ok = true;
                foreach (var a in avoid) if (SphericalMath.ArcDistance(a, d, p.Radius) < 20f) { ok = false; break; }
                foreach (var z in zones) if (SphericalMath.ArcDistance(z.Center, d, p.Radius) < 30f) { ok = false; break; }
                if (!ok) continue;
                zones.Add(new DangerZone { Name = "Вовче лігво", Center = d, Radius = 11f });
            }
            return zones;
        }
    }
}
