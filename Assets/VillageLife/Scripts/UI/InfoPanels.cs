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

        const float WinWidth = 1160f, WinHeight = 760f, ContentWidth = 1108f;
        const float TechButtonWidth = 152f;
        static readonly Color ResearchColor = new Color(0.55f, 0.75f, 1f);

        struct TechEdge51 { public TechId From, To; public VisualElement A, B, C; }
        readonly List<TechEdge51> _edges51 = new List<TechEdge51>();
        int _catTab52;
        VisualElement _treeCanvas52, _treeLines52;

        sealed class TechRow
        {
            public TechDef Def;
            public Button Button;
            public VisualElement Medallion, HeaderBar, BodyBar;
            public Image Icon, Lock;
            public Label NameLbl, State, EffectLbl;
        }

        SettlementManager _settlements;
        PlanetCamera _camera;
        public bool Visible;

        VisualElement _win, _body, _barRow, _barFill;
        VisualElement _hoverTip83;
        Label _hoverTitle83, _hoverStatus83, _hoverDesc83;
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
            if (Visible && !InfoPanelsToolkitUi.TypingInTextField() && InputService.Pressed(GameAction.Cancel)) { Visible = false; return; }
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
            // Stage 69 + 90: keep clear of the left Settlements HUD (0..314px) so title/text never overlap!
            _win.style.left = 322;
            _win.style.top = 56;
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

            // Stage 52: RimWorld-style categorized research tree with top category tabs & straight branching connectors
            var catTabs = new TabBar(new[] { "Усі", "Основи", "Господарство", "Будівництво", "Наука", "Військо й море" }, 0, i =>
            {
                _catTab52 = i;
                RebuildTreeCanvas52();
                Fill();
            });
            catTabs.style.marginTop = 4;
            catTabs.style.marginBottom = 4;
            _body.Add(catTabs);

            var scroll = new ScrollView(ScrollViewMode.VerticalAndHorizontal);
            // Stage 67: hide browser-style scrollbars on Tech Tree canvas too
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.style.flexGrow = 1;
            scroll.style.minHeight = 360;
            scroll.style.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 0.97f);
            scroll.style.borderTopWidth = scroll.style.borderBottomWidth = scroll.style.borderLeftWidth = scroll.style.borderRightWidth = 1;
            scroll.style.borderTopColor = scroll.style.borderBottomColor = scroll.style.borderLeftColor = scroll.style.borderRightColor = new Color(0.76f, 0.62f, 0.34f, 0.45f);
            scroll.style.borderTopLeftRadius = scroll.style.borderTopRightRadius = scroll.style.borderBottomLeftRadius = scroll.style.borderBottomRightRadius = 8;
            // Stage 67: clean panning — never sticks when clicking a tech card, requires real drag > 10px & live mouse button!
            bool panActive = false;
            Vector2 panStart = Vector2.zero, panScrollStart = Vector2.zero;
            scroll.RegisterCallback<PointerDownEvent>(e =>
            {
                bool onButton = e.target is Button || (e.target is VisualElement ve && ve.GetFirstAncestorOfType<Button>() != null);
                // LMB on a tech card selects/reads it without grabbing the canvas; RMB/MMB or LMB on empty background pans!
                if ((e.button == 0 && !onButton) || e.button == 1 || e.button == 2)
                {
                    panActive = true;
                    panStart = e.position;
                    panScrollStart = scroll.scrollOffset;
                }
                else panActive = false;
            }, TrickleDown.TrickleDown);
            scroll.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!panActive) return;
                if ((e.pressedButtons & 7) == 0) { panActive = false; return; }
                Vector2 delta = (Vector2)e.position - panStart;
                if (delta.sqrMagnitude > 64f)
                    scroll.scrollOffset = new Vector2(Mathf.Max(0f, panScrollStart.x - delta.x), Mathf.Max(0f, panScrollStart.y - delta.y));
            }, TrickleDown.TrickleDown);
            scroll.RegisterCallback<PointerUpEvent>(_ => panActive = false, TrickleDown.TrickleDown);
            scroll.RegisterCallback<PointerCancelEvent>(_ => panActive = false, TrickleDown.TrickleDown);
            scroll.RegisterCallback<PointerCaptureOutEvent>(_ => panActive = false, TrickleDown.TrickleDown);
            scroll.RegisterCallback<MouseUpEvent>(_ => panActive = false, TrickleDown.TrickleDown);
            scroll.RegisterCallback<PointerLeaveEvent>(_ => panActive = false);

            _treeCanvas52 = new VisualElement();
            _treeCanvas52.style.position = Position.Relative;
            _treeLines52 = new VisualElement();
            _treeLines52.style.position = Position.Absolute;
            _treeLines52.style.left = 0; _treeLines52.style.top = 0;
            _treeLines52.pickingMode = PickingMode.Ignore;
            _treeCanvas52.Add(_treeLines52);
            scroll.Add(_treeCanvas52);
            _body.Add(scroll);
            RebuildTreeCanvas52();

            // Stage 83: Floating Civ-style hover tooltip card
            _hoverTip83 = new VisualElement();
            _hoverTip83.pickingMode = PickingMode.Ignore;
            _hoverTip83.style.position = Position.Absolute;
            _hoverTip83.style.width = 330;
            _hoverTip83.style.paddingLeft = _hoverTip83.style.paddingRight = 14;
            _hoverTip83.style.paddingTop = _hoverTip83.style.paddingBottom = 11;
            _hoverTip83.style.backgroundColor = new Color(0.07f, 0.09f, 0.15f, 0.97f);
            _hoverTip83.style.borderTopWidth = _hoverTip83.style.borderBottomWidth = _hoverTip83.style.borderLeftWidth = _hoverTip83.style.borderRightWidth = 1;
            _hoverTip83.style.borderTopColor = _hoverTip83.style.borderBottomColor = _hoverTip83.style.borderLeftColor = _hoverTip83.style.borderRightColor = new Color(0.76f, 0.78f, 0.84f, 0.65f);
            _hoverTip83.style.borderTopLeftRadius = _hoverTip83.style.borderTopRightRadius = _hoverTip83.style.borderBottomLeftRadius = _hoverTip83.style.borderBottomRightRadius = 4;
            _hoverTip83.style.display = DisplayStyle.None;
            _hoverTitle83 = UiToolkitRoot.Label("", 14, new Color(0.98f, 0.92f, 0.74f), true);
            _hoverTitle83.style.unityTextAlign = TextAnchor.MiddleCenter;
            _hoverTitle83.pickingMode = PickingMode.Ignore;
            _hoverStatus83 = UiToolkitRoot.Label("", 11, new Color(0.76f, 0.84f, 0.96f));
            _hoverStatus83.style.unityTextAlign = TextAnchor.MiddleCenter;
            _hoverStatus83.style.marginTop = 2;
            _hoverStatus83.style.marginBottom = 8;
            _hoverStatus83.pickingMode = PickingMode.Ignore;
            var tipDiv = new VisualElement();
            tipDiv.pickingMode = PickingMode.Ignore;
            tipDiv.style.height = 1;
            tipDiv.style.marginBottom = 8;
            tipDiv.style.backgroundColor = new Color(0.78f, 0.66f, 0.36f, 0.35f);
            _hoverDesc83 = UiToolkitRoot.Label("", 12, new Color(0.90f, 0.93f, 0.97f));
            _hoverDesc83.style.whiteSpace = WhiteSpace.Normal;
            _hoverDesc83.pickingMode = PickingMode.Ignore;
            _hoverTip83.Add(_hoverTitle83);
            _hoverTip83.Add(_hoverStatus83);
            _hoverTip83.Add(tipDiv);
            _hoverTip83.Add(_hoverDesc83);
            _win.Add(_hoverTip83);

            // Stage 48: Selected technology details card (clicking any node shows full info + "Досліджувати" button)
            var detailBox = new VisualElement();
            detailBox.style.marginTop = 6;
            detailBox.style.paddingLeft = detailBox.style.paddingRight = 8;
            detailBox.style.paddingTop = detailBox.style.paddingBottom = 6;
            detailBox.style.backgroundColor = new Color(0.10f, 0.13f, 0.18f, 0.92f);
            detailBox.style.borderTopWidth = detailBox.style.borderBottomWidth = detailBox.style.borderLeftWidth = detailBox.style.borderRightWidth = 1;
            detailBox.style.borderTopColor = detailBox.style.borderBottomColor = detailBox.style.borderLeftColor = detailBox.style.borderRightColor = new Color(0.35f, 0.45f, 0.58f, 0.6f);
            detailBox.style.borderTopLeftRadius = detailBox.style.borderTopRightRadius = detailBox.style.borderBottomLeftRadius = detailBox.style.borderBottomRightRadius = 6;
            detailBox.style.flexShrink = 0;
            _detailTitle48 = InfoPanelsToolkitUi.Text("Натисніть на будь-яку технологію у дереві, щоб побачити деталі.", 14, InfoPanelsToolkitUi.HeaderColor, ContentWidth - 20f, true);
            _detailBody48 = InfoPanelsToolkitUi.Text("", 13, UiToolkitRoot.Text, ContentWidth - 20f);
            _detailResearchBtn48 = UiToolkitRoot.Button("Вивчати першою", null, OnResearchSelected48);
            _detailResearchBtn48.style.marginTop = 4;
            _detailResearchBtn48.style.display = DisplayStyle.None;
            detailBox.Add(_detailTitle48);
            detailBox.Add(_detailBody48);
            detailBox.Add(_detailResearchBtn48);
            _body.Add(detailBox);

            _bonuses = InfoPanelsToolkitUi.Text("", 12, InfoPanelsToolkitUi.SmallColor, ContentWidth - 12f);
            _bonuses.style.marginTop = 4;
            _body.Add(_bonuses);
            _win.Add(_body);

            _win.Add(InfoPanelsToolkitUi.Spacer());
            var close = UiToolkitRoot.Button("Закрити (T)", null, () => Visible = false);
            close.style.marginTop = 6;
            _win.Add(close);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        TechId? _selectedTech48;
        Label _detailTitle48, _detailBody48;
        Button _detailResearchBtn48;

        static int TechCategory52(TechId id)
        {
            switch (id)
            {
                case TechId.Gathering: case TechId.Fishing: case TechId.StoneTools: case TechId.Cooking: case TechId.Pottery: case TechId.Weaving: case TechId.Medicine: case TechId.Herbalism: return 1; // Основи
                case TechId.Farming: case TechId.Hunting: case TechId.Taming: case TechId.Herding: case TechId.Irrigation: case TechId.Beekeeping: case TechId.Winemaking: case TechId.Baking: case TechId.Cheesemaking: case TechId.Smoking: case TechId.Orchards: case TechId.Floriculture: case TechId.HorseRiding: case TechId.Carts: return 2; // Господарство
                case TechId.Construction: case TechId.Storage: case TechId.Wells: case TechId.Architecture: case TechId.Masonry: case TechId.Bronze: case TechId.Iron: case TechId.Wheel: case TechId.Brickmaking: case TechId.Glassmaking: case TechId.Steelmaking: case TechId.ConcreteTech: case TechId.UrbanPlanning: return 3; // Будівництво
                case TechId.Writing: case TechId.Mathematics: case TechId.Astronomy: case TechId.Philosophy: case TechId.Currency: case TechId.Diplomacy: case TechId.Law: case TechId.Cartography: return 4; // Наука
                default: return 5; // Військо й море (Defense, Weaponry, Armor, Shipbuilding, etc.)
            }
        }

        void RebuildTreeCanvas52()
        {
            if (_treeCanvas52 == null || _treeLines52 == null) return;
            _treeCanvas52.Clear();
            _treeLines52.Clear();
            _treeCanvas52.Add(_treeLines52);
            _rows.Clear();
            _edges51.Clear();

            // Stage 83: Civilization-style spacious horizontal banner cards + orthogonal stepped connector pipes
            const float nodeW = 228f, nodeH = 56f, colGap = 54f, rowGap = 14f, topPad = 38f, leftPad = 24f;
            var filtered = new List<TechDef>();
            foreach (var d in TechTree.Defs)
                if (_catTab52 == 0 || TechCategory52(d.Id) == _catTab52) filtered.Add(d);

            var tierList = new List<int>();
            foreach (var d in filtered) if (!tierList.Contains(d.Tier)) tierList.Add(d.Tier);
            tierList.Sort();

            var nodePos = new Dictionary<TechId, Vector2>();
            float maxY = 300f;
            for (int ci = 0; ci < tierList.Count; ci++)
            {
                int tier = tierList[ci];
                float colX = leftPad + ci * (nodeW + colGap);

                // Subtle Era/Tier header label at top of each column
                var tierHdr = UiToolkitRoot.Label(Loc.T("ЕПОХА ", "ERA ") + ToRoman83(tier + 1), 11, new Color(0.84f, 0.72f, 0.44f, 0.78f), true);
                tierHdr.pickingMode = PickingMode.Ignore;
                tierHdr.style.position = Position.Absolute;
                tierHdr.style.left = colX + 8f;
                tierHdr.style.top = 10f;
                tierHdr.style.width = nodeW - 16f;
                tierHdr.style.borderBottomWidth = 1;
                tierHdr.style.borderBottomColor = new Color(0.84f, 0.72f, 0.44f, 0.22f);
                tierHdr.style.paddingBottom = 3;
                _treeCanvas52.Add(tierHdr);

                var colDefs = new List<TechDef>();
                foreach (var d in filtered) if (d.Tier == tier) colDefs.Add(d);
                colDefs.Sort((a, b) =>
                {
                    float ya = AvgParentY52(a, nodePos), yb = AvgParentY52(b, nodePos);
                    return ya.CompareTo(yb);
                });
                for (int ri = 0; ri < colDefs.Count; ri++)
                {
                    var d = colDefs[ri];
                    float y = topPad + ri * (nodeH + rowGap);
                    nodePos[d.Id] = new Vector2(colX, y);
                    var el = BuildRow(d);
                    el.style.position = Position.Absolute;
                    el.style.left = colX;
                    el.style.top = y;
                    el.style.width = nodeW;
                    el.style.height = nodeH;
                    _treeCanvas52.Add(el);
                    if (y + nodeH + 28f > maxY) maxY = y + nodeH + 28f;
                }
            }
            float totalW = leftPad * 2f + Mathf.Max(1, tierList.Count) * (nodeW + colGap);
            _treeCanvas52.style.width = totalW;
            _treeCanvas52.style.height = maxY;
            _treeLines52.style.width = totalW;
            _treeLines52.style.height = maxY;

            // Stage 83: Orthogonal Civ-style stepped connector pipes (horizontal -> 90-deg vertical -> horizontal)
            Color lineCol = new Color(0.56f, 0.60f, 0.66f, 0.55f);
            foreach (var d in filtered)
            {
                if (d.Requires == null || !nodePos.TryGetValue(d.Id, out var to)) continue;
                float x2 = to.x;
                float y2 = to.y + nodeH * 0.5f;
                for (int ri = 0; ri < d.Requires.Length; ri++)
                {
                    if (!nodePos.TryGetValue(d.Requires[ri], out var from)) continue;
                    float x1 = from.x + nodeW;
                    float y1 = from.y + nodeH * 0.5f;
                    // Stagger vertical pipe slightly per child index to keep parallel branches readable
                    float midX = x1 + Mathf.Clamp((x2 - x1) * 0.5f, 16f, colGap * 0.55f);
                    var segA = AddTreeLine49(_treeLines52, x1, y1, midX, y1, lineCol);
                    var segB = Mathf.Abs(y2 - y1) > 1f ? AddTreeLine49(_treeLines52, midX, y1, midX, y2, lineCol) : null;
                    var segC = AddTreeLine49(_treeLines52, midX, y2, x2, y2, lineCol);
                    _edges51.Add(new TechEdge51 { From = d.Requires[ri], To = d.Id, A = segA, B = segB, C = segC });
                }
            }
        }

        static string ToRoman83(int n)
        {
            string[] r = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII", "XIII", "XIV", "XV" };
            return n >= 1 && n <= r.Length ? r[n - 1] : n.ToString();
        }

        static float AvgParentY52(TechDef d, Dictionary<TechId, Vector2> pos)
        {
            if (d.Requires == null || d.Requires.Length == 0) return 0f;
            float sum = 0f; int n = 0;
            for (int i = 0; i < d.Requires.Length; i++)
                if (pos.TryGetValue(d.Requires[i], out var p)) { sum += p.y; n++; }
            return n > 0 ? sum / n : 9999f;
        }

        static VisualElement AddStraightLine52(VisualElement parent, float x0, float y0, float x1, float y1, Color color)
        {
            float dx = x1 - x0, dy = y1 - y0;
            float len = Mathf.Sqrt(dx * dx + dy * dy);
            float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            var seg = new VisualElement();
            seg.pickingMode = PickingMode.Ignore;
            seg.style.position = Position.Absolute;
            seg.style.left = (x0 + x1) * 0.5f - len * 0.5f;
            seg.style.top = (y0 + y1) * 0.5f - 1f;
            seg.style.width = Mathf.Max(2f, len);
            seg.style.height = 2f;
            seg.style.backgroundColor = color;
            seg.style.rotate = new Rotate(new Angle(ang, AngleUnit.Degree));
            parent.Add(seg);
            return seg;
        }

        static VisualElement AddTreeLine49(VisualElement parent, float x0, float y0, float x1, float y1, Color color)
        {
            var seg = new VisualElement();
            seg.pickingMode = PickingMode.Ignore;
            seg.style.position = Position.Absolute;
            float left = Mathf.Min(x0, x1);
            float top = Mathf.Min(y0, y1);
            float w = Mathf.Max(2f, Mathf.Abs(x1 - x0));
            float h = Mathf.Max(2f, Mathf.Abs(y1 - y0));
            seg.style.left = left;
            seg.style.top = top;
            seg.style.width = w;
            seg.style.height = h;
            seg.style.backgroundColor = color;
            parent.Add(seg);
            return seg;
        }

        VisualElement BuildRow(TechDef d)
        {
            var r = new TechRow { Def = d };
            var id = d.Id;
            r.Button = UiToolkitRoot.Button("", null, () => OnTechClicked(id));
            r.Button.style.width = 228;
            r.Button.style.height = 56;
            r.Button.style.flexDirection = FlexDirection.Row;
            r.Button.style.alignItems = Align.Center;
            r.Button.style.justifyContent = Justify.FlexStart;
            r.Button.style.paddingLeft = 6;
            r.Button.style.paddingRight = 6;
            r.Button.style.paddingTop = 0;
            r.Button.style.paddingBottom = 0;
            r.Button.style.borderTopLeftRadius = 26;
            r.Button.style.borderBottomLeftRadius = 26;
            r.Button.style.borderTopRightRadius = 6;
            r.Button.style.borderBottomRightRadius = 6;
            r.Button.style.overflow = Overflow.Hidden;

            // Left circular medallion (Civ-style metallic ring around the tech icon)
            r.Medallion = new VisualElement();
            r.Medallion.pickingMode = PickingMode.Ignore;
            r.Medallion.style.width = 44;
            r.Medallion.style.height = 44;
            r.Medallion.style.flexShrink = 0;
            r.Medallion.style.marginRight = 8;
            r.Medallion.style.alignItems = Align.Center;
            r.Medallion.style.justifyContent = Justify.Center;
            r.Medallion.style.borderTopLeftRadius = r.Medallion.style.borderTopRightRadius = r.Medallion.style.borderBottomLeftRadius = r.Medallion.style.borderBottomRightRadius = 22;
            r.Medallion.style.borderTopWidth = r.Medallion.style.borderBottomWidth = r.Medallion.style.borderLeftWidth = r.Medallion.style.borderRightWidth = 2;
            r.Medallion.style.backgroundColor = new Color(0.08f, 0.10f, 0.15f, 0.96f);

            r.Icon = UiToolkitRoot.Icon(PowerLocks.IconOf(d.Id), 24);
            r.Icon.pickingMode = PickingMode.Ignore;
            r.Medallion.Add(r.Icon);
            r.Button.Add(r.Medallion);

            // Right stacked content: top title/status strip + bottom effect preview strip
            var rightCol = new VisualElement();
            rightCol.pickingMode = PickingMode.Ignore;
            rightCol.style.flexDirection = FlexDirection.Column;
            rightCol.style.flexGrow = 1;
            rightCol.style.flexShrink = 1;
            rightCol.style.height = 50;
            rightCol.style.justifyContent = Justify.Center;
            rightCol.style.overflow = Overflow.Hidden;

            r.HeaderBar = new VisualElement();
            r.HeaderBar.pickingMode = PickingMode.Ignore;
            r.HeaderBar.style.flexDirection = FlexDirection.Row;
            r.HeaderBar.style.alignItems = Align.Center;
            r.HeaderBar.style.justifyContent = Justify.SpaceBetween;
            r.HeaderBar.style.paddingBottom = 3;
            r.HeaderBar.style.marginBottom = 3;
            r.HeaderBar.style.borderBottomWidth = 1;
            r.HeaderBar.style.borderBottomColor = new Color(0.85f, 0.72f, 0.42f, 0.28f);

            r.NameLbl = UiToolkitRoot.Label(d.Name, 12, new Color(0.98f, 0.95f, 0.86f), true);
            r.NameLbl.pickingMode = PickingMode.Ignore;
            r.NameLbl.style.whiteSpace = WhiteSpace.NoWrap;
            r.NameLbl.style.flexShrink = 1;
            r.NameLbl.style.overflow = Overflow.Hidden;
            r.NameLbl.style.textOverflow = TextOverflow.Ellipsis;

            r.State = UiToolkitRoot.Label("", 10, new Color(0.96f, 0.84f, 0.48f), true);
            r.State.pickingMode = PickingMode.Ignore;
            r.State.style.whiteSpace = WhiteSpace.NoWrap;
            r.State.style.flexShrink = 0;
            r.State.style.marginLeft = 4;

            r.HeaderBar.Add(r.NameLbl);
            r.HeaderBar.Add(r.State);

            r.BodyBar = new VisualElement();
            r.BodyBar.pickingMode = PickingMode.Ignore;
            r.BodyBar.style.flexDirection = FlexDirection.Row;
            r.BodyBar.style.alignItems = Align.Center;
            r.BodyBar.style.overflow = Overflow.Hidden;

            r.EffectLbl = UiToolkitRoot.Label(d.Effect, 10, new Color(0.82f, 0.86f, 0.92f));
            r.EffectLbl.pickingMode = PickingMode.Ignore;
            r.EffectLbl.style.whiteSpace = WhiteSpace.NoWrap;
            r.EffectLbl.style.flexShrink = 1;
            r.EffectLbl.style.overflow = Overflow.Hidden;
            r.EffectLbl.style.textOverflow = TextOverflow.Ellipsis;
            r.BodyBar.Add(r.EffectLbl);

            rightCol.Add(r.HeaderBar);
            rightCol.Add(r.BodyBar);
            r.Button.Add(rightCol);

            r.Lock = UiToolkitRoot.Icon("lock", 12);
            r.Lock.pickingMode = PickingMode.Ignore;
            r.Lock.style.position = Position.Absolute;
            r.Lock.style.left = 34;
            r.Lock.style.bottom = 5;
            r.Button.Add(r.Lock);

            // Stage 83: Hover shows Civ-style floating detail card right over the tree
            r.Button.RegisterCallback<MouseEnterEvent>(evt => ShowHoverTip83(d, evt.mousePosition));
            r.Button.RegisterCallback<MouseMoveEvent>(evt => PositionHoverTip83(evt.mousePosition));
            r.Button.RegisterCallback<MouseLeaveEvent>(_ => { if (_hoverTip83 != null) _hoverTip83.style.display = DisplayStyle.None; });

            _rows.Add(r);
            return r.Button;
        }

        void ShowHoverTip83(TechDef d, Vector2 mousePos)
        {
            if (_hoverTip83 == null || d == null || _current == null) return;
            bool has = TechTree.Has(_current, d.Id);
            bool avail = TechTree.Available(_current, d.Id);
            bool active = _current.Researching == (int)d.Id;
            _hoverTitle83.text = Loc.Tr(d.Name).ToUpperInvariant();
            if (has)
            {
                _hoverStatus83.text = Loc.T("[Досліджено]", "[Researched]");
                _hoverStatus83.style.color = new Color(0.96f, 0.82f, 0.42f);
            }
            else if (active)
            {
                int pct = Mathf.Clamp(Mathf.RoundToInt((_current.ResearchPoints / Mathf.Max(1f, d.Cost)) * 100f), 0, 100);
                _hoverStatus83.text = Loc.T("[Вивчається: " + pct + "%]", "[Research In Progress: " + pct + "%]");
                _hoverStatus83.style.color = new Color(1.0f, 0.86f, 0.36f);
            }
            else if (avail)
            {
                _hoverStatus83.text = Loc.T("[Доступно · " + d.Cost.ToString("0") + " знань]", "[Available · " + d.Cost.ToString("0") + " knowledge]");
                _hoverStatus83.style.color = new Color(0.55f, 0.84f, 1.0f);
            }
            else
            {
                _hoverStatus83.text = Loc.T("[Заблоковано · " + d.Cost.ToString("0") + " знань]", "[Locked · " + d.Cost.ToString("0") + " knowledge]");
                _hoverStatus83.style.color = new Color(0.68f, 0.72f, 0.78f);
            }
            string req = "";
            if (d.Requires != null)
            {
                for (int i = 0; i < d.Requires.Length; i++)
                {
                    var rd = TechTree.Get(d.Requires[i]);
                    if (rd != null) req += (req.Length > 0 ? ", " : "") + Loc.Tr(rd.Name) + (TechTree.Has(_current, rd.Id) ? " ✓" : "");
                }
            }
            _hoverDesc83.text = Loc.Tr(d.Description) + "\n\n" + Loc.T("Ефект: ", "Effect: ") + Loc.Tr(d.Effect)
                + (req.Length > 0 ? "\n" + Loc.T("Потрібно: ", "Requires: ") + req : "");
            _hoverTip83.style.display = DisplayStyle.Flex;
            PositionHoverTip83(mousePos);
        }

        void PositionHoverTip83(Vector2 mousePos)
        {
            if (_hoverTip83 == null || _win == null) return;
            Vector2 local = _win.WorldToLocal(mousePos);
            float tx = local.x + 18f;
            float ty = local.y + 16f;
            float maxW = _win.resolvedStyle.width > 100f ? _win.resolvedStyle.width : WinWidth;
            float maxH = _win.resolvedStyle.height > 100f ? _win.resolvedStyle.height : WinHeight;
            if (tx + 340f > maxW) tx = Mathf.Max(12f, local.x - 348f);
            if (ty + 170f > maxH) ty = Mathf.Max(42f, local.y - 165f);
            _hoverTip83.style.left = tx;
            _hoverTip83.style.top = ty;
        }

        void OnTechClicked(TechId id)
        {
            _selectedTech48 = id;
            _next = 0f;
            FillDetail48();
            // Stage 51: highlight incoming prerequisite lines (cyan) and outgoing unlocked lines (gold) for selected tech
            Color dimCol = _selectedTech48.HasValue ? new Color(0.45f, 0.55f, 0.68f, 0.14f) : new Color(0.58f, 0.74f, 0.90f, 0.36f);
            Color inCol = new Color(0.32f, 0.88f, 1.0f, 0.95f);
            Color outCol = new Color(1.0f, 0.82f, 0.25f, 0.95f);
            for (int ei = 0; ei < _edges51.Count; ei++)
            {
                var e = _edges51[ei];
                Color col = dimCol;
                if (_selectedTech48.HasValue)
                {
                    if (e.To == _selectedTech48.Value) col = inCol;
                    else if (e.From == _selectedTech48.Value) col = outCol;
                }
                if (e.A != null) e.A.style.backgroundColor = col;
                if (e.B != null) e.B.style.backgroundColor = col;
                if (e.C != null) e.C.style.backgroundColor = col;
            }
        }

        void OnResearchSelected48()
        {
            if (!_selectedTech48.HasValue || _current == null || _settlements == null) return;
            var id = _selectedTech48.Value;
            if (TechTree.Has(_current, id) || !TechTree.Available(_current, id)) return;
            _settlements.SetResearch(_current, id);
            _next = 0f;
            FillDetail48();
            // Stage 51: highlight incoming prerequisite lines (cyan) and outgoing unlocked lines (gold) for selected tech
            Color dimCol = _selectedTech48.HasValue ? new Color(0.45f, 0.55f, 0.68f, 0.14f) : new Color(0.58f, 0.74f, 0.90f, 0.36f);
            Color inCol = new Color(0.32f, 0.88f, 1.0f, 0.95f);
            Color outCol = new Color(1.0f, 0.82f, 0.25f, 0.95f);
            for (int ei = 0; ei < _edges51.Count; ei++)
            {
                var e = _edges51[ei];
                Color col = dimCol;
                if (_selectedTech48.HasValue)
                {
                    if (e.To == _selectedTech48.Value) col = inCol;
                    else if (e.From == _selectedTech48.Value) col = outCol;
                }
                if (e.A != null) e.A.style.backgroundColor = col;
                if (e.B != null) e.B.style.backgroundColor = col;
                if (e.C != null) e.C.style.backgroundColor = col;
            }
        }

        void FillDetail48()
        {
            if (_detailTitle48 == null || _current == null || !_selectedTech48.HasValue) return;
            var d = TechTree.Get(_selectedTech48.Value);
            if (d == null) return;
            bool has = TechTree.Has(_current, d.Id);
            bool avail = TechTree.Available(_current, d.Id);
            bool active = _current.Researching == (int)d.Id;
            string req = "";
            if (d.Requires != null)
                foreach (var q in d.Requires)
                {
                    var rd = TechTree.Get(q);
                    if (rd != null) req += (req.Length > 0 ? ", " : "") + rd.Name + (TechTree.Has(_current, q) ? " √" : "");
                }
            string status = has ? "ВІДКРИТО √" : active ? "ВИВЧАЄТЬСЯ ЗАРАЗ" : avail ? "ДОСТУПНО (" + d.Cost.ToString("0") + " знань)" : "ЗАБЛОКОВАНО (" + d.Cost.ToString("0") + " знань)";
            _detailTitle48.text = d.Name + "  ·  " + status;
            _detailBody48.text = d.Description + "\nЕфект: " + d.Effect + (req.Length > 0 ? "\nПотрібні гілки: " + req : "\nБазова технологія (гілка 1)");
            InfoPanelsToolkitUi.Show(_detailResearchBtn48, avail && !has && !active);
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
                int pct83 = active ? Mathf.Clamp(Mathf.RoundToInt((s.ResearchPoints / Mathf.Max(1f, d.Cost)) * 100f), 0, 100) : 0;
                string state = has ? "✓" : active ? pct83 + "%" : avail ? d.Cost.ToString("0") : "";
                r.State.text = state;
                r.State.style.color = has ? new Color(1.0f, 0.88f, 0.48f) : active ? new Color(1.0f, 0.92f, 0.55f) : new Color(0.75f, 0.86f, 0.98f);
                bool locked = !has && !avail;
                bool sel = _selectedTech48.HasValue && _selectedTech48.Value == d.Id;

                // Stage 83: Civilization-style metallic bronze-gold (researched), radiant amber (active), royal slate (available), charcoal (locked)
                Color bg = has ? new Color(0.36f, 0.26f, 0.11f, 0.96f)
                         : active ? new Color(0.46f, 0.30f, 0.08f, 0.98f)
                         : avail ? new Color(0.13f, 0.19f, 0.30f, 0.96f)
                         : new Color(0.12f, 0.13f, 0.16f, 0.92f);
                Color border = sel ? new Color(1.0f, 0.90f, 0.45f, 1f)
                             : has ? new Color(0.84f, 0.66f, 0.30f, 0.92f)
                             : active ? new Color(1.0f, 0.82f, 0.34f, 0.98f)
                             : avail ? new Color(0.56f, 0.68f, 0.84f, 0.78f)
                             : new Color(0.30f, 0.33f, 0.38f, 0.65f);
                Color ringCol = has ? new Color(0.92f, 0.76f, 0.38f, 0.98f)
                              : active ? new Color(1.0f, 0.86f, 0.44f, 1f)
                              : avail ? new Color(0.68f, 0.78f, 0.90f, 0.88f)
                              : new Color(0.36f, 0.39f, 0.44f, 0.72f);

                r.Button.style.backgroundColor = bg;
                r.Button.style.borderTopWidth = r.Button.style.borderBottomWidth = r.Button.style.borderLeftWidth = r.Button.style.borderRightWidth = (sel || active) ? 2 : 1;
                r.Button.style.borderTopColor = r.Button.style.borderBottomColor = r.Button.style.borderLeftColor = r.Button.style.borderRightColor = border;
                r.Button.style.opacity = locked ? 0.76f : 1f;
                if (r.Medallion != null)
                {
                    r.Medallion.style.borderTopColor = r.Medallion.style.borderBottomColor = r.Medallion.style.borderLeftColor = r.Medallion.style.borderRightColor = ringCol;
                    r.Medallion.style.backgroundColor = has || active ? new Color(0.16f, 0.11f, 0.05f, 0.98f) : new Color(0.08f, 0.10f, 0.15f, 0.96f);
                }
                if (r.NameLbl != null)
                    r.NameLbl.style.color = locked ? new Color(0.68f, 0.72f, 0.78f) : new Color(0.99f, 0.96f, 0.88f);
                r.Icon.tintColor = locked ? new Color(0.55f, 0.58f, 0.64f, 0.58f) : Color.white;
                InfoPanelsToolkitUi.Show(r.Lock, locked);
            }
            FillDetail48();
            // Stage 83: Civ-style golden unlocked paths + silver locked paths (cyan/gold highlight on selection)
            Color unlockedLine = new Color(0.84f, 0.68f, 0.34f, 0.78f);
            Color lockedLine = new Color(0.46f, 0.50f, 0.58f, 0.38f);
            Color dimCol = new Color(0.42f, 0.46f, 0.54f, 0.16f);
            Color inCol = new Color(0.32f, 0.88f, 1.0f, 0.98f);
            Color outCol = new Color(1.0f, 0.84f, 0.30f, 0.98f);
            for (int ei = 0; ei < _edges51.Count; ei++)
            {
                var e = _edges51[ei];
                Color col;
                if (_selectedTech48.HasValue)
                {
                    col = e.To == _selectedTech48.Value ? inCol : e.From == _selectedTech48.Value ? outCol : dimCol;
                }
                else
                {
                    col = TechTree.Has(s, e.From) ? unlockedLine : lockedLine;
                }
                if (e.A != null) e.A.style.backgroundColor = col;
                if (e.B != null) e.B.style.backgroundColor = col;
                if (e.C != null) e.C.style.backgroundColor = col;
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
            if (Visible && !InfoPanelsToolkitUi.TypingInTextField() && InputService.Pressed(GameAction.Cancel)) { Visible = false; return; }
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
            _win = UiToolkitRoot.Window("Літопис і пам'ять", () => Visible = false, WinWidth);
            InfoPanelsToolkitUi.CenterTop(_win, 70f);
            _win.style.height = WinHeight;
            // Stage 50: unified Chronicle bar linking Events, Memorial Statues & Missing People in one hub
            var nav = UiToolkitRoot.Row();
            nav.style.marginBottom = 6;
            var bEvents = UiToolkitRoot.Button("Події", null, () => { StatuePanel.Close(); if (MissingPanel.IsOpen) MissingPanel.Toggle(); });
            var bStatues = UiToolkitRoot.Button("Статуї пам'яті", null, () => { Visible = false; StatuePanel.OpenList(); });
            var bMissing = UiToolkitRoot.Button("Зниклі люди", null, () => { Visible = false; if (!MissingPanel.IsOpen) MissingPanel.Toggle(); });
            bEvents.style.marginRight = 6;
            bStatues.style.marginRight = 6;
            nav.Add(bEvents);
            nav.Add(bStatues);
            nav.Add(bMissing);
            _win.Add(nav);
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
                var link = InfoPanelsToolkitUi.Text("● День " + e.Day + ": " + e.Text, 13, InfoPanelsToolkitUi.SmallColor, ContentWidth - 12f);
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
        Label _title, _describe, _stoneHint, _peopleHead, _peopleEmpty, _helpHeader, _cosmicInfo89, _workplaceInfo92;
        Button _speed, _priority, _upgrade, _peek, _cosmicBtn89, _spaceportBtn90, _workplacePauseBtn92;
        readonly List<VillagerData> _wpWorkers92 = new List<VillagerData>(4);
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
            _visible = !MainMenuPanel.IsBlocking && !VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife && view != null && view.Data != null && _settlements != null &&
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

            _helpHeader = InfoPanelsToolkitUi.Text("Допомога бога", 15, InfoPanelsToolkitUi.HeaderColor, ContentWidth, true);
            _helpHeader.style.marginTop = 8;
            _helpHeader.style.marginBottom = 2;
            _win.Add(_helpHeader);
            _speed = UiToolkitRoot.Button("Прискорити будову (10 віри)", null, SpeedUp);
            _speed.style.marginBottom = 3;
            _win.Add(_speed);
            _priority = UiToolkitRoot.Button("Зробити пріоритетною", null, TogglePriority);
            _priority.style.marginBottom = 3;
            _win.Add(_priority);
            _upgrade = UiToolkitRoot.Button("", null, Upgrade);
            _upgrade.style.marginBottom = 3;
            _upgrade.style.whiteSpace = WhiteSpace.Normal;
            _upgrade.style.height = StyleKeyword.Auto;
            _upgrade.style.minHeight = 28;
            _win.Add(_upgrade);
            _stoneHint = InfoPanelsToolkitUi.Text("Кам'яний будинок відкриє технологія «Кам'яна кладка».", 13, InfoPanelsToolkitUi.SmallColor, ContentWidth);
            _win.Add(_stoneHint);

            // Stage 89: Cosmic building upgrade using planetary exotic resources
            _cosmicInfo89 = InfoPanelsToolkitUi.Text("", 13, new Color(0.58f, 0.90f, 1f), ContentWidth);
            _cosmicInfo89.style.marginTop = 6;
            _win.Add(_cosmicInfo89);
            _cosmicBtn89 = UiToolkitRoot.Button("Космічний апгрейд", null, CosmicUpgrade89);
            _cosmicBtn89.style.marginTop = 3;
            _cosmicBtn89.style.marginBottom = 3;
            _cosmicBtn89.style.whiteSpace = WhiteSpace.Normal;
            _cosmicBtn89.style.height = StyleKeyword.Auto;
            _cosmicBtn89.style.minHeight = 28;
            _win.Add(_cosmicBtn89);

            // Stage 92: Living Workplace status & God pause/resume control
            _workplaceInfo92 = InfoPanelsToolkitUi.Text("", 13, new Color(0.95f, 0.88f, 0.64f), ContentWidth);
            _workplaceInfo92.style.marginTop = 6;
            _win.Add(_workplaceInfo92);
            _workplacePauseBtn92 = UiToolkitRoot.Button("", null, () =>
            {
                var curB = Current();
                if (curB != null) { curB.WorkPaused92 = !curB.WorkPaused92; _next = 0f; }
            });
            _workplacePauseBtn92.style.marginTop = 3;
            _workplacePauseBtn92.style.marginBottom = 4;
            _win.Add(_workplacePauseBtn92);

            // Stage 90: Spaceport Mission Control button
            _spaceportBtn90 = UiToolkitRoot.Button("✦ Керування польотами (Космодром)", null, () =>
            {
                var curB = Current();
                if (curB != null) SpaceportMissionPanel90.Instance?.OpenForSettlement90(curB.SettlementId);
            });
            _spaceportBtn90.style.marginTop = 4;
            _spaceportBtn90.style.marginBottom = 4;
            _win.Add(_spaceportBtn90);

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

        /// <summary>Stage 68: clear purpose description displayed when clicking any building.</summary>
        static string BuildingPurpose68(BuildingType t)
        {
            switch (t)
            {
                case BuildingType.Hut: return "Житло для сімей і мешканців (дає ліжка, захист від негоди та місце для росту родини).";
                case BuildingType.Storehouse: return "Головний склад їжі, деревини, каменю та запасів поселення.";
                case BuildingType.Farm: return "Поле для вирощування зерна та овочів (головне джерело їжі).";
                case BuildingType.Greenhouse: return "Теплиця: вирощує свіжі овочі та їжу цілий рік, навіть лютої зими.";
                case BuildingType.Well: return "Колодязь: джерело чистої питної води просто в селі.";
                case BuildingType.Pen: return "Загін для свійської худоби (корів, овець, кіз).";
                case BuildingType.Watchtower: return "Вартова вежа: чатовий стежить за околицями й відлякує хижаків та ворогів.";
                case BuildingType.Workshop: return "Майстерня: виготовляє знаряддя, обладунки й пришвидшує працю поселення.";
                case BuildingType.Granary: return "Комора: зберігає врожай, їжа псується значно повільніше.";
                case BuildingType.Shrine: return "Церква: щодня приносить віру, місце молитов і духовного зміцнення.";
                case BuildingType.Smithy: return "Кузня: кує металеві знаряддя й зброю, підвищує ефективність праці.";
                case BuildingType.Tavern: return "Корчма: місце відпочинку й спілкування, підвищує щастя мешканців.";
                case BuildingType.Barn: return "Хлів: утримує й розводить свійську худобу.";
                case BuildingType.Windmill: return "Вітряк: перемелює зерно на борошно для пекарні.";
                case BuildingType.Watermill: return "Водяний млин: швидко перемелює зерно на борошно силою води.";
                case BuildingType.Bakery: return "Пекарня: випікає ситний хліб із борошна.";
                case BuildingType.Dairy: return "Сироварня: переробляє молоко на сир і масло тривалого зберігання.";
                case BuildingType.Smokehouse: return "Коптильня: коптить м'ясо й рибу на зиму.";
                case BuildingType.Apiary: return "Пасіка: дає мед, віск і запилює сусідні поля (+врожай).";
                case BuildingType.Pantry: return "Сушарня й варильня: заготовляє сухофрукти й варення на зиму.";
                case BuildingType.Winery: return "Виноробня: виготовляє цінне вино для свят і торгівлі.";
                case BuildingType.School: return "Школа: навчає дітей грамоти, прискорює відкриття нових технологій.";
                case BuildingType.Garden: return "Фруктовий сад: ростуть плодові дерева, що дають щорічний урожай.";
                case BuildingType.Coop: return "Курник: розведення свійської птиці для яєць і м'яса.";
                case BuildingType.Castle: return "Замок: укріплена резиденція правителя та символ могутності.";
                case BuildingType.ClayPit: return "Глиняний кар'єр: видобуток глини для цегельні.";
                case BuildingType.Brickworks: return "Цегельня: випалювання цегли для багатоповерхових будинків.";
                case BuildingType.SandQuarry: return "Піщаний кар'єр: видобуток кварцового піску для скла й бетону.";
                case BuildingType.Glassworks: return "Склозавод: виробництво скла для теплиць і сучасних споруд.";
                case BuildingType.SteelMill: return "Сталеварня: виплавка сталі для висоток і механізмів.";
                case BuildingType.ConcretePlant: return "Бетонний завод: виробництво бетону для сучасної архітектури.";
                case BuildingType.WoodYard: return "Склад дров: зберігає заготовлену деревину для будівництва.";
                case BuildingType.MaterialYard: return "Склад матеріалів: зберігає цеглу, скло, сталь і бетон.";
                case BuildingType.Shipyard: return "Верф: будує кораблі для морської торгівлі й колонізації.";
                case BuildingType.AtmosphereGenerator: return "Генератор атмосфери: насичує планету газами, формує атмосферу й хмари для тераформингу.";
                case BuildingType.OxygenGenerator: return "Генератор кисню: виробляє кисень для купола колонії та прискорює тераформинг.";
                case BuildingType.WaterGenerator: return "Генератор води: конденсує вологу й формує водойми та океани на колонізованій планеті.";
                case BuildingType.SolarStation: return "Сонячна станція: забезпечує колонію чистою енергією для купола й генераторів.";
                case BuildingType.ExoticMine: return "Шахта екзо-ресурсів: добуває рідкісні мінерали планети (Титан, Гелій-3, Кріо-кристали, Іридій).";
                case BuildingType.CopperMine: return "Мідна шахта: шахтарі видобувають мідну руду для будівництва й ремесел.";
                case BuildingType.IronMine: return "Залізна шахта: шахтарі видобувають залізну руду для кузні, цвяхів і сталі.";
                case BuildingType.GoldSilverMine: return "Золото-срібна шахта: видобуток дорогоцінних металів для торгівлі й багатства поселення.";
                default: return "Споруда поселення.";
            }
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
            int nextLv = b.Level + 1;
            bool stone = b.Level >= 2;
            float price = stone ? 12f : 8f;
            if (!SettlementManager.HasBuildingEraMaterials77(hrt.Data, b.Type, nextLv))
            {
                string req = BuildingCatalog.EraMaterialSummary46(b.Type, nextLv);
                Notifications.Post("«" + hrt.Data.Name + "»: бракує матеріалів для «" + BuildingCatalog.Name(b.Type, nextLv) + "» (потрібно: " + req + ")");
                return;
            }
            if (god.Faith >= price && _settlements.StartUpgrade(hrt, b) && god.TrySpend(price))
            {
                SettlementManager.TryConsumeBuildingEraMaterials77(hrt.Data, b.Type, nextLv);
                b.OrderedByGod = true;
                string req = BuildingCatalog.EraMaterialSummary46(b.Type, nextLv);
                Notifications.Post(b.Name + ": за божою волею почалася перебудова" + (string.IsNullOrEmpty(req) ? "" : " (витрачено: " + req + ")"));
            }
            _next = 0f;
        }

        void CosmicUpgrade89()
        {
            var b = Current();
            if (b == null || !b.Usable || b.UnderConstruction || b.Burned || b.CosmicLevel89 >= 3 || _settlements == null) return;
            var s = _settlements.GetSettlement(b.SettlementId);
            if (s == null || s.Stock == null) return;
            int nextLv = b.CosmicLevel89 + 1;
            if (!BuildingData.TrySpendCosmic89(s.Stock, nextLv))
            {
                Notifications.Post(Loc.T("Бракує позаземних ресурсів на складі (видобувайте їх у колоніях на інших планетах)!",
                                         "Not enough planetary resources in stockpile (mine them on colonized planets)!"));
                return;
            }
            b.CosmicLevel89 = nextLv;
            VillageLife.Audio.AudioManager.Play2D(VillageLife.Audio.AudioManager.Sfx.Chime);
            Notifications.Post(Loc.T($"{b.Name}: космічне покращення до рівня +{nextLv} (+{Mathf.RoundToInt((b.CosmicEfficiency89 - 1f) * 100f)}%)!",
                                     $"{b.Name}: cosmic upgrade to Lv +{nextLv} (+{Mathf.RoundToInt((b.CosmicEfficiency89 - 1f) * 100f)}%)!"));
            _next = 0f;
        }

        void Fill(BuildingView view)
        {
            var b = view.Data;
            var god = _interaction.God;
            _title.text = b.Name;
            string purpose = BuildingPurpose68(b.Type);
            _describe.text = string.IsNullOrEmpty(purpose) ? view.Describe() : (view.Describe() + "\nПризначення: " + purpose);
            bool uc = b.UnderConstruction;
            InfoPanelsToolkitUi.Show(_buildBar, uc);
            InfoPanelsToolkitUi.Show(_woodBar, uc);
            if (uc)
            {
                InfoPanelsToolkitUi.SetBar(_buildFill, b.Progress01);
                InfoPanelsToolkitUi.SetBar(_woodFill, b.WoodDelivered / Mathf.Max(1f, b.WoodRequired));
            }
            // Stage 48: remove "Зазирнути всередину" button so buildings are never sliced open
            if (HousePeek.IsPeeking(b.Id)) HousePeek.Clear();
            InfoPanelsToolkitUi.Show(_peek, false);

            InfoPanelsToolkitUi.Show(_speed, uc);
            InfoPanelsToolkitUi.Show(_priority, uc);
            if (uc)
            {
                InfoPanelsToolkitUi.SetEnabledLook(_speed, god != null && god.Faith >= 10f);
                bool high = b.OrderedByGod;
                _priority.text = high ? "Пріоритет: високий" : "Зробити пріоритетною";
                UiToolkitRoot.SetOn(_priority, high);
            }
            bool up = CanUpgrade(b, out var upRt);
            InfoPanelsToolkitUi.Show(_upgrade, up);
            InfoPanelsToolkitUi.Show(_helpHeader, uc || up);
            if (up)
            {
                int nextLv = b.Level + 1;
                bool stone = b.Level >= 2;
                float price = stone ? 12f : 8f;
                string nextName = BuildingCatalog.Name(b.Type, nextLv);
                string req = BuildingCatalog.EraMaterialSummary46(b.Type, nextLv);
                bool hasMats = upRt != null && SettlementManager.HasBuildingEraMaterials77(upRt.Data, b.Type, nextLv);
                _upgrade.text = "Перебудувати на «" + nextName + "» (" + price.ToString("0") + " віри)";
                InfoPanelsToolkitUi.SetEnabledLook(_upgrade, god != null && god.Faith >= price && hasMats);
                if (!string.IsNullOrEmpty(req))
                {
                    _stoneHint.text = (hasMats ? "Матеріали зі складу: " : "Бракує матеріалів на складі: ") + req + ".";
                    InfoPanelsToolkitUi.Show(_stoneHint, true);
                }
                else
                {
                    InfoPanelsToolkitUi.Show(_stoneHint, false);
                }
            }
            else
            {
                _stoneHint.text = "Кам'яний будинок відкриє технологія «Кам'яна кладка».";
                InfoPanelsToolkitUi.Show(_stoneHint, !uc && b.Type == BuildingType.Hut && b.Level == 2);
            }

            // Stage 89: Cosmic upgrade UI (shown once building is usable and colonies/exotic resources are unlocked or present)
            var sett = _settlements != null ? _settlements.GetSettlement(b.SettlementId) : null;
            var st = sett != null ? sett.Stock : null;
            bool hasExotic = st != null && (st.Titanium > 0.5f || st.CryoCrystals > 0.5f || st.Helium3 > 0.5f || st.Iridium > 0.5f);
            bool showCosmic = !uc && b.Usable && !b.Burned && (b.CosmicLevel89 > 0 || hasExotic || (VillageLife.Rocketry.PlanetaryColonization88.Instance != null && VillageLife.Rocketry.PlanetaryColonization88.Instance.IsUnlocked()));
            InfoPanelsToolkitUi.Show(_cosmicInfo89, showCosmic);
            InfoPanelsToolkitUi.Show(_cosmicBtn89, showCosmic && b.CosmicLevel89 < 3);
            if (_spaceportBtn90 != null)
            {
                bool showPort = !uc && b.Usable && !b.Burned && b.Type == BuildingType.Spaceport;
                InfoPanelsToolkitUi.Show(_spaceportBtn90, showPort);
                if (showPort) _spaceportBtn90.text = Loc.T("✦ Керування польотами (Космодром)", "✦ Spaceport Mission Control");
            }
            // Stage 92: Living Workplace info (slots, worker names, live production status & pause button)
            if (_workplaceInfo92 != null && _workplacePauseBtn92 != null)
            {
                VillageLife.Settlements.WorkplaceSpec92 wpSpec = default;
                bool isWp = !uc && b.Usable && !b.Burned && VillageLife.Settlements.WorkplaceSystem92.TryGetSpec(b.Type, out wpSpec);
                InfoPanelsToolkitUi.Show(_workplaceInfo92, isWp);
                InfoPanelsToolkitUi.Show(_workplacePauseBtn92, isWp);
                if (isWp)
                {
                    var rtWp = _settlements != null ? _settlements.GetRuntime(b.SettlementId) : null;
                    _wpWorkers92.Clear();
                    VillageLife.Settlements.WorkplaceSystem92.GetAssignedWorkers92(rtWp, b, _wpWorkers92);
                    string names = "";
                    for (int wi = 0; wi < _wpWorkers92.Count; wi++)
                        names += (wi > 0 ? ", " : "") + _wpWorkers92[wi].FirstName + (_wpWorkers92[wi].PinnedByGod92 ? " ★" : "");
                    if (string.IsNullOrEmpty(names)) names = Loc.T("ніхто", "none");
                    string stTxt = !string.IsNullOrEmpty(b.WorkStatus92) ? b.WorkStatus92 : (b.WorkPaused92 ? Loc.T("На паузі", "Paused") : Loc.T("Очікує зміну", "Waiting for shift"));
                    _workplaceInfo92.text = Loc.T(
                        $"Робочі місця: {_wpWorkers92.Count}/{wpSpec.MaxWorkers} ({names})\nСтатус: {stTxt}",
                        $"Workplaces: {_wpWorkers92.Count}/{wpSpec.MaxWorkers} ({names})\nStatus: {stTxt}");
                    _workplacePauseBtn92.text = b.WorkPaused92
                        ? Loc.T("▶ Відновити виробництво", "▶ Resume Production")
                        : Loc.T("⏸ Призупинити виробництво", "⏸ Pause Production");
                }
            }
            if (showCosmic)
            {
                int bonusPct = Mathf.RoundToInt((b.CosmicEfficiency89 - 1f) * 100f);
                string stockStr = st != null
                    ? Loc.T($"Склад: Титан {st.Titanium:0} · Кріо {st.CryoCrystals:0} · Гелій-3 {st.Helium3:0} · Іридій {st.Iridium:0}",
                            $"Stock: Ti {st.Titanium:0} · Cryo {st.CryoCrystals:0} · He-3 {st.Helium3:0} · Ir {st.Iridium:0}")
                    : "";
                _cosmicInfo89.text = b.CosmicLevel89 >= 3
                    ? Loc.T($"Космічний рівень: МАКС (+3, +{bonusPct}% ефект.)\n{stockStr}",
                            $"Cosmic Tier: MAX (+3, +{bonusPct}% eff.)\n{stockStr}")
                    : Loc.T($"Космічний рівень: {b.CosmicLevel89}/3 (+{bonusPct}% ефект.)\n{stockStr}",
                            $"Cosmic Tier: {b.CosmicLevel89}/3 (+{bonusPct}% eff.)\n{stockStr}");
                if (b.CosmicLevel89 < 3)
                {
                    int nextLv = b.CosmicLevel89 + 1;
                    BuildingData.CosmicUpgradeCost89(nextLv, out float ti, out float cr, out float he, out float ir);
                    string req = $"Титан {ti:0}, Кріо {cr:0}" + (he > 0f ? $", Гелій-3 {he:0}" : "") + (ir > 0f ? $", Іридій {ir:0}" : "");
                    bool canAfford = BuildingData.CanAffordCosmic89(st, nextLv);
                    _cosmicBtn89.text = Loc.T($"Космічний апгрейд +{nextLv} ({req})", $"Cosmic Upgrade +{nextLv} ({req})");
                    InfoPanelsToolkitUi.SetEnabledLook(_cosmicBtn89, canAfford);
                }
            }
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
