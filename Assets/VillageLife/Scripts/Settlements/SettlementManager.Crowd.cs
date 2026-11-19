using System.Collections.Generic;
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
    /// walkable), standing trees, the campfire and other people block the way.
    /// Stage 23: real walls and fences. A house is entered and left only through its door (a cone in front of the
    /// door), never through the back wall, even when the walker is heading for it; the round fences of pens, the
    /// pasture and every cemetery are walls with a gate: nobody steps through the rails, people walk round to the
    /// gate (the path finder plans through it). Babies carried by their mothers never push anyone.
    /// </summary>
    public sealed partial class SettlementManager
    {
        const float PersonGap = 0.6f;
        /// <summary>Stage 23: fence of a pen (AssetLibrary.Pen) and the half thickness of every fence.</summary>
        const float PenFenceRadius = 3.3f, FenceHalf = 0.4f;
        /// <summary>Stage 23: cosine of the half angle of a door opening (about 32 degrees).</summary>
        const float DoorCos = 0.85f;
        /// <summary>Stage 24: half size of a field with its fence (AssetLibrary.Farm / FarmPlot: 3.8).</summary>
        const float FieldHalf = 3.9f;

        bool GoingIntoField(BuildingData b, Vector3 from, Vector3 dest)
        {
            float R = _planet.Data.Radius;
            return SphericalMath.ArcDistance(dest, b.Position, R) < FieldHalf * 1.15f || SphericalMath.ArcDistance(from, b.Position, R) < FieldHalf * 1.05f;
        }

        sealed class FenceCache { public int Frame = -1; public readonly List<Pathfinder.Obstacle> List = new List<Pathfinder.Obstacle>(); }
        readonly Dictionary<int, FenceCache> _fenceCache = new Dictionary<int, FenceCache>();

        void InstallCrowdResolver()
        {
            CrowdAvoidance.Resolver = ResolveCrowd;
            Pathfinder.ObstacleProvider = PathObstacles;   // Stage 19
            Pathfinder.IsWater = d => _planet != null && _planet.Data.IsWater(d);
            Pathfinder.BarrierBetween = FenceBetween;     // Stage 23
            SettlementRuntime.FamilyHome = IsFamilyHomeOf; // Stage 23: parents help to build the home of their children
            Karma.Today = () => _clock != null ? _clock.State.Day : 0;
        }

        Vector3 DoorOf(BuildingData b, SettlementRuntime rt)
        {
            if (b.DoorPosition.sqrMagnitude > 0.5f) return b.DoorPosition;
            return SphericalMath.MoveTowards(b.Position, rt.Camp, (BuildingCatalog.Footprint(b.Type) + 0.9f) / _planet.Data.Radius);
        }

        /// <summary>A fence ring round centre; its gate faces 'toward', turned offsetDeg toward the local -X, halfDeg wide.</summary>
        Pathfinder.Obstacle Fence(Vector3 center, Vector3 toward, float ring, float offsetDeg, float halfDeg)
        {
            float R = _planet.Data.Radius;
            Vector3 up = center.normalized;
            SphericalMath.TangentBasis(up, out var t1, out _);
            Vector3 fwd = SphericalMath.ProjectTangent(toward - up, up, t1);
            Vector3 right = Vector3.Cross(up, fwd);
            float a = offsetDeg * Mathf.Deg2Rad;
            Vector3 g = (fwd * Mathf.Cos(a) - right * Mathf.Sin(a)).normalized;
            return new Pathfinder.Obstacle
            {
                Dir = up, Radius = FenceHalf, Ring = ring,
                HasGate = true, Gate = SphericalMath.Rotate(up, g, ring / R), GateCos = Mathf.Cos(halfDeg * Mathf.Deg2Rad)
            };
        }

        /// <summary>Stage 23: every fence of a settlement (pens, the pasture, cemeteries), cached for one frame.</summary>
        List<Pathfinder.Obstacle> FencesOf(SettlementRuntime rt)
        {
            if (!_fenceCache.TryGetValue(rt.Data.Id, out var cache)) _fenceCache[rt.Data.Id] = cache = new FenceCache();
            if (cache.Frame == Time.frameCount) return cache.List;
            cache.Frame = Time.frameCount;
            var list = cache.List;
            list.Clear();
            var s = rt.Data;
            foreach (var b in s.Buildings)
            {
                if (b == null || b.Type != BuildingType.Pen || !b.Usable || b.Burned) continue;
                // AssetLibrary.Pen: 16 segments, the gate segment spans 90..112.5 degrees (from +Z toward -X)
                list.Add(Fence(b.Position, rt.Camp, PenFenceRadius, 11.25f, 16f));
            }
            if (s.HasPasture)
            {
                // SpawnPasture: posts at i * step, posts 0 and n-1 and the rail between n-2 and n-1 are left out
                int posts = 30 + 8 * Mathf.Clamp(s.PastureLevel, 0, MaxPastureLevel);
                float step = 360f / posts;
                list.Add(Fence(s.Pasture, s.Center, PastureRadiusOf(s), 0.5f * step, 1.5f * step - 2f));
            }
            int yards = YardCount(s);
            for (int k = 0; k < yards; k++)
                list.Add(Fence(YardCenter(s, k), s.Center, CemeteryView.FenceRadius, 0f, 13f));   // the gate faces the village
            return list;
        }

        static bool InGate(Vector3 p, in Pathfinder.Obstacle o)
        {
            if (!o.HasGate) return false;
            Vector3 up = o.Dir.normalized;
            Vector3 a = Vector3.ProjectOnPlane(p - up, up), g = Vector3.ProjectOnPlane(o.Gate - up, up);
            if (a.sqrMagnitude < 1e-14f || g.sqrMagnitude < 1e-14f) return true;
            return Vector3.Dot(a.normalized, g.normalized) >= o.GateCos;
        }

        /// <summary>Stage 23: a fence lies between a and b (one inside it, the other outside).</summary>
        bool FenceBetween(VillagerData v, Vector3 a, Vector3 b)
        {
            var rt = GetRuntime(v.SettlementId);
            if (rt == null || rt.Data.Detail != SimulationDetail.Full) return false;
            float R = _planet.Data.Radius;
            foreach (var o in FencesOf(rt))
                if ((SphericalMath.ArcDistance(a, o.Dir, R) < o.Ring) != (SphericalMath.ArcDistance(b, o.Dir, R) < o.Ring)) return true;
            return false;
        }

        /// <summary>Stage 19: what a walker must go round. Stage 23: a house the walker goes into or comes out of is open
        /// only at its door; fences with gates.</summary>
        void PathObstacles(VillagerData v, List<Pathfinder.Obstacle> list)
        {
            var rt = GetRuntime(v.SettlementId);
            if (rt == null || rt.Data.Detail != SimulationDetail.Full) return;
            float R = _planet.Data.Radius;
            Vector3 dest = v.Destination, from = v.Position;
            foreach (var b in rt.Data.Buildings)
            {
                if (b == null || b.Type == BuildingType.Pen) continue;
                if (b.Type == BuildingType.Farm)
                {
                    // Stage 24: nobody walks across a field; the one who works it goes in
                    if (!GoingIntoField(b, from, dest)) list.Add(new Pathfinder.Obstacle { Dir = b.Position, Half = FieldHalf, Axis = DoorOf(b, rt) });
                    continue;
                }
                float r = BuildingCatalog.Footprint(b.Type) * 0.7f;
                var o = new Pathfinder.Obstacle { Dir = b.Position, Radius = r };
                bool destIn = SphericalMath.ArcDistance(dest, b.Position, R) < r;
                bool fromIn = SphericalMath.ArcDistance(from, b.Position, R) < r + 0.3f;
                if (destIn || fromIn) { o.HasGate = true; o.Gate = DoorOf(b, rt); o.GateCos = DoorCos; }
                list.Add(o);
            }
            if (SphericalMath.ArcDistance(dest, rt.Data.Center, R) > 2.5f) list.Add(new Pathfinder.Obstacle { Dir = rt.Data.Center, Radius = 1.1f });
            foreach (var n in rt.Nodes)
            {
                if (n == null || n.Type != ResourceType.Wood || n.Felled) continue;
                if (SphericalMath.ArcDistance(dest, n.Position, R) < 1.6f) continue;
                list.Add(new Pathfinder.Obstacle { Dir = n.Position, Radius = 0.55f });
            }
            list.AddRange(FencesOf(rt));
        }

        /// <summary>Stage 24: the god's own body (possession) is kept off the fences of the settlement too.</summary>
        public Vector3 KeepOffFences(SettlementRuntime rt, Vector3 from, Vector3 p)
        {
            if (rt == null) return p;
            float R = _planet.Data.Radius;
            foreach (var f in FencesOf(rt)) p = KeepOffFence(p, from, f, R);
            foreach (var b in rt.Data.Buildings)
                if (b != null && b.Type == BuildingType.Farm) p = CrowdAvoidance.OutOfSquare(p, from, b.Position, DoorOf(b, rt), FieldHalf - 0.2f, R);
            return p;
        }

        /// <summary>Stage 23: keeps a step on its side of a fence unless it goes through the gate (slides along the rails).</summary>
        Vector3 KeepOffFence(Vector3 p, Vector3 from, in Pathfinder.Obstacle o, float R)
        {
            float ring = o.Ring, wall = o.Radius + 0.25f;
            float d0 = SphericalMath.ArcDistance(from, o.Dir, R), d1 = SphericalMath.ArcDistance(p, o.Dir, R);
            bool inside = d0 < ring;
            if (Mathf.Abs(d1 - ring) > wall && inside == d1 < ring) return p;   // clear of the fence
            if (InGate(p, o)) return p;
            float keep = inside ? Mathf.Max(0.2f, ring - wall) : ring + wall;
            if (inside ? d1 <= keep : d1 >= keep) return p;
            Vector3 up = o.Dir.normalized;
            SphericalMath.TangentBasis(up, out var t1, out _);
            Vector3 t = SphericalMath.ProjectTangent(p - up, up, SphericalMath.ProjectTangent(from - up, up, t1));
            return SphericalMath.Rotate(up, t, keep / R);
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
                if (b == null || b.Type == BuildingType.Pen) continue;
                if (b.Type == BuildingType.Farm)
                {
                    if (!GoingIntoField(b, from, dest)) p = CrowdAvoidance.OutOfSquare(p, from, b.Position, DoorOf(b, rt), FieldHalf - 0.2f, R);   // Stage 24
                    continue;
                }
                float r = BuildingCatalog.Footprint(b.Type) * 0.62f;
                if ((from - b.Position).sqrMagnitude * R * R < r * r * 0.8f) continue;            // already inside: let it out
                bool destIn = (dest - b.Position).sqrMagnitude * R * R < r * r;
                if (destIn)
                {
                    // Stage 23: going in: only through the door
                    var door = new Pathfinder.Obstacle { Dir = b.Position, HasGate = true, Gate = DoorOf(b, rt), GateCos = DoorCos };
                    if (InGate(p, door)) continue;
                }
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
                if (o == v || !o.Alive || o.Carried || o.CarrierId >= 0 || o.Id == v.PartnerId || o.Id == v.SpouseId && v.Action == ActionType.Socialize) continue;
                Vector3 dO = o.Position - p;
                if (dO.sqrMagnitude > 1.5f * invR2) continue;
                if ((dest - o.Position).sqrMagnitude < 1.1f * invR2) continue;
                CrowdAvoidance.Push(ref p, from, o.Position, dest, PersonGap, R, hint);
            }

            // Stage 23: fences last, so nothing above pushes a walker through the rails
            foreach (var f in FencesOf(rt)) p = KeepOffFence(p, from, f, R);
            return p.normalized;
        }
    }
}
