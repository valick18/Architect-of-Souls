using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.Saving;
using VillageLife.UI.Toolkit;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>
    /// Time window (opened with the "»" button of the top bar): fast speeds 16x..128x, skip-ahead presets with a
    /// progress bar and "Зупинити", the "stop on important event" toggle. Also handles the hotkeys of the
    /// appended GameActions (Speed16..Speed128, SkipDay), because InteractionController only knows Speed1..Speed8.
    /// Buttons only call SimulationClock methods that are safe outside a tick; the clock runs the ticks in its Update.
    /// Stage 26: drawn with UI Toolkit (UiToolkitRoot) instead of IMGUI; the texts are refreshed every frame but a label
    /// is only rebuilt when the values it shows have changed.
    /// </summary>
    public sealed class TimeControlPanel : MonoBehaviour, IUiPanel
    {
        const float WindowWidth = 440f;
        const float WindowHeight = 590f;
        const float Pad = 16f;
        const float Inner = WindowWidth - Pad * 2f;
        const float RightColumn = 390f;   // VillagerPanel / BuildingPanel occupy w-380 .. w-10 from y = 56
        const float WakeUpHour = 7f;
        const string IdleText = "Перемотка не триває. Світ і далі видно під час перемотки.";

        public static TimeControlPanel Instance { get; private set; }

        static readonly string[] SeasonNames = { "Весна", "Літо", "Осінь", "Зима" };

        static readonly Color TitleColor = new Color(1f, 0.92f, 0.75f);     // UiStyles.Title
        static readonly Color HeaderColor = new Color(0.95f, 0.85f, 0.6f);  // UiStyles.Header
        static readonly Color SmallColor = new Color(0.70f, 0.75f, 0.80f);  // UiStyles.Small
        static readonly Color ToggleColor = new Color(0.92f, 0.94f, 0.96f);
        static readonly Color BarColor = new Color(0.45f, 0.8f, 1f);

        SimulationClock _clock;
        bool _visible;
        string _lastResult;

        // Stage 26: UI Toolkit elements and what they show
        VisualElement _win, _skipBox, _idleBox, _barFill, _check;
        Label _status, _skipLine, _idleLine, _hint, _stopLabel;
        Button[] _speedButtons;
        TextField _customAmount69;
        Button _customUnitBtn69;
        int _customUnit69 = 3; // 0 = hours, 1 = days, 2 = seasons, 3 = years
        static readonly string[] UnitNames69 = { "годин", "днів", "сезонів", "років" };
        bool _shown;
        float _shownLeft = float.NaN, _barShown = -1f, _hintNext;
        int _speedShown = int.MinValue, _stopShown = -1, _skipShown = -1;
        string _resultShown;
        int _sDay = -1, _sYear = -1, _sSeason = -1, _sMode = -1, _sValue = int.MinValue, _sEff = int.MinValue;
        int _kHeld = -1, _kPct = int.MinValue, _kRemain = -1, _kSec = int.MinValue, _kEff = int.MinValue;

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
            UiToolkitRoot.Ensure(gameObject);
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
            SetShown(false);   // like the old OnGUI: a disabled component draws nothing
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_win != null) _win.RemoveFromHierarchy();
        }

        public bool ContainsPointer(Vector2 guiPosition) => _visible && _shown && PointOnWindow(guiPosition);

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
            if (_clock != null && !ModalOpen && !TextFieldFocused())
            {
                var t = _clock.State;
                // Stage 27: a warning first when all the people may die meanwhile (SkipWarningPanel)
                if (InputService.Pressed(GameAction.Speed16)) SkipWarningPanel.RequestSpeed(_clock, 5);
                if (InputService.Pressed(GameAction.Speed32)) SkipWarningPanel.RequestSpeed(_clock, 6);
                if (InputService.Pressed(GameAction.Speed64)) SkipWarningPanel.RequestSpeed(_clock, 7);
                if (InputService.Pressed(GameAction.Speed128)) SkipWarningPanel.RequestSpeed(_clock, 8);
                if (InputService.Pressed(GameAction.SkipDay)) SkipWarningPanel.RequestSkip(_clock, SimulationTime.MinutesPerDay);
                if (_visible && InputService.Pressed(GameAction.Cancel)) _visible = false;
            }
            if (_win == null) Build();
            RefreshUi();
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

        // ---------------------------------------------------------------- UI Toolkit (stage 26)

        void Build()
        {
            var ui = UiToolkitRoot.Instance;
            if (ui == null || ui.Root == null) return;
            _win = new VisualElement();
            var s = _win.style;
            s.position = Position.Absolute;
            s.left = 10f;
            s.top = 54f;
            s.width = WindowWidth;
            s.height = WindowHeight;
            s.flexDirection = FlexDirection.Column;
            s.flexShrink = 0f;
            s.overflow = Overflow.Hidden;
            s.backgroundColor = UiToolkitRoot.PanelBg;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = UiToolkitRoot.PanelBorder;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1f;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 8f;
            // border-box sizing: 1 px border + 15 px padding = the old 16 px margin, the content stays Inner wide
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = Pad - 1f;
            s.display = DisplayStyle.None;

            // ---- title + close ----
            var head = Line(30f, 8f);
            var title = MakeLabel("Час і перемотка", 20, TitleColor, true, Inner - 96f, 30f);
            title.style.whiteSpace = WhiteSpace.NoWrap;
            title.style.unityTextAlign = TextAnchor.MiddleLeft;
            head.Add(title);
            head.Add(Gap());
            head.Add(Btn("Закрити", 90f, 28f, 0f, () => _visible = false));
            _win.Add(head);

            _status = MakeLabel("", 13, SmallColor, false, Inner, 22f);
            _status.style.whiteSpace = WhiteSpace.NoWrap;
            _status.style.overflow = Overflow.Hidden;
            _status.style.marginBottom = 4f;
            _win.Add(_status);

            // ---- fast speeds ----
            _win.Add(Section("Швидка гра"));
            int fastCount = SimulationTime.SpeedSteps.Length - SimulationTime.FirstFastSpeedIndex;
            float bw = (Inner - (fastCount - 1) * 6f) / fastCount;
            var speeds = Line(30f, 8f);
            _speedButtons = new Button[fastCount];
            for (int i = 0; i < fastCount; i++)
            {
                int idx = SimulationTime.FirstFastSpeedIndex + i;
                var b = Btn(SimulationTime.SpeedLabelOf(idx), bw, 30f, i > 0 ? 6f : 0f, () =>
                {
                    if (_clock != null) SkipWarningPanel.RequestSpeed(_clock, idx);   // Stage 27
                });
                _speedButtons[i] = b;
                speeds.Add(b);
            }
            _win.Add(speeds);

            // ---- skip presets ----
            _win.Add(Section("Перемотати вперед"));
            float cw = (Inner - 6f) * 0.5f;
            int day = SimulationTime.MinutesPerDay;
            var r1 = Line(30f, 4f);
            r1.Add(Preset("+1 година", 60f, cw, 0f));
            r1.Add(Preset("+6 годин", 360f, cw, 6f));
            _win.Add(r1);
            var r2 = Line(30f, 4f);
            r2.Add(Preset("+1 доба", day, cw, 0f));
            r2.Add(Preset("До ранку (07:00)", -1f, cw, 6f));
            _win.Add(r2);
            var r3 = Line(30f, 4f);
            // Stage 67: match actual game calendar (3 days = 1 season, 6 days = 2 seasons / half-year, 12 days = 1 year)
            r3.Add(Preset("+1 сезон (" + SimulationTime.DaysPerSeason + " д.)", (float)SimulationTime.DaysPerSeason * day, cw, 0f));
            r3.Add(Preset("+пів року (" + (SimulationTime.DaysPerSeason * 2) + " д.)", (float)(SimulationTime.DaysPerSeason * 2) * day, cw, 6f));
            _win.Add(r3);
            var r4 = Line(30f, 8f);
            r4.Add(Preset("+1 рік (" + SimulationTime.DaysPerYear + " д.)", (float)SimulationTime.DaysPerYear * day, Inner, 0f));
            _win.Add(r4);

            // ---- Stage 69: custom time skip (user-specified amount + unit + "Перемотати" button) ----
            _win.Add(Section("Свій проміжок часу"));
            var rCustom = Line(32f, 10f);
            _customAmount69 = new TextField { value = "5" };
            _customAmount69.style.width = 64f;
            _customAmount69.style.height = 30f;
            _customAmount69.style.marginRight = 4f;
            _customAmount69.style.flexShrink = 0f;
            _customAmount69.style.fontSize = 14;
            TextInputFocus.StyleField31(_customAmount69, 30f, 14);
            rCustom.Add(_customAmount69);

            _customUnitBtn69 = Btn(UnitNames69[_customUnit69], 92f, 30f, 0f, () =>
            {
                _customUnit69 = (_customUnit69 + 1) % UnitNames69.Length;
                if (_customUnitBtn69 != null) _customUnitBtn69.text = Loc.Tr(UnitNames69[_customUnit69]);
            });
            rCustom.Add(_customUnitBtn69);

            var goCustom = Btn("Перемотати", 100f, 30f, 4f, StartCustomSkip69);
            goCustom.style.width = StyleKeyword.Auto;
            goCustom.style.flexGrow = 1f;
            goCustom.style.flexShrink = 1f;
            goCustom.style.marginRight = 0f;
            UiToolkitRoot.SetOn(goCustom, true);
            rCustom.Add(goCustom);
            _win.Add(rCustom);

            // ---- stop on important events (a check box) ----
            _win.Add(StopToggle());
            var note = MakeLabel("народження, смерть, відкриття, нова технологія чи поселення", 13, SmallColor, false, Inner - 20f, 0f);
            note.style.marginLeft = 20f;
            note.style.minHeight = 20f;
            note.style.marginBottom = 8f;
            _win.Add(note);

            // ---- skip progress (fixed height so the window does not jump) ----
            var area = new VisualElement();
            area.style.height = 74f;
            area.style.width = Inner;
            area.style.flexShrink = 0f;
            _skipBox = new VisualElement();
            _skipBox.style.display = DisplayStyle.None;
            var track = new VisualElement();
            track.style.width = Inner;
            track.style.height = 14f;
            track.style.marginTop = 4f;
            track.style.marginBottom = 6f;
            track.style.flexShrink = 0f;
            track.style.backgroundColor = new Color(0f, 0f, 0f, 0.5f);
            _barFill = new VisualElement();
            _barFill.style.height = 14f;
            _barFill.style.width = new Length(0f, LengthUnit.Percent);
            _barFill.style.backgroundColor = BarColor;
            _barFill.pickingMode = PickingMode.Ignore;
            track.Add(_barFill);
            _skipBox.Add(track);
            var skipRow = Line(50f, 0f);
            skipRow.style.alignItems = Align.FlexStart;
            _skipLine = MakeLabel("", 13, SmallColor, false, Inner - 120f, 44f);
            _skipLine.style.overflow = Overflow.Hidden;
            skipRow.Add(_skipLine);
            skipRow.Add(Gap());
            var stop = Btn("Зупинити", 110f, 30f, 0f, () =>
            {
                if (_clock != null) _clock.CancelSkip();
            });
            UiToolkitRoot.SetOn(stop, true);   // UiStyles.ButtonActive
            skipRow.Add(stop);
            _skipBox.Add(skipRow);
            area.Add(_skipBox);
            _idleBox = new VisualElement();
            _idleLine = MakeLabel("", 13, SmallColor, false, Inner, 70f);
            _idleLine.style.overflow = Overflow.Hidden;
            _idleBox.Add(_idleLine);
            area.Add(_idleBox);
            _win.Add(area);

            // ---- hotkeys hint (the rest of the window) ----
            _hint = MakeLabel("", 13, SmallColor, false, Inner, 0f);
            _hint.style.flexGrow = 1f;
            _hint.style.overflow = Overflow.Hidden;
            _win.Add(_hint);

            ui.Add(_win);
        }

        void SetShown(bool show)
        {
            if (_win == null) { _shown = false; return; }
            if (show == _shown) return;
            _shown = show;
            _win.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show)
            {
                _hintNext = 0f;
                _win.BringToFront();
            }
        }

        /// <summary>Every frame while shown; each element is only touched when what it shows has changed.</summary>
        void RefreshUi()
        {
            SetShown(_visible && _clock != null && _win != null && !VillageLife.UI.MainMenuPanel.IsBlocking);   // Stage 13: nothing but the main menu
            if (!_shown) return;

            float left = Mathf.Round(Mathf.Max(10f, PanelWidth() - RightColumn - WindowWidth));
            if (float.IsNaN(_shownLeft) || Mathf.Abs(left - _shownLeft) > 0.5f)
            {
                _shownLeft = left;
                _win.style.left = left;
            }

            if (Time.unscaledTime >= _hintNext)
            {
                _hintNext = Time.unscaledTime + 1f;   // key names change only when rebound
                string hint = HintText();
                if (hint != _hint.text) _hint.text = hint;
                _kHeld = -1;                          // the paused skip line names the pause key too
            }

            var t = _clock.State;
            UpdateStatus(t);

            if (t.SpeedIndex != _speedShown)
            {
                _speedShown = t.SpeedIndex;
                for (int i = 0; i < _speedButtons.Length; i++)
                    UiToolkitRoot.SetOn(_speedButtons[i], t.SpeedIndex == SimulationTime.FirstFastSpeedIndex + i);
            }

            int stop = _clock.StopOnEvents ? 1 : 0;
            if (stop != _stopShown)
            {
                _stopShown = stop;
                _check.style.display = stop == 1 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            int skipping = _clock.IsSkipping ? 1 : 0;
            if (skipping != _skipShown)
            {
                _skipShown = skipping;
                _skipBox.style.display = skipping == 1 ? DisplayStyle.Flex : DisplayStyle.None;
                _idleBox.style.display = skipping == 1 ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (skipping == 1)
            {
                float p = Mathf.Clamp01(_clock.SkipProgress01);
                if (Mathf.Abs(p - _barShown) > 0.0005f)
                {
                    _barShown = p;
                    _barFill.style.width = new Length(p * 100f, LengthUnit.Percent);
                }
                UpdateSkipLine();
            }
            else
            {
                string r = string.IsNullOrEmpty(_lastResult) ? IdleText : _lastResult;
                if (r != _resultShown)
                {
                    _resultShown = r;
                    _idleLine.text = r;
                }
            }
        }

        void UpdateStatus(SimulationTime t)
        {
            int day = t.Day, year = t.Year, season = (int)t.Season, mode, value = 0, eff = int.MinValue;
            if (_clock.IsSkipping) { mode = 0; value = Mathf.RoundToInt(_clock.SkipProgress01 * 100f); }
            else if (t.IsPaused) mode = 1;
            else
            {
                mode = 2;
                value = t.SpeedIndex;
                if (_clock.EffectiveSpeedMeasured && _clock.EffectiveSpeed < t.Speed * 0.8f) eff = SpeedKey(_clock.EffectiveSpeed);
            }
            if (day == _sDay && year == _sYear && season == _sSeason && mode == _sMode && value == _sValue && eff == _sEff) return;
            _sDay = day; _sYear = year; _sSeason = season; _sMode = mode; _sValue = value; _sEff = eff;
            _status.text = StatusLine(t);
        }

        void UpdateSkipLine()
        {
            int held = _clock.IsSkipHeld ? 1 : 0;
            int remain = Mathf.Max(0, Mathf.CeilToInt(_clock.SkipRemainingMinutes));
            int pct = held == 1 ? -1 : Mathf.RoundToInt(_clock.SkipProgress01 * 100f);
            int sec = int.MinValue, eff = int.MinValue;
            if (held == 0 && _clock.EffectiveSpeedMeasured && _clock.EffectiveSpeed > 0.5f)
            {
                float seconds = _clock.SkipRemainingMinutes / (_clock.EffectiveSpeed * SimulationTime.GameMinutesPerRealSecond);
                sec = Mathf.CeilToInt(seconds);
                eff = SpeedKey(_clock.EffectiveSpeed);
            }
            if (held == _kHeld && remain == _kRemain && pct == _kPct && sec == _kSec && eff == _kEff) return;
            _kHeld = held; _kRemain = remain; _kPct = pct; _kSec = sec; _kEff = eff;
            _skipLine.text = SkipLine();
        }

        /// <summary>Changes exactly when FormatSpeed's text can change.</summary>
        static int SpeedKey(float speed) => speed < 0.95f ? -1 - Mathf.RoundToInt(speed * 100f) : Mathf.RoundToInt(speed);

        string HintText() =>
            "Клавіші: " + InputService.KeyName(GameAction.Speed16) + "–" + InputService.KeyName(GameAction.Speed128) +
            " — 16x…128x, " + InputService.KeyName(GameAction.SkipDay) + " — перемотати добу, " +
            InputService.KeyName(GameAction.Pause) + " — пауза (зупиняє і перемотку). Звичайні 1x–8x: " +
            InputService.KeyName(GameAction.Speed1) + "–" + InputService.KeyName(GameAction.Speed8) + ".";

        void PresetClicked(float minutes)
        {
            if (_clock == null) return;
            _lastResult = null;
            SkipWarningPanel.RequestSkip(_clock, minutes < 0f ? MinutesUntilMorning() : minutes);   // Stage 27: warn if all may die
        }

        void StartCustomSkip69()
        {
            if (_clock == null || _customAmount69 == null) return;
            string raw = (_customAmount69.value ?? "").Trim().Replace(',', '.');
            if (!float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float amount) || amount <= 0f)
            {
                Notifications.Post("Введіть додатне число для перемотки часу (наприклад, 5)");
                return;
            }
            amount = Mathf.Clamp(amount, 0.1f, 500f);
            float dayMin = SimulationTime.MinutesPerDay;
            float unitMin = _customUnit69 == 0 ? 60f
                          : _customUnit69 == 1 ? dayMin
                          : _customUnit69 == 2 ? SimulationTime.DaysPerSeason * dayMin
                          : SimulationTime.DaysPerYear * dayMin;
            PresetClicked(amount * unitMin);
        }

        // ---------------------------------------------------------------- element helpers

        /// <summary>A row of fixed height (the old IMGUI line) with the gap below it.</summary>
        static VisualElement Line(float height, float marginBottom)
        {
            var r = UiToolkitRoot.Row();
            r.style.width = Inner;
            r.style.height = height;
            r.style.marginBottom = marginBottom;
            r.style.flexShrink = 0f;
            return r;
        }

        static VisualElement Gap()
        {
            var e = new VisualElement();
            e.style.flexGrow = 1f;
            e.style.flexShrink = 1f;
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        static Label MakeLabel(string text, int size, Color color, bool bold, float width, float height)
        {
            var l = UiToolkitRoot.Label(text, size, color, bold);
            l.style.width = width;
            if (height > 0f) l.style.height = height;
            l.style.marginLeft = l.style.marginRight = 0f;
            l.style.flexShrink = 0f;
            return l;
        }

        static Label Section(string text)
        {
            var l = MakeLabel(text, 15, HeaderColor, true, Inner, 24f);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.unityTextAlign = TextAnchor.MiddleLeft;
            l.style.marginBottom = 2f;
            return l;
        }

        /// <summary>A button with an explicit size that never shrinks.</summary>
        static Button Btn(string text, float width, float height, float marginLeft, System.Action click)
        {
            var b = UiToolkitRoot.Button(text, null, click);
            b.style.width = width;
            b.style.minWidth = width;
            b.style.height = height;
            b.style.marginLeft = marginLeft;
            b.style.marginRight = 0f;
            b.style.flexShrink = 0f;
            return b;
        }

        Button Preset(string label, float minutes, float width, float marginLeft) =>
            Btn(label, width, 30f, marginLeft, () => PresetClicked(minutes));

        /// <summary>" Зупинити при важливій події" (the old GUI.Toggle): a box with a check mark and the label; the whole line is clickable.</summary>
        Button StopToggle()
        {
            var b = new Button(() =>
            {
                if (_clock != null) _clock.StopOnEvents = !_clock.StopOnEvents;
            }) { text = "" };
            var s = b.style;
            s.width = Inner;
            s.height = 24f;
            s.flexShrink = 0f;
            s.flexDirection = FlexDirection.Row;
            s.alignItems = Align.Center;
            s.justifyContent = Justify.FlexStart;
            s.backgroundColor = new Color(0f, 0f, 0f, 0f);
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 0f;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0f;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0f;

            var box = new VisualElement();
            box.pickingMode = PickingMode.Ignore;
            box.style.width = 14f;
            box.style.height = 14f;
            box.style.flexShrink = 0f;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.backgroundColor = new Color(0f, 0f, 0f, 0.35f);
            box.style.borderTopColor = box.style.borderBottomColor = box.style.borderLeftColor = box.style.borderRightColor = new Color(0.92f, 0.94f, 0.96f, 0.7f);
            box.style.borderTopWidth = box.style.borderBottomWidth = box.style.borderLeftWidth = box.style.borderRightWidth = 1f;
            box.style.borderTopLeftRadius = box.style.borderTopRightRadius = box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = 3f;
            _check = new VisualElement();
            _check.pickingMode = PickingMode.Ignore;
            _check.style.width = 8f;
            _check.style.height = 8f;
            _check.style.backgroundColor = UiToolkitRoot.Accent;
            _check.style.borderTopLeftRadius = _check.style.borderTopRightRadius = _check.style.borderBottomLeftRadius = _check.style.borderBottomRightRadius = 2f;
            _check.style.display = DisplayStyle.None;
            box.Add(_check);
            b.Add(box);

            _stopLabel = UiToolkitRoot.Label(" Зупинити при важливій події", 14, ToggleColor);
            _stopLabel.pickingMode = PickingMode.Ignore;
            _stopLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _stopLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            _stopLabel.style.marginLeft = 4f;
            b.Add(_stopLabel);

            b.RegisterCallback<MouseEnterEvent>(_ => _stopLabel.style.color = Color.white);
            b.RegisterCallback<MouseLeaveEvent>(_ => _stopLabel.style.color = ToggleColor);
            return b;
        }

        /// <summary>True when a GUI-space point (top-left origin, divided by UiScale) lies on the shown window.</summary>
        bool PointOnWindow(Vector2 gui)
        {
            if (_win == null || _win.panel == null) return false;
            Rect r = _win.worldBound;
            if (float.IsNaN(r.width) || float.IsNaN(r.height) || r.width <= 1f || r.height <= 1f)
                r = new Rect(float.IsNaN(_shownLeft) ? 10f : _shownLeft, 54f, WindowWidth, WindowHeight);   // not laid out yet
            var root = _win.panel.visualTree;
            Vector2 p = RuntimePanelUtils.ScreenToPanel(_win.panel, gui * UiScale.Factor);
            return root != null && r.Contains(p);
        }

        static float PanelWidth()
        {
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            if (root != null && root.panel != null && root.panel.visualTree != null)
            {
                float w = root.panel.visualTree.layout.width;
                if (!float.IsNaN(w) && w > 1f) return w;
            }
            return UiScale.VirtualWidth;
        }

        /// <summary>True while a UI Toolkit text field has the keyboard focus (hotkeys must not fire).</summary>
        static bool TextFieldFocused()
        {
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            var fc = root != null && root.panel != null ? root.panel.focusController : null;
            var focused = fc != null ? fc.focusedElement as VisualElement : null;
            if (focused == null) return false;
            return focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null;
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
