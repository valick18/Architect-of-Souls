using System.Collections.Generic;
using UnityEngine;
using VillageLife.Economy;
using VillageLife.Graphics;

namespace VillageLife.World
{
    /// <summary>
    /// Region-based nature around a settlement. Trees, pines and berry bushes are real resource nodes
    /// (created through the callback, bound to a ResourceNodeView); rocks, grass, flowers, pebbles and reeds are
    /// pure scenery merged into ONE mesh per settlement (thousands of details, a handful of draw calls).
    /// Deterministic per settlement seed. Uses the procedural low-poly AssetLibrary.
    /// </summary>
    public static class WorldDecorator
    {
        public delegate ResourceNode NodeFactory(ResourceType type, Vector3 dir, float amount, float regenPerDay);

        public static void Decorate(Transform parent, Planet planet, Vector3 center, float settlementRadius, System.Random rng, NodeFactory createNode)
        {
            var data = planet.Data;
            var root = new GameObject("Nature").transform;
            root.SetParent(parent, false);
            var scenery = new MeshBuilder();
            // Stage 89: keep settlement resource nodes compact around the village (1.45x) so founding a settlement
            // does not overwrite or abruptly regenerate the surrounding wild forest!
            float area = settlementRadius * 1.45f;

            for (int i = 0; i < 340; i++)
            {
                Vector3 d = SphericalMath.RandomNearby(center, area / data.Radius, rng);
                float dist = SphericalMath.ArcDistance(d, center, data.Radius);
                var s = data.Sample(d);
                // Stage 74 (reports 142330, 142346): strictly keep trees, bushes & berries out of water and shallow shoreline!
                if (s.IsWater || data.IsWaterRaw(d) || data.ElevationAt(d) < 0.28f) continue;
                bool clearing = dist < 24f; // keep the village ring free for huts
                double roll = rng.NextDouble();
                switch (s.Biome)
                {
                    case Biome.Forest:
                        if (!clearing && roll < 0.56) TreeIf(root, planet, d, rng, createNode(ResourceType.Wood, d, 28f, 1.5f), s.Biome);
                        else if (!clearing && roll < 0.66) BerryIf(root, planet, d, rng, createNode(ResourceType.Berries, d, 8f, 5f));
                        else if (roll < 0.72) Bush(root, planet, d, rng);
                        else if (roll < 0.76) Rock(root, planet, d, rng, false);
                        else if (!clearing && roll < 0.77) StoneIf(root, planet, d, rng, createNode(ResourceType.Stone, d, 30f, 0.4f));
                        break;
                    case Biome.Grassland:
                        if (!clearing && roll < 0.14) TreeIf(root, planet, d, rng, createNode(ResourceType.Wood, d, 28f, 1.5f), s.Biome);
                        else if (!clearing && roll < 0.22) BerryIf(root, planet, d, rng, createNode(ResourceType.Berries, d, 8f, 5f));
                        else if (roll < 0.25) Rock(root, planet, d, rng, false);
                        else if (!clearing && roll < 0.26) StoneIf(root, planet, d, rng, createNode(ResourceType.Stone, d, 30f, 0.4f));
                        break;
                    case Biome.Beach:
                        if (roll < 0.04) Rock(root, planet, d, rng, true);
                        break;
                    case Biome.Desert:
                        if (roll < 0.04) Cactus(root, planet, d, rng); else if (roll < 0.09) Rock(root, planet, d, rng, true);
                        break;
                    case Biome.Tundra:
                        if (!clearing && roll < 0.16) TreeIf(root, planet, d, rng, createNode(ResourceType.Wood, d, 26f, 1.4f), s.Biome);
                        else if (roll < 0.22) Rock(root, planet, d, rng, false);
                        break;
                    case Biome.Mountain:
                        if (!clearing && roll < 0.04) StoneIf(root, planet, d, rng, createNode(ResourceType.Stone, d, 40f, 0.5f));
                        else if (roll < 0.22) Rock(root, planet, d, rng, false);
                        else if (!clearing && roll < 0.34) TreeIf(root, planet, d, rng, createNode(ResourceType.Wood, d, 26f, 1.4f), s.Biome);
                        break;
                    case Biome.Snow:
                        if (roll < 0.06) Rock(root, planet, d, rng, false);
                        break;
                }
            }

            // Ground details merged into one mesh: grass, flowers, pebbles.
            // Fix pack: every tuft is remembered (direction, vertex range) so it can be hidden later (GroundDetails)
            var tuftDirs = new List<Vector3>();
            var tuftStart = new List<int>();
            var tuftEnd = new List<int>();
            var tuftHeight = new List<float>();   // Stage 29: the ground height under each tuft (GroundDetails follows it)
            for (int i = 0; i < 1100; i++)
            {
                Vector3 d = SphericalMath.RandomNearby(center, area * 0.85f / data.Radius, rng);
                var s = data.Sample(d);
                // Stage 74 (reports 142330, 142346): strictly keep trees, bushes & berries out of water and shallow shoreline!
                if (s.IsWater || data.IsWaterRaw(d) || data.ElevationAt(d) < 0.28f) continue;
                double roll = rng.NextDouble();
                if (s.Biome == Biome.Snow) continue;
                int v0 = scenery.VertexCount;
                if (!PlaceScenery(scenery, planet, d, rng, 0.8f, 1.4f, out float gh)) continue;
                // Stage 67: rich diverse biome flora (lavender, sunflowers, ferns, poppies/daisies, wild roses, agave, heather)
                if (s.Biome == Biome.Grassland)
                {
                    if (roll < 0.44) AssetLibrary.AddGrassTuft(scenery, rng, false);
                    else if (roll < 0.56) AssetLibrary.AddFlower(scenery, rng);
                    else if (roll < 0.67) AssetLibrary.AddPoppyDaisy67(scenery, rng);
                    else if (roll < 0.77) AssetLibrary.AddLavender67(scenery, rng);
                    else if (roll < 0.86) AssetLibrary.AddSunflower67(scenery, rng);
                    else if (roll < 0.93) AssetLibrary.AddRoseBush67(scenery, rng);
                    else AssetLibrary.AddPebbles(scenery, rng, false);
                }
                else if (s.Biome == Biome.Forest)
                {
                    if (roll < 0.42) AssetLibrary.AddGrassTuft(scenery, rng, false);
                    else if (roll < 0.68) AssetLibrary.AddFern67(scenery, rng);
                    else if (roll < 0.79) AssetLibrary.AddPoppyDaisy67(scenery, rng);
                    else if (roll < 0.88) AssetLibrary.AddRoseBush67(scenery, rng);
                    else AssetLibrary.AddPebbles(scenery, rng, false);
                }
                else if (s.Biome == Biome.Desert)
                {
                    if (roll < 0.34) AssetLibrary.AddAgave67(scenery, rng);
                    else if (roll < 0.56) AssetLibrary.AddGrassTuft(scenery, rng, true);
                    else AssetLibrary.AddPebbles(scenery, rng, true);
                }
                else if (s.Biome == Biome.Tundra || s.Biome == Biome.Mountain)
                {
                    if (roll < 0.10) AssetLibrary.AddMountainHeather67(scenery, rng);
                    else if (roll < 0.55) AssetLibrary.AddGrassTuft(scenery, rng, true);
                    else AssetLibrary.AddPebbles(scenery, rng, false);
                }
                else
                {
                    if (roll < 0.30) AssetLibrary.AddGrassTuft(scenery, rng, true);
                    else AssetLibrary.AddPebbles(scenery, rng, true);
                }
                tuftDirs.Add(d.normalized); tuftStart.Add(v0); tuftEnd.Add(scenery.VertexCount); tuftHeight.Add(gh);
            }
            // Stage 85: Reeds along the damp water's edge (0.02..0.32m), and blooming Water Lilies floating ON shallow water!
            for (int i = 0; i < 340; i++)
            {
                Vector3 d = SphericalMath.RandomNearby(center, area / data.Radius, rng);
                float e = data.ElevationAt(d);
                if (e < 0.02f || e > 0.32f || data.IsWater(d)) continue;
                int v0 = scenery.VertexCount;
                if (!PlaceScenery(scenery, planet, d, rng, 0.8f, 1.25f, out float rh)) continue;
                AssetLibrary.AddReeds(scenery, rng);
                tuftDirs.Add(d.normalized); tuftStart.Add(v0); tuftEnd.Add(scenery.VertexCount); tuftHeight.Add(rh);
            }
            for (int i = 0; i < 240; i++)
            {
                Vector3 d = SphericalMath.RandomNearby(center, area / data.Radius, rng);
                var smp = data.Sample(d);
                if (!smp.IsWater) continue;
                // Only shallow coastal water or lakes (never deep mid-ocean!)
                float rawE = data.ElevationAt(d);
                if (rawE < -1.6f) continue;
                Vector3 dn = d.normalized;
                float waterH = data.SurfaceRadius(dn) + 0.03f;
                int v0 = scenery.VertexCount;
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, dn) * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                float sc = Mathf.Lerp(0.85f, 1.35f, (float)rng.NextDouble());
                scenery.SetTRS(planet.Center + dn * waterH, rot, Vector3.one * sc);
                AssetLibrary.AddWaterLily67(scenery, rng);
                tuftDirs.Add(dn); tuftStart.Add(v0); tuftEnd.Add(scenery.VertexCount); tuftHeight.Add(waterH);
            }
            scenery.ResetTransform();
            if (scenery.VertexCount > 0)
            {
                var asset = scenery.Build("Scenery");
                var go = asset.Spawn("Scenery", root);
                go.transform.position = Vector3.zero;
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var mf = go.GetComponent<MeshFilter>();
                go.AddComponent<GroundDetails>().Init(mf != null ? mf.sharedMesh : asset.Mesh, tuftDirs, tuftStart, tuftEnd, tuftHeight);
            }
        }

        // A null node means "no resource here" (used when a saved game rebuilds its own resource nodes).
        static void TreeIf(Transform root, Planet planet, Vector3 d, System.Random rng, ResourceNode node, Biome biome)
        {
            if (node != null) SpawnTree(root, planet, d, rng, node, biome);
        }

        static void StoneIf(Transform root, Planet planet, Vector3 d, System.Random rng, ResourceNode node)
        {
            if (node != null) SpawnStone(root, planet, d, rng, node);
        }

        /// <summary>Stage 14 + 92 (report 124701): compact natural stone outcrop (no oversized giant black boulders!).</summary>
        public static ResourceNodeView SpawnStone(Transform parent, Planet planet, Vector3 d, System.Random rng, ResourceNode node)
        {
            int v = rng.Next(AssetLibrary.Variants);
            var t = Anchor(parent, planet, d, rng, "Quarry", 0.42f, 0.56f, 0.65f, 0.25f);
            AssetLibrary.Rock((v + 2) % AssetLibrary.Variants, false).Spawn("Base", t, Vector3.zero, Quaternion.identity, new Vector3(0.85f, 0.35f, 0.85f));
            var parts = new GameObject[3];
            parts[0] = AssetLibrary.Rock(v, false).Spawn("Block", t, new Vector3(0f, 0.08f, 0f), Quaternion.identity, new Vector3(0.75f, 0.65f, 0.70f));
            parts[1] = AssetLibrary.Rock((v + 1) % AssetLibrary.Variants, false).Spawn("Stone", t, new Vector3(0.55f, 0f, 0.35f), Quaternion.Euler(0f, 40f, 0f), Vector3.one * 0.36f);
            parts[2] = AssetLibrary.Rock((v + 3) % AssetLibrary.Variants, false).Spawn("Stone", t, new Vector3(-0.48f, 0f, -0.32f), Quaternion.Euler(0f, 110f, 0f), Vector3.one * 0.32f);
            var view = t.gameObject.AddComponent<ResourceNodeView>();
            view.Bind(node, parts, null, 0.9f, 0.4f);
            return view;
        }

        static void BerryIf(Transform root, Planet planet, Vector3 d, System.Random rng, ResourceNode node)
        {
            if (node != null) SpawnBerryBush(root, planet, d, rng, node);
        }

        static bool PlaceScenery(MeshBuilder b, Planet planet, Vector3 dir, System.Random rng, float minScale, float maxScale, out float groundHeight)
        {
            planet.TryGetGround(dir, out var p, out var normal);
            groundHeight = (p - planet.Center).magnitude;
            Vector3 up = Vector3.Slerp(dir, normal, 0.5f).normalized;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            b.SetTRS(p - planet.Center - dir * 0.05f, rot, Vector3.one * Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble()));
            return true;
        }

        /// <summary>
        /// Puts a scenery object on the ground. Fix pack: with a footprint (model units, scaled with the object) the ground
        /// is sampled round the base and the object rests on the LOWEST sample, so on a slope it sinks a little on the
        /// uphill side instead of hanging in the air on the downhill side; tilt (0..1) lets small things lean with the
        /// slope (trees stay upright). The random calls are the same as before, so worlds keep their look.
        /// </summary>
        public static Transform Anchor(Transform parent, Planet planet, Vector3 dir, System.Random rng, string name, float minScale, float maxScale,
                                       float footprint = 0f, float tilt = 0f)
        {
            dir.Normalize();
            planet.TryGetGround(dir, out var p, out var normal);
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            float yaw = (float)rng.NextDouble() * 360f;
            float scale = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
            float h = (p - planet.Center).magnitude;
            Vector3 nsum = normal;
            if (footprint > 0f && planet.Data != null)
            {
                float r = footprint * scale, R = planet.Data.Radius;
                SphericalMath.TangentBasis(dir, out var t1, out var t2);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    Vector3 d2 = SphericalMath.Rotate(dir, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / R);
                    if (planet.Data.IsWater(d2)) continue;
                    planet.TryGetGround(d2, out var q, out var qn);
                    h = Mathf.Min(h, (q - planet.Center).magnitude);
                    nsum += qn;
                }
            }
            Vector3 up = tilt > 0f && nsum.sqrMagnitude > 1e-6f ? Vector3.Slerp(dir, nsum.normalized, tilt).normalized : dir;
            t.position = planet.Center + dir * (h - 0.1f);
            t.rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, yaw, 0f);
            t.localScale = Vector3.one * scale;
            return t;
        }

        public static ResourceNodeView SpawnTree(Transform parent, Planet planet, Vector3 d, System.Random rng, ResourceNode node, Biome biome)
        {
            int v = rng.Next(AssetLibrary.Variants);
            if (node != null && FloraInfo.IsTree(node.Flora))   // Stage 27: birch, oak, spruce, willow, maple, palm, linden
            {
                int f = node.Flora;
                var ft = Anchor(parent, planet, d, rng, FloraInfo.Name(f), 0.85f, 1.3f, 0.45f, 0f);
                var ftrunk = AssetLibrary.FloraTrunk(f, v).Spawn("Trunk", ft);
                var fcrown = AssetLibrary.FloraCrown(f, v, f == (int)FloraKind.Spruce && biome != Biome.Forest).Spawn("Crown", ft);
                var fview = ft.gameObject.AddComponent<ResourceNodeView>();
                fview.Bind(node, new[] { fcrown }, ftrunk.transform, f == (int)FloraKind.Oak ? 2.2f : 1.6f, 1.6f);
                ft.gameObject.AddComponent<WindSway>();
                return fview;
            }
            bool conifer = biome == Biome.Tundra || biome == Biome.Mountain || biome == Biome.Snow ||
                           (biome == Biome.Forest && planet.Data.Sample(d).TemperatureC < 9f);
            var t = Anchor(parent, planet, d, rng, conifer ? "Pine" : "Tree", 0.85f, 1.35f, 0.45f, 0f);
            GameObject trunk, crown;
            if (conifer)
            {
                trunk = AssetLibrary.PineTrunk(v).Spawn("Trunk", t);
                crown = AssetLibrary.PineLeaves(v, biome != Biome.Forest).Spawn("Leaves", t);
            }
            else
            {
                trunk = AssetLibrary.TreeTrunk(v).Spawn("Trunk", t);
                crown = AssetLibrary.TreeCrown(v).Spawn("Crown", t);
            }
            var view = t.gameObject.AddComponent<ResourceNodeView>();
            view.Bind(node, new[] { crown }, trunk.transform, 1.6f, 1.6f);
            t.gameObject.AddComponent<WindSway>();
            return view;
        }

        public static ResourceNodeView SpawnBerryBush(Transform parent, Planet planet, Vector3 d, System.Random rng, ResourceNode node)
        {
            if (node != null && node.Flora != 0) return FloraDecorator.SpawnWildPlant(parent, planet, d, rng, node);   // Stage 27
            int v = rng.Next(AssetLibrary.Variants);
            var t = Anchor(parent, planet, d, rng, "BerryBush", 0.8f, 1.2f, 0.7f, 0.3f);
            AssetLibrary.Bush(v).Spawn("Bush", t);
            var berries = AssetLibrary.Berries(v).Spawn("Berries", t);
            var view = t.gameObject.AddComponent<ResourceNodeView>();
            view.Bind(node, new[] { berries }, null, 0.9f, 0.4f);
            return view;
        }

        static void Bush(Transform parent, Planet planet, Vector3 d, System.Random rng)
        {
            var t = Anchor(parent, planet, d, rng, "Bush", 0.7f, 1.2f, 0.7f, 0.3f);
            AssetLibrary.Bush(rng.Next(AssetLibrary.Variants)).Spawn("Bush", t);
        }

        static void Rock(Transform parent, Planet planet, Vector3 d, System.Random rng, bool sandy)
        {
            var t = Anchor(parent, planet, d, rng, "Rock", 0.6f, 1.8f, 0.8f, 0.6f);
            AssetLibrary.Rock(rng.Next(AssetLibrary.Variants), sandy).Spawn("Rock", t);
        }

        static void Cactus(Transform parent, Planet planet, Vector3 d, System.Random rng)
        {
            var t = Anchor(parent, planet, d, rng, "Cactus", 0.8f, 1.3f, 0.3f, 0f);
            AssetLibrary.Cactus(rng.Next(AssetLibrary.Variants)).Spawn("Cactus", t);
        }

        public static void CreateWaterPoint(Transform parent, Planet planet, ResourceNode node)
        {
            // Stage 32 (report «для чого стільки води біля берега щоб пити людям?»): by the sea, a lake or a river people
            // drink straight from the water, so the shore gets no spring pools any more (up to eight of them lined the coast
            // of every village). The drinking place stays (an invisible node at the water edge, so the villagers know where
            // to go); only a place with no open water near it keeps a visible spring.
            if (ShoreUtil.NearestWater(planet.Data, node.Position, 9f, out _, out _))
            {
                node.Position = ShoreUtil.SnapToShore(planet.Data, node.Position, 9f, 0.6f);
                return;
            }
            var rng = new System.Random(node.Id);
            node.Position = ShoreUtil.SpringSpot(planet.Data, node.Position, 4f);   // Stage 25: sea coast: fresh spring on land, set back from the sea
            var t = Anchor(parent, planet, node.Position, rng, "WaterAccess", 1f, 1f);
            // Stage 25: the pool surface lies on the ground (the anchor sits 0.1 below it)
            AssetLibrary.WaterSpring().Spawn("Spring", t, new Vector3(0f, 0.14f, 0f), Quaternion.identity, Vector3.one * 1.3f);
            t.gameObject.AddComponent<ResourceNodeView>().Bind(node, null, null, 1.3f, 0.3f);
        }

        public static void CreateFishingSpot(Transform parent, Planet planet, ResourceNode node)
        {
            var rng = new System.Random(node.Id);
            // Stage 12: the dock stands right at the water edge (also repairs spots of old saves that lay inland)
            node.Position = ShoreUtil.SnapToShore(planet.Data, node.Position, 8f, 0.7f);
            var t = Anchor(parent, planet, node.Position, rng, "FishingSpot", 1f, 1f);
            bool hasWaterDir = ShoreUtil.NearestWater(planet.Data, node.Position, 12f, out var toWater, out _);
            if (hasWaterDir)
            {
                Vector3 up = node.Position.normalized;
                Vector3 w = SphericalMath.ProjectTangent(toWater, up, toWater);
                t.rotation = Quaternion.LookRotation(Vector3.Cross(w, up), up);   // +X points strictly out into water
            }
            // Stage 67 + 73 + 74 (reports 183254, 222743, 222755, 231738): place each fish strictly in deep open water & pass only non-null fish so ResourceNodeView never flickers!
            var schoolList = new System.Collections.Generic.List<GameObject>(5);
            for (int fi = 0; fi < 5; fi++)
            {
                Vector3 localCenter = new Vector3(5.8f + fi * 1.05f, -0.22f, (fi - 2) * 0.65f);
                bool foundDeep = false;
                for (int probe = 0; probe < 14; probe++)
                {
                    Vector3 wp = t.TransformPoint(localCenter);
                    Vector3 wdir = planet.DirectionOf(wp);
                    if (planet.Data.IsWaterRaw(wdir) && planet.Data.WaterDepth(wdir) > 1.35f) { foundDeep = true; break; }
                    localCenter.x += 1.3f;
                    localCenter.z *= 0.65f;
                }
                if (!foundDeep) continue;
                var fish = AssetLibrary.FishProp().Spawn("Fish" + fi, t, localCenter, Quaternion.identity, Vector3.one * (0.95f + (fi % 3) * 0.16f));
                fish.AddComponent<SwimmingFish49>().Init(planet, localCenter, 1.15f + fi * 0.22f, 0.58f + (fi % 3) * 0.16f, fi * 1.45f);
                schoolList.Add(fish);
            }
            if (schoolList.Count > 0)
                t.gameObject.AddComponent<ResourceNodeView>().Bind(node, schoolList.ToArray(), null, 1.4f, 0.4f);
        }

        public static GameObject CreateDen(Transform parent, Planet planet, Vector3 dir, System.Random rng)
        {
            var t = Anchor(parent, planet, dir, rng, "WolfDen", 1f, 1f, 1.2f, 0.5f);
            AssetLibrary.Den().Spawn("Den", t);
            return t.gameObject;
        }

        public static Transform CreateCampfire(Transform parent, Planet planet, Vector3 center)
        {
            var t = Anchor(parent, planet, center, new System.Random(1), "Campfire", 1f, 1f);
            AssetLibrary.CampfireBase().Spawn("FirePit", t);
            var flame = AssetLibrary.Flame().Spawn("Flame", t, new Vector3(0f, 0.1f, 0f), Quaternion.identity, Vector3.one, false);
            var light = new GameObject("FireLight").AddComponent<Light>();
            light.transform.SetParent(t, false);
            light.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.58f, 0.25f);
            light.range = 24f;      // Stage 11: the village is lit at night
            light.intensity = 2.8f;
            light.shadows = LightShadows.None;
            flame.AddComponent<FireFlicker>().Init(light);
            return t;
        }
    }

    /// <summary>Stage 49 + 67: gently orbits a fish strictly inside verified deep water so fish never clip onto shore or land.</summary>
    public sealed class SwimmingFish49 : MonoBehaviour
    {
        Planet _planet;
        Vector3 _center, _safeLocal;
        float _radius, _speed, _phase;
        bool _hasSafe;

        public void Init(Vector3 center, float radius, float speed, float phase) => Init(null, center, radius, speed, phase);

        public void Init(Planet planet, Vector3 center, float radius, float speed, float phase)
        {
            _planet = planet;
            _center = center;
            _safeLocal = center;
            _hasSafe = true;
            _radius = radius;
            _speed = speed;
            _phase = phase;
        }

        void Update()
        {
            // Stage 74 (report 231738): silky-smooth continuous circular swim strictly within verified deep water (zero snapping/blinking!)
            float a = Time.time * _speed + _phase;
            float r = Mathf.Min(_radius, 1.05f);
            float x = _center.x + Mathf.Cos(a) * r;
            float z = _center.z + Mathf.Sin(a) * r * 0.85f;
            float y = _center.y + Mathf.Sin(a * 2.0f) * 0.025f;
            Vector3 desired = new Vector3(x, y, z);

            if (_planet != null && transform.parent != null)
            {
                Vector3 wp = transform.parent.TransformPoint(desired);
                Vector3 dir = _planet.DirectionOf(wp);
                if (_planet.Data.IsWaterRaw(dir) && _planet.Data.WaterDepth(dir) > 0.85f)
                {
                    float waterR = _planet.Data.Radius + _planet.Data.WaterLevelAt(dir) - 0.20f;
                    desired = transform.parent.InverseTransformPoint(_planet.Center + dir * waterR);
                    _safeLocal = desired;
                }
                else
                {
                    // Gently shrink orbit radius instead of teleporting/snapping!
                    _radius = Mathf.Max(0.28f, _radius * 0.85f);
                    desired = _safeLocal;
                }
            }

            Vector3 prev = transform.localPosition;
            transform.localPosition = _hasSafe ? Vector3.Lerp(prev, desired, Mathf.Clamp01(Time.deltaTime * 5f)) : desired;
            Vector3 vel = transform.localPosition - prev;
            vel.y = 0f;
            if (vel.sqrMagnitude > 1e-7f)
                transform.localRotation = Quaternion.Slerp(transform.localRotation,
                    Quaternion.LookRotation(vel.normalized, Vector3.up) * Quaternion.Euler(0f, 90f, 0f),
                    Mathf.Clamp01(Time.deltaTime * 10f));
        }
    }
}
