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
        const float PersonGap = 0.85f;
        /// <summary>Stage 23: fence of a pen (AssetLibrary.Pen) and the half thickness of every fence.</summary>
        const float PenFenceRadius = 3.3f, FenceHalf = 0.4f;
        /// <summary>Stage 23: cosine of the half angle of a door opening (about 32 degrees).</summary>
        const float DoorCos = 0.85f;
        /// <summary>Stage 24: half size of a field with its fence (AssetLibrary.Farm / FarmPlot: 3.8).</summary>
        const float FieldHalf = 3.9f;

        bool GoingIntoField(BuildingData b, Vector3 from, Vector3 dest) => GoingIntoField30(null, b, from, dest);

        /// <summary>
        /// Stage 30: who may step into a field. Cause of "people walk straight through the fields": everybody whose goal
        /// lay within 1.15 field sizes of the centre (a ring OUTSIDE the fence too: the house or the path next to it) or
        /// who stood within 1.05 of it was let in, and then crossed the whole field. Now only a walker already inside the
        /// fence (to get out), the people working this field (its harvest, its worker) and the god's orders go in;
        /// everybody else walks round it (the path finder plans round its fence).
        /// </summary>
        bool GoingIntoField30(VillagerData v, BuildingData b, Vector3 from, Vector3 dest)
        {
            float R = _planet.Data.Radius;
            if (SphericalMath.ArcDistance(from, b.Position, R) < FieldHalf * 0.95f) return true;   // inside: let it out
            if (SphericalMath.ArcDistance(dest, b.Position, R) >= FieldHalf) return false;          // the goal is not in the field
            if (v == null) return true;
            // Stage 30 (bug report: eaters and drinkers stuck for hours by a field): a goal that really lies in the field
            // (a meal, water, sleep, work) is reached; only strolls, play and talk keep out
            return v.Action != ActionType.Wander && v.Action != ActionType.Play && v.Action != ActionType.Socialize && v.Action != ActionType.Celebrate;
        }

        /// <summary>Stage 30: walkers moved by the funeral code (bearers, mourners, the digger) keep off the fields too.</summary>
        Vector3 OffFields30(VillagerData u, Vector3 next, Vector3 target)
        {
            var rt = GetRuntime(u.SettlementId);
            if (rt == null || rt.Data.Detail != SimulationDetail.Full) return next;
            float R = _planet.Data.Radius;
            foreach (var b in rt.Data.Buildings)
            {
                if (b == null || b.Type != BuildingType.Farm) continue;
                if (SphericalMath.ArcDistance(u.Position, b.Position, R) < FieldHalf * 0.95f) continue;   // already in: out the short way
                if (SphericalMath.ArcDistance(target, b.Position, R) < FieldHalf) continue;
                next = CrowdAvoidance.OutOfSquare(next, u.Position, b.Position, DoorOf(b, rt), FieldHalf - 0.2f, R);
            }
            return next;
        }

        sealed class FenceCache { public int Frame = -1; public readonly List<Pathfinder.Obstacle> List = new List<Pathfinder.Obstacle>(); }
        readonly Dictionary<int, FenceCache> _fenceCache = new Dictionary<int, FenceCache>();

        void InstallCrowdResolver()
        {
            CrowdAvoidance.Resolver = ResolveCrowd;
            Pathfinder.ObstacleProvider = PathObstacles;   // Stage 19
            Pathfinder.IsWater = d => _planet != null && _planet.Data.IsWater(d);
            Pathfinder.BarrierBetween = FenceBetween;     // Stage 23
            Pathfinder.ReachableGoal = GoalOffFences;     // Fix pack 5: no goals on the rails
            Pathfinder.Stuck = OnWalkerStuck;             // Fix pack 5: stuck walkers get out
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
                list.Add(Fence(YardCenter(s, k), YardToward(s, k), YardRadius(s, k), 0f, GateHalfDeg(YardRadius(s, k))));   // the gate faces the village (Stage 26: any size)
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
            if (FencePass(v)) return false;   // Fix pack 5: squeezing through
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
                    if (!GoingIntoField30(v, b, from, dest)) list.Add(new Pathfinder.Obstacle { Dir = b.Position, Half = FieldHalf, Axis = DoorOf(b, rt) });
                    continue;
                }
                float r = BuildingCatalog.Footprint(b.Type) * 0.7f;
                if (b.Burned) r += 1.0f;   // Stage 71: route around burned/smoldering ruins
                var o = new Pathfinder.Obstacle { Dir = b.Position, Radius = r };
                bool destIn = SphericalMath.ArcDistance(dest, b.Position, R) < r;
                bool fromIn = SphericalMath.ArcDistance(from, b.Position, R) < r + 0.3f;
                if ((destIn || fromIn) && !b.Burned) { o.HasGate = true; o.Gate = DoorOf(b, rt); o.GateCos = DoorCos; }
                list.Add(o);
            }
            // Stage 71 (report 134546): NEVER walk through the campfire flames — always keep a 1.85u exclusion ring!
            list.Add(new Pathfinder.Obstacle { Dir = rt.Data.Center, Radius = 1.85f });
            foreach (var n in rt.Nodes)
            {
                if (n == null || n.Type != ResourceType.Wood || n.Felled) continue;
                if (SphericalMath.ArcDistance(dest, n.Position, R) < 1.6f) continue;
                list.Add(new Pathfinder.Obstacle { Dir = n.Position, Radius = 0.55f });
            }
            if (!FencePass(v)) list.AddRange(FencesOf(rt));   // Fix pack 5: a stuck walker may squeeze through the rails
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
                    if (!GoingIntoField30(v, b, from, dest)) p = CrowdAvoidance.OutOfSquare(p, from, b.Position, DoorOf(b, rt), FieldHalf - 0.2f, R);   // Stage 24
                    continue;
                }
                float r = BuildingCatalog.Footprint(b.Type) * 0.62f;
                if (b.Burned) r += 1.0f;   // Stage 71: keep clear of burned/smoldering ruins
                if ((from - b.Position).sqrMagnitude * R * R < r * r * 0.8f && !b.Burned) continue;            // already inside: let it out
                bool destIn = (dest - b.Position).sqrMagnitude * R * R < r * r;
                if (destIn && !b.Burned)
                {
                    // Stage 23: going in: only through the door
                    var door = new Pathfinder.Obstacle { Dir = b.Position, HasGate = true, Gate = DoorOf(b, rt), GateCos = DoorCos };
                    if (InGate(p, door)) continue;
                }
                CrowdAvoidance.Push(ref p, from, b.Position, dest, r, R, hint);
            }
            // Stage 71 (report 134546): unconditionally keep villagers out of the central campfire flames!
            CrowdAvoidance.Push(ref p, from, rt.Data.Center, dest, 1.75f, R, hint);

            foreach (var n in rt.Nodes)
            {
                if (n == null || n.Type != ResourceType.Wood || !n.Available) continue;
                Vector3 dn = n.Position - p;
                if (dn.sqrMagnitude > 4f * invR2) continue;
                if ((dest - n.Position).sqrMagnitude < 1.4f * invR2) continue;
                CrowdAvoidance.Push(ref p, from, n.Position, dest, 0.45f, R, hint);
            }

            if (v.Action != ActionType.Sleep && v.Action != ActionType.Idle && v.Action != ActionType.Rest)
            {
                var res = rt.Residents;
                for (int i = 0; i < res.Count; i++)
                {
                    var o = res[i];
                    if (o == v || !o.Alive || o.Carried || o.CarrierId >= 0 || o.Id == v.PartnerId || o.Id == v.SpouseId && v.Action == ActionType.Socialize) continue;
                    Vector3 dO = o.Position - p;
                    if (dO.sqrMagnitude > 2.2f * invR2) continue;
                    if ((dest - o.Position).sqrMagnitude < 0.35f * invR2) continue;
                    CrowdAvoidance.Push(ref p, from, o.Position, dest, PersonGap, R, hint);
                }
            }

            // Stage 23: fences last, so nothing above pushes a walker through the rails
            if (!FencePass(v))   // Fix pack 5: ... unless it is squeezing through after being stuck
                foreach (var f in FencesOf(rt)) p = KeepOffFence(p, from, f, R);

            // Stage 71 (report 134528): crowd/obstacle pushing must NEVER shove a dry-land villager into water!
            if (_planet != null && !_planet.Data.IsWater(from) && _planet.Data.IsWater(p))
                p = from;
            return p.normalized;
        }

        // ---------------------------------------------------------------- Fix pack 5: nobody stays shut in behind a fence

        /// <summary>Fix pack 5: game minutes a stuck walker may squeeze through the rails of fences (pens, the pasture, cemeteries).</summary>
        const double FencePassMinutes = 25.0;
        /// <summary>Fix pack 5: free ground kept in front of a gate (world units beyond the reach of a building).</summary>
        const float GateApron = 1.8f;
        /// <summary>Fix pack 5: lane kept between two fences (each keeps walkers 0.65 off its rails, the path grid 0.75).</summary>
        const float FenceLane = 2.8f;
        /// <summary>Fix pack 5: villager id -&gt; game minute until which it may pass through fences (runtime only, not saved).</summary>
        readonly Dictionary<int, double> _fencePassUntil = new Dictionary<int, double>();

        bool FencePass(VillagerData v)
        {
            if (v == null || _fencePassUntil.Count == 0 || !_fencePassUntil.TryGetValue(v.Id, out var until)) return false;
            if (_clock != null && until > _clock.State.TotalMinutes) return true;
            _fencePassUntil.Remove(v.Id);
            return false;
        }

        /// <summary>
        /// Fix pack 5: a goal on a fence line (a tree or bush at the rails, a meeting point between someone inside and someone
        /// outside, a place at a grave next to the fence) could never be reached: KeepOffFence holds walkers 0.65 off the
        /// rails, so the walk went on for ever and the action never ended (hunger could not take over). The goal moves just
        /// off the rails to the walker's side; a goal in the gate opening stays.
        /// </summary>
        Vector3 GoalOffFences(VillagerData v, Vector3 goal)
        {
            if (v == null) return goal;
            var rt = GetRuntime(v.SettlementId);
            if (rt == null || rt.Data.Detail != SimulationDetail.Full || FencePass(v)) return goal;
            float R = _planet.Data.Radius;
            foreach (var o in FencesOf(rt))
            {
                float wall = o.Radius + 0.25f;   // as KeepOffFence
                float dg = SphericalMath.ArcDistance(goal, o.Dir, R);
                if (Mathf.Abs(dg - o.Ring) > wall + 0.1f || InGate(goal, o)) continue;
                bool inside = SphericalMath.ArcDistance(v.Position, o.Dir, R) < o.Ring;
                float keep = inside ? Mathf.Max(0.2f, o.Ring - wall - 0.15f) : o.Ring + wall + 0.15f;
                Vector3 up = o.Dir.normalized;
                SphericalMath.TangentBasis(up, out var t1, out _);
                Vector3 t = SphericalMath.ProjectTangent(goal - up, up, t1);
                Vector3 moved = SphericalMath.Rotate(up, t, keep / R);
                if (!_planet.Data.IsWater(moved)) goal = moved;
            }
            return goal;
        }

        /// <summary>True when p is inside a fence of the settlement or within margin of its rails.</summary>
        bool NearFence(SettlementRuntime rt, Vector3 p, float margin)
        {
            float R = _planet.Data.Radius;
            foreach (var o in FencesOf(rt))
                if (SphericalMath.ArcDistance(p, o.Dir, R) < o.Ring + o.Radius + margin) return true;
            return false;
        }

        /// <summary>
        /// Fix pack 5: VillagerBrain reports a walker that tried to walk 12 units without getting 2 units further. Level 1:
        /// re-plan (done by the brain). Level 2: near a fence it may squeeze through the rails for a while (the gate may be
        /// blocked by a field, another fence or water in old saves). Level 3: the brain gives the action up, so hunger and
        /// thirst decide again. Level 4 and more: a small nudge (at most 3.2 units) to the nearest free ground.
        /// </summary>
        void OnWalkerStuck(VillagerData v, int level)
        {
            if (v == null || !v.Alive || _clock == null) return;
            var rt = GetRuntime(v.SettlementId);
            if (rt == null || rt.Data.Detail != SimulationDetail.Full) return;
            if (level >= 2 && NearFence(rt, v.Position, 2.5f))
            {
                bool fresh = !FencePass(v);
                _fencePassUntil[v.Id] = _clock.State.TotalMinutes + FencePassMinutes;
                var view = fresh ? GetView(v.Id) : null;
                if (view != null)
                    VillageLife.UI.FloatingText.Spawn(view.transform.position + view.transform.up * 2.3f, view.transform.up, "Пролізу між жердинами...",
                                                      new Color(0.85f, 0.75f, 0.6f), 14, 0f, 1.6f);
            }
            if (level >= 4) NudgeFree(rt, v);
        }

        /// <summary>Fix pack 5: the very last resort: a small step to the free ground nearest to the walker's goal.</summary>
        void NudgeFree(SettlementRuntime rt, VillagerData v)
        {
            float R = _planet.Data.Radius;
            Vector3 p = v.Position.normalized;
            SphericalMath.TangentBasis(p, out var t1, out var t2);
            var fences = FencesOf(rt);
            for (float r = 0.8f; r <= 3.25f; r += 0.8f)
            {
                Vector3 best = p;
                float bestD = float.MaxValue;
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6f;
                    Vector3 q = SphericalMath.Rotate(p, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / R);
                    if (!FreeGround(rt, q, fences, R)) continue;
                    float dd = SphericalMath.ArcDistance(q, v.Destination, R);
                    if (dd < bestD) { bestD = dd; best = q; }
                }
                if (bestD < float.MaxValue)
                {
                    v.Position = v.PreviousPosition = best;
                    Pathfinder.Forget(v.Id);
                    return;
                }
            }
        }

        /// <summary>Fix pack 5: dry ground off the rails of every fence and out of the walls of houses.</summary>
        bool FreeGround(SettlementRuntime rt, Vector3 q, List<Pathfinder.Obstacle> fences, float R)
        {
            if (_planet.Data.IsWater(q)) return false;
            foreach (var o in fences)
                if (Mathf.Abs(SphericalMath.ArcDistance(q, o.Dir, R) - o.Ring) < o.Radius + 0.45f && !InGate(q, o)) return false;
            foreach (var b in rt.Data.Buildings)
            {
                if (b == null || b.Type == BuildingType.Farm || b.Type == BuildingType.Pen) continue;
                if (SphericalMath.ArcDistance(q, b.Position, R) < BuildingCatalog.Footprint(b.Type) * 0.7f + 0.3f) return false;
            }
            return true;
        }

        /// <summary>Fix pack 5: a building (reach: its footprint, the corner of a field) would stand in front of a gate.</summary>
        bool BlocksGate(SettlementRuntime rt, Vector3 d, float reach)
        {
            float R = _planet.Data.Radius;
            foreach (var o in FencesOf(rt))
            {
                Pathfinder.GatePoints(o, R, out _, out var outside);
                if (SphericalMath.ArcDistance(d, outside, R) < reach + GateApron) return true;
            }
            return false;
        }

        /// <summary>
        /// Fix pack 5: funeral walkers (bearers, the gravedigger, the coffin) are moved straight by SettlementManager.Funeral,
        /// without the path finder: they stepped through the rails into the cemetery and were left standing in the fence
        /// when the funeral ended or hunger called them away. Now they go round the fence to its gate and through it.
        /// Returns the point to step toward now (target itself when no fence is in the way).
        /// </summary>
        Vector3 GateWaypoint(VillagerData u, Vector3 target)
        {
            if (u == null) return target;
            var rt = GetRuntime(u.SettlementId);
            if (rt == null || rt.Data.Detail != SimulationDetail.Full) return target;
            float R = _planet.Data.Radius;
            Vector3 p = u.Position;
            if (SphericalMath.ArcDistance(p, target, R) < 1.2f) return target;   // bearers at the corners of the coffin
            var fences = FencesOf(rt);
            // leave the fence the walker is in first, then enter the one the target is in
            for (int pass = 0; pass < 2; pass++)
                foreach (var o in fences)
                {
                    float dp = SphericalMath.ArcDistance(p, o.Dir, R);
                    bool inP = dp < o.Ring, inT = SphericalMath.ArcDistance(target, o.Dir, R) < o.Ring;
                    if (inP == inT || (pass == 0) != inP) continue;
                    Pathfinder.GatePoints(o, R, out var gIn, out var gOut);
                    Vector3 near = inP ? gIn : gOut, far = inP ? gOut : gIn;
                    if (InGate(p, o) && Mathf.Abs(dp - o.Ring) < 1.6f) return far;   // in the opening: straight through
                    if (SphericalMath.ArcDistance(p, near, R) < 0.6f) return far;
                    if (!inP && RoundFence(p, near, o, R, out var around)) return around;
                    return near;
                }
            // the same side of every fence: go round a fence that stands in the way
            foreach (var o in fences)
                if (SphericalMath.ArcDistance(p, o.Dir, R) >= o.Ring && RoundFence(p, target, o, R, out var around)) return around;
            return target;
        }

        /// <summary>
        /// Fix pack 5: true when the straight line from p (outside the fence) to aim passes over the rails; waypoint is then a
        /// point 1.6-3 units outside the fence, at most 30 degrees further round toward aim.
        /// </summary>
        bool RoundFence(Vector3 p, Vector3 aim, in Pathfinder.Obstacle o, float R, out Vector3 waypoint)
        {
            waypoint = aim;
            Vector3 up = o.Dir.normalized;
            SphericalMath.TangentBasis(up, out var t1, out var t2);
            Vector2 P = FenceLocal(p, up, t1, t2, R), A = FenceLocal(aim, up, t1, t2, R);
            float clear = o.Ring + o.Radius + 0.3f;
            Vector2 ab = A - P;
            float k = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(-Vector2.Dot(P, ab) / ab.sqrMagnitude) : 0f;
            if ((P + ab * k).magnitude >= clear) return false;
            float delta = Mathf.DeltaAngle(Mathf.Atan2(P.y, P.x) * Mathf.Rad2Deg, Mathf.Atan2(A.y, A.x) * Mathf.Rad2Deg);
            // Stage 46: break ±180° tie deterministically clockwise so funeral processions never oscillate behind pasture fences
            if (Mathf.Abs(delta) > 150f) delta = 165f;
            if (Mathf.Abs(delta) < 12f)
            {
                if (A.magnitude >= clear) return false;
                delta = 25f;
            }
            float ang = Mathf.Atan2(P.y, P.x) + Mathf.Clamp(delta, -30f, 30f) * Mathf.Deg2Rad;
            float rad = Mathf.Max(o.Ring + 1.8f, Mathf.Min(P.magnitude, o.Ring + 3.2f));
            Vector2 wp = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
            waypoint = SphericalMath.Rotate(up, (t1 * wp.x + t2 * wp.y) / rad, rad / R);
            return true;
        }

        /// <summary>Fix pack 5: d in world units in the tangent plane of a fence centre.</summary>
        static Vector2 FenceLocal(Vector3 d, Vector3 up, Vector3 t1, Vector3 t2, float R)
        {
            Vector3 rel = Vector3.ProjectOnPlane(d.normalized - up, up) * R;
            return new Vector2(Vector3.Dot(rel, t1), Vector3.Dot(rel, t2));
        }
    }
}
