using System;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Audio;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.UI.Toolkit;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>
    /// Settings window: sound, graphics quality toggles and rebindable keys. Modal while visible.
    /// Key capture is read in Update (never in UI callbacks); while capturing, InputService.Suspended keeps game hotkeys silent.
    /// Stage 26 (UI Toolkit): the window is a UI Toolkit element over a dimmed full-screen overlay (the overlay blocks world
    /// clicks through UiToolkitRoot). It draws over the IMGUI main menu, which hides itself while the settings are visible.
    /// OnGUI only keeps an invisible full-screen click catcher so IMGUI panels below never get the clicks.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        const float WindowWidth = 680f;
        const float Pad = 20f;
        const float Inner = 636f;          // WindowWidth - 2 * Pad - borders, with a little slack
        const float MaxWindowHeight = 780f;
        const float KeyRowHeight = 32f;

        static readonly Color HeaderColor = new Color(0.95f, 0.85f, 0.6f);
        static readonly Color LabelColor = new Color(0.92f, 0.94f, 0.96f);
        static readonly Color SmallColor = new Color(0.70f, 0.75f, 0.80f);
        static readonly Color WarningColor = new Color(1f, 0.55f, 0.45f);

        public static SettingsPanel Instance { get; private set; }

        static readonly GameAction[] AllActions = (GameAction[])Enum.GetValues(typeof(GameAction));

        bool _visible;
        bool _capturing;
        GameAction _captureAction;
        int _releaseFrame = -1;     // frame from which InputService.Suspended may be cleared
        string _status;

        // ---- UI Toolkit elements
        VisualElement _overlay, _win;
        ScrollView _bodyScroll84;
        VisualElement _audioBox, _fxBox, _qualityRow;
        Label _noAudio, _noFx, _volumePct, _musicVolPct, _sfxVolPct, _ambVolPct, _nightPct, _uiScalePct, _statusLabel;
        Slider _volume, _musicVol, _sfxVol, _ambVol, _night, _uiScale;
        VisualElement _music, _post, _clouds, _shadows, _atmosphere, _fog, _compact, _skipWarn;
        Button[] _qualityButtons;
        Button[] _hintButtons;
        Button[] _keyButtons;
        int[] _keyState;
        bool _shown;
        float _shownHeight = -1f;
        int _shownQuality = -2, _shownHint = -2, _shownVolPct = -1, _shownMusicVolPct = -1, _shownSfxVolPct = -1, _shownAmbVolPct = -1, _shownNightPct = -1, _shownUiScalePct = -1, _statusMode = -1;

        public bool Visible
        {
            get => _visible;
            set
            {
                if (_visible == value) return;
                _visible = value;
                if (!value) EndCapture();
                else _status = null;
            }
        }

        public void Init()
        {
            Instance = this;
            UiToolkitRoot.Ensure(gameObject);
        }

        public void Toggle() => Visible = !Visible;

        void OnDisable()
        {
            _capturing = false;
            InputService.Suspended = false;
            if (_overlay != null) _overlay.style.display = DisplayStyle.None;
            _shown = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_overlay != null) _overlay.RemoveFromHierarchy();
        }

        /// <summary>Modal: while visible the whole screen belongs to the window. (World clicks are now blocked by the
        /// UI Toolkit overlay through UiToolkitRoot; kept for compatibility.)</summary>
        public bool ContainsPointer(Vector2 guiPosition) => _visible;

        void BeginCapture(GameAction a)
        {
            _capturing = true;
            _captureAction = a;
            _status = null;
            InputService.Suspended = true;
        }

        void EndCapture()
        {
            _capturing = false;
            // Keep the hotkeys silent until next frame so the captured key does not also trigger its action
            // (or Escape the Cancel handlers of other panels) in a script that updates after this one.
            _releaseFrame = Time.frameCount + 1;
        }

        void Update()
        {
            if (!_capturing && InputService.Suspended && _releaseFrame >= 0 && Time.frameCount >= _releaseFrame)
            {
                InputService.Suspended = false;
                _releaseFrame = -1;
            }
            if (_visible)
            {
                if (_capturing)
                {
                    if (InputService.TryGetAnyKeyDown(out string key))
                    {
                        if (key == "Escape")
                        {
                            _status = "Зміну клавіші скасовано.";
                        }
                        else
                        {
                            ApplyBinding(_captureAction, key);
                        }
                        EndCapture();
                    }
                }
                else if (!ToolkitTextFocused() && InputService.Pressed(GameAction.Cancel))
                {
                    Visible = false;
                }
            }
            UpdateUi();
        }

        void ApplyBinding(GameAction action, string key)
        {
            string old = InputService.CurrentBindings.TryGetValue(action, out var o) ? o : null;
            // If another action already uses this key, give it the previous key of this action (swap).
            GameAction? other = null;
            foreach (var kv in InputService.CurrentBindings)
                if (kv.Key != action && string.Equals(kv.Value, key, StringComparison.OrdinalIgnoreCase)) { other = kv.Key; break; }

            if (!InputService.Rebind(action, key))
            {
                _status = "Цю клавішу не можна призначити.";
                return;
            }
            if (other.HasValue && old != null) InputService.Rebind(other.Value, old);
            _status = InputService.DisplayName(action) + ": " + InputService.KeyName(action)
                      + (other.HasValue ? " (обміняно з «" + InputService.DisplayName(other.Value) + "»)" : "");
        }

        void ResetKeys()
        {
            InputService.ResetToDefaults();
            if (_capturing) { EndCapture(); }
            _status = "Клавіші скинуто до стандартних.";
        }

        // ------------------------------------------------------------------ UI Toolkit window

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;

            // Dimmed full-screen overlay (modal: catches every click, so world input and other windows stay untouched)
            _overlay = new VisualElement();
            _overlay.pickingMode = PickingMode.Position;
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = 0; _overlay.style.top = 0; _overlay.style.right = 0; _overlay.style.bottom = 0;
            _overlay.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
            _overlay.style.justifyContent = Justify.Center;
            _overlay.style.alignItems = Align.Center;
            _overlay.style.display = DisplayStyle.None;

            _win = UiToolkitRoot.Window("Налаштування", () => Visible = false, WindowWidth);
            _win.style.position = Position.Relative;   // centred by the overlay
            _win.style.flexShrink = 0;
            _win.style.height = MaxWindowHeight;
            _win.style.paddingLeft = Pad; _win.style.paddingRight = Pad;
            _win.style.paddingTop = 14; _win.style.paddingBottom = Pad;
            var closeX = _win.Q<Button>();     // the header × (keyboard submit must never press it)
            if (closeX != null) closeX.focusable = false;

            // Stage 84: One unified ScrollView for ALL settings (Language, Audio, Graphics, Hints, Controls)
            _bodyScroll84 = UiToolkitRoot.Scroll(4000f);
            _bodyScroll84.style.width = Inner + 4f;
            _bodyScroll84.style.flexGrow = 1;
            _bodyScroll84.style.flexShrink = 1;
            _bodyScroll84.style.flexBasis = 0;
            _bodyScroll84.style.marginTop = 4;
            _win.Add(_bodyScroll84);

            // ---- Stage 68: Language / Мова ----
            var langRow = FixedRow(Inner, 32f);
            langRow.style.marginBottom = 6;
            langRow.Add(Text("Мова / Language", 160f, 15, LabelColor));
            Button btnUk = null, btnEn = null;
            void RefreshLangBtns()
            {
                if (btnUk != null) UiToolkitRoot.SetOn(btnUk, !Loc.IsEn);
                if (btnEn != null) UiToolkitRoot.SetOn(btnEn, Loc.IsEn);
            }
            btnUk = UiToolkitRoot.Button("Українська", null, () => { Loc.Set(GameLang.Ukrainian); RefreshLangBtns(); });
            btnUk.focusable = false; btnUk.style.width = 135; btnUk.style.marginLeft = 8;
            btnEn = UiToolkitRoot.Button("English", null, () => { Loc.Set(GameLang.English); RefreshLangBtns(); });
            btnEn.focusable = false; btnEn.style.width = 135; btnEn.style.marginLeft = 8;
            langRow.Add(btnUk);
            langRow.Add(btnEn);
            RefreshLangBtns();
            AddFixed(langRow);

            var scaleRow = FixedRow(Inner, 30f);
            scaleRow.style.marginBottom = 8;
            scaleRow.Add(Text("Масштаб інтерфейсу", 160f, 15, LabelColor));
            _uiScale = MakeSlider(Inner - 170f - 70f, t =>
            {
                float s = 0.8f + t * 0.55f;
                if (Mathf.Abs(s - UiScale.UserScale) > 0.005f) UiScale.UserScale = s;
            });
            _uiScale.style.marginLeft = 10;
            scaleRow.Add(_uiScale);
            _uiScalePct = Text("", 56f, 15, LabelColor);
            _uiScalePct.style.marginLeft = 14;
            scaleRow.Add(_uiScalePct);
            AddFixed(scaleRow);

            // ---- Sound ----
            AddFixed(Header("Звук"));
            _audioBox = Column();
            var vol = FixedRow(Inner, 30f);
            vol.Add(Text("Загальна гучність", 160f, 15, LabelColor));
            _volume = MakeSlider(Inner - 170f - 70f, v =>
            {
                var a = AudioManager.Instance;
                if (a != null && !Mathf.Approximately(v, a.MasterVolume)) a.MasterVolume = v;
            });
            _volume.style.marginLeft = 10;
            vol.Add(_volume);
            _volumePct = Text("", 56f, 15, LabelColor);
            _volumePct.style.marginLeft = 14;
            vol.Add(_volumePct);
            _audioBox.Add(vol);

            var mvol = FixedRow(Inner, 28f);
            mvol.Add(Text("Музика", 160f, 15, LabelColor));
            _musicVol = MakeSlider(Inner - 170f - 70f, v =>
            {
                var a = AudioManager.Instance;
                if (a != null && !Mathf.Approximately(v, a.MusicVolume)) a.MusicVolume = v;
            });
            _musicVol.style.marginLeft = 10;
            mvol.Add(_musicVol);
            _musicVolPct = Text("", 56f, 15, LabelColor);
            _musicVolPct.style.marginLeft = 14;
            mvol.Add(_musicVolPct);
            _audioBox.Add(mvol);

            var svol = FixedRow(Inner, 28f);
            svol.Add(Text("Ефекти та UI", 160f, 15, LabelColor));
            _sfxVol = MakeSlider(Inner - 170f - 70f, v =>
            {
                var a = AudioManager.Instance;
                if (a != null && !Mathf.Approximately(v, a.SfxVolume)) a.SfxVolume = v;
            });
            _sfxVol.style.marginLeft = 10;
            svol.Add(_sfxVol);
            _sfxVolPct = Text("", 56f, 15, LabelColor);
            _sfxVolPct.style.marginLeft = 14;
            svol.Add(_sfxVolPct);
            _audioBox.Add(svol);

            var avol = FixedRow(Inner, 28f);
            avol.Add(Text("Оточення", 160f, 15, LabelColor));
            _ambVol = MakeSlider(Inner - 170f - 70f, v =>
            {
                var a = AudioManager.Instance;
                if (a != null && !Mathf.Approximately(v, a.AmbienceVolume)) a.AmbienceVolume = v;
            });
            _ambVol.style.marginLeft = 10;
            avol.Add(_ambVol);
            _ambVolPct = Text("", 56f, 15, LabelColor);
            _ambVolPct.style.marginLeft = 14;
            avol.Add(_ambVolPct);
            _audioBox.Add(avol);

            _music = Check(" Фонова музика увімкнена", Inner, () =>
            {
                var a = AudioManager.Instance;
                if (a != null) a.MusicOn = !a.MusicOn;
            });
            _music.style.marginTop = 2;
            _audioBox.Add(_music);
            AddFixed(_audioBox);
            _noAudio = Text("Аудіо недоступне.", Inner, 13, SmallColor);
            _noAudio.style.height = 30;
            AddFixed(_noAudio);

            // ---- Graphics ----
            var gfxHeader = Header("Графіка");
            gfxHeader.style.marginTop = 10;
            AddFixed(gfxHeader);
            _fxBox = Column();
            float colW = Mathf.Floor(Inner * 0.5f);
            var g1 = FixedRow(Inner, 30f);
            _post = Check(" Постобробка", colW, () => { var fx = EnvironmentFx.Instance; if (fx != null) fx.PostProcessing = !fx.PostProcessing; });
            _clouds = Check(" Хмари", colW, () => { var fx = EnvironmentFx.Instance; if (fx != null) fx.Clouds = !fx.Clouds; });
            g1.Add(_post); g1.Add(_clouds);
            _fxBox.Add(g1);
            var g2 = FixedRow(Inner, 30f);
            _shadows = Check(" Тіні", colW, () => { var fx = EnvironmentFx.Instance; if (fx != null) fx.Shadows = !fx.Shadows; });
            _atmosphere = Check(" Атмосфера", colW, () => { var fx = EnvironmentFx.Instance; if (fx != null) fx.Atmosphere = !fx.Atmosphere; });
            g2.Add(_shadows); g2.Add(_atmosphere);
            _fxBox.Add(g2);
            var g3 = FixedRow(Inner, 30f);
            _fog = Check(" Туман", colW, () => { var fx = EnvironmentFx.Instance; if (fx != null) fx.Fog = !fx.Fog; });
            g3.Add(_fog);
            _fxBox.Add(g3);
            var nightRow = FixedRow(Inner, 30f);
            nightRow.Add(Text("Яскравість ночі", 150f, 15, LabelColor));
            _night = MakeSlider(Inner - 160f - 70f, v =>
            {
                if (!Mathf.Approximately(v, DayNightCycle.NightBrightness)) DayNightCycle.NightBrightness = v;
            });
            _night.style.marginLeft = 10;
            nightRow.Add(_night);
            _nightPct = Text("", 56f, 15, LabelColor);
            _nightPct.style.marginLeft = 14;
            nightRow.Add(_nightPct);
            _fxBox.Add(nightRow);
            AddFixed(_fxBox);
            _noFx = Text("Графічні ефекти недоступні.", Inner, 13, SmallColor);
            _noFx.style.height = 30;
            AddFixed(_noFx);

            string[] names = QualitySettings.names;
            if (names != null && names.Length > 0)
            {
                _qualityRow = FixedRow(Inner, 30f);
                _qualityRow.style.marginTop = 2;
                _qualityRow.Add(Text("Якість графіки", 150f, 15, LabelColor));
                float bw = Mathf.Floor((Inner - 150f - 6f * (names.Length - 1)) / names.Length) - 1f;
                if (bw < 40f) bw = 40f;
                _qualityButtons = new Button[names.Length];
                for (int i = 0; i < names.Length; i++)
                {
                    int level = i;
                    var b = Btn(QualityLabel(names[i], i, names.Length), bw, 30f, () =>
                    {
                        if (level != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(level, true);
                    });
                    b.style.fontSize = 13;
                    b.style.paddingLeft = 4; b.style.paddingRight = 4;
                    if (i > 0) b.style.marginLeft = 6;
                    _qualityButtons[i] = b;
                    _qualityRow.Add(b);
                }
                AddFixed(_qualityRow);
            }

            // ---- Hints (Stage 16) ----
            var hintHeader = Header("Підказки");
            hintHeader.style.marginTop = 12;
            AddFixed(hintHeader);
            var hintRow = FixedRow(Inner, 30f);
            hintRow.Add(Text("Де показувати", 130f, 15, LabelColor));
            int placeCount = HintSettings.PlaceNames.Length;
            float hintBw = Mathf.Floor((Inner - 140f) / placeCount);
            _hintButtons = new Button[placeCount];
            for (int hi = 0; hi < placeCount; hi++)
            {
                int place = hi;
                var b = Btn(HintSettings.PlaceNames[hi], hintBw - 4f, 26f, () => HintSettings.Place = (HintPlace)place);
                b.style.fontSize = 14;
                b.style.marginLeft = hi == 0 ? 10 : 4;
                _hintButtons[hi] = b;
                hintRow.Add(b);
            }
            AddFixed(hintRow);
            _compact = Check(" Компактні підказки (коротко, лише головні клавіші)", Inner, () => HintSettings.Compact = !HintSettings.Compact);
            _compact.style.marginTop = 2;
            AddFixed(_compact);
            // Stage 27: the warning before skipping time when all the people may die
            _skipWarn = Check(" Попереджати при перемотці часу, якщо люди можуть усі загинути", Inner, () => SkipWarningPanel.Enabled = !SkipWarningPanel.Enabled);
            _skipWarn.style.marginTop = 2;
            AddFixed(_skipWarn);

            // ---- Controls (inside the same unified Settings scroll!) ----
            var ctl = FixedRow(Inner - 18f, 26f);
            ctl.style.marginTop = 10;
            var ctlHeader = Text("Керування", 140f, 15, HeaderColor, true);
            ctl.Add(ctlHeader);
            _statusLabel = Text("", Inner - 158f, 13, SmallColor);
            ctl.Add(_statusLabel);
            AddFixed(ctl);

            _keyButtons = new Button[AllActions.Length];
            _keyState = new int[AllActions.Length];
            float rowW = Inner - 18f;
            for (int i = 0; i < AllActions.Length; i++)
            {
                var a = AllActions[i];
                var row = FixedRow(rowW, KeyRowHeight);
                row.style.height = KeyRowHeight;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.flexWrap = Wrap.NoWrap;
                if (i % 2 == 0) row.style.backgroundColor = new Color(1f, 1f, 1f, 0.035f);
                var actionLabel = Text(InputService.DisplayName(a), rowW - 220f, 15, LabelColor);
                actionLabel.style.marginLeft = 4;
                row.Add(actionLabel);
                var b = Btn(InputService.KeyName(a), 206f, KeyRowHeight - 4f, () => BeginCapture(a));
                b.style.marginRight = 4;
                row.Add(b);
                _keyButtons[i] = b;
                _keyState[i] = -1;
                AddFixed(row);
            }

            var footer = FixedRow(Inner, 36f);
            footer.style.marginTop = 8;
            footer.style.justifyContent = Justify.SpaceBetween;
            footer.style.flexWrap = Wrap.NoWrap;
            footer.Add(Btn("Скинути клавіші", 200f, 36f, ResetKeys));
            var close = Btn("Закрити", 160f, 36f, () => Visible = false);
            UiToolkitRoot.SetOn(close, true);
            footer.style.flexShrink = 0;
            footer.Add(close);
            _win.Add(footer);

            _overlay.Add(_win);
            ui.Add(_overlay);
            _shown = false;
        }

        void AddFixed(VisualElement e)
        {
            e.style.flexShrink = 0;
            (_bodyScroll84 ?? _win).Add(e);
        }


        // ------------------------------------------------------------------ per-frame state

        void UpdateUi()
        {
            if (_overlay == null) Build();
            if (_overlay == null) return;
            bool show = _visible;
            if (show != _shown)
            {
                _shown = show;
                _overlay.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!show) return;
            // Above every other UI Toolkit window (the IMGUI game menu used depth -100, this window -110)
            var parent = _overlay.parent;
            if (parent != null && parent.IndexOf(_overlay) != parent.childCount - 1) _overlay.BringToFront();
            FitHeight();
            RefreshValues();
        }

        void FitHeight()
        {
            float rootH = _overlay.layout.height;
            float h = MaxWindowHeight;
            if (!float.IsNaN(rootH) && rootH > 0f) h = Mathf.Min(rootH - 20f, MaxWindowHeight);
            h = Mathf.Max(320f, Mathf.Round(h));
            if (Mathf.Approximately(h, _shownHeight)) return;
            _shownHeight = h;
            _win.style.height = h;
        }

        void RefreshValues()
        {
            // ---- UI Scale
            if (_uiScale != null)
            {
                float us = UiScale.UserScale;
                float norm = Mathf.Clamp01((us - 0.8f) / 0.55f);
                if (Mathf.Abs(_uiScale.value - norm) > 0.001f) _uiScale.SetValueWithoutNotify(norm);
                int pct = Mathf.RoundToInt(us * 100f);
                if (pct != _shownUiScalePct) { _shownUiScalePct = pct; _uiScalePct.text = pct + "%"; }
            }

            // ---- Sound
            var audio = AudioManager.Instance;
            bool hasAudio = audio != null;
            SetDisplay(_audioBox, hasAudio);
            SetDisplay(_noAudio, !hasAudio);
            if (hasAudio)
            {
                float mv = audio.MasterVolume;
                if (Mathf.Abs(_volume.value - mv) > 0.0001f) _volume.SetValueWithoutNotify(mv);
                int pct = Mathf.RoundToInt(mv * 100f);
                if (pct != _shownVolPct) { _shownVolPct = pct; _volumePct.text = pct + "%"; }

                float muv = audio.MusicVolume;
                if (_musicVol != null && Mathf.Abs(_musicVol.value - muv) > 0.0001f) _musicVol.SetValueWithoutNotify(muv);
                int mpct = Mathf.RoundToInt(muv * 100f);
                if (mpct != _shownMusicVolPct) { _shownMusicVolPct = mpct; if (_musicVolPct != null) _musicVolPct.text = mpct + "%"; }

                float sv = audio.SfxVolume;
                if (_sfxVol != null && Mathf.Abs(_sfxVol.value - sv) > 0.0001f) _sfxVol.SetValueWithoutNotify(sv);
                int spct = Mathf.RoundToInt(sv * 100f);
                if (spct != _shownSfxVolPct) { _shownSfxVolPct = spct; if (_sfxVolPct != null) _sfxVolPct.text = spct + "%"; }

                float av = audio.AmbienceVolume;
                if (_ambVol != null && Mathf.Abs(_ambVol.value - av) > 0.0001f) _ambVol.SetValueWithoutNotify(av);
                int apct = Mathf.RoundToInt(av * 100f);
                if (apct != _shownAmbVolPct) { _shownAmbVolPct = apct; if (_ambVolPct != null) _ambVolPct.text = apct + "%"; }

                SetCheck(_music, audio.MusicOn);
            }

            // ---- Graphics
            var fx = EnvironmentFx.Instance;
            bool hasFx = fx != null;
            SetDisplay(_fxBox, hasFx);
            SetDisplay(_noFx, !hasFx);
            if (hasFx)
            {
                SetCheck(_post, fx.PostProcessing);
                SetCheck(_clouds, fx.Clouds);
                SetCheck(_shadows, fx.Shadows);
                SetCheck(_atmosphere, fx.Atmosphere);
                SetCheck(_fog, fx.Fog);
                float nb = DayNightCycle.NightBrightness;
                if (Mathf.Abs(_night.value - nb) > 0.0001f) _night.SetValueWithoutNotify(nb);
                int pct = Mathf.RoundToInt(nb * 100f);
                if (pct != _shownNightPct) { _shownNightPct = pct; _nightPct.text = pct + "%"; }
            }
            if (_qualityButtons != null)
            {
                int cur = QualitySettings.GetQualityLevel();
                if (cur != _shownQuality)
                {
                    _shownQuality = cur;
                    for (int i = 0; i < _qualityButtons.Length; i++) UiToolkitRoot.SetOn(_qualityButtons[i], i == cur);
                }
            }

            // ---- Hints
            int place = (int)HintSettings.Place;
            if (place != _shownHint)
            {
                _shownHint = place;
                for (int i = 0; i < _hintButtons.Length; i++) UiToolkitRoot.SetOn(_hintButtons[i], i == place);
            }
            SetCheck(_compact, HintSettings.Compact);
            SetCheck(_skipWarn, SkipWarningPanel.Enabled);   // Stage 27

            // ---- Controls: status line
            int mode = _capturing ? 1 : !string.IsNullOrEmpty(_status) ? 2 : 0;
            if (mode != _statusMode)
            {
                _statusMode = mode;
                _statusLabel.style.color = mode == 1 ? WarningColor : SmallColor;
                _statusLabel.style.fontSize = mode == 1 ? 14 : 13;
            }
            string statusText = mode == 1 ? "Натисніть клавішу для «" + InputService.DisplayName(_captureAction) + "» (Esc — скасувати)"
                              : mode == 2 ? _status : "";
            SetText(_statusLabel, statusText);

            // ---- Controls: key list
            for (int i = 0; i < AllActions.Length; i++)
            {
                var a = AllActions[i];
                var b = _keyButtons[i];
                bool capturingThis = _capturing && _captureAction == a;
                SetText(b, capturingThis ? "Натисніть клавішу…" : InputService.KeyName(a));
                bool canPress = a != GameAction.Cancel && (!_capturing || capturingThis);
                int state = (capturingThis ? 1 : 0) | (canPress ? 2 : 0);
                if (state == _keyState[i]) continue;
                _keyState[i] = state;
                UiToolkitRoot.SetOn(b, capturingThis);
                SetEnabledLook(b, canPress);
            }
        }


        // ------------------------------------------------------------------ small helpers (UiToolkitRoot stays untouched)

        static string QualityLabel(string raw, int index, int total)
        {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s.Contains("mobile") || s.Contains("low") || s.Contains("performant")) return "Низька";
            if (s.Contains("balanced") || s.Contains("medium")) return "Середня";
            if (s.Contains("pc") || s.Contains("high") || s.Contains("ultra")) return "Висока";
            if (total == 2) return index == 0 ? "Низька" : "Висока";
            if (total == 3) return index == 0 ? "Низька" : index == 1 ? "Середня" : "Висока";
            return raw;
        }

        /// <summary>True while a UI Toolkit text field has the keyboard focus (hotkeys must stay silent).</summary>
        static bool ToolkitTextFocused()
        {
            var ui = UiToolkitRoot.Instance;
            if (ui == null) return false;
            var root = ui.Root;
            if (root == null || root.panel == null || root.panel.focusController == null) return false;
            var focused = root.panel.focusController.focusedElement as VisualElement;
            if (focused == null) return false;
            return focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null;
        }

        static VisualElement Column()
        {
            var c = new VisualElement();
            c.style.flexDirection = FlexDirection.Column;
            c.style.flexShrink = 0;
            return c;
        }

        static VisualElement FixedRow(float width, float height)
        {
            var r = UiToolkitRoot.Row();
            r.style.width = width;
            r.style.minHeight = height;
            r.style.flexShrink = 0;
            r.style.flexWrap = Wrap.Wrap;
            return r;
        }

        static Label Header(string text)
        {
            var l = Text(text, Inner, 15, HeaderColor, true);
            l.style.height = 24;
            l.style.marginBottom = 4;
            l.style.unityTextAlign = TextAnchor.MiddleLeft;
            return l;
        }

        static Label Text(string text, float width, int size, Color color, bool bold = false)
        {
            var l = UiToolkitRoot.Label(text, size, color, bold);
            l.style.width = width;
            l.style.flexShrink = 0;
            l.style.marginLeft = 0;
            l.style.marginRight = 0;
            return l;
        }

        static Button Btn(string text, float width, float height, Action onClick)
        {
            var b = UiToolkitRoot.Button(text, null, onClick);
            b.focusable = false;           // Space / Enter must never re-press a button while a key is being captured
            b.style.width = width;
            b.style.height = height;
            b.style.marginLeft = 0;
            b.style.marginRight = 0;
            b.style.fontSize = 15;
            b.style.overflow = Overflow.Hidden;
            return b;
        }

        /// <summary>A horizontal 0..1 slider styled inline (works with or without the runtime theme).</summary>
        static Slider MakeSlider(float width, Action<float> changed)
        {
            var s = new Slider(0f, 1f);
            s.focusable = false;
            s.style.width = width;
            s.style.height = 20;
            s.style.flexShrink = 0;
            s.style.marginLeft = 0; s.style.marginRight = 0; s.style.marginTop = 0; s.style.marginBottom = 0;
            if (s.labelElement != null) s.labelElement.style.display = DisplayStyle.None;
            var input = s.Q(className: "unity-base-slider__input");
            if (input != null)
            {
                input.style.flexGrow = 1;
                input.style.height = 20;
                input.style.marginLeft = 0; input.style.marginRight = 0;
            }
            var drag = s.Q(className: "unity-base-slider__drag-container");
            if (drag != null)
            {
                drag.style.flexGrow = 1;
                drag.style.height = 20;
            }
            var tracker = s.Q(className: "unity-base-slider__tracker");
            if (tracker != null)
            {
                tracker.style.position = Position.Absolute;
                tracker.style.left = 0; tracker.style.right = 0;
                tracker.style.top = 8;
                tracker.style.height = 4;
                tracker.style.backgroundColor = new Color(1f, 1f, 1f, 0.18f);
                tracker.style.borderLeftWidth = 0; tracker.style.borderRightWidth = 0; tracker.style.borderTopWidth = 0; tracker.style.borderBottomWidth = 0;
                tracker.style.borderTopLeftRadius = 2; tracker.style.borderTopRightRadius = 2;
                tracker.style.borderBottomLeftRadius = 2; tracker.style.borderBottomRightRadius = 2;
            }
            var dragger = s.Q(className: "unity-base-slider__dragger");
            if (dragger != null)
            {
                dragger.style.position = Position.Absolute;
                dragger.style.top = 1;
                dragger.style.width = 14;
                dragger.style.height = 18;
                dragger.style.marginLeft = 0; dragger.style.marginTop = 0;
                dragger.style.backgroundColor = UiToolkitRoot.Accent;
                dragger.style.borderLeftWidth = 0; dragger.style.borderRightWidth = 0; dragger.style.borderTopWidth = 0; dragger.style.borderBottomWidth = 0;
                dragger.style.borderTopLeftRadius = 4; dragger.style.borderTopRightRadius = 4;
                dragger.style.borderBottomLeftRadius = 4; dragger.style.borderBottomRightRadius = 4;
            }
            var draggerBorder = s.Q(className: "unity-base-slider__dragger-border");
            if (draggerBorder != null) draggerBorder.style.display = DisplayStyle.None;
            s.RegisterValueChangedCallback(e => changed(e.newValue));
            return s;
        }

        /// <summary>A check box row (box + text), clicked anywhere on the row. Inline styled, no theme needed.</summary>
        static VisualElement Check(string text, float width, Action onClick)
        {
            var row = UiToolkitRoot.Row();
            row.style.width = width;
            row.style.height = 26;
            row.style.flexShrink = 0;
            var box = new VisualElement();
            box.pickingMode = PickingMode.Ignore;
            box.style.width = 18; box.style.height = 18;
            box.style.flexShrink = 0;
            box.style.marginRight = 6;
            box.style.backgroundColor = UiToolkitRoot.ButtonBg;
            box.style.borderLeftColor = UiToolkitRoot.PanelBorder; box.style.borderRightColor = UiToolkitRoot.PanelBorder;
            box.style.borderTopColor = UiToolkitRoot.PanelBorder; box.style.borderBottomColor = UiToolkitRoot.PanelBorder;
            box.style.borderLeftWidth = 1; box.style.borderRightWidth = 1; box.style.borderTopWidth = 1; box.style.borderBottomWidth = 1;
            box.style.borderTopLeftRadius = 3; box.style.borderTopRightRadius = 3;
            box.style.borderBottomLeftRadius = 3; box.style.borderBottomRightRadius = 3;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            var mark = new VisualElement();
            mark.pickingMode = PickingMode.Ignore;
            mark.style.width = 10; mark.style.height = 10;
            mark.style.backgroundColor = UiToolkitRoot.Accent;
            mark.style.borderTopLeftRadius = 2; mark.style.borderTopRightRadius = 2;
            mark.style.borderBottomLeftRadius = 2; mark.style.borderBottomRightRadius = 2;
            mark.style.visibility = Visibility.Hidden;
            box.Add(mark);
            row.Add(box);
            var label = Text(text, Mathf.Max(20f, width - 28f), 15, LabelColor);
            label.pickingMode = PickingMode.Ignore;
            row.Add(label);
            row.userData = mark;
            row.RegisterCallback<ClickEvent>(e => onClick());
            row.RegisterCallback<MouseEnterEvent>(e => label.style.color = Color.white);
            row.RegisterCallback<MouseLeaveEvent>(e => label.style.color = LabelColor);
            return row;
        }

        static void SetCheck(VisualElement row, bool on)
        {
            var mark = row.userData as VisualElement;
            if (mark == null) return;
            var v = on ? Visibility.Visible : Visibility.Hidden;
            if (mark.style.visibility.value != v) mark.style.visibility = v;
        }

        static void SetDisplay(VisualElement e, bool on)
        {
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display.value != d) e.style.display = d;
        }

        static void SetText(TextElement t, string text)
        {
            if (t.text != text) t.text = text;
        }

        static void SetEnabledLook(VisualElement e, bool on)
        {
            if (e.enabledSelf == on) return;
            e.SetEnabled(on);
            e.style.opacity = on ? 1f : 0.45f;
        }


        /// <summary>Invisible full-screen click catcher (not a window): IMGUI panels below never get the clicks.</summary>
        void OnGUI()
        {
            if (!_visible) return;
            UiScale.Apply();
            GUI.depth = -110; // above the game menu (-100)
            GUI.Button(new Rect(0f, 0f, UiScale.VirtualWidth, UiScale.VirtualHeight), GUIContent.none, GUIStyle.none);
        }
    }
}
