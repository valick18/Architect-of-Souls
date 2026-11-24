using UnityEngine;

namespace VillageLife.Core
{
    public enum Season { Spring, Summer, Autumn, Winter }

    /// <summary>Pure game-time model. Advances in fixed ticks of game minutes, independent of FPS.</summary>
    [System.Serializable]
    public sealed class SimulationTime
    {
        /// <summary>Indices 0..4 (pause, 1x, 2x, 4x, 8x) are stable: they are stored in saves and used by hotkeys.
        /// Indices 5..8 are the fast-forward speeds.</summary>
        public static readonly float[] SpeedSteps = { 0f, 1f, 2f, 4f, 8f, 16f, 32f, 64f, 128f };
        public static readonly string[] SpeedLabels = { "Пауза", "1x", "2x", "4x", "8x", "16x", "32x", "64x", "128x" };
        public const int NormalSpeedCount = 5;              // indices 0..4: the classic speeds
        public const int FirstFastSpeedIndex = 5;           // 16x
        public const float FastSpeedThreshold = 16f;        // at or above this speed the game is in "fast mode"
        public const float GameMinutesPerRealSecond = 2f;   // 1x: one game day = 12 real minutes
        public const float TickMinutes = 0.5f;              // length of one simulation tick
        public const float MaxFrameSeconds = 0.25f;         // longer frames are clamped (hitches do not jump the world)
        // 0.25 s * 2 min/s * 128x / 0.5 min = 128 ticks; 256 leaves headroom and still protects against a spiral of death.
        public const int MaxTicksPerAdvance = 256;
        public const int MinutesPerDay = 1440;
        // Stage 61: 3 days per season (12 days per year), synchronized 1:1 with SpeciesDefinition.GameDaysPerYear so 1 calendar year = +1 year of villager age!
        public const int DaysPerSeason = 3;
        public const int DaysPerYear = DaysPerSeason * 4;

        public double TotalMinutes = 8 * 60;  // day 1, 08:00 at longitude 0
        public long TickCount;
        public int SpeedIndex = 1;
        float _accumulator;
        int _resumeSpeed = 1;

        public float Speed => SpeedSteps[Mathf.Clamp(SpeedIndex, 0, SpeedSteps.Length - 1)];
        public bool IsPaused => SpeedIndex == 0;
        public bool IsFastSpeed => Speed >= FastSpeedThreshold;
        public string SpeedLabel => SpeedLabelOf(SpeedIndex);
        public float TickAlpha => Mathf.Clamp01(_accumulator / TickMinutes);
        public int Day => (int)(TotalMinutes / MinutesPerDay) + 1;
        public float HourOfDay => (float)(TotalMinutes % MinutesPerDay / 60.0);
        public int Year => (Day - 1) / DaysPerYear + 1;
        public Season Season => (Season)((Day - 1) / DaysPerSeason % 4);
        public float YearProgress => (float)(TotalMinutes / MinutesPerDay % DaysPerYear / DaysPerYear);

        /// <summary>Label of a speed index ("Пауза", "1x" ... "128x").</summary>
        public static string SpeedLabelOf(int index) => SpeedLabels[Mathf.Clamp(index, 0, SpeedLabels.Length - 1)];

        public void SetSpeedIndex(int index)
        {
            index = Mathf.Clamp(index, 0, SpeedSteps.Length - 1);
            if (index == 0 && SpeedIndex != 0) _resumeSpeed = SpeedIndex;
            SpeedIndex = index;
        }

        public void TogglePause() => SetSpeedIndex(IsPaused ? _resumeSpeed : 0);

        /// <summary>Accumulates real time and returns how many ticks must run now.</summary>
        public int Advance(float realSeconds)
        {
            if (IsPaused) return 0;
            _accumulator += Mathf.Min(realSeconds, MaxFrameSeconds) * GameMinutesPerRealSecond * Speed;
            int ticks = 0;
            while (_accumulator >= TickMinutes && ticks < MaxTicksPerAdvance)
            {
                _accumulator -= TickMinutes;
                ticks++;
            }
            if (ticks == MaxTicksPerAdvance) _accumulator = Mathf.Min(_accumulator, TickMinutes * 0.99f);
            return ticks;
        }

        public void CommitTick()
        {
            TotalMinutes += TickMinutes;
            TickCount++;
        }
    }
}
