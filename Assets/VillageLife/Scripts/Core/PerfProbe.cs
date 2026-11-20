using System;
using System.Diagnostics;
using Unity.Profiling;

namespace VillageLife.Core
{
    /// <summary>Stage 30 (task part 12): times one system (Unity Profiler marker + milliseconds for the in-game overlay).</summary>
    public readonly struct PerfScope : IDisposable
    {
        readonly int _slot;
        readonly long _t0;

        public PerfScope(int slot)
        {
            _slot = slot;
            _t0 = Stopwatch.GetTimestamp();
            PerfProbe.Begin(slot);
        }

        public void Dispose() => PerfProbe.End(_slot, Stopwatch.GetTimestamp() - _t0);
    }

    /// <summary>
    /// Stage 30 (task part 12, "profile first"): named Profiler markers (VL.*) around the big systems and the time they
    /// take, read by PerfOverlay (F3) and written to a CSV (F4) for before / after comparisons.
    /// </summary>
    public static class PerfProbe
    {
        public const int Simulation = 0, Animals = 1, Nature = 2, Seasons = 3, Terrain = 4, Count = 5;
        public static readonly string[] Names = { "Simulation", "Animals", "WildNature", "Seasons", "Terrain" };
        static readonly ProfilerMarker[] Markers =
        {
            new ProfilerMarker("VL.Simulation"), new ProfilerMarker("VL.Animals"), new ProfilerMarker("VL.WildNature"),
            new ProfilerMarker("VL.Seasons"), new ProfilerMarker("VL.Terrain")
        };
        static readonly long[] Acc = new long[Count];
        public static double LastSaveMs, LastLoadMs;

        internal static void Begin(int slot) => Markers[slot].Begin();

        internal static void End(int slot, long ticks)
        {
            Markers[slot].End();
            Acc[slot] += ticks;
        }

        /// <summary>Milliseconds each system took since the last call (then starts again from zero).</summary>
        public static void Drain(double[] into)
        {
            for (int i = 0; i < Count && i < into.Length; i++)
            {
                into[i] = Acc[i] * 1000.0 / Stopwatch.Frequency;
                Acc[i] = 0;
            }
        }
    }
}
