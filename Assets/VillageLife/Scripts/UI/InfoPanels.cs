using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Buildings;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>
    /// Technology tree of the settlement in view: researched, in progress, available and locked.
    /// Stage 26: UI Toolkit. One row per technology is built once; a refresh only changes texts and states.
    /// </summary>
    public sealed class TechPanel : MonoBehaviour
    {
        public static TechPanel Instance { get; private set; }

        const float WinWidth = 720f, WinHeight = 660f, ContentWidth = 668f;
        const float TechButtonWidth = 200f;
        static readonly Color ResearchColor = new Color(0.55f, 0.75f, 1f);

        sealed class TechRow
        {
            public TechDef Def;
            public Button Button;
            public Image Icon, Lock;
            public Label State;
        }

        SettlementManager _settlements;
        PlanetCamera _camera;
        public bool Visible;

        VisualElement _win, _body, _barRow, _barFill;
        Label _title, _empty, _points, _known, _bonuses;
        readonly List<TechRow> _rows = new List<TechRow>();
        SettlementData _current;
        float _next;

        public void Init(SettlementManager settlements, PlanetCamera camera)
        {
            Instance = this;
            _settlements = settlements;
            _camera = camera;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Kept for callers of the old IMGUI panel: true when the pointer (GUI space) is over the window.</summary>
        public bool ContainsPointer(Vector2 p) => Visible && InfoPanelsToolkitUi.PointerOver(_win, p);

        void Update()
        {
            if (!MainMenuPanel.IsBlocking && !InfoPanelsToolkitUi.TypingInTextField() && InputService.Pressed(GameAction.TechTree)) Visible = !Visible;
            if (_win == null) Build();
            if (_win == null) return;
            bool show = Visible && _settlements != null && !MainMenuPanel.IsBlocking;   // Stage 13: nothing but the main menu
            _win.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) { _next = 0f; return; }
            UiToolkitRoot.FitHeight(_win, 60f, WinHeight, 150f, 360f);   // Fix pack (UI): never under the god's powers bar
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            Fill();
        }

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("Технології", () => Visible = false, WinWidth);
            InfoPanelsToolkitUi.CenterTop(_win, 60f);
            _win.style.height = WinHeight;
            _title = _win.Q<Label>();

            _empty = InfoPanelsToolkitUi.Text("Наблизьте камеру до поселення, щоб побачити його знання.", 15, UiToolkitRoot.Text, ContentWidth);
            _win.Add(_empty);

            _body = new VisualElement();
            _body.style.flexShrink = 1;
            _body.style.flexGrow = 1;
            _points = InfoPanelsToolkitUi.Text("", 15, UiToolkitRoot.Text, ContentWidth);
            _body.Add(_points);
            _barRow = InfoPanelsToolkitUi.BarRow("Дослідження", ResearchColor, ContentWidth, out _barFill);
            _body.Add(_barRow);
            _body.Add(InfoPanelsToolkitUi.Text("Знання дають дорослі (розумніші більше), мудреці біля вогнища, руїни, які знаходять дослідники, і сила «Осяяння». Клацніть доступну технологію, щоб вивчати її першою.", 13, InfoPanelsToolkitUi.SmallColor, ContentWidth));
            _known = InfoPanelsToolkitUi.Text("", 13, InfoPanelsToolkitUi.SmallColor, ContentWidth);
            _body.Add(_known);

            var scroll = UiToolkitRoot.Scroll(440f);
            scroll.style.flexGrow = 1;
            scroll.style.marginTop = 4;
            int maxTier = TechTree.MaxTier;
            for (int tier = 0; tier <= maxTier; tier++)
            {
                var head = InfoPanelsToolkitUi.Text(TierName(tier), 15, InfoPanelsToolkitUi.HeaderColor, ContentWidth - 12f, true);
                head.style.marginTop = tier == 0 ? 0 : 8;
                head.style.marginBottom = 2;
                scroll.Add(head);
                foreach (var d in TechTree.Defs)
                {
                    if (d.Tier != tier) continue;
                    scroll.Add(BuildRow(d));
                }
            }
            _bonuses = InfoPanelsToolkitUi.Text("", 13, InfoPanelsToolkitUi.SmallColor, ContentWidth - 12f);
            _bonuses.style.marginTop = 8;
            scroll.Add(_bonuses);
            _body.Add(scroll);
            _win.Add(_body);

            _win.Add(InfoPanelsToolkitUi.Spacer());
            var close = UiToolkitRoot.Button("Закрити (T)", null, () => Visible = false);
            close.style.marginTop = 6;
            _win.Add(close);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        VisualElement BuildRow(TechDef d)
        {
            var r = new TechRow { Def = d };
            var line = UiToolkitRoot.Row();
            line.style.alignItems = Align.FlexStart;
            line.style.width = ContentWidth - 12f;
            line.style.flexShrink = 0;
            line.style.marginBottom = 4;

            var id = d.Id;
            r.Button = UiToolkitRoot.Button("", null, () => OnTechClicked(id));
            r.Button.style.width = TechButtonWidth;
            r.Button.style.height = 28;
            r.Button.style.justifyContent = Justify.FlexStart;
            r.Button.style.paddingLeft = 4;
            r.Button.style.paddingRight = 4;
            r.Button.style.overflow = Overflow.Hidden;
            r.Icon = UiToolkitRoot.Icon(PowerLocks.IconOf(d.Id), 22);   // Stage 19: an icon per technology, a padlock while it is out of reach
            r.Icon.style.marginRight = 6;
            r.Icon.style.flexShrink = 0;
            r.Button.Add(r.Icon);
            var name = UiToolkitRoot.Label(d.Name, 14);
            name.pickingMode = PickingMode.Ignore;
            name.style.whiteSpace = WhiteSpace.NoWrap;
            name.style.overflow = Overflow.Hidden;
            r.Button.Add(name);
            r.Lock = UiToolkitRoot.Icon("lock", 13);
            r.Lock.style.position = Position.Absolute;
            r.Lock.style.right = 2;
            r.Lock.style.top = 2;
            r.Button.Add(r.Lock);
            line.Add(r.Button);

            var col = new VisualElement();
            col.style.width = ContentWidth - 12f - TechButtonWidth - 14f;
            col.style.flexShrink = 0;
            col.style.marginLeft = 8;
            r.State = UiToolkitRoot.Label("", 15);
            col.Add(r.State);
            col.Add(UiToolkitRoot.Label("Ефект: " + d.Effect, 13, InfoPanelsToolkitUi.SmallColor));
            line.Add(col);
            _rows.Add(r);
            return line;
        }

        void OnTechClicked(TechId id)
        {
            var s = _current;
            if (s == null || _settlements == null) return;
            if (TechTree.Has(s, id) || !TechTree.Available(s, id)) return;
            _settlements.SetResearch(s, id);
            _next = 0f;
        }

        void Fill()
        {
            var s = _camera != null ? _settlements.NearestSettlement(_camera.FocusDirection, 150f) : null;
            _current = s;
            _title.text = "Технології" + (s != null ? " · «" + s.Name + "»" : "");
            InfoPanelsToolkitUi.Show(_empty, s == null);
            InfoPanelsToolkitUi.Show(_body, s != null);
            if (s == null) return;

            var cur = s.Researching >= 0 ? TechTree.Get((TechId)s.Researching) : null;
            _points.text = "Знання: " + s.ResearchPoints.ToString("0") + (cur != null ? " / " + cur.Cost.ToString("0") + " (" + cur.Name + ")" : "");
            InfoPanelsToolkitUi.Show(_barRow, cur != null);
            if (cur != null) InfoPanelsToolkitUi.SetBar(_barFill, s.ResearchPoints / cur.Cost);
            int known = 0;
            foreach (var d in TechTree.Defs) if (TechTree.Has(s, d.Id)) known++;
            _known.text = "Відкрито " + known + " з " + TechTree.Defs.Count;

            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                var d = r.Def;
                bool has = TechTree.Has(s, d.Id), avail = TechTree.Available(s, d.Id), active = cur != null && cur.Id == d.Id;
                string req = "";
                foreach (var q in d.Requires)
                {
                    if (TechTree.Has(s, q)) continue;
                    var rd = TechTree.Get(q);
                    if (rd != null) req += (req.Length > 0 ? ", " : "") + rd.Name;
                }
                string state = has ? "відкрито" : active ? "вивчається" : avail ? d.Cost.ToString("0") + " знань" :
                    "потрібно: " + req + " (" + d.Cost.ToString("0") + " знань)";
                r.State.text = state + " · " + d.Description;
                r.State.style.fontSize = has ? 13 : 15;
                r.State.style.color = has ? InfoPanelsToolkitUi.SmallColor : UiToolkitRoot.Text;
                bool locked = !has && !avail;
                UiToolkitRoot.SetOn(r.Button, active);
                InfoPanelsToolkitUi.SetEnabledLook(r.Button, avail && !has);
                r.Icon.tintColor = locked ? new Color(0.55f, 0.55f, 0.6f, 0.55f) : Color.white;
                InfoPanelsToolkitUi.Show(r.Lock, locked);
            }

            _bonuses.text = "Зараз діє: робота ×" + TechTree.GeneralWorkBonus(s).ToString("0.00") +
                            ", дослідження ×" + TechTree.ResearchBonus(s).ToString("0.00") +
                            ", псування їжі ×" + TechTree.FoodDecayFactor(s).ToString("0.00") +
                            ", напади хижаків ×" + TechTree.DefenseFactor(s).ToString("0.00");
        }

        static string TierName(int tier) =>
            tier == 0 ? "Рівень 1 · Основи" : tier == 1 ? "Рівень 2 · Ремесла" : tier == 2 ? "Рівень 3 · Господарство" :
            tier == 3 ? "Рівень 4 · Майстерність" : "Рівень " + (tier + 1) + " · Знання";
    }

    /// <summary>
    /// History of the world: every notification with its day (design doc 12: events are stored).
    /// Stage 26: UI Toolkit. The list is filled once from Notifications.All, then new entries are put on top.
    /// </summary>
    public sealed class JournalPanel : MonoBehaviour
    {
        public static JournalPanel Instance { get; private set; }

        const float WinWidth = 720f, WinHeight = 620f, ContentWidth = 668f;
        const int MaxLines = 1000;   // Notifications keeps the last 1000 entries
        static readonly Color LinkHover = new Color(1f, 0.85f, 0.45f);

        public bool Visible;

        VisualElement _win;
        ScrollView _scroll;
        Label _empty;
        bool _built;
        int _lines;
        readonly List<Notifications.Entry> _pending = new List<Notifications.Entry>();

        public void Init() => Instance = this;

        void OnEnable() { Notifications.Posted += OnPosted; VillageLife.Saving.GameSession.SessionChanged += OnSession31; }
        void OnDisable() { Notifications.Posted -= OnPosted; VillageLife.Saving.GameSession.SessionChanged -= OnSession31; }
        void OnSession31() { _built = false; _pending.Clear(); }   // Stage 31: a new / loaded game rebuilds the chronicle
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Kept for callers of the old IMGUI panel: true when the pointer (GUI space) is over the window.</summary>
        public bool ContainsPointer(Vector2 p) => Visible && InfoPanelsToolkitUi.PointerOver(_win, p);

        void OnPosted(Notifications.Entry e)
        {
            if (_built) _pending.Add(e);
        }

        void Update()
        {
            if (!MainMenuPanel.IsBlocking && !InfoPanelsToolkitUi.TypingInTextField() && InputService.Pressed(GameAction.Journal)) Visible = !Visible;
            if (_win == null) Build();
            if (_win == null) return;
            bool show = Visible && !MainMenuPanel.IsBlocking;   // Stage 13: nothing but the main menu
            _win.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show) UiToolkitRoot.FitHeight(_win, 70f, WinHeight, 150f, 320f);   // Fix pack (UI)
            if (!_built) Rebuild();
            else if (_pending.Count > 0) AddPending();
        }

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("Літопис світу", () => Visible = false, WinWidth);
            InfoPanelsToolkitUi.CenterTop(_win, 70f);
            _win.style.height = WinHeight;
            _empty = InfoPanelsToolkitUi.Text("Історія ще не почалася.", 15, UiToolkitRoot.Text, ContentWidth);
            _win.Add(_empty);
            _scroll = UiToolkitRoot.Scroll(520f);
            _scroll.style.flexGrow = 1;
            _win.Add(_scroll);
            var close = UiToolkitRoot.Button("Закрити (J)", null, () => Visible = false);
            close.style.marginTop = 6;
            _win.Add(close);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        void Rebuild()
        {
            _pending.Clear();
            _scroll.Clear();
            var all = Notifications.All;
            for (int i = all.Count - 1; i >= 0; i--) _scroll.Add(Line(all[i]));
            _lines = all.Count;
            _built = true;
            InfoPanelsToolkitUi.Show(_empty, _lines == 0);
        }

        void AddPending()
        {
            var content = _scroll.contentContainer;
            for (int i = 0; i < _pending.Count; i++)
            {
                content.Insert(0, Line(_pending[i]));   // newest first
                _lines++;
            }
            _pending.Clear();
            while (_lines > MaxLines && content.childCount > 0)
            {
                content.RemoveAt(content.childCount - 1);
                _lines--;
            }
            InfoPanelsToolkitUi.Show(_empty, _lines == 0);
        }

        static VisualElement Line(Notifications.Entry e)
        {
            // Stage 12: a click on a line with a place flies the camera there
            if (e.HasWhere)
            {
                var link = InfoPanelsToolkitUi.Text("◎ День " + e.Day + ": " + e.Text, 13, InfoPanelsToolkitUi.SmallColor, ContentWidth - 12f);
                link.style.marginBottom = 2;
                var entry = e;
                link.AddManipulator(new Clickable(() => UiPanels.FocusOn(entry)));
                link.RegisterCallback<MouseEnterEvent>(_ => link.style.color = LinkHover);
                link.RegisterCallback<MouseLeaveEvent>(_ => link.style.color = InfoPanelsToolkitUi.SmallColor);
                return link;
            }
            var l = InfoPanelsToolkitUi.Text("День " + e.Day + ": " + e.Text, 13, InfoPanelsToolkitUi.SmallColor, ContentWidth - 12f);
            l.style.marginBottom = 2;
            return l;
        }
    }

    /// <summary>
    /// Selected building: state, residents, and the god's help (rebuild, speed up, priority).
    /// Stage 26: UI Toolkit, in the right column (where VillagerPanel stands), elements kept and refreshed.
    /// «Хто всередині»: everyone inside now (asleep at home, hiding at home, the worker of a workshop) and the residents who
    /// are out (greyed, where they are and what they do), with «Картка», «Розбудити» and «Покликати надвір». One row per person is built
    /// once and refreshed every 0.5 s. «Зазирнути всередину» cuts the roof away (HousePeek) while the window is open.
    /// </summary>
    public sealed class BuildingPanel : MonoBehaviour
    {
        const float WinWidth = 370f, WinHeight = 380f, ContentWidth = 338f;
        static readonly Color BuildColor = new Color(1f, 0.75f, 0.35f);
        static readonly Color WoodColor = new Color(0.75f, 0.55f, 0.35f);
        const float RowWidth = ContentWidth - 16f, PhotoSize = 36f, PeopleRefresh = 0.5f;
        static readonly Color InsideBg = new Color(1f, 1f, 1f, 0.07f);
        static readonly Color OutsideBg = new Color(1f, 1f, 1f, 0.02f);
        static readonly Color InsideInfo = new Color(0.72f, 0.9f, 0.68f);

        /// <summary>One person of the «Хто всередині» list (built once, texts refreshed).</summary>
        sealed class PersonRow
        {
            public int Id;
            public VisualElement Box;
            public Image Photo;
            public bool HasPhoto;
            public Label Name, Info;
            public Button Card, Wake, Out;
            public int Look = -1;   // 1 inside, 0 out: the colours change only when it flips
        }

        InteractionController _interaction;
        SettlementManager _settlements;
        bool _visible;
        BuildingView _shownView;
        float _next, _nextPeople;

        VisualElement _win, _buildBar, _buildFill, _woodBar, _woodFill, _peopleBox;
        Label _title, _describe, _stoneHint, _peopleHead, _peopleEmpty;
        Button _speed, _priority, _upgrade, _peek;
        ScrollView _peopleScroll;

        readonly Dictionary<int, PersonRow> _rows = new Dictionary<int, PersonRow>();
        readonly List<int> _order = new List<int>();
        readonly List<int> _wantOrder = new List<int>();
        readonly List<VillagerData> _people = new List<VillagerData>();
        readonly List<bool> _peopleInside = new List<bool>();
        readonly List<int> _stale = new List<int>();
        int _rowsFor = -1;

        public void Init(InteractionController interaction, SettlementManager settlements)
        {
            _interaction = interaction;
            _settlements = settlements;
        }

        /// <summary>Kept for callers of the old IMGUI panel: true when the pointer (GUI space) is over the window.</summary>
        public bool ContainsPointer(Vector2 p) => _visible && InfoPanelsToolkitUi.PointerOver(_win, p);

        void Update()
        {
            if (_win == null) Build();
            if (_win == null) return;
            var view = _interaction != null ? _interaction.SelectedBuilding : null;
            _visible = !MainMenuPanel.IsBlocking && view != null && view.Data != null && _settlements != null &&
                       _interaction.Mode == InteractionMode.Normal && !UiPanels.IsHidden("building");
            _win.style.display = _visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_visible) { _shownView = null; StopPeek(); return; }   // the peek ends with the window
            if (view != _shownView)
            {
                _shownView = view;
                _next = 0f;
                _nextPeople = 0f;
                if (!HousePeek.IsPeeking(view.Data.Id)) StopPeek();   // another building: the old one gets its roof back
            }
            if (Time.unscaledTime >= _nextPeople)
            {
                _nextPeople = Time.unscaledTime + PeopleRefresh;
                FillPeople(view.Data);
            }
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.2f;
            Fill(view);
        }

        static void StopPeek()
        {
            if (HousePeek.PeekBuildingId >= 0) HousePeek.Clear();
        }

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("", Close, WinWidth);
            _win.style.right = 10;          // the old rect: x = width - 380, y = 56, 370 x 380
            _win.style.top = 56;
            _win.style.minHeight = WinHeight;
            _title = _win.Q<Label>();

            _describe = InfoPanelsToolkitUi.Text("", 15, UiToolkitRoot.Text, ContentWidth);
            _win.Add(_describe);
            _buildBar = InfoPanelsToolkitUi.BarRow("Будівництво", BuildColor, ContentWidth, out _buildFill);
            _win.Add(_buildBar);
            _woodBar = InfoPanelsToolkitUi.BarRow("Деревина", WoodColor, ContentWidth, out _woodFill);
            _win.Add(_woodBar);
            _peek = UiToolkitRoot.Button("Зазирнути всередину", null, TogglePeek);
            _peek.style.marginTop = 6;
            _peek.style.marginBottom = 3;
            _win.Add(_peek);

            _peopleBox = new VisualElement();
            _peopleBox.style.flexShrink = 0;
            _peopleHead = InfoPanelsToolkitUi.Text("Хто всередині", 15, InfoPanelsToolkitUi.HeaderColor, ContentWidth, true);
            _peopleHead.style.marginTop = 6;
            _peopleHead.style.marginBottom = 2;
            _peopleBox.Add(_peopleHead);
            _peopleEmpty = InfoPanelsToolkitUi.Text("Зараз усередині нікого немає.", 13, InfoPanelsToolkitUi.SmallColor, ContentWidth);
            _peopleEmpty.style.marginBottom = 3;
            _peopleBox.Add(_peopleEmpty);
            _peopleScroll = UiToolkitRoot.Scroll(300f);
            _peopleScroll.style.width = ContentWidth;
            _peopleBox.Add(_peopleScroll);
            _win.Add(_peopleBox);

            var help = InfoPanelsToolkitUi.Text("Допомога бога", 15, InfoPanelsToolkitUi.HeaderColor, ContentWidth, true);
            help.style.marginTop = 8;
            help.style.marginBottom = 2;
            _win.Add(help);
            _speed = UiToolkitRoot.Button("Прискорити будову (10 віри)", null, SpeedUp);
            _speed.style.marginBottom = 3;
            _win.Add(_speed);
            _priority = UiToolkitRoot.Button("Зробити пріоритетною", null, TogglePriority);
            _priority.style.marginBottom = 3;
            _win.Add(_priority);
            _upgrade = UiToolkitRoot.Button("", null, Upgrade);
            _upgrade.style.marginBottom = 3;
            _win.Add(_upgrade);
            _stoneHint = InfoPanelsToolkitUi.Text("Кам'яний будинок відкриє технологія «Кам'яна кладка».", 13, InfoPanelsToolkitUi.SmallColor, ContentWidth);
            _win.Add(_stoneHint);

            _win.Add(InfoPanelsToolkitUi.Spacer());
            var close = UiToolkitRoot.Button("Закрити", null, Close);
            close.style.marginTop = 6;
            _win.Add(close);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        void Close()
        {
            if (_interaction != null) _interaction.SelectBuilding(null);
        }

        /// <summary>A hut that the god can rebuild now (wooden, then stone house).</summary>
        bool CanUpgrade(BuildingData b, out SettlementRuntime rt)
        {
            rt = null;
            if (b == null || b.UnderConstruction || b.Type != BuildingType.Hut || _settlements == null) return false;
            rt = _settlements.GetRuntime(b.SettlementId);
            return rt != null && b.Level < BuildingCatalog.MaxLevel(b.Type, rt.Data);
        }

        BuildingData Current()
        {
            var view = _interaction != null ? _interaction.SelectedBuilding : null;
            return view != null ? view.Data : null;
        }

        void SpeedUp()
        {
            var b = Current();
            var god = _interaction != null ? _interaction.God : null;
            if (b == null || god == null || !b.UnderConstruction) return;
            if (god.Faith >= 10f && god.TrySpend(10f))
            {
                b.WoodDelivered = b.WoodRequired;
                b.WorkDone = Mathf.Max(b.WorkDone, b.WorkRequired * 0.85f);
                Notifications.Post(b.Name + ": божа допомога, будова майже завершена");
            }
            _next = 0f;
        }

        void TogglePriority()
        {
            var b = Current();
            if (b == null || !b.UnderConstruction) return;
            b.OrderedByGod = !b.OrderedByGod;
            _next = 0f;
        }

        void Upgrade()
        {
            var b = Current();
            var god = _interaction != null ? _interaction.God : null;
            if (god == null || !CanUpgrade(b, out var hrt)) return;
            bool stone = b.Level >= 2;
            float price = stone ? 12f : 8f;
            if (god.Faith >= price && _settlements.StartUpgrade(hrt, b) && god.TrySpend(price))
            {
                b.OrderedByGod = true;
                Notifications.Post(b.Name + ": за божою волею почалася перебудова");
            }
            _next = 0f;
        }

        void Fill(BuildingView view)
        {
            var b = view.Data;
            var god = _interaction.God;
            _title.text = b.Name;
            _describe.text = view.Describe();
            bool uc = b.UnderConstruction;
            InfoPanelsToolkitUi.Show(_buildBar, uc);
            InfoPanelsToolkitUi.Show(_woodBar, uc);
            if (uc)
            {
                InfoPanelsToolkitUi.SetBar(_buildFill, b.Progress01);
                InfoPanelsToolkitUi.SetBar(_woodFill, b.WoodDelivered / Mathf.Max(1f, b.WoodRequired));
            }
            bool canPeek = HousePeek.CanPeek(b);
            if (!canPeek && HousePeek.IsPeeking(b.Id)) HousePeek.Clear();
            InfoPanelsToolkitUi.Show(_peek, canPeek);
            if (canPeek) UiToolkitRoot.SetOn(_peek, HousePeek.IsPeeking(b.Id));

            InfoPanelsToolkitUi.Show(_speed, uc);
            InfoPanelsToolkitUi.Show(_priority, uc);
            if (uc)
            {
                InfoPanelsToolkitUi.SetEnabledLook(_speed, god != null && god.Faith >= 10f);
                bool high = b.OrderedByGod;
                _priority.text = high ? "Пріоритет: високий" : "Зробити пріоритетною";
                UiToolkitRoot.SetOn(_priority, high);
            }
            bool up = CanUpgrade(b, out _);
            InfoPanelsToolkitUi.Show(_upgrade, up);
            if (up)
            {
                bool stone = b.Level >= 2;
                float price = stone ? 12f : 8f;
                _upgrade.text = (stone ? "Перебудувати на кам'яний будинок (" : "Перебудувати на дерев'яний будинок (") + price.ToString("0") + " віри)";
                InfoPanelsToolkitUi.SetEnabledLook(_upgrade, god != null && god.Faith >= price);
            }
            InfoPanelsToolkitUi.Show(_stoneHint, !uc && !up && b.Type == BuildingType.Hut && b.Level == 2);
        }

        // ---------------------------------------------------------------- «Зазирнути всередину»

        void TogglePeek()
        {
            var b = Current();
            if (b == null) return;
            if (HousePeek.IsPeeking(b.Id)) HousePeek.Clear();
            else if (HousePeek.CanPeek(b)) HousePeek.PeekBuildingId = b.Id;
            _next = 0f;
            _nextPeople = 0f;
        }

        // ---------------------------------------------------------------- «Хто всередині»

        float PlanetRadius()
        {
            var w = _settlements != null ? _settlements.World : null;
            return w != null && w.Data != null ? w.Data.Radius : 600f;
        }

        void AddPerson(VillagerData v)
        {
            if (v == null || !v.Alive || _people.Contains(v)) return;
            _people.Add(v);
        }

        /// <summary>Residents (the list of the building and everyone whose home it is) and the worker of a workshop.</summary>
        void CollectPeople(BuildingData b)
        {
            _people.Clear();
            for (int i = 0; i < b.Residents.Count; i++) AddPerson(_settlements.GetVillager(b.Residents[i]));
            var rt = _settlements.GetRuntime(b.SettlementId);
            if (rt != null)
                for (int i = 0; i < rt.Residents.Count; i++)
                {
                    var o = rt.Residents[i];
                    if (o != null && o.HomeBuildingId == b.Id) AddPerson(o);
                }
            if (b.WorkerId >= 0) AddPerson(_settlements.GetVillager(b.WorkerId));
        }

        static bool Asleep(VillagerData v) => v.Action == ActionType.Sleep && v.Phase == ActionPhase.Performing;

        /// <summary>
        /// Indoors the way the game decides it: asleep at home (VillagerView hides the sleeper: Sleep, Performing, a home),
        /// hiding at home (Flee ends at the home door) or the worker kept at this workshop (SettlementManager.TendBuilding).
        /// </summary>
        bool IsInside(VillagerData v, BuildingData b, out string info)
        {
            info = null;
            if (v.Carried || v.Possessed) return false;
            float R = PlanetRadius();
            bool performing = v.Phase == ActionPhase.Performing;
            if (v.HomeBuildingId == b.Id && performing)
            {
                if (v.Action == ActionType.Sleep) { info = "Вдома · " + ActionInfo.GetName(v.Action); return true; }
                Vector3 door = b.DoorPosition.sqrMagnitude > 0.5f ? b.DoorPosition : b.Position;
                if (v.Action == ActionType.Flee && SphericalMath.ArcDistance(v.Position, door, R) <= 2f) { info = "Ховається вдома"; return true; }
            }
            if (b.WorkerId == v.Id && SphericalMath.ArcDistance(v.Position, b.Position, R) <= BuildingCatalog.Footprint(b.Type) + 3f)
            {
                info = Asleep(v) ? "Усередині · " + ActionInfo.GetName(v.Action) : "Усередині · працює";
                return true;
            }
            return false;
        }

        /// <summary>Where a resident who is out is now, in a few words.</summary>
        string WhereIs(VillagerData v, BuildingData b)
        {
            if (v.Carried) return "у руці бога";
            if (v.Possessed) return "під вашим керуванням";
            if (v.SettlementId != b.SettlementId)
            {
                var other = _settlements.GetSettlement(v.SettlementId);
                return other != null ? "у поселенні «" + other.Name + "»" : "далеко звідси";
            }
            float R = PlanetRadius();
            bool home = b.Type == BuildingType.Hut;
            float dHome = SphericalMath.ArcDistance(v.Position, b.Position, R);
            if (dHome <= BuildingCatalog.Footprint(b.Type) + 3f) return home ? "біля дому" : "біля будівлі";
            var rt = _settlements.GetRuntime(b.SettlementId);
            if (rt != null)
            {
                if (v.Action == ActionType.Build && v.TargetBuildingId >= 0)
                {
                    var site = rt.GetBuilding(v.TargetBuildingId);
                    if (site != null) return "на будові «" + site.Name + "»";
                }
                var list = rt.Data.Buildings;
                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];
                    if (o != null && o != b && o.WorkerId == v.Id) return "у будівлі «" + o.Name + "»";
                }
                float dCamp = SphericalMath.ArcDistance(v.Position, rt.Camp, R);
                if (dCamp < 7f) return "біля вогнища";
                if (dCamp > rt.Radius * 1.5f) return "за межами поселення";
            }
            return "за " + Mathf.RoundToInt(dHome) + " м від " + (home ? "дому" : "будівлі");
        }

        void ClearRows(int buildingId)
        {
            _rows.Clear();
            _order.Clear();
            if (_peopleScroll != null) _peopleScroll.Clear();
            _rowsFor = buildingId;
        }

        void FillPeople(BuildingData b)
        {
            if (b == null || _settlements == null || _peopleScroll == null) return;
            if (_rowsFor != b.Id) ClearRows(b.Id);
            CollectPeople(b);

            // inside first, then the residents who are out (each group in the order of the residents list)
            _wantOrder.Clear();
            _peopleInside.Clear();
            int inside = 0;
            for (int i = 0; i < _people.Count; i++)
            {
                bool ins = IsInside(_people[i], b, out _);
                _peopleInside.Add(ins);
                if (ins) inside++;
            }
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < _people.Count; i++)
                    if (_peopleInside[i] == (pass == 0)) _wantOrder.Add(_people[i].Id);

            for (int i = 0; i < _people.Count; i++)
            {
                var v = _people[i];
                if (!_rows.TryGetValue(v.Id, out var row))
                {
                    row = CreateRow(v);
                    _rows[v.Id] = row;
                }
                UpdateRow(row, v, b);
            }

            // rows of people who left (moved out, died, the worker changed)
            _stale.Clear();
            foreach (var kv in _rows) if (!_wantOrder.Contains(kv.Key)) _stale.Add(kv.Key);
            for (int i = 0; i < _stale.Count; i++) _rows.Remove(_stale[i]);

            bool same = _order.Count == _wantOrder.Count && _stale.Count == 0;
            for (int i = 0; same && i < _order.Count; i++) same = _order[i] == _wantOrder[i];
            if (!same)
            {
                _peopleScroll.Clear();   // the rows are only re-attached in the new order, never rebuilt
                for (int i = 0; i < _wantOrder.Count; i++) _peopleScroll.Add(_rows[_wantOrder[i]].Box);
                _order.Clear();
                _order.AddRange(_wantOrder);
            }

            _peopleHead.text = inside > 0 ? "Хто всередині (" + inside + ")" : "Хто всередині";
            InfoPanelsToolkitUi.Show(_peopleEmpty, inside == 0);
            InfoPanelsToolkitUi.Show(_peopleScroll, _people.Count > 0);
            InfoPanelsToolkitUi.Show(_peopleBox, _people.Count > 0 || HousePeek.CanPeek(b));
        }

        PersonRow CreateRow(VillagerData v)
        {
            var r = new PersonRow { Id = v.Id };
            var box = new VisualElement();
            box.style.width = RowWidth;
            box.style.flexShrink = 0;
            box.style.marginBottom = 4;
            box.style.paddingLeft = box.style.paddingRight = 5;
            box.style.paddingTop = box.style.paddingBottom = 4;
            box.style.borderTopLeftRadius = box.style.borderTopRightRadius = box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = 6;
            var head = UiToolkitRoot.Row();
            head.style.alignItems = Align.FlexStart;
            r.Photo = new Image { scaleMode = ScaleMode.ScaleAndCrop };
            r.Photo.style.width = PhotoSize;
            r.Photo.style.height = PhotoSize;
            r.Photo.style.marginRight = 6;
            r.Photo.style.flexShrink = 0;
            r.Photo.style.borderTopLeftRadius = r.Photo.style.borderTopRightRadius = r.Photo.style.borderBottomLeftRadius = r.Photo.style.borderBottomRightRadius = 5;
            r.Photo.pickingMode = PickingMode.Ignore;
            SetPhoto(r, v, true);
            head.Add(r.Photo);
            var text = new VisualElement();
            text.style.width = RowWidth - 10f - PhotoSize - 8f;
            text.style.flexShrink = 0;
            r.Name = UiToolkitRoot.Label("", 14, null, true);
            r.Info = UiToolkitRoot.Label("", 12, UiToolkitRoot.TextDim);
            text.Add(r.Name);
            text.Add(r.Info);
            head.Add(text);
            box.Add(head);
            var buttons = UiToolkitRoot.Row();
            buttons.style.flexWrap = Wrap.Wrap;
            buttons.style.marginTop = 4;
            int id = v.Id;
            r.Card = Small("Картка", () => OpenCard(id));
            r.Wake = Small("Розбудити", () => WakeUp(id));
            r.Out = Small("Покликати надвір", () => CallOut(id));
            buttons.Add(r.Card);
            buttons.Add(r.Wake);
            buttons.Add(r.Out);
            box.Add(buttons);
            r.Box = box;
            return r;
        }

        static Button Small(string text, System.Action click)
        {
            var b = UiToolkitRoot.Button(text, null, click);
            b.style.height = 24;
            b.style.fontSize = 12;
            b.style.marginTop = 1;
            b.style.marginBottom = 1;
            b.style.paddingLeft = b.style.paddingRight = 6;
            return b;
        }

        /// <summary>The photograph from PortraitStudio when it is ready, the painted portrait until then.</summary>
        static void SetPhoto(PersonRow r, VillagerData v, bool first)
        {
            Texture tex = PortraitStudio.Get(v);
            if (tex != null)
            {
                if (r.Photo.image != tex) r.Photo.image = tex;
                r.HasPhoto = true;
                return;
            }
            if (!first && r.Photo.image != null) return;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            r.Photo.image = Icons.Portrait(v.Appearance, v.Gender == Gender.Female, (int)sp.StageOf(v.AgeYears), v.Sick);
            r.HasPhoto = false;
        }

        static void SetText(Label l, string text)
        {
            if (l.text != text) l.text = text;
        }

        void UpdateRow(PersonRow r, VillagerData v, BuildingData b)
        {
            bool inside = IsInside(v, b, out string info);
            bool resident = v.HomeBuildingId == b.Id || b.Residents.Contains(v.Id);
            SetText(r.Name, v.FullName + " · " + Mathf.FloorToInt(v.AgeYears) + " р." + (!resident && b.WorkerId == v.Id ? " · працівник" : ""));
            if (!inside)
            {
                string where = WhereIs(v, b);
                if (where.Length > 0) where = char.ToUpper(where[0]) + where.Substring(1);
                info = where + " · " + ActionInfo.GetName(v.Action) + (v.Phase == ActionPhase.Moving ? " (у дорозі)" : "");
            }
            SetText(r.Info, info ?? "");
            int look = inside ? 1 : 0;
            if (r.Look != look)
            {
                r.Look = look;
                r.Box.style.backgroundColor = inside ? InsideBg : OutsideBg;
                r.Box.style.opacity = inside ? 1f : 0.55f;   // residents who are out are greyed
                r.Info.style.color = inside ? InsideInfo : UiToolkitRoot.TextDim;
            }
            InfoPanelsToolkitUi.Show(r.Wake, inside && Asleep(v));
            InfoPanelsToolkitUi.Show(r.Out, inside);
            SetPhoto(r, v, false);
        }

        void OpenCard(int id)
        {
            if (_settlements == null || _interaction == null) return;
            var view = _settlements.GetView(id);
            if (view == null || view.Data == null || !view.Data.Alive) { _nextPeople = 0f; return; }
            _interaction.Select(view);   // the villager card opens (the building window closes, the peek ends)
        }

        /// <summary>«Розбудити»: an ordered rest (at least half an hour, VillagerBrain.Perform) so the next decision does not send
        /// the person straight back to bed; when the order is refused the sleep is just stopped (StopCurrent).</summary>
        void WakeUp(int id)
        {
            var v = _settlements != null ? _settlements.GetVillager(id) : null;
            if (v == null || !v.Alive || !Asleep(v) || v.Carried || v.Possessed) { _nextPeople = 0f; return; }
            bool female = v.Gender == Gender.Female;
            if (!_settlements.Command(v, ActionType.Rest, out _)) _settlements.Stop(v);
            bool tired = v.Need(NeedType.Sleep) < NeedInfo.Critical;
            Notifications.Post(v.FirstName + (female ? " прокинулася" : " прокинувся") +
                               (tired ? ", але ледве тримається на ногах" : ""));
            _nextPeople = 0f;
        }

        /// <summary>«Покликати надвір»: the god's move order to a spot a step in front of the door (side by side for several).</summary>
        void CallOut(int id)
        {
            var v = _settlements != null ? _settlements.GetVillager(id) : null;
            var b = Current();
            if (v == null || !v.Alive || b == null) { _nextPeople = 0f; return; }
            if (v.Carried || v.Possessed) { Notifications.Post(v.FirstName + " зараз не може вийти"); return; }
            float R = PlanetRadius();
            Vector3 center = b.Position.normalized;
            Vector3 door = b.DoorPosition.sqrMagnitude > 0.5f ? b.DoorPosition.normalized : center;
            Vector3 spot = SphericalMath.MoveTowards(door, center, -1.4f / R);   // negative: a step away from the walls
            int slot = Mathf.Max(0, _order.IndexOf(id));
            Vector3 side = SphericalMath.ProjectTangent(Vector3.Cross(door, center), spot, Vector3.forward);
            spot = SphericalMath.Rotate(spot, side, ((slot % 3) - 1) * 0.8f / R);
            var world = _settlements.World;
            if (world != null && world.Data != null && world.Data.IsWater(spot)) spot = door;
            bool ok = _settlements.GodOrderMove(v, spot) || _settlements.OrderMove(v, spot);
            bool female = v.Gender == Gender.Female;
            Notifications.Post(ok ? v.FirstName + (female ? " виходить" : " виходить") + " надвір" : v.FirstName + ": туди неможливо вийти");
            _nextPeople = 0f;
        }
    }

    /// <summary>Stage 26: small UI Toolkit helpers shared by the panels of this file.</summary>
    internal static class InfoPanelsToolkitUi
    {
        public static readonly Color SmallColor = new Color(0.70f, 0.75f, 0.80f);
        public static readonly Color HeaderColor = new Color(0.95f, 0.85f, 0.6f);

        public static void CenterTop(VisualElement win, float top)
        {
            win.style.left = new Length(50, LengthUnit.Percent);
            win.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0);
            win.style.top = top;
        }

        /// <summary>A wrapped label with an explicit width (text never collapses).</summary>
        public static Label Text(string text, int size, Color color, float width, bool bold = false)
        {
            var l = UiToolkitRoot.Label(text, size, color, bold);
            l.style.width = width;
            l.style.flexShrink = 0;
            return l;
        }

        public static VisualElement Spacer()
        {
            var e = new VisualElement();
            e.pickingMode = PickingMode.Ignore;
            e.style.flexGrow = 1;
            e.style.flexShrink = 1;
            return e;
        }

        public static void Show(VisualElement e, bool show)
        {
            if (e != null) e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public static void SetEnabledLook(VisualElement e, bool enabled)
        {
            e.SetEnabled(enabled);
            e.style.opacity = enabled ? 1f : 0.5f;
        }

        /// <summary>Label + bar row (the old UiStyles.BarRow): label 170 px, the bar fills the rest.</summary>
        public static VisualElement BarRow(string label, Color color, float width, out VisualElement fill)
        {
            var row = UiToolkitRoot.Row();
            row.style.width = width;
            row.style.flexShrink = 0;
            row.style.marginTop = 2;
            row.style.marginBottom = 2;
            var l = UiToolkitRoot.Label(label, 13, SmallColor);
            l.style.width = 170;
            l.style.flexShrink = 0;
            row.Add(l);
            var track = new VisualElement();
            track.pickingMode = PickingMode.Ignore;
            track.style.flexGrow = 1;
            track.style.flexShrink = 1;
            track.style.height = 12;
            track.style.backgroundColor = new Color(0f, 0f, 0f, 0.5f);
            fill = new VisualElement();
            fill.pickingMode = PickingMode.Ignore;
            fill.style.height = new Length(100, LengthUnit.Percent);
            fill.style.width = new Length(0, LengthUnit.Percent);
            fill.style.backgroundColor = color;
            track.Add(fill);
            row.Add(track);
            return row;
        }

        public static void SetBar(VisualElement fill, float value01)
        {
            if (fill != null) fill.style.width = new Length(Mathf.Clamp01(value01) * 100f, LengthUnit.Percent);
        }

        /// <summary>Hotkeys stay quiet while an IMGUI or a UI Toolkit text field has the keyboard.</summary>
        public static bool TypingInTextField()
        {
            if (GUIUtility.keyboardControl != 0) return true;
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            var panel = root != null ? root.panel : null;
            var fc = panel != null ? panel.focusController : null;
            var ve = fc != null ? fc.focusedElement as VisualElement : null;
            while (ve != null)
            {
                if (ve is TextField) return true;
                ve = ve.parent;
            }
            return false;
        }

        /// <summary>True when a GUI-space point (top-left origin, divided by UiScale) lies on a shown window.</summary>
        public static bool PointerOver(VisualElement win, Vector2 gui)
        {
            if (win == null || win.panel == null || win.style.display.value == DisplayStyle.None) return false;
            Vector2 p = RuntimePanelUtils.ScreenToPanel(win.panel, gui * UiScale.Factor);
            return win.worldBound.Contains(p);
        }
    }
}
