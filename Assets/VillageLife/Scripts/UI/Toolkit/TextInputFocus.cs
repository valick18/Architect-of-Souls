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

        static bool PointerOver(VisualElement e)
        {
            if (e.panel == null) return false;
            Vector2 screenTopLeft = UiScale.ScreenToGui(InputService.PointerPosition) * UiScale.Factor;
            return e.worldBound.Contains(RuntimePanelUtils.ScreenToPanel(e.panel, screenTopLeft));
        }
    }
}
