using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Core
{
    /// <summary>
    /// Creates and caches materials. Opaque art uses URP/Lit (one cached material per palette colour, SRP-batcher
    /// friendly). Special effects use the project's own shaders (VillageLife/Water, Atmosphere, Glow); if one of
    /// them is missing or unsupported the factory falls back to Lit or returns null so the effect is skipped.
    /// In player builds the shaders are kept alive by the materials in Resources/ (created by the editor menu).
    /// </summary>
    public static class MaterialFactory
    {
        static Shader _lit;
        static readonly Dictionary<long, Material> Cache = new Dictionary<long, Material>();
        static readonly Dictionary<string, Shader> Custom = new Dictionary<string, Shader>();
        static Material _water, _atmosphere;
        static bool _waterTried, _atmosphereTried;

        static Shader Lit
        {
            get
            {
                if (_lit != null) return _lit;
                var template = Resources.Load<Material>("VL_Lit");
                if (template != null) _lit = template.shader;
                if (_lit == null) _lit = Shader.Find("Universal Render Pipeline/Lit");
                if (_lit == null) _lit = Shader.Find("Standard");
                return _lit;
            }
        }

        public static Material Get(Color c, float smoothness = 0.1f) => GetLit(c, smoothness, 0f);

        static readonly Dictionary<long, Material> TerrainCache91 = new Dictionary<long, Material>();

        /// <summary>Stage 91: Rich painterly procedural 3D terrain material (seamless grass/moss/soil micro-detail, zero flat triangles!).</summary>
        public static Material GetTerrain91(Color c, float smoothness = 0.08f)
        {
            var sh = FindCustom("VillageLife/PlanetTerrain", "VL_PlanetTerrain");
            if (sh == null) return Get(c, smoothness);
            Color32 c32 = c;
            long key = ((long)c32.r << 40) | ((long)c32.g << 32) | ((long)c32.b << 24) | ((long)c32.a << 16) | ((long)(Mathf.Clamp01(smoothness) * 255f) << 8);
            if (TerrainCache91.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(sh) { name = "VL_Terrain_" + ColorUtility.ToHtmlStringRGB(c), enableInstancing = true };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            TerrainCache91[key] = m;
            return m;
        }

        /// <summary>Opaque lit material. emission &gt; 0 makes it glow (picked up by bloom).</summary>
        public static Material GetLit(Color c, float smoothness, float emission)
        {
            Color32 c32 = c;
            long key = ((long)c32.r << 40) | ((long)c32.g << 32) | ((long)c32.b << 24) | ((long)c32.a << 16) |
                       ((long)(Mathf.Clamp01(smoothness) * 255f) << 8) | (long)Mathf.Clamp(emission * 25f, 0f, 255f);
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Lit) { name = "VL_" + ColorUtility.ToHtmlStringRGB(c), enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (emission > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            Cache[key] = m;
            return m;
        }

        public static Shader FindCustom(string shaderName, string resourceName)
        {
            if (Custom.TryGetValue(shaderName, out var s)) return s;
            s = null;
            var mat = Resources.Load<Material>(resourceName);
            if (mat != null && mat.shader != null && mat.shader.name == shaderName) s = mat.shader;
            if (s == null) s = Shader.Find(shaderName);
            if (s != null && !s.isSupported) s = null;
            Custom[shaderName] = s;
            return s;
        }

        /// <summary>New additive glow material instance (callers may animate it). Null if the shader is unavailable.</summary>
        public static Material NewGlow(Color c, float intensity, bool softEdge = false, bool vertexColor = false, int uvMode = 0)
        {
            var s = FindCustom("VillageLife/Glow", "VL_Glow");
            if (s == null) return null;
            var m = new Material(s) { name = "VL_Glow" };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_Soft", softEdge ? 1f : 0f);
            m.SetFloat("_UseVertexColor", vertexColor ? 1f : 0f);
            if (m.HasProperty("_UvMode")) m.SetFloat("_UvMode", uvMode);   // Stage 17: 1 round particles, 2 trail strips
            return m;
        }

        public static Material Water()
        {
            if (_waterTried) return _water;
            _waterTried = true;
            var s = FindCustom("VillageLife/Water", "VL_Water");
            _water = s != null ? new Material(s) { name = "VL_Ocean" } : Get(new Color(0.16f, 0.42f, 0.70f), 0.85f);
            return _water;
        }

        /// <summary>Atmosphere halo material, or null when the shader is unavailable.</summary>
        public static Material Atmosphere()
        {
            if (_atmosphereTried) return _atmosphere;
            _atmosphereTried = true;
            var s = FindCustom("VillageLife/Atmosphere", "VL_Atmosphere");
            _atmosphere = s != null ? new Material(s) { name = "VL_Atmosphere" } : null;
            return _atmosphere;
        }
    }
}
