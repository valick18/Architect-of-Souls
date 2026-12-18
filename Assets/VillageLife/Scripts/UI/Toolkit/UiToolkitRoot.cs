using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;

namespace VillageLife.UI.Toolkit
{
    /// <summary>
    /// Stage 22: the base of the move from IMGUI to UI Toolkit. One UIDocument with panel settings made at run
    /// time (no assets needed): scales with the screen like the old UI (reference 1080 p), uses the game's font,
    /// draws over the IMGUI windows and blocks world clicks under its windows (registered with UiBlocker).
    /// Windows are built from the small helpers below (Window, Row, Label, Button, Icon) in the game's colours.
    /// Migrated so far: the storehouse window, the journal of the god's interventions.
    /// Stage 25: the panel uses the default runtime theme (Resources/UI/VillageLifeTheme.tss) so scroll views, buttons
    /// and scrollbars lay out as they should; without it the helpers below still set every style they depend on
    /// (scroll view layout, clipping, buttons that never shrink or wrap). TabBar: real tabs with an underline.
    /// Fix pack (UI): the panel scale follows UiScale exactly (one toolkit unit = one IMGUI unit at every resolution),
    /// labels and rows are never squeezed below their text height in a column, scroll content is as wide as its
    /// viewport, a clicked window comes to the front, and FitHeight / FitWidth keep big windows on the screen.
    /// Fix pack 4: an icon button keeps its caption in a child label, so it measures to icon + text (see Button).
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public sealed class UiToolkitRoot : MonoBehaviour, IUiPanel
    {
        public static UiToolkitRoot Instance { get; private set; }

        public static readonly Color PanelBg = new Color(0.05f, 0.08f, 0.15f, 0.96f);
        public static readonly Color PanelBorder = new Color(0.88f, 0.72f, 0.36f, 0.65f);
        public static readonly Color Text = new Color(0.97f, 0.98f, 1.00f, 1f);
        public static readonly Color TextDim = new Color(0.85f, 0.89f, 0.95f, 1f);
        public static readonly Color Accent = new Color(0.98f, 0.74f, 0.28f);
        public static readonly Color Warn = new Color(1f, 0.54f, 0.42f);
        public static readonly Color ButtonBg = new Color(0.11f, 0.16f, 0.26f, 0.96f);
        public static readonly Color ButtonOn = new Color(0.76f, 0.48f, 0.13f, 1f);

        UIDocument _doc;
        PanelSettings _settings;
        Font _font;

        public VisualElement Root => _doc != null ? _doc.rootVisualElement : null;

        public static UiToolkitRoot Ensure(GameObject host)
        {
            if (Instance != null) return Instance;
            var r = host.GetComponent<UiToolkitRoot>();
            if (r == null) r = host.AddComponent<UiToolkitRoot>();
            return r;
        }

        void Awake()
        {
            Instance = this;
            _settings = ScriptableObject.CreateInstance<PanelSettings>();
            _settings.name = "VillageLifePanel";
            _settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _settings.referenceResolution = new Vector2Int(1920, 1080);
            _settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _settings.match = 1f;
            SyncScale();   // Fix pack (UI)
            _settings.sortingOrder = 50;
            _settings.clearColor = false;
            // Stage 25: without a theme the built-in controls (ScrollView, Scroller) had no layout: content spilled out of
            // the windows, rows overlapped and buttons were squeezed to a few letters
            ThemeStyleSheet theme = null;
            try { theme = Resources.Load<ThemeStyleSheet>("UI/VillageLifeTheme"); } catch (Exception) { theme = null; }
            if (theme != null) _settings.themeStyleSheet = theme;
            _doc = gameObject.AddComponent<UIDocument>();
            _doc.panelSettings = _settings;
            _font = UiStyles.WebFont;
            if (_font == null) try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception) { _font = null; }
            InputService.TextInputProbe = TextInputFocus.IsEditing;   // Stage 30
        }

        void OnEnable()
        {
            UiBlocker.Register(this);
            Loc.Changed += OnLanguageChanged68;
        }

        // Fix pack (UI): with a fixed 1080 p reference the toolkit windows used a smaller scale than the IMGUI bars below
        // 810 p (UiScale.Factor never goes under 0.75): at 1366x768 or 1280x720 text got tiny and the toolkit windows no
        // longer lined up with the IMGUI top bar and lists. The reference now follows the screen, so with match = 1
        // (height) the toolkit scale is exactly UiScale.Factor (unchanged at 1080 p and above).
        int _scaledW = -1, _scaledH = -1;
        float _scaledF = -1f;
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextElement, string> _origUk68 =
            new System.Runtime.CompilerServices.ConditionalWeakTable<TextElement, string>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextElement, string> _lastEn68 =
            new System.Runtime.CompilerServices.ConditionalWeakTable<TextElement, string>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, string> _origTip68 =
            new System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, string>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, string> _lastEnTip68 =
            new System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, string>();

        public static void LocalizeElementImmediate68(TextElement te, string rawText)
        {
            if (te == null) return;
            if (string.IsNullOrEmpty(rawText)) { te.text = rawText; return; }
            string uk = Loc.ToUk(rawText);
            _origUk68.Remove(te);
            _origUk68.Add(te, uk);
            if (Loc.IsEn)
            {
                string en = Loc.Tr(uk);
                _lastEn68.Remove(te);
                _lastEn68.Add(te, en);
                te.text = en;
            }
            else
            {
                te.text = uk;
            }
        }

        void OnLanguageChanged68()
        {
            if (Root != null) ApplyLocalization68(Root, true);
        }

        void OnBeforeRender68()
        {
            if (Loc.IsEn && Root != null) ApplyLocalization68(Root, false);
        }

        void ApplyLocalization68(VisualElement el, bool includeHidden = false)
        {
            if (el == null) return;
            if (!includeHidden && el.style.display.value == DisplayStyle.None) return;
            if (el is TextField) return;   // TextField owns its internal input TextElement via .value; never mutate inner child directly
            if (el is TextElement te)
            {
                string cur = te.text;
                if (!string.IsNullOrEmpty(cur))
                {
                    if (Loc.IsEn)
                    {
                        if (!_lastEn68.TryGetValue(te, out string lastEn) || (!object.ReferenceEquals(cur, lastEn) && cur != lastEn))
                        {
                            if (!_origUk68.TryGetValue(te, out string orig))
                            {
                                orig = Loc.ToUk(cur);
                                _origUk68.Add(te, orig);
                            }
                            else if (cur != Loc.Tr(orig))
                            {
                                _origUk68.Remove(te);
                                orig = Loc.ToUk(cur);
                                _origUk68.Add(te, orig);
                            }
                            string en = Loc.Tr(orig);
                            _lastEn68.Remove(te);
                            _lastEn68.Add(te, en);
                            if (en != cur) te.text = en;
                        }
                    }
                    else
                    {
                        string uk = _origUk68.TryGetValue(te, out string orig) ? Loc.ToUk(orig) : Loc.ToUk(cur);
                        if (uk != cur) te.text = uk;
                    }
                }
            }
            string tip = el.tooltip;
            if (!string.IsNullOrEmpty(tip))
            {
                if (Loc.IsEn)
                {
                    if (!_lastEnTip68.TryGetValue(el, out string lastTip) || (!object.ReferenceEquals(tip, lastTip) && tip != lastTip))
                    {
                        if (!_origTip68.TryGetValue(el, out string origTip))
                        {
                            origTip = Loc.ToUk(tip);
                            _origTip68.Add(el, origTip);
                        }
                        else if (tip != Loc.Tr(origTip))
                        {
                            _origTip68.Remove(el);
                            origTip = Loc.ToUk(tip);
                            _origTip68.Add(el, origTip);
                        }
                        string enTip = Loc.Tr(origTip);
                        _lastEnTip68.Remove(el);
                        _lastEnTip68.Add(el, enTip);
                        if (enTip != tip) el.tooltip = enTip;
                    }
                }
                else
                {
                    string ukTip = _origTip68.TryGetValue(el, out string origTip) ? Loc.ToUk(origTip) : Loc.ToUk(tip);
                    if (ukTip != tip) el.tooltip = ukTip;
                }
            }
            int count = el.childCount;
            for (int i = 0; i < count; i++) ApplyLocalization68(el[i], includeHidden);
        }

        void Update()
        {
            SyncScale();
            TextInputFocus.Tick(Root);   // Stage 30: keyboard navigation never focuses a text field; a click elsewhere leaves it
            RaiseNewlyShown31();          // Stage 31: a window that has just been opened is drawn above the others
        }

        void LateUpdate()
        {
            // Stage 90 (report_20261210_105827): run once in LateUpdate AFTER all UI Update() scripts write text,
            // so visible UI Toolkit labels translate in the exact same frame with ZERO UA <-> EN flicker!
            if (Loc.IsEn && Root != null) ApplyLocalization68(Root, false);
        }

        // Stage 31 (bug report «натискаючи на елементи зліва у вкладці вікна не всі відкриваються»): every window is built
        // once, at its place in the root, and later only shown or hidden. A window built early (technologies, chronicle,
        // prayers) therefore opened BEHIND a window built later (good and evil, races, statues) that was already open, so
        // the click in the «Вікна» menu seemed to do nothing. Now a window that becomes visible is brought to the front
        // once; after that a click on any window still brings that one up (Window() below).
        public const string WindowClass31 = "vl-window31";
        readonly HashSet<VisualElement> _shown31 = new HashSet<VisualElement>();
        readonly List<VisualElement> _raise31 = new List<VisualElement>();

        void RaiseNewlyShown31()
        {
            var root = Root;
            if (root == null) return;
            _raise31.Clear();
            int n = root.childCount;
            for (int i = 0; i < n; i++)
            {
                var c = root[i];
                if (c == null || !c.ClassListContains(WindowClass31)) continue;
                bool vis = c.style.display.value != DisplayStyle.None;
                bool was = _shown31.Contains(c);
                if (vis && !was) { _shown31.Add(c); _raise31.Add(c); }
                else if (!vis && was) _shown31.Remove(c);
            }
            for (int i = 0; i < _raise31.Count; i++)
            {
                _raise31[i].BringToFront();
                if (Loc.IsEn) ApplyLocalization68(_raise31[i]);
            }
            if (_shown31.Count > 0) _shown31.RemoveWhere(e => e == null || e.parent != root);
        }

        void SyncScale()
        {
            if (_settings == null) return;
            int sw = Screen.width, sh = Screen.height;
            float f = UiScale.Factor;
            if (sw == _scaledW && sh == _scaledH && Mathf.Approximately(f, _scaledF)) return;
            _scaledW = sw;
            _scaledH = sh;
            _scaledF = f;
            _settings.referenceResolution = new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(sw / f)), Mathf.Max(1, Mathf.RoundToInt(sh / f)));
        }
        void OnDisable()
        {
            UiBlocker.Unregister(this);
            Loc.Changed -= OnLanguageChanged68;
            Application.onBeforeRender -= OnBeforeRender68;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_settings != null) Destroy(_settings);
        }

        /// <summary>Adds a window (or any element) to the root, with the game's font.</summary>
        public void Add(VisualElement e)
        {
            var root = Root;
            if (root == null) return;
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = 0; root.style.top = 0; root.style.right = 0; root.style.bottom = 0;
            if (_font != null) root.style.unityFontDefinition = FontDefinition.FromFont(_font);
            root.Add(e);
        }

        /// <summary>IUiPanel: true when the pointer (GUI space) is over a visible UI Toolkit window.</summary>
        public bool ContainsPointer(Vector2 gui)
        {
            var root = Root;
            if (root == null || root.panel == null) return false;
            Vector2 p = RuntimePanelUtils.ScreenToPanel(root.panel, gui * UiScale.Factor);
            var picked = root.panel.Pick(p);
            return picked != null && picked != root;
        }

        // ------------------------------------------------------------------ helpers

        public static VisualElement Window(string title, Action onClose, float width)
        {
            var w = new VisualElement();
            w.AddToClassList(WindowClass31);   // Stage 31: raised above the others when it is opened
            w.style.position = Position.Absolute;
            w.style.width = width;
            w.style.backgroundColor = PanelBg;
            w.style.borderTopColor = w.style.borderBottomColor = w.style.borderLeftColor = w.style.borderRightColor = PanelBorder;
            w.style.borderTopWidth = w.style.borderBottomWidth = w.style.borderLeftWidth = w.style.borderRightWidth = 1;
            w.style.borderTopLeftRadius = w.style.borderTopRightRadius = w.style.borderBottomLeftRadius = w.style.borderBottomRightRadius = 8;
            w.style.paddingLeft = w.style.paddingRight = 14;
            w.style.paddingTop = w.style.paddingBottom = 10;
            var head = Row();
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.marginBottom = 6;
            var t = Label(title, 20, Accent, true);
            t.style.flexGrow = 1;
            head.Add(t);
            if (onClose != null)
            {
                var x = Button("×", null, onClose);
                x.style.width = 24;
                x.style.height = 24;
                x.style.fontSize = 14;
                x.style.unityFontStyleAndWeight = FontStyle.Bold;
                x.style.color = new Color(1f, 0.86f, 0.82f);
                x.style.paddingLeft = x.style.paddingRight = 0;
                head.Add(x);
            }
            w.Add(head);
            // Fix pack (UI): a click on a window brings it above the other windows (centred windows opened together used
            // to cover each other in the order they were created). Tooltips and modal overlays bring themselves back on top.
            w.RegisterCallback<PointerDownEvent>(_ =>
            {
                var p = w.parent;
                if (p != null && p.IndexOf(w) < p.childCount - 1) w.BringToFront();
            }, TrickleDown.TrickleDown);
            return w;
        }

        public static VisualElement Row()
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            NoVerticalSqueeze(r);   // Fix pack (UI): a row in a column keeps its height
            return r;
        }

        public static Label Label(string text, int size = 14, Color? color = null, bool bold = false)
        {
            var l = new Label();
            LocalizeElementImmediate68(l, text);
            l.style.fontSize = size;
            l.style.color = color ?? Text;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.marginLeft = l.style.marginRight = 2;
            l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            // Fix pack (UI): was flexShrink = 1 everywhere: in a fixed-height window (or card) the labels were squeezed
            // below their text height and the lines overlapped. Now a label shrinks only sideways inside a row (so it
            // wraps) and keeps its height in a column; an explicit flexShrink set by the caller wins.
            NoVerticalSqueeze(l);
            return l;
        }

        public static Button Button(string text, string icon, Action onClick)
        {
            var b = new Button(onClick);
            if (icon == null) LocalizeElementImmediate68(b, text);
            b.style.height = 28;
            b.style.fontSize = 14;
            b.style.color = Text;
            b.style.backgroundColor = ButtonBg;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 0;
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 5;
            b.style.marginLeft = b.style.marginRight = 2;
            b.style.paddingLeft = b.style.paddingRight = 8;
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.flexShrink = 0;                       // Stage 25: never squeezed into syllables
            b.style.whiteSpace = WhiteSpace.NoWrap;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.style.marginTop = b.style.marginBottom = 0;
            b.style.paddingTop = b.style.paddingBottom = 0;
            if (icon != null)
            {
                // Fix pack 4: a button with an icon draws its caption in a child label. A Button measures its own text only
                // while it has no children: with the icon inserted it measured to the icon alone (about 40 px) and, never
                // shrinking and never wrapping, drew its centred caption far outside itself, over its neighbours
                // («ПоказатБлагослови…» in «Добро і зло», the icon buttons of «Дипломатія»). Now the button is as wide as
                // icon + caption; a caller that makes it narrower gets an ellipsis instead of an overlap.
                b.text = "";
                var img = Icon(icon, 20);
                img.style.marginRight = 6;
                img.style.flexShrink = 0;
                b.Add(img);
                var caption = new Label();
                LocalizeElementImmediate68(caption, text);
                caption.AddToClassList(ButtonTextClass);
                caption.pickingMode = PickingMode.Ignore;
                caption.style.fontSize = 14;
                caption.style.color = Text;
                caption.style.whiteSpace = WhiteSpace.NoWrap;
                caption.style.unityTextAlign = TextAnchor.MiddleLeft;
                caption.style.overflow = Overflow.Hidden;
                caption.style.textOverflow = TextOverflow.Ellipsis;
                caption.style.flexShrink = 1;
                caption.style.minWidth = 0;
                caption.style.marginLeft = caption.style.marginRight = caption.style.marginTop = caption.style.marginBottom = 0;
                caption.style.paddingLeft = caption.style.paddingRight = caption.style.paddingTop = caption.style.paddingBottom = 0;
                b.Add(caption);
            }
            b.RegisterCallback<MouseEnterEvent>(_ => b.style.backgroundColor = Color.Lerp(ButtonBg, Accent, 0.25f));
            b.RegisterCallback<MouseLeaveEvent>(_ => b.style.backgroundColor = b.userData is bool on && on ? ButtonOn : ButtonBg);
            return b;
        }

        /// <summary>Fix pack 4: USS class of the caption label of an icon button (see Button).</summary>
        public const string ButtonTextClass = "vl-button-text";

        /// <summary>Fix pack 4: the caption label of an icon button, or null for a text-only button.</summary>
        public static Label ButtonCaption(Button b) => b != null ? b.Q<Label>(className: ButtonTextClass) : null;

        /// <summary>Fix pack 4: font size of a button made by Button, its caption label included.</summary>
        public static void SetButtonFontSize(Button b, int size)
        {
            if (b == null) return;
            b.style.fontSize = size;
            var l = ButtonCaption(b);
            if (l != null) l.style.fontSize = size;
        }

        /// <summary>Fix pack 4: changes the caption of a button made by Button (an icon button keeps it in a child label).</summary>
        public static void SetButtonText(Button b, string text)
        {
            if (b == null) return;
            var l = ButtonCaption(b);
            if (l != null) LocalizeElementImmediate68(l, text);
            else LocalizeElementImmediate68(b, text);
        }

        public static void SetOn(Button b, bool on)
        {
            b.userData = on;
            b.style.backgroundColor = on ? ButtonOn : ButtonBg;
        }

        public static Image Icon(string key, float size)
        {
            var img = new Image { image = Icons.Get(key), scaleMode = ScaleMode.ScaleToFit };
            img.style.width = size;
            img.style.height = size;
            img.pickingMode = PickingMode.Ignore;
            return img;
        }

        /// <summary>Stage 25: a vertical scroll view that keeps its content inside (clipped, scrollbar on the right).</summary>
        public static ScrollView Scroll(float maxHeight)
        {
            var s = new ScrollView(ScrollViewMode.Vertical);
            s.style.maxHeight = maxHeight;
            s.style.flexShrink = 1;
            s.style.overflow = Overflow.Hidden;
            s.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            // Stage 90: auto-show slim scrollbar when content actually overflows
            s.verticalScrollerVisibility = ScrollerVisibility.Auto;
            var box = s.Q(className: "unity-scroll-view__content-and-vertical-scroll-container");
            if (box != null)
            {
                box.style.flexDirection = FlexDirection.Row;
                box.style.flexGrow = 1;
                box.style.flexShrink = 1;
            }
            var vp = s.contentViewport;
            if (vp != null)
            {
                vp.style.overflow = Overflow.Hidden;
                vp.style.flexGrow = 1;
                vp.style.flexShrink = 1;
            }
            s.contentContainer.style.flexShrink = 0;
            // Fix pack (UI): the content is exactly as wide as the viewport, so text without a fixed width wraps inside the
            // list instead of running under the scrollbar
            s.contentContainer.style.width = new Length(100f, LengthUnit.Percent);
            StyleScroller(s.verticalScroller);
            return s;
        }

        static void StyleScroller(Scroller sc)
        {
            if (sc == null) return;
            sc.style.width = 10;
            sc.style.flexShrink = 0;
            sc.style.marginLeft = 4;
            sc.style.borderLeftWidth = sc.style.borderRightWidth = sc.style.borderTopWidth = sc.style.borderBottomWidth = 0;
            sc.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            if (sc.lowButton != null) sc.lowButton.style.display = DisplayStyle.None;
            if (sc.highButton != null) sc.highButton.style.display = DisplayStyle.None;
            if (sc.slider != null)
            {
                sc.slider.style.flexGrow = 1;
                sc.slider.style.marginLeft = sc.slider.style.marginRight = sc.slider.style.marginTop = sc.slider.style.marginBottom = 0;
            }
            var tracker = sc.Q(className: "unity-base-slider__tracker");
            if (tracker != null)
            {
                tracker.style.backgroundColor = new Color(1f, 1f, 1f, 0.06f);
                tracker.style.borderLeftWidth = tracker.style.borderRightWidth = tracker.style.borderTopWidth = tracker.style.borderBottomWidth = 0;
                tracker.style.borderTopLeftRadius = tracker.style.borderTopRightRadius = tracker.style.borderBottomLeftRadius = tracker.style.borderBottomRightRadius = 4;
            }
            var drag = sc.Q(className: "unity-base-slider__dragger");
            if (drag != null)
            {
                drag.style.backgroundColor = Color.Lerp(ButtonBg, Accent, 0.45f);
                drag.style.borderLeftWidth = drag.style.borderRightWidth = drag.style.borderTopWidth = drag.style.borderBottomWidth = 0;
                drag.style.borderTopLeftRadius = drag.style.borderTopRightRadius = drag.style.borderBottomLeftRadius = drag.style.borderBottomRightRadius = 4;
            }
        }

        /// <summary>Stage 25: a thin separator line.</summary>
        public static VisualElement Separator(float marginY = 6f)
        {
            var e = new VisualElement();
            e.style.height = 1;
            e.style.flexShrink = 0;
            e.style.marginTop = e.style.marginBottom = marginY;
            e.style.backgroundColor = new Color(PanelBorder.r, PanelBorder.g, PanelBorder.b, 0.3f);
            return e;
        }

        // ------------------------------------------------------------------ Fix pack (UI): layout helpers

        /// <summary>Fix pack (UI): an element that sits in a column (window, card, scroll list) keeps its natural height;
        /// inside a row it may still shrink sideways. Applied when the element enters the panel, and only when the caller
        /// has not chosen a flex-shrink itself.</summary>
        public static void NoVerticalSqueeze(VisualElement e)
        {
            if (e == null) return;
            e.RegisterCallback<AttachToPanelEvent>(OnAttachNoSqueeze);
        }

        static void OnAttachNoSqueeze(AttachToPanelEvent evt)
        {
            if (evt.target != evt.currentTarget) return;
            var e = evt.currentTarget as VisualElement;
            if (e == null || e.parent == null) return;
            if (e.style.flexShrink.keyword != StyleKeyword.Null) return;   // chosen by the caller (or already fixed)
            if (IsRow(e.parent)) return;
            e.style.flexShrink = 0;
        }

        static bool IsRow(VisualElement p)
        {
            var fd = p.style.flexDirection;
            FlexDirection d = fd.keyword == StyleKeyword.Null ? p.resolvedStyle.flexDirection : fd.value;
            return d == FlexDirection.Row || d == FlexDirection.RowReverse;
        }

        /// <summary>Fix pack (UI): width of the toolkit panel in UI units (the IMGUI virtual width before the first layout).</summary>
        public static float PanelWidth()
        {
            var root = Instance != null ? Instance.Root : null;
            float w = root != null ? root.layout.width : float.NaN;
            return float.IsNaN(w) || w < 200f ? UiScale.VirtualWidth : w;
        }

        /// <summary>Fix pack (UI): height of the toolkit panel in UI units (the IMGUI virtual height before the first layout).</summary>
        public static float PanelHeight()
        {
            var root = Instance != null ? Instance.Root : null;
            float h = root != null ? root.layout.height : float.NaN;
            return float.IsNaN(h) || h < 200f ? UiScale.VirtualHeight : h;
        }

        /// <summary>Fix pack (UI): a fixed-height window never runs past the bottom of the screen or into the god's powers
        /// bar: height = min(preferred, panel height - top - bottom reserve), but at least minHeight. Touches the style
        /// only when the value changes. Returns the height used.</summary>
        public static float FitHeight(VisualElement win, float top, float preferred, float bottomReserve, float minHeight = 280f)
        {
            if (win == null) return preferred;
            float h = Mathf.Round(Mathf.Max(minHeight, Mathf.Min(preferred, PanelHeight() - top - bottomReserve)));
            var cur = win.style.height;
            if (cur.keyword != StyleKeyword.Undefined || Mathf.Abs(cur.value.value - h) > 0.5f) win.style.height = h;
            return h;
        }

        /// <summary>Fix pack (UI): width = min(preferred, panel width - margin), at least minWidth. Returns the width used.</summary>
        public static float FitWidth(VisualElement win, float preferred, float margin, float minWidth = 360f)
        {
            if (win == null) return preferred;
            float w = Mathf.Round(Mathf.Max(minWidth, Mathf.Min(preferred, PanelWidth() - margin)));
            var cur = win.style.width;
            if (cur.keyword != StyleKeyword.Undefined || Mathf.Abs(cur.value.value - w) > 0.5f) win.style.width = w;
            return w;
        }

        /// <summary>Fix pack (UI): a small coloured badge on one line (state of a neighbour, kind of a forecast).</summary>
        public static Label Tag(string text, Color color)
        {
            var l = new Label();
            LocalizeElementImmediate68(l, text);
            l.style.fontSize = 12;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.flexShrink = 0;
            l.style.backgroundColor = new Color(color.r, color.g, color.b, 0.16f);
            l.style.borderTopLeftRadius = l.style.borderTopRightRadius = l.style.borderBottomLeftRadius = l.style.borderBottomRightRadius = 4;
            l.style.paddingLeft = l.style.paddingRight = 6;
            l.style.paddingTop = l.style.paddingBottom = 1;
            l.style.marginLeft = 6;
            l.style.marginRight = 0;
            l.style.marginTop = l.style.marginBottom = 0;
            return l;
        }
    }

    /// <summary>
    /// Stage 25: a row of tabs (one selected, underlined in the accent colour). Tabs keep their natural width and wrap
    /// to a second line when the window is narrow, they are never squeezed.
    /// </summary>
    public sealed class TabBar : VisualElement
    {
        readonly List<Button> _tabs = new List<Button>();
        readonly Action<int> _changed;
        public int Selected { get; private set; } = -1;

        public TabBar(IList<string> names, int selected, Action<int> changed)
        {
            _changed = changed;
            style.flexDirection = FlexDirection.Row;
            style.flexWrap = Wrap.Wrap;
            style.flexShrink = 0;
            style.marginTop = 4;
            style.marginBottom = 8;
            style.borderBottomWidth = 1;
            style.borderBottomColor = new Color(UiToolkitRoot.PanelBorder.r, UiToolkitRoot.PanelBorder.g, UiToolkitRoot.PanelBorder.b, 0.35f);
            for (int i = 0; i < names.Count; i++)
            {
                int index = i;
                var b = new Button(() => Select(index, true));
                UiToolkitRoot.LocalizeElementImmediate68(b, names[i]);
                b.style.height = 30;
                b.style.fontSize = 14;
                b.style.flexShrink = 0;
                b.style.whiteSpace = WhiteSpace.NoWrap;
                b.style.unityTextAlign = TextAnchor.MiddleCenter;
                b.style.marginLeft = b.style.marginRight = b.style.marginTop = 0;
                b.style.marginBottom = -1;
                b.style.paddingLeft = b.style.paddingRight = 12;
                b.style.paddingTop = b.style.paddingBottom = 0;
                b.style.borderLeftWidth = b.style.borderRightWidth = b.style.borderTopWidth = 0;
                b.style.borderBottomWidth = 3;
                b.style.borderTopLeftRadius = b.style.borderTopRightRadius = 6;
                b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 0;
                b.RegisterCallback<MouseEnterEvent>(_ => { if (index != Selected) b.style.backgroundColor = new Color(1f, 1f, 1f, 0.06f); });
                b.RegisterCallback<MouseLeaveEvent>(_ => Paint(index));
                _tabs.Add(b);
                Add(b);
            }
            Select(selected, false);
        }

        public int Count => _tabs.Count;

        public void SetText(int i, string text) { if (i >= 0 && i < _tabs.Count) UiToolkitRoot.LocalizeElementImmediate68(_tabs[i], text); }

        public void SetVisible(int i, bool visible) { if (i >= 0 && i < _tabs.Count) _tabs[i].style.display = visible ? DisplayStyle.Flex : DisplayStyle.None; }

        public void Select(int index, bool notify)
        {
            if (index < 0 || index >= _tabs.Count) index = 0;
            bool changed = index != Selected;
            Selected = index;
            for (int i = 0; i < _tabs.Count; i++) Paint(i);
            if (notify && changed && _changed != null) _changed(index);
        }

        void Paint(int i)
        {
            var b = _tabs[i];
            bool on = i == Selected;
            b.style.backgroundColor = on ? new Color(UiToolkitRoot.Accent.r, UiToolkitRoot.Accent.g, UiToolkitRoot.Accent.b, 0.14f) : new Color(0f, 0f, 0f, 0f);
            b.style.borderBottomColor = on ? UiToolkitRoot.Accent : new Color(0f, 0f, 0f, 0f);
            b.style.color = on ? UiToolkitRoot.Text : UiToolkitRoot.TextDim;
            // Fix pack (UI): the same weight for every tab: a bold selected tab was wider, so in narrow windows the tab row
            // re-wrapped (and the whole window jumped) on every click; the accent underline and colour mark the selection
            b.style.unityFontStyleAndWeight = FontStyle.Normal;
        }
    }
}
