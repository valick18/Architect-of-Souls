namespace VillageLife.Villagers
{
    /// <summary>
    /// Basic needs, 100 = fully satisfied. "Communication" and "social interaction" from the design doc are one
    /// need (Social); relationships are tracked separately.
    /// </summary>
    public enum NeedType { Food, Water, Sleep, Safety, Social, Rest }

    public static class NeedInfo
    {
        public const int Count = 6;
        public const float Critical = 25f;
        static readonly string[] Names = { "Їжа", "Вода", "Сон", "Безпека", "Спілкування", "Відпочинок" };
        static readonly float[] Weights = { 0.22f, 0.22f, 0.16f, 0.14f, 0.12f, 0.14f };

        public static string GetName(NeedType n) => Names[(int)n];
        public static float Weight(NeedType n) => Weights[(int)n];
    }
}
