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

        void Close(bool resume)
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
                    Close(false);
                    if (SaveMenuPanel.Instance != null) SaveMenuPanel.Instance.Open();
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
            if (_title != null && _gradient != null) return;
            _white = Tex(Color.white);
            _gradient = Horizontal(new Color(0.02f, 0.04f, 0.10f, 0.94f), new Color(0.02f, 0.04f, 0.10f, 0.05f), 128);
            _btn = Vertical(new Color(0.20f, 0.26f, 0.38f, 0.92f), new Color(0.10f, 0.13f, 0.20f, 0.92f));
            _btnHover = Vertical(new Color(0.32f, 0.40f, 0.58f, 0.98f), new Color(0.16f, 0.21f, 0.33f, 0.98f));
            _btnMain = Vertical(new Color(0.98f, 0.72f, 0.28f, 1f), new Color(0.78f, 0.45f, 0.12f, 1f));
            _btnMainHover = Vertical(new Color(1f, 0.82f, 0.42f, 1f), new Color(0.88f, 0.55f, 0.18f, 1f));
            _title = new GUIStyle(GUI.skin.label) { fontSize = 78, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _title.normal.textColor = new Color(1f, 0.9f, 0.62f);
            _titleShadow = new GUIStyle(_title);
            _titleShadow.normal.textColor = new Color(0f, 0f, 0f, 0.55f);
            _subtitle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Italic, wordWrap = true };
            _subtitle.normal.textColor = new Color(0.85f, 0.9f, 1f, 0.92f);
            _small = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            _small.normal.textColor = new Color(0.75f, 0.8f, 0.9f, 0.85f);
            _button = new GUIStyle(GUI.skin.button) { fontSize = 22, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(26, 12, 4, 4) };
            _button.normal.background = _btn; _button.hover.background = _btnHover; _button.active.background = _btnHover;
            _button.normal.textColor = new Color(0.92f, 0.95f, 1f); _button.hover.textColor = Color.white; _button.active.textColor = Color.white;
            _buttonMain = new GUIStyle(_button) { fontStyle = FontStyle.Bold };
            _buttonMain.normal.background = _btnMain; _buttonMain.hover.background = _btnMainHover; _buttonMain.active.background = _btnMainHover;
            _buttonMain.normal.textColor = new Color(0.15f, 0.08f, 0.02f); _buttonMain.hover.textColor = new Color(0.1f, 0.05f, 0f);
        }

        void OnGUI()
        {
            if (!_open) return;
            if (SettingsPanel.Instance != null && SettingsPanel.Instance.Visible) return;   // the settings window takes the screen
            GUI.depth = -120;
            EnsureStyles();
            UiScale.Apply();
            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;
            float fade = Mathf.Clamp01((Time.unscaledTime - _openedAt) / 0.8f);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, vw * 0.75f, vh), _gradient);

            // twinkling stars on the dark side
            float tt = Time.unscaledTime;
            for (int i = 0; i < _stars.Length; i++)
            {
                var s = _stars[i];
                float tw = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(tt * (0.6f + (i % 7) * 0.13f) + s.z));
                GUI.color = new Color(1f, 0.95f, 0.85f, tw * fade * 0.8f);
                float sz = 1.5f + (i % 3);
                GUI.DrawTexture(new Rect(s.x * vw * 0.55f, s.y * vh, sz, sz), _white);
            }
            GUI.color = new Color(1f, 1f, 1f, fade);

            // Stage 13: only the title and the control buttons
            float bw = 420f, bh = 58f, gap = 14f;
            int buttons = _latest >= 0 ? 5 : 4;
            float x = Mathf.Max(60f, vw * 0.07f);
            float y = vh * 0.5f - (buttons * (bh + gap) - gap) * 0.5f + 40f;
            float glow = 0.5f + 0.5f * Mathf.Sin(tt * 1.3f);
            GUI.Label(new Rect(x + 4f, y - 125f, 900f, 100f), "Village Life", _titleShadow);
            var tc = _title.normal.textColor;
            _title.normal.textColor = Color.Lerp(new Color(1f, 0.86f, 0.55f), new Color(1f, 0.95f, 0.78f), glow);
            GUI.Label(new Rect(x, y - 130f, 900f, 100f), "Village Life", _title);
            _title.normal.textColor = tc;
            if (_latest >= 0)
            {
                if (GUI.Button(new Rect(x, y, bw, bh), "▶  Продовжити", _buttonMain)) _pending = Op.Continue;
                y += bh + gap;
                if (GUI.Button(new Rect(x, y, bw, bh), "✦  Новий світ", _button)) _pending = Op.NewGame;
            }
            else if (GUI.Button(new Rect(x, y, bw, bh), "✦  Новий світ", _buttonMain)) _pending = Op.NewGame;
            y += bh + gap;
            if (GUI.Button(new Rect(x, y, bw, bh), "☰  Завантажити", _button)) _pending = Op.Saves;
            y += bh + gap;
            if (GUI.Button(new Rect(x, y, bw, bh), "⚙  Налаштування", _button)) _pending = Op.Settings;
            y += bh + gap;
            if (GUI.Button(new Rect(x, y, bw, bh), "✕  Вийти", _button)) _pending = Op.Quit;
            GUI.color = old;
        }
    }
}
