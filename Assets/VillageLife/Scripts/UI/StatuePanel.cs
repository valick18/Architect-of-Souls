using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.Jobs;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 27: the window of a memorial statue (click the statue): whose statue it is, for what deed (and later deeds
    /// carved on the pedestal), when it was put up, by which settlement, whether the hero still lives, and a short life
    /// story. Buttons: show the hero (the villager card) when alive, the list of all statues of the world.
    /// </summary>
    public sealed class StatuePanel : MonoBehaviour
    {
        public static StatuePanel Instance { get; private set; }
        const float WinWidth = 460f;
        const float RowWidth = WinWidth - 28f - 18f;

        StatueRecord _statue;
        bool _open, _dirty = true, _listMode;
        float _refresh;
        VisualElement _win;
        ScrollView _scroll;
        Image _portrait;
        VillagerData _data;
        readonly List<StatueRecord> _all = new List<StatueRecord>();

        public static void Open(StatueRecord statue)
        {
            if (Instance == null) Instance = new GameObject("StatuePanel").AddComponent<StatuePanel>();
            Instance._statue = statue;
            Instance._listMode = statue == null;
            Instance._open = true;
            Instance._dirty = true;
            Instance._data = null;
            if (statue != null && !string.IsNullOrEmpty(statue.Json))
                try { Instance._data = JsonUtility.FromJson<VillagerData>(statue.Json); } catch { Instance._data = null; }
        }

        /// <summary>The list of every statue of the world.</summary>
        public static void OpenList() => Open(null);

        /// <summary>Stage 31: for the «Вікна» menu (● when open, a second click closes).</summary>
        public static bool IsOpen => Instance != null && Instance._open;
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
            if (MainMenuPanel.IsBlocking || !_open) { _win.style.display = DisplayStyle.None; _dirty = true; return; }
            _win.style.display = DisplayStyle.Flex;
            if (_portrait != null && _data != null)
            {
                var photo = PortraitStudio.Get(_data);
                if (photo != null && _portrait.image != photo) { _portrait.scaleMode = ScaleMode.ScaleAndCrop; _portrait.image = photo; }
            }
            _refresh -= Time.unscaledDeltaTime;
            if (!_dirty && _refresh > 0f) return;
            _refresh = 2f;
            _dirty = false;
            var sm = GameRoot.Instance != null ? GameRoot.Instance.SettlementSystem : null;
            if (sm == null) return;
            _scroll.Clear();
            if (_listMode || _statue == null) FillList(sm); else FillStatue(sm);
        }

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("Статуя пам'яті", () => _open = false, WinWidth);
            _win.style.left = 330;
            _win.style.top = 70;
            _win.style.maxHeight = 640;
            _scroll = UiToolkitRoot.Scroll(560f);
            _win.Add(_scroll);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        void FillStatue(SettlementManager sm)
        {
            var st = _statue;
            var head = UiToolkitRoot.Row();
            head.style.alignItems = Align.FlexStart;
            _portrait = new Image { scaleMode = ScaleMode.ScaleToFit };
            _portrait.style.width = 96;
            _portrait.style.height = 96;
            _portrait.style.flexShrink = 0;
            _portrait.style.marginRight = 10;
            _portrait.image = Icons.Get("statue");
            head.Add(_portrait);
            var col = new VisualElement();
            col.style.flexGrow = 1;
            col.style.flexShrink = 1;
            col.Add(UiToolkitRoot.Label(st.Name, 18, UiToolkitRoot.Accent, true));
            string kind = st.Kind == 0 ? "За велике відкриття" : st.Kind == 1 ? "За захист селища" : st.Kind == 2 ? "За звитягу" :
                          st.Kind == 3 ? "Месія, що проповідував" : st.Kind == 4 ? "Месія-цілитель" : st.Kind == 5 ? "Месія, що воскрешав" : "Месія, що дарував хліб";   // Stage 34
            col.Add(UiToolkitRoot.Label(kind, 14, UiToolkitRoot.Text, true));
            col.Add(UiToolkitRoot.Label("Поставлена у день " + st.Day + ", рік " + st.Year + " · " + (st.Female ? "їй" : "йому") + " тоді було " + Mathf.FloorToInt(st.AgeYears) + " р.", 13, UiToolkitRoot.TextDim));
            var s = sm.GetSettlement(st.SettlementId);
            col.Add(UiToolkitRoot.Label("Поставило поселення «" + (s != null ? s.Name : "?") + "»", 13, UiToolkitRoot.TextDim));
            head.Add(col);
            _scroll.Add(head);

            Section("Подвиг");
            Text("• " + Capital(st.Deed));
            if (st.MoreDeeds != null) foreach (var d in st.MoreDeeds) Text("• " + Capital(d));

            Section("Доля героя");
            var v = sm.GetVillager(st.VillagerId);
            if (v != null && v.Alive)
            {
                Text((st.Female ? "Жива" : "Живий") + ": " + Mathf.FloorToInt(v.AgeYears) + " р., " + ProfessionCatalog.GetName(v.Profession).ToLowerInvariant() +
                     ", живе в «" + (sm.GetSettlement(v.SettlementId) != null ? sm.GetSettlement(v.SettlementId).Name : "?") + "»");
                var row = UiToolkitRoot.Row();
                var show = UiToolkitRoot.Button("Показати героя", null, () => Focus(v.Position));
                show.style.height = 26;
                row.Add(show);
                _scroll.Add(row);
            }
            else Text(Fate(sm, st));
            if (_data != null)
            {
                var traits = _data.Traits != null ? _data.Traits.Describe() : null;
                if (traits != null && traits.Count > 0) Text("Вдача: " + string.Join(", ", traits));
                Text("Раса: " + RaceBook.NameOf(_data.SpeciesId) + " · професія на час подвигу: " + ProfessionCatalog.GetName(_data.Profession).ToLowerInvariant());
            }
            var list = UiToolkitRoot.Button("Усі статуї світу", null, () => { _listMode = true; _dirty = true; });
            list.style.marginTop = 10;
            list.style.alignSelf = Align.FlexStart;
            _scroll.Add(list);
        }

        static string Fate(SettlementManager sm, StatueRecord st)
        {
            foreach (var s in sm.Settlements)
            {
                if (s == null) continue;
                if (s.Graves != null) foreach (var g in s.Graves) if (g != null && g.VillagerId == st.VillagerId && !g.Raised) return (st.Female ? "Померла" : "Помер") + " від " + (g.Cause ?? "старості") + ", " + (st.Female ? "похована" : "похований") + " у «" + s.Name + "» (день " + g.BuriedDay + ")";
                if (s.Corpses != null) foreach (var c in s.Corpses) if (c != null && c.VillagerId == st.VillagerId) return (st.Female ? "Померла" : "Помер") + " у день " + c.DiedDay + ", тіло ще не поховане";
                if (s.Missing != null) foreach (var m in s.Missing) if (m != null && m.VillagerId == st.VillagerId && !m.Raised) return (st.Female ? "Зникла" : "Зник") + " у день " + m.VanishedDay + " (див. «Зниклі люди»)";
            }
            return "Доля героя невідома: пам'ять живе в камені";
        }

        void FillList(SettlementManager sm)
        {
            sm.CollectStatues(_all);
            _scroll.Add(Line("Статуї пам'яті: " + _all.Count, 15, UiToolkitRoot.Accent));
            if (_all.Count == 0) _scroll.Add(Line("Статуї ставлять тим, хто зробив велике відкриття (стародавні руїни, складна технологія) або захистив селище від нападу.", 13, UiToolkitRoot.TextDim));
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var st = _all[i];
                var s = sm.GetSettlement(st.SettlementId);
                var box = new VisualElement();
                box.style.width = RowWidth;
                box.style.marginBottom = 6;
                box.Add(Line(st.Name + " · «" + (s != null ? s.Name : "?") + "» · день " + st.Day, 14, UiToolkitRoot.Text));
                box.Add(Line(Capital(st.Deed), 13, UiToolkitRoot.TextDim));
                var row = UiToolkitRoot.Row();
                var chosen = st;
                var open = UiToolkitRoot.Button("Докладно", null, () => Open(chosen));
                open.style.height = 24;
                row.Add(open);
                var show = UiToolkitRoot.Button("Показати", null, () => Focus(chosen.Position));
                show.style.height = 24;
                row.Add(show);
                box.Add(row);
                _scroll.Add(box);
            }
        }

        static string Capital(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpper(s[0]) + s.Substring(1);

        static void Focus(Vector3 where)
        {
            var root = GameRoot.Instance;
            if (root == null || root.CameraRig == null) return;
            root.CameraRig.FocusOn(where, root.CameraRig.SettlementAltitude * 0.45f, null);
        }

        void Section(string text)
        {
            var l = Line(text, 15, UiToolkitRoot.Accent);
            l.style.marginTop = 8;
            _scroll.Add(l);
        }

        void Text(string text) => _scroll.Add(Line(text, 13, UiToolkitRoot.Text));

        static Label Line(string text, int size, Color color)
        {
            var l = UiToolkitRoot.Label(text, size, color);
            l.style.width = RowWidth;
            l.style.flexShrink = 0;
            return l;
        }
    }
}
