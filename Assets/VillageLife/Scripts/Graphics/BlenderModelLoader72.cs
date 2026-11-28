using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 72: Loads Blender 5.3 exported .fbx models from Resources/Models/ and automatically
    /// upgrades their imported materials to URP Lit (MaterialFactory.GetLit) so they match the game's
    /// lighting &amp; shadows with zero pink/missing shaders.
    /// </summary>
    public static class BlenderModelLoader72
    {
        static readonly Dictionary<string, GameObject> _prefabCache = new Dictionary<string, GameObject>();

        public static GameObject TrySpawn(string resourcePath, string instanceName, Transform parent, float uniformScale = 1f)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (!_prefabCache.TryGetValue(resourcePath, out var prefab))
            {
                prefab = Resources.Load<GameObject>(resourcePath);
                _prefabCache[resourcePath] = prefab;
            }
            if (prefab == null) return null;

            var go = Object.Instantiate(prefab, parent, false);
            go.name = string.IsNullOrEmpty(instanceName) ? prefab.name : instanceName;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * uniformScale;

            UpgradeMaterialsToUrp(go);
            return go;
        }

        /// <summary>
        /// Stage 73: Extracts the imported Unity Mesh from a Blender 5.3 .fbx prefab in Resources/Models/
        /// and wraps it as an AssetMesh with the caller's URP Lit/Instanced materials (ideal for GPU-instanced
        /// forests &amp; seasonal foliage tinting with zero GameObject overhead).
        /// </summary>
        public static AssetMesh TryLoadAssetMesh(string resourcePath, params Material[] overrideMaterials)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (!_prefabCache.TryGetValue(resourcePath, out var prefab))
            {
                prefab = Resources.Load<GameObject>(resourcePath);
                _prefabCache[resourcePath] = prefab;
            }
            if (prefab == null) return null;
            var mf = prefab.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null) return null;
            var mesh = mf.sharedMesh;
            int subCount = Mathf.Max(1, mesh.subMeshCount);
            var mats = new Material[subCount];
            for (int i = 0; i < subCount; i++)
            {
                if (overrideMaterials != null && overrideMaterials.Length > 0)
                    mats[i] = overrideMaterials[Mathf.Min(i, overrideMaterials.Length - 1)];
                else
                    mats[i] = MaterialFactory.GetLit(Color.white, 0.2f, 0f);
            }
            return new AssetMesh { Mesh = mesh, Materials = mats };
        }

        static void UpgradeMaterialsToUrp(GameObject root)
        {
            if (root == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var src = r.sharedMaterials;
                if (src == null || src.Length == 0) continue;
                bool changed = false;
                var dst = new Material[src.Length];
                for (int m = 0; m < src.Length; m++)
                {
                    var mat = src[m];
                    if (mat == null) { dst[m] = MaterialFactory.GetLit(Color.gray, 0.2f, 0f); changed = true; continue; }
                    string shName = mat.shader != null ? mat.shader.name : "";
                    if (shName.Contains("Universal Render Pipeline"))
                    {
                        if (!mat.enableInstancing) mat.enableInstancing = true;
                        dst[m] = mat;
                        continue;
                    }
                    Color col = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor")
                              : mat.HasProperty("_Color") ? mat.GetColor("_Color")
                              : Color.white;
                    float smooth = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness")
                                 : mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness")
                                 : 0.22f;
                    float metal = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                    dst[m] = MaterialFactory.GetLit(col, smooth, metal);
                    changed = true;
                }
                if (changed) r.sharedMaterials = dst;
            }
        }
    }
}
