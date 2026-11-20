using UnityEngine;
using VillageLife.Core;
using VillageLife.Saving;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>
    /// Time window (opened with the "»" button of the top bar): fast speeds 16x..128x, skip-ahead presets with a
    /// progress bar and "Зупинити", the "stop on important event" toggle. Also handles the hotkeys of the
    /// appended GameActions (Speed16..Speed128, SkipDay), because InteractionController only knows Speed1..Speed8.
    /// Buttons only call SimulationClock methods that are safe outside a tick; the clock runs the ticks in its Update.
    /// </summary>
    public sealed class TimeControlPanel : MonoBehaviour, IUiPanel
    {
        const float WindowWidth = 440f;
        const float Pad = 16f;
        const float RightColumn = 390f;   // VillagerPanel / BuildingPanel occupy w-380 .. w-10 from y = 56
        const float WakeUpHour = 7f;

        public static TimeControlPanel Instance { get; private set; }

        static readonly string[] SeasonNames = { "Весна", "Літо", "Осінь", "Зима" };

        SimulationClock _clock;
        bool _visible;
        Rect _rect;
        string _lastResult;
        GUIStyle _toggle;

        public bool Visible
        {
            get => _visible;
            set => _visible = value;
        }

        public void Init(SimulationClock clock)
        {
            if (_clock != null) _clock.SkipFinished -= OnSkipFinished;
            _clock = clock;
            Instance = this;
            if (_clock != null && isActiveAndEnabled) _clock.SkipFinished += OnSkipFinished;
        }

        public void Toggle() => _visible = !_visible;

        void OnEnable()
        {
            UiBlocker.Register(this);
            GameSession.SessionChanged += OnSessionChanged;
            if (_clock != null) { _clock.SkipFinished -= OnSkipFinished; _clock.SkipFinished += OnSkipFinished; }
        }

        void OnDisable()
        {
            UiBlocker.Unregister(this);
            GameSession.SessionChanged -= OnSessionChanged;
            if (_clock != null) _clock.SkipFinished -= OnSkipFinished;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool ContainsPointer(Vector2 guiPosition) => _visible && _rect.Contains(guiPosition);

        void OnSessionChanged()
        {
            // A loaded or new world must not continue a skip that was started in the old one.
            if (_clock != null && _clock.IsSkipping) _clock.CancelSkip();
            _lastResult = null;
        }

        void OnSkipFinished()
        {
            if (_clock == null) return;
            var t = _clock.State;
            string when = "день " + t.Day + ", рік " + t.Year;
            if (!_clock.LastSkipCancelled)
            {
                _lastResult = "Перемотку завершено: " + when + ".";
                Notifications.Post("Перемотку завершено: " + when);
            }
            else if (!string.IsNullOrEmpty(_clock.SkipStopReason))
            {
                _lastResult = "Зупинено через подію: " + _clock.SkipStopReason;
                Notifications.Post("Перемотку зупинено: важлива подія (" + when + ")");
            }
            else
            {
                _lastResult = "Перемотку зупинено: " + when + ".";
            }
        }

        static bool ModalOpen =>
            (SaveMenuPanel.Instance != null && SaveMenuPanel.Instance.IsOpen) ||
            (SettingsPanel.Instance != null && SettingsPanel.Instance.Visible);

        void Update()
        {
            if (_clock == null || ModalOpen) return;
            var t = _clock.State;
            if (InputService.Pressed(GameAction.Speed16)) t.SetSpeedIndex(5);
            if (InputService.Pressed(GameAction.Speed32)) t.SetSpeedIndex(6);
            if (InputService.Pressed(GameAction.Speed64)) t.SetSpeedIndex(7);
            if (InputService.Pressed(GameAction.Speed128)) t.SetSpeedIndex(8);
            if (InputService.Pressed(GameAction.SkipDay)) _clock.SkipAhead(SimulationTime.MinutesPerDay);
            if (_visible && InputService.Pressed(GameAction.Cancel)) _visible = false;
        }

        /// <summary>Game minutes until the next local 07:00 at the camera focus (longitude 0 without a camera).</summary>
        float MinutesUntilMorning()
        {
            float utc = _clock.State.HourOfDay;
            var root = GameRoot.Instance;
            float local = root != null && root.CameraRig != null ? SphericalMath.LocalSolarHour(utc, root.CameraRig.FocusDirection) : utc;
            float hours = (WakeUpHour - local) % 24f;
            if (hours < 0f) hours += 24f;
            float minutes = hours * 60f;
            if (minutes < 1f) minutes += SimulationTime.MinutesPerDay;
            return minutes;
        }

        void EnsureStyles()
        {
            UiStyles.Ensure();
            if (_toggle != null) return;
            _toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 14, wordWrap = true };
            var c = new Color(0.92f, 0.94f, 0.96f);
            _toggle.normal.textColor = c; _toggle.hover.textColor = Color.white;
            _toggle.active.textColor = c; _toggle.focused.textColor = c;
            _toggle.onNormal.textColor = c; _toggle.onHover.textColor = Color.white;
            _toggle.onActive.textColor = c; _toggle.onFocused.textColor = c;
        }

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            if (!_visible || _clock == null) { _rect = Rect.zero; return; }
            EnsureStyles();
            UiScale.Apply();
            GUI.depth = -50; // above the normal panels, below the game menu (-100) and settings (-110)
            float w = UiScale.VirtualWidth;
            var t = _clock.State;

            const float height = 520f;
            float wx = Mathf.Max(10f, w - RightColumn - WindowWidth);
            _rect = new Rect(Mathf.Round(wx), 54f, WindowWidth, height);
            GUI.Box(_rect, GUIContent.none, UiStyles.Panel);

            float x = _rect.x + Pad, y = _rect.y + Pad, inner = _rect.width - Pad * 2f;
            GUI.Label(new Rect(x, y, inner - 96f, 30f), "Час і перемотка", UiStyles.Title);
            if (GUI.Button(new Rect(x + inner - 90f, y, 90f, 28f), "Закрити", UiStyles.Button)) _visible = false;
            y += 38f;

            GUI.Label(new Rect(x, y, inner, 22f), StatusLine(t), UiStyles.Small);
            y += 26f;

            // ---- fast speeds ----
            GUI.Label(new Rect(x, y, inner, 24f), "Швидка гра", UiStyles.Header);
            y += 26f;
            int fastCount = SimulationTime.SpeedSteps.Length - SimulationTime.FirstFastSpeedIndex;
            float bw = (inner - (fastCount - 1) * 6f) / fastCount;
            for (int i = 0; i < fastCount; i++)
            {
                int idx = SimulationTime.FirstFastSpeedIndex + i;
                var style = t.SpeedIndex == idx ? UiStyles.ButtonActive : UiStyles.Button;
                if (GUI.Button(new Rect(x + i * (bw + 6f), y, bw, 30f), SimulationTime.SpeedLabelOf(idx), style))
                    t.SetSpeedIndex(idx);
            }
            y += 38f;

            // ---- skip presets ----
            GUI.Label(new Rect(x, y, inner, 24f), "Перемотати вперед", UiStyles.Header);
            y += 26f;
            float cw = (inner - 6f) * 0.5f;
            int day = SimulationTime.MinutesPerDay;
            PresetButton(new Rect(x, y, cw, 30f), "+1 година", 60f);
            PresetButton(new Rect(x + cw + 6f, y, cw, 30f), "+6 годин", 360f);
            y += 34f;
            PresetButton(new Rect(x, y, cw, 30f), "+1 доба", day);
            PresetButton(new Rect(x + cw + 6f, y, cw, 30f), "До ранку (07:00)", -1f);
            y += 34f;
            PresetButton(new Rect(x, y, cw, 30f), "+1 тиждень (7 д.)", 7f * day);
            PresetButton(new Rect(x + cw + 6f, y, cw, 30f), "+1 сезон (" + SimulationTime.DaysPerSeason + " д.)", (float)SimulationTime.DaysPerSeason * day);
            y += 34f;
            PresetButton(new Rect(x, y, inner, 30f), "+1 рік (" + SimulationTime.DaysPerYear + " д.)", (float)SimulationTime.DaysPerYear * day);
            y += 38f;

            bool stop = GUI.Toggle(new Rect(x, y, inner, 24f), _clock.StopOnEvents, " Зупинити при важливій події", _toggle);
            if (stop != _clock.StopOnEvents) _clock.StopOnEvents = stop;
            y += 24f;
            GUI.Label(new Rect(x + 20f, y, inner - 20f, 20f), "народження, смерть, відкриття, нова технологія чи поселення", UiStyles.Small);
            y += 28f;

            // ---- skip progress (fixed height so the window does not jump) ----
            if (_clock.IsSkipping)
            {
                UiStyles.Bar(new Rect(x, y + 4f, inner, 14f), _clock.SkipProgress01, new Color(0.45f, 0.8f, 1f));
                y += 24f;
                GUI.Label(new Rect(x, y, inner - 120f, 44f), SkipLine(), UiStyles.Small);
                if (GUI.Button(new Rect(x + inner - 110f, y, 110f, 30f), "Зупинити", UiStyles.ButtonActive)) _clock.CancelSkip();
                y += 50f;
            }
            else
            {
                GUI.Label(new Rect(x, y, inner, 70f), string.IsNullOrEmpty(_lastResult) ? "Перемотка не триває. Світ і далі видно під час перемотки." : _lastResult,
                    UiStyles.Small);
                y += 74f;
            }

            string hint = "Клавіші: " + InputService.KeyName(GameAction.Speed16) + "–" + InputService.KeyName(GameAction.Speed128) +
                          " — 16x…128x, " + InputService.KeyName(GameAction.SkipDay) + " — перемотати добу, " +
                          InputService.KeyName(GameAction.Pause) + " — пауза (зупиняє і перемотку). Звичайні 1x–8x: " +
                          InputService.KeyName(GameAction.Speed1) + "–" + InputService.KeyName(GameAction.Speed8) + ".";
            GUI.Label(new Rect(x, y, inner, _rect.yMax - Pad - y), hint, UiStyles.Small);
        }

        void PresetButton(Rect r, string label, float minutes)
        {
            if (!GUI.Button(r, label, UiStyles.Button)) return;
            _lastResult = null;
            _clock.SkipAhead(minutes < 0f ? MinutesUntilMorning() : minutes);
        }

        string StatusLine(SimulationTime t)
        {
            string date = "День " + t.Day + " · Рік " + t.Year + " · " + SeasonNames[(int)t.Season];
            if (_clock.IsSkipping) return date + "   ·   Перемотка " + Mathf.RoundToInt(_clock.SkipProgress01 * 100f) + "%";
            if (t.IsPaused) return date + "   ·   Пауза";
            string s = date + "   ·   Швидкість " + t.SpeedLabel;
            if (_clock.EffectiveSpeedMeasured && _clock.EffectiveSpeed < t.Speed * 0.8f)
                s += " (фактично " + FormatSpeed(_clock.EffectiveSpeed) + ")";
            return s;
        }

        string SkipLine()
        {
            if (_clock.IsSkipHeld)
                return "Призупинено (пауза). Залишилось " + FormatGameTime(_clock.SkipRemainingMinutes) + ". " +
                       InputService.KeyName(GameAction.Pause) + " — продовжити.";
            string s = Mathf.RoundToInt(_clock.SkipProgress01 * 100f) + "% · залишилось " + FormatGameTime(_clock.SkipRemainingMinutes);
            if (_clock.EffectiveSpeedMeasured && _clock.EffectiveSpeed > 0.5f)
            {
                float seconds = _clock.SkipRemainingMinutes / (_clock.EffectiveSpeed * SimulationTime.GameMinutesPerRealSecond);
                s += "\n≈ " + Mathf.CeilToInt(seconds) + " с · " + FormatSpeed(_clock.EffectiveSpeed);
            }
            return s;
        }

        /// <summary>"37x" (or "0.5x" below 1x).</summary>
        public static string FormatSpeed(float speed)
        {
            if (speed < 0.95f) return speed.ToString("0.0") + "x";
            return Mathf.RoundToInt(speed) + "x";
        }

        /// <summary>"3 д. 4 год.", "5 год. 30 хв.", "12 хв."</summary>
        public static string FormatGameTime(float minutes)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(minutes));
            int days = total / SimulationTime.MinutesPerDay;
            int hours = total % SimulationTime.MinutesPerDay / 60;
            int mins = total % 60;
            if (days > 0) return days + " д. " + hours + " год.";
            if (hours > 0) return hours + " год. " + mins + " хв.";
            return mins + " хв.";
        }
    }
}
