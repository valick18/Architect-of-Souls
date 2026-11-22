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

        float DeckHeight(Vector3 dir) => Mathf.Max(0f, _planet.Data.WaterLevelAt(dir)) + 0.6f;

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

        public static bool AllowedOnWater(BuildingType t) =>
            t != BuildingType.Farm && t != BuildingType.Pen && t != BuildingType.Well && t != BuildingType.Windmill &&
            t != BuildingType.Apiary && t != BuildingType.Barn && t != BuildingType.Garden;   // Stage 27: gardens grow on land

        /// <summary>Re-registers the decks and piers of a settlement and rebuilds their models.</summary>
        void BuildWalkways(SettlementData s)
        {
            Walkways.RemoveOwner(s.Id);
            if (_deckViews.TryGetValue(s.Id, out var old) && old != null) Destroy(old);
            _deckViews.Remove(s.Id);
            if (!s.OnWater) return;
            var pd = _planet.Data;
            float R = pd.Radius;
            float h = DeckHeight(s.Center);
            Walkways.AddDeck(s.Id, s.Center, WaterDeckRadius, h);
            // Stage 40 (report «люди застряють біля країв і не виходять на берег»): the pier went to the NEAREST dry point,
            // often a speck of land in the lake; the people walked to its end and found no way on. The pier now goes to
            // the nearest point of real land (a stretch of ground round it), and an old save is mended the same way.
            if ((s.WaterShore.sqrMagnitude < 0.5f || !Mainland40(s.WaterShore)) && NearestMainland40(s.Center, MaxShoreDistance + 30f, out var main40)) s.WaterShore = main40;
            if (s.WaterShore.sqrMagnitude < 0.5f && NearestRawLand(s.Center, MaxShoreDistance + 10f, out var shore)) s.WaterShore = shore;
            Vector3 pierStart = Vector3.zero, pierEnd = Vector3.zero;
            if (s.WaterShore.sqrMagnitude > 0.5f)
            {
                pierStart = SphericalMath.MoveTowards(s.Center, s.WaterShore, (WaterDeckRadius - 1f) / R);
                pierEnd = SphericalMath.MoveTowards(s.WaterShore, s.Center, -2.5f / R);   // a little onto the land
                Walkways.AddPier(s.Id, pierStart, pierEnd, 1.1f, h);
            }
            var homes = new List<BuildingData>();
            foreach (var b in s.Buildings)
            {
                if (b == null || !pd.IsWaterRaw(b.Position)) continue;
                float foot = BuildingCatalog.Footprint(b.Type);
                Walkways.AddDeck(s.Id, b.Position, foot + 1.3f, h);
                Walkways.AddPier(s.Id, b.Position, s.Center, 1f, h);   // a footbridge to the square
                homes.Add(b);
            }
            if (!_roots.TryGetValue(s.Id, out var root) || root == null) return;
            var go = new GameObject("Decks");
            go.transform.SetParent(root.transform, false);
            _deckViews[s.Id] = go;
            var plank = MaterialFactory.Get(new Color(0.55f, 0.40f, 0.26f));
            var post = MaterialFactory.Get(new Color(0.36f, 0.26f, 0.17f));
            DeckModel(go.transform, s.Center, WaterDeckRadius, h, plank, post);
            foreach (var b in homes) DeckModel(go.transform, b.Position, BuildingCatalog.Footprint(b.Type) + 1.3f, h, plank, post);
            if (pierEnd.sqrMagnitude > 0.5f) PierModel(go.transform, pierStart, pierEnd, 2.2f, h, plank, post);
            foreach (var b in homes) PierModel(go.transform, b.Position, s.Center, 2f, h, plank, post);
        }

        void DeckModel(Transform parent, Vector3 center, float radius, float h, Material plank, Material post)
        {
            var pd = _planet.Data;
            float R = pd.Radius;
            Vector3 up = center.normalized;
            SphericalMath.TangentBasis(up, out var t1, out var t2);
            var deck = PrimitiveFactory.Create("Deck", PrimitiveType.Cylinder, parent, Vector3.zero, new Vector3(radius * 2f, 0.07f, radius * 2f), plank);
            deck.transform.SetPositionAndRotation(_planet.Center + up * (R + h - 0.07f), Quaternion.LookRotation(t1, up));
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
            // Stage 47: build pier in short segments and skip segments over elevated dry land so piers never slice through houses or hillsides
            int segs = Mathf.Max(1, Mathf.CeilToInt(len / 2.2f));
            for (int i = 0; i < segs; i++)
            {
                Vector3 da = Vector3.Slerp(a.normalized, b.normalized, i / (float)segs).normalized;
                Vector3 db = Vector3.Slerp(a.normalized, b.normalized, (i + 1) / (float)segs).normalized;
                Vector3 mid = (da + db).normalized;
                if (!pd.IsWaterRaw(da) && !pd.IsWaterRaw(db) && !pd.IsWaterRaw(mid)) continue;
                float segLen = SphericalMath.ArcDistance(da, db, R);
                Vector3 pa = _planet.Center + da * (R + h - 0.06f), pb = _planet.Center + db * (R + h - 0.06f);
                var board = PrimitiveFactory.Create("Pier", PrimitiveType.Cube, parent, Vector3.zero, new Vector3(width, 0.12f, segLen + 0.08f), plank);
                board.transform.SetPositionAndRotation((pa + pb) * 0.5f, Quaternion.LookRotation(SphericalMath.ProjectTangent(pb - pa, mid, Vector3.forward), mid));
            }
            int steps = Mathf.Max(1, Mathf.FloorToInt(len / 2.5f));
            for (int i = 0; i <= steps; i++)
            {
                Vector3 d = Vector3.Slerp(a.normalized, b.normalized, i / (float)steps).normalized;
                if (!pd.IsWaterRaw(d)) continue;
                Vector3 side = Vector3.Cross(d, SphericalMath.ProjectTangent(b - a, d, Vector3.forward)).normalized;
                Stilt(parent, SphericalMath.Rotate(d, side, width * 0.45f / R), h, post);
                Stilt(parent, SphericalMath.Rotate(d, -side, width * 0.45f / R), h, post);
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
