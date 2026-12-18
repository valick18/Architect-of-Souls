using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Audio;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 84: Clean tabbed right sidebar — Tab 0: World Goals & Trials, Tab 1: People's Prayers.
    /// Auto-fits its height to actual content (no giant empty void at the bottom) with sleek dark-glass sub-cards.
    /// </summary>
    public sealed class GoalsPanel : MonoBehaviour
    {
        const float Width = 340f;
        const float Inner = Width - 24f;
        const float RowWidth = Inner - 14f;

        static readonly Color HeaderColor = new Color(0.98f, 0.85f, 0.52f);
        static readonly Color LabelColor = new Color(0.95f, 0.96f, 0.99f);
        static readonly Color SmallColor = new Color(0.78f, 0.83f, 0.90f);
        static readonly Color WarningColor = new Color(1f, 0.56f, 0.44f);
        static readonly Color CardBg = new Color(0.09f, 0.14f, 0.23f, 0.95f);
        static readonly Color CardBorder = new Color(0.78f, 0.64f, 0.34f, 0.28f);

        sealed class GoalRow
        {
            public VisualElement Root, Fill;
            public Label Progress, Done;
        }

        InteractionController _interaction;
        SettlementManager _settlements;
        PrayerSystem _prayers;
        GoalSystem _goals;
        PlanetCamera _camera;
        bool _visible;
        bool _collapsed;
        int _activeTab84; // 0 = Goals, 1 = Prayers
        bool _dirty = true;
        bool _builtEn69;
        float _refresh;

        VisualElement _host, _win, _body, _goalsPane84, _prayersPane84, _prayerList, _trialList, _checkmark;
        Button _caption, _tabGoals84, _tabPrayers84, _openPrayers;
        ScrollView _scroll;
        Label _noGoals;
        Toggle _bubbles;
        readonly List<GoalRow> _rows = new List<GoalRow>();

        static GoalsPanel _instance84;

        /// <summary>Stage 84: Exact live bounding rect of the right Goals/Prayers sidebar in virtual UI coordinates.</summary>
        public static Rect LastPanelRect84
        {
            get
            {
                if (_instance84 == null || !_instance84._visible || _instance84._win == null) return Rect.zero;
                var wb = _instance84._win.worldBound;
                return (wb.width > 1f && !float.IsNaN(wb.x)) ? wb : Rect.zero;
            }
        }

        public void Init(InteractionController interaction, SettlementManager settlements, PrayerSystem prayers, GoalSystem goals, PlanetCamera camera)
        {
            _instance84 = this;
            _interaction = interaction;
            _settlements = settlements;
            _prayers = prayers;
            _goals = goals;
            _camera = camera;
        }

        public bool Collapsed
        {
            get => _collapsed;
            set { _collapsed = value; _dirty = true; }
        }

        void OnDestroy()
        {
            if (_host != null) _host.RemoveFromHierarchy();
        }

        bool OtherPanelShown()
        {
            var mode = _interaction.Mode;
            if (mode == InteractionMode.CreateLife) return true;
            if (mode != InteractionMode.Normal) return false;
            if (_interaction.Selected != null && _interaction.Selected.Data != null) return true;
            var b = _interaction.SelectedBuilding;
            return b != null && b.Data != null;
        }

        void Update()
        {
            if (_host == null) Build();
            if (_host == null) return;
            _visible = !MainMenuPanel.IsBlocking && !VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife && _interaction != null && _settlements != null && !OtherPanelShown() && !UiPanels.IsHidden("goals");
            _host.style.display = _visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_visible) { _dirty = true; return; }
            _refresh -= Time.unscaledDeltaTime;
            if (!_dirty && _refresh > 0f) return;
            _refresh = 0.5f;
            _dirty = false;
            Fill();
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            _host = new VisualElement();
            _host.pickingMode = PickingMode.Ignore;
            _host.style.position = Position.Absolute;
            _host.style.right = 10;
            _host.style.top = 56;
            _host.style.width = Width;
            _host.style.flexDirection = FlexDirection.Column;
            _host.style.alignItems = Align.FlexEnd;

            _win = new VisualElement();
            _win.style.width = Width;
            _win.style.flexShrink = 0;
            _win.style.backgroundColor = UiToolkitRoot.PanelBg;
            _win.style.borderTopColor = _win.style.borderBottomColor = _win.style.borderLeftColor = _win.style.borderRightColor = UiToolkitRoot.PanelBorder;
            _win.style.borderTopWidth = _win.style.borderBottomWidth = _win.style.borderLeftWidth = _win.style.borderRightWidth = 1;
            _win.style.borderTopLeftRadius = _win.style.borderTopRightRadius = _win.style.borderBottomLeftRadius = _win.style.borderBottomRightRadius = 8;
            _win.style.paddingLeft = _win.style.paddingRight = 11;
            _win.style.paddingTop = _win.style.paddingBottom = 8;
            _win.style.overflow = Overflow.Hidden;
            _host.Add(_win);

            // Top header collapse bar
            _caption = UiToolkitRoot.Button("Цілі та Молитви ▼", null, ToggleCollapsed);
            _caption.style.width = Inner;
            _caption.style.height = 25;
            _caption.style.marginLeft = _caption.style.marginRight = 0;
            _caption.style.marginBottom = 0;
            _caption.style.flexShrink = 0;
            _win.Add(_caption);

            _body = new VisualElement();
            _body.style.width = Inner;
            _body.style.flexDirection = FlexDirection.Column;
            _body.style.marginTop = 6;
            _win.Add(_body);

            // Stage 84: 2-tab bar [ Goals ] [ Prayers ]
            var tabRow = UiToolkitRoot.Row();
            tabRow.style.width = Inner;
            tabRow.style.flexShrink = 0;
            tabRow.style.marginBottom = 6;

            _tabGoals84 = UiToolkitRoot.Button("Цілі", null, () => { _activeTab84 = 0; AudioManager.Play2D(AudioManager.Sfx.UiClick); _dirty = true; });
            _tabGoals84.style.flexGrow = 1;
            _tabGoals84.style.height = 26;
            _tabGoals84.style.marginLeft = 0;
            _tabGoals84.style.marginRight = 3;
            tabRow.Add(_tabGoals84);

            _tabPrayers84 = UiToolkitRoot.Button("Молитви", null, () => { _activeTab84 = 1; AudioManager.Play2D(AudioManager.Sfx.UiClick); _dirty = true; });
            _tabPrayers84.style.flexGrow = 1;
            _tabPrayers84.style.height = 26;
            _tabPrayers84.style.marginLeft = 3;
            _tabPrayers84.style.marginRight = 0;
            tabRow.Add(_tabPrayers84);
            _body.Add(tabRow);

            // ---- PANE 0: GOALS & TRIALS ----
            _goalsPane84 = Column();
            _trialList = Column();
            _goalsPane84.Add(_trialList);

            _scroll = UiToolkitRoot.Scroll(2000f);
            _scroll.style.width = Inner;
            _scroll.style.maxHeight = 380f;
            _scroll.style.marginTop = 2;
            _goalsPane84.Add(_scroll);

            _noGoals = Text("Цілі недоступні.", 13, SmallColor, RowWidth);
            _noGoals.style.display = DisplayStyle.None;
            _scroll.Add(_noGoals);
            _body.Add(_goalsPane84);

            // ---- PANE 1: PRAYERS ----
            _prayersPane84 = Column();
            _prayerList = Column();
            _prayersPane84.Add(_prayerList);

            _openPrayers = UiToolkitRoot.Button("Відкрити молитви (P)", null, () =>
            {
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
                if (PrayersPanel.Instance != null) PrayersPanel.Instance.Toggle();
            });
            _openPrayers.style.width = Inner;
            _openPrayers.style.height = 28;
            _openPrayers.style.marginLeft = _openPrayers.style.marginRight = 0;
            _openPrayers.style.marginTop = 8;
            _prayersPane84.Add(_openPrayers);
            _body.Add(_prayersPane84);

            // Subtle gold divider above footer toggle
            var sep = new VisualElement();
            sep.style.width = Inner;
            sep.style.height = 1;
            sep.style.marginTop = 7;
            sep.style.marginBottom = 5;
            sep.style.backgroundColor = new Color(0.84f, 0.68f, 0.34f, 0.30f);
            _body.Add(sep);

            // Thought bubbles toggle docked neatly below content
            _bubbles = new Toggle();
            _bubbles.text = " Думки людей над головами";
            _bubbles.style.fontSize = 13;
            _bubbles.style.color = LabelColor;
            _bubbles.style.flexShrink = 0;
            _bubbles.style.marginLeft = _bubbles.style.marginRight = 0;
            _bubbles.style.marginTop = 1;
            _bubbles.style.height = 22;
            _bubbles.SetValueWithoutNotify(ThoughtBubbles.Enabled);
            _checkmark = _bubbles.Q(className: "unity-toggle__checkmark");
            if (_checkmark != null)
            {
                _checkmark.style.width = 14;
                _checkmark.style.height = 14;
                _checkmark.style.flexShrink = 0;
                _checkmark.style.borderTopColor = _checkmark.style.borderBottomColor = _checkmark.style.borderLeftColor = _checkmark.style.borderRightColor = UiToolkitRoot.TextDim;
                _checkmark.style.borderTopWidth = _checkmark.style.borderBottomWidth = _checkmark.style.borderLeftWidth = _checkmark.style.borderRightWidth = 1;
                _checkmark.style.borderTopLeftRadius = _checkmark.style.borderTopRightRadius = _checkmark.style.borderBottomLeftRadius = _checkmark.style.borderBottomRightRadius = 3;
            }
            PaintCheck();
            _bubbles.RegisterValueChangedCallback(e => { ThoughtBubbles.Enabled = e.newValue; PaintCheck(); });
            _body.Add(_bubbles);

            // Small × close pill under the window
            var close = new Button(() => UiPanels.Hide("goals")) { text = "×" };
            close.tooltip = Loc.T("Закрити (відкрити знову: «Вікна» вгорі)", "Close (reopen from Windows menu)");
            close.style.width = 21;
            close.style.height = 19;
            close.style.fontSize = 13;
            close.style.marginTop = 4;
            close.style.marginRight = 3;
            close.style.marginLeft = close.style.marginBottom = 0;
            close.style.paddingLeft = close.style.paddingRight = close.style.paddingTop = close.style.paddingBottom = 0;
            close.style.unityTextAlign = TextAnchor.MiddleCenter;
            close.style.color = new Color(1f, 0.85f, 0.8f);
            close.style.backgroundColor = UiToolkitRoot.ButtonBg;
            close.style.borderTopWidth = close.style.borderBottomWidth = close.style.borderLeftWidth = close.style.borderRightWidth = 0;
            close.style.borderTopLeftRadius = close.style.borderTopRightRadius = close.style.borderBottomLeftRadius = close.style.borderBottomRightRadius = 4;
            close.style.flexShrink = 0;
            _host.Add(close);

            _host.style.display = DisplayStyle.None;
            ui.Add(_host);
        }

        static VisualElement HeaderRow(string title)
        {
            var row = UiToolkitRoot.Row();
            row.style.width = Inner;
            row.style.flexShrink = 0;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.Center;
            var l = UiToolkitRoot.Label(title, 14, HeaderColor, true);
            l.style.flexGrow = 1;
            l.style.marginLeft = 0;
            row.Add(l);
            return row;
        }

        static VisualElement Column()
        {
            var c = new VisualElement();
            c.style.width = Inner;
            c.style.flexShrink = 0;
            c.style.flexDirection = FlexDirection.Column;
            return c;
        }

        static Label Text(string text, int size, Color color, float width)
        {
            var l = UiToolkitRoot.Label(text, size, color);
            l.style.width = width;
            l.style.flexShrink = 0;
            l.style.marginLeft = l.style.marginRight = 0;
            l.style.marginTop = 1;
            return l;
        }

        static VisualElement Bar(VisualElement row, Color color)
        {
            var bg = new VisualElement();
            bg.style.flexGrow = 1;
            bg.style.flexShrink = 1;
            bg.style.height = 9;
            bg.style.marginRight = 6;
            bg.style.backgroundColor = new Color(0.03f, 0.05f, 0.09f, 0.85f);
            bg.style.borderTopLeftRadius = bg.style.borderTopRightRadius = bg.style.borderBottomLeftRadius = bg.style.borderBottomRightRadius = 4;
            bg.style.overflow = Overflow.Hidden;
            var fill = new VisualElement();
            fill.style.height = new Length(100, LengthUnit.Percent);
            fill.style.width = new Length(0, LengthUnit.Percent);
            fill.style.backgroundColor = color;
            fill.style.borderTopLeftRadius = fill.style.borderTopRightRadius = fill.style.borderBottomLeftRadius = fill.style.borderBottomRightRadius = 4;
            bg.Add(fill);
            row.Add(bg);
            return fill;
        }

        static void SetBar(VisualElement fill, float value01)
        {
            if (fill != null) fill.style.width = new Length(Mathf.Clamp01(value01) * 100f, LengthUnit.Percent);
        }

        static float PanelHeight()
        {
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            float h = root != null ? root.layout.height : float.NaN;
            return float.IsNaN(h) || h < 200f ? 1080f : h;
        }

        void PaintCheck()
        {
            if (_checkmark == null || _bubbles == null) return;
            _checkmark.style.backgroundColor = _bubbles.value ? UiToolkitRoot.Accent : new Color(0f, 0f, 0f, 0.35f);
        }

        void ToggleCollapsed()
        {
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
            _collapsed = !_collapsed;
            _dirty = true;
        }

        // ------------------------------------------------------------------ content

        void Fill()
        {
            int done = _goals != null ? _goals.DoneCount : 0;
            int praying = _prayers != null ? _prayers.OpenCount : 0;
            var trials = Trials.Instance;

            string caption = (_collapsed ? Loc.T("Цілі та Молитви ▶", "Goals & Prayers ▶") : Loc.T("Цілі та Молитви ▼", "Goals & Prayers ▼")) +
                             "  " + done + "/" + GoalCatalog.Count +
                             (praying > 0 ? " · " + Loc.T("молитв: ", "prayers: ") + praying : "") +
                             (trials != null && trials.Active.Count > 0 ? " · " + Loc.T("випр.: ", "trials: ") + trials.Active.Count : "");
            if (_caption.text != caption) _caption.text = caption;
            UiToolkitRoot.SetOn(_caption, _collapsed && praying > 0);

            if (_collapsed)
            {
                _win.style.height = 41;
                _win.style.maxHeight = StyleKeyword.None;
                _body.style.display = DisplayStyle.None;
                return;
            }

            // Stage 84: Auto-fit height so there is NEVER a giant empty dark box below the content!
            _win.style.height = StyleKeyword.Auto;
            _win.style.maxHeight = Mathf.Clamp(PanelHeight() - 210f, 260f, 540f);
            _body.style.display = DisplayStyle.Flex;

            // Update tab titles & active state
            string gLbl = Loc.T("Цілі", "Goals") + " (" + done + "/" + GoalCatalog.Count + ")";
            string pLbl = Loc.T("Молитви", "Prayers") + (praying > 0 ? " (" + praying + ")" : "");
            if (_tabGoals84.text != gLbl) _tabGoals84.text = gLbl;
            if (_tabPrayers84.text != pLbl) _tabPrayers84.text = pLbl;
            UiToolkitRoot.SetOn(_tabGoals84, _activeTab84 == 0);
            UiToolkitRoot.SetOn(_tabPrayers84, _activeTab84 == 1);
            // Subtle warm gold border on Prayers tab when prayers wait while viewing Goals
            var pBorder = (_activeTab84 != 1 && praying > 0) ? new Color(1f, 0.78f, 0.28f, 0.95f) : UiToolkitRoot.PanelBorder;
            _tabPrayers84.style.borderTopColor = _tabPrayers84.style.borderBottomColor = _tabPrayers84.style.borderLeftColor = _tabPrayers84.style.borderRightColor = pBorder;

            _goalsPane84.style.display = _activeTab84 == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _prayersPane84.style.display = _activeTab84 == 1 ? DisplayStyle.Flex : DisplayStyle.None;

            if (_activeTab84 == 0)
            {
                FillTrials();
                FillGoals(done);
            }
            else
            {
                FillPrayers();
            }

            string bubTxt = " " + Loc.T("Думки людей над головами", "Villager thoughts overhead");
            if (_bubbles.text != bubTxt) _bubbles.text = bubTxt;
            if (_bubbles.value != ThoughtBubbles.Enabled) _bubbles.SetValueWithoutNotify(ThoughtBubbles.Enabled);
            PaintCheck();
        }

        void FillPrayers()
        {
            int open = _prayers != null ? _prayers.OpenCount : 0;
            string openTxt = Loc.T("Відкрити молитви (P)", "Open Prayers (P)") + (open > 0 ? " · " + open : "");
            if (_openPrayers.text != openTxt) _openPrayers.text = openTxt;
            UiToolkitRoot.SetOn(_openPrayers, open > 0);

            _prayerList.Clear();
            var list = _settlements.Settlements;
            int shown = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Erased) continue;
                var t = PrayerInfo.Of(s);
                if (t == PrayerType.None) continue;
                shown++;
                double left = _prayers != null ? _prayers.MinutesLeft(s) : 0.0;
                int hrs = Mathf.Max(1, Mathf.CeilToInt((float)(left / 60.0)));

                var card = new Button(() =>
                {
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                    if (_camera != null) _camera.FocusOn(s.Center, _camera.SettlementAltitude);
                });
                card.style.width = Inner;
                card.style.marginLeft = card.style.marginRight = 0;
                card.style.marginBottom = 5;
                card.style.paddingLeft = card.style.paddingRight = 9;
                card.style.paddingTop = card.style.paddingBottom = 7;
                card.style.backgroundColor = CardBg;
                card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor = CardBorder;
                card.style.borderTopWidth = card.style.borderBottomWidth = card.style.borderLeftWidth = card.style.borderRightWidth = 1;
                card.style.borderTopLeftRadius = card.style.borderTopRightRadius = card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 6;
                card.style.flexDirection = FlexDirection.Column;
                card.style.alignItems = Align.FlexStart;

                var titleLbl = UiToolkitRoot.Label(Loc.Tr("«" + s.Name + "»"), 14, HeaderColor, true);
                titleLbl.style.marginLeft = 0;
                card.Add(titleLbl);

                var descLbl = UiToolkitRoot.Label(Loc.Tr("Молиться " + PrayerInfo.Title(t) + " (~" + hrs + " год.)"), 13, LabelColor);
                descLbl.style.marginLeft = 0;
                descLbl.style.marginTop = 2;
                card.Add(descLbl);

                _prayerList.Add(card);
            }

            if (shown == 0)
            {
                var empty = new VisualElement();
                empty.style.width = Inner;
                empty.style.paddingLeft = empty.style.paddingRight = 10;
                empty.style.paddingTop = empty.style.paddingBottom = 10;
                empty.style.backgroundColor = CardBg;
                empty.style.borderTopLeftRadius = empty.style.borderTopRightRadius = empty.style.borderBottomLeftRadius = empty.style.borderBottomRightRadius = 6;
                string msg = _settlements.TotalPopulation > 0
                    ? Loc.T("Поселення зараз не моляться. Особисті молитви людей дивіться у вікні молитов (P).", "Settlements have no active prayers right now. Check personal prayers in Prayers (P).")
                    : Loc.T("Коли з'являться люди, вони звертатимуться до вас із проханнями.", "Once humans settle, they will send prayers and requests here.");
                empty.Add(Text(msg, 13, SmallColor, Inner - 20f));
                _prayerList.Add(empty);
            }
        }

        void FillTrials()
        {
            _trialList.Clear();
            var trials = Trials.Instance;
            if (trials == null || trials.Active.Count == 0) { _trialList.style.display = DisplayStyle.None; return; }
            _trialList.style.display = DisplayStyle.Flex;
            var head = UiToolkitRoot.Label(Loc.T("Випробування", "Active Trials"), 14, WarningColor, true);
            head.style.marginLeft = 0;
            head.style.marginBottom = 4;
            _trialList.Add(head);
            var list = trials.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                var s = _settlements.GetSettlement(t.SettlementId);
                if (s == null) continue;
                float p = trials.Progress(t, out string text);
                var card = new VisualElement();
                card.style.width = Inner;
                card.style.paddingLeft = card.style.paddingRight = 8;
                card.style.paddingTop = card.style.paddingBottom = 6;
                card.style.marginBottom = 5;
                card.style.backgroundColor = new Color(0.20f, 0.09f, 0.11f, 0.94f);
                card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor = new Color(0.95f, 0.45f, 0.35f, 0.45f);
                card.style.borderTopWidth = card.style.borderBottomWidth = card.style.borderLeftWidth = card.style.borderRightWidth = 1;
                card.style.borderTopLeftRadius = card.style.borderTopRightRadius = card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 6;

                card.Add(Text(Loc.Tr("«" + s.Name + "»: " + TrialInfo.Name(t.Kind)), 13, WarningColor, Inner - 16f));
                card.Add(Text(Loc.Tr(TrialInfo.Objective(t.Kind) + (t.Deaths > 0 ? ". Втрати: " + t.Deaths : "")), 12, SmallColor, Inner - 16f));
                var row = UiToolkitRoot.Row();
                row.style.width = Inner - 16f;
                row.style.marginTop = 3;
                SetBar(Bar(row, new Color(0.95f, 0.52f, 0.32f)), p);
                var l = Text(text, 12, LabelColor, 76f);
                l.style.whiteSpace = WhiteSpace.NoWrap;
                row.Add(l);
                card.Add(row);
                _trialList.Add(card);
            }
        }

        void BuildGoalRows()
        {
            _builtEn69 = Loc.IsEn;
            foreach (var r in _rows)
            {
                r.Root.RemoveFromHierarchy();
                r.Done.RemoveFromHierarchy();
            }
            _rows.Clear();
            float cardInnerW = RowWidth - 16f;
            for (int id = 0; id < GoalCatalog.Count; id++)
            {
                var r = new GoalRow();
                r.Root = new VisualElement();
                r.Root.style.width = RowWidth;
                r.Root.style.flexShrink = 0;
                r.Root.style.marginBottom = 5;
                r.Root.style.paddingLeft = r.Root.style.paddingRight = 8;
                r.Root.style.paddingTop = r.Root.style.paddingBottom = 6;
                r.Root.style.backgroundColor = CardBg;
                r.Root.style.borderTopColor = r.Root.style.borderBottomColor = r.Root.style.borderLeftColor = r.Root.style.borderRightColor = CardBorder;
                r.Root.style.borderTopWidth = r.Root.style.borderBottomWidth = r.Root.style.borderLeftWidth = r.Root.style.borderRightWidth = 1;
                r.Root.style.borderTopLeftRadius = r.Root.style.borderTopRightRadius = r.Root.style.borderBottomLeftRadius = r.Root.style.borderBottomRightRadius = 6;

                var head = UiToolkitRoot.Row();
                head.style.width = cardInnerW;
                head.style.alignItems = Align.Center;
                var name = UiToolkitRoot.Label(GoalCatalog.Name(id), 14, LabelColor, true);
                name.style.flexGrow = 1;
                name.style.marginLeft = 0;
                head.Add(name);
                var reward = UiToolkitRoot.Label("+" + GoalCatalog.Reward(id).ToString("0") + " " + Loc.T("віри", "faith"), 12, HeaderColor);
                reward.style.flexShrink = 0;
                reward.style.whiteSpace = WhiteSpace.NoWrap;
                head.Add(reward);
                r.Root.Add(head);

                var bar = UiToolkitRoot.Row();
                bar.style.width = cardInnerW;
                bar.style.height = 16;
                bar.style.marginTop = 3;
                bar.style.alignItems = Align.Center;
                r.Fill = Bar(bar, new Color(0.42f, 0.85f, 0.48f));
                r.Progress = Text("", 12, LabelColor, 58f);
                r.Progress.style.whiteSpace = WhiteSpace.NoWrap;
                r.Progress.style.unityTextAlign = TextAnchor.MiddleRight;
                bar.Add(r.Progress);
                r.Root.Add(bar);

                var hint = Text(GoalCatalog.Hint(id), 12, SmallColor, cardInnerW);
                hint.style.marginTop = 2;
                r.Root.Add(hint);

                _scroll.Add(r.Root);
                _rows.Add(r);
            }

            for (int id = 0; id < _rows.Count; id++)
            {
                var d = Text("✓ " + GoalCatalog.Name(id) + " (+" + GoalCatalog.Reward(id).ToString("0") + " " + Loc.T("віри", "faith") + ")", 12, new Color(0.62f, 0.84f, 0.66f), RowWidth);
                d.style.display = DisplayStyle.None;
                d.style.marginBottom = 2;
                _rows[id].Done = d;
                _scroll.Add(d);
            }
        }

        void FillGoals(int done)
        {
            if (_goals == null)
            {
                _noGoals.style.display = DisplayStyle.Flex;
                foreach (var r in _rows) { r.Root.style.display = DisplayStyle.None; r.Done.style.display = DisplayStyle.None; }
                return;
            }
            _noGoals.style.display = DisplayStyle.None;
            if (_rows.Count != GoalCatalog.Count || _builtEn69 != Loc.IsEn) BuildGoalRows();
            const int MaxVisibleActive69 = 5;
            int shownActive = 0;
            // Stage 90: hide all first, then prioritize Active Interactive God Missions (114..Count-1) over passive population counters!
            for (int id = 0; id < _rows.Count; id++)
            {
                _rows[id].Root.style.display = DisplayStyle.None;
                _rows[id].Done.style.display = DisplayStyle.None;
            }
            for (int pass = 0; pass < 2 && shownActive < MaxVisibleActive69; pass++)
            {
                int start = pass == 0 ? GoalCatalog.FirstActiveDivineMission90 : 0;
                int end = pass == 0 ? _rows.Count : Mathf.Min(GoalCatalog.FirstActiveDivineMission90, _rows.Count);
                for (int id = start; id < end && shownActive < MaxVisibleActive69; id++)
                {
                    if (_goals.IsDone(id)) continue;
                    var r = _rows[id];
                    shownActive++;
                    r.Root.style.display = DisplayStyle.Flex;
                    float p = _goals.Progress(id, out string text);
                    SetBar(r.Fill, p);
                    if (r.Progress.text != text) r.Progress.text = text ?? "";
                }
            }
        }
    }
}
