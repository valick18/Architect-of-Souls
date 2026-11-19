using UnityEngine;

namespace VillageLife.Core
{
    public static class MathUtil
    {
        /// <summary>Hermite threshold like GLSL smoothstep: 0 below edge0, 1 above edge1.</summary>
        public static float SmoothRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Frame-rate independent smoothing factor.</summary>
        public static float Damp(float sharpness, float dt) => 1f - Mathf.Exp(-sharpness * dt);
    }
}
