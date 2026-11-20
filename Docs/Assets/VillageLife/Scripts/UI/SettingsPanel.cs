using System;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>
    /// Settings window: sound, graphics quality toggles and rebindable keys. Modal while visible.
    /// Key capture is read in Update (never in OnGUI); while capturing, InputService.Suspended keeps game hotkeys silent.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour, IUiPanel
    {
        const float WindowWidth = 680f;
        const float Pad = 20f;
        const float Row = 30f;

        public static SettingsPanel Instance { get; private set; }

        static readonly GameAction[] AllActions = (GameAction[])Enum.GetValues(typeof(GameAction));

        bool _visible;
        bool _capturing;
        GameAction _captureAction;
        int _releaseFrame = -1;     // frame from which InputService.Suspended may be cleared
        string _status;
        Vector2 _scroll;
        GUIStyle _toggle;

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
        }

        public void Toggle() => Visible = !Visible;

        void OnEnable() => UiBlocker.Register(this);

        void OnDisable()
        {
            UiBlocker.Unregister(this);
            _capturing = false;
            InputService.Suspended = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Modal: while visible the whole screen belongs to the window.</summary>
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
            if (!_visible) return;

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
            else if (InputService.Pressed(GameAction.Cancel))
            {
                Visible = false;
            }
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

        void EnsureStyles()
        {
            UiStyles.Ensure();
            if (_toggle != null) return;
            _toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 15 };
            var c = new Color(0.92f, 0.94f, 0.96f);
            _toggle.normal.textColor = c; _toggle.hover.textColor = Color.white;
            _toggle.active.textColor = c; _toggle.focused.textColor = c;
            _toggle.onNormal.textColor = c; _toggle.onHover.textColor = Color.white;
            _toggle.onActive.textColor = c; _toggle.onFocused.textColor = c;
        }

        void OnGUI()
        {
            if (!_visible) return;
            EnsureStyles();
            UiScale.Apply();
            GUI.depth = -110; // above the game menu (-100)
            float w = UiScale.VirtualWidth, h = UiScale.VirtualHeight;

            float height = Mathf.Min(h - 20f, 780f);
            var win = new Rect(Mathf.Round((w - WindowWidth) * 0.5f), Mathf.Round((h - height) * 0.5f), WindowWidth, height);
            UiStyles.Swatch(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, 0.55f));
            GUI.Box(win, GUIContent.none, UiStyles.Panel);

            float x = win.x + Pad, y = win.y + Pad, inner = win.width - Pad * 2f;
            GUI.Label(new Rect(x, y, inner, 30f), "Налаштування", UiStyles.Title);
            y += 44f;

            // ---- Sound ----
            GUI.Label(new Rect(x, y, inner, 24f), "Звук", UiStyles.Header);
            y += 28f;
            var audio = AudioManager.Instance;
            if (audio != null)
            {
                GUI.Label(new Rect(x, y, 130f, Row), "Гучність", UiStyles.Label);
                float v = GUI.HorizontalSlider(new Rect(x + 140f, y + 8f, inner - 140f - 70f, 20f), audio.MasterVolume, 0f, 1f);
                if (!Mathf.Approximately(v, audio.MasterVolume)) audio.MasterVolume = v;
                GUI.Label(new Rect(x + inner - 56f, y, 56f, Row), Mathf.RoundToInt(audio.MasterVolume * 100f) + "%", UiStyles.Label);
                y += Row + 2f;
                bool music = GUI.Toggle(new Rect(x, y, inner, Row - 4f), audio.MusicOn, " Музика", _toggle);
                if (music != audio.MusicOn) audio.MusicOn = music;
                y += Row;
            }
            else
            {
                GUI.Label(new Rect(x, y, inner, Row), "Аудіо недоступне.", UiStyles.Small);
                y += Row;
            }
            y += 6f;

            // ---- Graphics ----
            GUI.Label(new Rect(x, y, inner, 24f), "Графіка", UiStyles.Header);
            y += 28f;
            var fx = EnvironmentFx.Instance;
            if (fx != null)
            {
                float colW = inner * 0.5f;
                fx.PostProcessing = GUI.Toggle(new Rect(x, y, colW, Row - 4f), fx.PostProcessing, " Постобробка", _toggle);
                fx.Clouds = GUI.Toggle(new Rect(x + colW, y, colW, Row - 4f), fx.Clouds, " Хмари", _toggle);
                y += Row;
                fx.Shadows = GUI.Toggle(new Rect(x, y, colW, Row - 4f), fx.Shadows, " Тіні", _toggle);
                fx.Atmosphere = GUI.Toggle(new Rect(x + colW, y, colW, Row - 4f), fx.Atmosphere, " Атмосфера", _toggle);
                y += Row;
                fx.Fog = GUI.Toggle(new Rect(x, y, colW, Row - 4f), fx.Fog, " Туман", _toggle);
                y += Row;
                GUI.Label(new Rect(x, y, 150f, Row), "Яскравість ночі", UiStyles.Label);
                float nb = GUI.HorizontalSlider(new Rect(x + 160f, y + 8f, inner - 160f - 70f, 20f), DayNightCycle.NightBrightness, 0f, 1f);
                if (!Mathf.Approximately(nb, DayNightCycle.NightBrightness)) DayNightCycle.NightBrightness = nb;
                GUI.Label(new Rect(x + inner - 56f, y, 56f, Row), Mathf.RoundToInt(DayNightCycle.NightBrightness * 100f) + "%", UiStyles.Label);
                y += Row + 2f;
            }
            else
            {
                GUI.Label(new Rect(x, y, inner, Row), "Графічні ефекти недоступні.", UiStyles.Small);
                y += Row;
            }
            string[] names = QualitySettings.names;
            if (names != null && names.Length > 0)
            {
                GUI.Label(new Rect(x, y + 4f, 150f, Row), "Якість графіки", UiStyles.Label);
                float bw = (inner - 150f - 6f * (names.Length - 1)) / names.Length;
                int cur = QualitySettings.GetQualityLevel();
                for (int i = 0; i < names.Length; i++)
                {
                    var r = new Rect(x + 150f + i * (bw + 6f), y, bw, Row);
                    if (GUI.Button(r, names[i], i == cur ? UiStyles.ButtonActive : UiStyles.Button) && i != cur)
                        QualitySettings.SetQualityLevel(i, true);
                }
                y += Row + 8f;
            }
            y += 6f;

            // ---- Hints (Stage 16) ----
            GUI.Label(new Rect(x, y, inner, 24f), "Підказки", UiStyles.Header);
            y += 28f;
            GUI.Label(new Rect(x, y, 130f, Row), "Де показувати", UiStyles.Label);
            float hintBx = x + 140f, hintBw = (inner - 140f) / HintSettings.PlaceNames.Length;
            for (int hi = 0; hi < HintSettings.PlaceNames.Length; hi++)
                if (GUI.Button(new Rect(hintBx + hi * hintBw, y, hintBw - 4f, 26f), HintSettings.PlaceNames[hi],
                               (int)HintSettings.Place == hi ? UiStyles.ButtonActive : UiStyles.Button))
                    HintSettings.Place = (HintPlace)hi;
            y += Row + 2f;
            bool hintCompact = GUI.Toggle(new Rect(x, y, inner, 24f), HintSettings.Compact, " Компактні підказки (коротко, лише головні клавіші)", _toggle);
            if (hintCompact != HintSettings.Compact) HintSettings.Compact = hintCompact;
            y += 30f;

            // ---- Controls ----
            GUI.Label(new Rect(x, y, inner, 24f), "Керування", UiStyles.Header);
            if (_capturing)
                GUI.Label(new Rect(x + 140f, y + 1f, inner - 140f, 24f), "Натисніть клавішу для «" + InputService.DisplayName(_captureAction) + "» (Esc — скасувати)", UiStyles.Warning);
            else if (!string.IsNullOrEmpty(_status))
                GUI.Label(new Rect(x + 140f, y + 1f, inner - 140f, 24f), _status, UiStyles.Small);
            y += 28f;

            float footer = 8f + 36f + Pad;
            float listH = Mathf.Max(80f, win.yMax - footer - y);
            var view = new Rect(x, y, inner, listH);
            const float rowH = 32f;
            var content = new Rect(0f, 0f, inner - 18f, AllActions.Length * rowH);
            _scroll = GUI.BeginScrollView(view, _scroll, content);
            for (int i = 0; i < AllActions.Length; i++)
            {
                var a = AllActions[i];
                float ry = i * rowH;
                GUI.Label(new Rect(4f, ry + 4f, content.width - 220f, 26f), InputService.DisplayName(a), UiStyles.Label);
                bool capturingThis = _capturing && _captureAction == a;
                string text = capturingThis ? "Натисніть клавішу…" : InputService.KeyName(a);
                bool oldEnabled = GUI.enabled;
                GUI.enabled = a != GameAction.Cancel && (!_capturing || capturingThis);
                if (GUI.Button(new Rect(content.width - 210f, ry + 1f, 206f, rowH - 4f), text, capturingThis ? UiStyles.ButtonActive : UiStyles.Button))
                    BeginCapture(a);
                GUI.enabled = oldEnabled;
            }
            GUI.EndScrollView();
            y += listH + 8f;

            if (GUI.Button(new Rect(x, y, 200f, 36f), "Скинути клавіші", UiStyles.Button))
            {
                InputService.ResetToDefaults();
                if (_capturing) { EndCapture(); }
                _status = "Клавіші скинуто до стандартних.";
            }
            if (GUI.Button(new Rect(x + inner - 160f, y, 160f, 36f), "Закрити", UiStyles.ButtonActive)) Visible = false;
        }
    }
}
