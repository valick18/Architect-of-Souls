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
    /// Stage 23 (UI Toolkit): «Добро і зло»: the kindest people and the most wicked ones, with the god's tools:
    /// show, bless, punish, lightning, rejuvenate, pardon. Key U, the «Вікна» menu or the person's card.
    /// Also draws the hint while the god chooses where a person moves (InteractionMode.Relocate).
    /// </summary>
    public sealed class KarmaPanel : MonoBehaviour
    {
        public static bool Open;
        const int MaxRows = 12;

        InteractionController _interaction;
        SettlementManager _settlements;
        VisualElement _win;
        ScrollView _good, _evil;
        Label _scopeLabel;
        Button _allButton, _hereButton;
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
            _win = UiToolkitRoot.Window("Добро і зло", () => Open = false, 900);
            _win.style.left = new Length(50, LengthUnit.Percent);
            _win.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0);
            _win.style.top = 70;
            _win.Add(UiToolkitRoot.Label("Люди, які роблять добро, і ті, хто чинить зло. Благословіть або покарайте на свій розсуд.", 13, UiToolkitRoot.TextDim));
            var scope = UiToolkitRoot.Row();
            scope.style.marginTop = 4;
            scope.style.marginBottom = 6;
            _allButton = UiToolkitRoot.Button("Уся планета", null, () => { _onlyHere = false; _dirty = true; });
            _hereButton = UiToolkitRoot.Button("Поселення вибраної людини", null, () => { _onlyHere = true; _dirty = true; });
            scope.Add(_allButton);
            scope.Add(_hereButton);
            _scopeLabel = UiToolkitRoot.Label("", 12, UiToolkitRoot.TextDim);
            _scopeLabel.style.marginLeft = 10;
            scope.Add(_scopeLabel);
            _win.Add(scope);
            var cols = UiToolkitRoot.Row();
            cols.style.alignItems = Align.FlexStart;
            _good = Column(cols, "Найдобріші", new Color(0.55f, 0.9f, 0.55f));
            _evil = Column(cols, "Лиходії", UiToolkitRoot.Warn);
            _win.Add(cols);
            ui.Add(_win);
        }

        static ScrollView Column(VisualElement parent, string title, Color color)
        {
            var col = new VisualElement();
            col.style.width = new Length(50, LengthUnit.Percent);
            col.style.paddingRight = 6;
            col.Add(UiToolkitRoot.Label(title, 17, color, true));
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.maxHeight = 520;
            col.Add(scroll);
            parent.Add(col);
            return scroll;
        }

        void Fill()
        {
            int sid = -1;
            var sel = _interaction != null && _interaction.Selected != null ? _interaction.Selected.Data : null;
            if (_onlyHere && sel != null) sid = sel.SettlementId;
            var s = sid >= 0 ? _settlements.GetSettlement(sid) : null;
            _scopeLabel.text = s != null ? "«" + s.Name + "»" : _onlyHere ? "оберіть людину" : "усі поселення";
            UiToolkitRoot.SetOn(_allButton, sid < 0);
            UiToolkitRoot.SetOn(_hereButton, sid >= 0);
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
            box.style.marginBottom = 6;
            box.style.paddingLeft = box.style.paddingRight = 6;
            box.style.paddingTop = box.style.paddingBottom = 5;
            box.style.backgroundColor = new Color(1f, 1f, 1f, 0.04f);
            box.style.borderTopLeftRadius = box.style.borderTopRightRadius = box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = 6;
            var head = UiToolkitRoot.Row();
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            Texture tex = PortraitStudio.Get(v);
            if (tex == null) tex = Icons.Portrait(v.Appearance, v.Gender == Gender.Female, (int)stage, v.Sick);
            var img = new Image { image = tex, scaleMode = ScaleMode.ScaleAndCrop };
            img.style.width = 40;
            img.style.height = 40;
            img.style.marginRight = 6;
            head.Add(img);
            var text = new VisualElement();
            text.style.flexShrink = 1;
            var home = _settlements.GetSettlement(v.SettlementId);
            text.Add(UiToolkitRoot.Label(v.FullName + " · " + Mathf.FloorToInt(v.AgeYears) + " р." + (home != null ? " · «" + home.Name + "»" : ""), 14, null, true));
            text.Add(UiToolkitRoot.Label("Добрих справ: " + v.GoodDeeds + " · провин: " + v.Misdeeds + (v.Verdict != 0 ? " · чекає вироку" : ""), 12, UiToolkitRoot.TextDim));
            string last = good ? v.LastGoodDeed : v.LastMisdeed;
            if (!string.IsNullOrEmpty(last)) text.Add(UiToolkitRoot.Label((good ? "Останнє: " : "Остання провина: ") + last, 12, good ? new Color(0.7f, 0.9f, 0.7f) : new Color(1f, 0.7f, 0.6f)));
            head.Add(text);
            box.Add(head);
            var buttons = UiToolkitRoot.Row();
            buttons.style.flexWrap = Wrap.Wrap;
            buttons.style.marginTop = 4;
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
            b.style.height = 24;
            b.style.fontSize = 12;
            b.style.marginTop = 2;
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
            var r = new Rect(UiScale.VirtualWidth * 0.5f - 330f, 60f, 660f, 34f);
            GUI.Box(r, GUIContent.none, UiStyles.Panel);
            GUI.Label(new Rect(r.x + 12f, r.y + 7f, r.width - 24f, 22f), text, UiStyles.Label);
        }
    }
}
