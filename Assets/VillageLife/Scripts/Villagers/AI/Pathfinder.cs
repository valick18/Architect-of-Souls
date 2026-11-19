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
        public struct Obstacle { public Vector3 Dir; public float Radius; }

        /// <summary>(villager, list to fill): circles that block the way for this walker (its own goal excluded).</summary>
        public static System.Action<VillagerData, List<Obstacle>> ObstacleProvider;
        public static System.Func<Vector3, bool> IsWater;

        sealed class Route
        {
            public Vector3 Goal;
            public readonly List<Vector3> Points = new List<Vector3>();
            public int Index;
            public int Frame;
            public float Time, LastMove, StraightUntil;
            public Vector3 LastPos;
        }

        const float Cell = 1.1f;
        const int MaxCells = 56;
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
            if (dist < 2.5f) { Routes.Remove(v.Id); return goal; }
            float now = UnityEngine.Time.time;
            Routes.TryGetValue(v.Id, out var route);
            if (route != null && now < route.StraightUntil) return goal;
            if (route != null)
            {
                // stuck detection
                if (SphericalMath.ArcDistance(v.Position, route.LastPos, planetRadius) > 0.25f) { route.LastPos = v.Position; route.LastMove = now; }
                else if (now - route.LastMove > 1.5f) { route.StraightUntil = now + 2.5f; route.LastMove = now; route.Points.Clear(); route.Index = 0; return goal; }
            }
            bool moved = route == null || SphericalMath.ArcDistance(route.Goal, goal, planetRadius) > 3f;
            bool old = route != null && now - route.Time > 2f && SphericalMath.ArcDistance(route.Goal, goal, planetRadius) > 0.6f;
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
                if (route.Points.Count > 0 && dist > 3f) route.Time = -100f;   // end of a leg: plan the next one soon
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
            Vector3 mid = (start + legGoal).normalized;
            SphericalMath.TangentBasis(mid, out var t1, out var t2);

            Obstacles.Clear();
            ObstacleProvider(v, Obstacles);
            if (Obstacles.Count == 0 && IsWater == null) return route;

            Vector2 ToLocal(Vector3 d) { Vector3 rel = (d.normalized - mid) * R; return new Vector2(Vector3.Dot(rel, t1), Vector3.Dot(rel, t2)); }
            Vector3 ToDir(Vector2 p) { float len = p.magnitude; if (len < 1e-5f) return mid; return SphericalMath.Rotate(mid, (t1 * p.x + t2 * p.y) / len, len / R); }

            Vector2 a = ToLocal(start), b = ToLocal(legGoal);
            Vector2 min = Vector2.Min(a, b) - new Vector2(12f, 12f), max = Vector2.Max(a, b) + new Vector2(12f, 12f);
            int w = Mathf.Clamp(Mathf.CeilToInt((max.x - min.x) / Cell), 4, MaxCells), h = Mathf.Clamp(Mathf.CeilToInt((max.y - min.y) / Cell), 4, MaxCells);
            Vector2 centre = (min + max) * 0.5f;
            min = centre - new Vector2(w, h) * (Cell * 0.5f);

            // blocked cells
            int n = w * h;
            for (int i = 0; i < n; i++) _blocked[i] = false;
            bool any = false;
            foreach (var o in Obstacles)
            {
                Vector2 c = ToLocal(o.Dir);
                float r = o.Radius + 0.35f;
                int x0 = Mathf.FloorToInt((c.x - r - min.x) / Cell), x1 = Mathf.FloorToInt((c.x + r - min.x) / Cell);
                int y0 = Mathf.FloorToInt((c.y - r - min.y) / Cell), y1 = Mathf.FloorToInt((c.y + r - min.y) / Cell);
                for (int y = Mathf.Max(0, y0); y <= Mathf.Min(h - 1, y1); y++)
                    for (int x = Mathf.Max(0, x0); x <= Mathf.Min(w - 1, x1); x++)
                    {
                        Vector2 cc = min + new Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell);
                        if ((cc - c).sqrMagnitude <= r * r) { _blocked[y * w + x] = true; any = true; }
                    }
            }
            if (IsWater != null)
                for (int y = 0; y < h; y += 1)
                    for (int x = 0; x < w; x += 1)
                    {
                        if (_blocked[y * w + x] || (x & 1) == 1 || (y & 1) == 1) continue;   // every 2x2 block sampled once (cheap), the block is filled
                        if (IsWater(ToDir(min + new Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell))))
                        {
                            _blocked[y * w + x] = true; any = true;
                            if (x + 1 < w) _blocked[y * w + x + 1] = true;
                            if (y + 1 < h) _blocked[(y + 1) * w + x] = true;
                            if (x + 1 < w && y + 1 < h) _blocked[(y + 1) * w + x + 1] = true;
                        }
                    }
            int sx = Mathf.Clamp((int)((a.x - min.x) / Cell), 0, w - 1), sy = Mathf.Clamp((int)((a.y - min.y) / Cell), 0, h - 1);
            int gx = Mathf.Clamp((int)((b.x - min.x) / Cell), 0, w - 1), gy = Mathf.Clamp((int)((b.y - min.y) / Cell), 0, h - 1);
            _blocked[sy * w + sx] = false;
            _blocked[gy * w + gx] = false;
            if (!any || LineFree(sx, sy, gx, gy, w))
            {
                if (total > LegLength) route.Points.Add(legGoal);
                return route;
            }

            // A* on the grid
            for (int i = 0; i < n; i++) { _g[i] = float.MaxValue; _from[i] = -1; _closed[i] = false; }
            var open = new List<int>(64);
            int s0 = sy * w + sx, goalIdx = gy * w + gx;
            _g[s0] = 0f;
            open.Add(s0);
            int found = -1, guard = 0;
            while (open.Count > 0 && guard++ < 4000)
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
            if (found < 0) return route;   // no way found: walk straight, the crowd resolver slides along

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
            if (total > LegLength) route.Points.Add(legGoal);
            return route;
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
