using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 8 (L): the settlement in view: its chief, council policy, era, development path, military strength,
    /// morale and war weariness, the life of its people (pranks, brawls, affairs, betrayals, divorces, new clans),
    /// its neighbours with relations, alliances, wars, truces and tribute, and the god's diplomacy: make peace,
    /// bless an alliance, sow enmity or command a war. Also lists every war on the planet.
    /// UI Toolkit since stage 25 (the IMGUI window is gone; the toolkit root blocks world clicks under the window).
    /// The god's will over the settlement can also clear or bring back its hearth.
    /// Fix pack (UI): the one very long list is split into tabs (settlement, the god's will, neighbours, intentions and
    /// forecast, wars of the world); captions sit in a fixed column left of their wrapping buttons; neighbours are cards
    /// with a state badge and a relation bar; the window fits the screen height; the new tab «Наміри й прогноз» lists who
    /// is heading towards an alliance, a war, tribute or peace with whom (SettlementManager.ForecastDiplomacy).
    /// </summary>
    public sealed class DiplomacyPanel : MonoBehaviour
    {
        public const float PeaceCost = 40f, AllianceCost = 35f, InciteCost = 20f, WarCost = 30f;
        const float WinWidth = 810f, WinHeight = 560f, ContentWidth = 762f, RefreshSeconds = 1f;   // Stage 84: sleek compact height (no giant empty void)
        const float WinTop = 60f, CaptionWidth = 132f;   // Fix pack (UI)

        public static DiplomacyPanel Instance { get; private set; }
        SettlementManager _settlements;
        GodPowers _god;
        PlanetCamera _camera;
        System.Action _pending;   // god actions run in Update, never in the middle of a UI event
        public bool Visible;

        VisualElement _win, _content;
        ScrollView _scroll;
        Label _title;
        Button _close;
        bool _dirty = true;
        float _next;
        int _shownKey = int.MinValue;

        // Fix pack (UI): tabs and the forecast of the councils' intentions
        static readonly string[] TabNames = { "Поселення", "Воля бога", "Сусіди", "Наміри й прогноз", "Війни світу" };
        const int TabForecast = 3, TabWars = 4, MaxForecastRows = 12;
        static readonly Color AllyColor = new Color(0.55f, 0.9f, 0.55f);
        static readonly Color PeaceColor = new Color(0.55f, 0.8f, 1f);
        static readonly Color TributeColor = new Color(1f, 0.8f, 0.4f);
        TabBar _tabs;
        int _tab;
        bool _resetScroll, _forecastHereOnly;
        readonly List<DiplomacyForecast> _forecast = new List<DiplomacyForecast>();
        readonly List<DiplomacyForecast> _shownForecast = new List<DiplomacyForecast>();

        public void Init(SettlementManager settlements, GodPowers god, PlanetCamera camera)
        {
            Instance = this;
            _settlements = settlements;
            _god = god;
            _camera = camera;
            UiToolkitRoot.Ensure(gameObject);
        }

        /// <summary>True when the pointer (GUI space) is over the visible window. The toolkit root already blocks world clicks.</summary>
        public bool ContainsPointer(Vector2 p)
        {
            if (!Visible || _win == null || _win.panel == null || _win.resolvedStyle.display == DisplayStyle.None) return false;
            Vector2 local = RuntimePanelUtils.ScreenToPanel(_win.panel, p * UiScale.Factor);
            return _win.worldBound.Contains(local);
        }

        public void Toggle() { Visible = !Visible; _dirty = true; }

        void Update()
        {
            if (!MainMenuPanel.IsBlocking && HotkeysAllowed() && InputService.Pressed(GameAction.Diplomacy)) { Visible = !Visible; _dirty = true; }
            if (Visible && HotkeysAllowed() && InputService.Pressed(GameAction.Cancel)) { Visible = false; return; }
            if (_pending != null)
            {
                var p = _pending;
                _pending = null;
                p();
                _dirty = true;
            }
            if (_settlements == null) return;
            if (_win == null)
            {
                if (UiToolkitRoot.Instance != null && UiToolkitRoot.Instance.Root != null) Build();
                if (_win == null) return;
            }
            bool show = Visible && !MainMenuPanel.IsBlocking;
            _win.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) { _dirty = true; return; }
            UiToolkitRoot.FitHeight(_win, WinTop, WinHeight, 150f, 360f);   // Fix pack (UI): never under the god's powers bar or off the screen
            var s = _camera != null ? _settlements.NearestSettlement(_camera.FocusDirection, 150f) : null;
            int key = s == null ? -1 : s.Id * 2 + (s.Population > 0 ? 1 : 0);
            if (key != _shownKey) _dirty = true;
            if (!_dirty && (Time.unscaledTime < _next || InputService.LeftHeld)) return;   // never rebuild under a pressed button
            _next = Time.unscaledTime + RefreshSeconds;
            _shownKey = key;
            Fill(s);
        }

        /// <summary>Hotkeys are off while an IMGUI control or a UI Toolkit text field has the keyboard.</summary>
        static bool HotkeysAllowed()
        {
            if (GUIUtility.keyboardControl != 0) return false;
            var ui = UiToolkitRoot.Instance;
            if (ui == null) return true;
            var root = ui.Root;
            if (root == null || root.panel == null || root.panel.focusController == null) return true;
            return !(root.panel.focusController.focusedElement is TextField);
        }

        enum GodAct { Peace, Alliance, Incite, War, RoyalMarriage, IntegrateVassal }

        void Queue(GodAct act, float cost, SettlementData a, SettlementData b) { _pending = () => Execute(act, cost, a, b); _dirty = true; }

        void Execute(GodAct act, float cost, SettlementData a, SettlementData b)
        {
            if (cost > 0f && !_god.TrySpend(cost)) { Notifications.Post("Бракує віри: потрібно " + cost.ToString("0")); return; }
            string msg;
            bool ok;
            switch (act)
            {
                case GodAct.Peace: ok = _settlements.GodPeace(a, b, out msg); break;
                case GodAct.Alliance: ok = _settlements.GodAlliance(a, b, out msg); break;
                case GodAct.Incite: ok = _settlements.GodIncite(a, b, out msg); break;
                case GodAct.RoyalMarriage: ok = _settlements.ArrangeRoyalMarriage90(a, b, out msg); break;
                case GodAct.IntegrateVassal: ok = _settlements.IntegrateVassal90(a, b, out msg); break;
                default: ok = _settlements.GodDeclareWar(a, b, out msg); break;
            }
            if (!ok && cost > 0f) _god.AddFaith(cost); // nothing happened: the faith is returned
            if (!string.IsNullOrEmpty(msg)) Notifications.Post(msg);
        }

        // ------------------------------------------------------------------ window

        void Build()
        {
            var ui = UiToolkitRoot.Instance;
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("Дипломатія й війни", () => Visible = false, WinWidth);
            _title = _win.Q<Label>();   // the window's title (the first label of its header)
            _win.style.left = new Length(50, LengthUnit.Percent);
            _win.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0);
            _win.style.top = WinTop;
            _win.style.height = WinHeight;
            // Fix pack (UI): tabs instead of one list of five long sections
            _tabs = new TabBar(TabNames, _tab, i => { _tab = i; _resetScroll = true; _dirty = true; });
            _win.Add(_tabs);
            // the list takes all the height between the tabs and the close button (it had a fixed max height plus a
            // spacer, so a shorter window pushed the button out and a taller one left a gap)
            _scroll = UiToolkitRoot.Scroll(4000f);
            _scroll.style.flexGrow = 1;
            _scroll.style.flexShrink = 1;
            _scroll.style.flexBasis = 0;
            _content = new VisualElement();
            _content.style.width = ContentWidth;
            _content.style.flexShrink = 0;
            _scroll.Add(_content);
            _win.Add(_scroll);
            _close = UiToolkitRoot.Button("Закрити", null, () => Visible = false);
            _close.style.marginTop = 6;
            _close.style.flexShrink = 0;
            _win.Add(_close);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
            _dirty = true;
        }

        void Fill(SettlementData s)
        {
            _dirty = false;
            if (_title != null) _title.text = "Дипломатія й війни" + (s != null ? " · «" + s.Name + "»" : "");
            _close.text = "Закрити (" + InputService.KeyName(GameAction.Diplomacy) + ")";
            Vector2 offset = _resetScroll ? Vector2.zero : _scroll.scrollOffset;
            _resetScroll = false;
            _content.Clear();
            bool alive = s != null && s.Population > 0;
            UpdateTabCaptions();   // Fix pack (UI): also fills the forecast used by the neighbours and the forecast tab
            switch (_tab)
            {
                case 0:
                    if (alive)
                    {
                        DrawSettlement(s);
                        DrawSociety(s);
                        DrawPrisoners(s);   // prisoners of war held here and our people held elsewhere
                    }
                    else NoSettlementHint();
                    break;
                case 1:
                    if (alive) DrawGodRule(s);   // Stage 21
                    else NoSettlementHint();
                    break;
                case 2:
                    if (alive) DrawNeighbours(s);
                    else NoSettlementHint();
                    break;
                case TabForecast:
                    DrawForecast(alive ? s : null);
                    break;
                default:
                    DrawWorldWars();
                    break;
            }
            _scroll.scrollOffset = offset;
        }

        void NoSettlementHint() =>
            Line(_content, "Наблизьте камеру до живого поселення, щоб побачити його раду, сусідів і війни. Вкладки «Наміри й прогноз» і «Війни світу» показують усю планету.");

        /// <summary>Fix pack (UI): the number of wars and of ready intentions on the tabs; refreshes the forecast.</summary>
        void UpdateTabCaptions()
        {
            int wars = 0;
            foreach (var x in _settlements.Settlements)
            {
                if (x.Erased || x.Wars == null) continue;
                foreach (var wr in x.Wars) if (wr.EnemyId >= x.Id) wars++;
            }
            _settlements.ForecastDiplomacy(_forecast);
            int ready = 0;
            foreach (var fc in _forecast) if (fc.Ready && fc.Intent != DiplomacyIntent.Envoys) ready++;
            if (_tabs == null) return;
            _tabs.SetText(TabForecast, ready > 0 ? TabNames[TabForecast] + " (" + ready + ")" : TabNames[TabForecast]);
            _tabs.SetText(TabWars, wars > 0 ? TabNames[TabWars] + " (" + wars + ")" : TabNames[TabWars]);
        }

        void DrawSettlement(SettlementData s)
        {
            var c = _content;

            // Stage 84: Hero Council Banner Card with Chief Portrait + Era & Policy Tags
            var hero = Card(c);
            hero.style.flexDirection = FlexDirection.Row;
            hero.style.alignItems = Align.Center;
            hero.style.paddingLeft = hero.style.paddingRight = 12;
            hero.style.paddingTop = hero.style.paddingBottom = 10;

            var chief = _settlements.LeaderOf(s);
            var portFrame = new VisualElement();
            portFrame.style.width = 66;
            portFrame.style.height = 66;
            portFrame.style.flexShrink = 0;
            portFrame.style.marginRight = 14;
            portFrame.style.backgroundColor = new Color(0.08f, 0.12f, 0.20f, 1f);
            portFrame.style.borderTopColor = portFrame.style.borderBottomColor = portFrame.style.borderLeftColor = portFrame.style.borderRightColor = new Color(0.88f, 0.70f, 0.30f, 0.88f);
            portFrame.style.borderTopWidth = portFrame.style.borderBottomWidth = portFrame.style.borderLeftWidth = portFrame.style.borderRightWidth = 2;
            portFrame.style.borderTopLeftRadius = portFrame.style.borderTopRightRadius = portFrame.style.borderBottomLeftRadius = portFrame.style.borderBottomRightRadius = 6;
            portFrame.style.alignItems = Align.Center;
            portFrame.style.justifyContent = Justify.Center;
            var pTex = chief != null ? PortraitStudio.Get(chief) : null;
            if (pTex != null)
            {
                var img = new Image { image = pTex, scaleMode = ScaleMode.ScaleToFit };
                img.style.width = 60;
                img.style.height = 60;
                portFrame.Add(img);
            }
            else
            {
                portFrame.Add(UiToolkitRoot.Icon("castle", 40f));
            }
            hero.Add(portFrame);

            var heroInfo = new VisualElement();
            heroInfo.style.flexGrow = 1;
            heroInfo.style.flexDirection = FlexDirection.Column;

            var titleRow = UiToolkitRoot.Row();
            titleRow.style.alignItems = Align.Center;
            titleRow.style.flexWrap = Wrap.Wrap;
            var chiefLbl = UiToolkitRoot.Label(
                Loc.T("Вождь: ", "Chief: ") + (chief != null ? chief.FullName + " (" + Mathf.FloorToInt(chief.AgeYears) + Loc.T(" р.)", " y.)") : Loc.T("ще не обрано", "not chosen")),
                16, UiToolkitRoot.Accent, true);
            chiefLbl.style.marginRight = 8;
            titleRow.Add(chiefLbl);
            titleRow.Add(UiToolkitRoot.Tag(Loc.Tr(CivInfo.Era((CivEra)s.Era)), new Color(0.24f, 0.44f, 0.72f, 0.95f)));
            var polTag = UiToolkitRoot.Tag(Loc.Tr(CivInfo.Policy((CivPolicy)s.Policy)), new Color(0.58f, 0.42f, 0.16f, 0.95f));
            polTag.style.marginLeft = 6;
            titleRow.Add(polTag);
            heroInfo.Add(titleRow);

            string pathDesc = Loc.T("Шлях розвитку: ", "Development path: ") + Loc.Tr(CivInfo.Path((CivPath)s.Path)) +
                              (s.Path != 0 ? " — " + Loc.Tr(CivInfo.PathEffect((CivPath)s.Path)) : Loc.T(" (з доби ремесел)", " (from Crafts Era)"));
            var pathLbl = UiToolkitRoot.Label(pathDesc, 13, UiToolkitRoot.TextDim);
            pathLbl.style.marginTop = 4;
            heroInfo.Add(pathLbl);
            hero.Add(heroInfo);

            // Stage 84: 4 Visual KPI Cards Row (Military, Treasury, Morale, War Exhaustion)
            var kpiRow = UiToolkitRoot.Row();
            kpiRow.style.width = ContentWidth;
            kpiRow.style.marginTop = 8;
            kpiRow.style.marginBottom = 8;

            float coinsNow = s.Stock != null ? s.Stock.Money : 0f;
            float dailyCoins = _settlements.DailyEconomyIncome67(s);
            kpiRow.Add(KpiTile84("fight", Loc.T("Військова сила", "Military"),
                _settlements.MilitaryStrength(s).ToString("0.0"),
                Loc.T("Перемог: ", "W: ") + s.BattlesWon + " · " + Loc.T("Воєн: ", "Wars: ") + s.WarsFought + " · " + Loc.T("Союзів: ", "Allies: ") + s.AlliancesMade,
                new Color(0.95f, 0.65f, 0.42f), -1f, false));
            kpiRow.Add(KpiTile84("money", Loc.T("Скарбниця", "Treasury"),
                coinsNow.ToString("0") + Loc.T(" мон.", " coins"),
                "+" + dailyCoins.ToString("0.0") + Loc.T("/день · Угод: ", "/day · Trades: ") + s.TradesDone,
                new Color(0.98f, 0.82f, 0.36f), -1f, false));
            kpiRow.Add(KpiTile84("inspire", Loc.T("Бойовий дух", "Morale"),
                Mathf.RoundToInt(s.Morale) + " / 100", "",
                new Color(0.42f, 0.86f, 0.48f), s.Morale / 100f, false));
            kpiRow.Add(KpiTile84("fire", Loc.T("Втома від війни", "War Exhaustion"),
                Mathf.RoundToInt(s.WarWeariness) + " / 100", "",
                new Color(0.92f, 0.42f, 0.32f), s.WarWeariness / 100f, true));
            c.Add(kpiRow);

            // Tribute / Vassal banners only when active
            if (s.TributeTo >= 0)
            {
                var lord = _settlements.GetSettlement(s.TributeTo);
                if (lord != null) WarnLine(c, "Платить данину «" + lord.Name + "» до дня " + s.TributeUntilDay);
            }
            string vassals = "";
            foreach (var o in _settlements.Settlements)
                if (o.TributeTo == s.Id && o.Population > 0) vassals += (vassals.Length > 0 ? ", " : "") + "«" + o.Name + "»";
            if (vassals.Length > 0) SmallLine(c, "Отримує данину від: " + vassals);
        }

        static VisualElement KpiTile84(string iconKey, string label, string value, string sub, Color accent, float bar01, bool isLast)
        {
            var tile = new VisualElement();
            tile.style.flexGrow = 1;
            tile.style.flexBasis = 0;
            tile.style.marginRight = isLast ? 0 : 8;
            tile.style.paddingLeft = tile.style.paddingRight = 10;
            tile.style.paddingTop = tile.style.paddingBottom = 8;
            tile.style.backgroundColor = new Color(0.08f, 0.12f, 0.21f, 0.96f);
            tile.style.borderTopColor = tile.style.borderBottomColor = tile.style.borderLeftColor = tile.style.borderRightColor = new Color(0.78f, 0.64f, 0.34f, 0.32f);
            tile.style.borderTopWidth = tile.style.borderBottomWidth = tile.style.borderLeftWidth = tile.style.borderRightWidth = 1;
            tile.style.borderTopLeftRadius = tile.style.borderTopRightRadius = tile.style.borderBottomLeftRadius = tile.style.borderBottomRightRadius = 7;

            var top = UiToolkitRoot.Row();
            top.style.alignItems = Align.Center;
            var ic = UiToolkitRoot.Icon(iconKey, 22f);
            ic.style.marginRight = 6;
            top.Add(ic);
            top.Add(UiToolkitRoot.Label(label, 12, UiToolkitRoot.TextDim));
            tile.Add(top);

            var val = UiToolkitRoot.Label(value, 16, accent, true);
            val.style.marginTop = 4;
            tile.Add(val);

            if (bar01 >= 0f)
            {
                var bg = new VisualElement();
                bg.style.height = 8;
                bg.style.marginTop = 6;
                bg.style.backgroundColor = new Color(0.03f, 0.05f, 0.09f, 0.90f);
                bg.style.borderTopLeftRadius = bg.style.borderTopRightRadius = bg.style.borderBottomLeftRadius = bg.style.borderBottomRightRadius = 4;
                bg.style.overflow = Overflow.Hidden;
                var fill = new VisualElement();
                fill.style.height = new Length(100, LengthUnit.Percent);
                fill.style.width = new Length(Mathf.Clamp01(bar01) * 100f, LengthUnit.Percent);
                fill.style.backgroundColor = accent;
                bg.Add(fill);
                tile.Add(bg);
            }
            else if (!string.IsNullOrEmpty(sub))
            {
                var sl = UiToolkitRoot.Label(sub, 11, UiToolkitRoot.TextDim);
                sl.style.marginTop = 3;
                tile.Add(sl);
            }
            return tile;
        }

        static string Traits(VillagerData v)
        {
            var t = v.Traits != null ? v.Traits.Describe() : null;
            return t != null && t.Count > 0 ? ", " + string.Join(", ", t).ToLowerInvariant() : "";
        }

        void DrawSociety(SettlementData s)
        {
            var c = _content;
            var card = Card(c);
            card.style.paddingLeft = card.style.paddingRight = 12;
            card.style.paddingTop = card.style.paddingBottom = 9;

            var hRow = UiToolkitRoot.Row();
            hRow.style.alignItems = Align.Center;
            hRow.style.marginBottom = 6;
            var ic = UiToolkitRoot.Icon("socialize", 20f);
            ic.style.marginRight = 6;
            hRow.Add(ic);
            hRow.Add(UiToolkitRoot.Label(Loc.T("Суспільство та події", "Society & Events"), 14, UiToolkitRoot.Accent, true));
            card.Add(hRow);

            // Compact visual stat pills instead of a dry text line
            var pills = UiToolkitRoot.Row();
            pills.style.flexWrap = Wrap.Wrap;
            pills.style.marginBottom = 4;
            AddSocPill84(pills, Loc.T("Бійки", "Brawls"), s.Brawls, true);
            AddSocPill84(pills, Loc.T("Пакості", "Mischief"), s.Pranks, true);
            AddSocPill84(pills, Loc.T("Романи", "Affairs"), s.Affairs, false);
            AddSocPill84(pills, Loc.T("Зради", "Betrayals"), s.Betrayals, true);
            AddSocPill84(pills, Loc.T("Розлучення", "Divorces"), s.Divorces, true);
            AddSocPill84(pills, Loc.T("Нові роди", "New Clans"), s.NewClans, false);
            AddSocPill84(pills, Loc.T("Усиновлення", "Adoptions"), s.Adoptions, false);
            card.Add(pills);

            var rt = _settlements.GetRuntime(s.Id);
            if (rt == null) return;
            string romances = "", rascals = "", defectors = "";
            foreach (var v in rt.Residents)
            {
                if (!v.Alive) continue;
                if (v.LoverId >= 0 && v.Id < v.LoverId)
                {
                    var l = rt.GetVillager(v.LoverId);
                    if (l != null) romances += (romances.Length > 0 ? "; " : "") + v.FirstName + " + " + l.FirstName + (v.IsMarried || l.IsMarried ? Loc.T(" (зрада)", " (affair)") : "");
                }
                if (v.Misdeeds >= 2) rascals += (rascals.Length > 0 ? ", " : "") + v.FirstName + " (" + v.Misdeeds + ")";
                if (v.Defector) defectors += (defectors.Length > 0 ? ", " : "") + v.FirstName;
            }
            if (romances.Length > 0) SmallLine(card, Loc.T("Таємні романи: ", "Secret affairs: ") + romances);
            if (rascals.Length > 0) SmallLine(card, Loc.T("Бешкетники (провини): ", "Troublemakers (crimes): ") + rascals);
            if (defectors.Length > 0) SmallLine(card, Loc.T("Перебіжчики: ", "Defectors: ") + defectors);
        }

        static void AddSocPill84(VisualElement parent, string name, int count, bool isNegative)
        {
            var pill = new VisualElement();
            pill.style.flexDirection = FlexDirection.Row;
            pill.style.alignItems = Align.Center;
            pill.style.paddingLeft = pill.style.paddingRight = 8;
            pill.style.paddingTop = pill.style.paddingBottom = 3;
            pill.style.marginRight = 6;
            pill.style.marginBottom = 5;
            pill.style.backgroundColor = count > 0
                ? (isNegative ? new Color(0.26f, 0.11f, 0.13f, 0.95f) : new Color(0.14f, 0.24f, 0.18f, 0.95f))
                : new Color(0.06f, 0.09f, 0.16f, 0.90f);
            pill.style.borderTopColor = pill.style.borderBottomColor = pill.style.borderLeftColor = pill.style.borderRightColor = count > 0
                ? (isNegative ? new Color(0.92f, 0.42f, 0.36f, 0.55f) : new Color(0.42f, 0.85f, 0.52f, 0.55f))
                : new Color(0.55f, 0.65f, 0.82f, 0.22f);
            pill.style.borderTopWidth = pill.style.borderBottomWidth = pill.style.borderLeftWidth = pill.style.borderRightWidth = 1;
            pill.style.borderTopLeftRadius = pill.style.borderTopRightRadius = pill.style.borderBottomLeftRadius = pill.style.borderBottomRightRadius = 10;

            pill.Add(UiToolkitRoot.Label(name + ": ", 12, UiToolkitRoot.TextDim));
            Color numCol = count > 0 ? (isNegative ? new Color(1f, 0.62f, 0.52f) : new Color(0.62f, 0.95f, 0.68f)) : UiToolkitRoot.Text;
            pill.Add(UiToolkitRoot.Label(count.ToString(), 12, numCol, true));
            parent.Add(pill);
        }

        void DrawNeighbours(SettlementData s)
        {
            var c = _content;
            Header(c, "Сусіди");
            if (s.Contacts == null || s.Contacts.Count == 0)
            {
                SmallLine(c, "Поселення ще не знає сусідів. Дослідники, каравани та картографія допоможуть їх знайти.");
                return;
            }
            SmallLine(c, "Віра: " + _god.Faith.ToString("0") + ". Примирити " + PeaceCost + " · союз " + AllianceCost + " · ворожнеча " + InciteCost + " · війна " + WarCost);
            for (int k = 0; k < s.Contacts.Count; k++)
            {
                var o = _settlements.GetSettlement(s.Contacts[k]);
                if (o == null || o.Erased || o.Population <= 0) continue;   // Stage 51: never show extinct settlements in neighbors
                float rel = _settlements.Relation(s, o);
                string status;
                var war = SettlementManager.WarWith(s, o.Id);
                if (o.Population == 0) status = o.AbsorbedBy >= 0 ? "підкорене" : "вимерле";
                else if (war != null) status = "ВІЙНА з дня " + war.StartDay + ", битв " + war.Battles + ", загинуло " + war.Fallen + "/" + war.EnemyFallen;
                else if (_settlements.IsAllied(s, o)) status = "союзники";
                else if (_settlements.HasTruce(s, o)) status = "перемир'я ще " + _settlements.TruceDaysLeft(s, o) + " дн.";   // Fix pack (UI): days left
                else status = SettlementManager.RelationLabel(rel);
                if (o.TributeTo == s.Id) status += ", платить нам данину";
                float grievance = _settlements.GrievanceAgainst(s, o.Id);

                var card = Card(c);
                // Fix pack (UI): the name and a coloured state badge on one line, the relation as a bar with the councils'
                // thresholds, then the details and the forecast (was one long line wrapping in the middle of a word)
                var head = UiToolkitRoot.Row();
                head.style.marginBottom = 2;
                var name = UiToolkitRoot.Label("«" + o.Name + "» · " + o.Population + " мешк.", 15, UiToolkitRoot.Text, true);
                name.style.flexGrow = 1;
                head.Add(name);
                head.Add(UiToolkitRoot.Tag(StateTag(s, o, war != null, rel), StateColor(s, o, war != null, rel)));
                card.Add(head);
                RelationBar(card, rel);
                SmallLine(card, "Стан: " + status);
                NeighbourForecast(card, s, o);
                SmallLine(card, "Їхня сила " + _settlements.MilitaryStrength(o).ToString("0.0") + " · курс: " + CivInfo.Policy((CivPolicy)o.Policy) +
                                " · " + CivInfo.Era((CivEra)o.Era) + (grievance > 1f ? " · образа " + grievance.ToString("0") : ""));
                if (o.Population > 0)
                {
                    var row = ButtonRow(card);
                    if (war != null)
                        row.Add(PowerButton("Примирити", PeaceCost, "reconcile", () => Queue(GodAct.Peace, PeaceCost, s, o)));
                    else
                    {
                        if (!_settlements.IsAllied(s, o)) row.Add(PowerButton("Благословити союз", AllianceCost, "matchmake", () => Queue(GodAct.Alliance, AllianceCost, s, o)));
                        if (!_settlements.IsAllied(s, o)) row.Add(PowerButton("Династичний шлюб", 25f, "blessmarriage", () => Queue(GodAct.RoyalMarriage, 25f, s, o)));
                        if (o.TributeTo == s.Id) row.Add(PowerButton("Інтегрувати васала (120 м.)", 0f, "castle", () => Queue(GodAct.IntegrateVassal, 0f, s, o)));
                        row.Add(PowerButton("Посіяти ворожнечу", InciteCost, "curse", () => Queue(GodAct.Incite, InciteCost, s, o)));
                        row.Add(PowerButton("Наказати війну", WarCost, "fight", () => Queue(GodAct.War, WarCost, s, o)));
                        // Stage 67: Buy & Merge neighbor settlement for treasury coins!
                        float buyPrice = _settlements.BuyoutPrice67(s, o);
                        bool canBuy = s.Stock != null && s.Stock.Money >= buyPrice;
                        var buyBtn = Btn("Купити й об'єднати (" + buyPrice.ToString("0") + " мон.)", "money", () =>
                        {
                            _pending = () =>
                            {
                                _settlements.BuyAndMergeSettlement67(s, o, out string bMsg);
                                if (!string.IsNullOrEmpty(bMsg)) Notifications.Post(bMsg);
                                _dirty = true;
                            };
                        }, 26f);
                        Enable(buyBtn, canBuy);
                        row.Add(buyBtn);
                    }
                }
            }
            Gap(c);
        }

        /// <summary>A power button (greyed out without enough faith).</summary>
        Button PowerButton(string label, float cost, string icon, System.Action click)
        {
            var b = Btn(label + " (" + cost.ToString("0") + ")", icon, click, 26f);
            Enable(b, _god.Faith >= cost);
            return b;
        }

        /// <summary>
        /// Stage 21: the god's will over the whole village: its law (mild / usual / harsh: who is exiled or put to
        /// death), what the community works on first, whether it takes in exiles, peace with everyone, a feast,
        /// its hearth (cleared or brought back) and who leads it. Every choice goes to the journal of interventions.
        /// </summary>
        void DrawGodRule(SettlementData s)
        {
            var rt = _settlements.GetRuntime(s.Id);
            if (rt == null || rt.Population == 0) return;
            var c = _content;

            // Card 1: Laws & Community Work
            var c1 = Card(c);
            AddCardHeader84(c1, "trial", Loc.T("Закони та праця громади", "Law & Community Work"));
            string[] laws = { "М'який закон", "Звичайний", "Суворий закон" };
            var lawRow = LabeledRow(c1, "Закон:");
            for (int i = 0; i < 3; i++)
            {
                int li = i;
                var b = Btn(laws[i], null, () =>
                {
                    if (s.GodLaw == li) return;
                    s.GodLaw = li;
                    _settlements.LogSettlementDeed(s, "закон: " + laws[li].ToLowerInvariant(), li == 0 ? "нікого не страчують, виганяють лише закоренілих" : li == 2 ? "за провини швидко виганяють і страчують" : "громада судить за звичаєм");
                    _dirty = true;
                }, 26f);
                UiToolkitRoot.SetOn(b, s.GodLaw == i);
                lawRow.Add(b);
            }
            string[] focus = { "Усе рівно", "Їжа понад усе", "Деревина", "Будівництво" };
            int cur = FocusOf(s);
            var focusRow = LabeledRow(c1, "Праця громади:");
            for (int i = 0; i < 4; i++)
            {
                int fi = i;
                var b = Btn(focus[i], null, () =>
                {
                    if (FocusOf(s) == fi) return;
                    s.FoodPriority = fi == 1 ? Jobs.TaskPriority.High : Jobs.TaskPriority.Normal;
                    s.WoodPriority = fi == 2 ? Jobs.TaskPriority.High : Jobs.TaskPriority.Normal;
                    s.BuildPriority = fi == 3 ? Jobs.TaskPriority.High : Jobs.TaskPriority.Normal;
                    _settlements.LogSettlementDeed(s, "громада працює: " + focus[fi].ToLowerInvariant(), null);
                    _dirty = true;
                }, 26f);
                UiToolkitRoot.SetOn(b, cur == i);
                focusRow.Add(b);
            }

            // Card 2: Military Draft
            var c2 = Card(c);
            AddCardHeader84(c2, "fight", Loc.T("Військовий обов'язок", "Military Draft"));
            var draftRow = LabeledRow(c2, "На війну йдуть:");
            int draft = SettlementManager.EffectiveDraft(s);
            for (int i = SettlementManager.DraftMen; i <= SettlementManager.DraftEveryone; i++)
            {
                int di = i;
                var b = Btn(SettlementManager.DraftNames[i], null, () =>
                {
                    if (s.WarDraft == di && !s.WarDraftByCouncil) return;
                    _settlements.GodSetDraft(s, di);
                    _dirty = true;
                }, 26f);
                UiToolkitRoot.SetOn(b, draft == i);
                draftRow.Add(b);
            }
            if (s.WarDraftByCouncil) SmallLine(c2, "Призов обрала рада поселення: ворог сильніший. Бог може змінити.");
            else if (SettlementManager.DraftRule(s) == SettlementManager.DraftCustom) SmallLine(c2, "Звичай громади: на війну йдуть дорослі чоловіки й жінки.");

            // Card 3: Divine Decrees & Appoint New Chief (with candidate portraits!)
            var c3 = Card(c);
            AddCardHeader84(c3, "castle", Loc.T("Божественні укази та зміна вождя", "Divine Decrees & Appoint Chief"));
            var actRow = LabeledRow(c3, "Громада:");
            actRow.Add(Btn(s.GodNoExiles ? "Вигнанців не приймають" : "Вигнанців приймають", "reconcile", () =>
            {
                s.GodNoExiles = !s.GodNoExiles;
                _settlements.LogSettlementDeed(s, s.GodNoExiles ? "не приймати вигнанців" : "приймати вигнанців", null);
                _dirty = true;
            }, 28f));
            int wars = WarsOf(s);
            var peace = Btn("Мир з усіма (" + (PeaceCost * wars).ToString("0") + ")", "reconcile", () => { _pending = () => PeaceWithAll(s); _dirty = true; }, 28f);
            Enable(peace, wars > 0 && _god.Faith >= PeaceCost * wars);
            actRow.Add(peace);
            actRow.Add(Btn("Свято (" + GodPowerInfo.Cost(GodPower.Festival).ToString("0") + ")", "festival", () =>
            {
                _pending = () =>
                {
                    _god.Apply(GodPower.Festival, s.Center, null, out string m);
                    if (m != null) Notifications.Post(m);
                };
                _dirty = true;
            }, 28f));

            var cands = new List<VillagerData>();
            foreach (var v in rt.Residents)
                if (v.Alive && !v.IsCaptive && v.Id != s.LeaderId && v.AgeYears >= 18f) cands.Add(v);
            cands.Sort((a, b) => (b.Victories * 2 - b.Misdeeds * 3 + SocialUtil.CountFriends(b)).CompareTo(a.Victories * 2 - a.Misdeeds * 3 + SocialUtil.CountFriends(a)));
            if (cands.Count > 0)
            {
                var leaderRow = LabeledRow(c3, "Новий вождь:");
                for (int i = 0; i < cands.Count && i < 3; i++)
                {
                    var cand = cands[i];
                    var cBtn = new Button(() =>
                    {
                        _pending = () => _settlements.GodMakeLeader(cand, out _);
                        _dirty = true;
                    });
                    cBtn.style.flexDirection = FlexDirection.Row;
                    cBtn.style.alignItems = Align.Center;
                    cBtn.style.height = 38;
                    cBtn.style.paddingLeft = 5;
                    cBtn.style.paddingRight = 10;
                    cBtn.style.marginRight = 8;
                    cBtn.style.marginBottom = 4;
                    cBtn.style.backgroundColor = new Color(0.11f, 0.16f, 0.27f, 0.96f);
                    cBtn.style.borderTopColor = cBtn.style.borderBottomColor = cBtn.style.borderLeftColor = cBtn.style.borderRightColor = new Color(0.86f, 0.68f, 0.30f, 0.55f);
                    cBtn.style.borderTopWidth = cBtn.style.borderBottomWidth = cBtn.style.borderLeftWidth = cBtn.style.borderRightWidth = 1;
                    cBtn.style.borderTopLeftRadius = cBtn.style.borderTopRightRadius = cBtn.style.borderBottomLeftRadius = cBtn.style.borderBottomRightRadius = 6;

                    var pTex = PortraitStudio.Get(cand);
                    if (pTex != null)
                    {
                        var img = new Image { image = pTex, scaleMode = ScaleMode.ScaleToFit };
                        img.style.width = 28;
                        img.style.height = 28;
                        img.style.marginRight = 6;
                        cBtn.Add(img);
                    }
                    cBtn.Add(UiToolkitRoot.Label(cand.FirstName + " (" + Mathf.FloorToInt(cand.AgeYears) + ")", 13, UiToolkitRoot.Text, true));
                    leaderRow.Add(cBtn);
                }
            }
        }

        static void AddCardHeader84(VisualElement card, string iconKey, string title)
        {
            var row = UiToolkitRoot.Row();
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 6;
            var ic = UiToolkitRoot.Icon(iconKey, 20f);
            ic.style.marginRight = 7;
            row.Add(ic);
            row.Add(UiToolkitRoot.Label(title, 14, UiToolkitRoot.Accent, true));
            card.Add(row);
        }

        readonly List<VillagerData> _held = new List<VillagerData>();
        readonly List<VillagerData> _ours = new List<VillagerData>();

        /// <summary>Prisoners of war held by the settlement (ransom, forced labour, release) and its own people held elsewhere.</summary>
        void DrawPrisoners(SettlementData s)
        {
            var c = _content;
            Header(c, "Полонені");
            _settlements.CaptivesHeldBy(s, _held);
            _settlements.CaptivesFrom(s, _ours);
            if (_held.Count == 0) SmallLine(c, "«" + s.Name + "» не тримає полонених.");
            foreach (var v in _held)
            {
                var p = v;
                var home = _settlements.GetSettlement(p.HomeSettlementBeforeCapture);
                var card = Card(c);
                Line(card, p.FullName + " (" + Mathf.FloorToInt(p.AgeYears) + " р.) з «" + (home != null ? home.Name : "?") + "» · здоров'я " + Mathf.RoundToInt(p.Health));
                SmallLine(card, _settlements.CaptiveStatus(p) ?? "");
                var row = ButtonRow(card);
                var ransom = Btn("Вимагати викуп", null, () => QueueCaptive(p, 0), 24f);
                UiToolkitRoot.SetOn(ransom, p.CaptiveMode == SettlementManager.CaptiveHeld);
                row.Add(ransom);
                var labour = Btn("На роботи", null, () => QueueCaptive(p, 1), 24f);
                UiToolkitRoot.SetOn(labour, p.CaptiveMode == SettlementManager.CaptiveLabour);
                row.Add(labour);
                row.Add(Btn("Відпустити", "reconcile", () => QueueCaptive(p, 2), 24f));
            }
            if (_ours.Count > 0)
            {
                string line = "";
                foreach (var v in _ours)
                {
                    var where = _settlements.GetSettlement(v.SettlementId);
                    line += (line.Length > 0 ? "; " : "") + v.FirstName + " у «" + (where != null ? where.Name : "?") + "»" +
                            (v.CaptiveMode == SettlementManager.CaptiveLabour ? " (примусова праця)" : " (викуп " + v.RansomAsked + " монет)");
                }
                WarnLine(c, "Наші люди в полоні: " + line);
            }
            _held.Clear();
            _ours.Clear();
            Gap(c);
        }

        void QueueCaptive(VillagerData v, int act)
        {
            _pending = () =>
            {
                string m;
                bool ok;
                if (act == 0) ok = _settlements.CaptorDemandRansom(v, out m);
                else if (act == 1) ok = _settlements.CaptorSendToLabour(v, out m);
                else ok = _settlements.CaptorRelease(v, out m);
                if (!ok && !string.IsNullOrEmpty(m)) Notifications.Post(m);
            };
            _dirty = true;
        }

        static int FocusOf(SettlementData s) =>
            s.FoodPriority == Jobs.TaskPriority.High ? 1 : s.WoodPriority == Jobs.TaskPriority.High ? 2 : s.BuildPriority == Jobs.TaskPriority.High ? 3 : 0;

        int WarsOf(SettlementData s)
        {
            int wars = 0;
            if (s.Contacts != null)
                foreach (int id in s.Contacts)
                {
                    var o = _settlements.GetSettlement(id);
                    if (o != null && SettlementManager.WarWith(s, o.Id) != null) wars++;
                }
            return wars;
        }

        void PeaceWithAll(SettlementData s)
        {
            int wars = WarsOf(s);
            if (wars == 0 || !_god.TrySpend(PeaceCost * wars)) return;
            foreach (int id in s.Contacts.ToArray())
            {
                var o = _settlements.GetSettlement(id);
                if (o != null && SettlementManager.WarWith(s, o.Id) != null) _settlements.GodPeace(s, o, out _);
            }
            _settlements.LogSettlementDeed(s, "мир з усіма сусідами", "війн закінчено: " + wars);
        }

        void DrawWorldWars()
        {
            var c = _content;
            Header(c, "Війни світу");
            int n = 0;
            foreach (var s in _settlements.Settlements)
            {
                if (s.Erased) continue;   // Stage 14
                if (s.Wars == null) continue;
                foreach (var w in s.Wars)
                {
                    if (w.EnemyId < s.Id) continue; // each pair once
                    var e = _settlements.GetSettlement(w.EnemyId);
                    if (e == null) continue;
                    n++;
                    string helper = w.HelpingId >= 0 ? " (за союзника)" : "";
                    // Fix pack (UI): one card per war instead of one long wrapped line
                    var card = Card(c);
                    var head = UiToolkitRoot.Row();
                    var title = UiToolkitRoot.Label("«" + s.Name + "» проти «" + e.Name + "»" + helper, 14, UiToolkitRoot.Text, true);
                    title.style.flexGrow = 1;
                    head.Add(title);
                    head.Add(UiToolkitRoot.Tag("рахунок " + w.Score.ToString("+0;-0;0"), w.Score > 0 ? AllyColor : w.Score < 0 ? UiToolkitRoot.Warn : UiToolkitRoot.TextDim));
                    card.Add(head);
                    SmallLine(card, "З дня " + w.StartDay + " · битв " + w.Battles + " · загинуло " + w.Fallen + " / " + w.EnemyFallen + " · причина: " + w.Cause);
                }
            }
            if (n == 0) SmallLine(c, "На планеті мир.");
            else SmallLine(c, "Як можуть скінчитися ці війни — у вкладці «Наміри й прогноз».");   // Fix pack (UI)
            var bands = _settlements.Warbands;
            if (bands.Count > 0)
            {
                Header(c, "Походи");
                foreach (var wb in bands)
                {
                    var from = _settlements.GetSettlement(wb.FromId);
                    var to = _settlements.GetSettlement(wb.ToId);
                    if (from == null || to == null) continue;
                    float left = wb.Phase == 1 ? wb.BattleMinutes : Mathf.Max(0f, wb.Distance - wb.Travelled) / SettlementManager.WarbandSpeed;
                    SmallLine(c, "«" + from.Name + "» → «" + to.Name + "»: " + wb.Members.Count + " воїнів, " + wb.PhaseName +
                                 (wb.LedByGod ? " (веде бог)" : "") + ", ще ~" + Mathf.CeilToInt(left / 60f) + " год.");
                }
            }
        }

        // ------------------------------------------------------------------ small UI Toolkit helpers

        static Label Header(VisualElement parent, string text)
        {
            var l = UiToolkitRoot.Label(text, 16, UiToolkitRoot.Accent, true);
            l.style.marginTop = 4;
            l.style.marginBottom = 3;
            l.style.flexShrink = 0;
            parent.Add(l);
            return l;
        }

        static Label Line(VisualElement parent, string text) => AddLabel(parent, text, 14, UiToolkitRoot.Text);

        static Label SmallLine(VisualElement parent, string text) => AddLabel(parent, text, 13, UiToolkitRoot.TextDim);

        static Label WarnLine(VisualElement parent, string text) => AddLabel(parent, text, 14, UiToolkitRoot.Warn);

        static Label AddLabel(VisualElement parent, string text, int size, Color color)
        {
            var l = UiToolkitRoot.Label(text, size, color);
            l.style.marginBottom = 2;
            l.style.flexShrink = 0;
            parent.Add(l);
            return l;
        }

        static void Gap(VisualElement parent, float height = 6f)
        {
            var e = new VisualElement();
            e.style.height = height;
            e.style.flexShrink = 0;
            parent.Add(e);
        }

        /// <summary>Label + bar row (morale, war weariness), like UiStyles.BarRow.</summary>
        static void BarRow(VisualElement parent, string label, float value01, Color color)
        {
            var row = UiToolkitRoot.Row();
            row.style.flexShrink = 0;
            row.style.marginBottom = 3;
            var l = UiToolkitRoot.Label(label, 13, UiToolkitRoot.TextDim);
            l.style.width = 170;
            l.style.flexShrink = 0;
            row.Add(l);
            var bar = new VisualElement();
            bar.style.flexGrow = 1;     // Fix pack (UI): was a fixed 380 px; now fills the row up to the value
            bar.style.height = 10;
            bar.style.flexShrink = 1;
            bar.style.backgroundColor = new Color(0f, 0f, 0f, 0.5f);
            bar.style.borderTopLeftRadius = bar.style.borderTopRightRadius = bar.style.borderBottomLeftRadius = bar.style.borderBottomRightRadius = 3;
            bar.style.overflow = Overflow.Hidden;
            var fill = new VisualElement();
            fill.style.width = new Length(Mathf.Clamp01(value01) * 100f, LengthUnit.Percent);
            fill.style.height = new Length(100f, LengthUnit.Percent);
            fill.style.backgroundColor = color;
            bar.Add(fill);
            row.Add(bar);
            var value = UiToolkitRoot.Label(Mathf.RoundToInt(Mathf.Clamp01(value01) * 100f) + " / 100", 13, UiToolkitRoot.TextDim);
            value.style.width = 70;
            value.style.flexShrink = 0;
            value.style.whiteSpace = WhiteSpace.NoWrap;
            value.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(value);
            parent.Add(row);
        }

        /// <summary>Stage 84: Solid dark-slate card with subtle antique gold rim for all Diplomacy tabs.</summary>
        static VisualElement Card(VisualElement parent)
        {
            var card = new VisualElement();
            card.style.width = ContentWidth - 4f;
            card.style.flexShrink = 0;
            card.style.marginBottom = 8;
            card.style.paddingLeft = card.style.paddingRight = 12;
            card.style.paddingTop = card.style.paddingBottom = 9;
            card.style.backgroundColor = new Color(0.08f, 0.12f, 0.21f, 0.96f);
            card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor =
                new Color(UiToolkitRoot.PanelBorder.r, UiToolkitRoot.PanelBorder.g, UiToolkitRoot.PanelBorder.b, 0.38f);
            card.style.borderTopWidth = card.style.borderBottomWidth = card.style.borderLeftWidth = card.style.borderRightWidth = 1;
            card.style.borderTopLeftRadius = card.style.borderTopRightRadius = card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 8;
            parent.Add(card);
            return card;
        }

        /// <summary>A row of buttons that wraps to a new line instead of squeezing them.</summary>
        static VisualElement ButtonRow(VisualElement parent)
        {
            var r = UiToolkitRoot.Row();
            r.style.flexWrap = Wrap.Wrap;
            r.style.flexShrink = 0;
            r.style.marginTop = 2;
            r.style.marginBottom = 2;
            parent.Add(r);
            return r;
        }

        static Button Btn(string text, string icon, System.Action click, float height)
        {
            var b = UiToolkitRoot.Button(text, icon, click);
            b.style.height = height;
            UiToolkitRoot.SetButtonFontSize(b, 13);   // Fix pack 4: icon buttons keep their caption in a child label
            b.style.marginTop = 2;
            b.style.marginBottom = 2;
            return b;
        }

        // ------------------------------------------------------------------ Fix pack (UI): intentions and forecast

        /// <summary>
        /// Fix pack (UI): «Наміри й прогноз»: who is heading towards an alliance, a war, tribute or peace with whom, from
        /// SettlementManager.ForecastDiplomacy (the councils' own rules and thresholds; nothing is rolled or changed here).
        /// </summary>
        void DrawForecast(SettlementData here)
        {
            var c = _content;
            if (here != null)
            {
                var filter = LabeledRow(c, "Показати:");
                var all = Btn("Уся планета", null, () => { _forecastHereOnly = false; _resetScroll = true; _dirty = true; }, 26f);
                UiToolkitRoot.SetOn(all, !_forecastHereOnly);
                filter.Add(all);
                var mine = Btn("Лише «" + here.Name + "»", null, () => { _forecastHereOnly = true; _resetScroll = true; _dirty = true; }, 26f);
                UiToolkitRoot.SetOn(mine, _forecastHereOnly);
                filter.Add(mine);
            }
            _shownForecast.Clear();
            foreach (var fc in _forecast)
                if (here == null || !_forecastHereOnly || fc.Actor == here || fc.Other == here) _shownForecast.Add(fc);
            _shownForecast.Sort(CompareForecast);
            int shown = 0;
            shown += ForecastGroup(c, "Війни: як можуть скінчитися", DiplomacyIntent.Peace, DiplomacyIntent.Conquest);
            shown += ForecastGroup(c, "Об'єднання поселень", DiplomacyIntent.Union, DiplomacyIntent.Union);
            shown += ForecastGroup(c, "Загроза війни й данини", DiplomacyIntent.War, DiplomacyIntent.Tribute);
            shown += ForecastGroup(c, "Можливі союзи", DiplomacyIntent.Alliance, DiplomacyIntent.Alliance);
            shown += ForecastGroup(c, "Союзи під загрозою", DiplomacyIntent.BreakAlliance, DiplomacyIntent.BreakAlliance);
            shown += ForecastGroup(c, "Посли миру", DiplomacyIntent.Envoys, DiplomacyIntent.Envoys);
            if (shown == 0)
            {
                var empty = Card(c);
                SmallLine(empty, here != null && _forecastHereOnly
                    ? "«" + here.Name + "» поки не наближається ні до союзу, ні до війни."
                    : "Поки ніхто не наближається ні до союзу, ні до війни: сусіди живуть спокійно.");
            }
            var legend = Card(c);
            SmallLine(legend, Loc.T(
                "Пороги стосунків (-100…100): союз ≥ +60 · розрив < +15 · суперечка < -50 · війна < -60.",
                "Relation thresholds (-100…100): Alliance ≥ +60 · Break < +15 · Dispute < -50 · War < -60."));
        }

        static int CompareForecast(DiplomacyForecast a, DiplomacyForecast b)
        {
            if (a.Ready != b.Ready) return a.Ready ? -1 : 1;
            if (a.Certain != b.Certain) return a.Certain ? -1 : 1;
            return b.Closeness01.CompareTo(a.Closeness01);
        }

        int ForecastGroup(VisualElement c, string title, DiplomacyIntent first, DiplomacyIntent second)
        {
            int n = 0;
            foreach (var fc in _shownForecast)
            {
                if (fc.Intent != first && fc.Intent != second) continue;
                if (n == 0) Header(c, title);
                if (n < MaxForecastRows) ForecastCard(c, fc);
                n++;
            }
            if (n > MaxForecastRows) SmallLine(c, "…і ще " + (n - MaxForecastRows) + ". Наблизьте камеру до поселення й оберіть «Лише …», щоб побачити його наміри.");
            return n;
        }

        void ForecastCard(VisualElement parent, DiplomacyForecast fc)
        {
            var card = Card(parent);
            var head = UiToolkitRoot.Row();
            head.style.marginBottom = 2;
            var who = UiToolkitRoot.Label(PairText(fc), 14, UiToolkitRoot.Text, true);
            who.style.flexGrow = 1;
            head.Add(who);
            head.Add(UiToolkitRoot.Tag(IntentName(fc.Intent), IntentColor(fc.Intent)));
            head.Add(UiToolkitRoot.Tag(WhenText(fc), fc.Ready ? UiToolkitRoot.Accent : UiToolkitRoot.TextDim));
            card.Add(head);
            ProgressRow(card, fc.Closeness01, IntentColor(fc.Intent), fc.Measure);
            if (!string.IsNullOrEmpty(fc.Reason)) SmallLine(card, "Чому: " + fc.Reason + ".");
            if (!string.IsNullOrEmpty(fc.Missing)) AddLabel(card, "Бракує: " + fc.Missing + ".", 13, new Color(1f, 0.78f, 0.55f));
        }

        /// <summary>The strongest intention between the shown settlement and one neighbour, on its card.</summary>
        void NeighbourForecast(VisualElement card, SettlementData s, SettlementData o)
        {
            DiplomacyForecast best = null;
            foreach (var fc in _forecast)
            {
                if (fc.Intent == DiplomacyIntent.Envoys) continue;
                bool pair = (fc.Actor == s && fc.Other == o) || (fc.Actor == o && fc.Other == s);
                if (pair && (best == null || CompareForecast(fc, best) < 0)) best = fc;
            }
            if (best == null) return;
            AddLabel(card, "Прогноз: " + PairText(best) + " — " + WhenText(best) + ".", 13, IntentColor(best.Intent));
        }

        static string PairText(DiplomacyForecast fc)
        {
            string a = "«" + (fc.Actor != null ? fc.Actor.Name : "?") + "»", b = "«" + (fc.Other != null ? fc.Other.Name : "?") + "»";
            switch (fc.Intent)
            {
                case DiplomacyIntent.Alliance: return a + " і " + b + " можуть укласти союз";
                case DiplomacyIntent.BreakAlliance: return a + " і " + b + " можуть розірвати союз";
                case DiplomacyIntent.War: return a + " може оголосити війну " + b;
                case DiplomacyIntent.Tribute: return a + " може вимагати данину від " + b;
                case DiplomacyIntent.Envoys: return a + " може надіслати послів миру до " + b;
                case DiplomacyIntent.Conquest: return a + " підкорює " + b;
                case DiplomacyIntent.Union: return a + " і " + b + " об'єднуються в одне поселення";   // Fix pack 6B
                default: return a + " і " + b + " можуть укласти мир";
            }
        }

        static string IntentName(DiplomacyIntent i)
        {
            switch (i)
            {
                case DiplomacyIntent.Alliance: return "союз";
                case DiplomacyIntent.BreakAlliance: return "розрив союзу";
                case DiplomacyIntent.War: return "війна";
                case DiplomacyIntent.Tribute: return "данина";
                case DiplomacyIntent.Envoys: return "посли";
                case DiplomacyIntent.Conquest: return "завоювання";
                case DiplomacyIntent.Union: return "об'єднання";   // Fix pack 6B
                default: return "мир";
            }
        }

        static Color IntentColor(DiplomacyIntent i)
        {
            switch (i)
            {
                case DiplomacyIntent.Union:   // Fix pack 6B: coloured like an alliance
                case DiplomacyIntent.Alliance: return AllyColor;
                case DiplomacyIntent.BreakAlliance: return UiToolkitRoot.Accent;
                case DiplomacyIntent.War:
                case DiplomacyIntent.Conquest: return UiToolkitRoot.Warn;
                case DiplomacyIntent.Tribute: return TributeColor;
                default: return PeaceColor;
            }
        }

        static string WhenText(DiplomacyForecast fc)
        {
            if (fc.Certain) return "наступного дня";
            if (fc.Ready) return fc.DailyChance > 0f ? "може статися будь-якого дня · ~" + Mathf.RoundToInt(fc.DailyChance * 100f) + "% щодня" : "може статися будь-якого дня";
            if (fc.DaysEstimate > 0) return "≈ " + fc.DaysEstimate + " дн. до порогу";
            return "поки далеко";
        }

        /// <summary>A short bar (0..1) with its caption on the right.</summary>
        static void ProgressRow(VisualElement parent, float value01, Color color, string caption)
        {
            var row = UiToolkitRoot.Row();
            row.style.marginTop = 2;
            row.style.marginBottom = 3;
            var bar = new VisualElement();
            bar.style.width = 180;
            bar.style.height = 8;
            bar.style.flexShrink = 0;
            bar.style.marginRight = 8;
            bar.style.backgroundColor = new Color(0f, 0f, 0f, 0.5f);
            bar.style.borderTopLeftRadius = bar.style.borderTopRightRadius = bar.style.borderBottomLeftRadius = bar.style.borderBottomRightRadius = 3;
            bar.style.overflow = Overflow.Hidden;
            var fill = new VisualElement();
            fill.style.width = new Length(Mathf.Clamp01(value01) * 100f, LengthUnit.Percent);
            fill.style.height = new Length(100f, LengthUnit.Percent);
            fill.style.backgroundColor = color;
            bar.Add(fill);
            row.Add(bar);
            if (!string.IsNullOrEmpty(caption)) row.Add(UiToolkitRoot.Label(caption, 13, UiToolkitRoot.TextDim));
            parent.Add(row);
        }

        /// <summary>Fix pack (UI): the relation -100..100 as a two-sided bar (red left of the centre, green right of it)
        /// with marks at the councils' thresholds of war (-60) and alliance (+60).</summary>
        static void RelationBar(VisualElement parent, float rel)
        {
            var row = UiToolkitRoot.Row();
            row.style.marginTop = 2;
            row.style.marginBottom = 3;
            var l = UiToolkitRoot.Label("Стосунки", 13, UiToolkitRoot.TextDim);
            l.style.width = 90;
            l.style.flexShrink = 0;
            row.Add(l);
            var bar = new VisualElement();
            bar.style.flexGrow = 1;
            bar.style.flexShrink = 1;
            bar.style.height = 10;
            bar.style.backgroundColor = new Color(0f, 0f, 0f, 0.5f);
            bar.style.borderTopLeftRadius = bar.style.borderTopRightRadius = bar.style.borderBottomLeftRadius = bar.style.borderBottomRightRadius = 3;
            bar.style.overflow = Overflow.Hidden;
            float v = Mathf.Clamp(rel, -100f, 100f) / 100f;
            var fill = new VisualElement();
            fill.style.position = Position.Absolute;
            fill.style.top = 0;
            fill.style.bottom = 0;
            fill.style.left = new Length(v >= 0f ? 50f : 50f + v * 50f, LengthUnit.Percent);
            fill.style.width = new Length(Mathf.Abs(v) * 50f, LengthUnit.Percent);
            fill.style.backgroundColor = v >= 0f ? AllyColor : UiToolkitRoot.Warn;
            bar.Add(fill);
            Mark(bar, 50f, new Color(1f, 1f, 1f, 0.45f));                   // 0
            Mark(bar, 80f, new Color(AllyColor.r, AllyColor.g, AllyColor.b, 0.8f));   // +60: alliance
            Mark(bar, 20f, new Color(1f, 0.55f, 0.4f, 0.8f));               // -60: war
            row.Add(bar);
            var value = UiToolkitRoot.Label(rel.ToString("+0;-0;0") + " · " + SettlementManager.RelationLabel(rel), 13, UiToolkitRoot.TextDim);
            value.style.width = 150;
            value.style.flexShrink = 0;
            value.style.marginLeft = 8;
            value.style.whiteSpace = WhiteSpace.NoWrap;
            row.Add(value);
            parent.Add(row);
        }

        static void Mark(VisualElement bar, float percent, Color color)
        {
            var m = new VisualElement();
            m.pickingMode = PickingMode.Ignore;
            m.style.position = Position.Absolute;
            m.style.top = 0;
            m.style.bottom = 0;
            m.style.width = 2;
            m.style.left = new Length(percent, LengthUnit.Percent);
            m.style.backgroundColor = color;
            bar.Add(m);
        }

        string StateTag(SettlementData s, SettlementData o, bool atWar, float rel)
        {
            if (o.Population == 0) return o.AbsorbedBy >= 0 ? "підкорене" : "вимерле";
            if (atWar) return "війна";
            if (_settlements.IsAllied(s, o)) return "союзники";
            if (_settlements.HasTruce(s, o)) return "перемир'я";
            return SettlementManager.RelationLabel(rel);
        }

        Color StateColor(SettlementData s, SettlementData o, bool atWar, float rel)
        {
            if (o.Population == 0) return UiToolkitRoot.TextDim;
            if (atWar) return UiToolkitRoot.Warn;
            if (_settlements.IsAllied(s, o)) return AllyColor;
            if (_settlements.HasTruce(s, o)) return TributeColor;
            return rel >= 20f ? AllyColor : rel <= SettlementManager.QuarrelRelation ? UiToolkitRoot.Warn : UiToolkitRoot.TextDim;
        }

        /// <summary>Fix pack (UI): a caption in a fixed column on the left and a wrapping group of buttons on the right
        /// (the buttons used to wrap under the caption, which looked crooked). Returns the group to add buttons to.</summary>
        static VisualElement LabeledRow(VisualElement parent, string caption)
        {
            var row = UiToolkitRoot.Row();
            row.style.alignItems = Align.FlexStart;
            row.style.marginTop = 2;
            row.style.marginBottom = 2;
            var head = UiToolkitRoot.Label(caption, 13, UiToolkitRoot.TextDim);
            head.style.width = CaptionWidth;
            head.style.flexShrink = 0;
            head.style.marginTop = 7;   // on the middle of the first line of 24-26 px buttons
            row.Add(head);
            var group = UiToolkitRoot.Row();
            group.style.flexWrap = Wrap.Wrap;
            group.style.flexGrow = 1;
            group.style.flexShrink = 1;
            group.style.flexBasis = 0;
            row.Add(group);
            parent.Add(row);
            return group;
        }

        static void Enable(Button b, bool on)
        {
            b.SetEnabled(on);
            b.style.opacity = on ? 1f : 0.45f;
        }
    }
}
