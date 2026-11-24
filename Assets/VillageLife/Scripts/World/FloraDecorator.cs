using UnityEngine;
using VillageLife.Economy;
using VillageLife.Graphics;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 27: puts the new plants on the ground: wild gathering plants (mushrooms, hazel, herbs, wild apple,
    /// raspberry, blueberry, strawberry, wild garlic), decorative fly agarics, and the fruit trees of gardens (which
    /// grow from a sapling, GardenTreeView). New tree kinds are drawn by WorldDecorator.SpawnTree (ResourceNode.Flora).
    /// </summary>
    public static class FloraDecorator
    {
        public static ResourceNodeView SpawnWildPlant(Transform parent, Planet planet, Vector3 d, System.Random rng, ResourceNode node)
        {
            int f = node.Flora;
            if (FloraInfo.IsGarden(f)) return SpawnGardenTree(parent, planet, d, rng, node);
            int v = rng.Next(AssetLibrary.Variants);
            bool tree = f == (int)FloraKind.WildApple;
            var t = WorldDecorator.Anchor(parent, planet, d, rng, FloraInfo.Name(f), tree ? 0.85f : 0.8f, tree ? 1.2f : 1.15f, tree ? 0.4f : 0.6f, tree ? 0f : 0.4f);
            AssetLibrary.FloraPlantBase(f, v).Spawn("Plant", t);
            var harvest = AssetLibrary.FloraHarvest(f, v).Spawn("Harvest", t);
            var view = t.gameObject.AddComponent<ResourceNodeView>();
            view.Bind(node, new[] { harvest }, null, tree ? 1.3f : 0.8f, tree ? 1.2f : 0.3f);
            if (tree) t.gameObject.AddComponent<WindSway>();
            return view;
        }

        public static void SpawnFlyAgaric(Transform parent, Planet planet, Vector3 d, System.Random rng)
        {
            var t = WorldDecorator.Anchor(parent, planet, d, rng, "FlyAgaric", 0.8f, 1.3f, 0.3f, 0.5f);
            AssetLibrary.FlyAgaric(rng.Next(AssetLibrary.Variants)).Spawn("FlyAgaric", t);
        }

        /// <summary>A plot of a garden: nothing until a villager plants a sapling, then a tree that grows and bears fruit.</summary>
        public static ResourceNodeView SpawnGardenTree(Transform parent, Planet planet, Vector3 d, System.Random rng, ResourceNode node)
        {
            int f = node.Flora, v = node.Id % AssetLibrary.Variants;
            var t = WorldDecorator.Anchor(parent, planet, d, rng, FloraInfo.Name(f), 1f, 1f, 0.3f, 0f);
            var visual = new GameObject("Tree").transform;
            visual.SetParent(t, false);
            AssetLibrary.GardenTree(f, v).Spawn("Crown", visual);
            var fruit = AssetLibrary.GardenFruit(f, v).Spawn("Fruit", visual);
            var view = t.gameObject.AddComponent<ResourceNodeView>();
            view.Bind(node, new[] { fruit }, null, 1.1f, 1.0f);
            t.gameObject.AddComponent<GardenTreeView>().Init(node, visual);
            return view;
        }
    }

    /// <summary>Stage 27: a garden tree grows from a sapling (scale follows ResourceNode.Growth); unplanted plots show a young sapling so orchards are never empty.</summary>
    public sealed class GardenTreeView : MonoBehaviour
    {
        ResourceNode _node;
        Transform _visual;
        float _shown = -2f, _timer;
        public ResourceNode Node => _node;

        public void Init(ResourceNode node, Transform visual)
        {
            _node = node;
            _visual = visual;
            Apply();
        }

        void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 0.6f;
            Apply();
        }

        void Apply()
        {
            if (_node == null || _visual == null) return;
            float g = _node.Growth;
            if (Mathf.Abs(g - _shown) < 0.02f) return;
            _shown = g;
            if (!_visual.gameObject.activeSelf) _visual.gameObject.SetActive(true);
            float k = g < 0f ? 0.24f : Mathf.Lerp(0.26f, 0.74f, Mathf.Clamp01(g));   // Stage 68 (report 221703): always visible sapling -> full orchard tree
            _visual.localScale = new Vector3(k, k, k);
        }
    }
}
