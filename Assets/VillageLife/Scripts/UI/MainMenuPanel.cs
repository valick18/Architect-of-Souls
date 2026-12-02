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
                Vector3 pos = world.Center + q * new Vector3(0f, 0f, -R * 2.9f);
                Vector3 right = q * Vector3.right;
                cam.transform.position = pos;
                cam.transform.rotation = Quaternion.LookRotation(world.Center + right * R * 0.55f - pos, q * Vector3.up);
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

        void EnsureStyles()
        {
            UiStyles.ApplyWebFontToSkin();
            if (_title != null && _gradient != null) return;
            _white = Tex(Color.white);
            _gradient = Horizontal(new Color(0.02f, 0.04f, 0.10f, 0.90f), new Color(0.02f, 0.04f, 0.10f, 0.0f), 128);
            _btn = Vertical(new Color(0.20f, 0.26f, 0.38f, 0.92f), new Color(0.10f, 0.13f, 0.20f, 0.92f));
            _btnHover = Vertical(new Color(0.32f, 0.40f, 0.58f, 0.98f), new Color(0.16f, 0.21f, 0.33f, 0.98f));
            _btnMain = Vertical(new Color(0.30f, 0.48f, 0.78f, 1f), new Color(0.16f, 0.28f, 0.52f, 1f));
            _btnMainHover = Vertical(new Color(0.40f, 0.60f, 0.90f, 1f), new Color(0.22f, 0.36f, 0.64f, 1f));
            _title = new GUIStyle(GUI.skin.label) { fontSize = 58, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _title.normal.textColor = new Color(0.95f, 0.97f, 1f);
            _titleShadow = new GUIStyle(_title);
            _titleShadow.normal.textColor = new Color(0f, 0f, 0f, 0.55f);
            _subtitle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Italic, wordWrap = true };
            _subtitle.normal.textColor = new Color(0.85f, 0.9f, 1f, 0.92f);
            _small = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            _small.normal.textColor = new Color(0.75f, 0.8f, 0.9f, 0.85f);
            _button = new GUIStyle(GUI.skin.button) { fontSize = 22, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(58, 12, 4, 4) };
            _button.normal.background = _btn; _button.hover.background = _btnHover; _button.active.background = _btnHover;
            _button.normal.textColor = new Color(0.92f, 0.95f, 1f); _button.hover.textColor = Color.white; _button.active.textColor = Color.white;
            _buttonMain = new GUIStyle(_button) { fontStyle = FontStyle.Bold };
            _buttonMain.normal.background = _btnMain; _buttonMain.hover.background = _btnMainHover; _buttonMain.active.background = _btnMainHover;
            _buttonMain.normal.textColor = Color.white; _buttonMain.hover.textColor = Color.white;
        }

        static bool MenuButton68(Rect r, string iconKey, string label, GUIStyle style)
        {
            bool clicked = GUI.Button(r, label, style);
            Icons.Draw(new Rect(r.x + 14f, r.y + (r.height - 32f) * 0.5f, 32f, 32f), iconKey);
            return clicked;
        }

        void OnGUI()
        {
            if (!_open) return;
            if (SettingsPanel.Instance != null && SettingsPanel.Instance.Visible) return;   // the settings window takes the screen
            if (SaveMenuPanel.Instance != null && SaveMenuPanel.Instance.IsOpen) return;     // Stage 70: Load Saves dialog takes the screen over the menu backdrop
            GUI.depth = -120;
            EnsureStyles();
            UiScale.Apply();
            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;
            float fade = Mathf.Clamp01((Time.unscaledTime - _openedAt) / 0.8f);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, vw, vh), _gradient);
            float tt = Time.unscaledTime;
            GUI.color = new Color(1f, 1f, 1f, fade);

            // Stage 13, 68 & 81: unified frosted glass menu panel + aligned Early-Access/Analytics card
            int buttons = _latest >= 0 ? 5 : 4;
            float bh = 54f, gap = 10f;
            float titleW = _title.CalcSize(new GUIContent("Architect of Souls")).x;
            float panelW = Mathf.Min(Mathf.Max(620f, titleW + 64f), vw - 80f);
            float panelX = Mathf.Max(40f, vw * 0.055f);
            float x = panelX + 28f;
            float bw = panelW - 56f;

            float buttonsH = buttons * (bh + gap) - gap;
            float topPad = 142f;
            float botPad = 24f;
            float panelH = topPad + buttonsH + botPad;
            float cardGap = 14f;
            float noteH = 142f;
            float totalH = panelH + cardGap + noteH;
            float panelY = Mathf.Max(20f, (vh - totalH) * 0.5f);
            float y = panelY + topPad;

            // Sleek vertical frosted glass panel behind title & buttons
            Rect panelR = new Rect(panelX, panelY, panelW, panelH);
            GUI.color = new Color(0.04f, 0.07f, 0.14f, 0.78f * fade);
            GUI.DrawTexture(panelR, _white);
            GUI.color = new Color(0.95f, 0.80f, 0.42f, 0.90f * fade);
            GUI.DrawTexture(new Rect(panelR.x, panelR.y, 4f, panelR.height), _white);
            GUI.color = new Color(0.35f, 0.52f, 0.78f, 0.34f * fade);
            GUI.DrawTexture(new Rect(panelR.x, panelR.y, panelR.width, 1f), _white);
            GUI.DrawTexture(new Rect(panelR.x, panelR.yMax - 1f, panelR.width, 1f), _white);
            GUI.DrawTexture(new Rect(panelR.xMax - 1f, panelR.y, 1f, panelR.height), _white);
            GUI.color = new Color(1f, 1f, 1f, fade);

            float glow = 0.5f + 0.5f * Mathf.Sin(tt * 1.3f);
            GUI.Label(new Rect(x + 3f, panelY + 20f, bw + 12f, 74f), "Architect of Souls", _titleShadow);
            var tc = _title.normal.textColor;
            _title.normal.textColor = Color.Lerp(new Color(0.92f, 0.95f, 1.0f), new Color(1f, 0.94f, 0.76f), glow);
            GUI.Label(new Rect(x, panelY + 17f, bw + 12f, 74f), "Architect of Souls", _title);
            _title.normal.textColor = tc;
            var subOld = _subtitle.normal.textColor;
            _subtitle.normal.textColor = new Color(0.95f, 0.82f, 0.46f, 0.92f * fade);
            GUI.Label(new Rect(x + 2f, panelY + 92f, bw, 34f), Loc.T("Симулятор Бога · Створи, веди та керуй світом", "God Simulator · Create, Guide & Rule Your World"), _subtitle);
            _subtitle.normal.textColor = subOld;
            if (_latest >= 0)
            {
                if (MenuButton68(new Rect(x, y, bw, bh), "menu_continue", Loc.Tr("Продовжити"), _buttonMain)) _pending = Op.Continue;
                y += bh + gap;
                if (MenuButton68(new Rect(x, y, bw, bh), "menu_newworld", Loc.Tr("Новий світ"), _button)) _pending = Op.NewGame;
            }
            else if (MenuButton68(new Rect(x, y, bw, bh), "menu_newworld", Loc.Tr("Новий світ"), _buttonMain)) _pending = Op.NewGame;
            y += bh + gap;
            if (MenuButton68(new Rect(x, y, bw, bh), "menu_load", Loc.Tr("Завантажити"), _button)) _pending = Op.Saves;
            y += bh + gap;
            if (MenuButton68(new Rect(x, y, bw, bh), "menu_settings", Loc.Tr("Налаштування"), _button)) _pending = Op.Settings;
            y += bh + gap;
            if (MenuButton68(new Rect(x, y, bw, bh), "menu_quit", Loc.Tr("Вийти"), _button)) _pending = Op.Quit;

            // Stage 70 + 74 + 81: Aligned Early-Access & Anonymous Analytics card with identical width & X
            float noteY = panelR.yMax + cardGap;
            float noteW = panelW;
            Color bgOld = GUI.color;
            // Card backdrop + subtle border + matching gold left accent
            GUI.color = new Color(0.05f, 0.08f, 0.16f, 0.86f * fade);
            GUI.DrawTexture(new Rect(panelX, noteY, noteW, noteH), _white);
            GUI.color = new Color(0.32f, 0.45f, 0.68f, 0.38f * fade);
            GUI.DrawTexture(new Rect(panelX, noteY, noteW, 1f), _white);
            GUI.DrawTexture(new Rect(panelX, noteY + noteH - 1f, noteW, 1f), _white);
            GUI.DrawTexture(new Rect(panelX + noteW - 1f, noteY, 1f, noteH), _white);
            GUI.color = new Color(0.95f, 0.80f, 0.42f, 0.90f * fade);
            GUI.DrawTexture(new Rect(panelX, noteY, 4f, noteH), _white);
            // Subtle inner horizontal divider
            GUI.color = new Color(0.45f, 0.58f, 0.82f, 0.22f * fade);
            GUI.DrawTexture(new Rect(panelX + 20f, noteY + 54f, noteW - 40f, 1f), _white);
            GUI.color = bgOld;

            string devNote = Loc.IsEn
                ? "This game is in active development. Leave a review on itch.io — thank you for playing!"
                : "Гра знаходиться в активній розробці. Підтримайте автора — напишіть відгук на itch.io. Дякую за гру!";
            GUI.Label(new Rect(panelX + 20f, noteY + 12f, noteW - 40f, 38f), devNote, _small);

            string anaText = Loc.IsEn
                ? "Anonymous Analytics: the game collects anonymous data to improve your gameplay experience."
                : "Анонімна аналітика: гра збирає анонімні дані для покращення ігрового досвіду.";
            GUI.Label(new Rect(panelX + 20f, noteY + 66f, noteW - 224f, 60f), anaText, _small);

            bool anaOn = GameplayAnalytics74.Enabled;
            var pillStyle = new GUIStyle(anaOn ? _buttonMain : _button)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 2, 2)
            };
            string pillLbl = anaOn
                ? Loc.T("● Аналітика: Увімк.", "● Analytics: On")
                : Loc.T("○ Аналітика: Вимк.", "○ Analytics: Off");
            if (GUI.Button(new Rect(panelX + noteW - 192f, noteY + 78f, 172f, 36f), pillLbl, pillStyle))
                GameplayAnalytics74.Enabled = !anaOn;

            GUI.color = old;
        }
    }
}
