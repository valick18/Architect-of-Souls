using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 28: «Родинне дерево» — an interactive family tree with the chosen person in the centre. Generations are
    /// rows (great-grandparents, grandparents, parents with uncles and aunts, the person with brothers, sisters,
    /// partners and cousins, children with nephews, grandchildren, great-grandchildren...). Every card has a portrait,
    /// the name, the age, alive or dead (missing), and how the person is related. A click on a card puts that person in
    /// the centre. Depth of ancestors and descendants is chosen with buttons (only those rows are built), the tree is
    /// zoomed with − / + and moved with the scroll bars or the wheel. Below: the history of the families — every union
    /// of the person with its dates, how it ended and the children of each union. Data: GenealogyBook (saved).
    /// </summary>
    public sealed class FamilyTreePanel : MonoBehaviour
    {
        public static FamilyTreePanel Instance { get; private set; }
        const int MaxPerRow = 40;

        int _focus = -1, _up = 3, _down = 3;
        float _zoom = 1f;
        bool _open, _rebuild;
        VisualElement _win, _content;
        ScrollView _scroll;
        Label _title;
        readonly List<KeyValuePair<Image, VillagerData>> _live = new List<KeyValuePair<Image, VillagerData>>();
        float _photoTimer;

        public static void Open(int personId)
        {
            if (Instance == null) Instance = new GameObject("FamilyTreePanel").AddComponent<FamilyTreePanel>();
            Instance._focus = personId;
            Instance._open = true;
            Instance._rebuild = true;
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
            bool show = _open && !MainMenuPanel.IsBlocking;
            _win.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            float ph = UiToolkitRoot.PanelHeight(), pw = UiToolkitRoot.PanelWidth();
            _win.style.width = Mathf.Min(1100f, pw - 60f);
            _win.style.height = Mathf.Min(760f, ph - 90f);
            if (_rebuild) { _rebuild = false; Fill(); }
            _photoTimer -= Time.unscaledDeltaTime;
            if (_photoTimer <= 0f)
            {
                _photoTimer = 0.5f;
                foreach (var kv in _live)
                {
                    var photo = PortraitStudio.Get(kv.Value);
                    if (photo != null && kv.Key.image != photo) { kv.Key.scaleMode = ScaleMode.ScaleAndCrop; kv.Key.image = photo; }
                }
            }
        }

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("Родинне дерево", () => _open = false, 1000f);
            _win.style.left = 40;
            _win.style.top = 50;
            _title = _win.Q<Label>();
            var bar = UiToolkitRoot.Row();
            bar.style.flexWrap = Wrap.Wrap;
            bar.style.marginBottom = 6;
            bar.Add(Small("Масштаб"));
            bar.Add(Btn("−", () => { _zoom = Mathf.Max(0.6f, _zoom - 0.15f); _rebuild = true; }));
            bar.Add(Btn("+", () => { _zoom = Mathf.Min(1.6f, _zoom + 0.15f); _rebuild = true; }));
            bar.Add(Small("  Предки"));
            bar.Add(Btn("−", () => { _up = Mathf.Max(0, _up - 1); _rebuild = true; }));
            bar.Add(Btn("+", () => { _up = Mathf.Min(12, _up + 1); _rebuild = true; }));
            bar.Add(Small("  Нащадки"));
            bar.Add(Btn("−", () => { _down = Mathf.Max(0, _down - 1); _rebuild = true; }));
            bar.Add(Btn("+", () => { _down = Mathf.Min(12, _down + 1); _rebuild = true; }));
            bar.Add(Btn("Картка людини", OpenProfile));
            bar.Add(Btn("Показати на мапі", ShowOnMap));
            _win.Add(bar);
            _scroll = new ScrollView(ScrollViewMode.VerticalAndHorizontal);
            _scroll.style.flexGrow = 1;
            _scroll.style.flexShrink = 1;
            _content = new VisualElement();
            _content.style.flexDirection = FlexDirection.Column;
            _content.style.flexShrink = 0;
            _scroll.Add(_content);
            _win.Add(_scroll);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        static Label Small(string t) => UiToolkitRoot.Label(t, 13, UiToolkitRoot.TextDim);

        static Button Btn(string t, System.Action a)
        {
            var b = UiToolkitRoot.Button(t, null, a);
            b.style.height = 24;
            return b;
        }

        // ---------------------------------------------------------------- the tree

        void Fill()
        {
            _content.Clear();
            _live.Clear();
            var me = GenealogyBook.Get(_focus);
            if (me == null)
            {
                _content.Add(UiToolkitRoot.Label("Про цю людину в родоводі ще нічого не відомо.", 14, UiToolkitRoot.TextDim));
                return;
            }
            if (_title != null) _title.text = "Родинне дерево: " + me.FullName;
            var shown = new HashSet<int>();

            // ancestors: rows -up .. -2 (great-..., grandparents)
            for (int g = _up; g >= 2; g--)
            {
                var anc = GenealogyBook.Ancestors(_focus, g);
                if (anc.Count == 0) continue;
                Row(GenerationName(-g), anc, shown);
            }
            // parents with their brothers and sisters
            if (_up >= 1)
            {
                var parents = GenealogyBook.Parents(_focus);
                var row = new List<int>(parents);
                foreach (int p in parents) foreach (int u in GenealogyBook.Siblings(p)) if (!row.Contains(u)) row.Add(u);
                if (row.Count > 0) Row("Батьки, дядьки й тітки", row, shown);
                else _content.Add(UiToolkitRoot.Label("Батьки невідомі" + (me.CreatedByGod ? ": створен" + (me.Female ? "а" : "ий") + " богом" : ""), 13, UiToolkitRoot.TextDim));
            }
            // the person, the brothers and sisters, the partners, the cousins
            var mid = new List<int>();
            foreach (int s in GenealogyBook.Siblings(_focus)) mid.Add(s);
            mid.Add(_focus);
            foreach (var u in GenealogyBook.Unions(_focus)) if (!mid.Contains(u.PartnerId)) mid.Add(u.PartnerId);
            foreach (int p in GenealogyBook.Parents(_focus)) foreach (int aunt in GenealogyBook.Siblings(p)) foreach (int c in GenealogyBook.Children(aunt)) if (!mid.Contains(c)) mid.Add(c);
            Row("Покоління " + me.Generation + ": брати, сестри, пари, двоюрідні", mid, shown);
            // children with the nephews and nieces
            if (_down >= 1)
            {
                var row = new List<int>(GenealogyBook.Children(_focus));
                foreach (int s in GenealogyBook.Siblings(_focus)) foreach (int c in GenealogyBook.Children(s)) if (!row.Contains(c)) row.Add(c);
                if (row.Count > 0) Row("Діти й племінники", row, shown);
            }
            for (int g = 2; g <= _down; g++)
            {
                var desc = GenealogyBook.Descendants(_focus, g);
                if (desc.Count == 0) break;
                Row(GenerationName(g), desc, shown);
            }
            Families(me);
        }

        static string GenerationName(int g)
        {
            switch (g)
            {
                case -2: return "Дідусі й бабусі";
                case -3: return "Прадіди й прабабусі";
                case 2: return "Онуки";
                case 3: return "Правнуки";
            }
            if (g < 0) return "Предки (" + (-g) + "-е покоління вгору)";
            return "Нащадки (" + g + "-е покоління вниз)";
        }

        void Row(string label, List<int> ids, HashSet<int> shown)
        {
            var head = UiToolkitRoot.Label(label, Mathf.RoundToInt(14 * Mathf.Clamp(_zoom, 0.8f, 1.2f)), UiToolkitRoot.Accent, true);
            head.style.marginTop = 8;
            _content.Add(head);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexShrink = 0;
            row.style.paddingBottom = 4;
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new Color(1f, 1f, 1f, 0.08f);
            int n = 0;
            foreach (int id in ids)
            {
                if (n >= MaxPerRow) break;
                row.Add(Card(id));
                shown.Add(id);
                n++;
            }
            if (ids.Count > MaxPerRow) row.Add(UiToolkitRoot.Label("… ще " + (ids.Count - MaxPerRow), 13, UiToolkitRoot.TextDim));
            _content.Add(row);
        }

        VisualElement Card(int id)
        {
            var p = GenealogyBook.Get(id);
            var sm = GameRoot.Instance != null ? GameRoot.Instance.SettlementSystem : null;
            var live = sm != null ? sm.GetVillager(id) : null;
            if (live != null && !live.Alive) live = null;
            float w = 132f * _zoom, ph = 64f * _zoom;
            var card = new VisualElement();
            card.style.width = w;
            card.style.flexShrink = 0;
            card.style.marginRight = 6;
            card.style.paddingTop = card.style.paddingBottom = 4;
            card.style.paddingLeft = card.style.paddingRight = 4;
            card.style.alignItems = Align.Center;
            bool focus = id == _focus;
            card.style.backgroundColor = focus ? new Color(0.45f, 0.3f, 0.1f, 0.9f) : new Color(1f, 1f, 1f, 0.05f);
            card.style.borderTopLeftRadius = card.style.borderTopRightRadius = card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 6;
            card.style.borderTopWidth = card.style.borderBottomWidth = card.style.borderLeftWidth = card.style.borderRightWidth = focus ? 2 : 1;
            Color border = focus ? UiToolkitRoot.Accent : new Color(1f, 1f, 1f, 0.15f);
            card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor = border;

            var img = new Image { scaleMode = ScaleMode.ScaleToFit };
            img.style.width = ph; img.style.height = ph;
            img.pickingMode = PickingMode.Ignore;
            if (p != null && p.Look != null)
            {
                var sp = SpeciesRegistry.Get(p.SpeciesId);
                float age = live != null ? live.AgeYears : p.AgeAtDeath >= 0f ? p.AgeAtDeath : 30f;
                img.image = Icons.Portrait(p.Look, p.Female, (int)sp.StageOf(age), false);
            }
            if (live != null) _live.Add(new KeyValuePair<Image, VillagerData>(img, live));
            if (p != null && !p.Alive) img.tintColor = new Color(0.7f, 0.7f, 0.7f);
            card.Add(img);

            int fs = Mathf.RoundToInt(12 * Mathf.Clamp(_zoom, 0.8f, 1.3f));
            string name = p != null && !string.IsNullOrEmpty(p.FirstName) ? p.FullName : "Невідом" + (p != null && p.Female ? "а" : "ий");
            card.Add(CardLine(name, fs + 1, UiToolkitRoot.Text, true, w));
            if (p != null)
            {
                string age = live != null ? Mathf.FloorToInt(live.AgeYears) + " р." : p.AgeAtDeath >= 0f ? "прожив" + (p.Female ? "ла" : "") + " " + Mathf.FloorToInt(p.AgeAtDeath) + " р." : "";
                string status = live != null ? (p.Female ? "жива" : "живий") : p.Vanished ? (p.Female ? "зникла" : "зник") + (p.DiedDay >= 0 ? ", † день " + p.DiedDay : "") :
                                p.DiedDay >= 0 ? "† день " + p.DiedDay : "доля невідома";
                card.Add(CardLine(age + (age.Length > 0 ? " · " : "") + status, fs, live != null ? new Color(0.6f, 0.9f, 0.6f) : UiToolkitRoot.TextDim, false, w));
                string rel = focus ? "у центрі дерева" : GenealogyBook.RelationName(_focus, id);
                card.Add(CardLine(rel, fs, UiToolkitRoot.Accent, false, w));
                if (!string.IsNullOrEmpty(p.SettlementName)) card.Add(CardLine("«" + p.SettlementName + "»", fs - 1, UiToolkitRoot.TextDim, false, w));
            }
            int chosen = id;
            card.RegisterCallback<ClickEvent>(e => { if (chosen != _focus) { _focus = chosen; _rebuild = true; } });
            card.RegisterCallback<MouseEnterEvent>(e => { if (chosen != _focus) card.style.backgroundColor = new Color(1f, 1f, 1f, 0.12f); });
            card.RegisterCallback<MouseLeaveEvent>(e => { if (chosen != _focus) card.style.backgroundColor = new Color(1f, 1f, 1f, 0.05f); });
            return card;
        }

        static Label CardLine(string text, int size, Color color, bool bold, float w)
        {
            var l = UiToolkitRoot.Label(text, size, color, bold);
            l.style.width = w - 8f;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.pickingMode = PickingMode.Ignore;
            return l;
        }

        // ---------------------------------------------------------------- the history of the families

        void Families(PersonRecord me)
        {
            var head = UiToolkitRoot.Label("Історія сімей: " + me.FullName, 15, UiToolkitRoot.Accent, true);
            head.style.marginTop = 12;
            _content.Add(head);
            var unions = GenealogyBook.Unions(me.Id);
            var listed = new HashSet<int>();
            if (unions.Count == 0) _content.Add(Line((me.Female ? "Не мала" : "Не мав") + " пари."));
            int i = 0;
            foreach (var u in unions)
            {
                i++;
                var o = GenealogyBook.Get(u.PartnerId);
                string who = o != null ? o.FullName : "невідомо хто";
                string kind = u.Married ? "шлюб" : "кохання";
                string when = "з дня " + u.FromDay + (u.ToDay >= 0 ? " до дня " + u.ToDay + (string.IsNullOrEmpty(u.EndReason) ? "" : " (" + u.EndReason + ")") : " · триває");
                _content.Add(Line(i + ". " + kind + " з " + who + ", " + when));
                var kids = GenealogyBook.ChildrenWith(me.Id, u.PartnerId);
                foreach (int k in kids) listed.Add(k);
                _content.Add(Line("    Діти цього союзу: " + (kids.Count > 0 ? Names(kids) : "немає"), UiToolkitRoot.TextDim));
            }
            var other = new List<int>();
            foreach (int c in GenealogyBook.Children(me.Id)) if (!listed.Contains(c)) other.Add(c);
            if (other.Count > 0) _content.Add(Line("Інші діти (другий з батьків невідомий або поза союзом): " + Names(other), UiToolkitRoot.TextDim));
            _content.Add(Line("Усього дітей: " + GenealogyBook.Children(me.Id).Count + " · онуків: " + GenealogyBook.Descendants(me.Id, 2).Count +
                              " · правнуків: " + GenealogyBook.Descendants(me.Id, 3).Count, UiToolkitRoot.TextDim));
        }

        static string Names(List<int> ids)
        {
            var names = new List<string>();
            foreach (int id in ids)
            {
                var p = GenealogyBook.Get(id);
                names.Add(p != null ? p.FirstName + (p.Alive ? "" : " †") : "?");
            }
            return string.Join(", ", names);
        }

        static Label Line(string text, Color? color = null)
        {
            var l = UiToolkitRoot.Label(text, 13, color ?? UiToolkitRoot.Text);
            l.style.maxWidth = 1000f;
            return l;
        }

        // ---------------------------------------------------------------- the person outside the tree

        void OpenProfile()
        {
            var root = GameRoot.Instance;
            var sm = root != null ? root.SettlementSystem : null;
            var view = sm != null ? sm.GetView(_focus) : null;
            if (view != null && root.Interaction != null) { root.Interaction.Select(view); return; }
            // the dead: their grave, body or the list of the missing
            if (sm == null) return;
            foreach (var s in sm.Settlements)
            {
                if (s == null) continue;
                if (s.Graves != null) foreach (var g in s.Graves) if (g != null && g.VillagerId == _focus) { CemeteryPanel.Open(s.Id, -1); return; }
                if (s.Corpses != null) foreach (var c in s.Corpses) if (c != null && c.VillagerId == _focus) { CemeteryPanel.Open(s.Id, -1); return; }
                if (s.Missing != null) foreach (var m in s.Missing) if (m != null && m.VillagerId == _focus) { MissingPanel.Open(s.Id); return; }
            }
            Notifications.Post("Про цю людину лишився тільки запис у родоводі");
        }

        void ShowOnMap()
        {
            var root = GameRoot.Instance;
            var v = root != null && root.SettlementSystem != null ? root.SettlementSystem.GetVillager(_focus) : null;
            if (v == null || root.CameraRig == null) return;
            var view = root.SettlementSystem.GetView(v.Id);
            root.CameraRig.FocusOn(v.Position, root.CameraRig.SettlementAltitude * 0.45f, view != null ? view.transform : null);
        }
    }
}
