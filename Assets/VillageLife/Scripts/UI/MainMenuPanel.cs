using UnityEngine;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Saving;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 12: the main menu at startup. The planet turns slowly behind a deep-blue gradient with twinkling
    /// stars; a large glowing title, a subtitle, and big buttons: continue (the latest save), new world, saves,
    /// settings, quit. The game is paused and the world input is blocked while it is open. Esc / F10 later open
    /// the in-game menu as before.
    /// </summary>
    public sealed class MainMenuPanel : MonoBehaviour, IUiPanel
    {
        public static MainMenuPanel Instance { get; private set; }

        GameRoot _root;
        bool _open;
        int _resumeSpeed = 1;
        Vector3 _resumeFocus;
        float _resumeAltitude;
        float _orbit, _openedAt;
        bool _suspendedByMe;
        int _latest = -1;
        string _latestInfo;
        enum Op { None, Continue, NewGame, Saves, Settings, Quit }
        Op _pending;

        Texture2D _gradient, _white, _btn, _btnHover, _btnMain, _btnMainHover;
        GUIStyle _title, _titleShadow, _subtitle, _button, _buttonMain, _small;
        readonly Vector3[] _stars = new Vector3[90];

        public bool IsOpen => _open;

        /// <summary>Stage 13: while the main menu is open every other window, label and HUD stays hidden.</summary>
        public static bool IsBlocking => Instance != null && Instance._open || UniversePanel.Active;   // Stage 30: also while the universe is created

        public void Init(GameRoot root)
        {
            Instance = this;
            _root = root;
            var rng = new System.Random(7);
            for (int i = 0; i < _stars.Length; i++)
                _stars[i] = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble() * 0.75f, (float)rng.NextDouble() * 6.28f);
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        void OnDestroy() { if (Instance == this) Instance = null; }

        public bool ContainsPointer(Vector2 guiPosition) => _open;

        void Start() => Open();

        public void Open()
        {
            if (_root == null || _root.Clock == null || _open) return;
            var t = _root.Clock.State;
            _resumeSpeed = t.IsPaused ? 1 : t.SpeedIndex;
            t.SetSpeedIndex(0);
            _open = true;
            _openedAt = Time.unscaledTime;
            _orbit = 148f; // Stage 81: start camera facing the sunlit day/terminator side of the planet!
            var cam = _root.CameraRig;
            if (cam != null)
            {
                _resumeFocus = cam.FocusDirection;
                _resumeAltitude = cam.Altitude;
                cam.ExternalControl = true;
            }
            if (!InputService.Suspended) { InputService.Suspended = true; _suspendedByMe = true; }
            _latest = SaveSystem.LatestSlot();
            var info = _latest >= 0 ? SaveSystem.GetInfo(_latest) : null;
            _latestInfo = info != null ? info.Summary : null;
        }

        public void Close(bool resume)
        {
            if (!_open) return;
            _open = false;
            if (_suspendedByMe) { InputService.Suspended = false; _suspendedByMe = false; }
            var cam = _root != null ? _root.CameraRig : null;
            if (cam != null)
            {
                cam.ExternalControl = false;
                cam.ResumeFrom(_resumeFocus, Mathf.Max(_resumeAltitude, cam.RegionAltitude * 0.45f));
            }
            if (resume && _root != null && _root.Clock != null) _root.Clock.State.SetSpeedIndex(Mathf.Max(1, _resumeSpeed));
        }

        void Update()
        {
            if (!_open) return;
            var settings = SettingsPanel.Instance;
            var op = _pending;
            _pending = Op.None;
            switch (op)
            {
                case Op.Continue:
                    if (_latest >= 0)
                    {
                        Close(false);
                        if (!GameSession.LoadFrom(_latest)) Notifications.Post("Не вдалося завантажити збереження");
                    }
                    break;
                case Op.NewGame:
                    Close(true);
                    if (UniversePanel.Instance != null) UniversePanel.Instance.Begin();   // Stage 30: the creation of the universe
                    else
                    {
                        if (_root != null && _root.SettlementSystem != null && _root.SettlementSystem.Settlements.Count > 0) GameSession.NewGame();
                        Notifications.Post("Новий світ. Створіть чоловіка й жінку (панель внизу, клавіші M і N).");
                    }
                    break;
                case Op.Saves:
                    // Stage 70 (report 115912): keep Main Menu backdrop open while choosing a save — do NOT jump into the game until a save is actually loaded!
                    if (SaveMenuPanel.Instance != null) SaveMenuPanel.Instance.OpenLoadTab(true);
                    break;
                case Op.Settings:
                    if (settings != null) settings.Visible = true;
                    break;
                case Op.Quit:
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
            if (!_open) return;
            if (_root.Clock.State.SpeedIndex != 0) _root.Clock.State.SetSpeedIndex(0);
            // the planet turns slowly behind the menu
            var cam = _root.CameraRig;
            var world = _root.World;
            if (cam != null && world != null)
            {
                _orbit += Time.unscaledDeltaTime * 3.5f;
                float R = world.Data.Radius;
                Quaternion q = Quaternion.Euler(18f, _orbit, 0f);
                Vector3 pos = world.Center + q * new Vector3(0f, 0f, -R * 3.12f);
                Vector3 right = q * Vector3.right;
                cam.transform.position = pos;
                // Stage 85: Shift planet cleanly to the right so the title & menu sit entirely in starry cosmos with zero overlap!
                cam.transform.rotation = Quaternion.LookRotation(world.Center - right * R * 0.56f - pos, q * Vector3.up);
            }
        }

        // ---------------------------------------------------------------- drawing

        static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        static Texture2D Vertical(Color top, Color bottom, int h = 64)
        {
            var t = new Texture2D(1, h) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++) t.SetPixel(0, y, Color.Lerp(bottom, top, y / (h - 1f)));
            t.Apply();
            return t;
        }

        static Texture2D Horizontal(Color left, Color right, int w = 64)
        {
            var t = new Texture2D(w, 1) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < w; x++) t.SetPixel(x, 0, Color.Lerp(left, right, x / (w - 1f)));
            t.Apply();
            return t;
        }

        Texture2D _goldLine85, _transparent85;
        GUIStyle _eyebrow85, _saveHint85, _miniBtn85, _miniBtnOn85;

        void EnsureStyles()
        {
            UiStyles.Ensure();
            UiStyles.ApplyWebFontToSkin();
            if (_title != null && _gradient != null && _goldLine85 != null) return;
            _white = Tex(Color.white);
            _transparent85 = Tex(new Color(0f, 0f, 0f, 0f));

            // Smooth wide cosmic vignette from left edge fading into pure transparency
            _gradient = Horizontal(new Color(0.02f, 0.03f, 0.07f, 0.86f), new Color(0.02f, 0.03f, 0.07f, 0.0f), 128);
            // Tapered golden hairline ornament (solid gold on left -> transparent on right)
            _goldLine85 = Horizontal(new Color(0.96f, 0.78f, 0.36f, 0.92f), new Color(0.96f, 0.78f, 0.36f, 0.0f), 128);

            // Frameless cinematic button backgrounds: completely transparent at rest, subtle soft white-silver glow on hover (no yellow outline!)
            _btn = _transparent85;
            _btnHover = Horizontal(new Color(1.00f, 1.00f, 1.00f, 0.14f), new Color(1.00f, 1.00f, 1.00f, 0.0f), 96);
            _btnMain = _transparent85;
            _btnMainHover = Horizontal(new Color(1.00f, 1.00f, 1.00f, 0.18f), new Color(1.00f, 1.00f, 1.00f, 0.0f), 96);

            _eyebrow85 = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false
            };
            _eyebrow85.normal.textColor = new Color(0.95f, 0.78f, 0.38f, 0.92f);

            _title = new GUIStyle(GUI.skin.label)
            {
                fontSize = 42,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Overflow
            };
            _title.normal.textColor = new Color(1.00f, 0.96f, 0.86f);
            _titleShadow = new GUIStyle(_title);
            _titleShadow.normal.textColor = new Color(0f, 0f, 0f, 0.72f);

            _subtitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Italic,
                wordWrap = false,
                clipping = TextClipping.Overflow
            };
            _subtitle.normal.textColor = new Color(0.84f, 0.89f, 0.97f, 0.88f);

            _small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = false };
            _small.normal.textColor = new Color(0.68f, 0.75f, 0.86f, 0.78f);

            _saveHint85 = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0)
            };
            _saveHint85.normal.textColor = new Color(0.95f, 0.82f, 0.50f, 0.88f);

            _button = new GUIStyle(GUI.skin.button)
            {
                fontSize = 22,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(46, 12, 4, 4),
                wordWrap = false,
                clipping = TextClipping.Overflow
            };
            _button.normal.background = _btn;
            _button.hover.background = _btnHover;
            _button.active.background = _btnMainHover;
            _button.normal.textColor = new Color(0.86f, 0.90f, 0.96f, 0.92f);
            _button.hover.textColor = new Color(1.00f, 0.95f, 0.80f, 1f);
            _button.active.textColor = Color.white;

            _buttonMain = new GUIStyle(_button) { fontSize = 24, fontStyle = FontStyle.Bold };
            _buttonMain.normal.background = _btnMain;
            _buttonMain.hover.background = _btnMainHover;
            _buttonMain.active.background = _btnMainHover;
            _buttonMain.normal.textColor = new Color(1.00f, 0.93f, 0.72f, 1f);
            _buttonMain.hover.textColor = Color.white;

            _miniBtn85 = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(6, 6, 2, 2)
            };
            _miniBtn85.normal.background = _transparent85;
            _miniBtn85.hover.background = Tex(new Color(1.00f, 1.00f, 1.00f, 0.10f));
            _miniBtn85.active.background = Tex(new Color(1.00f, 1.00f, 1.00f, 0.16f));
            _miniBtn85.normal.textColor = new Color(0.66f, 0.72f, 0.84f, 0.68f);
            _miniBtn85.hover.textColor = new Color(0.95f, 0.96f, 1.00f, 0.96f);

            _miniBtnOn85 = new GUIStyle(_miniBtn85) { fontStyle = FontStyle.Bold };
            _miniBtnOn85.normal.background = Tex(new Color(1.00f, 0.94f, 0.78f, 0.10f));
            _miniBtnOn85.hover.background = Tex(new Color(1.00f, 0.94f, 0.78f, 0.18f));
            _miniBtnOn85.normal.textColor = new Color(0.98f, 0.90f, 0.68f, 0.95f);
            _miniBtnOn85.hover.textColor = Color.white;
        }

        bool FramelessItem85(Rect r, string iconKey, string label, GUIStyle style)
        {
            bool clicked = GUI.Button(r, label, style);
            Icons.Draw(new Rect(r.x + 12f, r.y + (r.height - 24f) * 0.5f, 24f, 24f), iconKey);
            return clicked;
        }

        void OnGUI()
        {
            if (!_open) return;
            if (SettingsPanel.Instance != null && SettingsPanel.Instance.Visible) return;
            if (SaveMenuPanel.Instance != null && SaveMenuPanel.Instance.IsOpen) return;
            GUI.depth = -120;
            EnsureStyles();
            UiScale.Apply();
            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;
            float fade = Mathf.Clamp01((Time.unscaledTime - _openedAt) / 0.75f);
            Color old = GUI.color;

            // Soft cinematic cosmic vignette on the left (ZERO boxes, ZERO borders!)
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, vw * 0.54f, vh), _gradient);

            float tt = Time.unscaledTime;
            float x = Mathf.Clamp(vw * 0.055f, 48f, 96f);
            float titleY = Mathf.Clamp(vh * 0.20f, 110f, 210f);

            // Clean standalone monumental Title (no eyebrow, no underline, no subtitle)
            float glow = 0.5f + 0.5f * Mathf.Sin(tt * 1.2f);
            GUI.Label(new Rect(x + 3f, titleY + 3f, 620f, 58f), "ARCHITECT OF SOULS", _titleShadow);
            var tc = _title.normal.textColor;
            _title.normal.textColor = Color.Lerp(new Color(0.95f, 0.97f, 1.00f), new Color(1.00f, 0.94f, 0.76f), glow);
            GUI.Label(new Rect(x, titleY, 620f, 58f), "ARCHITECT OF SOULS", _title);
            _title.normal.textColor = tc;

            // Clean uniform frameless menu items
            float y = titleY + 86f;
            float bw = 340f;
            float bh = 46f;
            float gap = 8f;

            if (_latest >= 0)
            {
                if (FramelessItem85(new Rect(x, y, bw, bh), "menu_continue", Loc.Tr("Продовжити"), _buttonMain))
                    _pending = Op.Continue;
                y += bh + gap;
                if (FramelessItem85(new Rect(x, y, bw, bh), "menu_newworld", Loc.Tr("Новий світ"), _button))
                    _pending = Op.NewGame;
            }
            else if (FramelessItem85(new Rect(x, y, bw, bh), "menu_newworld", Loc.Tr("Новий світ"), _buttonMain))
            {
                _pending = Op.NewGame;
            }
            y += bh + gap;

            if (FramelessItem85(new Rect(x, y, bw, bh), "menu_load", Loc.Tr("Завантажити"), _button))
                _pending = Op.Saves;
            y += bh + gap;

            if (FramelessItem85(new Rect(x, y, bw, bh), "menu_settings", Loc.Tr("Налаштування"), _button))
                _pending = Op.Settings;
            y += bh + gap;

            if (FramelessItem85(new Rect(x, y, bw, bh), "menu_quit", Loc.Tr("Вийти"), _button))
                _pending = Op.Quit;

            // Compact bottom-left utility strip (version + tight UA/EN + Analytics)
            float by = vh - 40f;
            string verLbl = Loc.T("Версія ", "Version ") + Application.version;
            float verW = Mathf.Ceil(_small.CalcSize(new GUIContent(verLbl)).x) + 10f;
            GUI.Label(new Rect(x, by + 4f, verW, 20f), verLbl, _small);

            float ux = x + verW + 4f;
            if (GUI.Button(new Rect(ux, by, 34f, 22f), "UA", !Loc.IsEn ? _miniBtnOn85 : _miniBtn85))
                Loc.Set(GameLang.Ukrainian);
            ux += 38f;
            if (GUI.Button(new Rect(ux, by, 34f, 22f), "EN", Loc.IsEn ? _miniBtnOn85 : _miniBtn85))
                Loc.Set(GameLang.English);
            ux += 42f;

            bool anaOn = GameplayAnalytics74.Enabled;
            string pillLbl = anaOn
                ? Loc.T("● Аналітика: Увімк.", "● Analytics: On")
                : Loc.T("○ Аналітика: Вимк.", "○ Analytics: Off");
            if (GUI.Button(new Rect(ux, by, 126f, 22f), pillLbl, anaOn ? _miniBtnOn85 : _miniBtn85))
                GameplayAnalytics74.Enabled = !anaOn;

            GUI.color = old;
        }
    }
}
