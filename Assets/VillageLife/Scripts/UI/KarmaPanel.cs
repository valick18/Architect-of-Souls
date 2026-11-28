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
    /// Fix pack 4: the buttons of a card are a grid of equal buttons that wraps (they overlapped into one string).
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
        VisualElement _win, _colsBox48;
        ScrollView _good, _evil, _prayers48;
        Label _scopeLabel;
        TabBar _tabs;
        int _tabIdx48;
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
            _win = UiToolkitRoot.Window("Добро, зло та молитви", () => Open = false, WinWidth);
            _win.style.left = new Length(50, LengthUnit.Percent);
            _win.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0);
            _win.style.top = 70;
            _win.Add(UiToolkitRoot.Label("Добро і зло мешканців, а також активні молитви поселень в одному вікні.", 13, UiToolkitRoot.TextDim));
            // Stage 51: 3rd tab switches cleanly to the full original rich Prayers view inside the unified window flow
            _tabs = new TabBar(new[] { "Вся планета", "Обране поселення", "Молитви людей" }, 0, i =>
            {
                if (i == 2)
                {
                    Open = false;
                    if (PrayersPanel.Instance != null) PrayersPanel.Instance.OpenDirect51();
                    return;
                }
                _tabIdx48 = i;
                _onlyHere = i == 1;
                _dirty = true;
            });
            _tabs.style.marginTop = 8;
            _win.Add(_tabs);
            _scopeLabel = UiToolkitRoot.Label("", 13, UiToolkitRoot.TextDim);
            _scopeLabel.style.marginBottom = 6;
            _win.Add(_scopeLabel);
            _colsBox48 = UiToolkitRoot.Row();
            _colsBox48.style.alignItems = Align.FlexStart;
            _colsBox48.style.justifyContent = Justify.SpaceBetween;
            _colsBox48.style.flexShrink = 0;
            _good = Column(_colsBox48, "Найдобріші", new Color(0.55f, 0.9f, 0.55f), _colWidth, _listHeight, out _goodCol);
            _evil = Column(_colsBox48, "Лиходії", UiToolkitRoot.Warn, _colWidth, _listHeight, out _evilCol);
            _win.Add(_colsBox48);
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
            if (_colsBox48 != null) _colsBox48.style.display = DisplayStyle.Flex;
            _tabs.Select(_onlyHere ? 1 : 0, false);

            int sid = -1;
            var sel = _interaction != null && _interaction.Selected != null ? _interaction.Selected.Data : null;
            if (_onlyHere && sel != null) sid = sel.SettlementId;
            var s = sid >= 0 ? _settlements.GetSettlement(sid) : null;
            _scopeLabel.text = s != null ? "Поселення «" + s.Name + "»" : _onlyHere ? "Оберіть людину на карті, щоб побачити її поселення. Поки показано всю планету." : "Усі поселення планети";
            _scopeLabel.style.color = _onlyHere && s == null ? UiToolkitRoot.Warn : UiToolkitRoot.TextDim;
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
            // Stage 31 (bug report «іконки дивні облич людей у добрі і злі»): the 192 px photo of the head and shoulders was
            // squeezed into 40 px, so a face was a few pixels under a big hat and looked like a doll. Now the picture is
            // bigger (54 px), cropped to the face (the middle of the photo, a little above the centre) and framed in the
            // colour of the column (green for the kind, red for the wicked), on the same dark background as the photos.
            var img = new Image { image = tex, scaleMode = ScaleMode.ScaleAndCrop };
            if (tex is RenderTexture) img.uv = new Rect(0.16f, 0.2f, 0.68f, 0.68f);
            img.style.width = 54;
            img.style.height = 54;
            img.style.marginRight = 8;
            img.style.flexShrink = 0;
            img.style.backgroundColor = new Color(0.16f, 0.2f, 0.27f, 1f);
            img.style.borderTopWidth = img.style.borderBottomWidth = img.style.borderLeftWidth = img.style.borderRightWidth = 2;
            img.style.borderTopColor = img.style.borderBottomColor = img.style.borderLeftColor = img.style.borderRightColor =
                good ? new Color(0.55f, 0.9f, 0.55f, 0.8f) : new Color(1f, 0.55f, 0.4f, 0.8f);
            img.style.borderTopLeftRadius = img.style.borderTopRightRadius = img.style.borderBottomLeftRadius = img.style.borderBottomRightRadius = 27;
            head.Add(img);
            var text = new VisualElement();
            text.style.flexGrow = 1;
            text.style.flexShrink = 1;
            text.style.width = _colWidth - 18f - 12f - 3f - 62f;   // Stage 31: the portrait is 54 px now   // Fix pack (UI): minus the 3 px marker border
            var home = _settlements.GetSettlement(v.SettlementId);
            text.Add(UiToolkitRoot.Label(v.FullName + " · " + Mathf.FloorToInt(v.AgeYears) + " р." + (home != null ? " · «" + home.Name + "»" : ""), 14, null, true));
            string repentTag = !good && v.Misdeeds > 0
                ? (v.Repented67 ? (v.Gender == Gender.Female ? " · Розкаялася √" : " · Розкаявся √")
                                : (v.Gender == Gender.Female ? " · Не розкаялася" : " · Не розкаявся"))
                : "";
            text.Add(UiToolkitRoot.Label("Добрих справ: " + v.GoodDeeds + " · провин: " + v.Misdeeds + repentTag + (v.Verdict != 0 ? " · чекає вироку" : ""), 12,
                !good && v.Repented67 ? new Color(0.65f, 0.92f, 0.65f) : UiToolkitRoot.TextDim));
            // Stage 67: show exact list of recent sins (including murders & victims!) or good deeds
            var log = good ? v.GoodLog67 : v.SinLog67;
            if (log != null && log.Count > 0)
            {
                int start = Mathf.Max(0, log.Count - 3);
                string joined = "";
                for (int li = log.Count - 1; li >= start; li--)
                    joined += (joined.Length > 0 ? "\n" : "") + "• " + log[li];
                text.Add(UiToolkitRoot.Label(joined, 11, good ? new Color(0.72f, 0.92f, 0.72f) : new Color(1f, 0.72f, 0.62f)));
            }
            else
            {
                string last = good ? v.LastGoodDeed : v.LastMisdeed;
                if (!string.IsNullOrEmpty(last)) text.Add(UiToolkitRoot.Label((good ? "Останнє: " : "Остання провина: ") + last, 12, good ? new Color(0.7f, 0.9f, 0.7f) : new Color(1f, 0.7f, 0.6f)));
            }
            head.Add(text);
            box.Add(head);
            // Fix pack 4: the god's tools sit in a grid of equal buttons (2 or 3 per line, wrapping to a second line), each
            // with its icon and a readable caption; they used to overlap into one unreadable string (see UiToolkitRoot.Button)
            var actions = new List<Button>();
            actions.Add(Small("Показати", "follow", () =>
            {
                var view = _settlements.GetView(v.Id);
                if (view != null && _interaction != null) _interaction.Follow(view);
            }));
            actions.Add(Small("Благословити", "goodname", () => { bool ok = _settlements.GodBless(v, out var m); Do(ok, m); }));
            actions.Add(Small("Покарати", "curse", () => { bool ok = _settlements.GodPunish(v, out var m); Do(ok, m); }));
            if (!good) actions.Add(Small("Блискавка", "strike", () => { bool ok = _settlements.GodSmitePerson(v, out var m); Do(ok, m); }));
            if (good) actions.Add(Small("Омолодити", "heal", () => { bool ok = _settlements.GodRejuvenate(v, out var m); Do(ok, m); }));
            if (!good) actions.Add(Small("Помилувати", "pardon", () => { bool ok = _settlements.GodPardon(v, out var m); Do(ok, m); }));
            box.Add(ActionGrid(actions, _colWidth - 18f - 15f));   // the card's content: minus padding 6 + 6 and the 3 px marker
            return box;
        }

        const float ActionMinWidth = 124f, ActionGap = 4f;   // Fix pack 4: «Благословити» with its icon fits in 124 px

        /// <summary>Fix pack 4: lays the buttons out in rows of equal width: as many per row as fit at ActionMinWidth,
        /// spread evenly over the rows (4 buttons: 2 + 2, 5 buttons: 3 + 2); every button gets the same width.</summary>
        static VisualElement ActionGrid(List<Button> buttons, float width)
        {
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.flexShrink = 0;
            grid.style.width = width;
            grid.style.marginTop = 4;
            int n = buttons.Count;
            if (n == 0) return grid;
            int maxCols = Mathf.Clamp(Mathf.FloorToInt((width + ActionGap) / (ActionMinWidth + ActionGap)), 1, n);
            int rows = (n + maxCols - 1) / maxCols;
            int cols = Mathf.Max(1, (n + rows - 1) / rows);
            float bw = Mathf.Max(40f, Mathf.Floor((width - ActionGap * (cols - 1)) / cols));
            for (int i = 0; i < n; i++)
            {
                var b = buttons[i];
                b.style.width = bw;
                b.style.marginLeft = 0;
                b.style.marginRight = i % cols == cols - 1 ? 0f : ActionGap;
                b.style.marginTop = b.style.marginBottom = ActionGap * 0.5f;
                grid.Add(b);
            }
            return grid;
        }

        static Button Small(string text, string icon, System.Action click)
        {
            var b = UiToolkitRoot.Button(text, icon, click);
            b.style.height = 26;
            UiToolkitRoot.SetButtonFontSize(b, 12);   // Fix pack 4: the caption label of an icon button too
            b.style.paddingLeft = b.style.paddingRight = 6;
            // Fix pack 4: a caption wider than the button ends in an ellipsis inside it instead of running over the next one
            b.style.overflow = Overflow.Hidden;
            b.style.textOverflow = TextOverflow.Ellipsis;
            var img = b.Q<Image>();
            if (img != null)
            {
                img.style.width = img.style.height = 16;
                img.style.marginRight = 5;
            }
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
            string text = Loc.Tr((_interaction.RelocateFound ? "Нове поселення: " : "Переселення: ") + (v != null ? v.FullName : "") +
                          " — клацніть на землі. ПКМ або Esc — скасувати");
            // Fix pack (UI): as wide as its text (a fixed 660 px box cut a long name, the label wrapped out of the box)
            float tw = Mathf.Min(UiScale.VirtualWidth - 40f, Mathf.Max(360f, UiStyles.TopInfo.CalcSize(new GUIContent(text)).x + 30f));
            var r = new Rect(UiScale.VirtualWidth * 0.5f - tw * 0.5f, 60f, tw, 34f);
            GUI.Box(r, GUIContent.none, UiStyles.Panel);
            GUI.Label(new Rect(r.x + 12f, r.y + 4f, r.width - 24f, 26f), text, UiStyles.TopInfo);
        }
    }
}
