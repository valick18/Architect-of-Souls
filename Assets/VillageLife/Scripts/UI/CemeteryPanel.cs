using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Jobs;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 16: the window of a cemetery (click it in god mode): everybody buried there, newest first, with the age,
    /// what they died of and the day of the burial; a person can be raised from the grave for faith.
    /// UI Toolkit since the move from IMGUI (stage 26): built lazily once the toolkit root exists, shown with
    /// style.display, the list rebuilt only when the graves or the faith needed change.
    /// Stage 26 (burial menu): every cemetery of the settlement (its own and the inherited ones) in tabs plus «Усі»,
    /// a search by name, the bodies still waiting for burial (they can be raised too), and the card of every buried
    /// person: portrait, life data, family, character, skills, knowledge of herbs, life story, with «Воскресити».
    /// </summary>
    public sealed class CemeteryPanel : MonoBehaviour
    {
        public static CemeteryPanel Instance { get; private set; }

        const float WinWidth = 500f;
        const float RowWidth = WinWidth - 28f - 18f;   // window padding and the scrollbar
        const int AllYards = -1;

        int _settlementId = -1, _yard;
        bool _open, _dirty = true;
        string _status;
        string _shownKey;
        string _search = "";
        float _refresh;
        VisualElement _win, _tabs, _searchRow;
        Label _title, _summary, _statusLabel;
        TextField _searchField;
        ScrollView _scroll;
        readonly List<GraveData> _list = new List<GraveData>();

        // the card of a buried person (or of a body waiting for burial)
        GraveData _cardGrave;
        CorpseRecord _cardCorpse;
        VillagerData _cardData;
        Image _cardPortrait;
        readonly Dictionary<string, VillagerData> _dataCache = new Dictionary<string, VillagerData>();
        readonly List<KeyValuePair<Image, VillagerData>> _rowPortraits68 = new List<KeyValuePair<Image, VillagerData>>();

        public static void Open(int settlementId, int yard)
        {
            if (Instance == null) Instance = new GameObject("CemeteryPanel").AddComponent<CemeteryPanel>();
            Instance._settlementId = settlementId;
            Instance._yard = yard;
            Instance._open = true;
            Instance._status = null;
            Instance._dirty = true;
            Instance._shownKey = null;
            Instance.CloseCard();
            if (Instance._scroll != null) Instance._scroll.scrollOffset = Vector2.zero;
        }

        public static void Close() { if (Instance != null) Instance._open = false; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_win != null) _win.RemoveFromHierarchy();
        }

        void Update()
        {
            if (_win == null) Build();
            if (_win == null) return;
            if (MainMenuPanel.IsBlocking || !_open) { Hide(); return; }
            var root = GameRoot.Instance;
            var sm = root != null ? root.SettlementSystem : null;
            var rt = sm != null ? sm.GetRuntime(_settlementId) : null;
            // Stage 26: the cemetery of a village that is gone stays (and can still be opened)
            if (rt == null || (rt.Data.Erased && (rt.Data.Graves == null || rt.Data.Graves.Count == 0))) { _open = false; Hide(); return; }
            _win.style.display = DisplayStyle.Flex;
            _win.style.height = Mathf.Min(640f, PanelHeight() - 120f);
            if (_cardPortrait != null && _cardData != null)   // the photograph arrives a few frames later
            {
                var photo = PortraitStudio.Get(_cardData);
                if (photo != null && _cardPortrait.image != photo) { _cardPortrait.scaleMode = ScaleMode.ScaleAndCrop; _cardPortrait.image = photo; }
            }
            for (int i = 0; i < _rowPortraits68.Count; i++)   // Stage 68 (report 221739): update row portraits once PortraitStudio finishes async render
            {
                var kv = _rowPortraits68[i];
                if (kv.Key == null || kv.Value == null) continue;
                var photo = PortraitStudio.Get(kv.Value);
                if (photo != null && kv.Key.image != photo) { kv.Key.scaleMode = ScaleMode.ScaleAndCrop; kv.Key.image = photo; }
            }
            _refresh -= Time.unscaledDeltaTime;
            if (!_dirty && _refresh > 0f) return;
            _refresh = 0.5f;
            _dirty = false;
            Fill(sm, rt.Data);
        }

        void Hide()
        {
            _win.style.display = DisplayStyle.None;
            _dirty = true;
        }

        static float PanelHeight()
        {
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            float h = root != null ? root.layout.height : float.NaN;
            return float.IsNaN(h) || h < 200f ? 1080f : h;
        }

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("Кладовище", () => _open = false, WinWidth);
            _win.style.right = 14;
            _win.style.top = 60;
            _win.style.height = 600;
            _title = _win.Q<Label>();   // the window title (first label of the header row)
            _tabs = UiToolkitRoot.Row();
            _tabs.style.flexWrap = Wrap.Wrap;
            _tabs.style.marginBottom = 4;
            _win.Add(_tabs);
            _searchRow = UiToolkitRoot.Row();
            _searchRow.style.marginBottom = 4;
            _searchRow.Add(UiToolkitRoot.Label("Пошук:", 13, UiToolkitRoot.TextDim));
            _searchField = new TextField { value = "" };
            StyleField(_searchField);
            _searchField.style.flexGrow = 1;
            _searchField.RegisterValueChangedCallback(e => { _search = e.newValue ?? ""; _shownKey = null; _dirty = true; });
            _searchRow.Add(_searchField);
            var clear = UiToolkitRoot.Button("✕", null, () => { _searchField.value = ""; });
            clear.style.width = 28;
            _searchRow.Add(clear);
            _win.Add(_searchRow);
            var missing = UiToolkitRoot.Button("Зниклі люди (непоховані, що зникли)", null, () => MissingPanel.Open(_settlementId));   // Stage 27
            missing.style.alignSelf = Align.FlexStart;
            missing.style.height = 24;
            missing.style.marginBottom = 4;
            _win.Add(missing);
            _summary = UiToolkitRoot.Label("", 13, UiToolkitRoot.TextDim);
            _summary.style.marginBottom = 6;
            _summary.style.flexShrink = 0;
            _win.Add(_summary);
            _scroll = UiToolkitRoot.Scroll(2400f);
            _scroll.style.flexGrow = 1;
            _win.Add(_scroll);
            _statusLabel = UiToolkitRoot.Label("", 13, UiToolkitRoot.TextDim);
            _statusLabel.style.marginTop = 6;
            _statusLabel.style.flexShrink = 0;
            _statusLabel.style.display = DisplayStyle.None;
            _win.Add(_statusLabel);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        static void StyleField(TextField f)
        {
            f.AddToClassList("vl-text-field");
            f.style.height = 28;
            f.style.minHeight = 28;
            f.style.flexShrink = 1;
            f.style.minWidth = 0;
            f.style.marginLeft = 4;
            f.style.marginRight = 2;
            f.style.fontSize = 14;
            f.style.color = UiToolkitRoot.Text;
            if (f.labelElement != null) f.labelElement.style.display = DisplayStyle.None;
            var input = f.Q(className: "unity-base-text-field__input") ?? f.Q(className: "unity-text-field__input");
            if (input == null) return;
            input.style.backgroundColor = new Color(0.05f, 0.06f, 0.08f, 1f);
            input.style.color = UiToolkitRoot.Text;
            input.style.borderTopColor = input.style.borderBottomColor = input.style.borderLeftColor = input.style.borderRightColor = UiToolkitRoot.PanelBorder;
            input.style.borderTopWidth = input.style.borderBottomWidth = input.style.borderLeftWidth = input.style.borderRightWidth = 1;
            input.style.paddingLeft = input.style.paddingRight = 6;
            input.style.paddingTop = input.style.paddingBottom = 0;
            input.style.unityTextAlign = TextAnchor.MiddleLeft;
        }

        bool Matches(string name) =>
            string.IsNullOrEmpty(_search) || (name != null && name.IndexOf(_search.Trim(), System.StringComparison.OrdinalIgnoreCase) >= 0);

        void Fill(SettlementManager sm, SettlementData s)
        {
            var powers = GameRoot.Instance != null ? GameRoot.Instance.Powers : null;
            float cost = GodPowerInfo.Cost(GodPower.Resurrect);
            bool afford = powers == null || powers.Faith >= cost;
            int yards = Mathf.Max(1, sm.CemeteryCount(s));
            if (_yard >= yards) _yard = 0;
            string title = _yard == AllYards ? "Усі поховання «" + s.Name + "»" : sm.CemeteryName(s, _yard);
            if (_title != null && _title.text != title) _title.text = title;
            bool hasStatus = !string.IsNullOrEmpty(_status);
            _statusLabel.text = hasStatus ? _status : "";
            _statusLabel.style.display = hasStatus ? DisplayStyle.Flex : DisplayStyle.None;

            if (_cardGrave != null || _cardCorpse != null)
            {
                string ckey = "card|" + (_cardGrave != null ? _cardGrave.GetHashCode() + "|" + _cardGrave.Raised : "c" + _cardCorpse.VillagerId) + "|" + afford;
                _searchRow.style.display = DisplayStyle.None;
                _tabs.style.display = DisplayStyle.None;
                _summary.text = powers != null ? "Віра: " + powers.Faith.ToString("0") : "";
                if (ckey == _shownKey) return;
                _shownKey = ckey;
                _scroll.Clear();
                BuildCard(sm, s, cost, afford);
                return;
            }
            _searchRow.style.display = DisplayStyle.Flex;
            _tabs.style.display = yards > 1 ? DisplayStyle.Flex : DisplayStyle.None;

            _list.Clear();
            int raised = 0, total = 0;
            if (s.Graves != null)
                foreach (var g in s.Graves)
                {
                    if (g == null || (_yard != AllYards && g.Yard != _yard)) continue;
                    total++;
                    if (g.Raised) raised++;
                    if (Matches(g.Name)) _list.Add(g);
                }
            var waiting = new List<CorpseRecord>();
            if (s.Corpses != null && (_yard == 0 || _yard == AllYards))
                foreach (var c in s.Corpses) if (c != null && Matches(c.Name)) waiting.Add(c);
            _summary.text = "Поховано: " + (total - raised) + (raised > 0 ? " · воскреслих: " + raised : "") +
                            (waiting.Count > 0 ? " · чекають поховання: " + waiting.Count : "") +
                            (powers != null ? " · віра " + powers.Faith.ToString("0") : "");

            string key = _settlementId + "|" + _yard + "|" + yards + "|" + _list.Count + "|" + raised + "|" + waiting.Count + "|" + afford + "|" + _search;
            if (key == _shownKey) return;
            _shownKey = key;
            BuildTabs(sm, s, yards);
            _scroll.Clear();
            _rowPortraits68.Clear();
            if (waiting.Count > 0)
            {
                _scroll.Add(Line("Чекають поховання", 15, UiToolkitRoot.Accent));
                foreach (var c in waiting) _scroll.Add(CorpseRow(sm, s, c, cost, afford));
                _scroll.Add(UiToolkitRoot.Separator());
            }
            if (_list.Count == 0)
                _scroll.Add(Line(string.IsNullOrEmpty(_search) ? "Тут ще нікого не поховали." : "Нікого з таким ім'ям не знайдено.", 13, UiToolkitRoot.TextDim));
            for (int i = _list.Count - 1; i >= 0; i--) _scroll.Add(GraveRow(sm, s, _list[i], cost, afford));
        }

        void BuildTabs(SettlementManager sm, SettlementData s, int yards)
        {
            _tabs.Clear();
            if (yards <= 1) return;
            for (int k = -1; k < yards; k++)
            {
                int yard = k;
                string text = k == AllYards ? "Усі" : k == 0 ? "Своє" : sm.CemeteryName(s, k).Replace("Старе кладовище ", "");
                var b = UiToolkitRoot.Button(text, null, () => { _yard = yard; _shownKey = null; _dirty = true; _scroll.scrollOffset = Vector2.zero; });
                b.style.height = 24;
                b.style.marginBottom = 3;
                UiToolkitRoot.SetOn(b, _yard == yard);
                _tabs.Add(b);
            }
        }

        VillagerData EnsurePortraitData68(string json, int idSeed, string name, bool female, float ageYears)
        {
            var vd = ReadData(json);
            if (vd != null) return vd;
            string synKey = "syn68|" + idSeed + "|" + name + "|" + (female ? "F" : "M") + "|" + Mathf.FloorToInt(ageYears);
            if (_dataCache.TryGetValue(synKey, out vd) && vd != null) return vd;
            int hash = (idSeed * 397) ^ (name != null ? name.GetHashCode() : 17);
            var rng = new System.Random(hash == 0 ? 1337 : hash);
            vd = new VillagerData
            {
                Id = idSeed > 0 ? idSeed : (Mathf.Abs(hash) % 900000 + 100000),
                FirstName = name ?? "Житель",
                Gender = female ? Gender.Female : Gender.Male,
                AgeYears = Mathf.Max(1f, ageYears),
                Appearance = Appearance.Random(rng, female ? Gender.Female : Gender.Male)
            };
            _dataCache[synKey] = vd;
            return vd;
        }

        void BindRowPortrait68(Image pic, VillagerData vd, bool female, float ageYears)
        {
            if (pic == null || vd == null) return;
            var sp = SpeciesRegistry.Get(vd.SpeciesId);
            var tex = PortraitStudio.Get(vd);
            pic.image = tex ?? Icons.Portrait(vd.Appearance, female, (int)sp.StageOf(ageYears), vd.Sick);
            pic.scaleMode = ScaleMode.ScaleAndCrop;
            _rowPortraits68.Add(new KeyValuePair<Image, VillagerData>(pic, vd));
        }

        VisualElement GraveRow(SettlementManager sm, SettlementData s, GraveData g, float cost, bool afford)
        {
            var outer = UiToolkitRoot.Row();
            outer.style.width = RowWidth;
            outer.style.flexShrink = 0;
            outer.style.marginBottom = 8;
            outer.style.alignItems = Align.Center;
            // Stage 48 & Stage 68 (report 221739): portrait thumbnail for every buried person in the cemetery list (immediate fallback + async 3D studio refresh)
            var pic = new Image();
            pic.style.width = 44; pic.style.height = 44; pic.style.marginRight = 8; pic.style.flexShrink = 0;
            var vd = EnsurePortraitData68(g.Json, g.VillagerId * 31 + g.BuriedDay, g.Name, g.Female, g.AgeYears);
            BindRowPortrait68(pic, vd, g.Female, g.AgeYears);
            outer.Add(pic);

            var box = new VisualElement();
            box.style.flexGrow = 1;
            box.Add(Line(g.Name + " (" + Mathf.FloorToInt(g.AgeYears) + " р.)", 15, UiToolkitRoot.Text));
            string cause = string.IsNullOrEmpty(g.Cause) ? "невідомої причини" : g.Cause;
            box.Add(Line((g.Female ? "померла" : "помер") + " від " + cause + " · похован" + (g.Female ? "а" : "ий") + " у день " + g.BuriedDay +
                         (_yard == AllYards && g.Yard > 0 ? " · " + sm.CemeteryName(s, g.Yard) : ""), 13, UiToolkitRoot.TextDim));
            var row = UiToolkitRoot.Row();
            row.style.marginTop = 3;
            var chosen = g;
            var card = UiToolkitRoot.Button("Картка", null, () => OpenCard(chosen, null));
            card.style.height = 24;
            row.Add(card);
            if (string.IsNullOrEmpty(g.Json)) row.Add(Line("Давня могила: воскресити не можна", 13, UiToolkitRoot.TextDim, false));
            else row.Add(RaiseButton(cost, afford, () => Raise(sm, s, chosen, cost)));
            box.Add(row);
            outer.Add(box);
            return outer;
        }

        VisualElement CorpseRow(SettlementManager sm, SettlementData s, CorpseRecord c, float cost, bool afford)
        {
            var outer = UiToolkitRoot.Row();
            outer.style.width = RowWidth;
            outer.style.flexShrink = 0;
            outer.style.marginBottom = 8;
            outer.style.alignItems = Align.Center;
            var pic = new Image();
            pic.style.width = 44; pic.style.height = 44; pic.style.marginRight = 8; pic.style.flexShrink = 0;
            var vd = EnsurePortraitData68(c.Json, c.VillagerId * 31 + c.DiedDay, c.Name, c.Female, c.AgeYears);
            BindRowPortrait68(pic, vd, c.Female, c.AgeYears);
            outer.Add(pic);

            var box = new VisualElement();
            box.style.flexGrow = 1;
            box.Add(Line(c.Name + " (" + Mathf.FloorToInt(c.AgeYears) + " р.)", 15, UiToolkitRoot.Text));
            string cause = string.IsNullOrEmpty(c.Cause) ? "невідомої причини" : c.Cause;
            box.Add(Line((c.Female ? "померла" : "помер") + " від " + cause + " у день " + c.DiedDay + (c.CarrierId >= 0 ? " · похорон іде" : " · тіло чекає поховання"), 13, UiToolkitRoot.TextDim));
            var row = UiToolkitRoot.Row();
            row.style.marginTop = 3;
            var chosen = c;
            var card = UiToolkitRoot.Button("Картка", null, () => OpenCard(null, chosen));
            card.style.height = 24;
            row.Add(card);
            row.Add(RaiseButton(cost, afford, () => RaiseBody(sm, s, chosen, cost)));
            box.Add(row);
            outer.Add(box);
            return outer;
        }

        Button RaiseButton(float cost, bool afford, System.Action act)
        {
            var b = UiToolkitRoot.Button("Воскресити (" + cost.ToString("0") + " віри)", null, () => { act(); _shownKey = null; _dirty = true; });
            b.style.height = 24;
            b.SetEnabled(afford);
            if (!afford) b.style.opacity = 0.5f;
            return b;
        }

        // ---------------------------------------------------------------- the card

        void OpenCard(GraveData g, CorpseRecord c)
        {
            _cardGrave = g;
            _cardCorpse = c;
            string json = g != null ? g.Json : c != null ? c.Json : null;
            _cardData = g != null
                ? EnsurePortraitData68(json, g.VillagerId * 31 + g.BuriedDay, g.Name, g.Female, g.AgeYears)
                : c != null
                    ? EnsurePortraitData68(json, c.VillagerId * 31 + c.DiedDay, c.Name, c.Female, c.AgeYears)
                    : ReadData(json);
            _status = null;
            _shownKey = null;
            _dirty = true;
            if (_scroll != null) _scroll.scrollOffset = Vector2.zero;
        }

        void CloseCard()
        {
            _cardGrave = null;
            _cardCorpse = null;
            _cardData = null;
            _cardPortrait = null;
            _shownKey = null;
            _dirty = true;
        }

        VillagerData ReadData(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            if (_dataCache.TryGetValue(json, out var d)) return d;
            try { d = JsonUtility.FromJson<VillagerData>(json); } catch { d = null; }
            if (_dataCache.Count > 64) _dataCache.Clear();
            _dataCache[json] = d;
            return d;
        }

        void BuildCard(SettlementManager sm, SettlementData s, float cost, bool afford)
        {
            var back = UiToolkitRoot.Button("← До списку", null, () => { CloseCard(); _status = null; });
            back.style.alignSelf = Align.FlexStart;
            back.style.marginBottom = 6;
            _scroll.Add(back);
            var v = _cardData;
            string name = _cardGrave != null ? _cardGrave.Name : _cardCorpse.Name;
            bool female = _cardGrave != null ? _cardGrave.Female : _cardCorpse.Female;
            float age = _cardGrave != null ? _cardGrave.AgeYears : _cardCorpse.AgeYears;
            string cause = (_cardGrave != null ? _cardGrave.Cause : _cardCorpse.Cause);
            if (string.IsNullOrEmpty(cause)) cause = "невідомої причини";

            var head = UiToolkitRoot.Row();
            head.style.alignItems = Align.FlexStart;
            _cardPortrait = new Image { scaleMode = ScaleMode.ScaleToFit };
            _cardPortrait.style.width = 96;
            _cardPortrait.style.height = 96;
            _cardPortrait.style.flexShrink = 0;
            _cardPortrait.style.marginRight = 10;
            if (v != null)
            {
                var sp = SpeciesRegistry.Get(v.SpeciesId);
                _cardPortrait.image = PortraitStudio.Get(v) ?? Icons.Portrait(v.Appearance, female, (int)sp.StageOf(v.AgeYears), v.Sick);
            }
            head.Add(_cardPortrait);
            var col = new VisualElement();
            col.style.flexGrow = 1;
            col.style.flexShrink = 1;
            col.Add(UiToolkitRoot.Label(name, 18, UiToolkitRoot.Accent, true));
            col.Add(UiToolkitRoot.Label((female ? "Жінка" : "Чоловік") + ", " + Mathf.FloorToInt(age) + " р." +
                                         (v != null && v.Generation > 1 ? " · покоління " + v.Generation : ""), 13, UiToolkitRoot.Text));
            if (v != null) col.Add(UiToolkitRoot.Label("Народ" + (female ? "илася" : "ився") + " у день " + v.BornDay + (v.CreatedByGod ? " · створен" + (female ? "а" : "ий") + " богом" : ""), 13, UiToolkitRoot.TextDim));
            col.Add(UiToolkitRoot.Label((female ? "Померла" : "Помер") + " від " + cause +
                                         (_cardGrave != null ? " · похован" + (female ? "а" : "ий") + " у день " + _cardGrave.BuriedDay : " · ще не похован" + (female ? "а" : "ий")), 13, UiToolkitRoot.TextDim));
            if (_cardGrave != null) col.Add(UiToolkitRoot.Label(sm.CemeteryName(s, _cardGrave.Yard) + (_cardGrave.Raised ? " · могила порожня" : ""), 13, UiToolkitRoot.TextDim));
            head.Add(col);
            _scroll.Add(head);

            // the action first: raising the dead
            var actions = UiToolkitRoot.Row();
            actions.style.marginTop = 6;
            actions.style.marginBottom = 4;
            bool hasFullJson = _cardGrave != null ? !string.IsNullOrEmpty(_cardGrave.Json) : (_cardCorpse != null && !string.IsNullOrEmpty(_cardCorpse.Json));
            if (_cardGrave != null && _cardGrave.Raised) actions.Add(Line(female ? "Уже воскресла" : "Уже воскрес", 13, UiToolkitRoot.TextDim, false));
            else if (v == null || !hasFullJson) actions.Add(Line("Давня могила: душа вже далеко", 13, UiToolkitRoot.TextDim, false));
            else
            {
                var g = _cardGrave;
                var c = _cardCorpse;
                actions.Add(RaiseButton(cost, afford, () =>
                {
                    if (g != null) Raise(sm, s, g, cost); else RaiseBody(sm, s, c, cost);
                }));
            }
            if (v != null)
            {
                int treeId = v.Id;
                var tree = UiToolkitRoot.Button("Родинне дерево", null, () => FamilyTreePanel.Open(treeId));   // Stage 28
                tree.style.height = 24;
                actions.Add(tree);
            }
            _scroll.Add(actions);
            if (v == null) return;

            Section("Життя");
            Text("Професія: " + ProfessionCatalog.GetName(v.Profession));
            Text("Щастя наприкінці: " + Mathf.RoundToInt(v.Happiness) + " · здоров'я " + Mathf.Max(0, Mathf.RoundToInt(v.Health)) + (v.Sick ? " · хворі" + (female ? "ла" : "в") : ""));
            if (v.GoodDeeds > 0 || v.Misdeeds > 0) Text("Добрих справ: " + v.GoodDeeds + " · провин: " + v.Misdeeds + (v.Victories > 0 ? " · перемог: " + v.Victories : ""));
            if (v.HealingXp > 0.5f) Text("Знання трав: " + SettlementManager.SelfCareLevelName(v));

            Section("Родина");
            Text("Шлюб: " + Person(sm, v.SpouseId, "не мав" + (female ? "а" : "") + " пари"));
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

        /// <summary>A relative by id: alive (with the village) or dead (buried / waiting), else the fallback.</summary>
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

        // ---------------------------------------------------------------- raising

        void Raise(SettlementManager sm, SettlementData s, GraveData g, float cost)
        {
            var powers = GameRoot.Instance != null ? GameRoot.Instance.Powers : null;
            if (powers != null && powers.Faith < cost) { _status = "Бракує віри: потрібно " + cost.ToString("0"); return; }
            if (sm.ResurrectGrave(s, g, out string msg)) { if (powers != null) powers.TrySpend(cost); }
            _status = msg;
            _shownKey = null;
            _dirty = true;
        }

        void RaiseBody(SettlementManager sm, SettlementData s, CorpseRecord c, float cost)
        {
            var powers = GameRoot.Instance != null ? GameRoot.Instance.Powers : null;
            if (powers != null && powers.Faith < cost) { _status = "Бракує віри: потрібно " + cost.ToString("0"); return; }
            if (sm.Resurrect(c, s, out string msg))
            {
                if (powers != null) powers.TrySpend(cost);
                if (_cardCorpse == c) CloseCard();
            }
            _status = msg;
            _shownKey = null;
            _dirty = true;
        }
    }
}
