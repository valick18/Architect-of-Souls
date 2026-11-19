using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 23 (UI Toolkit; stage 25: tabs, fixed card widths, a clipped scroll list): «Добро і зло»: the kindest people and the most wicked ones, with the god's tools:
    /// show, bless, punish, lightning, rejuvenate, pardon. Key U, the «Вікна» menu or the person's card.
    /// Also draws the hint while the god chooses where a person moves (InteractionMode.Relocate).
    /// Fix pack (UI): the window and its two columns follow the screen (they were a fixed 980 px with 470 px columns that
    /// ran under the villager card and the settlement list on narrower screens), the lists fit the screen height, each
    /// card is marked green or red, and the relocation hint is as wide as its text.
    /// </summary>
    public sealed class KarmaPanel : MonoBehaviour
    {
        public static bool Open;
        const int MaxRows = 12;
        const float WinWidth = 980f, ColGap = 16f;   // Fix pack (UI): the column width is computed (FitLayout), was a fixed 470
        float _colWidth = 467f, _listHeight = 560f;
        VisualElement _goodCol, _evilCol;

        InteractionController _interaction;
        SettlementManager _settlements;
        VisualElement _win;
        ScrollView _good, _evil;
        Label _scopeLabel;
        TabBar _tabs;
        bool _onlyHere, _dirty = true;
        float _refresh;

        public void Init(InteractionController interaction, SettlementManager settlements)
        {
            _interaction = interaction;
            _settlements = settlements;
        }

        void Update()
        {
            if (_settlements == null) return;
            if (!MainMenuPanel.IsBlocking && GUIUtility.keyboardControl == 0 && InputService.Pressed(GameAction.Karma)) { Open = !Open; _dirty = true; }
            if (_win == null) Build();
            if (_win == null) return;
            bool show = Open && !MainMenuPanel.IsBlocking;
            _win.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) { _dirty = true; return; }
            FitLayout();   // Fix pack (UI)
            _refresh -= Time.unscaledDeltaTime;
            if (!_dirty && _refresh > 0f) return;
            _refresh = 1.5f;
            _dirty = false;
            Fill();
        }

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui.Root == null) return;
            _win = UiToolkitRoot.Window("Добро і зло", () => Open = false, WinWidth);
            _win.style.left = new Length(50, LengthUnit.Percent);
            _win.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0);
            _win.style.top = 70;
            _win.Add(UiToolkitRoot.Label("Люди, які роблять добро, і ті, хто чинить зло. Благословіть або покарайте на свій розсуд.", 13, UiToolkitRoot.TextDim));
            // Stage 25: real tabs; the chosen village is shown under them (it no longer squeezes the tab row)
            _tabs = new TabBar(new[] { "Уся планета", "Поселення вибраної людини" }, 0, i => { _onlyHere = i == 1; _dirty = true; });
            _tabs.style.marginTop = 8;
            _win.Add(_tabs);
            _scopeLabel = UiToolkitRoot.Label("", 13, UiToolkitRoot.TextDim);
            _scopeLabel.style.marginBottom = 6;
            _win.Add(_scopeLabel);
            var cols = UiToolkitRoot.Row();
            cols.style.alignItems = Align.FlexStart;
            cols.style.justifyContent = Justify.SpaceBetween;
            cols.style.flexShrink = 0;
            _good = Column(cols, "Найдобріші", new Color(0.55f, 0.9f, 0.55f), _colWidth, _listHeight, out _goodCol);
            _evil = Column(cols, "Лиходії", UiToolkitRoot.Warn, _colWidth, _listHeight, out _evilCol);
            _win.Add(cols);
            ui.Add(_win);
        }

        static ScrollView Column(VisualElement parent, string title, Color color, float width, float listHeight, out VisualElement col)
        {
            col = new VisualElement();
            col.style.width = width;             // Stage 25: fixed widths, the cards never collapse (Fix pack (UI): computed by FitLayout)
            col.style.flexShrink = 0;
            var head = UiToolkitRoot.Label(title, 17, color, true);
            head.style.marginBottom = 4;
            col.Add(head);
            var scroll = UiToolkitRoot.Scroll(listHeight);
            col.Add(scroll);
            parent.Add(col);
            return scroll;
        }

        /// <summary>Fix pack (UI): window width = min(980, screen - 40); two equal columns; lists as tall as the screen
        /// allows above the god's powers bar. Rebuilds the cards when the column width changes.</summary>
        void FitLayout()
        {
            float w = UiToolkitRoot.FitWidth(_win, WinWidth, 40f, 560f);
            float col = Mathf.Floor((w - 30f - ColGap) * 0.5f);   // window padding 14 + 14 and border 1 + 1
            if (Mathf.Abs(col - _colWidth) > 0.5f)
            {
                _colWidth = col;
                if (_goodCol != null) _goodCol.style.width = col;
                if (_evilCol != null) _evilCol.style.width = col;
                _dirty = true;
            }
            float listH = Mathf.Round(Mathf.Clamp(UiToolkitRoot.PanelHeight() - 70f - 240f, 200f, 560f));
            if (Mathf.Abs(listH - _listHeight) > 0.5f)
            {
                _listHeight = listH;
                if (_good != null) _good.style.maxHeight = listH;
                if (_evil != null) _evil.style.maxHeight = listH;
            }
        }

        void Fill()
        {
            int sid = -1;
            var sel = _interaction != null && _interaction.Selected != null ? _interaction.Selected.Data : null;
            if (_onlyHere && sel != null) sid = sel.SettlementId;
            var s = sid >= 0 ? _settlements.GetSettlement(sid) : null;
            _scopeLabel.text = s != null ? "Поселення «" + s.Name + "»" : _onlyHere ? "Оберіть людину на карті, щоб побачити її поселення. Поки показано всю планету." : "Усі поселення планети";
            _scopeLabel.style.color = _onlyHere && s == null ? UiToolkitRoot.Warn : UiToolkitRoot.TextDim;
            _tabs.Select(_onlyHere ? 1 : 0, false);
            FillList(_good, _settlements.KindestPeople(sid, MaxRows), true);
            FillList(_evil, _settlements.WickedPeople(sid, MaxRows), false);
        }

        void FillList(ScrollView scroll, List<VillagerData> people, bool good)
        {
            scroll.Clear();
            if (people.Count == 0)
            {
                scroll.Add(UiToolkitRoot.Label(good ? "Поки ніхто не відзначився добрими справами." : "Лиходіїв немає.", 13, UiToolkitRoot.TextDim));
                return;
            }
            foreach (var v in people) scroll.Add(PersonRow(v, good));
        }

        VisualElement PersonRow(VillagerData v, bool good)
        {
            var box = new VisualElement();
            box.style.width = _colWidth - 18f;   // Stage 25: room for the scrollbar
            box.style.flexShrink = 0;
            box.style.marginBottom = 6;
            box.style.paddingLeft = box.style.paddingRight = 6;
            box.style.paddingTop = box.style.paddingBottom = 5;
            box.style.backgroundColor = new Color(1f, 1f, 1f, 0.04f);
            box.style.borderTopLeftRadius = box.style.borderTopRightRadius = box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = 6;
            box.style.borderLeftWidth = 3;   // Fix pack (UI): green for the kind, red for the wicked
            box.style.borderLeftColor = good ? new Color(0.55f, 0.9f, 0.55f, 0.7f) : new Color(1f, 0.55f, 0.4f, 0.7f);
            var head = UiToolkitRoot.Row();
            head.style.alignItems = Align.FlexStart;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            Texture tex = PortraitStudio.Get(v);
            if (tex == null) tex = Icons.Portrait(v.Appearance, v.Gender == Gender.Female, (int)stage, v.Sick);
            var img = new Image { image = tex, scaleMode = ScaleMode.ScaleAndCrop };
            img.style.width = 40;
            img.style.height = 40;
            img.style.marginRight = 8;
            img.style.flexShrink = 0;
            img.style.borderTopLeftRadius = img.style.borderTopRightRadius = img.style.borderBottomLeftRadius = img.style.borderBottomRightRadius = 5;
            head.Add(img);
            var text = new VisualElement();
            text.style.flexGrow = 1;
            text.style.flexShrink = 1;
            text.style.width = _colWidth - 18f - 12f - 3f - 48f;   // Fix pack (UI): minus the 3 px marker border
            var home = _settlements.GetSettlement(v.SettlementId);
            text.Add(UiToolkitRoot.Label(v.FullName + " · " + Mathf.FloorToInt(v.AgeYears) + " р." + (home != null ? " · «" + home.Name + "»" : ""), 14, null, true));
            text.Add(UiToolkitRoot.Label("Добрих справ: " + v.GoodDeeds + " · провин: " + v.Misdeeds + (v.Verdict != 0 ? " · чекає вироку" : ""), 12, UiToolkitRoot.TextDim));
            string last = good ? v.LastGoodDeed : v.LastMisdeed;
            if (!string.IsNullOrEmpty(last)) text.Add(UiToolkitRoot.Label((good ? "Останнє: " : "Остання провина: ") + last, 12, good ? new Color(0.7f, 0.9f, 0.7f) : new Color(1f, 0.7f, 0.6f)));
            head.Add(text);
            box.Add(head);
            var buttons = UiToolkitRoot.Row();
            buttons.style.flexWrap = Wrap.Wrap;
            buttons.style.marginTop = 6;
            buttons.Add(Small("Показати", null, () =>
            {
                var view = _settlements.GetView(v.Id);
                if (view != null && _interaction != null) _interaction.Follow(view);
            }));
            buttons.Add(Small("Благословити", "goodname", () => { bool ok = _settlements.GodBless(v, out var m); Do(ok, m); }));
            buttons.Add(Small("Покарати", "curse", () => { bool ok = _settlements.GodPunish(v, out var m); Do(ok, m); }));
            if (!good) buttons.Add(Small("Блискавка", null, () => { bool ok = _settlements.GodSmitePerson(v, out var m); Do(ok, m); }));
            if (good) buttons.Add(Small("Омолодити", "heal", () => { bool ok = _settlements.GodRejuvenate(v, out var m); Do(ok, m); }));
            if (!good) buttons.Add(Small("Помилувати", "pardon", () => { bool ok = _settlements.GodPardon(v, out var m); Do(ok, m); }));
            box.Add(buttons);
            return box;
        }

        static Button Small(string text, string icon, System.Action click)
        {
            var b = UiToolkitRoot.Button(text, icon, click);
            b.style.height = 26;
            b.style.fontSize = 12;
            b.style.marginTop = 2;
            b.style.marginBottom = 2;
            b.style.paddingLeft = b.style.paddingRight = 7;
            return b;
        }

        void Do(bool ok, string message)
        {
            if (!ok && !string.IsNullOrEmpty(message)) Notifications.Post(message);
            _dirty = true;
        }

        void OnGUI()
        {
            if (_interaction == null || _interaction.Mode != InteractionMode.Relocate || MainMenuPanel.IsBlocking) return;
            UiStyles.Ensure();
            UiScale.Apply();
            var v = _interaction.RelocateTarget;
            string text = (_interaction.RelocateFound ? "Нове поселення: " : "Переселення: ") + (v != null ? v.FullName : "") +
                          " — клацніть на землі. ПКМ або Esc — скасувати";
            // Fix pack (UI): as wide as its text (a fixed 660 px box cut a long name, the label wrapped out of the box)
            float tw = Mathf.Min(UiScale.VirtualWidth - 40f, Mathf.Max(360f, UiStyles.TopInfo.CalcSize(new GUIContent(text)).x + 30f));
            var r = new Rect(UiScale.VirtualWidth * 0.5f - tw * 0.5f, 60f, tw, 34f);
            GUI.Box(r, GUIContent.none, UiStyles.Panel);
            GUI.Label(new Rect(r.x + 12f, r.y + 4f, r.width - 24f, 26f), text, UiStyles.TopInfo);
        }
    }
}
