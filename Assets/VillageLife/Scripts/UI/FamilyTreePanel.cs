using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 28: «Родинне дерево». Stage 30 (task part 11): rebuilt as a real genealogical chart.
    /// - Generations stand in rows: ancestors above (each person's father and mother over them, joined by a union
    ///   line), the chosen person in the middle with brothers and sisters and every partner, descendants below.
    /// - Every union has its own colour: the partner line and the lines down to the children of that union, so the
    ///   children of different partners are never mixed into one family. Lines are drawn as right angles.
    /// - Cards: portrait, name, age, alive / dead / missing, years of birth and death, the relation, the village.
    /// - Mouse: drag to move the chart, wheel to zoom (around the pointer), click a card to select it (details on the
    ///   right: open the profile, put in the centre, show on the map), double click opens the profile; the tree opens
    ///   centred on the chosen person. «−/+» on a card folds / unfolds that branch; the depth up and down is limited
    ///   (buttons) and a very large family stops at 600 cards with a note.
    /// - Data: GenealogyBook (saved, unchanged). The chart only reads it; it never takes part in choosing partners.
    /// </summary>
    public sealed class FamilyTreePanel : MonoBehaviour
    {
        public static FamilyTreePanel Instance { get; private set; }
        const int MaxCards = 600;
        const float BaseCardW = 162f, BaseCardH = 206f, BaseGapX = 32f, BaseGapY = 98f, BaseUnitGap = 58f, Pad = 44f;   // Stage 89: richer readable cards
        static readonly Color[] UnionColors =
        {
            new Color(0.96f, 0.74f, 0.34f), new Color(0.36f, 0.84f, 0.90f), new Color(0.92f, 0.50f, 0.72f),
            new Color(0.68f, 0.62f, 0.98f), new Color(0.56f, 0.88f, 0.48f)
        };
        static readonly Color ParentLine = new Color(0.76f, 0.82f, 0.92f, 0.78f);
        static readonly Color MaleAccent89 = new Color(0.38f, 0.68f, 0.98f, 0.95f);
        static readonly Color FemaleAccent89 = new Color(0.92f, 0.52f, 0.70f, 0.95f);
        static readonly Color DeadAccent89 = new Color(0.52f, 0.54f, 0.60f, 0.85f);

        int _focus = -1, _selected = -1, _up = 3, _down = 3, _suppressFrame = -10;
        float _zoom = 1f;
        bool _open, _rebuild, _center, _pressing, _dragging, _truncated;
        Vector2 _pan, _pressPos, _pressPan;
        VisualElement _win, _view, _canvas;
        ScrollView _side;
        Label _title;
        readonly List<KeyValuePair<Image, VillagerData>> _live = new List<KeyValuePair<Image, VillagerData>>();
        readonly HashSet<int> _collapsed = new HashSet<int>();
        float _photoTimer;

        // layout (logical coordinates, before the chart is shifted to start at Pad)
        struct CardAt { public int Id; public float X, Y; public bool Foldable; }
        struct Seg { public float X0, Y0, X1, Y1; public Color Color; public float W; }
        readonly List<CardAt> _cards = new List<CardAt>();
        readonly Dictionary<int, Vector2> _pos = new Dictionary<int, Vector2>();
        readonly List<Seg> _segs = new List<Seg>();
        readonly Dictionary<long, float> _measure = new Dictionary<long, float>();
        // Stage 33: the chart is laid out once at full size and zoomed by scaling the canvas (no rebuild, no blinking)
        float CW => BaseCardW;
        float CH => BaseCardH;
        float GX => BaseGapX;
        float GY => BaseGapY;

        sealed class Unit { public int Partner = -1; public bool Married, Ended; public List<int> Kids = new List<int>(); }

        public static void Open(int personId)
        {
            if (Instance == null) Instance = new GameObject("FamilyTreePanel").AddComponent<FamilyTreePanel>();
            Instance.Refocus(personId);
            Instance._open = true;
        }

        void Refocus(int personId)
        {
            _focus = personId;
            _selected = personId;
            _collapsed.Clear();
            foreach (int s in GenealogyBook.Siblings(personId)) _collapsed.Add(s);   // brothers' and sisters' families start folded
            _rebuild = true;
            _center = true;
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
            _win.style.left = 236f;
            _win.style.width = Mathf.Min(1300f, pw - 252f);
            _win.style.height = Mathf.Min(820f, ph - 90f);
            if (_rebuild) { _rebuild = false; Fill(); }
            if (_center) TryCenter();
            _photoTimer -= Time.unscaledDeltaTime;
            if (_photoTimer <= 0f)
            {
                _photoTimer = 0.12f;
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
            _win = UiToolkitRoot.Window(Loc.T("Родинне дерево", "Family Tree"), () => _open = false, 1200f);
            _win.style.left = 236;
            _win.style.top = 50;
            _title = _win.Q<Label>();
            var bar = UiToolkitRoot.Row();
            bar.style.flexWrap = Wrap.Wrap;
            bar.style.marginBottom = 6;
            bar.Add(Small(Loc.T("Масштаб", "Zoom")));
            bar.Add(Btn("\u2212", () => ZoomAt(1f / 1.15f, ViewCenter())));
            bar.Add(Btn("+", () => ZoomAt(1.15f, ViewCenter())));
            bar.Add(Small(Loc.T("  Предки", "  Ancestors")));
            bar.Add(Btn("\u2212", () => { _up = Mathf.Max(0, _up - 1); _rebuild = true; }));
            bar.Add(Btn("+", () => { _up = Mathf.Min(12, _up + 1); _rebuild = true; }));
            bar.Add(Small(Loc.T("  Нащадки", "  Descendants")));
            bar.Add(Btn("\u2212", () => { _down = Mathf.Max(0, _down - 1); _rebuild = true; }));
            bar.Add(Btn("+", () => { _down = Mathf.Min(12, _down + 1); _rebuild = true; }));
            bar.Add(Btn(Loc.T("Розгорнути все", "Expand All"), () => { _collapsed.Clear(); _up = Mathf.Max(_up, 6); _down = Mathf.Max(_down, 6); _rebuild = true; }));
            bar.Add(Btn(Loc.T("До центру", "Center"), () => _center = true));
            _win.Add(bar);
            var body = UiToolkitRoot.Row();
            body.style.alignItems = Align.Stretch;
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            _view = new VisualElement();
            _view.style.flexGrow = 1;
            _view.style.flexShrink = 1;
            _view.style.overflow = Overflow.Hidden;
            _view.style.backgroundColor = new Color(0.04f, 0.06f, 0.11f, 0.82f);
            _view.style.borderTopWidth = _view.style.borderBottomWidth = _view.style.borderLeftWidth = _view.style.borderRightWidth = 1;
            _view.style.borderTopColor = _view.style.borderBottomColor = _view.style.borderLeftColor = _view.style.borderRightColor = new Color(0.85f, 0.70f, 0.36f, 0.32f);
            _view.style.borderTopLeftRadius = _view.style.borderTopRightRadius = _view.style.borderBottomLeftRadius = _view.style.borderBottomRightRadius = 8;
            _canvas = new VisualElement();
            _canvas.style.position = Position.Absolute;
            _canvas.pickingMode = PickingMode.Ignore;
            _view.Add(_canvas);
            _view.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            _view.RegisterCallback<PointerMoveEvent>(OnMove);
            _view.RegisterCallback<PointerUpEvent>(OnUp);
            _view.RegisterCallback<WheelEvent>(e => { ZoomAt(e.delta.y < 0f ? 1.12f : 1f / 1.12f, (Vector2)e.localMousePosition); e.StopPropagation(); });
            body.Add(_view);
            _side = UiToolkitRoot.Scroll(4000f);
            _side.style.width = 320;
            _side.style.flexShrink = 0;
            _side.style.marginLeft = 8;
            body.Add(_side);
            _win.Add(body);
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

        // ---------------------------------------------------------------- moving and zooming

        Vector2 ViewCenter() => _view != null ? new Vector2(_view.layout.width * 0.5f, _view.layout.height * 0.5f) : Vector2.zero;

        void OnDown(PointerDownEvent e)
        {
            if (e.button != 0) return;
            _pressing = true;
            _dragging = false;
            _pressPos = e.position;
            _pressPan = _pan;
        }

        void OnMove(PointerMoveEvent e)
        {
            if (!_pressing) return;
            Vector2 p = e.position;
            if (!_dragging && (p - _pressPos).magnitude > 5f) { _dragging = true; _view.CapturePointer(e.pointerId); }
            if (!_dragging) return;
            _pan = _pressPan + (p - _pressPos);
            ApplyPan();
        }

        void OnUp(PointerUpEvent e)
        {
            if (!_pressing) return;
            _pressing = false;
            if (_dragging) { _suppressFrame = Time.frameCount; if (_view.HasPointerCapture(e.pointerId)) _view.ReleasePointer(e.pointerId); }
            _dragging = false;
        }

        void ApplyPan()
        {
            if (_canvas == null) return;
            _canvas.style.left = _pan.x;
            _canvas.style.top = _pan.y;
            _canvas.style.transformOrigin = new TransformOrigin(new Length(0f), new Length(0f), 0f);
            _canvas.style.scale = new Scale(new Vector3(_zoom, _zoom, 1f));
        }

        /// <summary>Zoom keeping the point under the pointer in place (the chart is laid out again at the new size).</summary>
        void ZoomAt(float k, Vector2 at)
        {
            float z = Mathf.Clamp(_zoom * k, 0.2f, 2.2f);   // Stage 33: much further out (report «дозволь більше віддаляти»)
            if (Mathf.Abs(z - _zoom) < 1e-3f) return;
            float r = z / _zoom;
            _pan = at - (at - _pan) * r;
            _zoom = z;
            ApplyPan();   // Stage 33: only the scale changes; cards and photos stay (report «іконки моргають»)
        }

        void TryCenter()
        {
            if (_view == null || float.IsNaN(_view.layout.width) || _view.layout.width < 10f) return;
            if (!_pos.TryGetValue(_focus, out var p)) { _center = false; return; }
            _pan = ViewCenter() - new Vector2(p.x + CW * 0.5f, p.y + CH * 0.5f) * _zoom;
            ApplyPan();
            _center = false;
        }

        // ---------------------------------------------------------------- layout

        List<Unit> UnitsOf(int id)
        {
            var units = new List<Unit>();
            var listed = new HashSet<int>();
            foreach (var u in GenealogyBook.Unions(id))
            {
                if (u == null || u.PartnerId < 0) continue;
                bool dup = false;
                foreach (var o in units) if (o.Partner == u.PartnerId) { dup = true; break; }
                if (dup) continue;
                var unit = new Unit { Partner = u.PartnerId, Married = u.Married, Ended = u.ToDay >= 0 };
                foreach (int k in GenealogyBook.ChildrenWith(id, u.PartnerId)) if (listed.Add(k)) unit.Kids.Add(k);
                units.Add(unit);
            }
            var other = new Unit();
            foreach (int c in GenealogyBook.Children(id)) if (listed.Add(c)) other.Kids.Add(c);
            if (other.Kids.Count > 0) units.Add(other);
            return units;
        }

        static int PartnerCount(List<Unit> units)
        {
            int n = 0;
            foreach (var u in units) if (u.Partner >= 0) n++;
            return n;
        }

        bool Expands(int id, int depth) => depth < _down && !_collapsed.Contains(id);

        float KidsWidth(List<Unit> units, int depth)
        {
            float w = 0f;
            bool first = true;
            foreach (var u in units)
            {
                if (u.Kids.Count == 0) continue;
                if (!first) w += BaseUnitGap;
                first = false;
                for (int i = 0; i < u.Kids.Count; i++) w += MeasureDown(u.Kids[i], depth + 1) + (i > 0 ? GX : 0f);
            }
            return w;
        }

        float MeasureDown(int id, int depth)
        {
            long key = ((long)id << 5) | (long)Mathf.Clamp(depth, 0, 31);
            if (_measure.TryGetValue(key, out var cached)) return cached;
            _measure[key] = CW;   // guards against loops in damaged data
            var units = UnitsOf(id);
            int partners = PartnerCount(units);
            float row = CW * (1 + partners) + GX * partners;
            float w = row;
            if (Expands(id, depth)) w = Mathf.Max(row, KidsWidth(units, depth));
            _measure[key] = w;
            return w;
        }

        bool Place(int id, float x, float y, bool foldable)
        {
            if (_pos.ContainsKey(id)) return false;
            if (_cards.Count >= MaxCards) { _truncated = true; return false; }
            _pos[id] = new Vector2(x, y);
            _cards.Add(new CardAt { Id = id, X = x, Y = y, Foldable = foldable });
            return true;
        }

        void H(float x0, float x1, float y, Color c, float w = 2f) => _segs.Add(new Seg { X0 = Mathf.Min(x0, x1), X1 = Mathf.Max(x0, x1), Y0 = y, Y1 = y, Color = c, W = w });
        void V(float x, float y0, float y1, Color c, float w = 2f) => _segs.Add(new Seg { X0 = x, X1 = x, Y0 = Mathf.Min(y0, y1), Y1 = Mathf.Max(y0, y1), Color = c, W = w });

        /// <summary>A right-angled line from a family anchor down to the top of a child card.</summary>
        void Elbow(float ax, float ay, float cx, float cy, Color c, int lane = 1)
        {
            float mid = ay + (cy - ay) * (0.5f + ((lane % 4) - 1.5f) * 0.12f);   // Stage 33: families of one row do not share one line
            V(ax, ay, mid, c);
            H(ax, cx, mid, c);
            V(cx, mid, cy, c);
        }

        void PlaceDown(int id, int depth, float left, float y)
        {
            float total = MeasureDown(id, depth);
            var units = UnitsOf(id);
            int partners = PartnerCount(units);
            float row = CW * (1 + partners) + GX * partners;
            float x = left + (total - row) * 0.5f;
            bool hasKids = GenealogyBook.Children(id).Count > 0;
            Place(id, x, y, hasKids);
            Vector2 me = _pos.TryGetValue(id, out var mp) ? mp : new Vector2(x, y);
            var anchors = new List<Vector2>();
            var colors = new List<Color>();
            float px = x + CW + GX;
            int k = 0;
            foreach (var u in units)
            {
                Color col = UnionColors[k % UnionColors.Length];
                if (u.Partner >= 0)
                {
                    Place(u.Partner, px, y, false);
                    Vector2 pp = _pos.TryGetValue(u.Partner, out var q) ? q : new Vector2(px, y);
                    float ly = y + CH * (0.3f + 0.12f * k);
                    Color line = u.Ended ? Color.Lerp(col, Color.gray, 0.55f) : col;
                    H(me.x + CW, pp.x, ly, line, u.Married ? 3f : 2f);
                    anchors.Add(new Vector2((me.x + CW + pp.x) * 0.5f, ly));
                    px += CW + GX;
                    k++;
                }
                else anchors.Add(new Vector2(me.x + CW * 0.5f, me.y + CH));
                colors.Add(u.Partner >= 0 ? col : ParentLine);
            }
            if (!Expands(id, depth)) return;
            float kx = left + (total - KidsWidth(units, depth)) * 0.5f;
            float cy = y + CH + GY;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u.Kids.Count == 0) continue;
                foreach (int kid in u.Kids)
                {
                    float kw = MeasureDown(kid, depth + 1);
                    PlaceDown(kid, depth + 1, kx, cy);
                    if (_pos.TryGetValue(kid, out var kp))
                    {
                        _linked32.Add(kid);   // Stage 32
                        var a = anchors[i];
                        if (u.Partner >= 0) V(a.x, a.y, y + CH, colors[i]);   // down from the union line
                        Elbow(a.x, u.Partner >= 0 ? y + CH : a.y, kp.x + CW * 0.5f, kp.y, colors[i], i + (id & 3));
                    }
                    kx += kw + GX;
                }
                kx += BaseUnitGap - GX;
            }
        }

        float MeasureUp(int id, int level)
        {
            var parents = GenealogyBook.Parents(id);
            if (level > _up || parents.Count == 0) return CW;
            float w = 0f;
            for (int i = 0; i < parents.Count; i++) w += MeasureUp(parents[i], level + 1) + (i > 0 ? GX : 0f);
            return Mathf.Max(CW, w);
        }

        /// <summary>Places the parents (level 1), grandparents (2) ... of a person centred above it; returns the anchor of
        /// the parents' union (the point the lines to their children start from), or NaN when no parent is shown.</summary>
        Vector2 PlaceUp(int child, float childCenterX, float childTopY, int level)
        {
            var parents = GenealogyBook.Parents(child);
            if (level > _up || parents.Count == 0) return new Vector2(float.NaN, float.NaN);
            var widths = new float[parents.Count];
            float total = 0f;
            for (int i = 0; i < parents.Count; i++) { widths[i] = MeasureUp(parents[i], level + 1); total += widths[i] + (i > 0 ? GX : 0f); }
            float x = childCenterX - total * 0.5f, y = childTopY - GY - CH;
            var placed = new List<Vector2>();
            for (int i = 0; i < parents.Count; i++)
            {
                float cardX = x + (widths[i] - CW) * 0.5f;
                Place(parents[i], cardX, y, false);
                if (_pos.TryGetValue(parents[i], out var p))
                {
                    placed.Add(p);
                    Vector2 up = PlaceUp(parents[i], p.x + CW * 0.5f, p.y, level + 1);
                    if (!float.IsNaN(up.x)) { Elbow(up.x, up.y, p.x + CW * 0.5f, p.y, ParentLine); _linked32.Add(parents[i]); }
                }
                x += widths[i] + GX;
            }
            if (placed.Count == 0) return new Vector2(float.NaN, float.NaN);
            if (placed.Count == 1) return new Vector2(placed[0].x + CW * 0.5f, placed[0].y + CH);
            float ly = placed[0].y + CH * 0.3f;
            bool married = false;
            foreach (var u in GenealogyBook.Unions(parents[0])) if (u != null && u.PartnerId == parents[1]) married = u.Married;
            float a = Mathf.Min(placed[0].x, placed[1].x) + CW, b = Mathf.Max(placed[0].x, placed[1].x);
            H(a, b, ly, UnionColors[0], married ? 3f : 2f);
            V((a + b) * 0.5f, ly, placed[0].y + CH, ParentLine);
            return new Vector2((a + b) * 0.5f, placed[0].y + CH);
        }

        void Fill()
        {
            _canvas.Clear();
            _live.Clear();
            _cards.Clear();
            _pos.Clear();
            _segs.Clear();
            _measure.Clear();
            _linked32.Clear();
            _cardEls33.Clear();
            _truncated = false;
            var me = GenealogyBook.Get(_focus);
            if (me == null)
            {
                _canvas.Add(UiToolkitRoot.Label("\u041f\u0440\u043e \u0446\u044e \u043b\u044e\u0434\u0438\u043d\u0443 \u0432 \u0440\u043e\u0434\u043e\u0432\u043e\u0434\u0456 \u0449\u0435 \u043d\u0456\u0447\u043e\u0433\u043e \u043d\u0435 \u0432\u0456\u0434\u043e\u043c\u043e.", 14, UiToolkitRoot.TextDim));
                FillSide();
                return;
            }
            var sm33 = GameRoot.Instance != null ? GameRoot.Instance.SettlementSystem : null;
            var live33 = sm33 != null ? sm33.GetVillager(_focus) : null;
            if (live33 != null && live33.Alive) { me.FirstName = live33.FirstName ?? me.FirstName; me.FamilyName = live33.FamilyName ?? ""; }
            if (_title != null) _title.text = "\u0420\u043e\u0434\u0438\u043d\u043d\u0435 \u0434\u0435\u0440\u0435\u0432\u043e: " + me.FullName;
            // the middle row: brothers and sisters (each with its own, folded, family), then the person with every partner
            var sibs = GenealogyBook.Siblings(_focus);
            sibs.Sort((a, b) => Born(a).CompareTo(Born(b)));
            float x = 0f;
            foreach (int s in sibs) { float w = MeasureDown(s, 0); PlaceDown(s, 0, x, 0f); x += w + GX * 2f; }
            PlaceDown(_focus, 0, x, 0f);
            if (_pos.TryGetValue(_focus, out var fp))
            {
                Vector2 anchor = PlaceUp(_focus, fp.x + CW * 0.5f, fp.y, 1);
                if (!float.IsNaN(anchor.x))
                {
                    _linked32.Add(_focus);
                    foreach (int s in sibs) _linked32.Add(s);
                    Elbow(anchor.x, anchor.y, fp.x + CW * 0.5f, fp.y, ParentLine);
                    foreach (int s in sibs) if (_pos.TryGetValue(s, out var sp)) Elbow(anchor.x, anchor.y, sp.x + CW * 0.5f, sp.y, ParentLine);
                }
            }
            PartnerParents34();
            LinkMissingParents32();
            Materialize();
            FillSide();
        }

        // Stage 32 (report: «Євген … перестав відображатись як син після того як став у шлюбі з Ганною»): every person has
        // ONE card. A husband who is also a child of people already shown (here the grandparents of his wife) got his card
        // in the row of his wife as her partner, and the line from his own parents was never drawn: he looked like a
        // stranger to them. Now, after the layout, every card whose father or mother is on the tree but which has no
        // line from them gets one (in a lighter colour, so the second role reads as a second line), and the card names
        // every relation («чоловік · дядько», GenealogyBook.RelationName).
        readonly HashSet<int> _linked32 = new HashSet<int>();
        static readonly Color ExtraLine32 = new Color(0.55f, 0.85f, 0.9f, 0.9f);

        void LinkMissingParents32()
        {
            var cards = new List<CardAt>(_cards);
            int lane = 0;
            foreach (var c in cards)
            {
                if (_linked32.Contains(c.Id)) continue;
                var parents = GenealogyBook.Parents(c.Id);
                Vector2 a = Vector2.zero;
                int n = 0;
                float top = float.MaxValue, bottom = float.MinValue;
                foreach (int p in parents)
                    if (_pos.TryGetValue(p, out var pp)) { a += new Vector2(pp.x + CW * 0.5f, pp.y + CH); n++; top = Mathf.Min(top, pp.y); bottom = Mathf.Max(bottom, pp.y + CH); }
                if (n == 0) continue;   // no parent on the tree
                a /= n;
                if (top < c.Y) Elbow(a.x, a.y, c.X + CW * 0.5f, c.Y, ExtraLine32, lane++);
                else
                {
                    // Stage 33 (reports «зникли зв'язки попередніх поколінь», «не вистачає зв'язку»): the parent's card stands
                    // in the same row or lower (one card per person, placed by another role): the line runs below both cards
                    float y = Mathf.Max(bottom, c.Y + CH) + 14f + (lane++ % 5) * 7f;
                    float cx = c.X + CW * 0.5f + 12f;
                    V(a.x, a.y, y, ExtraLine32);
                    H(a.x, cx, y, ExtraLine32);
                    V(cx, c.Y + CH, y, ExtraLine32);
                }
                _linked32.Add(c.Id);
            }
        }

        /// <summary>Stage 34 (report «дерево не показує батьків чоловіка чи дружини»): above every partner of the person in the
        /// centre stand the partner's own father and mother (a free place in that row), joined to the partner by a line.</summary>
        void PartnerParents34()
        {
            int lane = 0;
            foreach (var u in GenealogyBook.Unions(_focus))
            {
                if (u == null || u.PartnerId < 0 || !_pos.TryGetValue(u.PartnerId, out var pp)) continue;
                var parents = GenealogyBook.Parents(u.PartnerId);
                if (parents.Count == 0) continue;
                float y = pp.y - GY - CH;
                float x = pp.x + CW * 0.5f - (parents.Count * CW + (parents.Count - 1) * GX) * 0.5f;
                var placed = new List<Vector2>();
                foreach (int q in parents)
                {
                    if (!_pos.ContainsKey(q)) { x = FreeX34(x, y); Place(q, x, y, false); }
                    if (_pos.TryGetValue(q, out var qp)) placed.Add(qp);
                    x += CW + GX;
                }
                if (placed.Count == 0) continue;
                Vector2 a = Vector2.zero;
                foreach (var q in placed) a += new Vector2(q.x + CW * 0.5f, q.y + CH);
                a /= placed.Count;
                if (placed.Count == 2 && Mathf.Abs(placed[0].y - placed[1].y) < 1f)
                {
                    float l = Mathf.Min(placed[0].x, placed[1].x) + CW, r = Mathf.Max(placed[0].x, placed[1].x);
                    if (r > l) H(l, r, placed[0].y + CH * 0.3f, UnionColors[1], 2f);
                }
                if (a.y < pp.y) { Elbow(a.x, a.y, pp.x + CW * 0.5f, pp.y, ExtraLine32, lane++); _linked32.Add(u.PartnerId); }
            }
        }

        /// <summary>The first x from 'x' on where a card fits in the row at y without covering another card.</summary>
        float FreeX34(float x, float y)
        {
            for (int guard = 0; guard < 400; guard++)
            {
                bool hit = false;
                foreach (var c in _cards)
                    if (Mathf.Abs(c.Y - y) < CH * 0.5f && x < c.X + CW + GX && x + CW + GX > c.X) { x = c.X + CW + GX; hit = true; break; }
                if (!hit) return x;
            }
            return x;
        }

        // Stage 33: cards by person, restyled on a click without a rebuild
        readonly Dictionary<int, VisualElement> _cardEls33 = new Dictionary<int, VisualElement>();

        void RestyleCards33()
        {
            foreach (var kv in _cardEls33) if (kv.Value != null) StyleCard33(kv.Value, kv.Key);
        }

        void StyleCard33(VisualElement card, int id)
        {
            bool focus = id == _focus, sel = id == _selected;
            card.style.backgroundColor = focus ? new Color(0.45f, 0.3f, 0.1f, 0.95f) : sel ? new Color(0.25f, 0.3f, 0.4f, 0.95f) : new Color(0.12f, 0.13f, 0.17f, 0.95f);
            float bw = focus || sel ? 2f : 1f;
            card.style.borderTopWidth = bw; card.style.borderBottomWidth = bw; card.style.borderLeftWidth = bw; card.style.borderRightWidth = bw;
            Color border = focus ? UiToolkitRoot.Accent : sel ? new Color(0.6f, 0.75f, 1f) : new Color(1f, 1f, 1f, 0.15f);
            card.style.borderTopColor = border; card.style.borderBottomColor = border; card.style.borderLeftColor = border; card.style.borderRightColor = border;
        }

        /// <summary>Stage 33 (report «повністю писати хто кому ким приходиться»): «син: Петро і Марія».</summary>
        static string ParentsLine33(int id)
        {
            var p = GenealogyBook.Get(id);
            if (p == null) return null;
            var m = GenealogyBook.Get(p.MotherId);
            var f = GenealogyBook.Get(p.FatherId);
            string mn = m != null ? m.FirstName : null, fn = f != null ? f.FirstName : null;
            string kid = p.Female ? Loc.T("донька", "daughter of") : Loc.T("син", "son of");
            string andWord = Loc.T(" і ", " & ");
            if (!string.IsNullOrEmpty(fn) && !string.IsNullOrEmpty(mn)) return kid + ": " + fn + andWord + mn;
            if (!string.IsNullOrEmpty(fn)) return kid + ": " + fn;
            if (!string.IsNullOrEmpty(mn)) return kid + ": " + mn;
            return null;
        }

        static int Born(int id) { var p = GenealogyBook.Get(id); return p != null ? p.BornDay - Mathf.RoundToInt(p.BornAge * SimulationTime.DaysPerYear) : 0; }

        void Materialize()
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var c in _cards) { minX = Mathf.Min(minX, c.X); minY = Mathf.Min(minY, c.Y); maxX = Mathf.Max(maxX, c.X + CW); maxY = Mathf.Max(maxY, c.Y + CH); }
            if (_cards.Count == 0) { minX = minY = 0f; maxX = maxY = 10f; }
            float ox = Pad - minX, oy = Pad - minY;
            _canvas.style.width = maxX - minX + Pad * 2f;
            _canvas.style.height = maxY - minY + Pad * 2f;
            foreach (var s in _segs)
            {
                float sw = Mathf.Max(2.5f, s.W * 1.25f);
                var line = new VisualElement();
                line.pickingMode = PickingMode.Ignore;
                line.style.position = Position.Absolute;
                line.style.left = s.X0 + ox - (s.X0 == s.X1 ? sw * 0.5f : 0f);
                line.style.top = s.Y0 + oy - (s.Y0 == s.Y1 ? sw * 0.5f : 0f);
                line.style.width = Mathf.Max(sw, s.X1 - s.X0);
                line.style.height = Mathf.Max(sw, s.Y1 - s.Y0);
                line.style.backgroundColor = s.Color;
                line.style.borderTopLeftRadius = line.style.borderTopRightRadius = line.style.borderBottomLeftRadius = line.style.borderBottomRightRadius = 2;
                _canvas.Add(line);
            }
            foreach (var c in _cards)
            {
                var card = Card(c.Id, c.Foldable);
                _cardEls33[c.Id] = card;
                card.style.position = Position.Absolute;
                card.style.left = c.X + ox;
                card.style.top = c.Y + oy;
                _canvas.Add(card);
            }
            // keep the stored positions in canvas space (centring, zoom around the pointer)
            var keys = new List<int>(_pos.Keys);
            foreach (int id in keys) _pos[id] = _pos[id] + new Vector2(ox, oy);
            if (_truncated)
            {
                var note = UiToolkitRoot.Label(Loc.T(
                    "Родина дуже велика: показано " + MaxCards + " карток. Зменшіть глибину або згорніть гілки.",
                    "Very large family: showing " + MaxCards + " cards. Reduce depth or collapse branches."), 13, UiToolkitRoot.Warn);
                note.style.position = Position.Absolute;
                note.style.left = 8; note.style.top = 8;
                _canvas.Add(note);
            }
            ApplyPan();
        }

        static int YearOf(float day) => Mathf.FloorToInt(day / SimulationTime.DaysPerYear) + 1;

        VisualElement Card(int id, bool foldable)
        {
            var p = GenealogyBook.Get(id);
            var sm = GameRoot.Instance != null ? GameRoot.Instance.SettlementSystem : null;
            var live = sm != null ? sm.GetVillager(id) : null;
            if (live != null && !live.Alive) live = null;
            if (live != null && p != null) { p.FirstName = live.FirstName ?? p.FirstName; p.FamilyName = live.FamilyName ?? ""; }   // Stage 33: the name of today (a wife's married name)
            float w = CW, ph = 68f;
            var card = new VisualElement();
            card.style.width = w;
            card.style.height = CH;
            card.style.overflow = Overflow.Hidden;
            card.style.paddingTop = 8;
            card.style.paddingBottom = 4;
            card.style.paddingLeft = card.style.paddingRight = 5;
            card.style.alignItems = Align.Center;
            bool focus = id == _focus, sel = id == _selected;
            Color bg = focus ? new Color(0.28f, 0.20f, 0.08f, 0.97f) : sel ? new Color(0.14f, 0.22f, 0.34f, 0.97f) : new Color(0.08f, 0.11f, 0.17f, 0.96f);
            card.style.backgroundColor = bg;
            card.style.borderTopLeftRadius = card.style.borderTopRightRadius = card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 9;
            card.style.borderTopWidth = card.style.borderBottomWidth = card.style.borderLeftWidth = card.style.borderRightWidth = focus || sel ? 2 : 1;
            Color border = focus ? UiToolkitRoot.Accent : sel ? new Color(0.45f, 0.78f, 1f) : new Color(0.75f, 0.80f, 0.92f, 0.22f);
            card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor = border;

            // Top gender/status color ribbon
            var ribbon = new VisualElement();
            ribbon.pickingMode = PickingMode.Ignore;
            ribbon.style.position = Position.Absolute;
            ribbon.style.left = 0; ribbon.style.right = 0; ribbon.style.top = 0;
            ribbon.style.height = 4;
            ribbon.style.backgroundColor = p == null ? DeadAccent89 : (!p.Alive ? DeadAccent89 : (p.Female ? FemaleAccent89 : MaleAccent89));
            card.Add(ribbon);

            var imgFrame = new VisualElement();
            imgFrame.pickingMode = PickingMode.Ignore;
            imgFrame.style.width = ph + 4; imgFrame.style.height = ph + 4;
            imgFrame.style.borderTopLeftRadius = imgFrame.style.borderTopRightRadius = imgFrame.style.borderBottomLeftRadius = imgFrame.style.borderBottomRightRadius = 8;
            imgFrame.style.overflow = Overflow.Hidden;
            imgFrame.style.alignItems = Align.Center;
            imgFrame.style.justifyContent = Justify.Center;
            imgFrame.style.marginBottom = 3;
            imgFrame.style.borderTopWidth = imgFrame.style.borderBottomWidth = imgFrame.style.borderLeftWidth = imgFrame.style.borderRightWidth = 1;
            Color frameCol = focus ? UiToolkitRoot.Accent : (p != null && p.Alive ? (p.Female ? FemaleAccent89 : MaleAccent89) : DeadAccent89);
            imgFrame.style.borderTopColor = imgFrame.style.borderBottomColor = imgFrame.style.borderLeftColor = imgFrame.style.borderRightColor = frameCol;
            imgFrame.style.backgroundColor = new Color(0.05f, 0.07f, 0.12f, 1f);

            var img = new Image { scaleMode = ScaleMode.ScaleToFit };
            img.style.width = ph; img.style.height = ph;
            img.pickingMode = PickingMode.Ignore;
            // Stage 65: Real 3D PortraitStudio photos for BOTH living AND departed relatives (never stuck as 2D icons!)
            VillagerData photoTarget = live;
            if (photoTarget == null && p != null && p.Look != null)
            {
                photoTarget = new VillagerData
                {
                    Id = -(200000 + Mathf.Abs(p.Id)),
                    FirstName = p.FirstName,
                    FamilyName = p.FamilyName,
                    Gender = p.Female ? Gender.Female : Gender.Male,
                    AgeYears = p.AgeAtDeath > 0.01f ? p.AgeAtDeath : 28f,
                    SpeciesId = string.IsNullOrEmpty(p.SpeciesId) ? "human" : p.SpeciesId,
                    Appearance = p.Look
                };
            }
            if (p != null && p.Look != null)
            {
                var sp = SpeciesRegistry.Get(p.SpeciesId);
                float age = live != null ? live.AgeYears : p.AgeAtDeath >= 0f ? p.AgeAtDeath : 30f;
                img.image = Icons.Portrait(p.Look, p.Female, (int)sp.StageOf(age), false);
            }
            if (photoTarget != null)
            {
                var photo33 = PortraitStudio.Get(photoTarget);
                if (photo33 != null) { img.scaleMode = ScaleMode.ScaleAndCrop; img.image = photo33; }
                _live.Add(new KeyValuePair<Image, VillagerData>(img, photoTarget));
            }
            if (p != null && !p.Alive) img.tintColor = new Color(0.75f, 0.75f, 0.78f);
            imgFrame.Add(img);
            card.Add(imgFrame);

            int fs = 12;
            string name = p != null && !string.IsNullOrEmpty(p.FirstName) ? p.FullName : Loc.T("Невідом" + (p != null && p.Female ? "а" : "ий"), "Unknown");
            card.Add(CardLine(name, fs + 1, UiToolkitRoot.Text, true, w));
            if (p != null)
            {
                string yrSuffix = Loc.T(" р.", " y.o.");
                string age = live != null ? Mathf.FloorToInt(live.AgeYears) + yrSuffix : p.AgeAtDeath >= 0f ? Mathf.FloorToInt(p.AgeAtDeath) + yrSuffix : "";
                string status = live != null ? Loc.T(p.Female ? "жива" : "живий", "alive") :
                                p.Vanished ? Loc.T(p.Female ? "зникла" : "зник", "missing") :
                                p.DiedDay >= 0 ? Loc.T(p.Female ? "померла" : "помер", "deceased") :
                                Loc.T("доля невідома", "fate unknown");
                card.Add(CardLine(age + (age.Length > 0 ? " \u00b7 " : "") + status, fs, live != null ? new Color(0.6f, 0.9f, 0.6f) : UiToolkitRoot.TextDim, false, w));
                float born = p.BornDay - p.BornAge * SimulationTime.DaysPerYear;
                string years = Loc.T("рік ", "Year ") + YearOf(born) + (p.DiedDay >= 0 ? " \u2013 " + YearOf(p.DiedDay) : "");
                card.Add(CardLine(years, fs - 1, UiToolkitRoot.TextDim, false, w));
                string rel = focus ? Loc.T("у центрі дерева", "tree focus") : GenealogyBook.RelationName(_focus, id);
                card.Add(CardLine(rel, fs, UiToolkitRoot.Accent, false, w));
                string par33 = ParentsLine33(id);   // Stage 33: whose child this is
                if (par33 != null) card.Add(CardLine(par33, fs - 2, UiToolkitRoot.TextDim, false, w));
            }
            if (foldable)
            {
                bool folded = _collapsed.Contains(id);
                var fold = UiToolkitRoot.Button(folded ? "+" : "\u2212", null, () => { if (!_collapsed.Remove(id)) _collapsed.Add(id); _rebuild = true; });
                fold.style.position = Position.Absolute;
                fold.style.right = 2; fold.style.top = 2;
                fold.style.width = 22; fold.style.height = 20;
                fold.style.paddingLeft = fold.style.paddingRight = 0;
                card.Add(fold);
            }
            int chosen = id;
            card.RegisterCallback<MouseEnterEvent>(_ =>
            {
                if (chosen != _focus && chosen != _selected)
                    card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor = new Color(0.95f, 0.80f, 0.45f, 0.85f);
            });
            card.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                if (chosen != _focus && chosen != _selected)
                    card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor = new Color(0.75f, 0.80f, 0.92f, 0.22f);
            });
            card.RegisterCallback<ClickEvent>(e =>
            {
                if (Time.frameCount - _suppressFrame <= 1) return;   // the end of a drag is not a click
                // Stage 89: Double-click refocuses the tree on this villager to immediately see ALL their relatives!
                if (e.clickCount >= 2) { Refocus(chosen); return; }
                if (_selected == chosen) return;
                _selected = chosen;
                RestyleCards33();
                FillSide();
            });
            return card;
        }

        static Label CardLine(string text, int size, Color color, bool bold, float w)
        {
            var l = UiToolkitRoot.Label(text, size, color, bold);
            l.style.width = w - 8f;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.whiteSpace = WhiteSpace.Normal;   // Stage 33: long names and relations wrap instead of being cut
            l.style.overflow = Overflow.Hidden;
            l.pickingMode = PickingMode.Ignore;
            return l;
        }

        // ---------------------------------------------------------------- the side panel

        void FillSide()
        {
            _side.Clear();
            var p = GenealogyBook.Get(_selected) ?? GenealogyBook.Get(_focus);
            if (p != null)
            {
                int id = p.Id;
                _side.Add(UiToolkitRoot.Label(p.FullName, 17, UiToolkitRoot.Accent, true));
                _side.Add(Line(id == _focus ? Loc.T("★ У центрі дерева", "★ Tree focus") : GenealogyBook.RelationName(_focus, id), UiToolkitRoot.TextDim));
                if (!string.IsNullOrEmpty(p.SettlementName)) _side.Add(Line("\u00ab" + p.SettlementName + "\u00bb", UiToolkitRoot.TextDim));
                if (!p.Alive && !string.IsNullOrEmpty(p.DeathCause)) _side.Add(Line(Loc.T("Причина смерті: ", "Cause of death: ") + Loc.Tr(p.DeathCause), UiToolkitRoot.Warn));

                var acts = UiToolkitRoot.Row();
                acts.style.flexWrap = Wrap.Wrap;
                acts.style.marginTop = 6;
                acts.style.marginBottom = 6;
                if (id != _focus)
                {
                    var btnCenter = Btn(Loc.T("Показати рідню", "Show Relatives"), () => Refocus(id));
                    UiToolkitRoot.SetOn(btnCenter, true);
                    acts.Add(btnCenter);
                }
                acts.Add(Btn(Loc.T("Профіль", "Profile"), () => { _open = false; OpenProfile(id); }));
                acts.Add(Btn(Loc.T("На мапі", "On Map"), () => { _open = false; ShowOnMap(id); }));
                _side.Add(acts);

                // Stage 89: Interactive clickable Relatives Explorer for the SELECTED villager!
                AddRelativesGroup89(Loc.T("Батьки", "Parents"), new List<int> { p.MotherId, p.FatherId });
                var partners = new List<int>();
                foreach (var u in GenealogyBook.Unions(id))
                    if (u != null && u.PartnerId >= 0 && !partners.Contains(u.PartnerId)) partners.Add(u.PartnerId);
                AddRelativesGroup89(Loc.T("Пара / Партнери", "Partners"), partners);
                AddRelativesGroup89(Loc.T("Брати й сестри", "Siblings"), GenealogyBook.Siblings(id));
                AddRelativesGroup89(Loc.T("Діти", "Children"), GenealogyBook.Children(id));
            }

            var legend = UiToolkitRoot.Label(Loc.T(
                "Клік по картці — список родичів праворуч. Подвійний клік — показати дерево цієї людини. Колесо — масштаб, перетягування — рух.",
                "Click a card to inspect relatives on the right. Double-click to center the tree on that person. Wheel = zoom, drag = pan."), 12, UiToolkitRoot.TextDim);
            legend.style.marginTop = 10;
            _side.Add(legend);
            // Show family history of the SELECTED person (not stuck on _focus!)
            if (p != null) Families(p);
        }

        void AddRelativesGroup89(string title, List<int> ids)
        {
            var valid = new List<PersonRecord>();
            if (ids != null)
            {
                for (int i = 0; i < ids.Count; i++)
                {
                    if (ids[i] < 0) continue;
                    var pr = GenealogyBook.Get(ids[i]);
                    if (pr != null) valid.Add(pr);
                }
            }
            var h = UiToolkitRoot.Label(title + " (" + valid.Count + ")", 13, UiToolkitRoot.Accent, true);
            h.style.marginTop = 6;
            _side.Add(h);
            if (valid.Count == 0)
            {
                _side.Add(Line(Loc.T("Немає записів", "None"), UiToolkitRoot.TextDim));
                return;
            }
            var wrap = UiToolkitRoot.Row();
            wrap.style.flexWrap = Wrap.Wrap;
            for (int i = 0; i < valid.Count; i++)
            {
                var rel = valid[i];
                int rid = rel.Id;
                string label = (rel.Female ? "♀ " : "♂ ") + rel.FirstName + (rel.Alive ? "" : " †");
                var b = Btn(label, () => Refocus(rid));
                b.style.marginTop = 2;
                b.style.marginBottom = 2;
                b.style.marginRight = 4;
                wrap.Add(b);
            }
            _side.Add(wrap);
        }

        // ---------------------------------------------------------------- the history of the families

        void Families(PersonRecord me)
        {
            var head = UiToolkitRoot.Label(Loc.T("Історія сімей: ", "Family history: ") + me.FullName, 15, UiToolkitRoot.Accent, true);
            head.style.marginTop = 12;
            _side.Add(head);
            var unions = GenealogyBook.Unions(me.Id);
            var listed = new HashSet<int>();
            if (unions.Count == 0) _side.Add(Line(Loc.T((me.Female ? "Не мала" : "Не мав") + " пари.", "No partners.")));
            int i = 0;
            foreach (var u in unions)
            {
                i++;
                var o = GenealogyBook.Get(u.PartnerId);
                string who = o != null ? o.FullName : Loc.T("невідомо хто", "unknown");
                string kind = u.Married ? Loc.T("шлюб", "marriage") : Loc.T("кохання", "romance");
                string endR = string.IsNullOrEmpty(u.EndReason) ? "" :
                    u.EndReason == "смерть" ? Loc.T("смерть", "death") :
                    u.EndReason == "розлучення" ? Loc.T("розлучення", "divorce") :
                    u.EndReason == "розлука" ? Loc.T("розлука", "separation") : Loc.Tr(u.EndReason);
                string when = Loc.T("з дня ", "from day ") + u.FromDay + (u.ToDay >= 0 ? Loc.T(" до дня ", " to day ") + u.ToDay + (string.IsNullOrEmpty(endR) ? "" : " (" + endR + ")") : Loc.T(" · триває", " · ongoing"));
                _side.Add(Line(i + ". " + kind + Loc.T(" з ", " with ") + who + ", " + when));
                var kids = GenealogyBook.ChildrenWith(me.Id, u.PartnerId);
                foreach (int k in kids) listed.Add(k);
                _side.Add(Line(Loc.T("    Діти цього союзу: ", "    Children of this union: ") + (kids.Count > 0 ? Names(kids) : Loc.T("немає", "none")), UiToolkitRoot.TextDim));
            }
            var other = new List<int>();
            foreach (int c in GenealogyBook.Children(me.Id)) if (!listed.Contains(c)) other.Add(c);
            if (other.Count > 0) _side.Add(Line(Loc.T("Інші діти (другий з батьків невідомий або поза союзом): ", "Other children (other parent unknown or outside union): ") + Names(other), UiToolkitRoot.TextDim));
            _side.Add(Line(Loc.T("Усього дітей: ", "Total children: ") + GenealogyBook.Children(me.Id).Count +
                              Loc.T(" · онуків: ", " · grandchildren: ") + GenealogyBook.Descendants(me.Id, 2).Count +
                              Loc.T(" · правнуків: ", " · great-grandchildren: ") + GenealogyBook.Descendants(me.Id, 3).Count, UiToolkitRoot.TextDim));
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

        void OpenProfile() => OpenProfile(_focus);

        void OpenProfile(int personId)
        {
            var root = GameRoot.Instance;
            var sm = root != null ? root.SettlementSystem : null;
            var view = sm != null ? sm.GetView(personId) : null;
            if (view != null && root.Interaction != null) { root.Interaction.Select(view); return; }
            // the dead: their grave, body or the list of the missing
            if (sm == null) return;
            foreach (var s in sm.Settlements)
            {
                if (s == null) continue;
                if (s.Graves != null) foreach (var g in s.Graves) if (g != null && g.VillagerId == personId) { CemeteryPanel.Open(s.Id, -1); return; }
                if (s.Corpses != null) foreach (var c in s.Corpses) if (c != null && c.VillagerId == personId) { CemeteryPanel.Open(s.Id, -1); return; }
                if (s.Missing != null) foreach (var m in s.Missing) if (m != null && m.VillagerId == personId) { MissingPanel.Open(s.Id); return; }
            }
            Notifications.Post(Loc.T("Про цю людину лишився тільки запис у родоводі", "Only a genealogy record remains for this person"));
        }

        void ShowOnMap() => ShowOnMap(_focus);

        void ShowOnMap(int personId)
        {
            var root = GameRoot.Instance;
            var v = root != null && root.SettlementSystem != null ? root.SettlementSystem.GetVillager(personId) : null;
            if (v == null || root.CameraRig == null) return;
            var view = root.SettlementSystem.GetView(v.Id);
            root.CameraRig.FocusOn(v.Position, root.CameraRig.SettlementAltitude * 0.45f, view != null ? view.transform : null);
        }
    }
}
