using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.God;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Right-click menu at the cursor (Black &amp; White style direct commands):
    /// villager: go home, eat, rest, talk to a friend, celebrate, work, explore, study, heal, follow, blessings;
    /// building: open its panel, speed up, priority, "everybody to the building site";
    /// ground with nobody selected: quick god powers at that point.
    /// Opened by InteractionController.ContextMenuRequested; closes on a click outside, Esc or a mode change.
    /// Stage 26: drawn with UI Toolkit (UiToolkitRoot) instead of IMGUI. The rows are still rebuilt every frame from the
    /// game state (so costs, locks and names stay live); the elements are only rebuilt when the shape of the menu changes,
    /// otherwise texts, icons and the enabled look are updated in place. Locked rows show why on hover (tooltip).
    /// </summary>
    public sealed class ContextMenuPanel : MonoBehaviour, IUiPanel
    {
        const float Width = 280f, RowHeight = 26f, HeaderHeight = 24f, Pad = 8f;
        const float TipWidth = 330f;

        public static ContextMenuPanel Instance { get; private set; }

        struct Row
        {
            public string Label;
            public bool Enabled;
            public bool Header;
            public Action Click;   // null and !Header: information line
            public string Icon;    // Stage 17: icon key (UI.Icons)
            public string Lock;    // Stage 17: why it is locked (shown on hover), null = open
        }

        /// <summary>Stage 26: the UI Toolkit element of one row and what it currently shows.</summary>
        sealed class RowView
        {
            public VisualElement Root;
            public Label Text;
            public Image Icon;
            public Image LockIcon;
            public bool Header, Info, HasIcon;
            public string ShownLabel, ShownIcon;
            public bool ShownOpen, ShownLocked, Painted, Hover;
        }

        static readonly Color HeaderColor = new Color(0.95f, 0.85f, 0.6f);      // UiStyles.Header
        static readonly Color InfoColor = new Color(0.70f, 0.75f, 0.80f);        // UiStyles.Small
        static readonly Color RowText = new Color(1f, 0.93f, 0.8f);              // UiStyles.PowerButton
        static readonly Color RowTextOff = new Color(1f, 0.93f, 0.8f, 0.45f);
        static readonly Color RowBg = new Color(0.16f, 0.20f, 0.28f, 0.95f);
        static readonly Color RowBgOff = new Color(0.16f, 0.20f, 0.28f, 0.5f);
        static readonly Color RowHover = new Color(0.26f, 0.32f, 0.45f, 1f);
        static readonly Color IconOff = new Color(0.55f, 0.55f, 0.6f, 0.55f);    // Icons.Draw(dim)
        static readonly Color TipText = new Color(1f, 0.95f, 0.85f);             // UiTooltip
        static readonly Color TipBg = new Color(0.05f, 0.06f, 0.09f, 0.96f);

        InteractionController _interaction;
        SettlementManager _settlements;
        GodPowers _god;
        bool _open;
        ContextRequest _req;
        Vector2 _guiPos;
        int _openedFrame;
        Action _pending;   // clicked row: runs in the next Update, so no panel changes in the middle of UI event handling
        readonly List<Row> _rows = new List<Row>();

        // Stage 26: UI Toolkit elements
        VisualElement _win;
        Label _tip;
        readonly List<RowView> _views = new List<RowView>();
        bool _shown, _tipVisible;
        int _hover = -1;
        float _placedX = float.NaN, _placedY = float.NaN, _tipX = float.NaN, _tipY = float.NaN;
        string _tipShown;

        static readonly GodPower[] GroundPowers =
            { GodPower.FoodGift, GodPower.Rain, GodPower.Heal, GodPower.Festival, GodPower.Lightning, GodPower.CreateMan, GodPower.CreateWoman };
        static readonly VillagerPower[] Blessings = { VillagerPower.Heal, VillagerPower.Inspire, VillagerPower.Matchmake, VillagerPower.Grow };
        /// <summary>Fix pack 6: the god's powers over a marriage in the person menu.</summary>
        static readonly GodPower[] MarriagePowers = { GodPower.BlessMarriage, GodPower.Divorce };
        /// <summary>Fix pack 6: building id whose demolition the menu asks to confirm (-1 = none); _confirmNext is handed to Open.</summary>
        int _confirmDemolishId = -1, _confirmNext = -1;

        public bool IsOpen => _open;

        public void Init(InteractionController interaction, SettlementManager settlements, GodPowers god)
        {
            Instance = this;
            _interaction = interaction;
            _settlements = settlements;
            _god = god;
            _interaction.ContextMenuRequested += Open;
            _settlements.VillagerRemoved += v =>
            {
                if (_open && _req.Villager != null && _req.Villager.Data == v) Close();
            };
            UiToolkitRoot.Ensure(gameObject);
        }

        void OnEnable() => UiBlocker.Register(this);

        void OnDisable()
        {
            UiBlocker.Unregister(this);
            Hide();   // like the old OnGUI: a disabled component draws nothing
        }

        void OnDestroy()
        {
            if (_interaction != null) _interaction.ContextMenuRequested -= Open;
            if (Instance == this) Instance = null;
            if (_win != null) _win.RemoveFromHierarchy();
            if (_tip != null) _tip.RemoveFromHierarchy();
        }

        public bool ContainsPointer(Vector2 p) => _open && PointOnMenu(p);

        void Open(ContextRequest request)
        {
            _confirmDemolishId = _confirmNext;   // Fix pack 6: -1 for every new right click
            _confirmNext = -1;
            _req = request;
            _open = true;
            _openedFrame = Time.frameCount;
            _guiPos = UiScale.ScreenToGui(request.ScreenPosition);
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
            if (_win == null) Build();
            ClearViews();   // fresh rows: no hover state left over from the previous menu
            _placedX = _placedY = float.NaN;
            Refresh();
            if (_win != null) _win.BringToFront();
            if (_tip != null) _tip.BringToFront();
        }

        public void Close()
        {
            _open = false;
            Hide();
        }

        void Update()
        {
            if (_pending != null)
            {
                var run = _pending;
                _pending = null;
                run();
            }
            if (_win == null) Build();
            if (_open && Time.frameCount != _openedFrame)
            {
                if (_interaction == null || _interaction.Mode != InteractionMode.Normal) { Close(); return; }
                if (InputService.Pressed(GameAction.Cancel) && !TextFieldFocused()) { Close(); return; }
                if (InputService.LeftPressed || InputService.RightPressed)
                {
                    Vector2 p = UiScale.ScreenToGui(InputService.PointerPosition);
                    if (!PointOnMenu(p)) { Close(); return; }
                }
            }
            Refresh();
        }

        // ---------------------------------------------------------------- UI Toolkit (stage 26)

        void Build()
        {
            var ui = UiToolkitRoot.Instance;
            if (ui == null || ui.Root == null) return;
            _win = new VisualElement();
            var s = _win.style;
            s.position = Position.Absolute;
            s.left = 0f;
            s.top = 0f;
            s.width = Width;
            s.flexDirection = FlexDirection.Column;
            s.flexShrink = 0f;
            s.backgroundColor = UiToolkitRoot.PanelBg;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = UiToolkitRoot.PanelBorder;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1f;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 6f;
            // border-box sizing: 1 px border + 7 px padding = the old 8 px margin, rows stay Width - 16 wide
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = Pad - 1f;
            s.display = DisplayStyle.None;
            _win.RegisterCallback<GeometryChangedEvent>(_ => { if (_shown) Place(); });

            _tip = UiToolkitRoot.Label("", 13, TipText);
            var t = _tip.style;
            t.position = Position.Absolute;
            t.left = 0f;
            t.top = 0f;
            t.width = TipWidth;
            t.marginLeft = t.marginRight = t.marginTop = t.marginBottom = 0f;
            t.paddingLeft = t.paddingRight = 10f;
            t.paddingTop = t.paddingBottom = 7f;
            t.backgroundColor = TipBg;
            t.borderTopLeftRadius = t.borderTopRightRadius = t.borderBottomLeftRadius = t.borderBottomRightRadius = 4f;
            t.whiteSpace = WhiteSpace.Normal;
            t.flexShrink = 0f;
            t.display = DisplayStyle.None;
            _tip.pickingMode = PickingMode.Ignore;

            ui.Add(_win);
            ui.Add(_tip);
        }

        /// <summary>Rebuilds the rows from the game state (every frame, like the old OnGUI) and shows them.</summary>
        void Refresh()
        {
            bool show = _open && _interaction != null && _win != null && !VillageLife.UI.MainMenuPanel.IsBlocking;   // Stage 13: nothing but the main menu
            if (!show) { Hide(); return; }

            _rows.Clear();
            bool ok;
            switch (_req.Kind)
            {
                case ContextTargetKind.Villager: ok = BuildVillagerRows(); break;
                case ContextTargetKind.Building: ok = BuildBuildingRows(); break;
                default: ok = BuildGroundRows(); break;
            }
            if (!ok) { Close(); return; }
            Add("Закрити", true, () => { });

            SyncViews();
            if (!_shown)
            {
                _win.style.display = DisplayStyle.Flex;
                _shown = true;
            }
            Place();
            UpdateTip();
        }

        void Hide()
        {
            if (_win != null && _shown) _win.style.display = DisplayStyle.None;
            _shown = false;
            HideTip();
            _hover = -1;
        }

        void ClearViews()
        {
            if (_win != null) _win.Clear();
            _views.Clear();
            _hover = -1;
        }

        void SyncViews()
        {
            bool rebuild = _views.Count != _rows.Count;
            if (!rebuild)
            {
                for (int i = 0; i < _rows.Count; i++)
                {
                    var r = _rows[i];
                    var v = _views[i];
                    bool info = !r.Header && r.Click == null;
                    bool icon = !r.Header && !info && !string.IsNullOrEmpty(r.Icon);
                    if (v.Header != r.Header || v.Info != info || v.HasIcon != icon) { rebuild = true; break; }
                }
            }
            if (rebuild)
            {
                ClearViews();
                for (int i = 0; i < _rows.Count; i++)
                {
                    var v = MakeView(i, _rows[i]);
                    _views.Add(v);
                    _win.Add(v.Root);
                }
            }
            for (int i = 0; i < _rows.Count; i++) UpdateView(_views[i], _rows[i]);
        }

        RowView MakeView(int index, Row r)
        {
            var v = new RowView { Header = r.Header, Info = !r.Header && r.Click == null };
            v.HasIcon = !v.Header && !v.Info && !string.IsNullOrEmpty(r.Icon);
            if (v.Header)
            {
                var l = UiToolkitRoot.Label("", 15, HeaderColor, true);
                l.style.width = Width - 16f;
                l.style.height = HeaderHeight;
                l.style.marginLeft = l.style.marginRight = l.style.marginTop = 0f;
                l.style.marginBottom = 2f;
                l.style.flexShrink = 0f;
                l.style.whiteSpace = WhiteSpace.NoWrap;
                l.style.overflow = Overflow.Hidden;
                l.style.unityTextAlign = TextAnchor.MiddleLeft;
                v.Root = l;
                v.Text = l;
                return v;
            }
            if (v.Info)
            {
                var l = UiToolkitRoot.Label("", 13, InfoColor);
                l.style.width = Width - 16f;
                l.style.minHeight = 18f;
                l.style.marginLeft = l.style.marginRight = l.style.marginTop = 0f;
                l.style.marginBottom = 2f;
                l.style.paddingTop = 1f;
                l.style.flexShrink = 0f;
                l.style.whiteSpace = WhiteSpace.Normal;
                v.Root = l;
                v.Text = l;
                return v;
            }

            var row = new VisualElement();
            var s = row.style;
            s.flexDirection = FlexDirection.Row;
            s.alignItems = Align.Center;
            s.width = Width - 16f;
            s.height = RowHeight - 2f;
            s.marginBottom = 2f;
            s.flexShrink = 0f;
            s.paddingLeft = v.HasIcon ? 5f : 10f;
            s.paddingRight = 6f;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3f;
            s.backgroundColor = RowBg;
            if (v.HasIcon)
            {
                v.Icon = UiToolkitRoot.Icon(r.Icon, RowHeight - 6f);
                v.Icon.style.marginRight = 6f;
                v.Icon.style.flexShrink = 0f;
                v.ShownIcon = r.Icon;
                row.Add(v.Icon);
            }
            v.Text = UiToolkitRoot.Label("", 13, RowText);
            v.Text.style.marginLeft = v.Text.style.marginRight = 0f;
            v.Text.style.whiteSpace = WhiteSpace.NoWrap;
            v.Text.style.overflow = Overflow.Hidden;
            v.Text.style.unityTextAlign = TextAnchor.MiddleLeft;
            v.Text.style.flexGrow = 1f;
            v.Text.style.flexShrink = 1f;
            v.Text.pickingMode = PickingMode.Ignore;
            row.Add(v.Text);
            v.LockIcon = UiToolkitRoot.Icon("lock", 11f);   // Icons.DrawLock: min(20, h * 0.45) in the top right corner
            v.LockIcon.style.position = Position.Absolute;
            v.LockIcon.style.right = 2f;
            v.LockIcon.style.top = 2f;
            v.LockIcon.style.display = DisplayStyle.None;
            row.Add(v.LockIcon);

            int idx = index;
            row.AddManipulator(new Clickable(() => OnRowClicked(idx)));
            row.RegisterCallback<MouseEnterEvent>(_ =>
            {
                _hover = idx;
                v.Hover = true;
                Paint(v);
            });
            row.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                if (_hover == idx) _hover = -1;
                v.Hover = false;
                Paint(v);
            });
            v.Root = row;
            return v;
        }

        static void UpdateView(RowView v, Row r)
        {
            string label = r.Label ?? "";
            if (label != v.ShownLabel)
            {
                v.ShownLabel = label;
                v.Text.text = label;
            }
            if (v.Header || v.Info) return;
            if (v.HasIcon && r.Icon != v.ShownIcon)
            {
                v.ShownIcon = r.Icon;
                v.Icon.image = Icons.Get(r.Icon);
            }
            bool open = r.Enabled && r.Lock == null;
            if (!v.Painted || open != v.ShownOpen)
            {
                v.ShownOpen = open;
                v.Painted = true;
                Paint(v);
            }
            bool locked = r.Lock != null;
            if (locked != v.ShownLocked)
            {
                v.ShownLocked = locked;
                v.LockIcon.style.display = locked ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        static void Paint(RowView v)
        {
            if (v.Header || v.Info) return;
            bool hot = v.Hover && v.ShownOpen;
            v.Root.style.backgroundColor = v.ShownOpen ? (hot ? RowHover : RowBg) : RowBgOff;
            v.Text.style.color = v.ShownOpen ? (hot ? Color.white : RowText) : RowTextOff;
            if (v.Icon != null) v.Icon.tintColor = v.ShownOpen ? Color.white : IconOff;
        }

        void OnRowClicked(int index)
        {
            if (!_open || !_shown || index < 0 || index >= _rows.Count) return;
            var row = _rows[index];
            if (row.Header || row.Click == null || !row.Enabled || row.Lock != null) return;
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
            _pending = row.Click;
            _open = false;
            Hide();
        }

        /// <summary>At the cursor (+6 px), kept inside the screen and below the top bar (y >= 50), like before.</summary>
        void Place()
        {
            if (_win == null) return;
            float h = _win.layout.height;
            if (float.IsNaN(h) || h <= 1f) h = EstimateHeight();
            Vector2 size = PanelSize();
            Vector2 p = GuiToPanel(_guiPos);
            float x = Mathf.Round(Mathf.Clamp(p.x + 6f, 4f, Mathf.Max(4f, size.x - Width - 4f)));
            float y = Mathf.Round(Mathf.Clamp(p.y + 6f, 50f, Mathf.Max(50f, size.y - h - 4f)));
            if (float.IsNaN(_placedX) || Mathf.Abs(x - _placedX) > 0.5f) { _placedX = x; _win.style.left = x; }
            if (float.IsNaN(_placedY) || Mathf.Abs(y - _placedY) > 0.5f) { _placedY = y; _win.style.top = y; }
        }

        float EstimateHeight()
        {
            float h = Pad * 2f;
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                h += r.Header ? HeaderHeight + 2f : r.Click == null ? 20f : RowHeight;
            }
            return h;
        }

        /// <summary>Stage 17 hint of a locked row (why it is locked), next to the mouse like UiTooltip.</summary>
        void UpdateTip()
        {
            if (_tip == null) return;
            string text = _hover >= 0 && _hover < _rows.Count ? _rows[_hover].Lock : null;
            if (string.IsNullOrEmpty(text)) { HideTip(); return; }
            if (text != _tipShown)
            {
                _tipShown = text;
                _tip.text = text;
            }
            if (!_tipVisible)
            {
                _tipVisible = true;
                _tip.style.display = DisplayStyle.Flex;
                _tip.BringToFront();
            }
            Vector2 m = GuiToPanel(UiScale.ScreenToGui(InputService.PointerPosition));
            Vector2 size = PanelSize();
            float h = _tip.layout.height;
            if (float.IsNaN(h) || h <= 1f) h = 40f;
            float x = Mathf.Round(Mathf.Clamp(m.x + 16f, 4f, Mathf.Max(4f, size.x - TipWidth - 4f)));
            float y = m.y + 20f;
            if (y + h > size.y - 4f) y = m.y - h - 10f;
            y = Mathf.Round(y);
            if (float.IsNaN(_tipX) || Mathf.Abs(x - _tipX) > 0.5f) { _tipX = x; _tip.style.left = x; }
            if (float.IsNaN(_tipY) || Mathf.Abs(y - _tipY) > 0.5f) { _tipY = y; _tip.style.top = y; }
        }

        void HideTip()
        {
            if (_tip != null && _tipVisible) _tip.style.display = DisplayStyle.None;
            _tipVisible = false;
        }

        /// <summary>True when a GUI-space point (top-left origin, divided by UiScale) lies on the shown menu.</summary>
        bool PointOnMenu(Vector2 gui)
        {
            if (_win == null || !_shown || _win.panel == null) return false;
            Rect r = _win.worldBound;
            if (float.IsNaN(r.width) || float.IsNaN(r.height) || r.width <= 1f || r.height <= 1f)
            {
                if (float.IsNaN(_placedX) || float.IsNaN(_placedY)) return false;
                r = new Rect(_placedX, _placedY, Width, EstimateHeight());   // not laid out yet
            }
            return r.Contains(GuiToPanel(gui));
        }

        /// <summary>GUI space -> panel space (the same conversion as UiToolkitRoot.ContainsPointer).</summary>
        static Vector2 GuiToPanel(Vector2 gui)
        {
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            if (root == null || root.panel == null) return gui;
            return RuntimePanelUtils.ScreenToPanel(root.panel, gui * UiScale.Factor);
        }

        static Vector2 PanelSize()
        {
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            if (root != null && root.panel != null && root.panel.visualTree != null)
            {
                Rect r = root.panel.visualTree.layout;
                if (!float.IsNaN(r.width) && !float.IsNaN(r.height) && r.width > 1f && r.height > 1f) return new Vector2(r.width, r.height);
            }
            return new Vector2(UiScale.VirtualWidth, UiScale.VirtualHeight);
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

        // ---------------------------------------------------------------- rows

        void Header(string text) => _rows.Add(new Row { Label = text, Header = true });
        void Info(string text) => _rows.Add(new Row { Label = text });
        void Add(string label, bool enabled, Action click) => _rows.Add(new Row { Label = label, Enabled = enabled, Click = click });
        void Add(string label, bool enabled, Action click, string icon, string locked = null) =>
            _rows.Add(new Row { Label = label, Enabled = enabled, Click = click ?? (() => { }), Icon = icon, Lock = locked });

        // ---------------------------------------------------------------- villager

        bool BuildVillagerRows()
        {
            var view = _req.Villager;
            if (view == null || view.Data == null || !view.Data.Alive) return false;
            var v = view.Data;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            var rt = _settlements.GetRuntime(v.SettlementId);
            if (rt == null) return false;

            Header(v.FirstName + " · " + ActionInfo.GetName(v.Action));
            if (_settlements.IsObeying(v)) Info("Виконує ваш наказ");
            var home = rt.Data;
            Cmd(v, v.HomeBuildingId >= 0 ? "Іди додому / спати" : "Іди спати (до вогнища)", ActionType.Sleep);
            Cmd(v, "Поїж", ActionType.Eat);
            Cmd(v, "Відпочинь", ActionType.Rest);
            var friend = _settlements.FindFriendFor(v);
            if (friend != null)
            {
                int fid = friend.Id;
                Add("Поговори з " + friend.FirstName + (friend.Id == v.SpouseId ? " (пара)" : SocialUtil.ValueOf(v, fid) >= 60f ? " (друг)" : ""),
                    true, () => Do(v, ActionType.Socialize, fid), "socialize");
            }
            else Add("Поговори з ... (нікого поруч)", false, null, "socialize");
            Cmd(v, rt.Data.IsFestival ? "Святкуй з усіма" : "Святкуй", ActionType.Celebrate);

            if (stage == LifeStage.Child) Cmd(v, "Грайся", ActionType.Play);
            else
            {
                AddWork(v, "Працюй: збирати ягоди", ResourceType.Berries);
                AddWork(v, "Працюй: рибалити", ResourceType.Fish);
                AddWork(v, "Працюй: рубати дерева", ResourceType.Wood);
            AddWork(v, "Працюй: добувати камінь", ResourceType.Stone);   // Stage 14
                bool site = false;
                foreach (var b in rt.Data.Buildings) if (b.UnderConstruction) { site = true; break; }
                Add("Працюй: будувати" + (site ? "" : " (немає будов)"), site, () => Do(v, ActionType.Build, -1), "build");
                // Stage 17: animal work; locked until the technology is known (the reason shows on hover)
                if (stage >= LifeStage.Teen)
                {
                    Add("Приручи дику тварину", true, () => Do(v, ActionType.Tame, -1), "tame", PowerLocks.Reason(ActionType.Tame, home));
                    Add("Полюй на дичину", true, () => Do(v, ActionType.Hunt, -1), "hunt", PowerLocks.Reason(ActionType.Hunt, home));
                    Add("Паси худобу", true, () => Do(v, ActionType.Herd, -1), "herd", PowerLocks.Reason(ActionType.Herd, home));
                }
                Cmd(v, "Досліджуй околиці", ActionType.Explore);
                Cmd(v, "Навчайся біля вогнища", ActionType.Study);
                var sick = stage >= LifeStage.Adult && !v.Sick ? _settlements.FindSickFor(v) : null;
                if (sick != null)
                {
                    int sid = sick.Id;
                    Add("Лікуй хворого: " + sick.FirstName, true, () => Do(v, ActionType.Heal, sid), "heal");
                }
            }
            Add("Слідувати камерою", true, () => _interaction.Follow(view), "follow");
            var possession = Possession.PossessionController.Instance;
            if (possession != null)
                Add("Вселитися (" + InputService.KeyName(GameAction.Possess) + ")", !v.Carried && !v.Possessed, () =>
                {
                    if (v.Alive && Possession.PossessionController.Instance != null) Possession.PossessionController.Instance.Enter(v);
                }, "possess");
            // Stage 24: where this person (with the family) lives
            Add("Переселити куди… (клік на землі)", !sp.IsInfant(v.AgeYears), () => _interaction.BeginRelocate(v, false), "migrate");
            Add("Заснувати нове поселення… (клік на землі чи мілкій воді)", stage >= LifeStage.Adult, () => _interaction.BeginRelocate(v, true), "home");
            Add("Омолодити (−" + Mathf.RoundToInt(SettlementManager.RejuvenateYears) + " р.)", stage >= LifeStage.Adult, () =>
            {
                if (!_settlements.GodRejuvenate(v, out string msg) && msg != null) Notifications.Post(msg);
            }, "heal");

            Header("Благословення бога");
            foreach (var vp in Blessings)
            {
                if (vp == VillagerPower.Grow && stage >= LifeStage.Adult) continue;
                if (vp == VillagerPower.Matchmake && (stage < LifeStage.Adult || v.IsMarried)) continue;
                if (vp == VillagerPower.Heal && !v.Sick && v.Health > 95f) continue;
                float cost = GodPowers.VillagerCost(vp);
                var power = vp;
                Add(GodPowers.VillagerPowerName(vp) + " (" + cost.ToString("0") + " віри)", _god.Faith >= cost, () =>
                {
                    _god.ApplyToVillager(power, v, out string msg);
                    if (msg != null) Notifications.Post(msg);
                }, PowerLocks.IconOf(vp));
            }
            // Fix pack 6: love and marriage by the god's will (the same powers as in the «Життя» tab)
            if (stage >= LifeStage.Adult && !v.IsCaptive)
            {
                if (!v.IsMarried)
                {
                    float pc = GodPowerInfo.Cost(GodPower.Matchmaker);
                    Add(GodPowerInfo.Name(GodPower.Matchmaker) + "… (" + pc.ToString("0") + " віри, клік біля другої людини)", _god.Faith >= pc, () =>
                    {
                        if (!v.Alive || !SettlementManager.CanBePaired(v)) return;
                        if (!(_interaction.Mode == InteractionMode.GodPower && _interaction.ActivePower == GodPower.Matchmaker)) _interaction.TogglePower(GodPower.Matchmaker);
                        _god.BeginPairing(v);
                        Notifications.Post("Клацніть біля того, з ким бог зведе " + v.FirstName + " (ПКМ або Esc — скасувати)");
                    }, PowerLocks.IconOf(GodPower.Matchmaker));
                }
                else
                {
                    foreach (var mp in MarriagePowers)
                    {
                        var marriagePower = mp;
                        float mc = GodPowerInfo.Cost(mp);
                        Add(GodPowerInfo.Name(mp) + " (" + mc.ToString("0") + " віри)", _god.Faith >= mc, () =>
                        {
                            _god.ApplyToPerson(marriagePower, v, out string msg);
                            if (msg != null) Notifications.Post(msg);
                        }, PowerLocks.IconOf(mp));
                    }
                }
            }
            return true;
        }

        void Cmd(VillagerData v, string label, ActionType a) => Add(label, true, () => Do(v, a, -1), a == ActionType.Sleep && v.HomeBuildingId >= 0 ? "home" : PowerLocks.IconOf(a));

        void AddWork(VillagerData v, string label, ResourceType res) => Add(label, true, () =>
        {
            _settlements.CommandWork(v, res, out string msg);
            if (msg != null) Notifications.Post(msg);
        }, PowerLocks.IconOf(res), PowerLocks.Reason(res, _settlements.GetSettlement(v.SettlementId)));

        void Do(VillagerData v, ActionType a, int target)
        {
            if (v == null || !v.Alive) return;
            _settlements.Command(v, a, out string msg, target);
            if (msg != null) Notifications.Post(msg);
        }

        // ---------------------------------------------------------------- building

        bool BuildBuildingRows()
        {
            var view = _req.Building;
            if (view == null || view.Data == null) return false;
            var b = view.Data;
            var rt = _settlements.GetRuntime(b.SettlementId);
            float demolishCost = GodPowerInfo.Cost(GodPower.Demolish);   // Fix pack 6
            if (_confirmDemolishId == b.Id)
            {
                // Fix pack 6: the destructive action asks first (the row below re-opened the menu in this state)
                Header((b.UnderConstruction ? "Розібрати будову «" : "Знести «") + b.Name + "» назавжди?");
                if (b.Residents.Count > 0) Info("Мешканці (" + b.Residents.Count + ") лишаться без даху");
                Add("Так, знести (" + demolishCost.ToString("0") + " віри)", _god.Faith >= demolishCost, () =>
                {
                    _god.DemolishBuilding(b, out string msg);
                    if (msg != null) Notifications.Post(msg);
                }, PowerLocks.IconOf(GodPower.Demolish));
                Add("Ні, залишити", true, () => { });
                return true;
            }
            Header(b.Name + (b.UnderConstruction ? " · " + Mathf.RoundToInt(b.Progress01 * 100f) + "%" : ""));
            Add("Відкрити панель будівлі", true, () =>
            {
                _interaction.Select(null);
                _interaction.SelectBuilding(view);
            });
            if (b.UnderConstruction)
            {
                Add("Прискорити будову (10 віри)", _god.Faith >= 10f, () =>
                {
                    if (!_god.TrySpend(10f)) return;
                    b.WoodDelivered = b.WoodRequired;
                    b.WorkDone = Mathf.Max(b.WorkDone, b.WorkRequired * 0.85f);
                    Notifications.Post(b.Name + ": божа допомога, будова майже завершена");
                });
                bool high = b.OrderedByGod;
                Add(high ? "Пріоритет: високий (зняти)" : "Зробити пріоритетною", true, () => b.OrderedByGod = !high);
                bool wood = b.WoodNeeded <= 0.01f || (rt != null && rt.Stock.Wood >= 1f);
                Add("Усі на будову!" + (wood ? "" : " (немає деревини)"), wood, () =>
                {
                    int n = _settlements.SendIdleToBuild(b);
                    Notifications.Post(n > 0 ? b.Name + ": на будову пішли " + n + " " + PeopleWord(n) : b.Name + ": немає вільних людей для будови");
                });
                var sel = _interaction.Selected;
                if (sel != null && sel.Data != null && sel.Data.Alive && sel.Data.SettlementId == b.SettlementId)
                {
                    var sv = sel.Data;
                    Add(sv.FirstName + ": будуй тут", true, () => Do(sv, ActionType.Build, b.Id));
                }
            }
            else if (b.Type == BuildingType.Hut && _settlements.GetRuntime(b.SettlementId) is SettlementRuntime crt && b.Level < BuildingCatalog.MaxLevel(b.Type, crt.Data))
            {
                int nextLv = b.Level + 1;
                string nextName = BuildingCatalog.Name(b.Type, nextLv);
                string req = BuildingCatalog.EraMaterialSummary46(b.Type, nextLv);
                bool hasMats = SettlementManager.HasEraMaterials46(crt.Data, nextLv);
                float price = b.Level >= 2 ? 12f : 8f;
                Add("Перебудувати на «" + nextName + "» (" + price.ToString("0") + " віри" + (string.IsNullOrEmpty(req) ? "" : " · " + req) + ")", _god.Faith >= price && hasMats, () =>
                {
                    if (!SettlementManager.HasEraMaterials46(crt.Data, nextLv) || !_god.TrySpend(price)) return;
                    if (_settlements.StartUpgrade(crt, b))
                    {
                        SettlementManager.TryConsumeEraMaterials46(crt.Data, nextLv);
                        b.OrderedByGod = true;
                        Notifications.Post(b.Name + ": за божою волею почалася перебудова" + (string.IsNullOrEmpty(req) ? "" : " (витрачено: " + req + ")"));
                    }
                });
            }
            // Stage 18: what the field grows (locked crops say which technology they need), the storehouse window
            if (b.Type == BuildingType.Farm && b.Usable && rt != null)
            {
                Header("Що сіяти" + (b.Crop >= 0 ? " · зараз: " + CropInfo.Name((CropKind)b.Crop).ToLowerInvariant() : ""));
                for (int i = 0; i < CropInfo.Count; i++)
                {
                    var crop = (CropKind)i;
                    string locked = _settlements.KnowsCrop(rt.Data, crop) ? null : "Заблоковано: " + SettlementManager.CropLockReason(crop);
                    bool current = b.Crop == i;
                    Add(CropInfo.FieldName(crop) + (current ? " √" : "") + (CropInfo.CanSow(crop, GameRoot.Instance != null ? GameRoot.Instance.Clock.State.Season : Season.Summer) ? "" : " (сіють навесні)"),
                        !current, () =>
                        {
                            _settlements.SetCrop(b, crop, out string msg);
                            if (msg != null) Notifications.Post(msg);
                        }, CropInfo.Icon(crop), locked);
                }
            }
            if (b.Type == BuildingType.Storehouse && b.Usable)
                Add("Відкрити склад продуктів", true, () => { _interaction.Select(null); _interaction.SelectBuilding(view); }, "store");
            if (b.Residents.Count > 0)
            {
                string names = "";
                foreach (int id in b.Residents)
                {
                    var r = _settlements.GetVillager(id);
                    if (r != null) names += (names.Length > 0 ? ", " : "") + r.FirstName;
                }
                if (names.Length > 0) Info("Живуть: " + names);
            }
            // Fix pack 6: the god removes it (asks first: the menu re-opens with the confirmation)
            int demolishId = b.Id;
            if (b.Type == BuildingType.Watchtower && !b.UnderConstruction && b.Level < 2 && rt != null)
            {
                bool hasMasonry = VillageLife.Technologies.TechTree.Has(rt.Data, VillageLife.Technologies.TechId.Masonry)
                               || VillageLife.Technologies.TechTree.Has(rt.Data, VillageLife.Technologies.TechId.Fortification);
                bool canAfford = hasMasonry && (_god.Faith >= 8f || rt.Stock.Stone >= 12f);
                string upgLabel = !hasMasonry
                    ? "Покращити до Кам'яної вежі (потрібна «Кам'яна кладка»)"
                    : (rt.Stock.Stone >= 12f ? "Покращити до Кам'яної вежі (12 каменю)" : "Покращити до Кам'яної вежі (8 віри)");
                Add(upgLabel, canAfford, () =>
                {
                    if (rt.Stock.Stone >= 12f) rt.Stock.Stone -= 12f;
                    else if (!_god.TrySpend(8f)) return;
                    b.Level = 2;
                    b.TargetLevel = 2;
                    Notifications.Post("«" + rt.Data.Name + "»: Вартову вежу покращено до Кам'яної вежі!", b.Position);
                }, "tower");
            }
            float moveCost = GodPowerInfo.Cost(GodPower.MoveBuilding);
            Add("Перемістити будівлю (" + moveCost.ToString("0") + " віри)", _god.Faith >= moveCost, () =>
            {
                _god.BeginMoveBuilding81(b);
                if (_interaction != null && !(_interaction.Mode == InteractionMode.GodPower && _interaction.ActivePower == GodPower.MoveBuilding))
                    _interaction.TogglePower(GodPower.MoveBuilding);
                Notifications.Post("Обрано «" + b.Name + "» — клацніть на нове місце для перенесення (5 віри, ПКМ/Esc — скасувати).");
            }, PowerLocks.IconOf(GodPower.MoveBuilding));
            Add((b.UnderConstruction ? "Розібрати будову" : "Знести будівлю") + "… (" + demolishCost.ToString("0") + " віри)", _god.Faith >= demolishCost, () =>
            {
                _confirmNext = demolishId;
                Open(_req);
            }, PowerLocks.IconOf(GodPower.Demolish));
            return true;
        }

        static string PeopleWord(int n)
        {
            int m10 = n % 10, m100 = n % 100;
            if (m10 == 1 && m100 != 11) return "людина";
            if (m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14)) return "людини";
            return "людей";
        }

        // ---------------------------------------------------------------- ground

        bool BuildGroundRows()
        {
            Vector3 dir = _req.Direction;
            if (dir.sqrMagnitude < 0.5f) return false;
            Header("Сила бога тут");
            var near = _settlements.NearestSettlement(dir, 120f);
            if (near != null)
            {
                var t = PrayerInfo.Of(near);
                Info("Поруч: «" + near.Name + "»" + (t != PrayerType.None ? " · молиться " + PrayerInfo.Title(t) : ""));
            }
            foreach (var p in GroundPowers)
            {
                var power = p;
                Add(GodPowerInfo.Name(p) + " (" + GodPowerInfo.Cost(p).ToString("0") + " віри)", _god.CanAfford(p), () =>
                {
                    _god.Apply(power, dir, _interaction.SelectedSpecies, out string msg);
                    if (msg != null) Notifications.Post(msg);
                }, PowerLocks.IconOf(p), PowerLocks.Reason(p, near));
            }
            return true;
        }
    }
}
