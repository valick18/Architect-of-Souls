using UnityEngine;

namespace VillageLife.World
{
    /// <summary>Deterministic 3D value noise (hash based). Sampled on the unit sphere, so the planet has no seams.</summary>
    public static class Noise3D
    {
        static float Hash01(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u;
                h ^= (uint)x * 0x85EBCA6Bu; h = (h << 13) | (h >> 19);
                h ^= (uint)y * 0xC2B2AE35u; h = (h << 13) | (h >> 19);
                h ^= (uint)z * 0x27D4EB2Fu; h = (h << 13) | (h >> 19);
                h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        /// <summary>Value noise in [0,1].</summary>
        public static float Value(Vector3 p, int seed)
        {
            int xi = Mathf.FloorToInt(p.x), yi = Mathf.FloorToInt(p.y), zi = Mathf.FloorToInt(p.z);
            float u = Fade(p.x - xi), v = Fade(p.y - yi), w = Fade(p.z - zi);
            float x00 = Mathf.Lerp(Hash01(xi, yi, zi, seed), Hash01(xi + 1, yi, zi, seed), u);
            float x10 = Mathf.Lerp(Hash01(xi, yi + 1, zi, seed), Hash01(xi + 1, yi + 1, zi, seed), u);
            float x01 = Mathf.Lerp(Hash01(xi, yi, zi + 1, seed), Hash01(xi + 1, yi, zi + 1, seed), u);
            float x11 = Mathf.Lerp(Hash01(xi, yi + 1, zi + 1, seed), Hash01(xi + 1, yi + 1, zi + 1, seed), u);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, v), Mathf.Lerp(x01, x11, v), w);
        }

        /// <summary>Fractal sum of value noise, normalised to [0,1].</summary>
        public static float Fbm(Vector3 p, int seed, int octaves)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value(p, seed + i * 101) * amp;
                norm += amp;
                amp *= 0.5f;
                p *= 2.03f;
            }
            return sum / norm;
        }

        /// <summary>Ridged multifractal in [0,1] for mountain chains.</summary>
        public static float Ridged(Vector3 p, int seed, int octaves)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += (1f - Mathf.Abs(Value(p, seed + i * 131) * 2f - 1f)) * amp;
                norm += amp;
                amp *= 0.5f;
                p *= 2.1f;
            }
            return sum / norm;
        }
    }
}
