using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Jobs;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 27: the window of the missing people («Вікна» → «Зниклі люди»). A body that nobody buried turns into a
    /// skeleton after about a day and a half, and two and a half days later it is gone; the person is listed here with
    /// everything known about them and the settlement they belonged to. The god can raise them (more faith than from a
    /// grave: the soul is further away). Skeletons still lying on the ground are listed too (show the place / raise).
    /// Tabs: still missing, brought back, everyone; filter by settlement; search by name; the card of each person.
    /// </summary>
    public sealed class MissingPanel : MonoBehaviour
    {
        public static MissingPanel Instance { get; private set; }

        const float WinWidth = 540f;
        const float RowWidth = WinWidth - 28f - 18f;
        /// <summary>Raising a vanished person costs this many times the resurrection power.</summary>
        public const float CostFactor = 1.5f;

        bool _open, _dirty = true;
        int _tab;              // 0 missing, 1 brought back, 2 all
        int _settlementId = -1;
        string _search = "", _status, _shownKey;
        float _refresh;
        VisualElement _win, _tabs, _filters, _searchRow;
        Label _summary, _statusLabel;
        TextField _searchField;
        ScrollView _scroll;
        readonly List<MissingRecord> _all = new List<MissingRecord>();
        readonly List<MissingRecord> _list = new List<MissingRecord>();

        MissingRecord _card;
        VillagerData _cardData;
        Image _cardPortrait;
        readonly Dictionary<string, VillagerData> _cache = new Dictionary<string, VillagerData>();

        public static bool IsOpen => Instance != null && Instance._open;

        public static void Open(int settlementId = -1)
        {
            if (Instance == null) Instance = new GameObject("MissingPanel").AddComponent<MissingPanel>();
            Instance._open = true;
            Instance._settlementId = settlementId;
            Instance._status = null;
            Instance._shownKey = null;
            Instance._dirty = true;
            Instance._card = null;
            Instance._cardData = null;
        }

        public static void Toggle()
        {
            if (IsOpen) Instance._open = false; else Open();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_win != null) _win.RemoveFromHierarchy();
        }

        void Update()
        {
            if (_win == null) Build();
            if (_win == null) return;
            if (MainMenuPanel.IsBlocking || !_open) { _win.style.display = DisplayStyle.None; _dirty = true; return; }
            var root = GameRoot.Instance;
            var sm = root != null ? root.SettlementSystem : null;
            if (sm == null) return;
            _win.style.display = DisplayStyle.Flex;
            _win.style.height = Mathf.Min(680f, UiToolkitRoot.PanelHeight() - 120f);
            if (_cardPortrait != null && _cardData != null)
            {
                var photo = PortraitStudio.Get(_cardData);
                if (photo != null && _cardPortrait.image != photo) { _cardPortrait.scaleMode = ScaleMode.ScaleAndCrop; _cardPortrait.image = photo; }
            }
            _refresh -= Time.unscaledDeltaTime;
            if (!_dirty && _refresh > 0f) return;
            _refresh = 0.6f;
            _dirty = false;
            Fill(sm);
        }

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("Зниклі люди", () => _open = false, WinWidth);
            _win.style.right = 14;
            _win.style.top = 60;
            _win.style.height = 620;
            _tabs = UiToolkitRoot.Row();
            _tabs.style.marginBottom = 4;
            _win.Add(_tabs);
            _filters = UiToolkitRoot.Row();
            _filters.style.flexWrap = Wrap.Wrap;
            _filters.style.marginBottom = 4;
            _win.Add(_filters);
            _searchRow = UiToolkitRoot.Row();
            _searchRow.style.marginBottom = 4;
            _searchRow.Add(UiToolkitRoot.Label("Пошук:", 13, UiToolkitRoot.TextDim));
            _searchField = new TextField { value = "" };
            _searchField.style.flexGrow = 1;
            _searchField.style.height = 28;
            _searchField.style.fontSize = 14;
            _searchField.RegisterValueChangedCallback(e => { _search = e.newValue ?? ""; _shownKey = null; _dirty = true; });
            _searchRow.Add(_searchField);
            var clear = UiToolkitRoot.Button("×", null, () => { _searchField.value = ""; });
            clear.style.width = 28;
            _searchRow.Add(clear);
            _win.Add(_searchRow);
            _summary = UiToolkitRoot.Label("", 13, UiToolkitRoot.TextDim);
            _summary.style.marginBottom = 6;
            _win.Add(_summary);
            _scroll = UiToolkitRoot.Scroll(2400f);
            _scroll.style.flexGrow = 1;
            _win.Add(_scroll);
            _statusLabel = UiToolkitRoot.Label("", 13, UiToolkitRoot.Accent);
            _statusLabel.style.marginTop = 6;
            _statusLabel.style.display = DisplayStyle.None;
            _win.Add(_statusLabel);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        static float Cost() => GodPowerInfo.Cost(GodPower.Resurrect) * CostFactor;

        bool Matches(string name) => string.IsNullOrEmpty(_search) || (name != null && name.IndexOf(_search.Trim(), System.StringComparison.OrdinalIgnoreCase) >= 0);

        void Fill(SettlementManager sm)
        {
            var powers = GameRoot.Instance != null ? GameRoot.Instance.Powers : null;
            float cost = Cost();
            bool afford = powers == null || powers.Faith >= cost;
            bool hasStatus = !string.IsNullOrEmpty(_status);
            _statusLabel.text = hasStatus ? _status : "";
            _statusLabel.style.display = hasStatus ? DisplayStyle.Flex : DisplayStyle.None;

            if (_card != null)
            {
                _tabs.style.display = _filters.style.display = _searchRow.style.display = DisplayStyle.None;
                _summary.text = powers != null ? "Віра: " + powers.Faith.ToString("0") : "";
                string ck = "card|" + _card.VillagerId + "|" + _card.Raised + "|" + afford;
                if (ck == _shownKey) return;
                _shownKey = ck;
                _scroll.Clear();
                BuildCard(sm, cost, afford);
                return;
            }
            _tabs.style.display = _filters.style.display = _searchRow.style.display = DisplayStyle.Flex;

            sm.CollectMissing(_all, true);
            int missing = 0, raised = 0;
            foreach (var m in _all) { if (m.Raised) raised++; else missing++; }
            _list.Clear();
            foreach (var m in _all)
            {
                if (_tab == 0 && m.Raised) continue;
                if (_tab == 1 && !m.Raised) continue;
                if (_settlementId >= 0 && m.SettlementId != _settlementId) continue;
                if (!Matches(m.Name)) continue;
                _list.Add(m);
            }
            var skeletons = new List<KeyValuePair<SettlementData, CorpseRecord>>();
            foreach (var s in sm.Settlements)
            {
                if (s == null || s.Corpses == null || (_settlementId >= 0 && s.Id != _settlementId)) continue;
                foreach (var c in s.Corpses) if (c != null && c.Decay >= 1 && Matches(c.Name)) skeletons.Add(new KeyValuePair<SettlementData, CorpseRecord>(s, c));
            }
            _summary.text = "Зниклих: " + missing + (raised > 0 ? " · повернуто до життя: " + raised : "") + (skeletons.Count > 0 ? " · скелетів на землі: " + skeletons.Count : "") +
                            (powers != null ? " · віра " + powers.Faith.ToString("0") + " (воскресіння: " + cost.ToString("0") + ")" : "");
            string key = _tab + "|" + _settlementId + "|" + _list.Count + "|" + missing + "|" + raised + "|" + skeletons.Count + "|" + afford + "|" + _search;
            if (key == _shownKey) return;
            _shownKey = key;
            BuildTabs(sm);
            _scroll.Clear();
            if (skeletons.Count > 0 && _tab != 1)
            {
                _scroll.Add(Line("Скелети, що ще лежать на землі", 15, UiToolkitRoot.Accent));
                foreach (var p in skeletons) _scroll.Add(SkeletonRow(sm, p.Key, p.Value, afford));
                _scroll.Add(UiToolkitRoot.Separator());
            }
            if (_list.Count == 0)
                _scroll.Add(Line(_all.Count == 0 ? "Поки що ніхто не зник. Люди зникають, коли їхнє тіло довго лежить непохованим: спершу лишається скелет, а за кілька днів — нічого." :
                                 "Нікого не знайдено.", 13, UiToolkitRoot.TextDim));
            for (int i = _list.Count - 1; i >= 0; i--) _scroll.Add(MissingRow(sm, _list[i], cost, afford));
        }

        void BuildTabs(SettlementManager sm)
        {
            _tabs.Clear();
            string[] names = { "Зниклі", "Повернуті", "Усі" };
            for (int i = 0; i < names.Length; i++)
            {
                int t = i;
                var b = UiToolkitRoot.Button(names[i], null, () => { _tab = t; _shownKey = null; _dirty = true; _scroll.scrollOffset = Vector2.zero; });
                b.style.height = 26;
                UiToolkitRoot.SetOn(b, _tab == i);
                _tabs.Add(b);
            }
            _filters.Clear();
            var ids = new List<int>();
            foreach (var m in _all) if (!ids.Contains(m.SettlementId)) ids.Add(m.SettlementId);
            if (ids.Count <= 1 && _settlementId < 0) return;
            var allB = UiToolkitRoot.Button("Усі поселення", null, () => { _settlementId = -1; _shownKey = null; _dirty = true; });
            allB.style.height = 22; allB.style.marginBottom = 3;
            UiToolkitRoot.SetOn(allB, _settlementId < 0);
            _filters.Add(allB);
            foreach (int id in ids)
            {
                int sid = id;
                string n = null;
                foreach (var m in _all) if (m.SettlementId == id) { n = m.SettlementName; break; }
                var s = sm.GetSettlement(id);
                if (s != null) n = s.Name;
                var b = UiToolkitRoot.Button(n ?? "?", null, () => { _settlementId = sid; _shownKey = null; _dirty = true; });
                b.style.height = 22; b.style.marginBottom = 3;
                UiToolkitRoot.SetOn(b, _settlementId == id);
                _filters.Add(b);
            }
        }

        VisualElement MissingRow(SettlementManager sm, MissingRecord m, float cost, bool afford)
        {
            var box = new VisualElement();
            box.style.width = RowWidth;
            box.style.flexShrink = 0;
            box.style.marginBottom = 8;
            box.Add(Line(m.Name + " (" + Mathf.FloorToInt(m.AgeYears) + " р.) · «" + SettlementName(sm, m) + "»", 15, UiToolkitRoot.Text));
            string cause = string.IsNullOrEmpty(m.Cause) ? "невідомої причини" : m.Cause;
            box.Add(Line((m.Female ? "померла" : "помер") + " від " + cause + " у день " + m.DiedDay + " · " + (m.Female ? "зникла" : "зник") + " у день " + m.VanishedDay +
                         (m.Raised ? " · " + (m.Female ? "повернулася" : "повернувся") + " у день " + m.RaisedDay + (string.IsNullOrEmpty(m.RaisedInto) ? "" : " до «" + m.RaisedInto + "»") : ""), 13, UiToolkitRoot.TextDim));
            var row = UiToolkitRoot.Row();
            row.style.marginTop = 3;
            var chosen = m;
            var card = UiToolkitRoot.Button("Картка", null, () => OpenCard(chosen));
            card.style.height = 24;
            row.Add(card);
            var show = UiToolkitRoot.Button("Де зник" + (m.Female ? "ла" : ""), null, () => Focus(chosen.Position));
            show.style.height = 24;
            row.Add(show);
            if (!m.Raised) row.Add(RaiseButton(cost, afford, () => Raise(sm, chosen, cost)));
            box.Add(row);
            return box;
        }

        VisualElement SkeletonRow(SettlementManager sm, SettlementData s, CorpseRecord c, bool afford)
        {
            float cost = GodPowerInfo.Cost(GodPower.Resurrect);
            bool can = GameRoot.Instance == null || GameRoot.Instance.Powers == null || GameRoot.Instance.Powers.Faith >= cost;
            var box = new VisualElement();
            box.style.width = RowWidth;
            box.style.flexShrink = 0;
            box.style.marginBottom = 8;
            box.Add(Line(c.Name + " (" + Mathf.FloorToInt(c.AgeYears) + " р.) · «" + s.Name + "»", 15, UiToolkitRoot.Text));
            double left = SettlementManager.VanishAfterMinutes - (GameRoot.Instance.Clock.State.TotalMinutes - c.SkeletonAt);
            box.Add(Line((c.Female ? "померла" : "помер") + " у день " + c.DiedDay + " · скелет лежить " + (c.Found ? "у селі" : "далеко, ніхто не знайшов") +
                         " · зникне приблизно за " + Mathf.Max(1, Mathf.CeilToInt((float)left / 60f)) + " год.", 13, UiToolkitRoot.TextDim));
            var row = UiToolkitRoot.Row();
            row.style.marginTop = 3;
            var cc = c; var ss = s;
            var show = UiToolkitRoot.Button("Показати", null, () => Focus(cc.Position));
            show.style.height = 24;
            row.Add(show);
            row.Add(RaiseButton(cost, can, () =>
            {
                var powers = GameRoot.Instance != null ? GameRoot.Instance.Powers : null;
                if (powers != null && powers.Faith < cost) { _status = "Бракує віри: потрібно " + cost.ToString("0"); return; }
                if (sm.Resurrect(cc, ss, out string msg) && powers != null) powers.TrySpend(cost);
                _status = msg;
            }));
            box.Add(row);
            return box;
        }

        Button RaiseButton(float cost, bool afford, System.Action act)
        {
            var b = UiToolkitRoot.Button("Воскресити (" + cost.ToString("0") + " віри)", null, () => { act(); _shownKey = null; _dirty = true; });
            b.style.height = 24;
            b.SetEnabled(afford);
            if (!afford) b.style.opacity = 0.5f;
            return b;
        }

        static string SettlementName(SettlementManager sm, MissingRecord m)
        {
            var s = sm.GetSettlement(m.SettlementId);
            return s != null ? s.Name : m.SettlementName;
        }

        static void Focus(Vector3 where)
        {
            var root = GameRoot.Instance;
            if (root == null || root.CameraRig == null) return;
            root.CameraRig.FocusOn(where, root.CameraRig.SettlementAltitude * 0.6f, null);
        }

        void Raise(SettlementManager sm, MissingRecord m, float cost)
        {
            var powers = GameRoot.Instance != null ? GameRoot.Instance.Powers : null;
            if (powers != null && powers.Faith < cost) { _status = "Бракує віри: потрібно " + cost.ToString("0"); return; }
            if (sm.ResurrectMissing(m, out string msg) && powers != null) powers.TrySpend(cost);
            _status = msg;
            _shownKey = null;
            _dirty = true;
        }

        // ---------------------------------------------------------------- the card

        void OpenCard(MissingRecord m)
        {
            _card = m;
            _cardData = Read(m.Json);
            _status = null;
            _shownKey = null;
            _dirty = true;
            if (_scroll != null) _scroll.scrollOffset = Vector2.zero;
        }

        VillagerData Read(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            if (_cache.TryGetValue(json, out var d)) return d;
            try { d = JsonUtility.FromJson<VillagerData>(json); } catch { d = null; }
            if (_cache.Count > 64) _cache.Clear();
            _cache[json] = d;
            return d;
        }

        void BuildCard(SettlementManager sm, float cost, bool afford)
        {
            var m = _card;
            var v = _cardData;
            var back = UiToolkitRoot.Button("← До списку", null, () => { _card = null; _cardData = null; _cardPortrait = null; _shownKey = null; _dirty = true; });
            back.style.alignSelf = Align.FlexStart;
            back.style.marginBottom = 6;
            _scroll.Add(back);

            var head = UiToolkitRoot.Row();
            head.style.alignItems = Align.FlexStart;
            _cardPortrait = new Image { scaleMode = ScaleMode.ScaleToFit };
            _cardPortrait.style.width = 104;
            _cardPortrait.style.height = 104;
            _cardPortrait.style.flexShrink = 0;
            _cardPortrait.style.marginRight = 10;
            if (v != null)
            {
                var sp = SpeciesRegistry.Get(v.SpeciesId);
                _cardPortrait.image = PortraitStudio.Get(v) ?? Icons.Portrait(v.Appearance, m.Female, (int)sp.StageOf(v.AgeYears), false);
            }
            head.Add(_cardPortrait);
            var col = new VisualElement();
            col.style.flexGrow = 1;
            col.style.flexShrink = 1;
            col.Add(UiToolkitRoot.Label(m.Name, 18, UiToolkitRoot.Accent, true));
            col.Add(UiToolkitRoot.Label((m.Female ? "Жінка" : "Чоловік") + ", " + Mathf.FloorToInt(m.AgeYears) + " р. · " + RaceBook.NameOf(m.SpeciesId) +
                                        (v != null && v.Generation > 1 ? " · покоління " + v.Generation : ""), 13, UiToolkitRoot.Text));
            if (v != null) col.Add(UiToolkitRoot.Label("Народ" + (m.Female ? "илася" : "ився") + " у день " + v.BornDay + (v.CreatedByGod ? " · створен" + (m.Female ? "а" : "ий") + " богом" : ""), 13, UiToolkitRoot.TextDim));
            string cause = string.IsNullOrEmpty(m.Cause) ? "невідомої причини" : m.Cause;
            col.Add(UiToolkitRoot.Label((m.Female ? "Померла" : "Помер") + " від " + cause + " у день " + m.DiedDay + ". Тіло ніхто не поховав: у день " + m.SkeletonDay +
                                        " лишився скелет, у день " + m.VanishedDay + " останки зникли.", 13, UiToolkitRoot.TextDim));
            SphericalMath.ToLatLon(m.Position, out float lat, out float lon);
            col.Add(UiToolkitRoot.Label("Місце: " + Mathf.Abs(lat).ToString("0.0") + "° " + (lat >= 0f ? "пн. ш." : "пд. ш.") + ", " + Mathf.Abs(lon).ToString("0.0") + "° " + (lon >= 0f ? "сх. д." : "зх. д."), 13, UiToolkitRoot.TextDim));
            head.Add(col);
            _scroll.Add(head);

            var actions = UiToolkitRoot.Row();
            actions.style.marginTop = 6;
            actions.style.marginBottom = 4;
            if (m.Raised) actions.Add(Line((m.Female ? "Повернулася" : "Повернувся") + " до живих у день " + m.RaisedDay + (string.IsNullOrEmpty(m.RaisedInto) ? "" : " («" + m.RaisedInto + "»)"), 13, UiToolkitRoot.TextDim, false));
            else if (v == null) actions.Add(Line("Душа вже надто далеко", 13, UiToolkitRoot.TextDim, false));
            else actions.Add(RaiseButton(cost, afford, () => Raise(sm, m, cost)));
            var show = UiToolkitRoot.Button("Показати місце", null, () => Focus(m.Position));
            show.style.height = 24;
            actions.Add(show);
            var tree = UiToolkitRoot.Button("Родинне дерево", null, () => FamilyTreePanel.Open(m.VillagerId));   // Stage 28
            tree.style.height = 24;
            actions.Add(tree);
            _scroll.Add(actions);

            Section("Поселення");
            Text(sm.SettlementSummary27(m.SettlementId, m.SettlementName));
            var home = sm.GetSettlement(m.SettlementId);
            if (home != null)
            {
                if (home.LeaderId == m.VillagerId) Text((m.Female ? "Була" : "Був") + " вождем поселення");
                Text("Народжень у поселенні: " + home.Births + " · смертей: " + home.Deaths + " · поховано: " + (home.Graves != null ? home.Graves.Count : 0) +
                     " · зниклих: " + (home.Missing != null ? home.Missing.Count : 0));
            }
            if (v == null) return;

            Section("Життя");
            Text("Професія: " + ProfessionCatalog.GetName(v.Profession));
            Text("Щастя наприкінці: " + Mathf.RoundToInt(v.Happiness) + (v.Sick ? " · " + (m.Female ? "хворіла" : "хворів") : ""));
            if (v.GoodDeeds > 0 || v.Misdeeds > 0) Text("Добрих справ: " + v.GoodDeeds + " · провин: " + v.Misdeeds + (v.Victories > 0 ? " · перемог: " + v.Victories : ""));
            if (v.HealingXp > 0.5f) Text("Знання трав: " + SettlementManager.SelfCareLevelName(v));

            Section("Родина");
            Text("Шлюб: " + Person(sm, v.SpouseId, "не мав" + (m.Female ? "ла" : "") + " пари"));
            Text("Мати: " + Person(sm, v.MotherId, "невідомо") + " · батько: " + Person(sm, v.FatherId, "невідомо"));
            if (v.ChildrenIds != null && v.ChildrenIds.Count > 0)
            {
                var kids = new List<string>();
                foreach (int id in v.ChildrenIds) kids.Add(Person(sm, id, "?"));
                Text("Діти (" + kids.Count + "): " + string.Join(", ", kids));
            }
            else Text("Дітей не було");

            Section("Характер і вміння");
            var traits = v.Traits != null ? v.Traits.Describe() : null;
            Text(traits != null && traits.Count > 0 ? string.Join(", ", traits) : "Врівноважений характер");
            if (v.SkillXp != null)
            {
                var skills = new List<string>();
                for (int i = 0; i < SkillInfo.Count && i < v.SkillXp.Length; i++)
                    if (v.SkillXp[i] >= 5f) skills.Add(SkillInfo.GetName((SkillType)i) + ": " + SkillInfo.LevelName(SkillInfo.LevelOf(v.SkillXp[i])));
                if (skills.Count > 0) Text(string.Join(" · ", skills));
            }
            if (v.History != null && v.History.Count > 0)
            {
                Section("Доля");
                int from = Mathf.Max(0, v.History.Count - 14);
                for (int i = v.History.Count - 1; i >= from; i--) Text("• " + v.History[i]);
            }
        }

        void Section(string text)
        {
            var l = Line(text, 15, UiToolkitRoot.Accent);
            l.style.marginTop = 8;
            _scroll.Add(l);
        }

        void Text(string text) => _scroll.Add(Line(text, 13, UiToolkitRoot.Text));

        static string Person(SettlementManager sm, int id, string none)
        {
            if (id < 0) return none;
            var o = sm.GetVillager(id);
            if (o != null) return o.FullName + (o.Alive ? "" : " †");
            foreach (var s in sm.Settlements)
            {
                if (s == null) continue;
                if (s.Graves != null) foreach (var g in s.Graves) if (g != null && g.VillagerId == id) return g.Name + (g.Raised ? "" : " †");
                if (s.Corpses != null) foreach (var c in s.Corpses) if (c != null && c.VillagerId == id) return c.Name + " †";
                if (s.Missing != null) foreach (var mm in s.Missing) if (mm != null && mm.VillagerId == id) return mm.Name + (mm.Raised ? "" : " (зник" + (mm.Female ? "ла" : "") + ")");
            }
            return none;
        }

        static Label Line(string text, int size, Color color, bool fullWidth = true)
        {
            var l = UiToolkitRoot.Label(text, size, color);
            if (fullWidth) l.style.width = RowWidth;
            l.style.flexShrink = fullWidth ? 0 : 1;
            return l;
        }
    }
}
