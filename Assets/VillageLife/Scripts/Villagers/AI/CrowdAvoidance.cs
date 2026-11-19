using UnityEngine;

namespace VillageLife.Villagers.AI
{
    /// <summary>
    /// Stage 12: collisions for every villager, not only the possessed body. VillagerBrain.Move asks the resolver
    /// (installed by SettlementManager) to push a step out of buildings, standing trees, the campfire and other
    /// people; the step slides around the obstacle toward the destination instead of passing through it.
    /// </summary>
    public static class CrowdAvoidance
    {
        /// <summary>(villager, from, next) -> corrected next. Null: no collisions.</summary>
        public static System.Func<VillagerData, Vector3, Vector3, Vector3> Resolver;

        /// <summary>
        /// Keeps p at least min (world units) from center. Heading straight into the obstacle turns the push
        /// sideways (toward the destination's side), so the walker goes around. Chord distances (small scales).
        /// </summary>
        /// <summary>
        /// Stage 24: keeps p out of a square (a field with its fence) of half size 'half' whose one side faces axisPoint:
        /// the step is pushed back across the nearest side the walker came from, so it slides along the fence.
        /// </summary>
        public static Vector3 OutOfSquare(Vector3 p, Vector3 from, Vector3 center, Vector3 axisPoint, float half, float R)
        {
            Vector3 up = center.normalized;
            Vector3 fwd = World.SphericalMath.ProjectTangent(axisPoint - up, up, Vector3.forward);
            Vector3 right = Vector3.Cross(up, fwd);
            Vector3 rel = Vector3.ProjectOnPlane(p.normalized - up, up) * R;
            float x = Vector3.Dot(rel, right), z = Vector3.Dot(rel, fwd);
            if (Mathf.Abs(x) >= half || Mathf.Abs(z) >= half) return p;
            Vector3 relF = Vector3.ProjectOnPlane(from.normalized - up, up) * R;
            float fx = Vector3.Dot(relF, right), fz = Vector3.Dot(relF, fwd);
            if (Mathf.Abs(fx) < half && Mathf.Abs(fz) < half) return p;   // already inside (placed there): let it out
            if (Mathf.Abs(fx) - half > Mathf.Abs(fz) - half) x = Mathf.Sign(fx) * half;
            else z = Mathf.Sign(fz) * half;
            Vector3 t = right * x + fwd * z;
            float len = t.magnitude;
            return len < 1e-5f ? p : World.SphericalMath.Rotate(up, t / len, len / R);
        }

        public static bool Push(ref Vector3 p, Vector3 from, Vector3 center, Vector3 dest, float min, float R, float sideHint)
        {
            float minSq = min * min / (R * R);
            Vector3 dp = p - center;
            float dSq = dp.sqrMagnitude;
            if (dSq >= minSq || dSq > 0.0025f) return false;
            Vector3 up = center.normalized;
            Vector3 radial = Vector3.ProjectOnPlane(dp, up);
            Vector3 move = Vector3.ProjectOnPlane(p - from, up);
            if (radial.sqrMagnitude < 1e-14f) radial = move.sqrMagnitude > 1e-14f ? -move : Vector3.Cross(up, Vector3.right);
            radial.Normalize();
            Vector3 side = Vector3.Cross(up, radial);
            Vector3 toDest = Vector3.ProjectOnPlane(dest - center, up);
            float s = Vector3.Dot(side, toDest);
            if (Mathf.Abs(s) < 1e-9f) s = sideHint;
            if (s < 0f) side = -side;
            // the more the step points into the obstacle, the more it is turned along the obstacle
            float into = move.sqrMagnitude > 1e-14f ? Mathf.Clamp01(-Vector3.Dot(move.normalized, radial)) : 0f;
            Vector3 outDir = (radial * (1f - 0.6f * into) + side * (0.4f + 1.2f * into)).normalized;
            p = World.SphericalMath.Rotate(up, outDir, min / R);
            return true;
        }
    }
}
