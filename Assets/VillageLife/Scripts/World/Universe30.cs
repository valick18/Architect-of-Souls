using UnityEngine;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 30 (task part 1): the star and the moons of the world, chosen when the universe is created and saved with
    /// the game (SaveGame.Star30 / Moons30; older saves: a yellow dwarf and one moon, as before). The star sets the
    /// colour and strength of the sunlight and shifts the whole climate (biomes are classified from temperature), the
    /// moons are drawn by CelestialBodies (0 to 3).
    /// </summary>
    public static class Universe30
    {
        public struct StarType
        {
            public string Name, Climate;
            public Color Core, Light;
            public float Intensity, TempShift, Size;
        }

        public static readonly StarType[] Stars =
        {
            new StarType { Name = "\u0416\u043e\u0432\u0442\u0438\u0439 \u043a\u0430\u0440\u043b\u0438\u043a", Climate = "\u041f\u043e\u043c\u0456\u0440\u043d\u0438\u0439 \u043a\u043b\u0456\u043c\u0430\u0442: \u0443\u0441\u0456 \u0431\u0456\u043e\u043c\u0438, \u044f\u043a \u043d\u0430 \u0417\u0435\u043c\u043b\u0456.", Core = new Color(1f, 0.97f, 0.88f), Light = new Color(1f, 0.97f, 0.92f), Intensity = 1f, TempShift = 0f, Size = 1f },
            new StarType { Name = "\u041f\u043e\u043c\u0430\u0440\u0430\u043d\u0447\u0435\u0432\u0438\u0439 \u043a\u0430\u0440\u043b\u0438\u043a", Climate = "\u0422\u0440\u043e\u0445\u0438 \u043f\u0440\u043e\u0445\u043e\u043b\u043e\u0434\u043d\u0456\u0448\u0435: \u0431\u0456\u043b\u044c\u0448\u0435 \u043b\u0456\u0441\u0456\u0432 \u0456 \u0442\u0443\u043d\u0434\u0440\u0438.", Core = new Color(1f, 0.8f, 0.55f), Light = new Color(1f, 0.9f, 0.78f), Intensity = 0.92f, TempShift = -4f, Size = 1.1f },
            new StarType { Name = "\u0427\u0435\u0440\u0432\u043e\u043d\u0438\u0439 \u043a\u0430\u0440\u043b\u0438\u043a", Climate = "\u0425\u043e\u043b\u043e\u0434\u043d\u043e \u0439 \u0442\u044c\u043c\u044f\u043d\u043e: \u0448\u0438\u0440\u043e\u043a\u0456 \u0442\u0443\u043d\u0434\u0440\u0438 \u0442\u0430 \u0441\u043d\u0456\u0433\u0438, \u0432\u0443\u0437\u044c\u043a\u0438\u0439 \u0442\u0435\u043f\u043b\u0438\u0439 \u043f\u043e\u044f\u0441.", Core = new Color(1f, 0.5f, 0.32f), Light = new Color(1f, 0.76f, 0.6f), Intensity = 0.8f, TempShift = -9f, Size = 1.35f },
            new StarType { Name = "\u0411\u0456\u043b\u0430 \u0437\u043e\u0440\u044f", Climate = "\u0422\u0435\u043f\u043b\u0456\u0448\u0435: \u0431\u0456\u043b\u044c\u0448\u0435 \u0440\u0456\u0432\u043d\u0438\u043d \u0456 \u043f\u0443\u0441\u0442\u0435\u043b\u044c \u0431\u0456\u043b\u044f \u0435\u043a\u0432\u0430\u0442\u043e\u0440\u0430.", Core = new Color(0.95f, 0.97f, 1f), Light = new Color(0.96f, 0.98f, 1f), Intensity = 1.12f, TempShift = 4f, Size = 0.85f },
            new StarType { Name = "\u0411\u043b\u0430\u043a\u0438\u0442\u043d\u0438\u0439 \u0433\u0456\u0433\u0430\u043d\u0442", Climate = "\u0421\u043f\u0435\u043a\u043e\u0442\u043d\u043e \u0439 \u044f\u0441\u043a\u0440\u0430\u0432\u043e: \u043f\u0443\u0441\u0442\u0435\u043b\u0456, \u043c\u0430\u043b\u043e \u0441\u043d\u0456\u0433\u0443.", Core = new Color(0.62f, 0.76f, 1f), Light = new Color(0.84f, 0.9f, 1f), Intensity = 1.28f, TempShift = 9f, Size = 0.75f }
        };

        public static int Star { get; private set; }
        public static int Moons { get; private set; } = 1;
        public static StarType Current => Stars[Mathf.Clamp(Star, 0, Stars.Length - 1)];

        static bool _base;
        static float _equator, _pole;

        /// <summary>Sets the star and the moons; true when the climate changed (the planet must be recoloured).</summary>
        public static bool Set(PlanetSettings s, int star, int moons)
        {
            star = Mathf.Clamp(star, 0, Stars.Length - 1);
            moons = Mathf.Clamp(moons, 0, 3);
            if (!_base && s != null) { _base = true; _equator = s.EquatorTemperature; _pole = s.PoleTemperature; }
            bool changed = star != Star;
            Star = star;
            Moons = moons;
            if (s != null && _base)
            {
                s.EquatorTemperature = _equator + Stars[star].TempShift;
                s.PoleTemperature = _pole + Stars[star].TempShift;
            }
            return changed;
        }
    }
}
