using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Economy;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 12: the crowd resolver for all villagers of fully simulated settlements: walls of buildings (fields stay
    /// walkable), standing trees, the campfire and other people block the way. An obstacle the villager is heading for
    /// (its door, its build site, its tree, its talking partner) never blocks it, and nobody is ever trapped inside one.
    /// </summary>
    public sealed partial class SettlementManager
    {
        const float PersonGap = 0.6f;

        void InstallCrowdResolver()
        {
            CrowdAvoidance.Resolver = ResolveCrowd;
            Pathfinder.ObstacleProvider = PathObstacles;   // Stage 19
            Pathfinder.IsWater = d => _planet != null && _planet.Data.IsWater(d);
        }

        /// <summary>Stage 19: what a walker must go round: house walls (fields stay walkable), standing trees, the fire.</summary>
        void PathObstacles(VillagerData v, System.Collections.Generic.List<Pathfinder.Obstacle> list)
        {
            var rt = GetRuntime(v.SettlementId);
            if (rt == null || rt.Data.Detail != SimulationDetail.Full) return;
            float R = _planet.Data.Radius;
            Vector3 dest = v.Destination, from = v.Position;
            foreach (var b in rt.Data.Buildings)
            {
                if (b == null || b.Type == BuildingType.Farm) continue;
                float r = BuildingCatalog.Footprint(b.Type) * 0.7f;
                if (SphericalMath.ArcDistance(dest, b.Position, R) < r + 1.6f) continue;   // going there
                if (SphericalMath.ArcDistance(from, b.Position, R) < r + 0.3f) continue;   // coming out of it
                list.Add(new Pathfinder.Obstacle { Dir = b.Position, Radius = r });
            }
            if (SphericalMath.ArcDistance(dest, rt.Data.Center, R) > 2.5f) list.Add(new Pathfinder.Obstacle { Dir = rt.Data.Center, Radius = 1.1f });
            foreach (var n in rt.Nodes)
            {
                if (n == null || n.Type != ResourceType.Wood || n.Felled) continue;
                if (SphericalMath.ArcDistance(dest, n.Position, R) < 1.6f) continue;
                list.Add(new Pathfinder.Obstacle { Dir = n.Position, Radius = 0.55f });
            }
        }

        Vector3 ResolveCrowd(VillagerData v, Vector3 from, Vector3 next)
        {
            if (v == null) return next;
            var rt = GetRuntime(v.SettlementId);
            if (rt == null || rt.Data.Detail != SimulationDetail.Full) return next;
            float R = _planet.Data.Radius;
            float invR2 = 1f / (R * R);
            Vector3 dest = v.Destination;
            Vector3 p = next;
            float hint = (v.Id & 1) == 0 ? 1f : -1f;

            foreach (var b in rt.Data.Buildings)
            {
                if (b == null || b.Type == BuildingType.Farm) continue;
                float r = BuildingCatalog.Footprint(b.Type) * 0.62f;
                if ((dest - b.Position).sqrMagnitude * R * R < (r + 1.1f) * (r + 1.1f)) continue;   // going there
                if ((from - b.Position).sqrMagnitude * R * R < r * r * 0.8f) continue;            // already inside: let it out
                CrowdAvoidance.Push(ref p, from, b.Position, dest, r, R, hint);
            }
            var camp = rt.Data.Center;
            if ((dest - camp).sqrMagnitude * R * R > 4f) CrowdAvoidance.Push(ref p, from, camp, dest, 0.9f, R, hint);

            foreach (var n in rt.Nodes)
            {
                if (n == null || n.Type != ResourceType.Wood || !n.Available) continue;
                Vector3 dn = n.Position - p;
                if (dn.sqrMagnitude > 4f * invR2) continue;
                if ((dest - n.Position).sqrMagnitude < 1.4f * invR2) continue;
                CrowdAvoidance.Push(ref p, from, n.Position, dest, 0.45f, R, hint);
            }

            var res = rt.Residents;
            for (int i = 0; i < res.Count; i++)
            {
                var o = res[i];
                if (o == v || !o.Alive || o.Carried || o.Id == v.PartnerId || o.Id == v.SpouseId && v.Action == ActionType.Socialize) continue;
                Vector3 dO = o.Position - p;
                if (dO.sqrMagnitude > 1.5f * invR2) continue;
                if ((dest - o.Position).sqrMagnitude < 1.1f * invR2) continue;
                CrowdAvoidance.Push(ref p, from, o.Position, dest, PersonGap, R, hint);
            }
            return p.normalized;
        }
    }
}
