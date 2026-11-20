using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Core
{
    /// <summary>Builds collider-free visual parts from Unity's built-in primitive meshes (temporary art).</summary>
    public static class PrimitiveFactory
    {
        static readonly Dictionary<PrimitiveType, Mesh> Meshes = new Dictionary<PrimitiveType, Mesh>();

        public static Mesh GetMesh(PrimitiveType type)
        {
            if (Meshes.TryGetValue(type, out var mesh) && mesh != null) return mesh;
            var temp = GameObject.CreatePrimitive(type);
            mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(temp);
            Meshes[type] = mesh;
            return mesh;
        }

        public static GameObject Create(string name, PrimitiveType type, Transform parent, Vector3 localPos,
                                        Vector3 localScale, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = GetMesh(type);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
    }
}
