using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Buildings;
using VillageLife.Economy;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 18 (UI Toolkit since stage 22): the food storehouse window. Opens with the storehouse (click it). For
    /// every kind of food: its picture, name, units in store, eaten / produced / sold per day and the part kept for
    /// the winter; category tabs; on top the totals, days of food, the winter reserve and the village's coins.
    /// </summary>
    public sealed class StorePanel : MonoBehaviour
    {
        InteractionController _interaction;
        SettlementManager _settlements;
        VisualElement _win, _list;
        Label _summary, _money, _title;
        readonly List<Button> _tabs = new List<Button>();
        readonly Dictionary<int, (VisualElement row, Image icon, Label have, Label eat, Label made, Label sold, Label winter)> _rows =
            new Dictionary<int, (VisualElement, Image, Label, Label, Label, Label, Label)>();
        int _group = -1;
        float _next;

        public void Init(InteractionController interaction, SettlementManager settlements)
        {
            _interaction = interaction;
            _settlements = settlements;
            UiToolkitRoot.Ensure(gameObject);
        }

        void Build()
        {
            var ui = UiToolkitRoot.Instance;
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("Продовольчий склад", () => _interaction.SelectBuilding(null), 680);
            _win.style.left = 12; _win.style.top = 60;
            _win.style.maxHeight = 700;
            _title = UiToolkitRoot.Label("", 15, UiToolkitRoot.Text, true);
            _summary = UiToolkitRoot.Label("", 13);
            _money = UiToolkitRoot.Label("", 13, UiToolkitRoot.TextDim);
            _win.Add(_title);
            _win.Add(_summary);
            var mrow = UiToolkitRoot.Row();
            mrow.Add(UiToolkitRoot.Icon("money", 18));
            mrow.Add(_money);
            _win.Add(mrow);
            var tabs = UiToolkitRoot.Row();
            tabs.style.marginTop = 6; tabs.style.marginBottom = 6;
            string[] names = { "Усе", FoodInfo.GroupName(FoodGroup.Grain), FoodInfo.GroupName(FoodGroup.Vegetables), FoodInfo.GroupName(FoodGroup.Fruit), FoodInfo.GroupName(FoodGroup.Animal), FoodInfo.GroupName(FoodGroup.Prepared) };
            for (int i = 0; i < names.Length; i++)
            {
                int g = i - 1;
                var b = UiToolkitRoot.Button(names[i], null, () => { _group = g; Refresh(true); });
                b.style.flexGrow = 1;
                _tabs.Add(b);
                tabs.Add(b);
            }
            _win.Add(tabs);
            _win.Add(Header());
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.maxHeight = 470;
            _list = scroll.contentContainer;
            for (int i = 0; i < FoodInfo.Count; i++)
            {
                var k = (FoodKind)i;
                var row = UiToolkitRoot.Row();
                row.style.height = 30;
                if (i % 2 == 0) row.style.backgroundColor = new Color(1f, 1f, 1f, 0.035f);
                var icon = UiToolkitRoot.Icon(FoodInfo.Icon(k), 24);
                row.Add(icon);
                row.Add(Cell(FoodInfo.Name(k) + (FoodInfo.Keeps(k) ? "" : " ·"), 150, false));
                var have = Cell("", 70, true); var eat = Cell("", 85, true); var made = Cell("", 85, true); var sold = Cell("", 75, true); var winter = Cell("", 90, true);
                row.Add(have); row.Add(eat); row.Add(made); row.Add(sold); row.Add(winter);
                _rows[i] = (row, icon, have, eat, made, sold, winter);
                scroll.Add(row);
            }
            _win.Add(scroll);
            _win.Add(UiToolkitRoot.Label("· швидко псується. Продають лише надлишок понад зимовий запас; ціна вища там, де продукту бракує.", 12, UiToolkitRoot.TextDim));
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        static VisualElement Header()
        {
            var h = UiToolkitRoot.Row();
            h.style.borderBottomWidth = 1;
            h.style.borderBottomColor = UiToolkitRoot.PanelBorder;
            h.Add(Spacer(24));
            h.Add(Cell("Продукт", 150, false, true));
            h.Add(Cell("Є", 70, true, true)); h.Add(Cell("Їдять/день", 85, true, true)); h.Add(Cell("Вироб./день", 85, true, true));
            h.Add(Cell("Продано", 75, true, true)); h.Add(Cell("На зиму", 90, true, true));
            return h;
        }

        static VisualElement Spacer(float w) { var e = new VisualElement(); e.style.width = w; return e; }

        static Label Cell(string text, float width, bool right, bool head = false)
        {
            var l = UiToolkitRoot.Label(text, 13, head ? UiToolkitRoot.Accent : UiToolkitRoot.Text, head);
            l.style.width = width;
            l.style.unityTextAlign = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            return l;
        }

        void Update()
        {
            if (_win == null) { if (UiToolkitRoot.Instance != null && UiToolkitRoot.Instance.Root != null) Build(); if (_win == null) return; }
            var view = _interaction != null ? _interaction.SelectedBuilding : null;
            bool show = !MainMenuPanel.IsBlocking && view != null && view.Data != null && view.Data.Type == BuildingType.Storehouse && view.Data.Usable && _interaction.Mode == InteractionMode.Normal;
            _win.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            Refresh(false);
        }

        void Refresh(bool tabsChanged)
        {
            var view = _interaction != null ? _interaction.SelectedBuilding : null;
            if (view == null || view.Data == null) return;
            var rt = _settlements.GetRuntime(view.Data.SettlementId);
            if (rt == null) return;
            var st = rt.Stock;
            var led = _settlements.LedgerOf(rt.Data.Id);
            float reserve = _settlements.WinterReserve(rt);
            float daily = Mathf.Max(1f, rt.Population * SettlementManager.EatPerDay);
            float food = st.Food;
            _title.text = "«" + rt.Data.Name + "» · населення " + rt.Population;
            _summary.text = "Їжі: " + food.ToString("0") + " (вистачить на " + (food / daily).ToString("0.0") + " дн.) · на зиму треба: " + reserve.ToString("0") +
                            (food >= reserve ? " ✓" : " — бракує " + (reserve - food).ToString("0"));
            _summary.style.color = food >= reserve ? UiToolkitRoot.Text : UiToolkitRoot.Warn;
            _money.text = "Монет: " + st.Money.ToString("0") + " · виручено вчора " + led.MoneyEarned.ToString("0") + ", витрачено " + led.MoneySpent.ToString("0");
            for (int i = 0; i < _tabs.Count; i++) UiToolkitRoot.SetOn(_tabs[i], _group == i - 1);
            float totalKeep = Mathf.Max(1f, st.LastingFood);
            foreach (var kv in _rows)
            {
                var k = (FoodKind)kv.Key;
                var r = kv.Value;
                bool visible = _group < 0 || (int)FoodInfo.Group(k) == _group;
                r.row.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible) continue;
                float have = st.GetFood(k);
                r.icon.tintColor = have < 0.5f ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
                r.have.text = have.ToString("0");
                r.eat.text = Fmt(led.Consumed[kv.Key]);
                r.made.text = Fmt(led.Produced[kv.Key]);
                r.sold.text = Fmt(led.Sold[kv.Key]);
                r.winter.text = FoodInfo.Keeps(k) ? Mathf.Min(have, reserve * have / totalKeep).ToString("0") : "псується";
            }
        }

        static string Fmt(float v) => v < 0.05f ? "—" : v.ToString(v < 10f ? "0.0" : "0");
    }

    /// <summary>Stage 18 (UI Toolkit since stage 22): the journal of the god's interventions (who, what, what came of it).</summary>
    public sealed class GodJournalPanel : MonoBehaviour
    {
        public static bool Open;
        VisualElement _win;
        ScrollView _scroll;
        int _shown = -1;
        bool _wasOpen;

        void Update()
        {
            if (_win == null)
            {
                var ui = UiToolkitRoot.Ensure(gameObject);
                if (ui.Root == null) return;
                _win = UiToolkitRoot.Window("Журнал божих втручань", () => Open = false, 660);
                _win.style.left = new Length(50, LengthUnit.Percent);
                _win.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0);
                _win.style.top = 80;
                _scroll = new ScrollView(ScrollViewMode.Vertical);
                _scroll.style.maxHeight = 460;
                _win.Add(_scroll);
                ui.Add(_win);
            }
            bool show = Open && !MainMenuPanel.IsBlocking;
            _win.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) { _wasOpen = false; return; }
            var list = SettlementManager.GodJournal;
            if (_wasOpen && list.Count == _shown) return;
            _wasOpen = true;
            _shown = list.Count;
            _scroll.Clear();
            if (list.Count == 0) _scroll.Add(UiToolkitRoot.Label("Ви ще не втручалися в долі людей. Оберіть людину → «Доля» або поселення у вікні дипломатії.", 13, UiToolkitRoot.TextDim));
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var d = list[i];
                var box = new VisualElement();
                box.style.marginBottom = 6;
                box.Add(UiToolkitRoot.Label("День " + d.Day + " · " + d.Who + ": " + d.What, 14));
                if (!string.IsNullOrEmpty(d.Result)) box.Add(UiToolkitRoot.Label(d.Result, 12, UiToolkitRoot.TextDim));
                _scroll.Add(box);
            }
        }
    }
}
