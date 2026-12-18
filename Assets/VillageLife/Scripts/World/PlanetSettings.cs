using UnityEngine;

namespace VillageLife.World
{
    [CreateAssetMenu(menuName = "Village Life/Planet Settings", fileName = "PlanetSettings")]
    public sealed class PlanetSettings : ScriptableObject
    {
        public int Seed = 20261117;
        [Tooltip("Sea-level radius in world units (1 unit ~ 1 m locally).")]
        public float Radius = 600f;
        [Tooltip("Subdivisions per icosahedron face edge. 80 -> 6400 triangles per chunk, 20 chunks.")]
        public int ChunkResolution = 96;   // Stage 17: finer ground so lakes, craters and levelled ground read clearly
        public int WaterResolution = 48;
        public float LandHeight = 22f;
        public float LandBase = 0.3f;
        public float OceanDepth = 14f;
        [Tooltip("Higher -> more ocean.")]
        public float SeaLevelBias = 0.08f;
        public float ContinentFrequency = 1.5f;
        public float DetailFrequency = 6f;
        public float MountainFrequency = 3f;
        public float EquatorTemperature = 31f;
        public float PoleTemperature = -20f;
        [Tooltip("Global moisture shift (-0.45 arid desert .. +0.40 lush jungle).")]
        public float MoistureBias = 0f;
        [Tooltip("Degrees C lost per unit of elevation (heights are exaggerated for readability).")]
        public float LapseRatePerUnit = 0.5f;
        public float SeasonalAmplitude = 12f;
    }
}
