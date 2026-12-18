using System;
using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 30 / Stage 86: The star, its procedural Solar System (4–7 orbiting planets with moons),
    /// and optional custom planet terrain/climate profile. Saved with SaveGame (100% backward-compatible).
    /// </summary>
    public static class Universe30
    {
        public struct StarType
        {
            public string Name, Climate;
            public Color Core, Light;
            public float Intensity, TempShift, Size;
        }

        public enum PlanetKind { Molten, Arid, Terran, Oceanic, Tundra, GasGiant, IceGiant }

        public struct SolarPlanet
        {
            public string Name;
            public PlanetKind Kind;
            public bool Habitable;
            public int OrbitIndex;
            public float OrbitRadius;       // 0.17..0.88 normalized screen radius
            public float OrbitSpeed;        // radians/sec on orbital map
            public float StartAngle;
            public float VisualSize;        // relative disc size (0.7..2.3)
            public bool HasRings;
            public int Moons;               // 1..3 for habitable, 0..4 for giants/inner
            public Color ColorMain, ColorAccent, RingColor;
            public int Seed;
            public PlanetProfile86 Profile;
        }

        public struct PlanetProfile86
        {
            public float SeaLevelBias;       // default 0.08f  (-0.22..+0.32)
            public float ContinentFrequency; // default 1.50f  (0.75..3.00)
            public float LandHeight;         // default 22.0f  (10..36)
            public float TempOffset;         // default 0.0f   (-22..+18 C on top of star)
            public float MoistureBias;       // default 0.0f   (-0.42..+0.35)
            public float SeasonalAmplitude;  // default 12.0f  (4..22 C)

            public static PlanetProfile86 Default => new PlanetProfile86
            {
                SeaLevelBias = 0.08f,
                ContinentFrequency = 1.5f,
                LandHeight = 22f,
                TempOffset = 0f,
                MoistureBias = 0f,
                SeasonalAmplitude = 12f
            };
        }

        public static readonly StarType[] Stars =
        {
            new StarType { Name = "\u0416\u043e\u0432\u0442\u0438\u0439 \u043a\u0430\u0440\u043b\u0438\u043a", Climate = "\u041f\u043e\u043c\u0456\u0440\u043d\u0438\u0439 \u043a\u043b\u0456\u043c\u0430\u0442: \u0443\u0441\u0456 \u0431\u0456\u043e\u043c\u0438, \u044f\u043a \u043d\u0430 \u0417\u0435\u043c\u043b\u0456.", Core = new Color(1f, 0.97f, 0.88f), Light = new Color(1f, 0.97f, 0.92f), Intensity = 1f, TempShift = 0f, Size = 1f },
            new StarType { Name = "\u041f\u043e\u043c\u0430\u0440\u0430\u043d\u0447\u0435\u0432\u0438\u0439 \u043a\u0430\u0440\u043b\u0438\u043a", Climate = "\u0422\u0440\u043e\u0445\u0438 \u043f\u0440\u043e\u0445\u043e\u043b\u043e\u0434\u043d\u0456\u0448\u0435: \u0431\u0456\u043b\u044c\u0448\u0435 \u043b\u0456\u0441\u0456\u0432 \u0456 \u0442\u0443\u043d\u0434\u0440\u0438.", Core = new Color(1f, 0.8f, 0.55f), Light = new Color(1f, 0.9f, 0.78f), Intensity = 0.92f, TempShift = -4f, Size = 1.1f },
            new StarType { Name = "\u0427\u0435\u0440\u0432\u043e\u043d\u0438\u0439 \u043a\u0430\u0440\u043b\u0438\u043a", Climate = "\u0425\u043e\u043b\u043e\u0434\u043d\u043e \u0439 \u0442\u044c\u043c\u044f\u043d\u043e: \u0448\u0438\u0440\u043e\u043a\u0456 \u0442\u0443\u043d\u0434\u0440\u0438 \u0442\u0430 \u0441\u043d\u0456\u0433\u0438, \u0432\u0443\u0437\u044c\u043a\u0438\u0439 \u0442\u0435\u043f\u043b\u0438\u0439 \u043f\u043e\u044f\u0441.", Core = new Color(1f, 0.5f, 0.32f), Light = new Color(1f, 0.76f, 0.6f), Intensity = 0.8f, TempShift = -9f, Size = 1.35f },
            new StarType { Name = "\u0411\u0456\u043b\u0430 \u0437\u043e\u0440\u044f", Climate = "\u0422\u0435\u043f\u043b\u0456\u0448\u0435: \u0431\u0456\u043b\u044c\u0448\u0435 \u0440\u0456\u0432\u043d\u0438\u043d \u0456 \u043f\u0443\u0441\u0442\u0435\u043b\u044c \u0431\u0456\u043b\u044f \u0435\u043a\u0432\u0430\u0442\u043e\u0440\u0430.", Core = new Color(0.95f, 0.97f, 1f), Light = new Color(0.96f, 0.98f, 1f), Intensity = 1.12f, TempShift = 4f, Size = 0.85f },
            new StarType { Name = "\u0411\u043b\u0430\u043a\u0438\u0442\u043d\u0438\u0439 \u0433\u0456\u0433\u0430\u043d\u0442", Climate = "\u0421\u043f\u0435\u043a\u043e\u0442\u043d\u043e \u0439 \u044f\u0441\u043a\u0440\u0430\u0432\u043e: \u043f\u0443\u0441\u0442\u0435\u043b\u0456, \u043c\u0430\u043b\u043e \u0441\u043d\u0456\u0433\u0443.", Core = new Color(0.62f, 0.76f, 1f), Light = new Color(0.84f, 0.9f, 1f), Intensity = 1.28f, TempShift = 9f, Size = 0.75f }
        };

        static readonly string[] SystemRoots =
        {
            "Aurelia", "Helios", "Solara", "Vespera", "Thalassa",
            "Borealis", "Caelum", "Lyra", "Orion", "Aethel",
            "Valora", "Nereid", "Astra", "Cygnus", "Elysia"
        };
        static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI", "VII" };

        public static int Star { get; private set; }
        public static int Moons { get; private set; } = 1;
        public static StarType Current => Stars[Mathf.Clamp(Star, 0, Stars.Length - 1)];

        // Stage 86: Active Solar System & Custom Planet Profile
        public static int SystemSeed { get; private set; }
        public static int SelectedPlanetIndex { get; set; } = -1;
        public static bool HasCustomProfile { get; private set; }
        public static PlanetProfile86 ActiveProfile { get; private set; } = PlanetProfile86.Default;
        public static readonly List<SolarPlanet> SystemPlanets = new List<SolarPlanet>();

        static bool _base;
        static float _equator, _pole, _sea, _cont, _landH, _season, _moist;

        static void CaptureBase(PlanetSettings s)
        {
            if (_base || s == null) return;
            _base = true;
            _equator = s.EquatorTemperature;
            _pole = s.PoleTemperature;
            _sea = s.SeaLevelBias;
            _cont = s.ContinentFrequency;
            _landH = s.LandHeight;
            _season = s.SeasonalAmplitude;
            _moist = s.MoistureBias;
        }

        /// <summary>Sets the star and the moons; true when the climate changed (the planet must be recoloured).</summary>
        public static bool Set(PlanetSettings s, int star, int moons)
        {
            star = Mathf.Clamp(star, 0, Stars.Length - 1);
            moons = Mathf.Clamp(moons, 0, 3);
            CaptureBase(s);
            bool changed = star != Star;
            Star = star;
            Moons = moons;
            if (s != null && _base)
            {
                float tempShift = Stars[star].TempShift + (HasCustomProfile ? ActiveProfile.TempOffset : 0f);
                s.EquatorTemperature = _equator + tempShift;
                s.PoleTemperature = _pole + tempShift;
            }
            return changed;
        }

        /// <summary>Applies a custom planet terrain/climate profile to PlanetSettings.</summary>
        public static void ApplyCustomProfile(PlanetSettings s, PlanetProfile86 profile, bool isCustom = true)
        {
            CaptureBase(s);
            HasCustomProfile = isCustom;
            ActiveProfile = profile;
            if (s == null || !_base) return;
            if (!isCustom)
            {
                s.SeaLevelBias = _sea;
                s.ContinentFrequency = _cont;
                s.LandHeight = _landH;
                s.SeasonalAmplitude = _season;
                s.MoistureBias = _moist;
                s.EquatorTemperature = _equator + Current.TempShift;
                s.PoleTemperature = _pole + Current.TempShift;
                return;
            }
            s.SeaLevelBias = Mathf.Clamp(profile.SeaLevelBias, -0.95f, 0.35f);
            s.ContinentFrequency = Mathf.Clamp(profile.ContinentFrequency, 0.7f, 3.2f);
            s.LandHeight = Mathf.Clamp(profile.LandHeight, 10f, 36f);
            s.SeasonalAmplitude = Mathf.Clamp(profile.SeasonalAmplitude, 3f, 22f);
            s.MoistureBias = Mathf.Clamp(profile.MoistureBias, -0.52f, 0.42f);
            float tShift = Current.TempShift + Mathf.Clamp(profile.TempOffset, -32f, 24f);
            s.EquatorTemperature = _equator + tShift;
            s.PoleTemperature = _pole + tShift;
        }

        public static void ResetCustomProfile(PlanetSettings s)
        {
            ApplyCustomProfile(s, PlanetProfile86.Default, false);
        }

        /// <summary>
        /// Deterministically generates a full Solar System (4–7 planets, 1–3 habitable rocky worlds + gas/ice giants
        /// and molten inner worlds) for the given star & system seed.
        /// </summary>
        public static void GenerateSystem(int starIndex, int systemSeed)
        {
            starIndex = Mathf.Clamp(starIndex, 0, Stars.Length - 1);
            if (systemSeed == 0) systemSeed = 86001 + starIndex * 7919;
            SystemSeed = systemSeed;
            SystemPlanets.Clear();

            var rng = new System.Random(systemSeed);
            string rootName = SystemRoots[Mathf.Abs(systemSeed) % SystemRoots.Length];
            int count = rng.Next(4, 8); // 4 to 7 planets
            int habCount = Mathf.Clamp(rng.Next(1, 4), 1, count - 1); // 1 to 3 habitable rocky planets
            int habStart = count >= 5 ? 1 : 0; // leave orbit 0 for a molten inner world on larger systems

            for (int i = 0; i < count; i++)
            {
                float frac = count > 1 ? i / (float)(count - 1) : 0.5f;
                float orbitR = Mathf.Lerp(0.20f, 0.86f, frac);
                PlanetKind kind;
                bool habitable = false;
                float visSize;
                bool rings = false;
                int moons;
                Color cMain, cAcc, cRing = new Color(0.86f, 0.78f, 0.62f, 0.55f);
                var prof = PlanetProfile86.Default;

                if (i < habStart)
                {
                    kind = PlanetKind.Molten;
                    visSize = 0.72f + (float)rng.NextDouble() * 0.25f;
                    moons = rng.Next(0, 2);
                    cMain = new Color(0.76f, 0.30f, 0.16f);
                    cAcc = new Color(1.00f, 0.62f, 0.22f);
                }
                else if (i < habStart + habCount)
                {
                    habitable = true;
                    int slot = i - habStart;
                    if (habCount == 1) kind = rng.NextDouble() < 0.35 ? PlanetKind.Oceanic : PlanetKind.Terran;
                    else if (slot == 0) kind = rng.NextDouble() < 0.55 ? PlanetKind.Arid : PlanetKind.Terran;
                    else if (slot == 1) kind = rng.NextDouble() < 0.45 ? PlanetKind.Oceanic : PlanetKind.Terran;
                    else kind = PlanetKind.Tundra;

                    visSize = 0.92f + (float)rng.NextDouble() * 0.28f;
                    moons = rng.Next(1, 4); // always 1..3 moons for habitable worlds!

                    switch (kind)
                    {
                        case PlanetKind.Arid:
                            cMain = new Color(0.84f, 0.58f, 0.32f);
                            cAcc = new Color(0.32f, 0.56f, 0.72f);
                            prof.SeaLevelBias = -0.10f + (float)rng.NextDouble() * 0.08f;
                            prof.TempOffset = 10f + (float)rng.NextDouble() * 5f;
                            prof.MoistureBias = -0.26f - (float)rng.NextDouble() * 0.08f;
                            prof.ContinentFrequency = 1.2f + (float)rng.NextDouble() * 0.5f;
                            prof.LandHeight = 20f + (float)rng.NextDouble() * 8f;
                            break;
                        case PlanetKind.Oceanic:
                            cMain = new Color(0.18f, 0.52f, 0.86f);
                            cAcc = new Color(0.32f, 0.76f, 0.48f);
                            prof.SeaLevelBias = 0.18f + (float)rng.NextDouble() * 0.08f;
                            prof.ContinentFrequency = 2.0f + (float)rng.NextDouble() * 0.6f;
                            prof.TempOffset = 1f + (float)rng.NextDouble() * 3f;
                            prof.LandHeight = 16f + (float)rng.NextDouble() * 6f;
                            break;
                        case PlanetKind.Tundra:
                            cMain = new Color(0.68f, 0.78f, 0.88f);
                            cAcc = new Color(0.36f, 0.56f, 0.46f);
                            prof.SeaLevelBias = 0.04f + (float)rng.NextDouble() * 0.08f;
                            prof.TempOffset = -7f - (float)rng.NextDouble() * 4f;
                            prof.LandHeight = 24f + (float)rng.NextDouble() * 7f;
                            prof.SeasonalAmplitude = 15f;
                            break;
                        default: // Terran
                            cMain = new Color(0.24f, 0.64f, 0.42f);
                            cAcc = new Color(0.20f, 0.48f, 0.82f);
                            prof.SeaLevelBias = 0.06f + (float)rng.NextDouble() * 0.06f;
                            prof.ContinentFrequency = 1.3f + (float)rng.NextDouble() * 0.5f;
                            prof.TempOffset = -1f + (float)rng.NextDouble() * 2f;
                            prof.LandHeight = 20f + (float)rng.NextDouble() * 6f;
                            break;
                    }
                }
                else
                {
                    bool ice = i == count - 1 && count >= 5 && rng.NextDouble() < 0.6;
                    kind = ice ? PlanetKind.IceGiant : PlanetKind.GasGiant;
                    visSize = ice ? (1.35f + (float)rng.NextDouble() * 0.35f) : (1.75f + (float)rng.NextDouble() * 0.45f);
                    rings = rng.NextDouble() < (ice ? 0.38 : 0.62);
                    moons = rng.Next(2, 5);
                    if (ice)
                    {
                        cMain = new Color(0.42f, 0.70f, 0.94f);
                        cAcc = new Color(0.75f, 0.90f, 1.00f);
                        cRing = new Color(0.66f, 0.84f, 0.98f, 0.48f);
                    }
                    else
                    {
                        cMain = rng.NextDouble() < 0.5 ? new Color(0.86f, 0.68f, 0.48f) : new Color(0.78f, 0.52f, 0.40f);
                        cAcc = new Color(0.96f, 0.86f, 0.72f);
                        cRing = new Color(0.92f, 0.80f, 0.58f, 0.58f);
                    }
                }

                SystemPlanets.Add(new SolarPlanet
                {
                    Name = rootName + " " + Roman[Mathf.Min(i, Roman.Length - 1)],
                    Kind = kind,
                    Habitable = habitable,
                    OrbitIndex = i,
                    OrbitRadius = orbitR,
                    OrbitSpeed = Mathf.Lerp(0.18f, 0.038f, frac),
                    StartAngle = (float)(rng.NextDouble() * Math.PI * 2.0),
                    VisualSize = visSize,
                    HasRings = rings,
                    Moons = moons,
                    ColorMain = cMain,
                    ColorAccent = cAcc,
                    RingColor = cRing,
                    Seed = rng.Next(1000, int.MaxValue),
                    Profile = prof
                });
            }

            // Default selection to the first habitable planet (or Terran if present)
            SelectedPlanetIndex = habStart;
            for (int i = 0; i < SystemPlanets.Count; i++)
                if (SystemPlanets[i].Kind == PlanetKind.Terran) { SelectedPlanetIndex = i; break; }
        }

        public static string KindLabelUa(PlanetKind k) => k switch
        {
            PlanetKind.Molten => "Розпечене ядро",
            PlanetKind.Arid => "Посушливий світ",
            PlanetKind.Terran => "Земноподібна планета",
            PlanetKind.Oceanic => "Океанічний світ",
            PlanetKind.Tundra => "Холодний світ",
            PlanetKind.GasGiant => "Газовий гігант",
            PlanetKind.IceGiant => "Крижаний гігант",
            _ => "Планета"
        };

        public static string KindLabelEn(PlanetKind k) => k switch
        {
            PlanetKind.Molten => "Molten Core",
            PlanetKind.Arid => "Arid World",
            PlanetKind.Terran => "Terran World",
            PlanetKind.Oceanic => "Oceanic World",
            PlanetKind.Tundra => "Tundra World",
            PlanetKind.GasGiant => "Gas Giant",
            PlanetKind.IceGiant => "Ice Giant",
            _ => "Planet"
        };
    }
}
