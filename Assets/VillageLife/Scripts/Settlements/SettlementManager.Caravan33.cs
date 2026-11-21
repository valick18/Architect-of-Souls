using System.Collections.Generic;
using UnityEngine;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 33 (report «поселенці везуть караван через воду»): a caravan went along the great circle from camp to camp,
    /// straight over lakes and bays. Now each leg is checked for water every 1.5 units; where the straight line crosses
    /// water, a turn is put to one side of the middle (wider and wider, both sides), and each half is planned the same way
    /// (up to three levels). The carts go from turn to turn and face the next one. Old saves get their way on the first
    /// tick. When no way by land is found (an island) the caravan keeps the straight line as before.
    /// </summary>
    public sealed partial class SettlementManager
    {
        void PlanRoute33(Caravan c)
        {
            if (c.Route33 == null) c.Route33 = new List<Vector3>();
            c.Route33.Clear();
            float R = _planet.Data.Radius;
            c.Route33.Add(c.Start);
            c.ByBoat34 = false;
            if (!LandLine33(c.Start, c.End))
            {
                var via = Detour33(c.Start, c.End, 0);
                float straight = SphericalMath.ArcDistance(c.Start, c.End, R), around = 0f;
                if (via != null)
                {
                    Vector3 prev = c.Start;
                    foreach (var w in via) { around += SphericalMath.ArcDistance(prev, w, R); prev = w; }
                    around += SphericalMath.ArcDistance(prev, c.End, R);
                }
                // Stage 34 (report «замість каравану пливе човен»): no way by land, or a very long one: the goods go by boat across
                // the water and are carried in baskets from the shore
                if (via != null && around < straight * 2.2f) c.Route33.AddRange(via);
                else c.ByBoat34 = true;
            }
            c.Route33.Add(c.End);
            float len = 0f;
            for (int i = 1; i < c.Route33.Count; i++) len += SphericalMath.ArcDistance(c.Route33[i - 1], c.Route33[i], R);
            c.Distance = Mathf.Max(0.01f, len);
            c.Heading33 = c.Route33.Count > 1 ? c.Route33[1] : c.End;
        }

        bool LandLine33(Vector3 a, Vector3 b)
        {
            float R = _planet.Data.Radius;
            float d = SphericalMath.ArcDistance(a, b, R);
            int n = Mathf.Clamp(Mathf.CeilToInt(d / 1.5f), 2, 400);
            for (int i = 1; i < n; i++)
                if (_planet.Data.IsWater(Vector3.Slerp(a, b, i / (float)n).normalized)) return false;
            return true;
        }

        List<Vector3> Detour33(Vector3 a, Vector3 b, int depth)
        {
            if (depth > 2) return null;
            float R = _planet.Data.Radius;
            float d = SphericalMath.ArcDistance(a, b, R);
            Vector3 mid = Vector3.Slerp(a, b, 0.5f).normalized;
            Vector3 dir = Vector3.ProjectOnPlane(b - a, mid);
            if (dir.sqrMagnitude < 1e-12f) return null;
            Vector3 side = Vector3.Cross(mid, dir.normalized).normalized;
            for (int k = 1; k <= 7; k++)
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    float off = d * 0.16f * k + 4f;
                    Vector3 p = (mid + side * (sgn * off / R)).normalized;
                    if (_planet.Data.IsWater(p)) continue;
                    List<Vector3> left = null, right = null;
                    if (!LandLine33(a, p)) { left = Detour33(a, p, depth + 1); if (left == null) continue; }
                    if (!LandLine33(p, b)) { right = Detour33(p, b, depth + 1); if (right == null) continue; }
                    var route = new List<Vector3>();
                    if (left != null) route.AddRange(left);
                    route.Add(p);
                    if (right != null) route.AddRange(right);
                    return route;
                }
            return null;
        }

        Vector3 RoutePoint33(Caravan c, float travelled)
        {
            if (c.Route33 == null || c.Route33.Count < 2) PlanRoute33(c);
            float R = _planet.Data.Radius;
            for (int i = 1; i < c.Route33.Count; i++)
            {
                float seg = SphericalMath.ArcDistance(c.Route33[i - 1], c.Route33[i], R);
                if (travelled <= seg || i == c.Route33.Count - 1)
                {
                    c.Heading33 = c.Route33[i];
                    return SphericalMath.MoveTowards(c.Route33[i - 1], c.Route33[i], Mathf.Min(travelled, seg) / R);
                }
                travelled -= seg;
            }
            return c.End;
        }
    }
}
