using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Audio;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Interaction;
using VillageLife.UI.Toolkit;

namespace VillageLife.UI
{
    /// <summary>Bottom bar of divine powers grouped in category tabs ("Життя", "Допомога", "Будівництво", "Планета", "Гнів"):
    /// name and faith cost per power, active power highlighted, description of the hovered/active power and an aiming hint.
    /// UI Toolkit since the move from IMGUI (stage 26): a TabBar over a row of power buttons (icon, name, cost; locked
    /// powers greyed with a padlock), the description toast above and a tooltip next to the mouse. The toolkit root
    /// blocks world clicks under it, so this is no longer an IUiPanel.
    /// Fix pack 4: a power button is as wide as its name (at least 90 px, with 7 px padding): the names were centred in a
    /// fixed 90 px button and clipped on both sides («пискавка в людин») or touched its borders («Наслати ведмедя»); the bar
    /// measures to its buttons (at least as wide as the tabs), so every button stays inside it with its padding.</summary>
    public sealed class GodPanel : MonoBehaviour
    {
        const float Bw = 84f, Bh = 78f, Gap = 3f;      // Stage 84: crisp 40px vivid icon + name + cost, fits 9 buttons on 1 row
        const float Tw = 118f, Th = 26f, TGap = 4f;
        const float TipWidth = 330f;
        const float NamePad = 5f, NameMaxWidth = 140f;

        static readonly Color PowerBg = new Color(0.10f, 0.14f, 0.24f, 0.94f);
        static readonly Color PowerHover = new Color(0.18f, 0.25f, 0.40f, 0.98f);
        static readonly Color PowerActive = new Color(0.80f, 0.52f, 0.14f, 1f);
        static readonly Color PowerText = new Color(1f, 0.94f, 0.80f);

        sealed class PowerCell
        {
            public GodPower Power;
            public Button Button;
            public Image Icon, Lock;
            public Label Name, Cost;
            public int State = -1;
        }

        InteractionController _interaction;
        int _tab;
        GodPower _lastActive = GodPower.None;

        VisualElement _host, _tabsBox, _bar;
        Label _info, _tooltip;
        TabBar _tabBar;
        string[] _tabCaptions;
        int _builtTab = -1;
        float _barWidth;
        GodPower _hovered = GodPower.None;
        readonly List<PowerCell> _cells = new List<PowerCell>();

        static GodPanel _instance84;

        /// <summary>Stage 84: Exact live bounding rect of the bottom God Powers bar in virtual UI coordinates.</summary>
        public static Rect LastPanelRect84
        {
            get
            {
                if (_instance84 == null || _instance84._host == null || _instance84._host.style.display == DisplayStyle.None)
                    return Rect.zero;
                var tb = _instance84._tabsBox != null ? _instance84._tabsBox.worldBound : Rect.zero;
                var br = _instance84._bar != null ? _instance84._bar.worldBound : Rect.zero;
                if (br.width <= 1f || float.IsNaN(br.x)) return Rect.zero;
                if (tb.width <= 1f || float.IsNaN(tb.x)) return br;
                float xMin = Mathf.Min(tb.xMin, br.xMin);
                float yMin = Mathf.Min(tb.yMin, br.yMin);
                float xMax = Mathf.Max(tb.xMax, br.xMax);
                float yMax = Mathf.Max(tb.yMax, br.yMax);
                return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            }
        }

        public void Init(InteractionController interaction)
        {
            _instance84 = this;
            _interaction = interaction;
        }

        /// <summary>Index into GodPowerInfo.Tabs of the shown tab.</summary>
        public int SelectedTab
        {
            get => _tab;
            set => _tab = Mathf.Clamp(value, 0, GodPowerInfo.Tabs.Length - 1);
        }

        void OnEnable()
        {
            Loc.Changed += OnLanguageChanged68;
        }

        void OnDisable()
        {
            Loc.Changed -= OnLanguageChanged68;
        }

        Label _personTitleLbl87, _autoPairsLbl87, _manLbl87, _womanLbl87;

        void OnLanguageChanged68()
        {
            _builtTab = -1;
            if (_personTitleLbl87 != null) _personTitleLbl87.text = Loc.T("Створити людину:", "Create person:");
            if (_autoPairsLbl87 != null) _autoPairsLbl87.text = Loc.T("Авто (пари) (", "Auto (pairs) (") + GodPowerInfo.Cost(GodPower.CreateMan).ToString("0") + ")";
            if (_manLbl87 != null) _manLbl87.text = Loc.T("Чоловік", "Man") + " (" + GodPowerInfo.Cost(GodPower.CreateMan).ToString("0") + ")";
            if (_womanLbl87 != null) _womanLbl87.text = Loc.T("Жінка", "Woman") + " (" + GodPowerInfo.Cost(GodPower.CreateWoman).ToString("0") + ")";
        }

        void OnDestroy()
        {
            Loc.Changed -= OnLanguageChanged68;
            if (_host != null) _host.RemoveFromHierarchy();
            if (_tooltip != null) _tooltip.RemoveFromHierarchy();
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            var names = GodPowerInfo.TabNames;
            float tabsTotal = names.Length * (Tw + TGap) - TGap + 16f;

            _host = new VisualElement();
            _host.pickingMode = PickingMode.Ignore;
            _host.style.position = Position.Absolute;
            _host.style.left = new Length(50, LengthUnit.Percent);
            _host.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0);
            _host.style.bottom = 28;
            _host.style.flexDirection = FlexDirection.Column;
            _host.style.alignItems = Align.Center;

            // the description of the hovered / active power (a toast above the tabs)
            _info = UiToolkitRoot.Label("", 14, new Color(0.92f, 0.94f, 0.96f));
            _info.style.minHeight = 30;
            _info.style.marginLeft = _info.style.marginRight = 0;
            _info.style.marginBottom = 4;
            _info.style.paddingLeft = _info.style.paddingRight = 10;
            _info.style.paddingTop = _info.style.paddingBottom = 4;
            _info.style.flexShrink = 0;
            _info.style.unityTextAlign = TextAnchor.MiddleLeft;
            _info.style.backgroundColor = new Color(0f, 0f, 0f, 0.6f);
            _info.style.borderTopLeftRadius = _info.style.borderTopRightRadius = _info.style.borderBottomLeftRadius = _info.style.borderBottomRightRadius = 5;
            _info.style.display = DisplayStyle.None;
            _host.Add(_info);
            BuildGifts30();   // Stage 30: the choice of the gift (food / wood / stone)

            // tabs, with the window's × just right of them
            var tabsRow = UiToolkitRoot.Row();
            tabsRow.pickingMode = PickingMode.Ignore;
            tabsRow.style.alignItems = Align.FlexStart;
            tabsRow.style.flexShrink = 0;
            _tabsBox = Box();
            _tabsBox.style.width = tabsTotal + 18f;   // Stage 70: generous width + NoWrap so 6th tab (Buildings) never wraps onto a 2nd row
            _tabsBox.style.paddingLeft = _tabsBox.style.paddingRight = 8;
            _tabsBox.style.paddingTop = 3;
            _tabsBox.style.paddingBottom = 3;
            _tabsBox.style.borderBottomLeftRadius = _tabsBox.style.borderBottomRightRadius = 0;
            _tabCaptions = new string[names.Length];
            for (int i = 0; i < names.Length; i++) _tabCaptions[i] = names[i];
            _tabBar = new TabBar(names, Mathf.Clamp(_tab, 0, names.Length - 1), OnTab);
            _tabBar.style.marginTop = 0;
            _tabBar.style.marginBottom = 0;
            _tabBar.style.flexWrap = Wrap.NoWrap;
            _tabBar.style.width = names.Length * (Tw + TGap) - TGap + 12f;
            _tabBar.style.borderBottomWidth = 0;
            var tabButtons = _tabBar.Query<Button>().ToList();
            for (int i = 0; i < tabButtons.Count; i++)
            {
                var b = tabButtons[i];
                b.style.width = Tw;
                b.style.height = Th;
                b.style.flexShrink = 0;
                b.style.whiteSpace = WhiteSpace.NoWrap;
                b.style.marginRight = i < tabButtons.Count - 1 ? TGap : 0f;
                b.style.marginBottom = 0;
                b.style.paddingLeft = b.style.paddingRight = 4;
            }
            _tabsBox.Add(_tabBar);
            tabsRow.Add(_tabsBox);
            var close = new Button(() => UiPanels.Hide("god")) { text = "×" };
            close.tooltip = "Закрити (відкрити знову: «Вікна» вгорі)";
            close.style.width = 21;
            close.style.height = 19;
            close.style.fontSize = 13;
            close.style.marginLeft = 3;
            close.style.marginTop = 3;
            close.style.marginRight = close.style.marginBottom = 0;
            close.style.paddingLeft = close.style.paddingRight = close.style.paddingTop = close.style.paddingBottom = 0;
            close.style.unityTextAlign = TextAnchor.MiddleCenter;
            close.style.color = new Color(1f, 0.85f, 0.8f);
            close.style.backgroundColor = UiToolkitRoot.ButtonBg;
            close.style.borderTopWidth = close.style.borderBottomWidth = close.style.borderLeftWidth = close.style.borderRightWidth = 0;
            close.style.borderTopLeftRadius = close.style.borderTopRightRadius = close.style.borderBottomLeftRadius = close.style.borderBottomRightRadius = 4;
            close.style.flexShrink = 0;
            tabsRow.Add(close);
            // the row is centred over the bar without the × (it sticks out on the right like before)
            tabsRow.style.marginLeft = 24;
            _host.Add(tabsRow);

            // the power buttons of the selected tab (Stage 67 + 84: auto-height so multi-row tabs never clip!)
            _bar = Box();
            _bar.style.minHeight = Bh + 10f;
            _bar.style.height = StyleKeyword.Auto;
            _bar.style.maxWidth = 1720f;
            _bar.style.flexDirection = FlexDirection.Row;
            _bar.style.flexWrap = Wrap.Wrap;
            _bar.style.alignItems = Align.Center;
            _bar.style.alignContent = Align.FlexStart;
            _bar.style.justifyContent = Justify.Center;
            _bar.style.paddingLeft = _bar.style.paddingRight = 8;
            _bar.style.paddingTop = _bar.style.paddingBottom = 4;
            _host.Add(_bar);

            _tooltip = UiToolkitRoot.Label("", 13, new Color(1f, 0.95f, 0.85f));
            _tooltip.pickingMode = PickingMode.Ignore;
            _tooltip.style.position = Position.Absolute;
            _tooltip.style.width = TipWidth;
            _tooltip.style.marginLeft = _tooltip.style.marginRight = 0;
            _tooltip.style.paddingLeft = _tooltip.style.paddingRight = 10;
            _tooltip.style.paddingTop = _tooltip.style.paddingBottom = 7;
            _tooltip.style.backgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.96f);
            _tooltip.style.borderTopLeftRadius = _tooltip.style.borderTopRightRadius = _tooltip.style.borderBottomLeftRadius = _tooltip.style.borderBottomRightRadius = 4;
            _tooltip.style.display = DisplayStyle.None;

            _host.style.display = DisplayStyle.None;
            ui.Add(_host);
            ui.Add(_tooltip);
        }

        static VisualElement Box()
        {
            var w = new VisualElement();
            w.style.flexShrink = 0;
            w.style.backgroundColor = UiToolkitRoot.PanelBg;
            w.style.borderTopColor = w.style.borderBottomColor = w.style.borderLeftColor = w.style.borderRightColor = UiToolkitRoot.PanelBorder;
            w.style.borderTopWidth = w.style.borderBottomWidth = w.style.borderLeftWidth = w.style.borderRightWidth = 1;
            w.style.borderTopLeftRadius = w.style.borderTopRightRadius = w.style.borderBottomLeftRadius = w.style.borderBottomRightRadius = 8;
            return w;
        }

        void CloseAllSubBars67()
        {
            if (_gifts30 != null) _gifts30.style.display = DisplayStyle.None;
            if (_trials48 != null) _trials48.style.display = DisplayStyle.None;
            if (_meteorBar54 != null) _meteorBar54.style.display = DisplayStyle.None;
            if (_personBar67 != null) _personBar67.style.display = DisplayStyle.None;
            if (_forestBar81 != null) _forestBar81.style.display = DisplayStyle.None;
            if (_predatorsBar81 != null) _predatorsBar81.style.display = DisplayStyle.None;
        }

        void OnTab(int t)
        {
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
            CloseAllSubBars67();   // Stage 67: always close Gifts / Trials / Meteor / Person sub-bars on tab switch!
            _tab = t;
        }

        /// <summary>(Re)builds the power buttons of the selected tab (Stage 17: icons; locked powers greyed with a padlock).</summary>
        void BuildPowers()
        {
            _builtTab = _tab;
            _hovered = GodPower.None;
            _bar.Clear();
            _cells.Clear();
            var powers = GodPowerInfo.Tabs[_tab];
            var names = GodPowerInfo.TabNames;
            float total = powers.Length * (Bw + Gap) - Gap + 24f;
            float tabsTotal = names.Length * (Tw + TGap) - TGap + 16f;
            _barWidth = Mathf.Max(total, tabsTotal);   // an estimate until the bar has a layout (BarWidth)
            // Fix pack 4: no fixed width any more: the bar measures to its buttons (each as wide as its name) plus its 10 px
            // padding, and is never narrower than the tabs (+ the border); the buttons stay centred when they are fewer
            _bar.style.minWidth = tabsTotal + 2f;
            for (int i = 0; i < powers.Length; i++) _cells.Add(Cell(powers[i]));
        }

        PowerCell Cell(GodPower p)
        {
            var c = new PowerCell { Power = p };
            var b = new Button(() => OnPower(p));
            b.text = "";
            b.style.minWidth = Bw;                  // Fix pack 4: was a fixed width = Bw, too narrow for the longer names
            b.style.height = Bh;
            b.style.flexShrink = 0;
            b.style.marginLeft = b.style.marginRight = Gap * 0.5f;
            b.style.marginTop = b.style.marginBottom = 2;
            b.style.paddingTop = b.style.paddingBottom = 0;
            b.style.paddingLeft = b.style.paddingRight = NamePad;   // Fix pack 4: the name never touches the button's edges
            b.style.flexDirection = FlexDirection.Column;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.FlexStart;
            b.style.backgroundColor = PowerBg;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 0;
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 5;
            b.RegisterCallback<MouseEnterEvent>(_ => { _hovered = p; c.State = -1; });
            b.RegisterCallback<MouseLeaveEvent>(_ => { if (_hovered == p) _hovered = GodPower.None; c.State = -1; });

            c.Icon = UiToolkitRoot.Icon(PowerLocks.IconOf(p), 40);
            c.Icon.style.marginTop = 4;
            c.Icon.style.flexShrink = 0;
            b.Add(c.Icon);
            string displayName = p == GodPower.CreateMan ? "Людина" : GodPowerInfo.Name(p);
            c.Name = Caption(displayName, 18f, 0f);   // Stage 67: unified "Людина" button opens gender selector
            c.Name.style.marginTop = 1;
            b.Add(c.Name);
            c.Cost = Caption("", 16f, Bw - 4f);
            b.Add(c.Cost);
            c.Lock = UiToolkitRoot.Icon("lock", 20);
            c.Lock.style.position = Position.Absolute;
            c.Lock.style.top = 2;
            c.Lock.style.right = 2;
            c.Lock.style.display = DisplayStyle.None;
            b.Add(c.Lock);
            c.Button = b;
            _bar.Add(b);
            return c;
        }

        /// <summary>A one-line caption of a power button. width > 0: a fixed width (the cost line); otherwise (Fix pack 4) the
        /// label measures to its text, up to NameMaxWidth, and ends in … beyond it instead of being clipped on both sides.</summary>
        static Label Caption(string text, float height, float width)
        {
            var l = UiToolkitRoot.Label(text, 11, PowerText);
            l.pickingMode = PickingMode.Ignore;
            if (width > 0f) l.style.width = width;
            else l.style.maxWidth = NameMaxWidth;
            l.style.height = height;
            l.style.flexShrink = 0;
            l.style.marginLeft = l.style.marginRight = 0;
            l.style.paddingLeft = l.style.paddingRight = 0;
            l.style.unityTextAlign = TextAnchor.UpperCenter;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = width > 0f ? TextOverflow.Clip : TextOverflow.Ellipsis;
            return l;
        }

        // ------------------------------------------------------------------ Stage 30 + Stage 48 + Stage 67: dynamic era «Дари», «Людина», «Випробування», «Метеорит» sub-bars

        VisualElement _gifts30, _trials48, _meteorBar54, _personBar67, _forestBar81, _predatorsBar81;
        string _hoveredGiftLock67;

        void BuildGifts30()
        {
            // Stage 67 + 83: unified «Створити людину» gender picker (Авто [пари] / Чоловік / Жінка)
            _personBar67 = Box();
            _personBar67.style.flexDirection = FlexDirection.Row;
            _personBar67.style.alignItems = Align.Center;
            _personBar67.style.marginBottom = 4;
            _personBar67.style.paddingLeft = _personBar67.style.paddingRight = 10;
            _personBar67.style.paddingTop = _personBar67.style.paddingBottom = 5;
            _personBar67.style.display = DisplayStyle.None;
            _personTitleLbl87 = UiToolkitRoot.Label(Loc.T("Створити людину:", "Create person:"), 13, PowerText, true);
            _personBar67.Add(_personTitleLbl87);
            {
                // Stage 83: Auto alternating pairs button (Man -> Woman -> Man -> Woman)
                var ab = new Button(() =>
                {
                    CloseAllSubBars67();
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                    GodPowers.AutoSpawnPairs83 = true;
                    GodPowers.ResetAutoPairOrder83();
                    if (_interaction != null && _interaction.ActivePower != GodPower.CreateMan)
                        _interaction.TogglePower(GodPower.CreateMan);
                });
                ab.style.flexDirection = FlexDirection.Row;
                ab.style.alignItems = Align.Center;
                ab.style.marginLeft = 8;
                ab.style.paddingLeft = 10; ab.style.paddingRight = 12;
                ab.style.height = 36;
                ab.style.backgroundColor = new Color(0.58f, 0.39f, 0.12f, 0.96f);
                ab.style.borderTopWidth = ab.style.borderBottomWidth = ab.style.borderLeftWidth = ab.style.borderRightWidth = 1;
                ab.style.borderTopColor = ab.style.borderBottomColor = ab.style.borderLeftColor = ab.style.borderRightColor = new Color(1.00f, 0.84f, 0.44f, 0.90f);
                ab.style.borderTopLeftRadius = ab.style.borderTopRightRadius = ab.style.borderBottomLeftRadius = ab.style.borderBottomRightRadius = 7;
                var aIc = UiToolkitRoot.Icon(PowerLocks.IconOf(GodPower.Fertility), 20);
                aIc.style.marginRight = 6; aIc.pickingMode = PickingMode.Ignore;
                ab.Add(aIc);
                _autoPairsLbl87 = UiToolkitRoot.Label(Loc.T("Авто (пари) (", "Auto (pairs) (") + GodPowerInfo.Cost(GodPower.CreateMan).ToString("0") + ")", 13, Color.white, true);
                _autoPairsLbl87.pickingMode = PickingMode.Ignore;
                ab.Add(_autoPairsLbl87);
                ab.RegisterCallback<MouseEnterEvent>(_ => { _hovered = GodPower.CreateMan; _hoveredGiftLock67 = null; });
                ab.RegisterCallback<MouseLeaveEvent>(_ => { if (_hovered == GodPower.CreateMan) _hovered = GodPower.None; });
                _personBar67.Add(ab);
            }
            foreach (var gp in new[] { GodPower.CreateMan, GodPower.CreateWoman })
            {
                var pGender = gp;
                var gb = new Button(() =>
                {
                    CloseAllSubBars67();
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                    GodPowers.AutoSpawnPairs83 = false;
                    if (_interaction != null) _interaction.TogglePower(pGender);
                });
                gb.style.flexDirection = FlexDirection.Row;
                gb.style.alignItems = Align.Center;
                gb.style.marginLeft = 8;
                gb.style.paddingLeft = 10; gb.style.paddingRight = 12;
                gb.style.height = 36;
                gb.style.backgroundColor = new Color(0.11f, 0.16f, 0.26f, 0.96f);
                gb.style.borderTopWidth = gb.style.borderBottomWidth = gb.style.borderLeftWidth = gb.style.borderRightWidth = 1;
                gb.style.borderTopColor = gb.style.borderBottomColor = gb.style.borderLeftColor = gb.style.borderRightColor = new Color(0.84f, 0.68f, 0.34f, 0.72f);
                gb.style.borderTopLeftRadius = gb.style.borderTopRightRadius = gb.style.borderBottomLeftRadius = gb.style.borderBottomRightRadius = 7;
                var ic = UiToolkitRoot.Icon(PowerLocks.IconOf(pGender), 22);
                ic.style.marginRight = 6; ic.pickingMode = PickingMode.Ignore;
                gb.Add(ic);
                var lb = UiToolkitRoot.Label(Loc.Tr(GodPowerInfo.Name(pGender)) + " (" + GodPowerInfo.Cost(pGender).ToString("0") + ")", 13, PowerText, true);
                lb.pickingMode = PickingMode.Ignore;
                if (pGender == GodPower.CreateMan) _manLbl87 = lb; else _womanLbl87 = lb;
                gb.Add(lb);
                gb.RegisterCallback<MouseEnterEvent>(_ => { _hovered = pGender; _hoveredGiftLock67 = null; });
                gb.RegisterCallback<MouseLeaveEvent>(_ => { if (_hovered == pGender) _hovered = GodPower.None; });
                _personBar67.Add(gb);
            }
            var pClose = new Button(() => _personBar67.style.display = DisplayStyle.None) { text = "×" };
            pClose.style.marginLeft = 8; pClose.style.width = 28; pClose.style.height = 28;
            _personBar67.Add(pClose);
            _host.Add(_personBar67);

            _gifts30 = Box();
            _gifts30.style.flexDirection = FlexDirection.Row;
            _gifts30.style.flexWrap = Wrap.Wrap;
            _gifts30.style.marginBottom = 4;
            _gifts30.style.paddingLeft = _gifts30.style.paddingRight = 6;
            _gifts30.style.paddingTop = _gifts30.style.paddingBottom = 4;
            _gifts30.style.display = DisplayStyle.None;
            _host.Add(_gifts30);
            // Stage 54: adjustable blast radius bar for MeteorStrike (14 / 24 / 38 / 56m)
            _meteorBar54 = Box();
            _meteorBar54.style.flexDirection = FlexDirection.Row;
            _meteorBar54.style.alignItems = Align.Center;
            _meteorBar54.style.marginBottom = 4;
            _meteorBar54.style.paddingLeft = _meteorBar54.style.paddingRight = 8;
            _meteorBar54.style.paddingTop = _meteorBar54.style.paddingBottom = 4;
            _meteorBar54.style.display = DisplayStyle.None;
            _meteorBar54.Add(UiToolkitRoot.Label("Радіус метеорита:", 13, PowerText, true));
            float[] radii54 = { 14f, 24f, 38f, 56f };
            string[] rNames54 = { "Малий (14м)", "Середній (24м)", "Великий (38м)", "Катаклізм (56м)" };
            for (int ri = 0; ri < radii54.Length; ri++)
            {
                float rad = radii54[ri];
                var rb = UiToolkitRoot.Button(rNames54[ri], null, () =>
                {
                    GodPowerInfo.MeteorStrikeRadius54 = rad;
                    _meteorBar54.style.display = DisplayStyle.None;
                    if (_interaction != null && !(_interaction.Mode == InteractionMode.GodPower && _interaction.ActivePower == GodPower.MeteorStrike))
                        _interaction.TogglePower(GodPower.MeteorStrike);
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                });
                rb.style.marginLeft = 6;
                rb.style.height = 28;
                _meteorBar54.Add(rb);
            }
            var mClose = new Button(() => _meteorBar54.style.display = DisplayStyle.None) { text = "×" };
            mClose.style.marginLeft = 6; mClose.style.height = 28;
            _meteorBar54.Add(mClose);
            _host.Add(_meteorBar54);

            // Stage 81: tree species picker bar for GodPower.Forest precision brush
            _forestBar81 = Box();
            _forestBar81.style.flexDirection = FlexDirection.Row;
            _forestBar81.style.flexWrap = Wrap.Wrap;
            _forestBar81.style.alignItems = Align.Center;
            _forestBar81.style.marginBottom = 4;
            _forestBar81.style.paddingLeft = _forestBar81.style.paddingRight = 8;
            _forestBar81.style.paddingTop = _forestBar81.style.paddingBottom = 4;
            _forestBar81.style.display = DisplayStyle.None;
            _forestBar81.Add(UiToolkitRoot.Label(Loc.T("Тип дерева:", "Tree type:"), 13, PowerText, true));
            int[] treeKinds81 = { -1, (int)VillageLife.Economy.FloraKind.Oak, (int)VillageLife.Economy.FloraKind.Birch, (int)VillageLife.Economy.FloraKind.Spruce, (int)VillageLife.Economy.FloraKind.Willow, (int)VillageLife.Economy.FloraKind.Maple, (int)VillageLife.Economy.FloraKind.Palm, (int)VillageLife.Economy.FloraKind.Linden };
            string[] treeLabels81 = { Loc.T("Авто", "Auto"), Loc.T("Дуб", "Oak"), Loc.T("Береза", "Birch"), Loc.T("Ялина", "Spruce"), Loc.T("Верба", "Willow"), Loc.T("Клен", "Maple"), Loc.T("Пальма", "Palm"), Loc.T("Липа", "Linden") };
            for (int ti = 0; ti < treeKinds81.Length; ti++)
            {
                int tk = treeKinds81[ti];
                var tb81 = UiToolkitRoot.Button(treeLabels81[ti], null, () =>
                {
                    GodPowers.ForestTreeKind81 = tk;
                    _forestBar81.style.display = DisplayStyle.None;
                    if (_interaction != null && !(_interaction.Mode == InteractionMode.GodPower && _interaction.ActivePower == GodPower.Forest))
                        _interaction.TogglePower(GodPower.Forest);
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                });
                tb81.style.marginLeft = 5;
                tb81.style.height = 26;
                _forestBar81.Add(tb81);
            }
            var fClose = new Button(() => _forestBar81.style.display = DisplayStyle.None) { text = "×" };
            fClose.style.marginLeft = 6; fClose.style.height = 26;
            _forestBar81.Add(fClose);
            _host.Add(_forestBar81);

            // Stage 81: unified Predators picker bar (Wolves / Bears)
            _predatorsBar81 = Box();
            _predatorsBar81.style.flexDirection = FlexDirection.Row;
            _predatorsBar81.style.alignItems = Align.Center;
            _predatorsBar81.style.marginBottom = 4;
            _predatorsBar81.style.paddingLeft = _predatorsBar81.style.paddingRight = 8;
            _predatorsBar81.style.paddingTop = _predatorsBar81.style.paddingBottom = 4;
            _predatorsBar81.style.display = DisplayStyle.None;
            _predatorsBar81.Add(UiToolkitRoot.Label(Loc.T("Наслати хижаків:", "Send predators:"), 13, PowerText, true));
            var wolvesBtn = UiToolkitRoot.Button(Loc.T("Вовки (25 віри)", "Wolves (25 faith)"), null, () =>
            {
                _predatorsBar81.style.display = DisplayStyle.None;
                if (_interaction != null && !(_interaction.Mode == InteractionMode.GodPower && _interaction.ActivePower == GodPower.SendWolves))
                    _interaction.TogglePower(GodPower.SendWolves);
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
            });
            wolvesBtn.style.marginLeft = 6; wolvesBtn.style.height = 28;
            _predatorsBar81.Add(wolvesBtn);
            var bearBtn = UiToolkitRoot.Button(Loc.T("Ведмідь (30 віри)", "Bear (30 faith)"), null, () =>
            {
                _predatorsBar81.style.display = DisplayStyle.None;
                if (_interaction != null && !(_interaction.Mode == InteractionMode.GodPower && _interaction.ActivePower == GodPower.SendBear))
                    _interaction.TogglePower(GodPower.SendBear);
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
            });
            bearBtn.style.marginLeft = 6; bearBtn.style.height = 28;
            _predatorsBar81.Add(bearBtn);
            var predClose = new Button(() => _predatorsBar81.style.display = DisplayStyle.None) { text = "×" };
            predClose.style.marginLeft = 6; predClose.style.height = 28;
            _predatorsBar81.Add(predClose);
            _host.Add(_predatorsBar81);

            _trials48 = Box();
            _trials48.style.flexDirection = FlexDirection.Row;
            _trials48.style.flexWrap = Wrap.Wrap;
            _trials48.style.marginBottom = 4;
            _trials48.style.paddingLeft = _trials48.style.paddingRight = 6;
            _trials48.style.paddingTop = _trials48.style.paddingBottom = 4;
            _trials48.style.display = DisplayStyle.None;
            _trials48.Add(UiToolkitRoot.Label("Оберіть випробування:", 13, PowerText));
            foreach (var tk in new[] { TrialKind.WolfRaid, TrialKind.HarshWinter, TrialKind.Drought, TrialKind.Epidemic, TrialKind.Storm, TrialKind.Flood, TrialKind.Wildfire })
            {
                var kind = tk;
                var tb = new Button(() =>
                {
                    Trials.PreferredKind48 = (int)kind;
                    _trials48.style.display = DisplayStyle.None;
                    _interaction.TogglePower(GodPower.Trial);
                });
                tb.text = TrialInfo.Name(kind);
                tb.style.marginLeft = 5;
                tb.style.height = 26;
                _trials48.Add(tb);
            }
            var tClose = new Button(() => _trials48.style.display = DisplayStyle.None) { text = "×" };
            tClose.style.marginLeft = 6;
            tClose.style.height = 26;
            _trials48.Add(tClose);
            _host.Add(_trials48);
        }

        static string GiftLockReason67(GodPower g, VillageLife.Settlements.SettlementData ctx)
        {
            switch (g)
            {
                case GodPower.StoneGift:
                    if (!VillageLife.Technologies.TechTree.Has(ctx, VillageLife.Technologies.TechId.StoneTools))
                        return "Заблоковано: поселення ще не відкрило «Кам'яні знаряддя».";
                    return null;
                case GodPower.BrickGift:
                    if (!VillageLife.Technologies.TechTree.Has(ctx, VillageLife.Technologies.TechId.Brickmaking))
                        return "Заблоковано: поселення ще не відкрило «Цегельне виробництво».";
                    return null;
                case GodPower.GlassGift:
                    if (!VillageLife.Technologies.TechTree.Has(ctx, VillageLife.Technologies.TechId.Glassmaking))
                        return "Заблоковано: поселення ще не відкрило «Скловаріння».";
                    return null;
                case GodPower.SteelGift:
                    if (!VillageLife.Technologies.TechTree.Has(ctx, VillageLife.Technologies.TechId.Steelmaking))
                        return "Заблоковано: поселення ще не відкрило «Сталеваріння».";
                    return null;
                case GodPower.ConcreteGift:
                    if (!VillageLife.Technologies.TechTree.Has(ctx, VillageLife.Technologies.TechId.ConcreteTech))
                        return "Заблоковано: поселення ще не відкрило «Виробництво бетону».";
                    return null;
                default: return null;
            }
        }

        void RefreshGifts48()
        {
            if (_gifts30 == null) return;
            _gifts30.Clear();
            _gifts30.style.alignItems = Align.Center;
            var lbl = UiToolkitRoot.Label("Дари:", 13, PowerText, true);
            lbl.style.marginRight = 8;
            _gifts30.Add(lbl);
            var ctx = PowerLocks.Context();
            // Stage 67: show ALL gifts; undiscovered resources are visibly locked with a padlock and cannot be gifted!
            var list = new System.Collections.Generic.List<GodPower>
            {
                GodPower.FoodGift, GodPower.WoodGift, GodPower.StoneGift,
                GodPower.BrickGift, GodPower.GlassGift, GodPower.SteelGift, GodPower.ConcreteGift
            };
            foreach (var g in list)
            {
                var gift = g;
                string lockReason = GiftLockReason67(gift, ctx);
                bool isLocked = lockReason != null;
                var b = new Button(() =>
                {
                    if (isLocked) { Notifications.Post(lockReason); return; }
                    CloseAllSubBars67();
                    OnPower(gift);
                });
                b.style.flexDirection = FlexDirection.Row;
                b.style.alignItems = Align.Center;
                b.style.marginRight = 6;
                b.style.marginTop = 2; b.style.marginBottom = 2;
                b.style.paddingLeft = 8; b.style.paddingRight = 10;
                b.style.paddingTop = 4; b.style.paddingBottom = 4;
                b.style.height = 38;
                b.style.backgroundColor = isLocked ? new Color(0.11f, 0.12f, 0.16f, 0.72f) : new Color(0.14f, 0.19f, 0.28f, 0.96f);
                b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 1;
                b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor =
                    isLocked ? new Color(0.42f, 0.42f, 0.46f, 0.55f) : new Color(0.75f, 0.62f, 0.34f, 0.72f);
                b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 6;
                var icon = UiToolkitRoot.Icon(PowerLocks.IconOf(gift), 22);
                icon.style.marginRight = 6;
                icon.pickingMode = PickingMode.Ignore;
                if (isLocked) icon.tintColor = new Color(0.55f, 0.55f, 0.60f, 0.55f);
                b.Add(icon);
                var col = new VisualElement { pickingMode = PickingMode.Ignore };
                col.style.flexDirection = FlexDirection.Column;
                var n = UiToolkitRoot.Label(GodPowerInfo.Name(gift).Replace("Дар ", ""), 12,
                    isLocked ? new Color(PowerText.r, PowerText.g, PowerText.b, 0.55f) : PowerText, true);
                n.pickingMode = PickingMode.Ignore;
                var c = UiToolkitRoot.Label(isLocked ? "заблоковано" : (Mathf.RoundToInt(GodPowerInfo.Cost(gift)) + " віри"), 10,
                    isLocked ? new Color(1f, 0.58f, 0.45f, 0.9f) : new Color(0.95f, 0.82f, 0.45f));
                c.pickingMode = PickingMode.Ignore;
                col.Add(n); col.Add(c);
                b.Add(col);
                if (isLocked)
                {
                    var lk = UiToolkitRoot.Icon("lock", 16);
                    lk.style.marginLeft = 5;
                    lk.pickingMode = PickingMode.Ignore;
                    b.Add(lk);
                }
                b.RegisterCallback<MouseEnterEvent>(_ => { _hovered = gift; _hoveredGiftLock67 = lockReason; });
                b.RegisterCallback<MouseLeaveEvent>(_ => { if (_hovered == gift) { _hovered = GodPower.None; _hoveredGiftLock67 = null; } });
                _gifts30.Add(b);
            }
            var close = new Button(() => _gifts30.style.display = DisplayStyle.None) { text = "×" };
            close.style.marginLeft = 4;
            close.style.width = 28; close.style.height = 28;
            _gifts30.Add(close);
        }

        void OnPower(GodPower p)
        {
            if (_interaction == null) return;
            // Stage 68 + 86: clicking "Person" immediately activates Auto-Pairs (Man -> Woman) AND shows the gender picker!
            if (p == GodPower.CreateMan && _personBar67 != null)
            {
                bool alreadyActive = _interaction.Mode == InteractionMode.GodPower &&
                    (_interaction.ActivePower == GodPower.CreateMan || _interaction.ActivePower == GodPower.CreateWoman);
                bool open = _personBar67.style.display == DisplayStyle.None;
                CloseAllSubBars67();
                if (alreadyActive && !open)
                {
                    _interaction.TogglePower(_interaction.ActivePower);
                }
                else
                {
                    OnLanguageChanged68();
                    _personBar67.style.display = DisplayStyle.Flex;
                    GodPowers.AutoSpawnPairs83 = true;
                    if (!alreadyActive) _interaction.TogglePower(GodPower.CreateMan);
                }
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
                return;
            }
            if (p == GodPower.MeteorStrike)   // Stage 54: choose meteor blast radius (14 / 24 / 38 / 56m)
            {
                bool open = _meteorBar54 != null && _meteorBar54.style.display == DisplayStyle.None;
                CloseAllSubBars67();
                if (_meteorBar54 != null && open) _meteorBar54.style.display = DisplayStyle.Flex;
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
                return;
            }
            if (p == GodPower.Forest)
            {
                // Stage 84: Immediately activate Plant Grove with Auto (or last-chosen tree species) AND open the species picker!
                bool alreadyActive = _interaction.Mode == InteractionMode.GodPower && _interaction.ActivePower == GodPower.Forest;
                bool open = _forestBar81 != null && _forestBar81.style.display == DisplayStyle.None;
                CloseAllSubBars67();
                if (alreadyActive && !open)
                {
                    _interaction.TogglePower(GodPower.Forest);
                }
                else
                {
                    if (_forestBar81 != null) _forestBar81.style.display = DisplayStyle.Flex;
                    if (!alreadyActive && _interaction.God != null && _interaction.God.CanAfford(GodPower.Forest))
                        _interaction.TogglePower(GodPower.Forest);
                }
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
                return;
            }
            if (p == GodPower.SendWolves)
            {
                bool open = _predatorsBar81 != null && _predatorsBar81.style.display == DisplayStyle.None;
                CloseAllSubBars67();
                if (_predatorsBar81 != null && open) _predatorsBar81.style.display = DisplayStyle.Flex;
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
                return;
            }
            if (p == GodPower.Gift30)   // Stage 30 + 48 + 67: dynamic era gifts menu with padlocks
            {
                bool open = _gifts30 != null && _gifts30.style.display == DisplayStyle.None;
                CloseAllSubBars67();
                if (_gifts30 != null && open)
                {
                    RefreshGifts48();
                    _gifts30.style.display = DisplayStyle.Flex;
                }
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
                return;
            }
            if (p == GodPower.Trial)    // Stage 48: choose which specific trial to send
            {
                bool open = _trials48 != null && _trials48.style.display == DisplayStyle.None;
                CloseAllSubBars67();
                if (_trials48 != null && open) _trials48.style.display = DisplayStyle.Flex;
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
                return;
            }
            // Stage 67: clicking ANY other power ALWAYS closes Gifts / Trials / Meteor / Person sub-bars!
            CloseAllSubBars67();
            var god = _interaction.God;
            bool active = _interaction.Mode == InteractionMode.GodPower && _interaction.ActivePower == p;
            bool afford = god != null && god.CanAfford(p);
            string locked = PowerLocks.Reason(p, PowerLocks.Context()) ?? GiftLockReason67(p, PowerLocks.Context());
            if (!((afford && locked == null) || active)) return;   // greyed out (GUI.enabled = false before)
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
            _interaction.TogglePower(p);
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (_host == null) Build();
            if (_host == null) return;
            bool hidden = MainMenuPanel.IsBlocking || VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife || _interaction == null || UiPanels.IsHidden("god") ||   // Stage 12, 13, 56
                          (VillageLife.Possession.PossessionController.Instance != null && VillageLife.Possession.PossessionController.Instance.HudActive);   // Stage 15
            if (hidden)
            {
                _host.style.display = DisplayStyle.None;
                _tooltip.style.display = DisplayStyle.None;
                _hovered = GodPower.None;
                return;
            }
            _host.style.display = DisplayStyle.Flex;

            var god = _interaction.God;
            bool powerMode = _interaction.Mode == InteractionMode.GodPower;

            // A power activated from elsewhere (hotkeys M / N) brings its tab to the front once.
            if (powerMode && _interaction.ActivePower != _lastActive)
            {
                int t = GodPowerInfo.TabOf(_interaction.ActivePower);
                if (t >= 0) _tab = t;
            }
            _lastActive = powerMode ? _interaction.ActivePower : GodPower.None;
            _tab = Mathf.Clamp(_tab, 0, GodPowerInfo.Tabs.Length - 1);
            if (_tabBar.Selected != _tab) _tabBar.Select(_tab, false);
            if (_builtTab != _tab) BuildPowers();

            // tab captions: a tab holding the active power is marked with •
            var names = GodPowerInfo.TabNames;
            int activeTab = powerMode ? GodPowerInfo.TabOf(_interaction.ActivePower) : -1;
            for (int t = 0; t < names.Length && t < _tabCaptions.Length; t++)
            {
                string caption = activeTab == t && t != _tab ? names[t] + " •" : names[t];
                if (caption != _tabCaptions[t]) { _tabCaptions[t] = caption; _tabBar.SetText(t, caption); }
            }

            // power buttons
            var context = PowerLocks.Context();
            string hoveredLock = null;
            for (int i = 0; i < _cells.Count; i++)
            {
                var c = _cells[i];
                var p = c.Power;
                bool active = powerMode && (_interaction.ActivePower == p ||
                    (p == GodPower.CreateMan && _interaction.ActivePower == GodPower.CreateWoman) ||
                    (p == GodPower.SendWolves && _interaction.ActivePower == GodPower.SendBear));
                string locked = PowerLocks.Reason(p, context);
                bool afford = god != null && god.CanAfford(p);
                if (p == _hovered) hoveredLock = locked;
                bool enabled = (afford && locked == null) || active;
                bool hover = p == _hovered;
                int state = (active ? 1 : 0) | (locked != null ? 2 : 0) | (afford ? 4 : 0) | (hover ? 8 : 0);
                if (state == c.State) continue;
                c.State = state;
                bool dim = locked != null || !afford;
                Color bg = active ? PowerActive : hover && enabled ? PowerHover : PowerBg;
                if (!enabled) bg.a *= 0.5f;
                c.Button.style.backgroundColor = bg;
                c.Icon.tintColor = dim ? new Color(0.55f, 0.55f, 0.6f, 0.55f) : Color.white;
                c.Lock.style.display = locked != null ? DisplayStyle.Flex : DisplayStyle.None;
                c.Name.style.color = dim ? new Color(PowerText.r, PowerText.g, PowerText.b, 0.55f) : PowerText;
                c.Cost.text = Loc.Tr(locked != null ? "заблоковано" : GodPowerInfo.Cost(p).ToString("0") + " віри");
                c.Cost.style.color = locked != null ? new Color(1f, 0.6f, 0.45f, 0.9f) : afford ? new Color(1f, 0.9f, 0.55f) : new Color(1f, 0.6f, 0.5f, 0.8f);
            }

            // tooltip next to the mouse (locked powers & locked gifts say why, unaffordable ones how much faith is missing)
            var hovered = _hovered;
            string effectiveLock = hoveredLock ?? _hoveredGiftLock67;
            string tip = null;
            if (hovered != GodPower.None && effectiveLock != null) tip = Loc.Tr(GodPowerInfo.Name(hovered) + "\n" + effectiveLock);
            else if (hovered != GodPower.None && god != null && !god.CanAfford(hovered) && !(powerMode && _interaction.ActivePower == hovered))
                tip = Loc.Tr(GodPowerInfo.Name(hovered) + ": бракує віри (потрібно " + GodPowerInfo.Cost(hovered).ToString("0") + ", зараз " + god.Faith.ToString("0") + "). Віра зростає з часом і з кількістю людей.");
            ShowTooltip(tip);

            // description of the hovered / active power with the aiming hint
            var show = hovered != GodPower.None ? hovered : powerMode ? _interaction.ActivePower : GodPower.None;
            if (show == GodPower.None)
            {
                if (_info.style.display != DisplayStyle.None) _info.style.display = DisplayStyle.None;
                return;
            }
            string text = GodPowerInfo.Name(show) + ": " + GodPowerInfo.Description(show);
            if (GodPowerInfo.IsWrath(show))
                text += "  Гнів дає віру страху (половина заподіяної шкоди), але люди стають нещасними." +
                        (god != null && god.FearFaith > 0f ? " Зібрано віри страху: " + god.FearFaith.ToString("0") + "." : "");
            if (powerMode && show == _interaction.ActivePower)
            {
                text += "   Клацніть на землі, щоб застосувати. ПКМ або Esc: скасувати.";
                string pending = god != null ? god.PendingHint : null;   // Fix pack 6: the first of two clicks
                if (pending != null) text += "  " + pending;
            }
            text = Loc.Tr(text);
            if (_info.text != text) _info.text = text;
            _info.style.width = Mathf.Max(BarWidth(), 620f);   // Fix pack 4: the measured bar
            if (_info.style.display != DisplayStyle.Flex) _info.style.display = DisplayStyle.Flex;
        }

        /// <summary>Fix pack 4: the laid-out width of the power bar (the estimate before the first layout).</summary>
        float BarWidth()
        {
            float w = _bar != null ? _bar.layout.width : float.NaN;
            return float.IsNaN(w) || w < 1f ? _barWidth : Mathf.Round(w);
        }

        void ShowTooltip(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                if (_tooltip.style.display != DisplayStyle.None) _tooltip.style.display = DisplayStyle.None;
                return;
            }
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            if (root == null || root.panel == null) { _tooltip.style.display = DisplayStyle.None; return; }
            Vector2 screen = InputService.PointerPosition;
            Vector2 m = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            float pw = root.layout.width, ph = root.layout.height;
            if (float.IsNaN(pw) || pw < 100f) pw = UiScale.VirtualWidth;
            if (float.IsNaN(ph) || ph < 100f) ph = UiScale.VirtualHeight;
            float h = _tooltip.layout.height;
            if (float.IsNaN(h) || h < 1f) h = 40f;
            float x = Mathf.Clamp(m.x + 16f, 4f, pw - TipWidth - 4f);
            float y = m.y + 20f;
            if (y + h > ph - 4f) y = m.y - h - 10f;
            if (_tooltip.text != text) _tooltip.text = text;
            _tooltip.style.left = x;
            _tooltip.style.top = Mathf.Max(4f, y);
            if (_tooltip.style.display != DisplayStyle.Flex)
            {
                _tooltip.style.display = DisplayStyle.Flex;
                _tooltip.BringToFront();
            }
        }
    }
}
