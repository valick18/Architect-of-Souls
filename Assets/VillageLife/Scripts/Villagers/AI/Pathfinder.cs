using System.Collections.Generic;
using UnityEngine;
using VillageLife.World;

namespace VillageLife.Villagers.AI
{
    /// <summary>
    /// Stage 19: real path finding for villagers. When a walk starts (or its destination changes) a small grid is
    /// laid on the ground between the walker and the goal (1.1-unit cells, up to 56 x 56, in the tangent plane of
    /// the midpoint); cells inside house walls, standing trees, the campfire and water are blocked; A* (8 neighbours)
    /// finds the way and the path is smoothed by line of sight, so people walk round houses and through gaps
    /// instead of sliding along walls. Long trips are planned in legs. The crowd resolver still keeps people apart.
    /// Obstacles come from SettlementManager (ObstacleProvider); at most a few paths are planned per frame.
    /// </summary>
    public static class Pathfinder
    {
        /// <summary>
        /// A circle that blocks the way. Stage 23: Ring &gt; 0 makes it a fence ring of that radius (Radius is then the
        /// half thickness of the fence); HasGate opens a gate in a fence or the door of a house (Gate: a point in its
        /// direction from the centre, GateCos: cosine of the half angle of the opening).
        /// </summary>
        public struct Obstacle
        {
            public Vector3 Dir; public float Radius;
            public float Ring;
            public bool HasGate; public Vector3 Gate; public float GateCos;
            /// <summary>Stage 24: Half &gt; 0 makes it a square (a field) of that half size, one side facing Axis.</summary>
            public float Half; public Vector3 Axis;
        }

        /// <summary>(villager, list to fill): circles that block the way for this walker (its own goal excluded).</summary>
        public static System.Action<VillagerData, List<Obstacle>> ObstacleProvider;
        public static System.Func<Vector3, bool> IsWater;
        /// <summary>Stage 23: (villager, from, to): true when a fence stands between the two points (go round via the gate).</summary>
        public static System.Func<VillagerData, Vector3, Vector3, bool> BarrierBetween;
        /// <summary>Fix pack 5: (villager, goal) -&gt; the goal moved just off a fence line (KeepOffFence never lets a walker
        /// onto the rails, so a goal there was never reached and the walk went on for ever).</summary>
        public static System.Func<VillagerData, Vector3, Vector3> ReachableGoal;
        /// <summary>Fix pack 5: (villager, level) from VillagerBrain when a walker made no progress for a while
        /// (1: re-plan, 2: may squeeze through a fence, 3: gives the action up, 4+: nudged to free ground).</summary>
        public static System.Action<VillagerData, int> Stuck;

        sealed class Route
        {
            public Vector3 Goal;
            public readonly List<Vector3> Points = new List<Vector3>();
            public int Index;
            public int Frame;
            public float Time, LastMove, StraightUntil;
            public Vector3 LastPos;
            /// <summary>Fix pack 5: plan again soon although the goal did not move (end of a leg, after being stuck).</summary>
            public bool Replan;
        }

        const float Cell = 1.1f;
        const int MaxCells = 72;
        const float LegLength = 55f;
        const int PlansPerFrame = 3;

        static readonly Dictionary<int, Route> Routes = new Dictionary<int, Route>();
        static readonly List<Obstacle> Obstacles = new List<Obstacle>();
        static int _frame, _plannedThisFrame;
        static bool[] _blocked = new bool[MaxCells * MaxCells];
        static float[] _g = new float[MaxCells * MaxCells];
        static int[] _from = new int[MaxCells * MaxCells];
        static bool[] _closed = new bool[MaxCells * MaxCells];

        public static void Forget(int villagerId) => Routes.Remove(villagerId);
        /// <summary>Stage 29: every planned route is dropped (decks or the ground changed: plan again on the new world).</summary>
        public static void ForgetAll() => Routes.Clear();

        /// <summary>
        /// The point the villager should walk to now (a waypoint or the destination itself). Stage 20: steady
        /// routes: a moving goal (a partner, an animal) re-plans only when it moved more than 3 units or the route is
        /// two seconds old; a walker that makes no progress for a second and a half goes straight for a while (the
        /// crowd resolver slides it along), so nobody twitches between two plans or stays stuck.
        /// </summary>
        public static Vector3 Steer(VillagerData v, float planetRadius)
        {
            if (v == null) return Vector3.up;
            if (ObstacleProvider == null) return v.Destination;
            Vector3 goal = v.Destination;
            float dist = SphericalMath.ArcDistance(v.Position, goal, planetRadius);
            if (dist < 2.5f && (BarrierBetween == null || !BarrierBetween(v, v.Position, goal))) { Routes.Remove(v.Id); return goal; }
            float now = UnityEngine.Time.time;
            Routes.TryGetValue(v.Id, out var route);
            if (route != null && now < route.StraightUntil) return goal;
            if (route != null)
            {
                // stuck detection
                if (SphericalMath.ArcDistance(v.Position, route.LastPos, planetRadius) > 0.25f) { route.LastPos = v.Position; route.LastMove = now; }
                else if (now - route.LastMove > 1.5f)
                {
                    route.StraightUntil = now + 2.5f; route.LastMove = now; route.Points.Clear(); route.Index = 0;
                    // Fix pack 5: plan again right after the straight try. A route was re-planned only when its goal moved,
                    // so for a fixed goal (the stores, a bush, a grave) the walker went straight for ever after the first
                    // stuck second and stayed pressed against a fence or a wall
                    route.Replan = true; route.Time = now + 0.5f;
                    return goal;
                }
            }
            bool moved = route == null || SphericalMath.ArcDistance(route.Goal, goal, planetRadius) > 3f;
            bool old = route != null && now - route.Time > 2f && (route.Replan || SphericalMath.ArcDistance(route.Goal, goal, planetRadius) > 0.6f);   // Fix pack 5: Replan
            if (moved || old)
            {
                if (UnityEngine.Time.frameCount != _frame) { _frame = UnityEngine.Time.frameCount; _plannedThisFrame = 0; }
                if (_plannedThisFrame < PlansPerFrame)
                {
                    _plannedThisFrame++;
                    var fresh = Plan(v, goal, planetRadius);
                    fresh.Time = now;
                    fresh.LastPos = v.Position;
                    fresh.LastMove = now;
                    Routes[v.Id] = route = fresh;
                }
                else if (route == null) return goal;   // planned in a later frame; keep the old route meanwhile
            }
            while (route.Index < route.Points.Count && SphericalMath.ArcDistance(v.Position, route.Points[route.Index], planetRadius) < 1.0f) route.Index++;
            if (route.Index >= route.Points.Count)
            {
                if (route.Points.Count > 0 && dist > 3f) { route.Time = -100f; route.Replan = true; }   // end of a leg: plan the next one soon (Fix pack 5: also for a fixed goal)
                return goal;
            }
            return route.Points[route.Index];
        }

        static Route Plan(VillagerData v, Vector3 goal, float R)
        {
            var route = new Route { Goal = goal, Frame = UnityEngine.Time.frameCount };
            Vector3 start = v.Position.normalized;
            float total = SphericalMath.ArcDistance(start, goal, R);
            Vector3 legGoal = total > LegLength ? SphericalMath.MoveTowards(start, goal, LegLength / R) : goal.normalized;

            Obstacles.Clear();
            ObstacleProvider(v, Obstacles);
            if (Obstacles.Count == 0 && IsWater == null) return route;
            // Fix pack 5: a fence between the walker and the goal: this leg ends in front of its gate on the walker's side
            // and then goes straight through the middle of the gate. The grid route used to squeeze through the edge of the
            // opening, where the crowd resolver (a slightly different test) pushed the walker back behind the rails.
            bool viaGate = false;
            Vector3 gateFar = Vector3.zero;
            if (GateLeg(start, legGoal, R, out var gateNear, out gateFar, out bool atGate))
            {
                if (atGate) { route.Points.Add(gateFar); return route; }
                viaGate = true;
                legGoal = gateNear;
                total = SphericalMath.ArcDistance(start, legGoal, R);
            }
            Vector3 mid = (start + legGoal).normalized;
            SphericalMath.TangentBasis(mid, out var t1, out var t2);

            Vector2 ToLocal(Vector3 d) { Vector3 rel = (d.normalized - mid) * R; return new Vector2(Vector3.Dot(rel, t1), Vector3.Dot(rel, t2)); }
            Vector3 ToDir(Vector2 p) { float len = p.magnitude; if (len < 1e-5f) return mid; return SphericalMath.Rotate(mid, (t1 * p.x + t2 * p.y) / len, len / R); }
            // Stage 35 (report «застряють на краю пристані»): a path cell is water only when its centre and four points near its
            // corners are all water. A pier is 2.2 units wide and the cells 1.1: a pier at a slant had its cells marked as water
            // by their centres, the grid saw no way along it and the walker went straight into the edge.
            bool WaterCell35(Vector2 lo, int cx, int cy)
            {
                Vector2 cc = lo + new Vector2((cx + 0.5f) * Cell, (cy + 0.5f) * Cell);
                float qq = Cell * 0.32f;
                return IsWater(ToDir(cc)) && IsWater(ToDir(cc + new Vector2(qq, qq))) && IsWater(ToDir(cc + new Vector2(-qq, qq))) &&
                       IsWater(ToDir(cc + new Vector2(qq, -qq))) && IsWater(ToDir(cc + new Vector2(-qq, -qq)));
            }

            Vector2 a = ToLocal(start), b = ToLocal(legGoal);
            Vector2 extraMin = Vector2.Min(a, b), extraMax = Vector2.Max(a, b);
            // Stage 23: the grid must hold the whole fence the walker is inside (or the goal is inside) so the gate is on it
            foreach (var o in Obstacles)
                if (o.Ring > 0f && (SphericalMath.ArcDistance(start, o.Dir, R) < o.Ring + 1f || SphericalMath.ArcDistance(legGoal, o.Dir, R) < o.Ring + 1f))
                {
                    Vector2 oc = ToLocal(o.Dir);
                    float rr = o.Ring + 3f;
                    extraMin = Vector2.Min(extraMin, oc - new Vector2(rr, rr));
                    extraMax = Vector2.Max(extraMax, oc + new Vector2(rr, rr));
                }
            Vector2 min = Vector2.Min(extraMin, Vector2.Min(a, b) - new Vector2(16f, 16f)), max = Vector2.Max(extraMax, Vector2.Max(a, b) + new Vector2(16f, 16f));
            int w = Mathf.Clamp(Mathf.CeilToInt((max.x - min.x) / Cell), 4, MaxCells), h = Mathf.Clamp(Mathf.CeilToInt((max.y - min.y) / Cell), 4, MaxCells);
            Vector2 centre = (min + max) * 0.5f;
            min = centre - new Vector2(w, h) * (Cell * 0.5f);

            // blocked cells
            int n = w * h;
            for (int i = 0; i < n; i++) _blocked[i] = false;
            bool any = false;
            foreach (var o in Obstacles)
            {
                // Stage 23: solid circles (houses, trees, the fire), fence rings with a gate, houses with an open door
                Vector2 c = ToLocal(o.Dir);
                if (o.Half > 0f)
                {
                    // Stage 24: a square field with its fence
                    Vector2 ax = ToLocal(o.Axis) - c;
                    ax = ax.sqrMagnitude > 1e-6f ? ax.normalized : Vector2.up;
                    Vector2 px = new Vector2(ax.y, -ax.x);
                    float hh = o.Half + 0.35f, reach = hh * 1.42f;
                    int sx0 = Mathf.FloorToInt((c.x - reach - min.x) / Cell), sx1 = Mathf.FloorToInt((c.x + reach - min.x) / Cell);
                    int sy0 = Mathf.FloorToInt((c.y - reach - min.y) / Cell), sy1 = Mathf.FloorToInt((c.y + reach - min.y) / Cell);
                    for (int y = Mathf.Max(0, sy0); y <= Mathf.Min(h - 1, sy1); y++)
                        for (int x = Mathf.Max(0, sx0); x <= Mathf.Min(w - 1, sx1); x++)
                        {
                            Vector2 dv = min + new Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell) - c;
                            if (Mathf.Abs(Vector2.Dot(dv, ax)) > hh || Mathf.Abs(Vector2.Dot(dv, px)) > hh) continue;
                            _blocked[y * w + x] = true;
                            any = true;
                        }
                    continue;
                }
                bool ring = o.Ring > 0f;
                float r = (ring ? o.Ring + o.Radius : o.Radius) + 0.35f;
                float inner = ring ? Mathf.Max(0f, o.Ring - o.Radius - 0.35f) : 0f;
                bool hasGate = o.HasGate;
                Vector2 gate = Vector2.zero;
                if (hasGate)
                {
                    gate = ToLocal(o.Gate) - c;
                    if (gate.sqrMagnitude < 1e-6f) hasGate = false; else gate.Normalize();
                }
                int x0 = Mathf.FloorToInt((c.x - r - min.x) / Cell), x1 = Mathf.FloorToInt((c.x + r - min.x) / Cell);
                int y0 = Mathf.FloorToInt((c.y - r - min.y) / Cell), y1 = Mathf.FloorToInt((c.y + r - min.y) / Cell);
                for (int y = Mathf.Max(0, y0); y <= Mathf.Min(h - 1, y1); y++)
                    for (int x = Mathf.Max(0, x0); x <= Mathf.Min(w - 1, x1); x++)
                    {
                        Vector2 cc = min + new Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell);
                        Vector2 dv = cc - c;
                        float d2 = dv.sqrMagnitude;
                        if (d2 > r * r) continue;
                        if (ring && d2 < inner * inner) continue;   // inside the fence: free ground
                        if (hasGate)
                        {
                            float dl = Mathf.Sqrt(d2);
                            if (!ring && dl < 0.6f) continue;   // the middle of the house the walker goes into
                            if (dl > 1e-4f && Vector2.Dot(dv / dl, gate) >= o.GateCos) continue;   // the gate / the open door
                        }
                        _blocked[y * w + x] = true;
                        any = true;
                    }
            }
            if (IsWater != null)
                for (int y = 0; y < h; y += 1)
                    for (int x = 0; x < w; x += 1)
                    {
                        if (_blocked[y * w + x] || (x & 1) == 1 || (y & 1) == 1) continue;   // every 2x2 block sampled once (cheap)
                        if (IsWater(ToDir(min + new Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell))))
                        {
                            // Stage 28: near water every cell of the block is tested on its own: a narrow footbridge or the edge of
                            // a deck (2 units wide) used to fall into a blocked block, so the houses of a village on stilts and its
                            // pier could not be reached
                            any = true;
                            if (WaterCell35(min, x, y)) _blocked[y * w + x] = true;   // Stage 35: only a cell that is water all over
                            if (x + 1 < w && WaterCell35(min, x + 1, y)) _blocked[y * w + x + 1] = true;
                            if (y + 1 < h && WaterCell35(min, x, y + 1)) _blocked[(y + 1) * w + x] = true;
                            if (x + 1 < w && y + 1 < h && WaterCell35(min, x + 1, y + 1)) _blocked[(y + 1) * w + x + 1] = true;
                        }
                    }
            int sx = Mathf.Clamp((int)((a.x - min.x) / Cell), 0, w - 1), sy = Mathf.Clamp((int)((a.y - min.y) / Cell), 0, h - 1);
            int gx = Mathf.Clamp((int)((b.x - min.x) / Cell), 0, w - 1), gy = Mathf.Clamp((int)((b.y - min.y) / Cell), 0, h - 1);
            _blocked[sy * w + sx] = false;
            _blocked[gy * w + gx] = false;
            if (!any || LineFree(sx, sy, gx, gy, w))
            {
                EndLeg(route, viaGate, legGoal, gateFar, total);   // Fix pack 5
                return route;
            }

            // A* on the grid
            for (int i = 0; i < n; i++) { _g[i] = float.MaxValue; _from[i] = -1; _closed[i] = false; }
            var open = new List<int>(64);
            int s0 = sy * w + sx, goalIdx = gy * w + gx;
            _g[s0] = 0f;
            open.Add(s0);
            int found = -1, guard = 0;
            while (open.Count > 0 && guard++ < 7000)
            {
                int bi = 0;
                float bf = float.MaxValue;
                for (int i = 0; i < open.Count; i++)
                {
                    int id = open[i];
                    int ix = id % w, iy = id / w;
                    float f = _g[id] + Mathf.Sqrt((ix - gx) * (ix - gx) + (iy - gy) * (iy - gy));
                    if (f < bf) { bf = f; bi = i; }
                }
                int cur = open[bi];
                open.RemoveAt(bi);
                if (cur == goalIdx) { found = cur; break; }
                if (_closed[cur]) continue;
                _closed[cur] = true;
                int cx = cur % w, cy = cur / w;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = cx + dx, ny = cy + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int ni = ny * w + nx;
                        if (_blocked[ni] || _closed[ni]) continue;
                        if (dx != 0 && dy != 0 && (_blocked[cy * w + nx] || _blocked[ny * w + cx])) continue;   // no corner cutting
                        float ng = _g[cur] + (dx != 0 && dy != 0 ? 1.414f : 1f);
                        if (ng >= _g[ni]) continue;
                        _g[ni] = ng;
                        _from[ni] = cur;
                        open.Add(ni);
                    }
            }
            if (found < 0)
            {
                // Stage 23: no way on the grid: at least go through the gate of a fence that stands between them
                foreach (var o in Obstacles)
                {
                    if (o.Ring <= 0f || !o.HasGate) continue;
                    bool inA = SphericalMath.ArcDistance(start, o.Dir, R) < o.Ring, inB = SphericalMath.ArcDistance(legGoal, o.Dir, R) < o.Ring;
                    if (inA == inB) continue;
                    Vector3 up = o.Dir.normalized;
                    Vector3 t = SphericalMath.ProjectTangent(o.Gate - up, up, t1);
                    Vector3 outside = SphericalMath.Rotate(up, t, (o.Ring + 1.4f) / R);
                    Vector3 inside = SphericalMath.Rotate(up, t, Mathf.Max(0.5f, o.Ring - 1.4f) / R);
                    route.Points.Add(inA ? inside : outside);
                    route.Points.Add(inA ? outside : inside);
                    break;
                }
                if (viaGate) { route.Points.Add(legGoal); route.Points.Add(gateFar); }   // Fix pack 5: still through the gate
                return route;   // otherwise walk straight: the crowd resolver keeps the walker off walls and fences
            }

            // back-track and smooth by line of sight
            var cells = new List<int>();
            for (int c = found; c >= 0; c = _from[c]) cells.Add(c);
            cells.Reverse();
            int anchor = 0;
            for (int i = 2; i < cells.Count; i++)
            {
                if (LineFree(cells[anchor] % w, cells[anchor] / w, cells[i] % w, cells[i] / w, w)) continue;
                anchor = i - 1;
                route.Points.Add(ToDir(min + new Vector2((cells[anchor] % w + 0.5f) * Cell, (cells[anchor] / w + 0.5f) * Cell)));
            }
            EndLeg(route, viaGate, legGoal, gateFar, total);   // Fix pack 5
            return route;
        }

        /// <summary>Fix pack 5: the last points of a leg: the end of a long leg, or the two points in front of and behind a gate.</summary>
        static void EndLeg(Route route, bool viaGate, Vector3 legGoal, Vector3 gateFar, float total)
        {
            if (viaGate) { route.Points.Add(legGoal); route.Points.Add(gateFar); }
            else if (total > LegLength) route.Points.Add(legGoal);
        }

        /// <summary>Fix pack 5: points on the axis of a fence's gate, 1.4 units inside and outside the rails.</summary>
        public static void GatePoints(in Obstacle o, float R, out Vector3 inside, out Vector3 outside)
        {
            Vector3 up = o.Dir.normalized;
            SphericalMath.TangentBasis(up, out var b1, out _);
            Vector3 t = SphericalMath.ProjectTangent(o.Gate - up, up, b1);
            outside = SphericalMath.Rotate(up, t, (o.Ring + 1.4f) / R);
            inside = SphericalMath.Rotate(up, t, Mathf.Max(0.5f, o.Ring - 1.4f) / R);
        }

        /// <summary>Fix pack 5: p lies in the opening of the gate (same cone test as the crowd resolver).</summary>
        static bool InGateCone(Vector3 p, in Obstacle o)
        {
            Vector3 up = o.Dir.normalized;
            Vector3 a = Vector3.ProjectOnPlane(p - up, up), g = Vector3.ProjectOnPlane(o.Gate - up, up);
            if (a.sqrMagnitude < 1e-14f || g.sqrMagnitude < 1e-14f) return true;
            return Vector3.Dot(a.normalized, g.normalized) >= o.GateCos;
        }

        /// <summary>
        /// Fix pack 5: the first fence with a gate between start and goal (the one the walker is in first, then the one
        /// the goal is in): near = the gate point on the walker's side, far = the one on the other side. atGate: the
        /// walker already stands at the gate or in its opening, so it only has to walk through.
        /// </summary>
        static bool GateLeg(Vector3 start, Vector3 goal, float R, out Vector3 near, out Vector3 far, out bool atGate)
        {
            near = far = Vector3.zero;
            atGate = false;
            for (int pass = 0; pass < 2; pass++)
                foreach (var o in Obstacles)
                {
                    if (o.Ring <= 0f || !o.HasGate) continue;
                    float ds = SphericalMath.ArcDistance(start, o.Dir, R);
                    bool inA = ds < o.Ring, inB = SphericalMath.ArcDistance(goal, o.Dir, R) < o.Ring;
                    if (inA == inB || (pass == 0) != inA) continue;
                    GatePoints(o, R, out var gIn, out var gOut);
                    near = inA ? gIn : gOut;
                    far = inA ? gOut : gIn;
                    atGate = SphericalMath.ArcDistance(start, near, R) < 1.0f || (Mathf.Abs(ds - o.Ring) < 1.5f && InGateCone(start, o));
                    return true;
                }
            return false;
        }

        /// <summary>Bresenham walk over the grid: true when no blocked cell lies on the line.</summary>
        static bool LineFree(int x0, int y0, int x1, int y1, int w)
        {
            int dx = Mathf.Abs(x1 - x0), dy = -Mathf.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
            int guard = 0;
            while (guard++ < 400)
            {
                if (_blocked[y0 * w + x0]) return false;
                if (x0 == x1 && y0 == y1) return true;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
            return true;
        }
    }
}
