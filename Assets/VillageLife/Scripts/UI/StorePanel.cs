using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Interaction;
using VillageLife.Settlements;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 18: the food storehouse window. Opens with the storehouse (click it). For every kind of food: its
    /// picture, name, units in store, eaten per day, produced per day, sold per day and the part kept for the
    /// winter; filter by category; on top the totals, how many days the food lasts, the winter reserve, what may
    /// be sold and the village's coins.
    /// </summary>
    public sealed class StorePanel : MonoBehaviour, IUiPanel
    {
        InteractionController _interaction;
        SettlementManager _settlements;
        Rect _rect;
        bool _visible;
        int _group = -1;
        Vector2 _scroll;
        GUIStyle _cell, _cellRight;

        public void Init(InteractionController interaction, SettlementManager settlements)
        {
            _interaction = interaction;
            _settlements = settlements;
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        public bool ContainsPointer(Vector2 p) => _visible && _rect.Contains(p);

        void OnGUI()
        {
            if (MainMenuPanel.IsBlocking) return;
            var view = _interaction != null ? _interaction.SelectedBuilding : null;
            _visible = view != null && view.Data != null && view.Data.Type == BuildingType.Storehouse && view.Data.Usable && _interaction.Mode == InteractionMode.Normal;
            if (!_visible) { _rect = Rect.zero; return; }
            var rt = _settlements.GetRuntime(view.Data.SettlementId);
            if (rt == null) { _visible = false; return; }
            UiStyles.Ensure();
            UiScale.Apply();
            if (_cell == null || _cell.normal.textColor != UiStyles.Small.normal.textColor)
            {
                _cell = new GUIStyle(UiStyles.Small) { wordWrap = false, alignment = TextAnchor.MiddleLeft, fontSize = 13 };
                _cellRight = new GUIStyle(_cell) { alignment = TextAnchor.MiddleRight };
            }
            var st = rt.Stock;
            var led = _settlements.LedgerOf(rt.Data.Id);
            float reserve = _settlements.WinterReserve(rt);
            float daily = Mathf.Max(1f, rt.Population * SettlementManager.EatPerDay);
            _rect = new Rect(10f, 56f, 640f, Mathf.Min(UiScale.VirtualHeight - 180f, 640f));
            GUI.Box(_rect, GUIContent.none, UiStyles.Panel);
            float x = _rect.x + 12f, y = _rect.y + 8f, w = _rect.width - 24f;
            GUI.Label(new Rect(x, y, w - 40f, 26f), "Продовольчий склад · «" + rt.Data.Name + "»", UiStyles.Title);
            if (GUI.Button(new Rect(_rect.xMax - 36f, y, 26f, 24f), "✕", UiStyles.Button)) _interaction.SelectBuilding(null);
            y += 30f;
            float food = st.Food;
            string summary = "Їжі: " + food.ToString("0") + " (вистачить на " + (food / daily).ToString("0.0") + " дн.) · на зиму треба: " + reserve.ToString("0") +
                             (food >= reserve ? " ✓" : " — бракує " + (reserve - food).ToString("0"));
            GUI.Label(new Rect(x, y, w, 20f), summary, food >= reserve ? UiStyles.Small : UiStyles.Warning);
            y += 20f;
            Icons.Draw(new Rect(x, y + 1f, 18f, 18f), "money");
            GUI.Label(new Rect(x + 22f, y, w - 22f, 20f), "Монет: " + st.Money.ToString("0") + " · виручено вчора " + led.MoneyEarned.ToString("0") + ", витрачено " + led.MoneySpent.ToString("0") +
                      " · населення " + rt.Population, UiStyles.Small);
            y += 24f;

            // category tabs
            string[] tabs = { "Усе", FoodInfo.GroupName(FoodGroup.Grain), FoodInfo.GroupName(FoodGroup.Vegetables), FoodInfo.GroupName(FoodGroup.Fruit), FoodInfo.GroupName(FoodGroup.Animal), FoodInfo.GroupName(FoodGroup.Prepared) };
            float tw = (w - 5 * 4f) / 6f;
            for (int i = 0; i < tabs.Length; i++)
                if (GUI.Button(new Rect(x + i * (tw + 4f), y, tw, 24f), tabs[i], _group == i - 1 ? UiStyles.ButtonActive : UiStyles.PowerButton)) _group = i - 1;
            y += 30f;

            // header
            float[] cols = { 30f, 150f, 70f, 80f, 80f, 70f, 90f };
            string[] heads = { "", "Продукт", "Є", "Їдять/день", "Вироб./день", "Продано", "На зиму" };
            float cx = x;
            for (int i = 0; i < cols.Length; i++) { GUI.Label(new Rect(cx, y, cols[i], 20f), heads[i], i >= 2 ? _cellRight : UiStyles.Header); cx += cols[i]; }
            y += 22f;
            float totalKeep = Mathf.Max(1f, st.LastingFood);
            Rect view2 = new Rect(x, y, w, _rect.yMax - y - 30f);
            int rows = 0;
            for (int i = 0; i < FoodInfo.Count; i++) if (_group < 0 || (int)FoodInfo.Group((FoodKind)i) == _group) rows++;
            _scroll = GUI.BeginScrollView(view2, _scroll, new Rect(0f, 0f, w - 18f, rows * 28f));
            float ry = 0f;
            for (int i = 0; i < FoodInfo.Count; i++)
            {
                var k = (FoodKind)i;
                if (_group >= 0 && (int)FoodInfo.Group(k) != _group) continue;
                float have = st.GetFood(k);
                float winter = FoodInfo.Keeps(k) ? Mathf.Min(have, reserve * have / totalKeep) : 0f;
                if (i % 2 == 0) UiStyles.Swatch(new Rect(0f, ry, w - 18f, 28f), new Color(1f, 1f, 1f, 0.03f));
                cx = 0f;
                Icons.Draw(new Rect(cx + 2f, ry + 2f, 24f, 24f), FoodInfo.Icon(k), have < 0.5f); cx += cols[0];
                GUI.Label(new Rect(cx, ry, cols[1], 28f), FoodInfo.Name(k) + (FoodInfo.Keeps(k) ? "" : " ·"), _cell); cx += cols[1];
                GUI.Label(new Rect(cx, ry, cols[2], 28f), have.ToString("0"), _cellRight); cx += cols[2];
                GUI.Label(new Rect(cx, ry, cols[3], 28f), Fmt(led.Consumed[i]), _cellRight); cx += cols[3];
                GUI.Label(new Rect(cx, ry, cols[4], 28f), Fmt(led.Produced[i]), _cellRight); cx += cols[4];
                GUI.Label(new Rect(cx, ry, cols[5], 28f), Fmt(led.Sold[i]), _cellRight); cx += cols[5];
                GUI.Label(new Rect(cx, ry, cols[6], 28f), FoodInfo.Keeps(k) ? winter.ToString("0") : "псується", _cellRight);
                ry += 28f;
            }
            GUI.EndScrollView();
            GUI.Label(new Rect(x, _rect.yMax - 26f, w, 20f), "· швидко псується. Продають лише надлишок понад зимовий запас; ціна вища там, де продукту бракує.", UiStyles.Small);
        }

        static string Fmt(float v) => v < 0.05f ? "—" : v.ToString(v < 10f ? "0.0" : "0");
    }

    /// <summary>Stage 18: the journal of the god's interventions (who, what was done, what came of it).</summary>
    public sealed class GodJournalPanel : MonoBehaviour, IUiPanel
    {
        public static bool Open;
        Rect _rect;
        Vector2 _scroll;

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        public bool ContainsPointer(Vector2 p) => Open && _rect.Contains(p);

        void OnGUI()
        {
            if (!Open || MainMenuPanel.IsBlocking) { _rect = Rect.zero; return; }
            UiStyles.Ensure();
            UiScale.Apply();
            _rect = new Rect(UiScale.VirtualWidth * 0.5f - 320f, 70f, 640f, 460f);
            GUI.Box(_rect, GUIContent.none, UiStyles.Panel);
            GUI.Label(new Rect(_rect.x + 12f, _rect.y + 8f, 560f, 26f), "Журнал божих втручань", UiStyles.Title);
            if (GUI.Button(new Rect(_rect.xMax - 36f, _rect.y + 8f, 26f, 24f), "✕", UiStyles.Button)) Open = false;
            var list = SettlementManager.GodJournal;
            Rect area = new Rect(_rect.x + 12f, _rect.y + 42f, _rect.width - 24f, _rect.height - 54f);
            float h = 0f;
            for (int i = 0; i < list.Count; i++) h += 44f;
            _scroll = GUI.BeginScrollView(area, _scroll, new Rect(0f, 0f, area.width - 18f, Mathf.Max(h, area.height)));
            float y = 0f;
            if (list.Count == 0) GUI.Label(new Rect(0f, 0f, area.width - 20f, 40f), "Ви ще не втручалися в долі людей. Оберіть людину → «Доля».", UiStyles.Small);
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var d = list[i];
                GUI.Label(new Rect(0f, y, area.width - 20f, 20f), "День " + d.Day + " · " + d.Who + ": " + d.What, UiStyles.Label);
                GUI.Label(new Rect(14f, y + 20f, area.width - 34f, 20f), d.Result ?? "", UiStyles.Small);
                y += 44f;
            }
            GUI.EndScrollView();
        }
    }
}
