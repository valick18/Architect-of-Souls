using System;
using UnityEngine;

namespace VillageLife.Core
{
    /// <summary>
    /// Drives SimulationTime from the Unity frame loop and broadcasts fixed simulation ticks.
    /// Ticks run in a time-sliced loop with a real-time budget per frame (12 ms normally, 40 ms in fast mode);
    /// ticks that do not fit stay in a small backlog. The backlog is capped, so when the world is too heavy the
    /// effective speed simply drops (see <see cref="EffectiveSpeed"/>) instead of spiralling.
    /// <see cref="SkipAhead"/> simulates a fixed amount of game time as fast as the budget allows, over several
    /// frames, while the world keeps rendering.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class SimulationClock : MonoBehaviour
    {
        public const float NormalBudgetMs = 9f;
        public const float FastBudgetMs = 14f;
        public const float DevTurboBudgetMs = 240f;
        public bool IsDevTurbo90 { get; private set; }
        /// <summary>The backlog never holds more than this much real time worth of ticks at the current speed.</summary>
        public const float BacklogSeconds = 0.25f;
        const int MinBacklogTicks = 4;
        const int MeasureBuckets = 4;
        const float MeasureBucketSeconds = 0.25f;   // 4 x 0.25 s = EffectiveSpeed over the last second

        /// <summary>Lower-case fragments of Notifications that stop a skip when <see cref="StopOnEvents"/> is on:
        /// births, deaths, extinction, discoveries, technologies, new settlements.</summary>
        public static readonly string[] ImportantEventKeywords =
        {
            "народи", "помер", "вимерло", "знайш", "відкрило технологію", "навчили", "засновано", "заснувала"
        };

        /// <summary>True while the game runs at 16x or more, or while skipping. Audio/FX may read it to stay quiet.</summary>
        public static bool FastMode { get; private set; }

        public SimulationTime State { get; private set; } = new SimulationTime();

        /// <summary>Raised once per simulation tick. Argument: game minutes elapsed in the tick.</summary>
        public event Action<float> Tick;

        /// <summary>Raised when a skip ends: completed, cancelled or stopped by an important event
        /// (see <see cref="LastSkipCancelled"/>, <see cref="SkipStopReason"/>).</summary>
        public event Action SkipFinished;

        /// <summary>Measured game speed (multiple of 1x) over the last second. Equals the requested speed until
        /// enough frames have been measured; while skipping it is the skip speed.</summary>
        public float EffectiveSpeed { get; private set; } = 1f;
        public bool EffectiveSpeedMeasured => _filled >= 2;
        /// <summary>Ticks waiting to run (normal play only).</summary>
        public int Backlog => _backlog;

        public bool IsSkipping => _skipTotal > 0;
        public float SkipProgress01 => _skipTotal > 0 ? Mathf.Clamp01(1f - (float)((double)_skipRemaining / _skipTotal)) : 0f;
        public float SkipTotalMinutes => _skipTotal * SimulationTime.TickMinutes;
        public float SkipRemainingMinutes => _skipRemaining * SimulationTime.TickMinutes;
        /// <summary>True while a skip is waiting because the game is paused (Space, game menu).</summary>
        public bool IsSkipHeld => IsSkipping && State.IsPaused;
        public bool LastSkipCancelled { get; private set; }
        /// <summary>Text of the notification that stopped the last skip, or null.</summary>
        public string SkipStopReason { get; private set; }
        /// <summary>Stop a skip when an important event (birth, death, discovery...) is posted. Default off.</summary>
        public bool StopOnEvents { get; set; }

        int _backlog;
        long _skipTotal, _skipRemaining;
        bool _inTicks, _cancelRequested;
        string _cancelReason;

        readonly double[] _bucketMinutes = new double[MeasureBuckets];
        readonly float[] _bucketReal = new float[MeasureBuckets];
        int _bucket, _filled, _measureKey = int.MinValue;
        double _curMinutes;
        float _curReal;

        void OnEnable() => Notifications.Posted += OnNotification;

        void OnDisable()
        {
            Notifications.Posted -= OnNotification;
            FastMode = false;
        }

        void Update()
        {
            float dt = UnityEngine.Time.unscaledDeltaTime;
            double before = State.TotalMinutes;
            if (IsSkipping) RunSkip(); else RunNormal(dt);
            FastMode = IsSkipping || (!State.IsPaused && State.IsFastSpeed);
            Measure(dt, State.TotalMinutes - before);
        }

        // ---------------------------------------------------------------- normal play

        void RunNormal(float dt)
        {
            int n = State.Advance(dt);
            if (State.IsPaused) { _backlog = 0; return; }
            _backlog += n;
            int cap = BacklogCap(State.Speed);
            if (_backlog > cap) _backlog = cap;   // over budget: the effective speed drops instead of spiralling
            if (_backlog <= 0) return;

            long deadline = System.Diagnostics.Stopwatch.GetTimestamp() + MsToTimestamp(State.IsFastSpeed ? FastBudgetMs : NormalBudgetMs);
            _inTicks = true;
            try
            {
                while (_backlog > 0)
                {
                    _backlog--;
                    RunOneTick();
                    if (System.Diagnostics.Stopwatch.GetTimestamp() >= deadline) break; // at least one tick per frame always runs
                }
            }
            finally { _inTicks = false; }
        }

        static int BacklogCap(float speed)
        {
            int perWindow = Mathf.CeilToInt(BacklogSeconds * SimulationTime.GameMinutesPerRealSecond * speed / SimulationTime.TickMinutes);
            return Mathf.Max(MinBacklogTicks, perWindow);
        }

        void RunOneTick()
        {
            State.CommitTick();
            Tick?.Invoke(SimulationTime.TickMinutes);
        }

        void RunTurboTick90(int mult)
        {
            for (int i = 0; i < mult; i++) State.CommitTick();
            Tick?.Invoke(SimulationTime.TickMinutes * mult);
        }

        static long MsToTimestamp(float ms) => (long)(System.Diagnostics.Stopwatch.Frequency * (ms / 1000.0));

        // ---------------------------------------------------------------- skip / fast-forward

        /// <summary>Simulates the given game minutes as fast as possible over several frames (~40 ms per frame).
        /// Calling it while a skip runs adds to the remaining time. Unpauses the game if it was paused; pausing
        /// later (Space, game menu) holds the skip until the game resumes.</summary>
        public void SkipAhead(float gameMinutes)
        {
            if (float.IsNaN(gameMinutes) || gameMinutes <= 0f) return;
            long ticks = (long)Math.Ceiling(gameMinutes / SimulationTime.TickMinutes - 1e-4);
            if (ticks <= 0) ticks = 1;
            if (!IsSkipping)
            {
                _skipTotal = 0;
                _skipRemaining = 0;
                _cancelRequested = false;
                _cancelReason = null;
                SkipStopReason = null;
                LastSkipCancelled = false;
            }
            _skipTotal += ticks;
            _skipRemaining += ticks;
            _backlog = 0;
            if (State.IsPaused) State.TogglePause();
            FastMode = true;
        }

        /// <summary>Stage 90: Developer-only Headless Turbo simulation (disables 3D camera rendering &amp; gives 150ms/frame to real ticks).</summary>
        public void StartDevTurboSkip90(float gameMinutes)
        {
            SkipAhead(gameMinutes);
            IsDevTurbo90 = true;
            var cam = GameRoot.Instance != null && GameRoot.Instance.CameraRig != null ? GameRoot.Instance.CameraRig.Cam : null;
            if (cam != null) cam.enabled = false;
        }

        /// <summary>Stops the running skip (the time simulated so far stays). Safe to call from a Tick handler.</summary>
        public void CancelSkip() => RequestCancel(null);

        void RequestCancel(string reason)
        {
            if (!IsSkipping) return;
            _cancelRequested = true;
            if (reason != null && _cancelReason == null) _cancelReason = reason;
            if (!_inTicks) FinishSkip(true);
        }

        void RunSkip()
        {
            if (_cancelRequested) { FinishSkip(true); return; }
            if (State.IsPaused) return; // held: Space or the game menu paused the game
            long deadline = System.Diagnostics.Stopwatch.GetTimestamp() + MsToTimestamp(IsDevTurbo90 ? DevTurboBudgetMs : FastBudgetMs);
            _inTicks = true;
            try
            {
                while (_skipRemaining > 0 && !_cancelRequested)
                {
                    if (IsDevTurbo90 && _skipRemaining >= 10)
                    {
                        _skipRemaining -= 10;
                        RunTurboTick90(10); // Stage 90 (report 131008): 5-min coarse tick achieves true 1500x-2500x speed!
                    }
                    else
                    {
                        _skipRemaining--;
                        RunOneTick();
                    }
                    if (System.Diagnostics.Stopwatch.GetTimestamp() >= deadline) break;
                }
            }
            finally { _inTicks = false; }
            if (_cancelRequested) FinishSkip(true);
            else if (_skipRemaining <= 0) FinishSkip(false);
        }

        void FinishSkip(bool cancelled)
        {
            if (!IsSkipping) return;
            if (IsDevTurbo90)
            {
                IsDevTurbo90 = false;
                var cam = GameRoot.Instance != null && GameRoot.Instance.CameraRig != null ? GameRoot.Instance.CameraRig.Cam : null;
                if (cam != null) cam.enabled = true;
            }
            _skipTotal = 0;
            _skipRemaining = 0;
            _cancelRequested = false;
            LastSkipCancelled = cancelled;
            SkipStopReason = cancelled ? _cancelReason : null;
            _cancelReason = null;
            _backlog = 0;
            FastMode = !State.IsPaused && State.IsFastSpeed;
            SkipFinished?.Invoke();
        }

        void OnNotification(Notifications.Entry e)
        {
            if (!StopOnEvents || !IsSkipping || _cancelRequested || string.IsNullOrEmpty(e.Text)) return;
            if (IsImportantEvent(e.Text)) RequestCancel(e.Text);
        }

        public static bool IsImportantEvent(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string lower = text.ToLowerInvariant();
            for (int i = 0; i < ImportantEventKeywords.Length; i++)
                if (lower.IndexOf(ImportantEventKeywords[i], StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        // ---------------------------------------------------------------- effective speed

        void Measure(float dt, double minutes)
        {
            int key = IsSkipping ? -1 : (State.IsPaused ? 0 : State.SpeedIndex);
            if (key != _measureKey)
            {
                _measureKey = key;
                _filled = 0;
                _bucket = 0;
                _curMinutes = 0.0;
                _curReal = 0f;
                if (!IsSkipping) EffectiveSpeed = State.Speed;
            }
            if (key == 0) { EffectiveSpeed = 0f; return; }
            if (minutes < 0.0) minutes = 0.0;       // a save was loaded this frame
            _curMinutes += minutes;
            _curReal += Mathf.Max(0f, dt);
            if (_curReal < MeasureBucketSeconds) return;

            _bucketMinutes[_bucket] = _curMinutes;
            _bucketReal[_bucket] = _curReal;
            _bucket = (_bucket + 1) % MeasureBuckets;
            if (_filled < MeasureBuckets) _filled++;
            _curMinutes = 0.0;
            _curReal = 0f;

            double sumMinutes = 0.0;
            float sumReal = 0f;
            for (int i = 0; i < _filled; i++)
            {
                int b = (_bucket - 1 - i + MeasureBuckets * 2) % MeasureBuckets;
                sumMinutes += _bucketMinutes[b];
                sumReal += _bucketReal[b];
            }
            if (sumReal > 1e-4f) EffectiveSpeed = (float)(sumMinutes / (sumReal * SimulationTime.GameMinutesPerRealSecond));
        }
    }
}
