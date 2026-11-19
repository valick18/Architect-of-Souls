using UnityEngine;
using VillageLife.Core;
using VillageLife.Saving;

namespace VillageLife.UI
{
    /// <summary>
    /// Game menu (F10): continue, new game, save / load into slots 1..5, load the autosave (slot 0), quit.
    /// Pauses the clock while open. Also handles F5 quick save (slot 1), F9 quick load (latest slot) and an
    /// autosave into slot 0 every two game days. Opens by itself at startup when a save exists.
    /// All buttons only queue an operation; the world is changed in Update (never inside OnGUI).
    /// </summary>
    public sealed class SaveMenuPanel : MonoBehaviour, IUiPanel
    {
        public const int AutoSaveEveryDays = 2;
        const float WindowWidth = 760f;
        const float Pad = 20f;
        const float RowHeight = 34f;
        const float RowGap = 6f;

        enum Op { None, Continue, NewGame, ConfirmNewGame, CancelNewGame, Save, Load, Quit }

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

        public bool IsOpen => _open;

        public void Init(GameRoot root)
        {
            _root = root;
            Instance = this;
            if (_root != null && _root.Clock != null) _lastAutoSaveDay = _root.Clock.State.Day;
        }

        void OnEnable()
        {
            UiBlocker.Register(this);
            GameSession.SessionChanged += OnSessionChanged;
        }

        void OnDisable()
        {
            UiBlocker.Unregister(this);
            GameSession.SessionChanged -= OnSessionChanged;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (Instance == null) Instance = this;
            if (SaveSystem.LatestSlot() >= 0 && MainMenuPanel.Instance == null) Open(true);   // Stage 12: the main menu covers startup
        }

        /// <summary>Modal: while open the whole screen belongs to the menu.</summary>
        public bool ContainsPointer(Vector2 guiPosition) => _open;

        public void Toggle()
        {
            if (_open) Close(true); else Open(false);
        }

        public void Open() => Open(false);

        void Open(bool startup)
        {
            if (_root == null || _root.Clock == null) return;
            var t = _root.Clock.State;
            if (!_open) _resumeSpeed = t.IsPaused ? 0 : t.SpeedIndex;
            if (!t.IsPaused) t.SetSpeedIndex(0);
            _open = true;
            _startup = startup;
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
            _open = false;
            _startup = false;
            _confirmNewGame = false;
            if (restoreSpeed && _root != null && _root.Clock != null) _root.Clock.State.SetSpeedIndex(_resumeSpeed);
        }

        void RefreshInfos()
        {
            for (int i = 0; i < _infos.Length; i++) _infos[i] = SaveSystem.GetInfo(i);
            _latestSlot = SaveSystem.LatestSlot();
        }

        void OnSessionChanged()
        {
            if (_root != null && _root.Clock != null) _lastAutoSaveDay = _root.Clock.State.Day;
        }

        /// <summary>Speed to write into a save: the menu's remembered speed while it holds the game paused.</summary>
        int SpeedForSave => _open ? _resumeSpeed : -1;

        // ---------- frame logic ----------

        void Update()
        {
            if (_root == null || _root.Clock == null || _root.SettlementSystem == null) return;
            var t = _root.Clock.State;

            RunPendingOp();

            if (InputService.Pressed(GameAction.OpenMenu)) Toggle();
            else if (_open && InputService.Pressed(GameAction.Cancel)) Close(true);

            if (InputService.Pressed(GameAction.QuickSave)) QuickSave();
            if (InputService.Pressed(GameAction.QuickLoad)) QuickLoad();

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
        }

        void QuickSave()
        {
            bool ok = GameSession.SaveTo(SaveSystem.QuickSaveSlot, SpeedForSave);
            Notifications.Post(ok ? "Гру збережено (слот " + SaveSystem.QuickSaveSlot + ")" : "Не вдалося зберегти гру");
            if (_open) { RefreshInfos(); _status = ok ? "Збережено у слот " + SaveSystem.QuickSaveSlot : "Помилка збереження"; }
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
                    GameSession.NewGame();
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

        // ---------- drawing (fixed rects, no GUILayout: safe when state changes between events) ----------

        void OnGUI()
        {
            if (!_open || _root == null) return;
            UiStyles.Ensure();
            UiScale.Apply();
            GUI.depth = -100; // above every other panel, and first to receive input
            float w = UiScale.VirtualWidth, h = UiScale.VirtualHeight;

            int slotRows = SaveSystem.SlotCount; // 5 player slots + autosave
            float height = Pad + 34f + 10f + RowHeight + RowGap + 30f + slotRows * (RowHeight + RowGap) + 26f + 8f + RowHeight + 10f + 22f + Pad;
            var win = new Rect(Mathf.Round((w - WindowWidth) * 0.5f), Mathf.Round(Mathf.Max(10f, (h - height) * 0.5f)), WindowWidth, height);

            UiStyles.Swatch(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, 0.55f));
            GUI.Box(win, GUIContent.none, UiStyles.Panel);

            float x = win.x + Pad, y = win.y + Pad, inner = win.width - Pad * 2f;
            GUI.Label(new Rect(x, y, inner, 30f), "Меню гри", UiStyles.Title);
            y += 34f + 10f;

            // Main row
            float half = (inner - 10f) * 0.5f;
            if (_confirmNewGame)
            {
                GUI.Label(new Rect(x, y, inner - 2f * 130f - 20f, RowHeight), "Почати нову гру? Незбережений прогрес буде втрачено.", UiStyles.Warning);
                if (GUI.Button(new Rect(x + inner - 2f * 130f - 10f, y, 130f, RowHeight), "Так, нова гра", UiStyles.ButtonActive)) Queue(Op.ConfirmNewGame, -1);
                if (GUI.Button(new Rect(x + inner - 130f, y, 130f, RowHeight), "Скасувати", UiStyles.Button)) Queue(Op.CancelNewGame, -1);
            }
            else
            {
                string continueLabel = _startup && _latestSlot >= 0 ? "Продовжити: " + SlotName(_latestSlot) : "Продовжити гру";
                if (GUI.Button(new Rect(x, y, half, RowHeight), continueLabel, UiStyles.ButtonActive)) Queue(Op.Continue, -1);
                if (GUI.Button(new Rect(x + half + 10f, y, half, RowHeight), "Нова гра", UiStyles.Button)) Queue(Op.NewGame, -1);
            }
            y += RowHeight + RowGap;

            GUI.Label(new Rect(x, y + 4f, inner, 24f), "Збереження", UiStyles.Header);
            y += 30f;

            const float buttonWidth = 120f;
            float labelWidth = inner - buttonWidth * 2f - 20f;
            for (int i = 1; i < SaveSystem.SlotCount; i++)
            {
                var info = _infos[i];
                GUI.Label(new Rect(x, y + 7f, labelWidth, RowHeight), SlotName(i) + ": " + (info != null ? info.Summary : "порожньо"), UiStyles.Label);
                if (GUI.Button(new Rect(x + labelWidth + 10f, y, buttonWidth, RowHeight), "Зберегти", UiStyles.Button)) Queue(Op.Save, i);
                bool canLoad = info != null && info.Exists && !info.Corrupt;
                bool oldEnabled = GUI.enabled;
                GUI.enabled = canLoad;
                if (GUI.Button(new Rect(x + labelWidth + 20f + buttonWidth, y, buttonWidth, RowHeight), "Завантажити", UiStyles.Button)) Queue(Op.Load, i);
                GUI.enabled = oldEnabled;
                y += RowHeight + RowGap;
            }

            {
                var auto = _infos[SaveSystem.AutoSaveSlot];
                GUI.Label(new Rect(x, y + 7f, labelWidth + buttonWidth + 10f, RowHeight), SlotName(SaveSystem.AutoSaveSlot) + ": " + (auto != null ? auto.Summary : "порожньо"), UiStyles.Label);
                bool canLoad = auto != null && auto.Exists && !auto.Corrupt;
                bool oldEnabled = GUI.enabled;
                GUI.enabled = canLoad;
                if (GUI.Button(new Rect(x + labelWidth + 20f + buttonWidth, y, buttonWidth, RowHeight), "Завантажити", UiStyles.Button)) Queue(Op.Load, SaveSystem.AutoSaveSlot);
                GUI.enabled = oldEnabled;
                y += RowHeight + RowGap;
            }

            GUI.Label(new Rect(x, y, inner, 24f), string.IsNullOrEmpty(_status) ? "" : _status, UiStyles.Small);
            y += 26f + 8f;

            if (GUI.Button(new Rect(x, y, inner, RowHeight), "Вийти з гри", UiStyles.Button)) Queue(Op.Quit, -1);
            y += RowHeight + 10f;

            GUI.Label(new Rect(x, y, inner, 22f), "F5 — швидке збереження (слот 1) · F9 — завантажити останнє · F10 / Esc — закрити меню", UiStyles.Small);

            // Invisible full-screen catcher drawn last: eats clicks that missed the window's buttons so panels below never get them.
            GUI.Button(new Rect(0f, 0f, w, h), GUIContent.none, GUIStyle.none);
        }

        static string SlotName(int slot) => slot == SaveSystem.AutoSaveSlot ? "Автозбереження" : "Слот " + slot;
    }
}
