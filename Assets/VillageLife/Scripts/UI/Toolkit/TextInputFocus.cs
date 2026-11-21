using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;

namespace VillageLife.UI.Toolkit
{
    /// <summary>
    /// Stage 30 (task part 2): one rule for game keys and text fields in every UI Toolkit window.
    /// Cause of the bug: the runtime panel turns WASD / arrow keys into navigation events (the default UI "Navigate" action)
    /// and moves the keyboard focus to the next focusable element. With the villager card open that is the name field:
    /// the first W or S focused it, the card suspended the game input and the next keys were typed into the name.
    /// Now: navigation events never move the focus (a field is entered only with the mouse), Enter / Space never "press"
    /// a focused button, a hidden or detached field loses the focus, and a click outside the field ends the editing.
    /// While a field is really being edited InputService ignores game keys (TextInputProbe), Esc always works.
    /// </summary>
    public static class TextInputFocus
    {
        static VisualElement _hooked;
        static float _fitTimer;

        /// <summary>The text field that has the keyboard focus, or null.</summary>
        public static TextField Focused()
        {
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            var panel = root != null ? root.panel : null;
            var fc = panel != null ? panel.focusController : null;
            var ve = fc != null ? fc.focusedElement as VisualElement : null;
            if (ve == null) return null;
            if (ve is TextField tf) return tf;
            return ve.GetFirstAncestorOfType<TextField>();
        }

        /// <summary>True only while a visible text field is focused (the player is typing).</summary>
        public static bool IsEditing()
        {
            var f = Focused();
            return f != null && IsShown(f);
        }

        /// <summary>Ends any text editing (UI Toolkit and IMGUI).</summary>
        public static void Release()
        {
            var f = Focused();
            if (f != null) f.Blur();
            GUIUtility.keyboardControl = 0;
        }

        static bool IsShown(VisualElement e)
        {
            if (e == null || e.panel == null || !e.enabledInHierarchy) return false;
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        internal static void Tick(VisualElement root)
        {
            if (root == null) return;
            if (_hooked != root)
            {
                root.RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
                root.RegisterCallback<NavigationSubmitEvent>(OnNavigationSubmit, TrickleDown.TrickleDown);
                _hooked = root;
            }
            _fitTimer -= Time.unscaledDeltaTime;
            if (_fitTimer <= 0f) { _fitTimer = 1f; root.Query<TextField>().ForEach(Fit); }   // Stage 30 (task part 14)
            var f = Focused();
            if (f == null) return;
            if (!IsShown(f)) { f.Blur(); return; }
            if ((InputService.LeftPressed || InputService.RightPressed) && !PointerOver(f)) f.Blur();
        }

        // a field being edited handles its own keys; anywhere else the keys belong to the game
        static void OnNavigationMove(NavigationMoveEvent e) { if (Focused() == null) Swallow(e); }
        static void OnNavigationSubmit(NavigationSubmitEvent e) { if (Focused() == null) Swallow(e); }

        static void Swallow(EventBase e)
        {
            var ve = e.target as VisualElement;
            var fc = ve != null && ve.panel != null ? ve.panel.focusController : null;
            if (fc != null) fc.IgnoreEvent(e);
            e.StopImmediatePropagation();
        }

        /// <summary>
        /// Stage 30 (task part 14): one rule for every text field of every window (fixed here, not field by field).
        /// Cause: the fields were sized by hand in each window: some had a small fixed width, others flex-basis 0 with
        /// min-width 0, so in a crowded row they shrank to a few letters and the name could not be read. Now a field is at
        /// least 150 units wide (200 for multi-line), grows into the free room of a row, stretches across a column,
        /// keeps its text on one line and scrolls it horizontally while typing (single-line) or wraps it (multi-line);
        /// the input box clips the text instead of drawing it over neighbouring buttons. Applied once per field.
        /// </summary>
        /// <summary>Stage 31 (bug report «при створенні народу текст не видно»): a single-line field readable on a dark
        /// window, the same look as the name field of the villager card. Before, the race editor gave its fields a 26 px
        /// height and left the default theme paddings: the theme input kept its top and bottom padding and border, so the
        /// 14 px text was cut to a thin stripe in the middle («Народ 1» showed only half of its letters). Every box of the
        /// field is styled inline: no label, no theme margins, the input without vertical padding and with a dark
        /// background, the text centred vertically.</summary>
        public static void StyleField31(TextField f, float height = 30f, int fontSize = 15)
        {
            if (f == null) return;
            f.AddToClassList("vl-text-field");
            f.style.flexDirection = FlexDirection.Row;
            f.style.height = height;
            f.style.minHeight = height;
            f.style.flexShrink = 0;
            f.style.marginLeft = f.style.marginRight = 0;
            f.style.marginTop = 1;
            f.style.marginBottom = 3;
            f.style.paddingLeft = f.style.paddingRight = f.style.paddingTop = f.style.paddingBottom = 0;
            f.style.fontSize = fontSize;
            f.style.color = UiToolkitRoot.Text;
            if (f.labelElement != null) f.labelElement.style.display = DisplayStyle.None;
            var input = f.Q(className: "unity-base-text-field__input") ?? f.Q(className: "unity-text-field__input") ?? f.Q("unity-text-input");
            if (input == null) return;
            input.style.flexGrow = 1;
            input.style.flexShrink = 1;
            input.style.minWidth = 0;
            input.style.alignSelf = Align.Stretch;
            input.style.marginLeft = input.style.marginRight = input.style.marginTop = input.style.marginBottom = 0;
            input.style.paddingLeft = input.style.paddingRight = 7;
            input.style.paddingTop = input.style.paddingBottom = 0;
            input.style.fontSize = fontSize;
            input.style.color = UiToolkitRoot.Text;
            input.style.unityFontStyleAndWeight = FontStyle.Normal;
            input.style.backgroundColor = new Color(0.05f, 0.06f, 0.08f, 1f);
            input.style.borderTopColor = input.style.borderBottomColor = input.style.borderLeftColor = input.style.borderRightColor = UiToolkitRoot.PanelBorder;
            input.style.borderTopWidth = input.style.borderBottomWidth = input.style.borderLeftWidth = input.style.borderRightWidth = 1;
            input.style.borderTopLeftRadius = input.style.borderTopRightRadius = input.style.borderBottomLeftRadius = input.style.borderBottomRightRadius = 4;
            input.style.unityTextAlign = TextAnchor.MiddleLeft;
            input.style.whiteSpace = WhiteSpace.NoWrap;
            input.style.overflow = Overflow.Hidden;
            foreach (var te in input.Query<TextElement>().ToList())
            {
                if (te == input) continue;
                te.style.marginLeft = te.style.marginRight = te.style.marginTop = te.style.marginBottom = 0;
                te.style.paddingLeft = te.style.paddingRight = te.style.paddingTop = te.style.paddingBottom = 0;
                te.style.fontSize = fontSize;
                te.style.color = UiToolkitRoot.Text;
                te.style.unityFontStyleAndWeight = FontStyle.Normal;
                te.style.unityTextAlign = TextAnchor.MiddleLeft;
                te.style.whiteSpace = WhiteSpace.NoWrap;
            }
        }

        static void Fit(TextField f)
        {
            if (f == null || f.ClassListContains("vl-fit30")) return;
            f.AddToClassList("vl-fit30");
            float min = f.multiline ? 200f : 150f;
            var parent = f.parent;
            bool inRow = parent != null && parent.resolvedStyle.flexDirection == FlexDirection.Row;
            bool widthSet = f.style.width.keyword == StyleKeyword.Undefined;
            if (inRow) { if (f.style.flexGrow.keyword != StyleKeyword.Undefined) f.style.flexGrow = 1f; }
            else if (!widthSet) f.style.alignSelf = Align.Stretch;
            if (widthSet && f.style.width.value.unit == LengthUnit.Pixel && f.style.width.value.value < min) f.style.width = min;
            f.style.minWidth = min;
            f.style.maxWidth = StyleKeyword.None;
            if (f.multiline)
            {
                f.style.whiteSpace = WhiteSpace.Normal;
                f.style.height = StyleKeyword.Auto;
                f.style.minHeight = 48f;
            }
            else f.style.whiteSpace = WhiteSpace.NoWrap;
            var input = f.Q(className: "unity-base-text-field__input") ?? f.Q(className: "unity-text-field__input");
            if (input != null)
            {
                input.style.overflow = Overflow.Hidden;
                input.style.flexGrow = 1f;
                input.style.minWidth = 0f;
                if (f.multiline) input.style.whiteSpace = WhiteSpace.Normal;
            }
        }

        static bool PointerOver(VisualElement e)
        {
            if (e.panel == null) return false;
            Vector2 screenTopLeft = UiScale.ScreenToGui(InputService.PointerPosition) * UiScale.Factor;
            return e.worldBound.Contains(RuntimePanelUtils.ScreenToPanel(e.panel, screenTopLeft));
        }
    }
}
