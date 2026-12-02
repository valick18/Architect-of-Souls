using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace VillageLife.Core
{
    public enum GameAction
    {
        Pause, Speed1, Speed2, Speed4, Speed8, FocusSelected, PlanetView, Cancel,
        RotateLeft, RotateRight, MoveForward, MoveBack, MoveLeft, MoveRight, FastMove, CreateLife, CreateMan, CreateWoman, QuickSave, QuickLoad, OpenMenu, TechTree, Journal,
        // Appended (keep at the end: PlayerPrefs keys use names, but saves/settings may rely on the order)
        Speed16, Speed32, Speed64, Speed128, SkipDay, Prayers, Possess, Interact,
        // Stage 8
        Diplomacy, Attack, Prank, Romance,
        // Stage 9 (possession)
        Block, SocialMenu,
        // Stage 12 (possession)
        Miracles,
        // Stage 23: the window of good and evil
        Karma
    }

    /// <summary>
    /// Single input facade. Uses the Input System package when enabled, otherwise the legacy Input Manager.
    /// Key bindings are data (action -> key name) so they can be rebound at runtime.
    /// </summary>
    public static class InputService
    {
        static readonly Dictionary<GameAction, string> Bindings = new Dictionary<GameAction, string>();
#if ENABLE_INPUT_SYSTEM
        static readonly Dictionary<GameAction, Key> Resolved = new Dictionary<GameAction, Key>();
        public const string BackendName = "Input System";
#else
        static readonly Dictionary<GameAction, KeyCode> Resolved = new Dictionary<GameAction, KeyCode>();
        public const string BackendName = "Legacy Input";
#endif
        static Vector2 _lastPointer;
        static Vector2 _delta;
        static bool _hasLast;

        const string PrefPrefix = "VL_Key_";
        static readonly GameAction[] AllActions = (GameAction[])Enum.GetValues(typeof(GameAction));

        static InputService() { ResetBindings(); LoadBindings(); }

        /// <summary>When true every Held/Pressed query returns false (used while a key is being captured for rebinding).</summary>
        public static bool Suspended { get; set; }

        public static IReadOnlyDictionary<GameAction, string> CurrentBindings => Bindings;

        public static void ResetBindings()
        {
            Bindings.Clear();
            Resolved.Clear();
#if ENABLE_INPUT_SYSTEM
            Set(GameAction.Speed1, "Digit1"); Set(GameAction.Speed2, "Digit2");
            Set(GameAction.Speed4, "Digit3"); Set(GameAction.Speed8, "Digit4");
            Set(GameAction.Speed16, "Digit5"); Set(GameAction.Speed32, "Digit6");
            Set(GameAction.Speed64, "Digit7"); Set(GameAction.Speed128, "Digit8");
#else
            Set(GameAction.Speed1, "Alpha1"); Set(GameAction.Speed2, "Alpha2");
            Set(GameAction.Speed4, "Alpha3"); Set(GameAction.Speed8, "Alpha4");
            Set(GameAction.Speed16, "Alpha5"); Set(GameAction.Speed32, "Alpha6");
            Set(GameAction.Speed64, "Alpha7"); Set(GameAction.Speed128, "Alpha8");
#endif
            Set(GameAction.SkipDay, "K");
            Set(GameAction.Prayers, "P");
            Set(GameAction.Possess, "G");
            Set(GameAction.Interact, "R");
            Set(GameAction.Diplomacy, "L");
            Set(GameAction.Attack, "X");
            Set(GameAction.Prank, "Z");
            Set(GameAction.Romance, "V");
            Set(GameAction.Block, "B");
            Set(GameAction.SocialMenu, "Tab");
            Set(GameAction.Miracles, "H");
            Set(GameAction.Karma, "U");   // Stage 23
            Set(GameAction.Pause, "Space");
            Set(GameAction.FocusSelected, "F");
            Set(GameAction.PlanetView, "Home");
            Set(GameAction.Cancel, "Escape");
            Set(GameAction.RotateLeft, "Q");
            Set(GameAction.RotateRight, "E");
            Set(GameAction.MoveForward, "W");
            Set(GameAction.MoveBack, "S");
            Set(GameAction.MoveLeft, "A");
            Set(GameAction.MoveRight, "D");
            Set(GameAction.FastMove, "LeftShift");
            Set(GameAction.CreateLife, "C");
            Set(GameAction.CreateMan, "M");
            Set(GameAction.CreateWoman, "N");
            Set(GameAction.QuickSave, "F5");
            Set(GameAction.QuickLoad, "F9");
            Set(GameAction.OpenMenu, "F10");
            Set(GameAction.TechTree, "T");
            Set(GameAction.Journal, "J");
        }

        static void LoadBindings()
        {
            for (int i = 0; i < AllActions.Length; i++)
            {
                string saved = PlayerPrefs.GetString(PrefPrefix + AllActions[i], "");
                if (!string.IsNullOrEmpty(saved)) Set(AllActions[i], saved); // invalid names are ignored
            }
        }

        /// <summary>Clears every saved binding and restores the default keys.</summary>
        public static void ResetToDefaults()
        {
            for (int i = 0; i < AllActions.Length; i++) PlayerPrefs.DeleteKey(PrefPrefix + AllActions[i]);
            PlayerPrefs.Save();
            ResetBindings();
        }

        /// <summary>Rebinds an action to a key name of the active backend and saves it. Returns false if the name is unknown
        /// (or if it is Escape for an action other than Cancel).</summary>
        public static bool Rebind(GameAction action, string keyName)
        {
            if (!Set(action, keyName)) return false;
            PlayerPrefs.SetString(PrefPrefix + action, Bindings[action]);
            return true;
        }

        /// <summary>Ukrainian name of the action.</summary>
        public static string DisplayName(GameAction a)
        {
            switch (a)
            {
                case GameAction.Miracles: return "Чудеса (в тілі людини)";
                case GameAction.Karma: return "Добро і зло (добрі та злі люди)";
                case GameAction.Pause: return "Пауза";
                case GameAction.Speed1: return "Швидкість 1x";
                case GameAction.Speed2: return "Швидкість 2x";
                case GameAction.Speed4: return "Швидкість 4x";
                case GameAction.Speed8: return "Швидкість 8x";
                case GameAction.FocusSelected: return "Фокус на вибраному";
                case GameAction.PlanetView: return "Вигляд планети";
                case GameAction.Cancel: return "Скасувати";
                case GameAction.RotateLeft: return "Поворот ліворуч";
                case GameAction.RotateRight: return "Поворот праворуч";
                case GameAction.MoveForward: return "Вперед";
                case GameAction.MoveBack: return "Назад";
                case GameAction.MoveLeft: return "Ліворуч";
                case GameAction.MoveRight: return "Праворуч";
                case GameAction.FastMove: return "Швидкий рух";
                case GameAction.CreateLife: return "Створити плем'я";
                case GameAction.CreateMan: return "Створити чоловіка";
                case GameAction.CreateWoman: return "Створити жінку";
                case GameAction.QuickSave: return "Швидке збереження";
                case GameAction.QuickLoad: return "Швидке завантаження";
                case GameAction.OpenMenu: return "Меню";
                case GameAction.TechTree: return "Технології";
                case GameAction.Journal: return "Літопис";
                case GameAction.Speed16: return "Швидкість 16x";
                case GameAction.Speed32: return "Швидкість 32x";
                case GameAction.Speed64: return "Швидкість 64x";
                case GameAction.Speed128: return "Швидкість 128x";
                case GameAction.SkipDay: return "Перемотати добу";
                case GameAction.Prayers: return "Молитви";
                case GameAction.Possess: return "Вселитися в людину";
                case GameAction.Interact: return "Дія (у тілі людини)";
                case GameAction.Diplomacy: return "Дипломатія й війни";
                case GameAction.Attack: return "Напасти (у тілі людини)";
                case GameAction.Prank: return "Напакостити (у тілі людини)";
                case GameAction.Romance: return "Залицятися (у тілі людини)";
                case GameAction.Block: return "Блок / захист (у тілі людини)";
                case GameAction.SocialMenu: return "Меню взаємодій (у тілі людини)";
                default: return a.ToString();
            }
        }

        /// <summary>Player-friendly name of the key currently bound to the action.</summary>
        public static string KeyName(GameAction a)
        {
            if (!Bindings.TryGetValue(a, out var n)) return "—";
            switch (n)
            {
                case "Space": return "Пробіл";
                case "Escape": return "Esc";
                case "LeftShift": return "Лівий Shift";
                case "RightShift": return "Правий Shift";
                case "LeftCtrl": case "LeftControl": return "Лівий Ctrl";
                case "RightCtrl": case "RightControl": return "Правий Ctrl";
                case "LeftAlt": return "Лівий Alt";
                case "RightAlt": return "Правий Alt";
                case "Enter": case "Return": return "Enter";
                case "UpArrow": return "Стрілка вгору";
                case "DownArrow": return "Стрілка вниз";
                case "LeftArrow": return "Стрілка вліво";
                case "RightArrow": return "Стрілка вправо";
            }
            if (n.StartsWith("Digit")) return n.Substring(5);
            if (n.StartsWith("Alpha")) return n.Substring(5);
            if (n.StartsWith("Numpad")) return "Num " + n.Substring(6);
            if (n.StartsWith("Keypad")) return "Num " + n.Substring(6);
            return n;
        }

        static bool Set(GameAction action, string keyName)
        {
#if ENABLE_INPUT_SYSTEM
            if (!Enum.TryParse(keyName, true, out Key key)) return false;
#else
            if (!Enum.TryParse(keyName, true, out KeyCode key)) return false;
#endif
            if (keyName.Length > 0 && char.IsDigit(keyName[0])) return false; // numeric enum values are not key names
#if ENABLE_INPUT_SYSTEM
            if (!Enum.IsDefined(typeof(Key), key) || key == Key.None) return false;
#else
            if (!Enum.IsDefined(typeof(KeyCode), key) || key == KeyCode.None) return false;
#endif
            if (key.ToString() == "Escape" && action != GameAction.Cancel) return false;
            Bindings[action] = key.ToString();
            Resolved[action] = key;
            return true;
        }

        /// <summary>Called once per frame (InputUpdater) to compute a backend-independent pointer delta (supports CursorLockMode.Locked!).</summary>
        public static void FrameUpdate()
        {
            if (Cursor.lockState == CursorLockMode.Locked)
            {
#if ENABLE_INPUT_SYSTEM
                _delta = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#else
                _delta = new Vector2(Input.GetAxisRaw("Mouse X") * 14f, Input.GetAxisRaw("Mouse Y") * 14f);
#endif
                _hasLast = false;
                return;
            }
            Vector2 p = PointerPosition;
            _delta = _hasLast ? p - _lastPointer : Vector2.zero;
            _lastPointer = p;
            _hasLast = true;
        }

        public static Vector2 PointerDelta => _delta;

        /// <summary>True while an IMGUI text field owns the keyboard.</summary>
        static bool KeyboardCaptured => GUIUtility.keyboardControl != 0 || (TextInputProbe != null && TextInputProbe());

        /// <summary>Stage 30: true while a UI Toolkit text field is being edited (set by UiToolkitRoot). Every window with a
        /// text field is covered at once: camera keys and hotkeys stay silent only while the player really types.</summary>
        public static Func<bool> TextInputProbe;

        /// <summary>Stage 30: the player is typing text (IMGUI or UI Toolkit).</summary>
        public static bool TypingText => KeyboardCaptured;

#if ENABLE_INPUT_SYSTEM
        /// <summary>Stage 70: count of active touch fingers for mobile browsers (itch.io mobile).</summary>
        public static int ActiveTouchCount
        {
            get
            {
                var ts = Touchscreen.current;
                if (ts == null) return 0;
                int c = 0;
                var list = ts.touches;
                for (int i = 0; i < list.Count; i++) if (list[i].press.isPressed) c++;
                return c;
            }
        }

        public static Vector2 PointerPosition
        {
            get
            {
                var ts = Touchscreen.current;
                if (ts != null && (ts.primaryTouch.press.isPressed || ts.primaryTouch.press.wasReleasedThisFrame || ts.primaryTouch.press.wasPressedThisFrame))
                    return ts.primaryTouch.position.ReadValue();
                return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            }
        }
        public static float Scroll
        {
            get
            {
                if (Mouse.current == null) return 0f;
                float y = Mouse.current.scroll.ReadValue().y;
                return Mathf.Abs(y) > 10f ? y / 120f : y;
            }
        }
        public static bool LeftPressed
        {
            get
            {
                if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
                var ts = Touchscreen.current;
                return ts != null && ActiveTouchCount <= 1 && ts.primaryTouch.press.wasPressedThisFrame;
            }
        }
        public static bool LeftReleased
        {
            get
            {
                if (Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame) return true;
                var ts = Touchscreen.current;
                return ts != null && ActiveTouchCount == 0 && ts.primaryTouch.press.wasReleasedThisFrame;
            }
        }
        public static bool LeftHeld
        {
            get
            {
                if (Mouse.current != null && Mouse.current.leftButton.isPressed) return true;
                var ts = Touchscreen.current;
                return ts != null && ActiveTouchCount == 1 && ts.primaryTouch.press.isPressed;
            }
        }
        public static bool RightPressed => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
        public static bool MiddleHeld => Mouse.current != null && Mouse.current.middleButton.isPressed;

        public static bool Held(GameAction a)
        {
            var k = Keyboard.current;
            return !Suspended && !KeyboardCaptured && k != null && Resolved.TryGetValue(a, out var key) && k[key].isPressed;
        }

        public static bool Pressed(GameAction a)
        {
            var k = Keyboard.current;
            return !Suspended && k != null && Resolved.TryGetValue(a, out var key) && k[key].wasPressedThisFrame
                   && (!KeyboardCaptured || a == GameAction.Cancel);
        }

        /// <summary>First keyboard key pressed this frame (Key enum name). Mouse buttons are ignored.</summary>
        public static bool TryGetAnyKeyDown(out string keyName)
        {
            keyName = null;
            var k = Keyboard.current;
            if (k == null) return false;
            var keys = k.allKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                var c = keys[i];
                if (c != null && c.keyCode != Key.None && c.wasPressedThisFrame)
                {
                    keyName = c.keyCode.ToString();
                    return true;
                }
            }
            return false;
        }
#else
        public static Vector2 PointerPosition => Input.mousePosition;
        public static float Scroll => Input.mouseScrollDelta.y;
        public static bool LeftPressed => Input.GetMouseButtonDown(0);
        public static bool LeftReleased => Input.GetMouseButtonUp(0);
        public static bool LeftHeld => Input.GetMouseButton(0);
        public static bool RightPressed => Input.GetMouseButtonDown(1);
        public static bool MiddleHeld => Input.GetMouseButton(2);

        public static bool Held(GameAction a) => !Suspended && !KeyboardCaptured && Resolved.TryGetValue(a, out var key) && Input.GetKey(key);
        public static bool Pressed(GameAction a) => !Suspended && Resolved.TryGetValue(a, out var key) && Input.GetKeyDown(key)
                                                    && (!KeyboardCaptured || a == GameAction.Cancel);

        static KeyCode[] _allKeyCodes;

        /// <summary>First keyboard key pressed this frame (KeyCode name). Mouse buttons and joysticks are ignored.</summary>
        public static bool TryGetAnyKeyDown(out string keyName)
        {
            keyName = null;
            if (!Input.anyKeyDown) return false;
            if (_allKeyCodes == null) _allKeyCodes = (KeyCode[])Enum.GetValues(typeof(KeyCode));
            for (int i = 0; i < _allKeyCodes.Length; i++)
            {
                var kc = _allKeyCodes[i];
                if (kc == KeyCode.None) continue;
                string n = kc.ToString();
                if (n.StartsWith("Mouse") || n.StartsWith("Joystick")) continue;
                if (Input.GetKeyDown(kc)) { keyName = n; return true; }
            }
            return false;
        }
#endif
    }
}
