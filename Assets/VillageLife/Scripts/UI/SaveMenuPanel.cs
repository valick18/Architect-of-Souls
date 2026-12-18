using System;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.Saving;
using VillageLife.UI.Toolkit;

namespace VillageLife.UI
{
    /// <summary>
    /// Game menu (F10): continue, new game, save / load into slots 1..5, load the autosave (slot 0), quit.
    /// Pauses the clock while open. Also handles F5 quick save (slot 1), F9 quick load (latest slot) and an
    /// autosave into slot 0 every two game days. Opens by itself at startup when a save exists.
    /// All buttons only queue an operation; the world is changed in Update (never inside a UI callback).
    /// Stage 26 (UI Toolkit): the window is a UI Toolkit element over a dimmed full-screen overlay that blocks world
    /// clicks (through UiToolkitRoot) and draws over the IMGUI panels. OnGUI only keeps the invisible full-screen
    /// click catcher so IMGUI panels below never get the clicks.
    /// </summary>
    public sealed class SaveMenuPanel : MonoBehaviour
    {
        public const int AutoSaveEveryDays = 2;
        const float WindowWidth = 760f;
        const float Pad = 20f;
        const float Inner = 716f;          // WindowWidth - 2 * Pad - borders, with a little slack
        const float RowHeight = 34f;
        const float RowGap = 6f;
        const float ButtonWidth = 120f;

        static readonly Color HeaderColor = new Color(0.95f, 0.85f, 0.6f);
        static readonly Color LabelColor = new Color(0.92f, 0.94f, 0.96f);
        static readonly Color SmallColor = new Color(0.70f, 0.75f, 0.80f);
        static readonly Color WarningColor = new Color(1f, 0.55f, 0.45f);

        enum Op { None, Continue, NewGame, ConfirmNewGame, CancelNewGame, Save, Load, Quit, Close }

        public static SaveMenuPanel Instance { get; private set; }

        GameRoot _root;
        bool _open;
        bool _startup;              // opened automatically at boot: "Continue" loads the latest save
        bool _confirmNewGame;
        int _resumeSpeed = 1;
        int _lastAutoSaveDay = 1;
        int _latestSlot = -1;
        string _status;
        readonly SaveSlotInfo[] _infos = new SaveSlotInfo[SaveSystem.SlotCount];
        Op _pendingOp = Op.None;
        int _pendingSlot = -1;

        // ---- UI Toolkit elements (Stage 53: 6-tab Pause Menu with dedicated Load & Save tabs + custom save name)
        VisualElement _overlay, _win, _mainRow, _confirmRow;
        VisualElement _paneLoad53, _paneSave53;
        Button _continue, _tabLoad53, _tabSave53;
        TextField _saveNameField53;
        int _menuTab53 = -1;   // Stage 54: -1 = clean 6-button menu only; 0 = Load tab; 1 = Save tab
        readonly Label[] _slotLabels = new Label[SaveSystem.SlotCount];
        readonly Label[] _saveSlotLabels53 = new Label[SaveSystem.SlotCount];
        readonly Button[] _loadButtons = new Button[SaveSystem.SlotCount];
        Label _statusLabel;
        bool _shown;

        public bool IsOpen => _open;

        public void Init(GameRoot root)
        {
            _root = root;
            Instance = this;
            if (_root != null && _root.Clock != null) _lastAutoSaveDay = _root.Clock.State.Day;
            UiToolkitRoot.Ensure(gameObject);
        }

        void OnEnable()
        {
            GameSession.SessionChanged += OnSessionChanged;
        }

        void OnDisable()
        {
            GameSession.SessionChanged -= OnSessionChanged;
            if (_overlay != null) _overlay.style.display = DisplayStyle.None;
            _shown = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_overlay != null) _overlay.RemoveFromHierarchy();
        }

        void Start()
        {
            if (Instance == null) Instance = this;
            if (SaveSystem.LatestSlot() >= 0 && MainMenuPanel.Instance == null) Open(true);   // Stage 12: the main menu covers startup
        }

        /// <summary>Modal: while open the whole screen belongs to the menu. (World clicks are now blocked by the
        /// UI Toolkit overlay through UiToolkitRoot; kept for compatibility.)</summary>
        public bool ContainsPointer(Vector2 guiPosition) => _open;

        public void Toggle()
        {
            if (_open) Close(true); else Open(false);
        }

        bool _fromMainMenu69;

        public void Open() => Open(false);

        /// <summary>Stage 69 (report 120602): opens directly on the Load Saves tab (including player saves &amp; autosave).</summary>
        public void OpenLoadTab(bool fromMainMenu = false)
        {
            Open(false);
            _fromMainMenu69 = fromMainMenu;
            _menuTab53 = 0;
            RefreshInfos();
        }

        void Open(bool startup)
        {
            if (_root == null || _root.Clock == null) return;
            var t = _root.Clock.State;
            if (!_open) _resumeSpeed = t.IsPaused ? 0 : t.SpeedIndex;
            if (!t.IsPaused) t.SetSpeedIndex(0);
            _open = true;
            _startup = startup;
            _menuTab53 = -1;   // Stage 54: open cleanly with just the 6 buttons (no extra fields until Load/Save clicked)
            _confirmNewGame = false;
            _status = null;
            RefreshInfos();
            if (startup && _latestSlot >= 0 && _infos[_latestSlot] != null)
                _status = "Останнє збереження — " + SlotName(_latestSlot) + ": " + _infos[_latestSlot].Summary;
        }

        /// <summary>Closes the menu; restoreSpeed puts back the speed the player had before opening it.</summary>
        public void Close(bool restoreSpeed)
        {
            if (!_open) return;
            bool backToMain = _fromMainMenu69 && restoreSpeed;
            _fromMainMenu69 = false;
            _open = false;
            _startup = false;
            _confirmNewGame = false;
            if (backToMain && MainMenuPanel.Instance != null) { MainMenuPanel.Instance.Open(); return; }
            if (restoreSpeed && _root != null && _root.Clock != null) _root.Clock.State.SetSpeedIndex(_resumeSpeed);
        }

        void RefreshInfos()
        {
            for (int i = 0; i < _infos.Length; i++) _infos[i] = SaveSystem.GetInfo(i);
            _latestSlot = SaveSystem.LatestSlot();
        }

        void OnSessionChanged()
        {
            if (MainMenuPanel.Instance != null && MainMenuPanel.Instance.IsOpen) MainMenuPanel.Instance.Close(false);
            if (_root != null && _root.Clock != null) _lastAutoSaveDay = _root.Clock.State.Day;
        }

        /// <summary>Speed to write into a save: the menu's remembered speed while it holds the game paused.</summary>
        int SpeedForSave => _open ? _resumeSpeed : -1;

        // ---------- frame logic ----------

        void Update()
        {
            UpdateLogic();
            UpdateUi();
        }

        void UpdateLogic()
        {
            if (_root == null || _root.Clock == null || _root.SettlementSystem == null) return;
            var t = _root.Clock.State;

            RunPendingOp();

            // Hotkeys stay silent while a UI Toolkit text field is being typed in (IMGUI text fields: InputService.Pressed)
            if (!ToolkitTextFocused())
            {
                if (InputService.Pressed(GameAction.OpenMenu)) Toggle();
                else if (InputService.Pressed(GameAction.Cancel))
                {
                    if (_open) Close(true);
                    else
                    {
                        bool hasInteraction = _root.Interaction != null && (
                            _root.Interaction.Mode != VillageLife.Interaction.InteractionMode.Normal ||
                            _root.Interaction.Selected != null ||
                            _root.Interaction.SelectedBuilding != null ||
                            _root.Interaction.SelectedAnimal != null);
                        bool inPoss = VillageLife.Possession.PossessionController.Instance != null && VillageLife.Possession.PossessionController.Instance.IsActive;
                        bool anyModal = MainMenuPanel.IsBlocking || UniversePanel.Active ||
                            HudPanel.IsTutorialOpen90 ||
                            CommandmentsPanel90.IsOpen90 ||
                            (SettingsPanel.Instance != null && SettingsPanel.Instance.Visible) ||
                            (TechPanel.Instance != null && TechPanel.Instance.Visible) ||
                            (JournalPanel.Instance != null && JournalPanel.Instance.Visible) ||
                            (MonarchyPanel.Instance != null && MonarchyPanel.Instance.Visible) ||
                            (DiplomacyPanel.Instance != null && DiplomacyPanel.Instance.Visible) ||
                            (TimeControlPanel.Instance != null && TimeControlPanel.Instance.Visible);
                        if (!hasInteraction && !inPoss && !anyModal) Open(false);
                    }
                }

                if (InputService.Pressed(GameAction.QuickSave)) QuickSave();
                if (InputService.Pressed(GameAction.QuickLoad)) QuickLoad();
            }

            // The menu holds the game paused (speed keys pressed meanwhile become the resume speed).
            if (_open && !t.IsPaused)
            {
                _resumeSpeed = t.SpeedIndex;
                t.SetSpeedIndex(0);
            }

            // Autosave every AutoSaveEveryDays game days while there is something to save.
            int day = t.Day;
            if (day < _lastAutoSaveDay) _lastAutoSaveDay = day;
            if (!_open && day >= _lastAutoSaveDay + AutoSaveEveryDays)
            {
                _lastAutoSaveDay = day;
                if (_root.SettlementSystem.Settlements.Count > 0)
                {
                    if (GameSession.SaveTo(SaveSystem.AutoSaveSlot)) Notifications.Post("Автозбереження (день " + day + ")");
                    else Notifications.Post("Не вдалося виконати автозбереження");
                }
            }
            // Stage 30: also every 4 real minutes, so closing the game never loses much
            _realSave30 -= Time.unscaledDeltaTime;
            if (_realSave30 <= 0f) { _realSave30 = 240f; if (!_open) SaveOnExit30(false); }
        }

        // ---------------------------------------------------------------- Stage 30: the game is kept when it is closed

        float _realSave30 = 240f, _lastExitSave30 = -999f;

        void OnApplicationQuit() => SaveOnExit30(true);

        void OnApplicationPause(bool paused) { if (paused) SaveOnExit30(true); }

        void OnApplicationFocus(bool focus) { if (!focus) SaveOnExit30(false); }

        /// <summary>
        /// Writes the autosave (slot 0) when the game is closed, minimised or every few minutes, so «Продовжити»
        /// after a restart continues exactly where the player left (caravans, wild nature, the chosen star and planet included).
        /// Never while the world is being created, and never an untouched start world over a real save.
        /// </summary>
        void SaveOnExit30(bool force)
        {
            if (_root == null || _root.SettlementSystem == null || !GameSession.IsReady || UniversePanel.Active) return;
            if (!GameSession.Live30 && _root.SettlementSystem.Settlements.Count == 0) return;
            if (!force && Time.unscaledTime - _lastExitSave30 < 30f) return;
            _lastExitSave30 = Time.unscaledTime;
            try { GameSession.SaveTo(SaveSystem.AutoSaveSlot); }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        void QuickSave()
        {
            bool ok = GameSession.SaveTo(SaveSystem.QuickSaveSlot, SpeedForSave);
            Notifications.Post(ok ? "Швидке збереження виконано (F5)" : "Не вдалося зберегти гру");
            if (_open) { RefreshInfos(); _status = ok ? "Швидке збереження оновлено (F5)" : "Помилка збереження"; }
        }

        void QuickLoad()
        {
            int slot = SaveSystem.LatestSlot();
            if (slot < 0) { Notifications.Post("Немає збережених ігор"); return; }
            LoadSlot(slot);
        }

        void LoadSlot(int slot)
        {
            bool wasOpen = _open;
            if (GameSession.LoadFrom(slot))
            {
                // The loaded save decides the speed; do not restore the pre-menu speed.
                if (wasOpen) Close(false);
            }
            else if (wasOpen)
            {
                RefreshInfos();
                _status = "Не вдалося завантажити слот " + slot;
            }
        }

        void RunPendingOp()
        {
            var op = _pendingOp;
            int slot = _pendingSlot;
            _pendingOp = Op.None;
            _pendingSlot = -1;
            switch (op)
            {
                case Op.Continue:
                    if (_startup && _latestSlot >= 0) LoadSlot(_latestSlot);
                    else Close(true);
                    break;
                case Op.NewGame:
                    // At boot the world is already a fresh planet: just start playing.
                    if (_startup || _root.SettlementSystem.Settlements.Count == 0) { Close(true); break; }
                    _confirmNewGame = true;
                    break;
                case Op.ConfirmNewGame:
                    if (UniversePanel.Instance != null) UniversePanel.Instance.Begin(); else GameSession.NewGame();   // Stage 30
                    Close(false);
                    break;
                case Op.CancelNewGame:
                    _confirmNewGame = false;
                    break;
                case Op.Save:
                {
                    bool ok = GameSession.SaveTo(slot, SpeedForSave);
                    RefreshInfos();
                    _status = ok ? "Збережено у слот " + slot : "Помилка збереження у слот " + slot;
                    Notifications.Post(ok ? "Гру збережено (слот " + slot + ")" : "Не вдалося зберегти гру");
                    break;
                }
                case Op.Load:
                    LoadSlot(slot);
                    break;
                case Op.Quit:
                    Quit();
                    break;
                case Op.Close:
                    Close(true);
                    break;
            }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Queue(Op op, int slot)
        {
            _pendingOp = op;
            _pendingSlot = slot;
        }


        // ---------- UI Toolkit window (built once, refreshed every frame while open) ----------

        void UpdateUi()
        {
            if (_overlay == null) Build();
            if (_overlay == null) return;
            bool show = _open && _root != null;
            if (show != _shown)
            {
                _shown = show;
                _overlay.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!show) return;
            // Above the other UI Toolkit windows; the settings window (IMGUI depth -110 before) stays above this menu (-100).
            var settings = SettingsPanel.Instance;
            bool settingsOnTop = settings != null && settings.Visible;
            var parent = _overlay.parent;
            if (!settingsOnTop && parent != null && parent.IndexOf(_overlay) != parent.childCount - 1) _overlay.BringToFront();
            Fill();
        }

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

            _win = UiToolkitRoot.Window("Меню гри", () => Queue(Op.Close, -1), WindowWidth);
            _win.style.position = Position.Relative;   // centred by the overlay
            _win.style.flexShrink = 0;
            _win.style.paddingLeft = Pad; _win.style.paddingRight = Pad;
            _win.style.paddingTop = 14; _win.style.paddingBottom = Pad;
            var closeX = _win.Q<Button>();     // the header × (keyboard submit must never press it)
            if (closeX != null) closeX.focusable = false;

            // Main row
            // Stage 53: clean 2-column Pause Menu with 6 sidebar buttons + dedicated Load/Save content panes
            var layout = UiToolkitRoot.Row();
            layout.style.width = Inner;
            layout.style.alignItems = Align.FlexStart;
            layout.style.marginBottom = 8;

            // Left sidebar (6 clearly ordered menu buttons)
            var nav = new VisualElement();
            nav.style.width = 210f;
            nav.style.flexShrink = 0;
            nav.style.marginRight = 14f;

            _continue = Btn("Продовжити гру", 210f, RowHeight, () => Queue(Op.Continue, -1));
            UiToolkitRoot.SetOn(_continue, true);
            _continue.style.marginBottom = 6;
            nav.Add(_continue);

            _tabLoad53 = Btn("Завантажити гру", 210f, RowHeight, () => { _menuTab53 = 0; Fill(); });
            _tabLoad53.style.marginBottom = 6;
            nav.Add(_tabLoad53);

            _tabSave53 = Btn("Зберегти гру", 210f, RowHeight, () => { _menuTab53 = 1; Fill(); });
            _tabSave53.style.marginBottom = 6;
            nav.Add(_tabSave53);

            var settingsBtn = Btn("Налаштування", 210f, RowHeight, () =>
            {
                Close(false);
                if (SettingsPanel.Instance != null) SettingsPanel.Instance.Visible = true;
            });
            settingsBtn.style.marginBottom = 6;
            nav.Add(settingsBtn);

            var mainMenuBtn = Btn("До головного меню", 210f, RowHeight, () =>
            {
                Close(false);
                if (MainMenuPanel.Instance != null) MainMenuPanel.Instance.Open();
            });
            mainMenuBtn.style.marginBottom = 6;
            nav.Add(mainMenuBtn);

            var quit = Btn("Вийти з гри", 210f, RowHeight, () => Queue(Op.Quit, -1));
            nav.Add(quit);
            layout.Add(nav);

            // Right content pane (switches cleanly between Load tab & Save tab)
            float paneW = Inner - 224f;
            var right = new VisualElement();
            right.style.width = paneW;
            right.style.flexShrink = 0;

            _mainRow = new VisualElement { style = { display = DisplayStyle.None } };
            _confirmRow = new VisualElement { style = { display = DisplayStyle.None } };

            // --- TAB 0: LOAD GAME ---
            _paneLoad53 = new VisualElement();
            _paneLoad53.Add(Text("Завантажити збереження", paneW, 16, HeaderColor, true));
            float loadLblW = paneW - ButtonWidth - 12f;
            for (int i = 1; i < SaveSystem.SlotCount; i++)
            {
                int slot = i;
                var row = FixedRow(paneW, RowHeight);
                row.style.marginTop = 6;
                var label = Text("", loadLblW, 14, LabelColor);
                row.Add(label);
                var load = Btn("Завантажити", ButtonWidth, RowHeight, () => Queue(Op.Load, slot));
                load.style.marginLeft = 8;
                row.Add(load);
                _slotLabels[i] = label;
                _loadButtons[i] = load;
                _paneLoad53.Add(row);
            }
            {
                var row = FixedRow(paneW, RowHeight);
                row.style.marginTop = 6;
                var label = Text("", loadLblW, 14, LabelColor);
                row.Add(label);
                var load = Btn("Завантажити", ButtonWidth, RowHeight, () => Queue(Op.Load, SaveSystem.AutoSaveSlot));
                load.style.marginLeft = 8;
                row.Add(load);
                _slotLabels[SaveSystem.AutoSaveSlot] = label;
                _loadButtons[SaveSystem.AutoSaveSlot] = load;
                _paneLoad53.Add(row);
            }
            right.Add(_paneLoad53);

            // --- TAB 1: SAVE GAME (with custom save name TextField!) ---
            _paneSave53 = new VisualElement();
            _paneSave53.Add(Text("Зберегти гру", paneW, 16, HeaderColor, true));
            var nameLbl = Text("Назва збереження (необов'язково):", paneW, 13, SmallColor);
            nameLbl.style.marginTop = 4;
            _paneSave53.Add(nameLbl);
            _saveNameField53 = new TextField();
            _saveNameField53.value = "";
            _saveNameField53.style.width = paneW;
            _saveNameField53.style.marginTop = 4;
            _saveNameField53.style.marginBottom = 8;
            _paneSave53.Add(_saveNameField53);

            float saveLblW = paneW - ButtonWidth - 12f;
            for (int i = 1; i < SaveSystem.QuickSaveSlot; i++)
            {
                int slot = i;
                var row = FixedRow(paneW, RowHeight);
                row.style.marginTop = 6;
                var label = Text("", saveLblW, 14, LabelColor);
                row.Add(label);
                var save = Btn("Зберегти", ButtonWidth, RowHeight, () =>
                {
                    string custom = _saveNameField53 != null ? (_saveNameField53.value ?? "").Trim() : "";
                    if (!string.IsNullOrEmpty(custom))
                    {
                        PlayerPrefs.SetString("VL_SaveName53_" + slot, custom);
                        PlayerPrefs.Save();
                    }
                    Queue(Op.Save, slot);
                });
                save.style.marginLeft = 8;
                row.Add(save);
                _saveSlotLabels53[i] = label;
                _paneSave53.Add(row);
            }
            right.Add(_paneSave53);
            layout.Add(right);
            _win.Add(layout);

            _statusLabel = Text("", Inner, 13, SmallColor);
            _statusLabel.style.width = Length.Percent(100);
            _statusLabel.style.whiteSpace = WhiteSpace.Normal;
            _statusLabel.style.minHeight = 22;
            _statusLabel.style.marginBottom = 6;
            _statusLabel.style.flexShrink = 0;
            _win.Add(_statusLabel);

            var hint = Text("F5 — швидке збереження · F9 — завантажити останнє · Esc / F10 — меню", Inner, 12, SmallColor);
            hint.style.width = Length.Percent(100);
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            hint.style.flexShrink = 0;
            _win.Add(hint);

            _overlay.Add(_win);
            ui.Add(_overlay);
            _shown = false;
        }

        void Fill()
        {
            SetText(_continue, _startup && _latestSlot >= 0 ? "Продовжити: " + SlotName(_latestSlot) : "Продовжити гру");
            bool showPane = _menuTab53 == 0 || _menuTab53 == 1;
            if (_win != null) _win.style.width = showPane ? WindowWidth : 260f;
            SetDisplay(_paneLoad53, _menuTab53 == 0);
            SetDisplay(_paneSave53, _menuTab53 == 1);
            if (_tabLoad53 != null) UiToolkitRoot.SetOn(_tabLoad53, _menuTab53 == 0);
            if (_tabSave53 != null) UiToolkitRoot.SetOn(_tabSave53, _menuTab53 == 1);
            for (int i = 0; i < _slotLabels.Length; i++)
            {
                var info = _infos[i];
                string line = SlotName(i) + ": " + (info != null ? info.Summary : "порожньо");
                if (_slotLabels[i] != null) SetText(_slotLabels[i], line);
                if (_saveSlotLabels53[i] != null) SetText(_saveSlotLabels53[i], line);
                bool canLoad = info != null && info.Exists && !info.Corrupt;
                if (_loadButtons[i] != null) SetEnabledLook(_loadButtons[i], canLoad);
            }
            SetText(_statusLabel, string.IsNullOrEmpty(_status) ? "" : _status);
        }

        // ---------- small helpers (UiToolkitRoot stays untouched) ----------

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

        static VisualElement FixedRow(float width, float height)
        {
            var r = UiToolkitRoot.Row();
            r.style.width = width;
            r.style.minHeight = height;
            r.style.flexShrink = 0;
            r.style.flexWrap = Wrap.Wrap;
            return r;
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
            b.focusable = false;           // Space / Enter never re-press a menu button (F-keys stay the only shortcuts)
            b.style.width = width;
            b.style.height = height;
            b.style.marginLeft = 0;
            b.style.marginRight = 0;
            b.style.fontSize = 15;
            b.style.overflow = Overflow.Hidden;
            return b;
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


        /// <summary>Invisible full-screen click catcher (not a window): eats clicks so IMGUI panels below never get them.</summary>
        void OnGUI()
        {
            if (!_open || _root == null) return;
            UiScale.Apply();
            GUI.depth = -100; // above every other IMGUI panel, and first to receive input
            GUI.Button(new Rect(0f, 0f, UiScale.VirtualWidth, UiScale.VirtualHeight), GUIContent.none, GUIStyle.none);
        }

        static string SlotName(int slot)
        {
            if (slot == SaveSystem.AutoSaveSlot) return "Автозбереження";
            if (slot == SaveSystem.QuickSaveSlot) return "Швидке збереження (F5)";
            string custom = PlayerPrefs.GetString("VL_SaveName53_" + slot, "");
            return string.IsNullOrEmpty(custom) ? "Слот " + slot : custom;
        }
    }
}
