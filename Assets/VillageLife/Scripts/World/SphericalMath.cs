using UnityEngine;

namespace VillageLife.World
{
    /// <summary>
    /// Spherical coordinate helpers. Simulation positions are unit directions from the planet centre,
    /// so every point on the planet is addressed the same way (no seams, no flat map).
    /// Convention: lat in [-90, 90], lon in [-180, 180], +Y is the north pole.
    /// </summary>
    public static class SphericalMath
    {
        public static Vector3 FromLatLon(float latDeg, float lonDeg)
        {
            float lat = latDeg * Mathf.Deg2Rad, lon = lonDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
        }

        public static void ToLatLon(Vector3 dir, out float latDeg, out float lonDeg)
        {
            dir.Normalize();
            latDeg = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
            lonDeg = Mathf.Atan2(dir.z, dir.x) * Mathf.Rad2Deg;
        }

        public static float AngleRad(Vector3 a, Vector3 b) => Vector3.Angle(a, b) * Mathf.Deg2Rad;

        public static float ArcDistance(Vector3 a, Vector3 b, float radius) => AngleRad(a, b) * radius;

        public static void TangentBasis(Vector3 up, out Vector3 t1, out Vector3 t2)
        {
            Vector3 reference = Mathf.Abs(up.y) < 0.95f ? Vector3.up : Vector3.right;
            t1 = Vector3.Cross(up, reference).normalized;
            t2 = Vector3.Cross(up, t1).normalized;
        }

        /// <summary>Moves along a great circle from dir in a tangent direction by angleRad.</summary>
        public static Vector3 Rotate(Vector3 dir, Vector3 tangent, float angleRad)
            => (dir * Mathf.Cos(angleRad) + tangent.normalized * Mathf.Sin(angleRad)).normalized;

        public static Vector3 MoveTowards(Vector3 from, Vector3 to, float maxAngleRad)
        {
            Vector3 f = from.normalized;
            Vector3 t = to.normalized;
            float angle = AngleRad(f, t);
            if (maxAngleRad < 0f)
            {
                // Stage 64 fix: negative step moves AWAY from 'to' along the great circle!
                // (Previously Vector3.Slerp clamped negative t to 0, freezing fleeing animals in place!)
                Vector3 awayTan = ProjectTangent(f - t, f, Vector3.up);
                if (awayTan.sqrMagnitude < 1e-8f) { TangentBasis(f, out awayTan, out _); }
                return Rotate(f, awayTan, -maxAngleRad);
            }
            if (angle <= maxAngleRad || angle < 1e-6f) return t;
            return Vector3.Slerp(f, t, maxAngleRad / angle).normalized;
        }

        /// <summary>Uniform random direction inside a spherical cap around center.</summary>
        public static Vector3 RandomNearby(Vector3 center, float angularRadiusRad, System.Random rng)
        {
            TangentBasis(center, out var t1, out var t2);
            float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float r = Mathf.Sqrt((float)rng.NextDouble()) * angularRadiusRad;
            return Rotate(center, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r);
        }

        public static Vector3 RandomDirection(System.Random rng)
        {
            float z = (float)(rng.NextDouble() * 2.0 - 1.0);
            float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float r = Mathf.Sqrt(1f - z * z);
            return new Vector3(r * Mathf.Cos(a), z, r * Mathf.Sin(a));
        }

        public static Vector3 ProjectTangent(Vector3 v, Vector3 up, Vector3 fallback)
        {
            Vector3 p = Vector3.ProjectOnPlane(v, up);
            if (p.sqrMagnitude < 1e-8f)
            {
                p = Vector3.ProjectOnPlane(fallback, up);
                if (p.sqrMagnitude < 1e-8f) TangentBasis(up, out p, out _);
            }
            return p.normalized;
        }

        /// <summary>Local solar hour at a point given the hour at longitude 0.</summary>
        public static float LocalSolarHour(float utcHour, Vector3 dir)
        {
            ToLatLon(dir, out _, out float lon);
            float h = (utcHour + lon / 15f) % 24f;
            return h < 0f ? h + 24f : h;
        }
    }
}
