using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 28: level building ground for every new settlement. Before the village is set out (its trees, the fire,
    /// the first family), the relief inside the building zone is pulled to one height (the median of the ground there,
    /// never below the shore) with a smooth slope down to the natural hills around it. The slope is wider the bigger the
    /// height difference, and it ends before the water so the shore and the village's water stay where they were. A
    /// growing village whose houses no longer find a level place widens its ground the same way, a ring at a time, as
    /// long as no house would be moved. Real geometry (TerrainEdit), saved with the planet edits.
    /// </summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Radius of the perfectly flat building ground of a new village (the village ring kept free of trees).</summary>
        public const float FoundingFlatRadius = 24f;
        const float MaxFoundingSlope = 30f, MinFoundingSlope = 8f;

        /// <summary>Levels the building ground of a settlement about to be founded at dir. Returns the flat radius (0 = none).</summary>
        float LevelFoundingSite28(Vector3 dir, out float height)
        {
            var pd = _planet.Data;
            dir.Normalize();
            height = pd.ElevationAt(dir);
            if (pd.IsWaterRaw(dir)) return 0f;   // a village on the water stands on stilts
            if (pd.Edits != null && pd.Edits.Count >= PlanetEdits.MaxEdits - 20) return 0f;
            float flat = FoundingFlatRadius;
            float target = TerrainShaper.MedianHeight(pd, dir, flat, out float spread, out _, out _);
            target = Mathf.Max(target, pd.Settings.LandBase + 0.6f);
            height = target;
            if (spread < 0.45f) return flat;   // already level
            float slope = Mathf.Clamp(spread * 3f, MinFoundingSlope, MaxFoundingSlope);
            // the plateau and its slope end before the water: the shore (and the village's water) stays
            float water = TerrainShaper.WaterDistance(pd, dir, flat + slope + 4f);
            float limit = Mathf.Min(water, ForeignGroundDistance(dir, flat + slope + 30f) - 4f);
            if (flat + slope > limit)
            {
                float total = Mathf.Max(14f, limit);
                slope = Mathf.Clamp(total * 0.4f, 5f, slope);
                flat = Mathf.Max(8f, total - slope);
            }
            TerrainShaper.Apply(_planet, TerrainShaper.Plateau(dir, flat, slope, target));
            return flat;
        }

        /// <summary>Distance to the nearest building or fire of another settlement (max when none is that close).</summary>
        float ForeignGroundDistance(Vector3 dir, float max)
        {
            float R = _planet.Data.Radius, best = max;
            foreach (var s in _settlements)
            {
                if (s == null || s.Erased) continue;
                best = Mathf.Min(best, SphericalMath.ArcDistance(dir, s.Center, R) - 6f);
                foreach (var b in s.Buildings)
                    if (b != null) best = Mathf.Min(best, SphericalMath.ArcDistance(dir, b.Position, R) - BuildingCatalog.Footprint(b.Type));
            }
            return best;
        }

        /// <summary>
        /// A village that cannot find a level place for its next building widens its level ground by one ring (8 units)
        /// at its own height, as long as no house, field or the cemetery would be moved by more than a little.
        /// </summary>
        bool WidenLevelGround28(SettlementRuntime rt)
        {
            var s = rt.Data;
            var pd = _planet.Data;
            if (s.OnWater) return false;
            if (s.LevelRadius <= 0f)   // a village of an old save: its ground starts at the fire, at the height of the fire
            {
                s.LevelRadius = 10f;
                s.LevelHeight = Mathf.Max(pd.ElevationAt(s.Center), pd.Settings.LandBase + 0.6f);
            }
            if (s.LevelRadius >= Mathf.Max(FoundingFlatRadius, s.Radius * 0.95f)) return false;
            if (pd.Edits != null && pd.Edits.Count >= PlanetEdits.MaxEdits - 20) return false;
            if (_clock.State.Day == s.LevelGrownDay) return false;   // once a day at most
            s.LevelGrownDay = _clock.State.Day;
            float flat = s.LevelRadius + 8f;
            TerrainShaper.MedianHeight(pd, s.Center, flat + 10f, out float spread, out _, out _);
            float slope = Mathf.Clamp(spread * 2.5f, MinFoundingSlope, MaxFoundingSlope);
            float water = TerrainShaper.WaterDistance(pd, s.Center, flat + slope + 2f);
            if (water < flat + 4f) return false;   // the shore is near: no more room
            slope = Mathf.Min(slope, water - flat);
            var e = TerrainShaper.Plateau(s.Center, flat, slope, s.LevelHeight);
            if (!GroundEditSafe28(e, 0.6f, out _)) return false;
            TerrainShaper.Apply(_planet, e);
            s.LevelRadius = flat;
            if (CanPostSocial(s)) Notifications.Post("«" + s.Name + "» розширює рівну землю під нові будинки (радіус " + Mathf.RoundToInt(flat) + ")", s.Center);
            return true;
        }

        /// <summary>
        /// True when the edit would move no building, fire, cemetery or statue of any settlement by more than 'tolerance'
        /// (houses never hang in the air or sink); 'what' names the first one that would move.
        /// </summary>
        public bool GroundEditSafe28(TerrainEdit e, float tolerance, out string what)
        {
            what = null;
            var pd = _planet.Data;
            float R = pd.Radius;
            Vector3 c = e.Center.normalized;
            foreach (var s in _settlements)
            {
                if (s == null || s.Erased) continue;
                if (SphericalMath.ArcDistance(c, s.Center, R) > e.Radius + s.Radius * 3f + 40f) continue;
                if (s.OnWater && SphericalMath.ArcDistance(c, s.Center, R) < e.Radius + WaterDeckRadius + 6f) { what = "село на палях «" + s.Name + "»"; return false; }
                if (Moves(pd, e, s.Center, tolerance)) { what = "вогнище «" + s.Name + "»"; return false; }
                foreach (var b in s.Buildings)
                {
                    if (b == null || b.Burned) continue;
                    if (SphericalMath.ArcDistance(c, b.Position, R) > e.Radius + BuildingCatalog.Footprint(b.Type)) continue;
                    if (Moves(pd, e, b.Position, tolerance) || Moves(pd, e, b.DoorPosition, tolerance * 1.5f)) { what = "«" + b.Name + "» у «" + s.Name + "»"; return false; }
                }
                if (s.HasCemetery && SphericalMath.ArcDistance(c, s.Cemetery, R) < e.Radius + 8f && Moves(pd, e, s.Cemetery, tolerance)) { what = "кладовище «" + s.Name + "»"; return false; }
                if (s.Statues != null)
                    foreach (var st in s.Statues)
                        if (st != null && Moves(pd, e, st.Position, tolerance)) { what = "статуя " + st.Name; return false; }
            }
            return true;
        }

        static bool Moves(PlanetData pd, TerrainEdit e, Vector3 at, float tolerance) =>
            Mathf.Abs(TerrainShaper.HeightWith(pd, e, at) - pd.ElevationAt(at)) > tolerance;
    }
}
