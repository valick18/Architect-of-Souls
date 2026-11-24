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
        readonly List<(Image img, VillagerData vd)> _listPortraits49 = new List<(Image, VillagerData)>();

        public static void Open(StatueRecord statue)
        {
            if (Instance == null) Instance = new GameObject("StatuePanel").AddComponent<StatuePanel>();
            Instance._statue = statue;
            Instance._listMode = statue == null;
            Instance._open = true;
            Instance._dirty = true;
            Instance._data = null;
            if (statue != null && !string.IsNullOrEmpty(statue.Json))
            {
                try
                {
                    Instance._data = JsonUtility.FromJson<VillagerData>(statue.Json);
                    if (Instance._data != null)
                        Instance._data.Id = -(300000 + Mathf.Abs(statue.VillagerId * 31 + statue.Day));   // Stage 68 (report 223659): separate PortraitStudio cache slot from live villager!
                }
                catch { Instance._data = null; }
            }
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
            for (int i = 0; i < _listPortraits49.Count; i++)
            {
                var pair = _listPortraits49[i];
                if (pair.img == null || pair.vd == null) continue;
                var photo = PortraitStudio.Get(pair.vd);
                if (photo != null && pair.img.image != photo) { pair.img.scaleMode = ScaleMode.ScaleAndCrop; pair.img.image = photo; }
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
            var liveHero = sm.GetVillager(st.VillagerId);
            if (liveHero != null && !string.IsNullOrEmpty(liveHero.FullName)) st.Name = liveHero.FullName;   // Stage 68 (report 224703): keep statue name in sync with living hero's surname
            var head = UiToolkitRoot.Row();
            head.style.alignItems = Align.FlexStart;
            _portrait = new Image { scaleMode = ScaleMode.ScaleToFit };
            _portrait.style.width = 96;
            _portrait.style.height = 96;
            _portrait.style.flexShrink = 0;
            _portrait.style.marginRight = 10;
            Texture photo = _data != null ? PortraitStudio.Get(_data) : null;
            if (photo != null) { _portrait.scaleMode = ScaleMode.ScaleAndCrop; _portrait.image = photo; }
            else if (_data != null && _data.Appearance != null)
            {
                var sp = SpeciesRegistry.Get(_data.SpeciesId);
                _portrait.image = Icons.Portrait(_data.Appearance, st.Female, (int)sp.StageOf(st.AgeYears), false);
            }
            else _portrait.image = Icons.Get("statue");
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
            _listPortraits49.Clear();
            sm.CollectStatues(_all);
            _scroll.Add(Line("Статуї пам'яті: " + _all.Count, 15, UiToolkitRoot.Accent));
            if (_all.Count == 0) _scroll.Add(Line("Статуї ставлять тим, хто зробив велике відкриття (стародавні руїни, складна технологія) або захистив селище від нападу.", 13, UiToolkitRoot.TextDim));
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var st = _all[i];
                var liveHero = sm.GetVillager(st.VillagerId);
                if (liveHero != null && !string.IsNullOrEmpty(liveHero.FullName)) st.Name = liveHero.FullName;   // Stage 68 (report 224703)
                var s = sm.GetSettlement(st.SettlementId);
                var outer = UiToolkitRoot.Row();
                outer.style.width = RowWidth;
                outer.style.marginBottom = 8;
                outer.style.alignItems = Align.Center;
                // Stage 49: always show crisp monument icon fallback immediately + async portrait upgrade
                var pic = new Image { scaleMode = ScaleMode.ScaleToFit };
                pic.style.width = 48; pic.style.height = 48; pic.style.marginRight = 8; pic.style.flexShrink = 0;
                pic.style.backgroundColor = new Color(1f, 1f, 1f, 0.06f);
                pic.image = Icons.Get(st.Kind >= 7 ? "castle" : "statue");
                VillagerData vd = null;
                if (!string.IsNullOrEmpty(st.Json))
                {
                    try
                    {
                        vd = JsonUtility.FromJson<VillagerData>(st.Json);
                        if (vd != null)
                        {
                            vd.Id = -(300000 + Mathf.Abs(st.VillagerId * 31 + st.Day));
                            if (st.Kind >= 7 && st.Kind <= 10) vd.RoyalTitle42 = (int)RoyalStatus42.Monarch;
                            var tex = PortraitStudio.Get(vd);
                            if (tex != null) { pic.scaleMode = ScaleMode.ScaleAndCrop; pic.image = tex; }
                            else _listPortraits49.Add((pic, vd));
                        }
                    }
                    catch { }
                }
                outer.Add(pic);

                var box = new VisualElement();
                box.style.flexGrow = 1;
                box.style.flexShrink = 1;
                box.style.width = RowWidth - 58f;
                string kindTag = st.Kind >= 7 ? "Королівський пам'ятник" : st.Kind >= 3 ? "Пам'ятник пророку" : st.Kind == 1 ? "Пам'ятник захиснику" : "Пам'ятник першовідкривачу";
                var l1 = UiToolkitRoot.Label(st.Name + " · " + kindTag + " · «" + (s != null ? s.Name : "?") + "»", 14, UiToolkitRoot.Text);
                var l2 = UiToolkitRoot.Label(Capital(st.Deed) + " (день " + st.Day + ")", 13, UiToolkitRoot.TextDim);
                box.Add(l1);
                box.Add(l2);
                var row = UiToolkitRoot.Row();
                var chosen = st;
                var open = UiToolkitRoot.Button("Докладно", null, () => Open(chosen));
                open.style.height = 24;
                row.Add(open);
                var show = UiToolkitRoot.Button("Показати", null, () => Focus(chosen.Position));
                show.style.height = 24;
                row.Add(show);
                box.Add(row);
                outer.Add(box);
                _scroll.Add(outer);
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
