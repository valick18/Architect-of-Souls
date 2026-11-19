using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 17: keeps everything standing on the ground when the god reshapes the planet. Before the terrain
    /// mesh of an edit is rebuilt, Capture() remembers how high every scenery object, resource node, den,
    /// cemetery, pasture and campfire inside the cap stands above the old ground; Apply() puts it back at the
    /// same height above the new ground. Objects that end up under water are hidden (resource nodes there are
    /// emptied so nobody walks into the lake for them). Buildings, people, animals and bodies follow the ground
    /// themselves and are skipped.
    /// </summary>
    public static class TerrainFollower
    {
        struct Entry
        {
            public Transform T;
            public Vector3 Dir;
            public float Offset;
        }

        static readonly List<Entry> Pending = new List<Entry>();
        static readonly List<Transform> Roots = new List<Transform>();

        /// <summary>Names of containers whose children stand on the ground.</summary>
        static bool IsContainer(string n) =>
            n == "Nature" || n.StartsWith("Settlement_") || n == "Caravans" || n == "Cemeteries" || n == "Decor";

        /// <summary>Objects that place themselves on the ground (or are rebuilt) and must not be moved here.</summary>
        static bool SelfPlacing(Transform t)
        {
            string n = t.name;
            if (n.StartsWith("Building_") || n == "Villager" || n.StartsWith("Corpse") || n == "Roads" || n.StartsWith("Animal_") || n.StartsWith("Caravan_")) return true;
            if (t.GetComponent<VillageLife.Buildings.BuildingView>() != null) return true;
            if (t.GetComponent<VillageLife.Villagers.VillagerView>() != null) return true;
            if (t.GetComponent<VillageLife.Villagers.CorpseView>() != null) return true;   // Fix pack 3: a body is never hidden as drowned scenery
            if (t.GetComponent<VillageLife.Animals.AnimalView>() != null) return true;
            return false;
        }

        /// <summary>Call after the edit was added to PlanetData but BEFORE the chunks are rebuilt.</summary>
        public static void Capture(Planet planet, Vector3 center, float radius)
        {
            Pending.Clear();
            if (planet == null || planet.Data == null || center.sqrMagnitude < 1e-12f) return;
            center.Normalize();
            float rp = planet.Data.Radius;
            float minDot = Mathf.Cos(Mathf.Min(Mathf.PI, (radius + 3f) / rp));
            Roots.Clear();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var top = scene.GetRootGameObjects();
            for (int i = 0; i < top.Length; i++) FindRoots(top[i].transform, 0);
            for (int i = 0; i < Roots.Count; i++) Collect(planet, Roots[i], center, minDot, 0);
        }

        static void FindRoots(Transform t, int depth)
        {
            if (t == null) return;
            if (IsContainer(t.name)) { Roots.Add(t); return; }
            if (depth >= 2) return;
            for (int i = 0; i < t.childCount; i++) FindRoots(t.GetChild(i), depth + 1);
        }

        static void Collect(Planet planet, Transform parent, Vector3 center, float minDot, int depth)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var t = parent.GetChild(i);
                if (t == null || SelfPlacing(t)) continue;
                bool container = IsContainer(t.name) ||
                                 (depth < 2 && t.childCount > 6 && t.GetComponent<Renderer>() == null && t.GetComponent<VillageLife.Economy.ResourceNodeView>() == null);
                if (container) { Collect(planet, t, center, minDot, depth + 1); continue; }
                Vector3 rel = t.position - planet.Center;
                if (rel.sqrMagnitude < 1f) continue;
                Vector3 dir = rel.normalized;
                if (Vector3.Dot(dir, center) < minDot) continue;
                planet.TryGetGround(dir, out var g, out _);
                float offset = rel.magnitude - (g - planet.Center).magnitude;
                if (offset < -3f || offset > 6f) continue;   // floating marks / sky effects: leave them
                Pending.Add(new Entry { T = t, Dir = dir, Offset = offset });
            }
        }

        /// <summary>Call right AFTER the chunks were rebuilt.</summary>
        public static int Apply(Planet planet)
        {
            int moved = 0;
            if (planet == null || planet.Data == null) { Pending.Clear(); return 0; }
            for (int i = 0; i < Pending.Count; i++)
            {
                var e = Pending[i];
                if (e.T == null) continue;
                planet.TryGetGround(e.Dir, out var g, out _);
                e.T.position = g + e.Dir * e.Offset;
                moved++;
                if (!planet.Data.IsWater(e.Dir)) continue;
                var node = e.T.GetComponent<VillageLife.Economy.ResourceNodeView>();
                if (node != null && node.Node != null)
                {
                    var t = node.Node.Type;
                    if (t == VillageLife.Economy.ResourceType.Water || t == VillageLife.Economy.ResourceType.Fish) continue;
                    node.Node.Amount = 0f;
                    node.Node.MaxAmount = 0f;
                    node.Node.RegenPerDay = 0f;
                }
                string n = e.T.name;
                if (n.StartsWith("Cemetery") || n == "Pasture" || n.Contains("Water") || n.Contains("Fish")) continue;
                e.T.gameObject.SetActive(false);   // drowned scenery
            }
            Pending.Clear();
            return moved;
        }
    }
}
