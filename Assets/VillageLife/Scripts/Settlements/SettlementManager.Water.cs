using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 24: villages on the water. A settlement founded over shallow water (up to MaxStiltDepth deep, near a
    /// shore) stands on a round deck on stilts round the fire, with a pier to the shore; every house built over the
    /// water gets its own deck and a footbridge to the square. Decks and piers count as land for walking and building
    /// (Walkways), fields, pens, wells and mills stay on the shore.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float MaxStiltDepth = 7f, WaterDeckRadius = 8f, MaxShoreDistance = 45f;
        readonly Dictionary<int, GameObject> _deckViews = new Dictionary<int, GameObject>();

        float DeckHeight(Vector3 dir) => Mathf.Max(0f, _planet.Data.WaterLevelAt(dir)) + 0.34f;

        /// <summary>Nearest dry ground (ignoring decks) within maxDistance.</summary>
        bool NearestRawLand(Vector3 from, float maxDistance, out Vector3 land)
        {
            var pd = _planet.Data;
            land = from;
            if (!pd.IsWaterRaw(from)) return true;
            SphericalMath.TangentBasis(from, out var t1, out var t2);
            for (float r = 1.5f; r <= maxDistance; r += 1.5f)
                for (int k = 0; k < 32; k++)
                {
                    float a = k * Mathf.PI * 2f / 32f;
                    Vector3 d = SphericalMath.Rotate(from, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / pd.Radius);
                    if (!pd.IsWaterRaw(d)) { land = d; return true; }
                }
            return false;
        }

        /// <summary>Stage 40: dry ground with land all round it (most of 12 points at 5 and at 11 units are land).</summary>
        bool Mainland40(Vector3 d)
        {
            var pd = _planet.Data;
            if (pd.IsWaterRaw(d)) return false;
            SphericalMath.TangentBasis(d, out var t1, out var t2);
            int nearLand = 0, farLand = 0;
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI / 6f;
                Vector3 dir = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
                if (!pd.IsWaterRaw(SphericalMath.Rotate(d, dir, 5f / pd.Radius))) nearLand++;
                if (!pd.IsWaterRaw(SphericalMath.Rotate(d, dir, 11f / pd.Radius))) farLand++;
            }
            return nearLand >= 6 && farLand >= 5 && nearLand + farLand >= 16;
        }

        /// <summary>Stage 40: the nearest dry point of real land (Mainland40) within maxDistance.</summary>
        bool NearestMainland40(Vector3 from, float maxDistance, out Vector3 land)
        {
            var pd = _planet.Data;
            land = Vector3.zero;
            SphericalMath.TangentBasis(from, out var t1, out var t2);
            for (float r = 1.5f; r <= maxDistance; r += 1.5f)
                for (int k = 0; k < 48; k++)
                {
                    float a = k * Mathf.PI * 2f / 48f;
                    Vector3 d = SphericalMath.Rotate(from, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / pd.Radius);
                    if (pd.IsWaterRaw(d) || !Mainland40(d)) continue;
                    land = d;
                    return true;
                }
            return false;
        }

        /// <summary>Stage 71 (report 143720): only lightweight residential/harbor timber buildings may stand on water stilts — never mines, quarries, wells, castles, or factories!</summary>
        public static bool AllowedOnWater(BuildingType t) =>
            t == BuildingType.Hut || t == BuildingType.Storehouse || t == BuildingType.Tavern ||
            t == BuildingType.Workshop || t == BuildingType.Shipyard;

        /// <summary>Re-registers the decks and piers of a settlement and rebuilds their models (also supports coastal stilt buildings on shallow water).</summary>
        void BuildWalkways(SettlementData s)
        {
            Walkways.RemoveOwner(s.Id);
            if (_deckViews.TryGetValue(s.Id, out var old) && old != null) Destroy(old);
            _deckViews.Remove(s.Id);
            var pd = _planet.Data;
            float R = pd.Radius;

            // Stage 71: even land settlements can expand onto shallow coastal water on wooden stilts!
            var homes = new List<BuildingData>();
            foreach (var b in s.Buildings)
                if (b != null && pd.IsWaterRaw(b.Position)) homes.Add(b);

            if (!s.OnWater && homes.Count == 0) return;

            float h = DeckHeight(s.Center);
            Vector3 pierStart = Vector3.zero, pierEnd = Vector3.zero;
            if (s.OnWater)
            {
                Walkways.AddDeck(s.Id, s.Center, WaterDeckRadius, h);
                if ((s.WaterShore.sqrMagnitude < 0.5f || !Mainland40(s.WaterShore)) && NearestMainland40(s.Center, MaxShoreDistance + 30f, out var main40)) s.WaterShore = main40;
                if (s.WaterShore.sqrMagnitude < 0.5f && NearestRawLand(s.Center, MaxShoreDistance + 10f, out var shore)) s.WaterShore = shore;
                if (s.WaterShore.sqrMagnitude > 0.5f)
                {
                    pierStart = SphericalMath.MoveTowards(s.Center, s.WaterShore, (WaterDeckRadius - 1f) / R);
                    pierEnd = SphericalMath.MoveTowards(s.WaterShore, s.Center, -2.5f / R);   // a little onto the land
                    Walkways.AddPier(s.Id, pierStart, pierEnd, 1.1f, h);
                }
            }

            var coastalAnchors = new List<Vector3>(homes.Count);
            var anchorDeckRadii = new List<float>(homes.Count);
            var connected = new List<Vector3>();
            var connectedRadii = new List<float>();
            if (s.OnWater) { connected.Add(s.Center); connectedRadii.Add(WaterDeckRadius); }

            // Stage 82 (report 091348): sort stilt homes by distance to dry shore / village center so closer-to-shore
            // houses connect first and outer houses chain cleanly to them instead of running bridges THROUGH other houses!
            homes.Sort((a, b) =>
            {
                float da = SphericalMath.ArcDistance(a.Position, s.Center, R);
                float db = SphericalMath.ArcDistance(b.Position, s.Center, R);
                return da.CompareTo(db);
            });

            // Helper: checks if a walkway segment [pA, pB] cuts through any OTHER building in the settlement
            BuildingData FindWalkwayBlocker82(BuildingData selfB, Vector3 pA, Vector3 pB, Vector3 ignorePos)
            {
                float segLen = SphericalMath.ArcDistance(pA, pB, R);
                if (segLen < 1f) return null;
                int samples = Mathf.Clamp(Mathf.CeilToInt(segLen / 1.4f), 3, 18);
                for (int si = 1; si < samples; si++)
                {
                    float t = si / (float)samples;
                    Vector3 pt = Vector3.Slerp(pA.normalized, pB.normalized, t).normalized;
                    for (int bi = 0; bi < s.Buildings.Count; bi++)
                    {
                        var ob = s.Buildings[bi];
                        if (ob == null || ob == selfB || ob.Burned) continue;
                        if (ignorePos.sqrMagnitude > 0.5f && SphericalMath.ArcDistance(ob.Position, ignorePos, R) < 1.2f) continue;
                        float clearance = BuildingCatalog.Footprint(ob.Type) + 1.45f;
                        if (SphericalMath.ArcDistance(pt, ob.Position, R) < clearance)
                            return ob;
                    }
                }
                return null;
            }

            // Stage 71 + 82: connect coastal stilt houses via clean house-to-house bridges or shore (never cutting through another building!)
            for (int i = 0; i < homes.Count; i++)
            {
                var b = homes[i];
                float foot = BuildingCatalog.Footprint(b.Type);
                float bh = s.OnWater ? h : DeckHeight(b.Position);
                float myDeckR = foot + 1.55f;
                Walkways.AddDeck(s.Id, b.Position, myDeckR, bh);

                Vector3 bestAnchor = s.Center;
                float bestDist = SphericalMath.ArcDistance(b.Position, s.Center, R);
                float bestAnchorDeckR = s.OnWater ? WaterDeckRadius : 0f;
                if (!s.OnWater)
                {
                    // Stage 73 + 82: walk from stilt house towards village center, or scan 24 shore directions for a clear unobstructed shore!
                    bool foundShore = false;
                    float totalToVillage = Mathf.Min(36f, bestDist);
                    for (float step = 2.0f; step <= totalToVillage; step += 1.0f)
                    {
                        Vector3 d = SphericalMath.MoveTowards(b.Position, s.Center, step / R);
                        if (!pd.IsWaterRaw(d) && pd.ElevationAt(d) > 0.12f)
                        {
                            Vector3 cand = SphericalMath.MoveTowards(d, s.Center, Mathf.Min(1.8f, Mathf.Max(0f, totalToVillage - step)) / R);
                            if (FindWalkwayBlocker82(b, b.Position, cand, Vector3.zero) == null)
                            {
                                bestAnchor = cand;
                                bestDist = step + 1.8f;
                                foundShore = true;
                            }
                            break;
                        }
                    }
                    if (!foundShore)
                    {
                        // Scan radially around the stilt house for nearest unobstructed dry shore point
                        SphericalMath.TangentBasis(b.Position, out var st1, out var st2);
                        float bestClearDist = float.MaxValue;
                        for (float r = 2.5f; r <= 24f && bestClearDist > r; r += 1.8f)
                        {
                            for (int k = 0; k < 24; k++)
                            {
                                float ang = k * Mathf.PI * 2f / 24f;
                                Vector3 cand = SphericalMath.Rotate(b.Position, st1 * Mathf.Cos(ang) + st2 * Mathf.Sin(ang), r / R);
                                if (pd.IsWaterRaw(cand) || pd.ElevationAt(cand) <= 0.10f) continue;
                                Vector3 shoreIn = SphericalMath.Rotate(b.Position, st1 * Mathf.Cos(ang) + st2 * Mathf.Sin(ang), (r + 1.2f) / R);
                                if (pd.IsWaterRaw(shoreIn)) shoreIn = cand;
                                if (FindWalkwayBlocker82(b, b.Position, shoreIn, Vector3.zero) != null) continue;
                                bestClearDist = r + 1.2f;
                                bestAnchor = shoreIn;
                                bestDist = bestClearDist;
                                foundShore = true;
                                break;
                            }
                        }
                    }
                    if (!foundShore && NearestRawLand(b.Position, 24f, out var shorePt))
                    {
                        bestAnchor = SphericalMath.MoveTowards(shorePt, s.Center, 1.5f / R);
                        bestDist = SphericalMath.ArcDistance(b.Position, bestAnchor, R);
                    }
                }
                // Check if another already-connected stilt deck is closer (or avoids a blocker!) — bridge house-to-house cleanly
                bool currentBlocked = FindWalkwayBlocker82(b, b.Position, bestAnchor, bestAnchorDeckR > 0f ? bestAnchor : Vector3.zero) != null;
                for (int j = 0; j < connected.Count; j++)
                {
                    float dj = SphericalMath.ArcDistance(b.Position, connected[j], R);
                    if (dj > 24f) continue;
                    bool candBlocked = FindWalkwayBlocker82(b, b.Position, connected[j], connected[j]) != null;
                    if (candBlocked) continue;
                    if (currentBlocked || dj < bestDist * 0.92f)
                    {
                        bestDist = dj;
                        bestAnchor = connected[j];
                        bestAnchorDeckR = connectedRadii[j];
                        currentBlocked = false;
                    }
                }
                // Final safety: if still blocked by an intermediate stilt building, connect directly to that blocker's deck!
                var finalBlocker = FindWalkwayBlocker82(b, b.Position, bestAnchor, bestAnchorDeckR > 0f ? bestAnchor : Vector3.zero);
                if (finalBlocker != null && pd.IsWaterRaw(finalBlocker.Position))
                {
                    bestAnchor = finalBlocker.Position;
                    bestAnchorDeckR = BuildingCatalog.Footprint(finalBlocker.Type) + 1.45f;
                }
                coastalAnchors.Add(bestAnchor);
                anchorDeckRadii.Add(bestAnchorDeckR);
                connected.Add(b.Position);
                connectedRadii.Add(myDeckR);
                Walkways.AddPier(s.Id, b.Position, bestAnchor, 1.45f, bh);
            }

            if (!_roots.TryGetValue(s.Id, out var root) || root == null) return;
            var go = new GameObject("Decks");
            go.transform.SetParent(root.transform, false);
            _deckViews[s.Id] = go;
            var plank = MaterialFactory.Get(new Color(0.62f, 0.45f, 0.27f));
            var post = MaterialFactory.Get(new Color(0.36f, 0.24f, 0.14f));
            if (s.OnWater)
            {
                DeckModel(go.transform, s.Center, WaterDeckRadius, h, plank, post);
                if (pierEnd.sqrMagnitude > 0.5f) PierModel(go.transform, pierStart, pierEnd, 2.3f, h, plank, post);
            }
            for (int i = 0; i < homes.Count; i++)
            {
                var b = homes[i];
                float bh = s.OnWater ? h : DeckHeight(b.Position);
                float deckR = BuildingCatalog.Footprint(b.Type) + 1.45f;
                DeckModel(go.transform, b.Position, deckR, bh, plank, post);
                // Stage 74 + 82: trim pier ends to the deck rims so wooden bridge planks NEVER slice inside any house!
                float pierDist = SphericalMath.ArcDistance(b.Position, coastalAnchors[i], R);
                float endDeckR = anchorDeckRadii[i];
                if (s.OnWater || pierDist > deckR + endDeckR + 1.2f)
                {
                    float trimA = Mathf.Max(0f, deckR - 0.55f);
                    float trimB = endDeckR > 0f ? Mathf.Max(0f, endDeckR - 0.55f) : 0f;
                    if (pierDist > trimA + trimB + 0.8f)
                    {
                        Vector3 pStart = SphericalMath.MoveTowards(b.Position, coastalAnchors[i], trimA / R);
                        Vector3 pEnd = trimB > 0f ? SphericalMath.MoveTowards(coastalAnchors[i], b.Position, trimB / R) : coastalAnchors[i];
                        PierModel(go.transform, pStart, pEnd, 2.2f, bh, plank, post);
                    }
                }
            }
        }

        void DeckModel(Transform parent, Vector3 center, float radius, float h, Material plank, Material post)
        {
            var pd = _planet.Data;
            float R = pd.Radius;
            Vector3 up = center.normalized;
            SphericalMath.TangentBasis(up, out var t1, out var t2);
            var deck = PrimitiveFactory.Create("Deck", PrimitiveType.Cylinder, parent, Vector3.zero, new Vector3(radius * 2f, 0.06f, radius * 2f), plank);
            deck.transform.SetPositionAndRotation(_planet.Center + up * (R + h - 0.06f), Quaternion.LookRotation(t1, up));
            // Outer dark wooden rim ring for crisp board silhouette
            var rim = PrimitiveFactory.Create("DeckRim", PrimitiveType.Cylinder, parent, Vector3.zero, new Vector3(radius * 2.04f, 0.045f, radius * 2.04f), post);
            rim.transform.SetPositionAndRotation(_planet.Center + up * (R + h - 0.09f), Quaternion.LookRotation(t1, up));
            int n = Mathf.Clamp(Mathf.RoundToInt(radius * 1.2f), 6, 14);
            for (int i = 0; i <= n; i++)
            {
                Vector3 d = i == n ? up : SphericalMath.Rotate(up, t1 * Mathf.Cos(i * Mathf.PI * 2f / n) + t2 * Mathf.Sin(i * Mathf.PI * 2f / n), (radius - 0.4f) / R);
                Stilt(parent, d, h, post);
            }
        }

        void PierModel(Transform parent, Vector3 a, Vector3 b, float width, float h, Material plank, Material post)
        {
            var pd = _planet.Data;
            float R = pd.Radius;
            float len = SphericalMath.ArcDistance(a, b, R);
            if (len < 1f) return;
            // Stage 71 + 73 + 74 + 81: smooth continuous wooden plank ramp whose side beams & stilts follow the exact same slope (never detached!)
            var plankAlt = MaterialFactory.Get(new Color(0.50f, 0.35f, 0.21f));
            float endH = pd.IsWaterRaw(b.normalized) ? h : pd.ElevationAt(b.normalized) + 0.02f;
            int plankCount = Mathf.Clamp(Mathf.CeilToInt(len / 0.38f), 5, 80);
            float SampleDeckH(float tt)
            {
                tt = Mathf.Clamp01(tt);
                Vector3 dd = Vector3.Slerp(a.normalized, b.normalized, tt).normalized;
                float gH = pd.IsWaterRaw(dd) ? h : pd.ElevationAt(dd);
                float rH = Mathf.Lerp(h, endH, tt);
                return pd.IsWaterRaw(dd) ? Mathf.Max(h, rH) : Mathf.Max(rH, gH + 0.02f);
            }
            for (int i = 0; i < plankCount; i++)
            {
                float t0 = (float)i / plankCount;
                float t = (i + 0.5f) / plankCount;
                float t1 = (float)(i + 1) / plankCount;
                Vector3 d0 = Vector3.Slerp(a.normalized, b.normalized, t0).normalized;
                Vector3 d = Vector3.Slerp(a.normalized, b.normalized, t).normalized;
                Vector3 d1 = Vector3.Slerp(a.normalized, b.normalized, t1).normalized;
                float y0 = SampleDeckH(t0), y = SampleDeckH(t), y1 = SampleDeckH(t1);
                Vector3 p0 = _planet.Center + d0 * (R + y0);
                Vector3 p1 = _planet.Center + d1 * (R + y1);
                Vector3 slopeFwd = p1 - p0;
                if (slopeFwd.sqrMagnitude < 1e-6f) continue;
                Vector3 upN = d;
                if (!pd.IsWaterRaw(d) && _planet.TryGetGround(d, out _, out var gn)) upN = Vector3.Slerp(d, gn, 0.55f).normalized;
                Quaternion rot = Quaternion.LookRotation(slopeFwd.normalized, upN);
                float segL = Mathf.Clamp(slopeFwd.magnitude + 0.06f, 0.38f, 0.65f);
                var slat = PrimitiveFactory.Create("PierPlank", PrimitiveType.Cube, parent, Vector3.zero,
                    new Vector3(width, 0.12f, segL), (i & 1) == 0 ? plank : plankAlt);
                slat.transform.SetPositionAndRotation(_planet.Center + d * (R + y - 0.04f), rot);
            }
            // Side stringer beams hugging the exact underside of the sloped planks (zero floating gap!)
            int segs = Mathf.Max(1, Mathf.CeilToInt(len / 2.2f));
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs;
                float tm = (i + 0.5f) / segs;
                float t1 = (i + 1) / (float)segs;
                Vector3 da = Vector3.Slerp(a.normalized, b.normalized, t0).normalized;
                Vector3 db = Vector3.Slerp(a.normalized, b.normalized, t1).normalized;
                Vector3 mid = (da + db).normalized;
                if (!pd.IsWaterRaw(da) && !pd.IsWaterRaw(db) && !pd.IsWaterRaw(mid)) continue;
                float ya = SampleDeckH(t0) - 0.10f;
                float ym = SampleDeckH(tm) - 0.10f;
                float yb = SampleDeckH(t1) - 0.10f;
                Vector3 pa = _planet.Center + da * (R + ya);
                Vector3 pb = _planet.Center + db * (R + yb);
                Vector3 span = pb - pa;
                if (span.sqrMagnitude < 1e-5f) continue;
                Vector3 side = Vector3.Cross(mid, span.normalized).normalized;
                Quaternion rot = Quaternion.LookRotation(span.normalized, mid);
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    Vector3 railD = SphericalMath.Rotate(mid, side * sgn, width * 0.44f / R);
                    var rail = PrimitiveFactory.Create("PierRail", PrimitiveType.Cube, parent, Vector3.zero,
                        new Vector3(0.14f, 0.12f, span.magnitude + 0.08f), post);
                    rail.transform.SetPositionAndRotation(_planet.Center + railD * (R + ym), rot);
                }
            }
            int steps = Mathf.Max(1, Mathf.FloorToInt(len / 2.4f));
            for (int i = 0; i <= steps; i++)
            {
                float ti = i / (float)steps;
                Vector3 d = Vector3.Slerp(a.normalized, b.normalized, ti).normalized;
                float topH = SampleDeckH(ti) - 0.06f;
                if (!pd.IsWaterRaw(d) && topH <= pd.ElevationAt(d) + 0.12f) continue;
                Vector3 side = Vector3.Cross(d, SphericalMath.ProjectTangent(b - a, d, Vector3.forward)).normalized;
                Stilt(parent, SphericalMath.Rotate(d, side, width * 0.44f / R), topH, post);
                Stilt(parent, SphericalMath.Rotate(d, -side, width * 0.44f / R), topH, post);
            }
        }

        void Stilt(Transform parent, Vector3 d, float h, Material post)
        {
            var pd = _planet.Data;
            float R = pd.Radius;
            d.Normalize();
            float bed = Mathf.Min(pd.ElevationAt(d), h - 0.3f) - 0.3f;
            float length = h - bed;
            var p = PrimitiveFactory.Create("Stilt", PrimitiveType.Cylinder, parent, Vector3.zero, new Vector3(0.22f, length * 0.5f, 0.22f), post);
            SphericalMath.TangentBasis(d, out var t1, out _);
            p.transform.SetPositionAndRotation(_planet.Center + d * (R + bed + length * 0.5f), Quaternion.LookRotation(t1, d));
        }

        /// <summary>Stage 24: may a settlement stand here (land, or shallow water near a shore for stilts)?</summary>
        bool WaterSiteOk(Vector3 dir, out string reason)
        {
            reason = null;
            var pd = _planet.Data;
            if (!pd.IsWaterRaw(dir)) return true;
            float depth = pd.WaterDepth(dir);
            if (depth > MaxStiltDepth) { reason = ("Тут надто глибоко для села на палях (" + depth.ToString("0") + " од., можна до " + MaxStiltDepth.ToString("0") + ")") + WaterHint34; return false; }
            if (!NearestRawLand(dir, MaxShoreDistance, out _)) { reason = ("Село на воді ставлять біля берега (до " + MaxShoreDistance.ToString("0") + " од.)") + WaterHint34; return false; }
            return true;
        }
    }
}
