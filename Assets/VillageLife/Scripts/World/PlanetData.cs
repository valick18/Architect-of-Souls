using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;

namespace VillageLife.World
{
    public struct TerrainSample
    {
        public Vector3 Direction;
        public float Elevation;     // units above sea level (negative = under water)
        public Biome Biome;
        public float TemperatureC;  // annual mean, without seasonal offset
        public float Moisture;      // 0..1
        public float Fertility;     // 0..1
        /// <summary>Stage 21: water surface height here (0 = the sea; higher for a lake in the hills or a river).</summary>
        public float WaterLevel;
        public bool IsWater => Elevation < WaterLevel;
    }

    /// <summary>
    /// Pure, deterministic description of the planet surface. No Unity objects, so simulation code
    /// (villagers, site evaluation, far settlements) can query terrain without rendering it.
    /// </summary>
    public sealed class PlanetData
    {
        readonly PlanetSettings _s;
        Vector3 _offset;   // Stage 30: not readonly (a new world gets a new seed)

        public PlanetData(PlanetSettings settings)
        {
            _s = settings;
            var rng = new System.Random(settings.Seed);
            _offset = new Vector3((float)rng.NextDouble() * 100f, (float)rng.NextDouble() * 100f, (float)rng.NextDouble() * 100f);
        }

        public PlanetSettings Settings => _s;

        /// <summary>Stage 30 (task part 1): the same object becomes a new planet (everything holding it keeps working).</summary>
        public void Reseed30(int seed)
        {
            _s.Seed = seed;
            var rng = new System.Random(seed);
            _offset = new Vector3((float)rng.NextDouble() * 100f, (float)rng.NextDouble() * 100f, (float)rng.NextDouble() * 100f);
        }
        public float Radius => _s.Radius;

        /// <summary>
        /// Divine terrain edits (god powers, design doc 25.11) that are NOT YET COMMITTED. Stage 29: callers add an edit
        /// here (and may take it out again while they test it, e.g. FloodedBy); Planet.RebuildRegions / RebuildAll commit
        /// the list into the per-area store (Store) before rebuilding the mesh. Queries apply the store first and then
        /// these newer edits in order, so the result is the same as one long ordered list. Never null.
        /// </summary>
        public List<TerrainEdit> Edits = new List<TerrainEdit>();

        readonly TerrainTileStore _store = new TerrainTileStore();
        /// <summary>Stage 29: the committed relief, temperature, moisture and lakes, kept per area.</summary>
        public TerrainTileStore Store => _store;

        public bool HasEdits => _store.HasData || (Edits != null && Edits.Count > 0);

        bool HasPending => Edits != null && Edits.Count > 0;

        /// <summary>Stage 29: moves the pending edits into the per-area store (in the order they were made).</summary>
        public void CommitEdits()
        {
            if (Edits == null) { Edits = new List<TerrainEdit>(); return; }
            if (Edits.Count == 0) return;
            for (int i = 0; i < Edits.Count; i++)
                if (Edits[i] != null) _store.Add(Edits[i], _s.Radius);
            Edits.Clear();
        }

        /// <summary>
        /// Stage 29: replaces every edit. tiles == null (or format 0, an old save): the old plain list is replayed in its
        /// order into the store, so plateaus, hollows and levelled ground stay exactly as they were made. Otherwise the
        /// store written by ExportEdits is restored.
        /// </summary>
        public void LoadEdits(List<TerrainEdit> edits, List<TerrainTileRecord> tiles, int format)
        {
            Edits = new List<TerrainEdit>();
            if (format >= TerrainTileStore.SaveFormat)
            {
                var list = new List<TerrainEdit>();   // indices must stay as saved: invalid entries become null
                if (edits != null) foreach (var e in edits) list.Add(e != null && PlanetEdits.IsValidEdit(e) ? e.Clone() : null);
                _store.Import(list, tiles, _s.Radius);
                return;
            }
            _store.Clear();
            Edits = PlanetEdits.Copy(edits);
            CommitEdits();
        }

        /// <summary>Stage 29: what a save file keeps (pending edits are committed first).</summary>
        public void ExportEdits(List<TerrainEdit> edits, List<TerrainTileRecord> tiles)
        {
            CommitEdits();
            _store.Export(edits, tiles);
        }

        /// <summary>Stage 29: every lake / river water surface (committed and pending), for LakeWater.</summary>
        public void CollectLakes(List<TerrainEdit> into)
        {
            into.Clear();
            var lakes = _store.Lakes;
            for (int i = 0; i < lakes.Count; i++) into.Add(lakes[i]);
            if (HasPending)
                for (int i = 0; i < Edits.Count; i++)
                    if (Edits[i] != null && Edits[i].Kind == TerrainEdit.KindLake) into.Add(Edits[i]);
        }

        /// <summary>Highest elevation edits can raise land to.</summary>
        public float MaxEditedElevation => _s.LandHeight * 1.4f;
        /// <summary>Lowest elevation edits can dig to.</summary>
        public float MinEditedElevation => -_s.OceanDepth;

        public float ElevationAt(Vector3 dir)
        {
            dir.Normalize();
            float e = NoiseElevation(dir);
            bool pending = HasPending;
            if (!pending && _store.TileCount == 0) return e;
            float edited = e;
            // Stage 17: bumps and flatten edits (lakes, levelled ground) in the order they were made.
            // Stage 29: first the committed edits of this area (store), then the newer pending ones.
            bool touched = _store.ApplyHeight(dir, _s.Radius, ref edited);
            if (pending && PlanetEdits.ApplyHeight(Edits, dir, _s.Radius, ref edited)) touched = true;
            if (!touched) return e;
            float r = Mathf.Clamp(edited, Mathf.Min(e, MinEditedElevation), Mathf.Max(e, MaxEditedElevation));
            // Like the noise terrain, keep a small step at the coast (no land/sea z-fighting near 0).
            if (r > -0.2f && r < _s.LandBase) r = r < (_s.LandBase - 0.2f) * 0.5f ? -0.2f : _s.LandBase;
            return r;
        }

        /// <summary>Original noise elevation, ignoring divine edits.</summary>
        public float BaseElevationAt(Vector3 dir) => NoiseElevation(dir.normalized);

        /// <summary>Stage 90 (report_20261209_205819): forces 100% dry terrain with zero water/oceans on un-terraformed planets (&lt; 50%).</summary>
        public static bool DryPlanet90;

        float NoiseElevation(Vector3 dir)
        {
            float continent = (Noise3D.Fbm(dir * _s.ContinentFrequency + _offset, _s.Seed, 5) - 0.5f) * 2.8f - _s.SeaLevelBias;
            float detail = (Noise3D.Fbm(dir * _s.DetailFrequency + _offset, _s.Seed + 17, 4) - 0.5f) * 0.3f;
            float e = continent + detail;
            if (DryPlanet90)
            {
                float dryE = Mathf.Max(0.04f, (e + 1.25f) * 0.48f);
                float ridgeD = Noise3D.Ridged(dir * _s.MountainFrequency + _offset, _s.Seed + 53, 4);
                float mMask = MathUtil.SmoothRange(0.18f, 0.72f, dryE);
                return _s.LandBase + (dryE * 0.32f + ridgeD * ridgeD * mMask * 0.85f) * _s.LandHeight;
            }
            if (e <= 0f) return Mathf.Max(e * _s.OceanDepth * 2f, -_s.OceanDepth) - 0.2f;
            float ridge = Noise3D.Ridged(dir * _s.MountainFrequency + _offset, _s.Seed + 53, 4);
            float mountainMask = MathUtil.SmoothRange(0.08f, 0.5f, e);
            return _s.LandBase + (e * 0.35f + ridge * ridge * mountainMask * 0.9f) * _s.LandHeight;
        }

        public float MoistureAt(Vector3 dir)
        {
            float m = Noise3D.Fbm(dir.normalized * 2.2f + _offset * 1.7f, _s.Seed + 91, 3);
            float moisture = Mathf.Clamp01((m - 0.5f) * 2.2f + 0.5f + _s.MoistureBias);
            if (!HasPending && _store.TileCount == 0) return moisture;
            Vector3 u = dir.normalized;
            float add = _store.Sum(TerrainEdit.KindMoisture, u, _s.Radius);
            if (HasPending) add += PlanetEdits.Sum(Edits, TerrainEdit.KindMoisture, u, _s.Radius);
            return Mathf.Clamp01(moisture + add);
        }

        public float TemperatureAt(Vector3 dir, float elevation)
        {
            float lat01 = Mathf.Abs(dir.normalized.y);
            float t = Mathf.Lerp(_s.EquatorTemperature, _s.PoleTemperature, Mathf.Pow(lat01, 1.5f));
            t -= Mathf.Max(0f, elevation) * _s.LapseRatePerUnit;
            return t + TemperatureShiftAt67(dir);
        }

        /// <summary>Stage 67: strictly localized divine temperature shift at dir (0 outside climate brush).</summary>
        public float TemperatureShiftAt67(Vector3 dir)
        {
            if (!HasPending && _store.TileCount == 0) return 0f;
            Vector3 u = dir.normalized;
            float shift = _store.Sum(TerrainEdit.KindTemperature, u, _s.Radius);
            if (HasPending) shift += PlanetEdits.Sum(Edits, TerrainEdit.KindTemperature, u, _s.Radius);
            return Mathf.Clamp(shift, -PlanetEdits.MaxTemperatureShift, PlanetEdits.MaxTemperatureShift);
        }

        /// <summary>Seasonal temperature offset: opposite in the two hemispheres, peak in mid-summer.</summary>
        public float SeasonalOffset(Vector3 dir, float yearProgress)
            => _s.SeasonalAmplitude * dir.normalized.y * Mathf.Sin(2f * Mathf.PI * (yearProgress - 0.125f));

        public Biome Classify(float elevation, float temp, float moisture)
        {
            if (elevation < 0f) return Biome.Seabed;
            if (elevation > _s.LandHeight * 0.55f) return temp < -4f ? Biome.Snow : Biome.Mountain;
            if (temp < -6f) return Biome.Snow;
            if (temp < 3f) return Biome.Tundra;
            if (elevation < _s.LandBase + 0.7f) return Biome.Beach;
            if ((temp > 12f && moisture < 0.44f) || moisture < 0.24f) return Biome.Desert;
            if (moisture > 0.55f) return Biome.Forest;
            return Biome.Grassland;
        }

        public TerrainSample Sample(Vector3 dir)
        {
            dir.Normalize();
            var s = new TerrainSample { Direction = dir, Elevation = ElevationAt(dir), Moisture = MoistureAt(dir), WaterLevel = WaterLevelAt(dir) };
            s.TemperatureC = TemperatureAt(dir, s.Elevation);
            s.Biome = Classify(s.Elevation, s.TemperatureC, s.Moisture);
            s.Fertility = BiomeInfo.GetFertility(s.Biome) * (0.5f + 0.5f * s.Moisture);
            return s;
        }

        /// <summary>Stage 21: height of the water surface at dir: 0 (sea level) or the level of a lake / river above it.</summary>
        public float WaterLevelAt(Vector3 dir)
        {
            float level = LakeLevelAt(dir);
            return level > 0f ? level : 0f;
        }

        /// <summary>Stage 24: water that people can walk on only over a deck or a pier (see Walkways).</summary>
        public bool IsWater(Vector3 dir) => IsWaterRaw(dir) && !Walkways.Covers(dir, _s.Radius);

        /// <summary>Stage 24: depth of the water at dir (0 on land).</summary>
        public float WaterDepth(Vector3 dir)
        {
            float e = ElevationAt(dir);
            return Mathf.Max(0f, Mathf.Max(0f, WaterLevelAt(dir)) - e);
        }

        /// <summary>The water itself, ignoring decks and piers.</summary>
        public bool IsWaterRaw(Vector3 dir)
        {
            float e = ElevationAt(dir);
            if (e < 0f) return true;
            if (!_store.HasLakes && !HasPending) return false;
            return e < LakeLevelAt(dir);
        }

        /// <summary>Stage 29: the highest lake level at dir from the store and the pending edits (NegativeInfinity = none).</summary>
        float LakeLevelAt(Vector3 dir)
        {
            Vector3 u = dir.normalized;
            float level = _store.HasLakes ? _store.LakeLevel(u, _s.Radius) : float.NegativeInfinity;
            if (HasPending) level = Mathf.Max(level, PlanetEdits.LakeLevel(Edits, u, _s.Radius));
            return level;
        }

        /// <summary>Distance from planet centre to the visible surface (land or water).</summary>
        public float SurfaceRadius(Vector3 dir) => _s.Radius + Mathf.Max(Mathf.Max(0f, ElevationAt(dir)), WaterLevelAt(dir));
    }
}
