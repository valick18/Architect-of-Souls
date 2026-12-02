using System.Collections.Generic;
using UnityEngine;
using VillageLife.Animals;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 29: what stands at the water and on the decks is checked again whenever the ground or the decks change.
    /// - Fishing docks and fresh-water springs (the pools ringed with stones) are resource nodes placed once at the shore.
    ///   When the relief changed (raised land, a levelled plateau, a filled lake) TerrainFollower only put them back on the
    ///   new ground, so they stood far inland. Now every terrain rebuild checks the docks and springs in the changed area:
    ///   still at the water - kept; the shore moved a little - moved to the new edge (model rebuilt); no water left
    ///   nearby - removed. A well's water (a building) is never touched.
    /// - Animals: an animal whose spot or home range ended up under water could not take a single step (every step was
    ///   water, AnimalBrain.MoveTo) and stood on the lake bed for ever. It is moved to the nearest dry ground.
    /// - Villagers left in water by a change of the ground or of the decks (a demolished house on stilts) step onto the
    ///   nearest dry ground or deck; all planned routes are dropped so the path finder plans on the new world.
    /// </summary>
    public sealed partial class SettlementManager
    {
        struct TerrainCap29 { public Vector3 Center; public float Radius; }
        readonly List<TerrainCap29> _terrainCaps29 = new List<TerrainCap29>();
        bool _terrainHooked29;

        /// <summary>Called from Init: terrain rebuilds are queued and handled in the next Update (after TerrainFollower).</summary>
        void HookTerrain29()
        {
            if (_terrainHooked29 || _planet == null) return;
            _planet.TerrainChanged += (c, r) => _terrainCaps29.Add(new TerrainCap29 { Center = c, Radius = r });
            _terrainHooked29 = true;
        }

        void ProcessTerrainChanges29()
        {
            if (_terrainCaps29.Count == 0 || _planet == null || _planet.Data == null) return;
            var caps = _terrainCaps29.ToArray();
            _terrainCaps29.Clear();
            foreach (var cap in caps)
            {
                ShoreNodesAfterTerrain29(cap.Center, cap.Radius);
                // Stage 71 + 81: when God levels/raises land, immediately rebuild stilt decks, Plaza paving & re-snap TownFountain!
                for (int i = 0; i < _runtimes.Count; i++)
                {
                    var rt = _runtimes[i];
                    if (rt?.Data == null || rt.Data.Erased) continue;
                    if (float.IsInfinity(cap.Radius) || SphericalMath.ArcDistance(rt.Data.Center, cap.Center, _planet.Data.Radius) <= cap.Radius + rt.Data.Radius + 48f)
                    {
                        BuildWalkways(rt.Data);
                        BuildPlaza(rt);
                        if (_roots.TryGetValue(rt.Data.Id, out var fRoot) && fRoot != null)
                        {
                            var fTr = fRoot.transform.Find("TownFountain72");
                            if (fTr != null)
                            {
                                Vector3 fDir = rt.Data.FountainPos81.sqrMagnitude > 0.5f ? rt.Data.FountainPos81.normalized : _planet.DirectionOf(fTr.position);
                                if (_planet.TryGetGround(fDir, out var fHit, out _))
                                    fTr.position = fHit;
                            }
                        }
                    }
                }
                RescueAnimals29(cap.Center, cap.Radius);
                RescueVillagers29(null, cap.Center, cap.Radius);
            }
            Pathfinder.ForgetAll();
        }

        // ---------------------------------------------------------------- docks and springs

        static bool IsBuildingNode29(SettlementData s, ResourceNode n)
        {
            foreach (var b in s.Buildings) if (b != null && b.NodeId == n.Id) return true;
            return false;
        }

        /// <summary>A dock stands at the water edge (water within 2.5); a spring stands on land with water within 7.5 (set back on a sea shore).</summary>
        bool ShoreSpotOk29(Vector3 pos, bool fish)
        {
            var pd = _planet.Data;
            if (pd.IsWater(pos)) return false;
            return ShoreUtil.NearestWater(pd, pos, fish ? 2.5f : 7.5f, out _, out _);
        }

        void DestroyNodeView29(int settlementId, ResourceNode n)
        {
            if (!_roots.TryGetValue(settlementId, out var root) || root == null) return;
            foreach (var view in root.GetComponentsInChildren<ResourceNodeView>(true))
                if (view != null && view.Node == n) Destroy(view.gameObject);
        }

        void ShoreNodesAfterTerrain29(Vector3 center, float radius)
        {
            var pd = _planet.Data;
            float R = pd.Radius;
            bool all = float.IsInfinity(radius);
            center.Normalize();
            foreach (var rt in _runtimes)
            {
                var s = rt.Data;
                if (s == null || s.Erased) continue;
                if (!all && SphericalMath.ArcDistance(s.Center, center, R) > radius + s.Radius * 6f + 40f) continue;
                int docks = 0, springs = 0, moved = 0;
                for (int i = rt.Nodes.Count - 1; i >= 0; i--)
                {
                    var n = rt.Nodes[i];
                    if (n == null || (n.Type != ResourceType.Fish && n.Type != ResourceType.Water)) continue;
                    if (!all && SphericalMath.ArcDistance(n.Position, center, R) > radius + 10f) continue;
                    if (IsBuildingNode29(s, n)) continue;   // a well
                    bool fish = n.Type == ResourceType.Fish;
                    if (ShoreSpotOk29(n.Position, fish)) continue;
                    Vector3 to = fish ? ShoreUtil.SnapToShore(pd, n.Position, 8f, 0.7f) : ShoreUtil.SpringSpot(pd, n.Position, 4f);
                    bool keep = ShoreSpotOk29(to, fish) && SphericalMath.ArcDistance(to, n.Position, R) <= 10f;
                    DestroyNodeView29(s.Id, n);
                    if (keep && _roots.TryGetValue(s.Id, out var root) && root != null)
                    {
                        n.Position = to.normalized;
                        if (fish) WorldDecorator.CreateFishingSpot(root.transform, _planet, n);
                        else WorldDecorator.CreateWaterPoint(root.transform, _planet, n);
                        moved++;
                        continue;
                    }
                    rt.RemoveNode(n);
                    if (fish) docks++; else springs++;
                }
                if (springs > 0)
                {
                    bool water = false;
                    foreach (var n in rt.Nodes) if (n != null && n.Type == ResourceType.Water) { water = true; break; }
                    s.HasWater = water || SiteSurvey.FindShorePoints(pd, s.Center, s.Radius * 4f, 1).Count > 0;
                }
                if ((docks > 0 || springs > 0) && !all)
                    Notifications.Post("«" + s.Name + "»: вода відступила — " +
                                       (docks > 0 ? "рибальських місць зникло: " + docks : "") + (docks > 0 && springs > 0 ? ", " : "") +
                                       (springs > 0 ? "джерел зникло: " + springs : ""), s.Center);
            }
        }

        // ---------------------------------------------------------------- animals and people out of the water

        /// <summary>The nearest point within maxDistance where one can stand (land or a deck).</summary>
        bool FindDryNear29(Vector3 from, float maxDistance, out Vector3 dry)
        {
            var pd = _planet.Data;
            dry = from;
            if (!pd.IsWater(from)) return true;
            SphericalMath.TangentBasis(from, out var t1, out var t2);
            for (float r = 1f; r <= maxDistance; r += 1f)
                for (int k = 0; k < 24; k++)
                {
                    float a = k * Mathf.PI * 2f / 24f;
                    Vector3 d = SphericalMath.Rotate(from, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / pd.Radius);
                    if (!pd.IsWater(d)) { dry = d.normalized; return true; }
                }
            return false;
        }

        void RescueAnimals29(Vector3 center, float radius)
        {
            var am = AnimalManager.Instance;
            if (am == null) return;
            var pd = _planet.Data;
            bool all = float.IsInfinity(radius);
            center.Normalize();
            var list = am.Animals;
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                if (a == null || !a.Alive) continue;
                if (!all && SphericalMath.ArcDistance(a.Position.normalized, center, pd.Radius) > radius + 6f) continue;
                if (pd.IsWater(a.Position) && FindDryNear29(a.Position, 30f, out var land))
                {
                    a.Position = a.PreviousPosition = a.Destination = land;
                    a.Speed = 0f;
                    a.State = AnimalState.Idle;
                    a.StateMinutes = 0f;
                    a.StateDuration = 1f;   // it thinks again at once
                }
                else if (pd.IsWater(a.Destination)) a.Destination = a.Position;
                if (pd.IsWater(a.Home) && FindDryNear29(a.Home, 40f, out var home)) a.Home = home;   // a herd range under the new lake
            }
        }

        /// <summary>People standing in water after the ground or the decks changed (rt == null: every settlement).</summary>
        void RescueVillagers29(SettlementRuntime only, Vector3 center, float radius)
        {
            var pd = _planet.Data;
            bool all = float.IsInfinity(radius);
            center.Normalize();
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (v == null || !v.Alive || v.Possessed || v.Carried || v.InArms) continue;   // the god's body swims; a baby rides on its carrier
                if (only != null && v.SettlementId != only.Data.Id) continue;
                if (!all && SphericalMath.ArcDistance(v.Position, center, pd.Radius) > radius + 4f) continue;
                if (!pd.IsWater(v.Position) || !FindDryNear29(v.Position, 25f, out var dry)) continue;
                v.Position = v.PreviousPosition = dry;
                if (pd.IsWater(v.Destination)) v.Destination = dry;
                Pathfinder.Forget(v.Id);
            }
        }

        // ---------------------------------------------------------------- decks

        /// <summary>Re-registers the decks of a village on the water from its current buildings and fixes what stood on removed planks.</summary>
        void RefreshWalkways29(SettlementRuntime rt)
        {
            var s = rt.Data;
            BuildWalkways(s);   // the source of truth: the shared deck + pier, and one deck + footbridge per house still on the water
            Pathfinder.ForgetAll();
            RescueVillagers29(rt, s.Center, s.Radius * 4f + MaxShoreDistance);
            RescueAnimals29(s.Center, s.Radius * 4f + MaxShoreDistance);
            _roadsDirty = true;
        }
    }
}
