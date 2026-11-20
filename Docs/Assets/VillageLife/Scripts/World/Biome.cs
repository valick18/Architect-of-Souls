using UnityEngine;

namespace VillageLife.World
{
    public enum Biome { Seabed, Beach, Grassland, Forest, Desert, Tundra, Snow, Mountain }

    /// <summary>Static per-biome data: colour, display name and base resource values.</summary>
    public static class BiomeInfo
    {
        public const int Count = 8;

        static readonly Color[] Colors =
        {
            new Color(0.80f, 0.74f, 0.55f), new Color(0.95f, 0.88f, 0.64f), new Color(0.50f, 0.74f, 0.32f),
            new Color(0.27f, 0.54f, 0.25f), new Color(0.92f, 0.78f, 0.50f), new Color(0.60f, 0.64f, 0.52f),
            new Color(0.96f, 0.97f, 1.00f), new Color(0.55f, 0.52f, 0.50f)
        };

        static readonly string[] Names =
            { "Морське дно", "Пляж", "Рівнина", "Ліс", "Пустеля", "Тундра", "Сніги", "Гори" };

        static readonly float[] Fertility = { 0f, 0.3f, 0.9f, 0.7f, 0.1f, 0.2f, 0f, 0.15f };
        static readonly float[] Food = { 0.3f, 0.4f, 0.7f, 1f, 0.1f, 0.25f, 0f, 0.15f };

        public static Color GetColor(Biome b) => Colors[(int)b];
        public static string GetName(Biome b) => Names[(int)b];
        public static float GetFertility(Biome b) => Fertility[(int)b];
        public static float GetFood(Biome b) => Food[(int)b];
    }
}
