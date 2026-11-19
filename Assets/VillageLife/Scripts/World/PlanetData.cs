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
        readonly Vector3 _offset;

        public PlanetData(PlanetSettings settings)
        {
            _s = settings;
            var rng = new System.Random(settings.Seed);
            _offset = new Vector3((float)rng.NextDouble() * 100f, (float)rng.NextDouble() * 100f, (float)rng.NextDouble() * 100f);
        }

        public PlanetSettings Settings => _s;
        public float Radius => _s.Radius;

        /// <summary>
        /// Divine terrain edits (god powers, design doc 25.11). Applied on top of the noise in ElevationAt /
        /// TemperatureAt / MoistureAt. Never null after construction; after replacing or changing it rebuild the
        /// chunks (Planet.RebuildRegions / RebuildAll). Planet.ReplaceTerrainEdits does both.
        /// </summary>
        public List<TerrainEdit> Edits = new List<TerrainEdit>();

        public bool HasEdits => Edits != null && Edits.Count > 0;

        /// <summary>Highest elevation edits can raise land to.</summary>
        public float MaxEditedElevation => _s.LandHeight * 1.4f;
        /// <summary>Lowest elevation edits can dig to.</summary>
        public float MinEditedElevation => -_s.OceanDepth;

        public float ElevationAt(Vector3 dir)
        {
            dir.Normalize();
            float e = NoiseElevation(dir);
            if (Edits == null || Edits.Count == 0) return e;
            float edited = e;
            // Stage 17: bumps and flatten edits (lakes, levelled ground) in the order they were made
            if (!PlanetEdits.ApplyHeight(Edits, dir, _s.Radius, ref edited)) return e;
            float r = Mathf.Clamp(edited, Mathf.Min(e, MinEditedElevation), Mathf.Max(e, MaxEditedElevation));
            // Like the noise terrain, keep a small step at the coast (no land/sea z-fighting near 0).
            if (r > -0.2f && r < _s.LandBase) r = r < (_s.LandBase - 0.2f) * 0.5f ? -0.2f : _s.LandBase;
            return r;
        }

        /// <summary>Original noise elevation, ignoring divine edits.</summary>
        public float BaseElevationAt(Vector3 dir) => NoiseElevation(dir.normalized);

        float NoiseElevation(Vector3 dir)
        {
            float continent = (Noise3D.Fbm(dir * _s.ContinentFrequency + _offset, _s.Seed, 5) - 0.5f) * 2.8f - _s.SeaLevelBias;
            float detail = (Noise3D.Fbm(dir * _s.DetailFrequency + _offset, _s.Seed + 17, 4) - 0.5f) * 0.3f;
            float e = continent + detail;
            if (e <= 0f) return Mathf.Max(e * _s.OceanDepth * 2f, -_s.OceanDepth) - 0.2f;
            float ridge = Noise3D.Ridged(dir * _s.MountainFrequency + _offset, _s.Seed + 53, 4);
            float mountainMask = MathUtil.SmoothRange(0.08f, 0.5f, e);
            return _s.LandBase + (e * 0.35f + ridge * ridge * mountainMask * 0.9f) * _s.LandHeight;
        }

        public float MoistureAt(Vector3 dir)
        {
            float m = Noise3D.Fbm(dir.normalized * 2.2f + _offset * 1.7f, _s.Seed + 91, 3);
            float moisture = Mathf.Clamp01((m - 0.5f) * 2.2f + 0.5f);
            if (Edits == null || Edits.Count == 0) return moisture;
            return Mathf.Clamp01(moisture + PlanetEdits.Sum(Edits, TerrainEdit.KindMoisture, dir.normalized, _s.Radius));
        }

        public float TemperatureAt(Vector3 dir, float elevation)
        {
            float lat01 = Mathf.Abs(dir.normalized.y);
            float t = Mathf.Lerp(_s.EquatorTemperature, _s.PoleTemperature, Mathf.Pow(lat01, 1.5f));
            t -= Mathf.Max(0f, elevation) * _s.LapseRatePerUnit;
            if (Edits == null || Edits.Count == 0) return t;
            float shift = PlanetEdits.Sum(Edits, TerrainEdit.KindTemperature, dir.normalized, _s.Radius);
            return t + Mathf.Clamp(shift, -PlanetEdits.MaxTemperatureShift, PlanetEdits.MaxTemperatureShift);
        }

        /// <summary>Seasonal temperature offset: opposite in the two hemispheres, peak in mid-summer.</summary>
        public float SeasonalOffset(Vector3 dir, float yearProgress)
            => _s.SeasonalAmplitude * dir.normalized.y * Mathf.Sin(2f * Mathf.PI * (yearProgress - 0.125f));

        public Biome Classify(float elevation, float temp, float moisture)
        {
            if (elevation < 0f) return Biome.Seabed;
            if (elevation > _s.LandHeight * 0.55f) return temp < -6f ? Biome.Snow : Biome.Mountain;
            if (temp < -10f) return Biome.Snow;
            if (temp < 1f) return Biome.Tundra;
            if (elevation < _s.LandBase + 0.7f) return Biome.Beach;
            if (temp > 17f && moisture < 0.42f) return Biome.Desert;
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
            if (Edits == null || Edits.Count == 0) return 0f;
            return Mathf.Max(0f, PlanetEdits.LakeLevel(Edits, dir.normalized, _s.Radius));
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
            if (Edits == null || Edits.Count == 0) return false;
            return e < PlanetEdits.LakeLevel(Edits, dir.normalized, _s.Radius);
        }

        /// <summary>Distance from planet centre to the visible surface (land or water).</summary>
        public float SurfaceRadius(Vector3 dir) => _s.Radius + Mathf.Max(Mathf.Max(0f, ElevationAt(dir)), WaterLevelAt(dir));
    }
}
