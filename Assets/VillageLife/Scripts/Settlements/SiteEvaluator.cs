using UnityEngine;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    public struct SiteReport
    {
        public bool Valid;
        public TerrainSample Center;
        public float TemperatureNow;
        public float Water, Food, Fertility, Hazard, Comfort;
        public float Score;   // 0..100
        public string Verdict;
    }

    /// <summary>Rates a surface point for a species by sampling the terrain around it in three rings.</summary>
    public static class SiteEvaluator
    {
        static readonly float[] Rings = { 40f, 90f, 160f };

        public static SiteReport Evaluate(PlanetData p, Vector3 dir, SpeciesDefinition sp, float yearProgress)
        {
            dir.Normalize();
            var r = new SiteReport { Center = p.Sample(dir) };
            r.TemperatureNow = r.Center.TemperatureC + p.SeasonalOffset(dir, yearProgress);
            bool stilts = false;
            if (r.Center.IsWater)
            {
                // Stage 28: shallow water near a shore takes a village on stilts (SettlementManager.Water); deep water does not
                float depth = p.WaterDepth(dir);
                if (depth > SettlementManager.MaxStiltDepth) { r.Verdict = "Тут надто глибоко: село на палях можна ставити на мілині до " + SettlementManager.MaxStiltDepth.ToString("0") + " од."; return r; }
                if (!ShoreWithin(p, dir, SettlementManager.MaxShoreDistance)) { r.Verdict = "Далеко від берега: село на палях ставлять біля суходолу"; return r; }
                stilts = true;
            }
            r.Valid = true;
            SphericalMath.TangentBasis(dir, out var t1, out var t2);
            int samples = 0, water = 0;
            float food = 0f, fert = 0f, hazard = 0f;
            foreach (float ring in Rings)
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6f;
                    var s = p.Sample(SphericalMath.Rotate(dir, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), ring / p.Radius));
                    samples++;
                    if (s.IsWater) { water++; continue; }
                    food += BiomeInfo.GetFood(s.Biome);
                    fert += s.Fertility;
                    if (s.Biome == Biome.Mountain || s.Biome == Biome.Snow || s.Biome == Biome.Desert) hazard += 1f;
                }
            int land = samples - water;
            r.Water = Mathf.Clamp01(water / 4f);
            r.Food = land > 0 ? food / land : 0f;
            r.Fertility = land > 0 ? fert / land : 0f;
            r.Hazard = land > 0 ? hazard / land : 1f;
            float t = r.Center.TemperatureC;
            float comfort = t < sp.MinComfortTemp ? 1f - (sp.MinComfortTemp - t) / 20f :
                            t > sp.MaxComfortTemp ? 1f - (t - sp.MaxComfortTemp) / 15f : 1f;
            r.Comfort = Mathf.Clamp01(comfort);
            r.Score = 100f * (0.3f * r.Comfort + 0.25f * r.Water + 0.25f * r.Food + 0.2f * r.Fertility) * (1f - 0.5f * r.Hazard);
            r.Verdict = r.Score >= 70f ? "Чудове місце" : r.Score >= 50f ? "Придатне місце" :
                        r.Score >= 30f ? "Складні умови" : "Дуже суворі умови";
            if (stilts) r.Verdict = "Село на палях над мілиною (поміст, причал до берега). " + r.Verdict;
            return r;
        }

        /// <summary>Stage 28: dry land within maxDistance of a point in the water.</summary>
        static bool ShoreWithin(PlanetData p, Vector3 dir, float maxDistance)
        {
            SphericalMath.TangentBasis(dir, out var t1, out var t2);
            for (float r = 2f; r <= maxDistance; r += 2f)
                for (int k = 0; k < 24; k++)
                {
                    float a = k * Mathf.PI * 2f / 24f;
                    if (!p.IsWaterRaw(SphericalMath.Rotate(dir, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / p.Radius))) return true;
                }
            return false;
        }

        /// <summary>Random search for the best-scoring land site.</summary>
        public static Vector3 FindGoodSite(PlanetData p, SpeciesDefinition sp, System.Random rng, int attempts, out SiteReport best)
        {
            best = default;
            Vector3 bestDir = Vector3.forward;
            for (int i = 0; i < attempts; i++)
            {
                Vector3 d = SphericalMath.RandomDirection(rng);
                if (p.IsWater(d)) continue;
                var r = Evaluate(p, d, sp, 0f);
                if (r.Valid && r.Score > best.Score) { best = r; bestDir = d; }
            }
            return bestDir;
        }
    }
}
