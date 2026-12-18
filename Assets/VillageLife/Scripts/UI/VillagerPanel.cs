using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Interaction;
using VillageLife.Jobs;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>Side panel for the selected villager: identity, family, needs, current action, profession,
    /// skills, personality and commands.
    /// Stage 26 (UI Toolkit): the card is built once and its values refresh twice a second; tabs «Стан», «Родина»,
    /// «Праця», «Характер», «Доля» split the long list; orders, the god's help and the bottom buttons stay below.
    /// Hover over a locked profession or an unaffordable power to see why. While the name field has the keyboard
    /// the game's hotkeys are suspended (Esc leaves the field, Enter renames).
    /// Fix pack (UI): the god's deeds of «Доля» sit in two equal columns (they wrapped into ragged rows of different
    /// widths), orders and the bottom buttons fill their lines, the lock icon no longer covers a profession's name, and
    /// the list keeps a minimum height (the drag hint is dropped on short screens instead).
    /// Fix pack 4: two readable name fields (first name and family name) instead of one squeezed field.</summary>
    public sealed class VillagerPanel : MonoBehaviour
    {
        const float WinWidth = 370f;
        const float InnerWidth = WinWidth - 30f;      // window padding 14 + 14, border 1 + 1
        const float ScrollWidth = InnerWidth - 18f;   // room for the scrollbar
        const float RefreshEvery = 0.5f;
        const int HistoryRows = 12;

        static readonly Color TitleColor = new Color(1f, 0.92f, 0.75f);
        static readonly Color HeaderColor = new Color(0.95f, 0.85f, 0.6f);
        static readonly Color LabelColor = new Color(0.92f, 0.94f, 0.96f);
        static readonly Color SmallColor = new Color(0.70f, 0.75f, 0.80f);
        static readonly Color WarnColor = new Color(1f, 0.55f, 0.45f);
        static readonly Color PowerTextColor = new Color(1f, 0.93f, 0.8f);
        static readonly Color BarBack = new Color(0f, 0f, 0f, 0.45f);
        static readonly Color DimIcon = new Color(0.55f, 0.55f, 0.6f, 0.55f);
        static readonly string[] TabNames = { "Стан", "Родина", "Праця", "Характер", "Доля" };

        InteractionController _interaction;
        SettlementManager _settlements;
        PlanetCamera _camera;
        SimulationClock _clock;
        bool _visible;
        int _nameFor = -1;
        int _tab;
        bool _dirty = true;
        float _refresh;
        float _lastHeight = -1f;
        bool _suspendedByMe;

        static readonly string[] StageNames = { "Дитинство", "Підлітковий вік", "Дорослість", "Старість" };
        static readonly Color[] NeedColors =
        {
            new Color(0.95f, 0.65f, 0.3f), new Color(0.35f, 0.65f, 1f), new Color(0.6f, 0.55f, 0.95f),
            new Color(0.9f, 0.9f, 0.4f), new Color(1f, 0.55f, 0.75f), new Color(0.45f, 0.85f, 0.6f)
        };

        delegate bool FateAction(VillagerData v, out string message);

        sealed class BarRef { public Label Text; public VisualElement Fill; }
        sealed class ProfRef { public Profession Prof; public Button Button; public Image Icon; public Image Lock; public int On = -1; }
        sealed class PowerRef { public VillagerPower Power; public Button Button; public Image Icon; }

        // ---- elements
        VisualElement _win;
        Image _portrait;
        Label _name, _sub, _place;
        TextField _nameField;
        TextField _familyField;            // Fix pack 4: the family name can be changed too
        string _shownFirst = "", _shownFamily = "";   // Fix pack 4: the names last put into the two fields
        Button _renameBtn;
        TabBar _tabs;
        ScrollView _scroll;
        VisualElement[] _pages;
        Label _tip;
        Label _dragHint;   // Fix pack (UI): hidden when the card is short
        // «Стан»
        Label _now, _task, _sick, _inspired, _captive;   // _captive: prisoner of war
        Label _injuries61, _prosthetics61;   // Stage 61: injuries & prosthetics
        Label _motherhood;   // Fix pack 6: pregnancy (how far, the father), nursing, rest after a birth
        VisualElement _captiveRow;
        BarRef _health, _happy;
        BarRef[] _needs;
        // «Родина»
        Label _spouse, _parents, _kids, _pregnant, _homeLine, _infant, _yearsGiven, _lover, _ex, _leaderLine, _clan, _defector, _misdeeds, _enemies;
        // «Праця»
        Label _childWork, _profHint;
        VisualElement _profGrid;
        readonly List<ProfRef> _profs = new List<ProfRef>();
        BarRef[] _skills;
        // «Характер»
        BarRef[] _traits;
        Label _traitTags, _friends;
        // «Доля»
        Label _verdict, _deeds, _noHistory, _pardonText, _karmaText;
        Label _pastLivesHeader, _noPastLives;
        Button _leaderBtn;
        Label[] _history;
        Label[] _pastLives;
        const int PastLifeRows = 10;
        // orders and powers
        Label _cmdHeader;
        Button _playBtn;
        readonly List<Button> _adultBtns = new List<Button>();
        readonly List<PowerRef> _powers = new List<PowerRef>();

        public void Init(InteractionController interaction, SettlementManager settlements, PlanetCamera camera)
        {
            _interaction = interaction;
            _settlements = settlements;
            _camera = camera;
            _clock = GameRoot.Instance != null ? GameRoot.Instance.Clock : null;
            UiToolkitRoot.Ensure(gameObject);
        }

        /// <summary>True when the pointer (GUI space) is over the card. World clicks under it are already blocked by
        /// UiToolkitRoot; kept for callers that ask the card directly.</summary>
        public bool ContainsPointer(Vector2 p)
        {
            if (!_visible || _win == null || _win.panel == null) return false;
            return _win.worldBound.Contains(RuntimePanelUtils.ScreenToPanel(_win.panel, p * UiScale.Factor));
        }

        void OnDisable()
        {
            _visible = false;
            if (_win != null) _win.style.display = DisplayStyle.None;
            HideTip();
            Suspend(false);
        }

        void OnDestroy()
        {
            Suspend(false);
            if (_win != null) _win.RemoveFromHierarchy();
            if (_tip != null) _tip.RemoveFromHierarchy();
        }

        VillagerData Current()
        {
            if (_interaction == null) return null;
            var sel = _interaction.Selected;
            return sel != null ? sel.Data : null;
        }

        void Update()
        {
            if (_interaction == null || _settlements == null) return;
            if (_win == null)
            {
                if (UiToolkitRoot.Instance != null && UiToolkitRoot.Instance.Root != null) Build();
                if (_win == null) return;
            }
            var v = Current();
            _visible = v != null && _interaction.Mode == InteractionMode.Normal && !MainMenuPanel.IsBlocking && !VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife && !UiPanels.IsHidden("villager");
            _win.style.display = _visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_visible)
            {
                HideTip();
                if (IsTyping()) BlurNames();
                Suspend(false);
                _dirty = true;
                return;
            }
            FitHeight();
            if (v.Id != _nameFor)
            {
                _nameFor = v.Id;
                ShowNames(v);   // Fix pack 4: first name and family name
                _scroll.scrollOffset = Vector2.zero;
                HideTip();
                _dirty = true;
            }
            // the name field keeps the game's hotkeys silent; a click outside the card leaves it
            bool typing = IsTyping();
            if (typing && (InputService.LeftPressed || InputService.RightPressed) && !PointerOverWindow())
            {
                BlurNames();
                GUIUtility.keyboardControl = 0;
                typing = false;
            }
            Suspend(typing);
            if (!typing) SyncNames(v);   // Fix pack 4: a name changed elsewhere (a wedding) shows up in untouched fields
            _refresh -= Time.unscaledDeltaTime;
            if (!_dirty && _refresh > 0f) return;
            _refresh = RefreshEvery;
            _dirty = false;
            Refresh(v);
        }

        /// <summary>The old IMGUI rect: 56 from the top, min(screen − 170, 820) tall, 10 from the right edge.</summary>
        void FitHeight()
        {
            var parent = _win.parent;
            float ph = parent != null ? parent.layout.height : float.NaN;
            if (float.IsNaN(ph) || ph < 300f) ph = 1080f;
            float h = Mathf.Min(ph - 170f, 820f);
            if (Mathf.Abs(h - _lastHeight) < 0.5f) return;
            _lastHeight = h;
            _win.style.height = h;
            if (_dragHint != null) _dragHint.style.display = h < 760f ? DisplayStyle.None : DisplayStyle.Flex;   // Fix pack (UI)
        }

        // ------------------------------------------------------------------ keyboard

        /// <summary>True while one of the name fields (or its inner text input) has the keyboard focus.</summary>
        bool IsTyping() => FieldFocused(_nameField) || FieldFocused(_familyField);   // Fix pack 4: the family name field too

        static bool FieldFocused(TextField field)
        {
            if (field == null) return false;
            if (UiToolkitRoot.Instance?.Root?.panel?.focusController?.focusedElement is TextField tf && tf == field) return true;
            var fe = FocusedElement();
            if (fe == null) return false;
            return fe == field || field.Contains(fe);
        }

        /// <summary>Fix pack 4: both name fields leave the keyboard.</summary>
        void BlurNames()
        {
            if (_nameField != null) _nameField.Blur();
            if (_familyField != null) _familyField.Blur();
        }

        static VisualElement FocusedElement()
        {
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            if (root == null || root.panel == null || root.panel.focusController == null) return null;
            return root.panel.focusController.focusedElement as VisualElement;
        }

        void Suspend(bool on)
        {
            if (on)
            {
                if (!_suspendedByMe && !InputService.Suspended) { InputService.Suspended = true; _suspendedByMe = true; }
            }
            else if (_suspendedByMe)
            {
                InputService.Suspended = false;
                _suspendedByMe = false;
            }
        }

        bool PointerOverWindow()
        {
            if (_win == null || _win.panel == null) return false;
            Vector2 screenTopLeft = UiScale.ScreenToGui(InputService.PointerPosition) * UiScale.Factor;
            return _win.worldBound.Contains(RuntimePanelUtils.ScreenToPanel(_win.panel, screenTopLeft));
        }

        void OnNameKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                DoRename();
                e.StopPropagation();
            }
            else if (e.keyCode == KeyCode.Escape)
            {
                BlurNames();
                GUIUtility.keyboardControl = 0;
                e.StopPropagation();
            }
        }

        // ------------------------------------------------------------------ building (once)

        void Build()
        {
            var ui = UiToolkitRoot.Instance;
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("", null, WinWidth);
            _win.Clear();                                   // no title row: the card starts with the portrait
            _win.style.right = 10;
            _win.style.top = 56;
            _win.style.height = 820;
            _win.style.flexDirection = FlexDirection.Column;
            _win.style.overflow = Overflow.Hidden;

            var head = UiToolkitRoot.Row();
            head.style.alignItems = Align.FlexStart;
            head.style.flexShrink = 0;
            head.style.width = InnerWidth;
            _portrait = new Image { scaleMode = ScaleMode.ScaleAndCrop };
            _portrait.style.width = 72;
            _portrait.style.height = 72;
            _portrait.style.flexShrink = 0;
            _portrait.style.marginRight = 8;
            _portrait.style.borderTopLeftRadius = _portrait.style.borderTopRightRadius = _portrait.style.borderBottomLeftRadius = _portrait.style.borderBottomRightRadius = 6;
            _portrait.pickingMode = PickingMode.Ignore;
            head.Add(_portrait);
            var names = new VisualElement();
            names.style.width = InnerWidth - 80f;
            names.style.flexShrink = 0;
            _name = Text(names, 20, TitleColor, true, InnerWidth - 80f);
            _sub = Text(names, 13, SmallColor, false, InnerWidth - 80f);
            head.Add(names);
            _win.Add(head);
            _place = Text(_win, 13, SmallColor, false, InnerWidth);
            _place.style.marginTop = 4;
            BuildRename(_win);

            _tabs = new TabBar(TabNames, _tab, tab => { _tab = tab; ShowTab(true); });
            foreach (var t in _tabs.Children()) { t.style.paddingLeft = 8; t.style.paddingRight = 8; }
            _win.Add(_tabs);

            _scroll = UiToolkitRoot.Scroll(4000f);
            _scroll.style.width = InnerWidth;
            _scroll.style.flexGrow = 1;
            _scroll.style.flexShrink = 1;
            _scroll.style.flexBasis = 0;
            _scroll.style.minHeight = 150;   // Fix pack (UI): the tab content never collapses to a sliver
            _pages = new VisualElement[TabNames.Length];
            for (int i = 0; i < _pages.Length; i++)
            {
                var page = new VisualElement();
                page.style.width = ScrollWidth;
                page.style.flexShrink = 0;
                page.style.paddingBottom = 4;
                _pages[i] = page;
                _scroll.Add(page);
            }
            BuildState(_pages[0]);
            BuildFamily(_pages[1]);
            BuildWork(_pages[2]);
            BuildCharacter(_pages[3]);
            BuildFate(_pages[4]);
            _win.Add(_scroll);
            _win.Add(UiToolkitRoot.Separator(4f));

            BuildCommands(_win);
            BuildPowers(_win);
            var bottom = WrapRow(_win, InnerWidth);
            bottom.Add(IconButton("focus", "Фокус (F)", () => { if (_interaction != null) _interaction.FocusOnSelected(); }, 13, 26f, out _));
            bottom.Add(IconButton("stop", "Зупинити", () =>
            {
                var v = Current();
                if (v != null) _settlements.Stop(v);
                _dirty = true;
            }, 13, 26f, out _));
            bottom.Add(IconButton("close", "Закрити", () => { if (_interaction != null) _interaction.Select(null); }, 13, 26f, out _));
            FillLines(bottom);   // Fix pack (UI)
            _dragHint = Text(_win, 13, SmallColor, false, InnerWidth);
            _dragHint.text = "Перетягніть людину на дерево, кущ, причал чи будову, щоб дати завдання. ПКМ по людині: накази, ПКМ по землі: відправити.";
            _dragHint.style.marginTop = 4;

            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
            _tip = MakeTip();
            ui.Add(_tip);
            ShowTab(false);
        }

        /// <summary>Name editing: the first name and the family name, each in its own field, and «Змінити» (Enter in either
        /// field does the same). Fix pack 4: was the first name only, in a 24 px field the default theme squeezed and clipped.</summary>
        void BuildRename(VisualElement parent)
        {
            var row = UiToolkitRoot.Row();
            row.style.width = InnerWidth;
            row.style.flexShrink = 0;
            row.style.marginTop = 4;
            row.style.alignItems = Align.FlexEnd;
            _nameField = NameField(row, "Ім'я", 20);
            _familyField = NameField(row, "Прізвище", 24);
            _renameBtn = UiToolkitRoot.Button("Змінити", null, DoRename);
            _renameBtn.style.width = 74;
            _renameBtn.style.flexShrink = 0;
            _renameBtn.style.height = NameFieldHeight;
            _renameBtn.style.fontSize = 13;
            _renameBtn.style.marginLeft = 6;
            _renameBtn.style.marginRight = 0;
            row.Add(_renameBtn);
            parent.Add(row);
        }

        const float NameFieldHeight = 30f;   // Fix pack 4: was 24, less than the default theme needs for 14 px text

        /// <summary>Fix pack 4: a small caption over a name field; the pair shares the row with the button.</summary>
        TextField NameField(VisualElement row, string caption, int maxLength)
        {
            var col = new VisualElement();
            col.style.flexDirection = FlexDirection.Column;
            col.style.flexGrow = 1;
            col.style.flexShrink = 1;
            col.style.flexBasis = 0;
            col.style.minWidth = 0;
            col.style.overflow = Overflow.Hidden;
            col.style.minWidth = 0;
            col.style.marginRight = 4;
            var cap = UiToolkitRoot.Label(caption, 11, SmallColor);
            cap.style.marginLeft = 1;
            cap.style.marginBottom = 1;
            col.Add(cap);
            var f = new TextField { maxLength = maxLength };
            f.style.minWidth = 0;
            f.style.flexShrink = 1;
            f.style.overflow = Overflow.Hidden;
            StyleNameField(f);
            f.RegisterValueChangedCallback(_ => UpdateRenameButton());
            f.RegisterCallback<KeyDownEvent>(OnNameKey, TrickleDown.TrickleDown);
            f.RegisterCallback<FocusInEvent>(_ => Suspend(true));
            f.RegisterCallback<FocusOutEvent>(_ => Suspend(false));
            col.Add(f);
            row.Add(col);
            return f;
        }

        /// <summary>Fix pack 4: a text field readable on the dark card. Every box of the field is styled inline: the field
        /// (no label, no theme margins), its input (dark background, amber border, no vertical padding so 15 px text fits
        /// the 30 px height) and, where the Unity version has one, the inner text element that draws the text. The caret and
        /// the selection colours come from Resources/UI/VillageLifeTheme.tss (custom properties can only be set in USS).</summary>
        static void StyleNameField(TextField f)
        {
            f.AddToClassList("vl-text-field");
            f.style.flexDirection = FlexDirection.Row;
            f.style.height = NameFieldHeight;
            f.style.minHeight = NameFieldHeight;
            f.style.flexShrink = 0;
            f.style.minWidth = 0;
            f.style.marginLeft = f.style.marginRight = f.style.marginTop = f.style.marginBottom = 0;
            f.style.paddingLeft = f.style.paddingRight = f.style.paddingTop = f.style.paddingBottom = 0;
            f.style.fontSize = 15;
            f.style.color = UiToolkitRoot.Text;
            if (f.labelElement != null) f.labelElement.style.display = DisplayStyle.None;
            var input = f.Q(className: "unity-base-text-field__input") ?? f.Q(className: "unity-text-field__input") ?? f.Q("unity-text-input");
            if (input == null) return;
            input.style.flexGrow = 1;
            input.style.flexShrink = 1;
            input.style.minWidth = 0;
            input.style.alignSelf = Align.Stretch;
            input.style.marginLeft = input.style.marginRight = input.style.marginTop = input.style.marginBottom = 0;
            input.style.paddingLeft = input.style.paddingRight = 7;
            input.style.paddingTop = input.style.paddingBottom = 0;
            input.style.fontSize = 15;
            input.style.color = UiToolkitRoot.Text;
            input.style.unityFontStyleAndWeight = FontStyle.Normal;
            input.style.backgroundColor = new Color(0.05f, 0.06f, 0.08f, 1f);
            input.style.borderTopColor = input.style.borderBottomColor = input.style.borderLeftColor = input.style.borderRightColor = UiToolkitRoot.PanelBorder;
            input.style.borderTopWidth = input.style.borderBottomWidth = input.style.borderLeftWidth = input.style.borderRightWidth = 1;
            input.style.borderTopLeftRadius = input.style.borderTopRightRadius = input.style.borderBottomLeftRadius = input.style.borderBottomRightRadius = 4;
            input.style.unityTextAlign = TextAnchor.MiddleLeft;
            input.style.whiteSpace = WhiteSpace.NoWrap;
            input.style.overflow = Overflow.Hidden;
            foreach (var te in input.Query<TextElement>().ToList())
            {
                if (te == input) continue;
                te.style.marginLeft = te.style.marginRight = te.style.marginTop = te.style.marginBottom = 0;
                te.style.paddingLeft = te.style.paddingRight = te.style.paddingTop = te.style.paddingBottom = 0;
                te.style.fontSize = 15;
                te.style.color = UiToolkitRoot.Text;
                te.style.unityFontStyleAndWeight = FontStyle.Normal;
                te.style.unityTextAlign = TextAnchor.MiddleLeft;
                te.style.whiteSpace = WhiteSpace.NoWrap;
            }
        }

        /// <summary>Fix pack 4: puts the person's first name and family name into the two fields.</summary>
        bool _shownLangEn68;
        void ShowNames(VillagerData v)
        {
            _shownLangEn68 = Loc.IsEn;
            _shownFirst = v != null ? Loc.Tr(v.FirstName ?? "") : "";
            _shownFamily = v != null ? Loc.Tr(v.FamilyName ?? "") : "";
            if (_nameField != null) _nameField.SetValueWithoutNotify(_shownFirst);
            if (_familyField != null) _familyField.SetValueWithoutNotify(_shownFamily);
            UpdateRenameButton();
        }

        /// <summary>Fix pack 4: when the names changed elsewhere (a wedding gives the wife the husband's family name) and
        /// the player has not touched the fields, they follow; a half-typed name is never overwritten.</summary>
        void SyncNames(VillagerData v)
        {
            if (v == null || _nameField == null || _familyField == null) return;
            string expFirst = Loc.Tr(v.FirstName ?? "");
            string expFam = Loc.Tr(v.FamilyName ?? "");
            if (_shownLangEn68 == Loc.IsEn && expFirst == _shownFirst && expFam == _shownFamily) return;
            if (_shownLangEn68 == Loc.IsEn && ((_nameField.value ?? "") != _shownFirst || (_familyField.value ?? "") != _shownFamily)) return;
            ShowNames(v);
        }

        void BuildState(VisualElement p)
        {
            _now = Text(p, 15, LabelColor, false, ScrollWidth);
            _captive = Text(p, 14, WarnColor, false, ScrollWidth);   // prisoner of war
            _captiveRow = WrapRow(p, ScrollWidth);
            _captiveRow.Add(FateButton("pardon", "Звільнити", (VillagerData x, out string m) => _settlements.GodFreeCaptive(x, out m), out _));
            _captiveRow.Add(FateButton("home", "Лишити вільним тут", (VillagerData x, out string m) => _settlements.GodSettleCaptive(x, out m), out _));
            _captiveRow.style.display = DisplayStyle.None;
            _task = Text(p, 13, SmallColor, false, ScrollWidth);
            _sick = Text(p, 14, WarnColor, false, ScrollWidth);
            _injuries61 = Text(p, 14, WarnColor, false, ScrollWidth);
            _prosthetics61 = Text(p, 13, HeaderColor, false, ScrollWidth);
            _inspired = Text(p, 13, SmallColor, false, ScrollWidth);
            _motherhood = Text(p, 14, HeaderColor, false, ScrollWidth);   // Fix pack 6
            _health = Bar(p, "health", 150f, new Color(0.4f, 0.85f, 0.4f), ScrollWidth);
            _happy = Bar(p, "happiness", 150f, new Color(1f, 0.8f, 0.35f), ScrollWidth);
            _needs = new BarRef[NeedInfo.Count];
            for (int i = 0; i < NeedInfo.Count; i++)
                _needs[i] = Bar(p, PowerLocks.IconOf((NeedType)i), 150f, NeedColors[i % NeedColors.Length], ScrollWidth);
        }

        void BuildFamily(VisualElement p)
        {
            Header(p, "Родина", ScrollWidth);
            var tree = UiToolkitRoot.Button("Родинне дерево", null, () => { var who = Current(); if (who != null) FamilyTreePanel.Open(who.Id); });   // Stage 28
            tree.style.alignSelf = Align.FlexStart;
            tree.style.marginBottom = 4;
            p.Add(tree);
            _spouse = Text(p, 13, SmallColor, false, ScrollWidth);
            _parents = Text(p, 13, SmallColor, false, ScrollWidth);
            _kids = Text(p, 13, SmallColor, false, ScrollWidth);
            _pregnant = Text(p, 15, HeaderColor, true, ScrollWidth);
            _homeLine = Text(p, 13, SmallColor, false, ScrollWidth);
            _infant = Text(p, 13, SmallColor, false, ScrollWidth);
            _yearsGiven = Text(p, 13, SmallColor, false, ScrollWidth);
            _lover = Text(p, 14, WarnColor, false, ScrollWidth);
            _ex = Text(p, 13, SmallColor, false, ScrollWidth);
            _leaderLine = Text(p, 15, HeaderColor, true, ScrollWidth);
            _clan = Text(p, 13, SmallColor, false, ScrollWidth);
            _defector = Text(p, 13, SmallColor, false, ScrollWidth);
            _misdeeds = Text(p, 13, SmallColor, false, ScrollWidth);
            _enemies = Text(p, 13, SmallColor, false, ScrollWidth);
        }

        void BuildWork(VisualElement p)
        {
            Header(p, "Професія", ScrollWidth);
            _childWork = Text(p, 13, SmallColor, false, ScrollWidth);
            _childWork.text = "Діти граються й ростуть. Працювати почнуть з 10 років.";
            // Stage 17: profession buttons with icons; ones the village cannot use yet are locked (reason on hover)
            _profGrid = WrapRow(p, ScrollWidth);
            float bw = Mathf.Floor((ScrollWidth - 8f) * 0.5f);
            var order = ProfessionCatalog.Order;
            for (int k = 0; k < order.Length; k++)
            {
                var prof = order[k];
                var b = IconButton(PowerLocks.IconOf(prof), ProfessionCatalog.GetName(prof), () => OnProfession(prof), 13, 26f, out Label pl);
                b.style.width = bw;
                b.style.justifyContent = Justify.FlexStart;
                b.style.paddingRight = 16;   // Fix pack (UI): room for the lock icon (it covered the end of the name)
                pl.style.flexShrink = 1;
                pl.style.overflow = Overflow.Hidden;
                pl.style.textOverflow = TextOverflow.Ellipsis;
                var icon = b.Q<Image>();
                var lk = UiToolkitRoot.Icon("lock", 12);
                lk.style.position = Position.Absolute;
                lk.style.right = 2;
                lk.style.top = 2;
                lk.style.display = DisplayStyle.None;
                b.Add(lk);
                AttachTip(b, () => ProfessionTip(prof));
                _profGrid.Add(b);
                _profs.Add(new ProfRef { Prof = prof, Button = b, Icon = icon, Lock = lk });
            }
            _profHint = Text(p, 13, SmallColor, false, ScrollWidth);
            _profHint.text = "Без професії мешканець сам обирає роботу, якої бракує поселенню.";

            Header(p, "Навички", ScrollWidth);
            _skills = new BarRef[SkillInfo.Count];
            for (int i = 0; i < SkillInfo.Count; i++)
                _skills[i] = Bar(p, PowerLocks.IconOf((SkillType)i), 170f, new Color(0.5f, 0.8f, 1f), ScrollWidth);
        }

        void BuildCharacter(VisualElement p)
        {
            Header(p, "Характер", ScrollWidth);
            _traits = new BarRef[PersonalityTraits.Count];
            for (int i = 0; i < PersonalityTraits.Count; i++)
                _traits[i] = Bar(p, null, 170f, new Color(0.95f, 0.7f, 0.3f), ScrollWidth);
            _traitTags = Text(p, 13, SmallColor, false, ScrollWidth);
            _friends = Text(p, 13, SmallColor, false, ScrollWidth);
        }

        /// <summary>
        /// Stage 18: «Доля» — the god's hand in this life: the community's verdict (and the god's answer to it),
        /// exile, sentence, pardon, leadership, moving, teaching, illness, good or bad name, reconciliation;
        /// then the story of the life. Every deed goes to the journal of interventions.
        /// </summary>
        void BuildFate(VisualElement p)
        {
            Header(p, "Доля (воля бога)", ScrollWidth);
            _verdict = Text(p, 14, WarnColor, false, ScrollWidth);
            var r1 = WrapRow(p, ScrollWidth);
            r1.Add(FateButton("pardon", "Захистити", (VillagerData x, out string m) => _settlements.GodPardon(x, out m), out _pardonText));
            r1.Add(FateButton("exile", "Вигнати", (VillagerData x, out string m) => _settlements.GodSentence(x, 1, out m), out _));
            r1.Add(FateButton("execute", "Стратити", (VillagerData x, out string m) => _settlements.GodSentence(x, 2, out m), out _));
            var r2 = WrapRow(p, ScrollWidth);
            _leaderBtn = FateButton("leader", "Зробити вождем", (VillagerData x, out string m) => _settlements.GodMakeLeader(x, out m), out _);
            r2.Add(_leaderBtn);
            r2.Add(FateButton("migrate", "До сусідів", (VillagerData x, out string m) => _settlements.GodMoveToNeighbour(x, out m), out _));
            r2.Add(FateButton("teach", "Навчити", (VillagerData x, out string m) => _settlements.GodTeach(x, out m), out _));
            var r3 = WrapRow(p, ScrollWidth);
            r3.Add(FateButton("goodname", "Добре ім'я", (VillagerData x, out string m) => _settlements.GodReputation(x, true, out m), out _));
            r3.Add(FateButton("badname", "Зганьбити", (VillagerData x, out string m) => _settlements.GodReputation(x, false, out m), out _));
            r3.Add(FateButton("reconcile", "Помирити", (VillagerData x, out string m) => _settlements.GodReconcile(x, out m), out _));
            r3.Add(FateButton("sicken", "Хвороба", (VillagerData x, out string m) => _settlements.GodSicken(x, out m), out _));
            // Stage 23: where to live, youth, blessing and punishment
            var r4 = WrapRow(p, ScrollWidth);
            var reloc = IconButton("migrate", "Переселити куди…", () => Relocate(false), 12, 26f, out var relocLabel);
            GridCell(reloc, relocLabel);
            AttachTip(reloc, () => "Переселити людину: після кліку клацніть на землі, куди їй перейти.");
            r4.Add(reloc);
            var found = IconButton("home", "Заснувати поселення…", () => Relocate(true), 12, 26f, out var foundLabel);
            GridCell(found, foundLabel);
            AttachTip(found, () => "Заснувати нове поселення: після кліку клацніть на землі, де його заснувати.");
            r4.Add(found);
            var r5 = WrapRow(p, ScrollWidth);
            r5.Add(FateButton("heal", "Омолодити (−" + Mathf.RoundToInt(SettlementManager.RejuvenateYears) + " р.)", (VillagerData x, out string m) => _settlements.GodRejuvenate(x, out m), out _));
            r5.Add(FateButton("heal", "Повне зцілення", (VillagerData x, out string m) => _settlements.GodFullHeal62(x, out m), out _));
            r5.Add(FateButton("goodname", "Благословити", (VillagerData x, out string m) => _settlements.GodBless(x, out m), out _));
            r5.Add(FateButton("curse", "Покарати", (VillagerData x, out string m) => _settlements.GodPunish(x, out m), out _));
            _deeds = Text(p, 13, SmallColor, false, ScrollWidth);
            _deeds.style.marginTop = 4;
            var r6 = WrapRow(p, ScrollWidth);
            var journal = IconButton("history", "Журнал втручань", () => GodJournalPanel.Open = !GodJournalPanel.Open, 13, 24f, out var journalLabel);
            GridCell(journal, journalLabel);
            r6.Add(journal);
            var karma = IconButton("goodname", "Добро і зло", () => KarmaPanel.Open = !KarmaPanel.Open, 13, 24f, out _karmaText);
            GridCell(karma, _karmaText);
            r6.Add(karma);
            Header(p, "Попередні реінкарнації", ScrollWidth);
            _pastLivesHeader = Text(p, 13, HeaderColor, true, ScrollWidth);
            _noPastLives = Text(p, 13, SmallColor, false, ScrollWidth);
            _noPastLives.text = "Це перше земне життя цієї душі.";
            _pastLives = new Label[PastLifeRows];
            for (int i = 0; i < PastLifeRows; i++) _pastLives[i] = Text(p, 13, SmallColor, false, ScrollWidth);
            Header(p, "Історія життя", ScrollWidth);
            _noHistory = Text(p, 13, SmallColor, false, ScrollWidth);
            _noHistory.text = "Поки нічого визначного.";
            _history = new Label[HistoryRows];
            for (int i = 0; i < HistoryRows; i++) _history[i] = Text(p, 13, SmallColor, false, ScrollWidth);
        }

        /// <summary>Compact rows of direct orders (same as the right-click menu).</summary>
        void BuildCommands(VisualElement parent)
        {
            _cmdHeader = Text(parent, 15, HeaderColor, true, InnerWidth);
            _cmdHeader.text = "Накази";
            var r1 = WrapRow(parent, InnerWidth);
            r1.Add(CommandButton("Додому", ActionType.Sleep));
            r1.Add(CommandButton("Їсти", ActionType.Eat));
            r1.Add(CommandButton("Відпочити", ActionType.Rest));
            r1.Add(CommandButton("Святкувати", ActionType.Celebrate));
            var r2 = WrapRow(parent, InnerWidth);
            _playBtn = CommandButton("Гратися", ActionType.Play);
            r2.Add(_playBtn);
            var explore = CommandButton("Досліджувати", ActionType.Explore);
            var study = CommandButton("Навчатися", ActionType.Study);
            var work = CommandButton("Працювати", ActionType.Work);
            _adultBtns.Add(explore); _adultBtns.Add(study); _adultBtns.Add(work);
            r2.Add(explore); r2.Add(study); r2.Add(work);
            r2.Add(IconButton("socialize", "Поговорити", DoSocialize, 12, 26f, out _));
            FillLines(r1);   // Fix pack (UI)
            FillLines(r2);
        }

        /// <summary>The god's help for this person: heal, inspire, matchmake, grow up (faith cost; why not, on hover).</summary>
        void BuildPowers(VisualElement parent)
        {
            var row = WrapRow(parent, InnerWidth);
            row.style.marginTop = 4;
            foreach (VillagerPower vp in new[] { VillagerPower.Heal, VillagerPower.Inspire, VillagerPower.Matchmake, VillagerPower.Grow })
            {
                var power = vp;
                var b = UiToolkitRoot.Button("", null, () => DoPower(power));
                b.style.height = 40;
                b.style.flexGrow = 1;
                b.style.marginTop = b.style.marginBottom = 2;
                b.style.paddingLeft = 5;
                b.style.paddingRight = 6;
                var icon = UiToolkitRoot.Icon(PowerLocks.IconOf(power), 22);
                icon.style.marginRight = 5;
                icon.style.flexShrink = 0;
                b.Add(icon);
                var col = new VisualElement();
                col.pickingMode = PickingMode.Ignore;
                col.style.flexShrink = 0;
                var n = UiToolkitRoot.Label(GodPowers.VillagerPowerName(power), 12, PowerTextColor);
                var c = UiToolkitRoot.Label(GodPowers.VillagerCost(power).ToString("0") + " віри", 12, PowerTextColor);
                n.style.whiteSpace = WhiteSpace.NoWrap; n.style.flexShrink = 0; n.pickingMode = PickingMode.Ignore;
                c.style.whiteSpace = WhiteSpace.NoWrap; c.style.flexShrink = 0; c.pickingMode = PickingMode.Ignore;
                col.Add(n);
                col.Add(c);
                b.Add(col);
                AttachTip(b, () => PowerTip(power));
                row.Add(b);
                _powers.Add(new PowerRef { Power = power, Button = b, Icon = icon });
            }
        }

        void ShowTab(bool resetScroll)
        {
            if (_pages == null) return;
            if (_tab < 0 || _tab >= _pages.Length) _tab = 0;
            for (int i = 0; i < _pages.Length; i++) Show(_pages[i], i == _tab);
            if (_tabs != null && _tabs.Selected != _tab) _tabs.Select(_tab, false);
            if (resetScroll && _scroll != null) _scroll.scrollOffset = Vector2.zero;
            HideTip();
            _dirty = true;
        }

        // ------------------------------------------------------------------ refresh (twice a second)

        void Refresh(VillagerData v)
        {
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            var home = _settlements.GetSettlement(v.SettlementId);
            double now = _clock != null ? _clock.State.TotalMinutes : 0;

            // Stage 21: a photograph of the person's own 3D face (the painted portrait until it is ready)
            Texture photo = PortraitStudio.Get(v);
            if (photo != null) { _portrait.scaleMode = ScaleMode.ScaleAndCrop; if (_portrait.image != photo) _portrait.image = photo; }
            else
            {
                Texture painted = Icons.Portrait(v.Appearance, v.Gender == Gender.Female, (int)stage, v.Sick);
                _portrait.scaleMode = ScaleMode.ScaleToFit;
                if (_portrait.image != painted) _portrait.image = painted;
            }
            SetLine(_name, v.FullName);
            int pastCnt = v.PastLives60 != null ? v.PastLives60.Count : 0;
            SetLine(_sub, GenderLabel(v.Gender, stage) + " · " + AgeLabel(v.AgeYears) + " · " + StageNames[(int)stage] + (pastCnt > 0 ? " · Життя #" + (pastCnt + 1) : ""));
            SetLine(_place, "Поселення: " + (home != null ? home.Name : "-") + " · " + RaceBook.NameOf(v.SpeciesId) + " · покоління " + v.Generation + (v.CreatedByGod ? " · створений богом" : ""));   // Stage 27: the race
            UpdateRenameButton();

            // «Стан» — Stage 48: show accurate live activity (royal duty, workplace, profession, or current action)
            string nowDesc = ActionInfo.Describe(v);
            var vs = _settlements != null ? _settlements.GetSettlement(v.SettlementId) : null;
            if (SettlementManager.IsRoyalFamily42(v, vs) && (v.Action == ActionType.Idle || v.Action == ActionType.Wander || v.Action == ActionType.MoveOrder))
                nowDesc = "править державою та інспектує володіння";
            else if (vs != null && (v.Action == ActionType.Idle || v.Action == ActionType.MoveOrder))
            {
                for (int bi = 0; bi < vs.Buildings.Count; bi++)
                {
                    var wb = vs.Buildings[bi];
                    if (wb != null && wb.Usable && wb.WorkerId == v.Id) { nowDesc = "працює: " + wb.Name; break; }
                }
            }
            string liveAct92 = !string.IsNullOrEmpty(v.WorkActivity92) ? v.WorkActivity92 : nowDesc;
            SetLine(_now, "Зараз: " + liveAct92 + (v.CarryAmount > 0f ? " (несе " + Economy.ResourceInfo.GetName(v.CarryType).ToLower() + ")" : ""));
            SetLine(_captive, _settlements.CaptiveStatus(v));   // prisoner of war
            Show(_captiveRow, v.IsCaptive);
            SetLine(_task, v.Task.Active ? "Завдання від бога · пріоритет " + PriorityInfo.GetName(v.Task.Priority) : null);
            // Stage 26: the illness, what the person does about it and what he knows of herbs
            string care = v.Sick ? _settlements.SelfCareStatus(v) : null;
            SetLine(_sick, v.Sick ? "Хворіє вже " + Mathf.RoundToInt(v.SickHours) + " год." + (care != null ? " · " + care : "") +
                                    " · знання трав: " + SettlementManager.SelfCareLevelName(v)
                                  : v.HealingXp >= 2f ? "Знання трав: " + SettlementManager.SelfCareLevelName(v) : null);
            string injTxt = v.InjuriesText61();
            string prosTxt = v.ProstheticsText61();
            SetLine(_injuries61, injTxt != null ? "Травми: " + injTxt : null);
            SetLine(_prosthetics61, prosTxt != null ? "Протези: " + prosTxt : null);
            SetLine(_inspired, _clock != null && _clock.State.TotalMinutes < v.InspiredUntil ? "Натхнення бога: працює швидше" : null);
            // Fix pack 6: a woman's state: pregnant (how far, time left, the father or «благословення бога»), nursing, resting
            string pregnancy = _settlements.PregnancyStatus(v), motherhood = _settlements.MotherhoodStatus(v);
            var wombSoul = v.Pregnant ? VillageLife.Afterlife.AfterlifeManager55.Instance?.GetReincarnatingSoulForMother(v.Id) : null;
            if (wombSoul != null)
            {
                string soulLine = "Переродження у лоні: душа " + wombSoul.FullName + " (життя #" + (wombSoul.LivesLived + 1) + ")";
                pregnancy = string.IsNullOrEmpty(pregnancy) ? soulLine : pregnancy + "\n" + soulLine;
            }
            string womanState = pregnancy != null && motherhood != null ? pregnancy + "\n" + motherhood : pregnancy ?? motherhood;
            SetLine(_motherhood, womanState);
            SetBar(_health, "Здоров'я", v.Health / 100f);
            SetBar(_happy, "Щастя", v.Happiness / 100f);
            for (int i = 0; i < NeedInfo.Count && i < _needs.Length; i++)
                SetBar(_needs[i], NeedInfo.GetName((NeedType)i), v.Needs[i] / 100f);

            // «Родина»
            var spouse = _settlements.GetVillager(v.SpouseId);
            SetLine(_spouse, (v.Gender == Gender.Male ? "Дружина: " : "Чоловік: ") + (spouse != null ? spouse.FirstName : "немає"));
            var mother = _settlements.GetVillager(v.MotherId);
            var father = _settlements.GetVillager(v.FatherId);
            SetLine(_parents, v.MotherId >= 0 || v.FatherId >= 0
                ? "Батьки: " + (mother != null ? mother.FirstName : "(померла)") + " і " +
                  (v.FatherId < 0 ? "благословення бога (батька немає)" : father != null ? father.FirstName : "(помер)")   // Fix pack 6
                : null);
            string kidsLine = null;
            if (v.ChildrenIds.Count > 0)
            {
                string kids = "";
                foreach (int id in v.ChildrenIds)
                {
                    var c = _settlements.GetVillager(id);
                    if (c != null) kids += (kids.Length > 0 ? ", " : "") + c.FirstName + " (" + Mathf.FloorToInt(c.AgeYears) + ")";
                }
                kidsLine = "Діти: " + (kids.Length > 0 ? kids : "-");
            }
            SetLine(_kids, kidsLine);
            SetLine(_pregnant, womanState);   // Fix pack 6: was "Чекає на дитину: N%" only
            SetLine(_homeLine, "Домівка: " + _settlements.HomeLabel(v));   // Stage 23
            string infant = null;
            if (sp.IsInfant(v.AgeYears))
            {
                var carrier = _settlements.GetVillager(v.CarrierId);
                float walkAge = Mathf.Max(sp.InfantAge, 1f / Mathf.Max(0.01f, sp.ChildDaysPerYear));
                infant = "Немовля: " + (carrier != null ? "на плечі в " + carrier.FirstName : "лежить у пелюстках") + " · піде сам" + (v.Gender == Gender.Female ? "а" : "") + " за " + Mathf.Max(1, Mathf.CeilToInt((walkAge - v.AgeYears) * sp.ChildDaysPerYear * 24f)) + " год.";
            }
            SetLine(_infant, infant);
            SetLine(_yearsGiven, v.YearsGiven > 0.5f ? "Бог повернув років життя: " + Mathf.RoundToInt(v.YearsGiven) : null);
            // Stage 8: secrets only the god sees, reputation, rank
            var lover = _settlements.GetVillager(v.LoverId);
            SetLine(_lover, lover != null ? "Таємний роман: " + lover.FirstName + (v.IsMarried || lover.IsMarried ? " (зрада!)" : "") : null);
            var ex = _settlements.GetVillager(v.ExSpouseId);
            SetLine(_ex, ex != null ? "Колишн" + (ex.Gender == Gender.Female ? "я дружина: " : "ій чоловік: ") + ex.FirstName : null);
            bool leader = home != null && home.LeaderId == v.Id;
            SetLine(_leaderLine, leader ? (v.Gender == Gender.Female ? "Вождиня поселення" : "Вождь поселення") : null);
            SetLine(_clan, v.ClanFounder ? "Засновник роду " + v.FamilyName : null);
            SetLine(_defector, v.Defector ? "Перебіжчик: зрадив(ла) своє колишнє поселення" : null);
            SetLine(_misdeeds, v.Misdeeds > 0 || v.SevereCrimes66 > 0 || v.Victories > 0
                ? "Витівки/провини: " + v.Misdeeds + (v.SevereCrimes66 > 0 ? " · тяжкі злочини: " + v.SevereCrimes66 : "") + " · перемоги: " + v.Victories + " · вірність " + Mathf.RoundToInt(SettlementManager.Loyalty(v) * 100f) + "%"
                : null);
            int enemies = 0;
            foreach (var r in v.Relationships) if (r.Value <= -40f) enemies++;
            SetLine(_enemies, enemies > 0 ? "Ворогів: " + enemies : null);

            // «Праця»
            bool child = stage == LifeStage.Child;
            Show(_childWork, child);
            Show(_profGrid, !child);
            Show(_profHint, !child);
            if (!child)
            {
                foreach (var pr in _profs)
                {
                    string locked = PowerLocks.Reason(pr.Prof, home);
                    bool current = pr.Prof == v.Profession;
                    int on = current ? 1 : 0;
                    if (pr.On != on) { pr.On = on; UiToolkitRoot.SetOn(pr.Button, current); }
                    pr.Button.style.opacity = locked == null || current ? 1f : 0.55f;
                    if (pr.Icon != null) pr.Icon.tintColor = locked != null ? DimIcon : Color.white;
                    Show(pr.Lock, locked != null);
                }
            }
            for (int i = 0; i < SkillInfo.Count && i < _skills.Length; i++)
            {
                var s = (SkillType)i;
                int lvl = v.SkillLevel(s);
                SetBar(_skills[i], SkillInfo.GetName(s) + ": " + SkillInfo.LevelName(lvl), (lvl + SkillInfo.Progress(v.SkillXp[i])) / 5f);
            }

            // «Характер»
            for (int i = 0; i < PersonalityTraits.Count && i < _traits.Length; i++)
                SetBar(_traits[i], PersonalityTraits.Names[i], v.Traits[i]);
            var tags = v.Traits.Describe();
            SetLine(_traitTags, tags.Count > 0 ? "Виразні риси: " + string.Join(", ", tags) : null);
            SetLine(_friends, "Друзів: " + SocialUtil.CountFriends(v));

            // «Доля»
            string verdict = null;
            bool warn = false;
            if (v.Verdict != 0)
            {
                float hours = Mathf.Max(0f, (float)((v.VerdictAt - now) / 60.0));
                verdict = "Вирок громади: " + (v.Verdict == 2 ? "страта" : "вигнання") + " · виконають за " + hours.ToString("0") + " год.";
                warn = true;
            }
            else if (now < v.PardonedUntil) verdict = "Під божим захистом: громада не судитиме";
            else if (v.SevereCrimes66 >= SettlementManager.ExileSevereCrimes66 - 1) verdict = "Громада обурена: тяжких злочинів " + v.SevereCrimes66 + " (вигнання з " + SettlementManager.ExileSevereCrimes66 + ")";
            SetLine(_verdict, verdict);
            _verdict.style.color = warn ? WarnColor : SmallColor;
            _verdict.style.fontSize = warn ? 14 : 13;
            SetLine(_pardonText, v.Verdict != 0 ? "Помилувати" : "Захистити");
            SetEnabledLook(_leaderBtn, !leader);
            SetLine(_deeds, "Добрих справ: " + v.GoodDeeds + " · провин: " + v.Misdeeds + (string.IsNullOrEmpty(v.LastGoodDeed) ? "" : "\nОстання добра справа: " + v.LastGoodDeed) +
                            (string.IsNullOrEmpty(v.LastMisdeed) ? "" : "\nОстання провина: " + v.LastMisdeed));
            SetLine(_karmaText, "Добро і зло (" + InputService.KeyName(GameAction.Karma) + ")");
            int plCount = v.PastLives60 != null ? v.PastLives60.Count : 0;
            SetLine(_pastLivesHeader, plCount > 0 ? "Поточне життя: #" + (plCount + 1) + " · Минулих життів: " + plCount : null);
            Show(_noPastLives, plCount == 0);
            for (int k = 0; k < PastLifeRows; k++)
            {
                int idx = plCount - 1 - k;
                if (idx >= 0)
                {
                    var pl = v.PastLives60[idx];
                    SetLine(_pastLives[k], "Життя #" + pl.LifeNumber + ": " + pl.FullName + " («" + pl.SettlementName + "», " + Mathf.FloorToInt(pl.AgeAtDeath) + " р., " + pl.AfterlifeRealm + " · Д:" + pl.GoodDeeds + "/П:" + pl.BadDeeds + ")");
                }
                else SetLine(_pastLives[k], null);
            }
            int count = v.History != null ? v.History.Count : 0;
            Show(_noHistory, count == 0);
            for (int k = 0; k < HistoryRows; k++)
            {
                int idx = count - 1 - k;
                SetLine(_history[k], idx >= 0 ? v.History[idx] : null);
            }

            // orders
            SetLine(_cmdHeader, "Накази" + (_settlements.IsObeying(v) ? " · виконує наказ" : ""));
            Show(_playBtn, child);
            foreach (var b in _adultBtns) Show(b, !child);

            // the god's help
            var god = _interaction.God;
            foreach (var pw in _powers)
            {
                bool show = true;
                if (pw.Power == VillagerPower.Grow && stage >= LifeStage.Adult) show = false;
                if (pw.Power == VillagerPower.Matchmake && (stage < LifeStage.Adult || v.IsMarried)) show = false;
                Show(pw.Button, show);
                bool can = god != null && god.Faith >= GodPowers.VillagerCost(pw.Power);
                pw.Button.style.opacity = can ? 1f : 0.55f;
                pw.Icon.tintColor = can ? Color.white : DimIcon;
            }
        }

        // ------------------------------------------------------------------ actions

        void UpdateRenameButton()
        {
            if (_renameBtn == null || _nameField == null) return;
            var v = Current();
            // Fix pack 4: active when the first name or the family name differs; a changed part may not be empty
            string first = (_nameField.value ?? "").Trim();
            string family = _familyField != null ? (_familyField.value ?? "").Trim() : v != null ? v.FamilyName ?? "" : "";
            bool on = false;
            if (v != null)
            {
                bool firstChanged = first != (v.FirstName ?? ""), familyChanged = family != (v.FamilyName ?? "");
                on = (firstChanged || familyChanged) && (!firstChanged || first.Length > 0) && (!familyChanged || family.Length > 0);
            }
            SetEnabledLook(_renameBtn, on);
        }

        void DoRename()
        {
            var v = Current();
            if (v == null || _nameField == null || _settlements == null) return;
            // Fix pack 4: the first name and the family name together (SettlementManager.RenameVillagerFull checks both)
            string first = _nameField.value ?? "";
            string family = _familyField != null ? _familyField.value ?? "" : v.FamilyName ?? "";
            if (first.Trim() == (v.FirstName ?? "") && family.Trim() == (v.FamilyName ?? "")) return;
            if (_settlements.RenameVillagerFull(v, first, family, out string msg)) ShowNames(v);
            if (msg != null) Notifications.Post(msg);
            BlurNames();
            GUIUtility.keyboardControl = 0;
            UpdateRenameButton();
            _dirty = true;
        }

        void OnProfession(Profession prof)
        {
            var v = Current();
            if (v == null) return;
            var home = _settlements.GetSettlement(v.SettlementId);
            if (prof == v.Profession || PowerLocks.Reason(prof, home) != null) return;
            _settlements.SetProfession(v, prof);
            _dirty = true;
        }

        string ProfessionTip(Profession prof)
        {
            var v = Current();
            if (v == null || _settlements == null) return null;
            return PowerLocks.Reason(prof, _settlements.GetSettlement(v.SettlementId));
        }

        void DoPower(VillagerPower vp)
        {
            var v = Current();
            var god = _interaction != null ? _interaction.God : null;
            if (v == null || god == null) return;
            if (god.Faith < GodPowers.VillagerCost(vp)) return;
            god.ApplyToVillager(vp, v, out string msg);
            if (msg != null) Notifications.Post(msg);
            _dirty = true;
        }

        string PowerTip(VillagerPower vp)
        {
            var god = _interaction != null ? _interaction.God : null;
            if (god == null) return null;
            float cost = GodPowers.VillagerCost(vp);
            if (god.Faith >= cost) return null;
            return "Бракує віри: потрібно " + cost.ToString("0") + ", зараз " + god.Faith.ToString("0") + ".";
        }

        void DoCommand(ActionType a)
        {
            var v = Current();
            if (v == null) return;
            _settlements.Command(v, a, out string msg);
            if (msg != null) Notifications.Post(msg);
            _dirty = true;
        }

        void DoSocialize()
        {
            var v = Current();
            if (v == null) return;
            var friend = _settlements.FindFriendFor(v);
            string msg;
            if (friend == null) msg = v.FirstName + ": поруч немає з ким поговорити";
            else _settlements.Command(v, ActionType.Socialize, out msg, friend.Id);
            if (msg != null) Notifications.Post(msg);
            _dirty = true;
        }

        /// <summary>A deed of «Доля». Success is announced by SettlementManager itself; a refusal is shown here.</summary>
        void DoFate(FateAction act)
        {
            var v = Current();
            if (v == null || _settlements == null) return;
            string msg;
            bool ok = act(v, out msg);
            if (!ok && !string.IsNullOrEmpty(msg)) Notifications.Post(msg);
            _dirty = true;
        }

        void Relocate(bool foundNew)
        {
            var v = Current();
            if (v == null || _interaction == null) return;
            _interaction.BeginRelocate(v, foundNew);
            _dirty = true;
        }

        Button FateButton(string icon, string text, FateAction act, out Label label)
        {
            var b = IconButton(icon, text, () => DoFate(act), 12, 26f, out label);
            GridCell(b, label);   // Fix pack (UI)
            return b;
        }

        // Fix pack (UI): two equal buttons per line of a page (2 px margins on both sides of each button)
        const float HalfCell = (ScrollWidth - 12f) * 0.5f;

        /// <summary>Fix pack (UI): a button of a two-column grid: equal width, a lone last button takes the whole line,
        /// a name that does not fit ends with an ellipsis instead of pushing the grid apart.</summary>
        static void GridCell(Button b, Label label)
        {
            b.style.flexBasis = HalfCell;
            b.style.flexGrow = 1;
            b.style.flexShrink = 0;
            b.style.justifyContent = Justify.FlexStart;
            if (label == null) return;
            label.style.flexShrink = 1;
            label.style.overflow = Overflow.Hidden;
            label.style.textOverflow = TextOverflow.Ellipsis;
        }

        /// <summary>Fix pack (UI): buttons of a wrapping row stretch to fill each line (no ragged right edge).</summary>
        static void FillLines(VisualElement row)
        {
            foreach (var child in row.Children()) child.style.flexGrow = 1;
        }

        Button CommandButton(string label, ActionType a)
        {
            return IconButton(a == ActionType.Sleep ? "home" : PowerLocks.IconOf(a), label, () => DoCommand(a), 12, 26f, out _);
        }

        // ------------------------------------------------------------------ tooltip (why a button is locked)

        static Label MakeTip()
        {
            var t = new Label();
            t.pickingMode = PickingMode.Ignore;
            t.style.position = Position.Absolute;
            t.style.width = 330;
            t.style.fontSize = 13;
            t.style.color = new Color(1f, 0.95f, 0.85f);
            t.style.backgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.96f);
            t.style.whiteSpace = WhiteSpace.Normal;
            t.style.paddingLeft = t.style.paddingRight = 10;
            t.style.paddingTop = t.style.paddingBottom = 7;
            t.style.borderTopLeftRadius = t.style.borderTopRightRadius = t.style.borderBottomLeftRadius = t.style.borderBottomRightRadius = 5;
            t.style.display = DisplayStyle.None;
            return t;
        }

        void AttachTip(VisualElement e, Func<string> text)
        {
            e.RegisterCallback<MouseEnterEvent>(evt => ShowTip(text(), evt.mousePosition));
            e.RegisterCallback<MouseMoveEvent>(evt => ShowTip(text(), evt.mousePosition));
            e.RegisterCallback<MouseLeaveEvent>(evt => HideTip());
        }

        void ShowTip(string text, Vector2 mouse)
        {
            if (_tip == null) return;
            if (string.IsNullOrEmpty(text)) { HideTip(); return; }
            text = Loc.Tr(text);
            if (_tip.text != text) _tip.text = text;
            var parent = _tip.parent;
            float pw = parent != null ? parent.layout.width : float.NaN;
            float ph = parent != null ? parent.layout.height : float.NaN;
            if (float.IsNaN(pw) || pw < 400f) pw = 1920f;
            if (float.IsNaN(ph) || ph < 300f) ph = 1080f;
            float h = _tip.layout.height;
            if (float.IsNaN(h) || h <= 0f) h = 40f;
            float x = Mathf.Clamp(mouse.x + 16f, 4f, pw - 334f);
            float y = mouse.y + 20f;
            if (y + h > ph - 4f) y = mouse.y - h - 10f;
            _tip.style.left = x;
            _tip.style.top = Mathf.Max(4f, y);
            _tip.style.display = DisplayStyle.Flex;
            _tip.BringToFront();
        }

        void HideTip()
        {
            if (_tip != null) _tip.style.display = DisplayStyle.None;
        }

        // ------------------------------------------------------------------ element helpers

        static Label Text(VisualElement parent, int size, Color color, bool bold, float width)
        {
            var l = UiToolkitRoot.Label("", size, color, bold);
            l.style.width = width - 4f;               // the helper adds 2 px margins on both sides
            l.style.flexShrink = 0;
            l.style.marginTop = 1;
            l.style.marginBottom = 1;
            parent.Add(l);
            return l;
        }

        static Label Header(VisualElement parent, string text, float width)
        {
            var l = Text(parent, 15, HeaderColor, true, width);
            l.text = text;
            l.style.marginTop = 8;
            l.style.marginBottom = 3;
            return l;
        }

        /// <summary>A row that wraps its buttons to the next line instead of squeezing them.</summary>
        static VisualElement WrapRow(VisualElement parent, float width)
        {
            var r = UiToolkitRoot.Row();
            r.style.flexWrap = Wrap.Wrap;
            r.style.width = width;
            r.style.flexShrink = 0;
            r.style.marginTop = 2;
            parent.Add(r);
            return r;
        }

        /// <summary>Icon + text button (the text is a child label, so the button measures to its content).</summary>
        static Button IconButton(string icon, string text, Action click, int fontSize, float height, out Label label)
        {
            var b = UiToolkitRoot.Button("", null, click);
            b.style.height = height;
            b.style.marginTop = 2;
            b.style.marginBottom = 2;
            b.style.paddingLeft = 6;
            b.style.paddingRight = 7;
            if (icon != null)
            {
                var img = UiToolkitRoot.Icon(icon, Mathf.Min(18f, height - 6f));
                img.style.marginRight = 5;
                img.style.flexShrink = 0;
                b.Add(img);
            }
            label = UiToolkitRoot.Label(text, fontSize, LabelColor);
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.flexShrink = 0;
            label.style.unityTextAlign = TextAnchor.MiddleLeft;
            label.pickingMode = PickingMode.Ignore;
            b.Add(label);
            return b;
        }

        /// <summary>Bar row: optional icon, label of a fixed width, a bar whose coloured part is a percentage.</summary>
        static BarRef Bar(VisualElement parent, string icon, float labelWidth, Color color, float width)
        {
            var row = UiToolkitRoot.Row();
            row.style.width = width;
            row.style.height = 20;
            row.style.flexShrink = 0;
            row.style.marginTop = 1;
            row.style.marginBottom = 1;
            if (icon != null)
            {
                var img = UiToolkitRoot.Icon(icon, 18);
                img.style.marginRight = 4;
                img.style.flexShrink = 0;
                row.Add(img);
            }
            var l = UiToolkitRoot.Label("", 13, SmallColor);
            l.style.width = labelWidth;
            l.style.flexShrink = 0;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            row.Add(l);
            var back = new VisualElement();
            back.style.flexGrow = 1;
            back.style.flexShrink = 1;
            back.style.height = 10;
            back.style.marginLeft = 4;
            back.style.marginRight = 2;
            back.style.backgroundColor = BarBack;
            back.style.overflow = Overflow.Hidden;
            back.style.borderTopLeftRadius = back.style.borderTopRightRadius = back.style.borderBottomLeftRadius = back.style.borderBottomRightRadius = 3;
            var fill = new VisualElement();
            fill.style.height = new Length(100f, LengthUnit.Percent);
            fill.style.width = new Length(0f, LengthUnit.Percent);
            fill.style.backgroundColor = color;
            fill.style.borderTopLeftRadius = fill.style.borderTopRightRadius = fill.style.borderBottomLeftRadius = fill.style.borderBottomRightRadius = 3;
            back.Add(fill);
            row.Add(back);
            parent.Add(row);
            return new BarRef { Text = l, Fill = fill };
        }

        static void SetBar(BarRef b, string text, float value01)
        {
            if (b == null) return;
            text = Loc.Tr(text);
            if (b.Text.text != text) b.Text.text = text;
            b.Fill.style.width = new Length(Mathf.Clamp01(value01) * 100f, LengthUnit.Percent);
        }

        /// <summary>Shows the label with this text, or hides it when the text is null.</summary>
        static void SetLine(Label l, string text)
        {
            if (l == null) return;
            if (text == null) { l.style.display = DisplayStyle.None; return; }
            text = Loc.Tr(text);
            l.style.display = DisplayStyle.Flex;
            if (l.text != text) l.text = text;
        }

        static void Show(VisualElement e, bool on)
        {
            if (e != null) e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static void SetEnabledLook(VisualElement e, bool on)
        {
            if (e == null) return;
            if (e.enabledSelf != on) e.SetEnabled(on);
            e.style.opacity = on ? 1f : 0.45f;
        }

        static string GenderLabel(Gender g, LifeStage s)
        {
            if (s == LifeStage.Child) return g == Gender.Male ? "Хлопчик" : "Дівчинка";
            if (s == LifeStage.Teen) return g == Gender.Male ? "Юнак" : "Дівчина";
            return g == Gender.Male ? "Чоловік" : "Жінка";
        }

        static string AgeLabel(float age)
        {
            int n = Mathf.FloorToInt(age);
            int m10 = n % 10, m100 = n % 100;
            string word = m10 == 1 && m100 != 11 ? "рік" : (m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14)) ? "роки" : "років";
            return n + " " + word;
        }
    }
}
