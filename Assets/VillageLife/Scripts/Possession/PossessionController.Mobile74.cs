using UnityEngine;
using UnityEngine.InputSystem;
using VillageLife.Core;
using VillageLife.UI;
using VillageLife.World;

namespace VillageLife.Possession
{
    /// <summary>
    /// Stage 74: Full mobile / touch-screen controls for Possession mode:
    /// - Left-bottom virtual thumbstick touchpad (walk + auto-sprint at outer rim)
    /// - Right-half screen drag to rotate camera (yaw &amp; pitch) + 2-finger pinch zoom
    /// - Thumb-friendly on-screen buttons: Interact (hold/tap), Jump, Attack, Actions, Miracles, Exit
    /// Works seamlessly on mobile browsers (itch.io), Android/iOS, and touch laptops.
    /// </summary>
    public sealed partial class PossessionController
    {
        static bool _mobileTouchEverSeen74;
        bool _mobileHudOverride74;
        bool _mobileHudForceOn74;

        Vector2 _mobileMove74;
        bool _mobileRun74;
        bool _mobileJumpPressed74;
        bool _mobileInteractHeld74;
        bool _mobileInteractPressed74;
        bool _mobileInteractPrev74;

        int _joyTouchId74 = -1;
        int _lookTouchId74 = -1;
        Vector2 _lookPrevPos74;
        Vector2 _joyKnob74;
        Rect _joyRect74;
        Rect _useBtnRect74;

        static Texture2D _padCircleTex74, _padKnobTex74;

        bool ShowMobileTouchHud74
        {
            get
            {
                if (_mobileHudOverride74) return _mobileHudForceOn74;
                if (Application.isMobilePlatform || _mobileTouchEverSeen74) return true;
#if ENABLE_INPUT_SYSTEM
                if (Touchscreen.current != null && Touchscreen.current.enabled) return true;
#endif
                return false;
            }
        }

        static Texture2D MakeCircleTex74(int size, Color fill, Color ring)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half, dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 1f) px[y * size + x] = Color.clear;
                    else if (d > 0.88f) px[y * size + x] = ring;
                    else px[y * size + x] = fill;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        void UpdateMobileTouch74(float dt)
        {
            _mobileMove74 = Vector2.zero;
            _mobileRun74 = false;
            _mobileJumpPressed74 = false;
            bool interactNow = false;

#if ENABLE_INPUT_SYSTEM
            var ts = Touchscreen.current;
            if (ts != null)
            {
                float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;
                float scale = Screen.width / Mathf.Max(1f, vw);
                Vector2 joyCenter = _joyRect74.width > 10f ? _joyRect74.center : new Vector2(106f, vh - 106f);
                float joyRadius = _joyRect74.width > 10f ? _joyRect74.width * 0.45f : 64f;

                var touches = ts.touches;
                bool joyStillDown = false;
                bool lookStillDown = false;

                for (int i = 0; i < touches.Count; i++)
                {
                    var tc = touches[i];
                    if (!tc.press.isPressed) continue;
                    _mobileTouchEverSeen74 = true;
                    int id = tc.touchId.ReadValue();
                    Vector2 sp = tc.position.ReadValue();
                    Vector2 guiPos = new Vector2(sp.x / Mathf.Max(0.01f, scale), (Screen.height - sp.y) / Mathf.Max(0.01f, scale));

                    // Holdable Interact ("Use") button detection via touch
                    if (_useBtnRect74.width > 1f && _useBtnRect74.Contains(guiPos))
                    {
                        interactNow = true;
                        continue;
                    }

                    // Left virtual joystick tracking
                    if (_joyTouchId74 == id || (_joyTouchId74 < 0 && ShowMobileTouchHud74 && Vector2.Distance(guiPos, joyCenter) <= joyRadius * 1.45f))
                    {
                        _joyTouchId74 = id;
                        joyStillDown = true;
                        Vector2 off = guiPos - joyCenter;
                        float mag = off.magnitude;
                        Vector2 clamped = mag > joyRadius ? off * (joyRadius / mag) : off;
                        _joyKnob74 = clamped;
                        Vector2 norm = clamped / Mathf.Max(1f, joyRadius);
                        // GUI Y is downward, forward movement is +Y
                        _mobileMove74 = new Vector2(norm.x, -norm.y);
                        if (_mobileMove74.magnitude > 0.85f) _mobileRun74 = true;
                        continue;
                    }

                    // Right-side touch camera look (outside buttons)
                    if (_lookTouchId74 == id || (_lookTouchId74 < 0 && guiPos.x > vw * 0.35f && !IsOverMobileActionButton74(guiPos)))
                    {
                        if (_lookTouchId74 == id)
                        {
                            Vector2 d = sp - _lookPrevPos74;
                            if (_target != null && d.sqrMagnitude < 40000f)
                            {
                                Vector3 up = _target.Position.normalized;
                                _camFwd = SphericalMath.ProjectTangent(Quaternion.AngleAxis(d.x * 0.28f, up) * _camFwd, up, _camFwd);
                                _pitch = Mathf.Clamp(_pitch - d.y * 0.22f, -20f, 70f);
                            }
                        }
                        _lookTouchId74 = id;
                        _lookPrevPos74 = sp;
                        lookStillDown = true;
                    }
                }
                if (!joyStillDown) { _joyTouchId74 = -1; _joyKnob74 = Vector2.zero; }
                if (!lookStillDown) _lookTouchId74 = -1;
            }
#endif
            _mobileInteractPressed74 = interactNow && !_mobileInteractPrev74;
            _mobileInteractHeld74 = interactNow;
            _mobileInteractPrev74 = interactNow;
        }

        bool IsOverMobileActionButton74(Vector2 guiPos)
        {
            for (int i = 0; i < _hudRects.Count; i++)
                if (_hudRects[i].Contains(guiPos)) return true;
            return false;
        }

        void DrawMobileTouchHud74(float vw, float vh)
        {
            // Stage 81: never show the Touchpad button on Desktop (Windows/macOS/Linux)!
#if !UNITY_ANDROID && !UNITY_IOS
            if (!Application.isMobilePlatform)
            {
                _joyRect74 = Rect.zero;
                _useBtnRect74 = Rect.zero;
                return;
            }
#endif
            // Compact toggle button at top-right so mobile/tablet users can enable or hide the virtual pad
            Rect toggleRect = new Rect(vw - 148f, 58f, 134f, 28f);
            _hudRects.Add(toggleRect);
            if (GUI.Button(toggleRect, ShowMobileTouchHud74 ? Loc.T("Тачпад: Увімк.", "Touchpad: On") : Loc.T("Тачпад: Вимк.", "Touchpad: Off"), UiStyles.Button))
            {
                _mobileHudOverride74 = true;
                _mobileHudForceOn74 = !ShowMobileTouchHud74;
            }

            if (!ShowMobileTouchHud74)
            {
                _joyRect74 = Rect.zero;
                _useBtnRect74 = Rect.zero;
                return;
            }

            if (_padCircleTex74 == null)
            {
                _padCircleTex74 = MakeCircleTex74(96, new Color(0.06f, 0.09f, 0.16f, 0.56f), new Color(0.92f, 0.78f, 0.40f, 0.75f));
                _padKnobTex74 = MakeCircleTex74(64, new Color(0.95f, 0.82f, 0.44f, 0.86f), new Color(1f, 0.96f, 0.82f, 0.95f));
            }

            // 1. Left-bottom virtual thumbstick (Touchpad)
            const float padSize = 152f;
            _joyRect74 = new Rect(26f, vh - padSize - 26f, padSize, padSize);
            _hudRects.Add(_joyRect74);
            GUI.DrawTexture(_joyRect74, _padCircleTex74);
            const float knobSize = 54f;
            Vector2 kc = _joyRect74.center + _joyKnob74;
            GUI.DrawTexture(new Rect(kc.x - knobSize * 0.5f, kc.y - knobSize * 0.5f, knobSize, knobSize), _padKnobTex74);

            // 2. Right-bottom thumb-friendly action buttons
            float rx = vw - 104f;
            float by = vh - 86f;

            // Primary Interact / Use button (large, holdable via touch or click)
            _useBtnRect74 = new Rect(rx - 14f, by - 14f, 92f, 68f);
            _hudRects.Add(_useBtnRect74);
            if (GUI.RepeatButton(_useBtnRect74, Loc.T("Дія\n(утрим.)", "Use\n(hold)"), UiStyles.ButtonActive))
            {
                if (!_mobileInteractHeld74) _mobileInteractPressed74 = true;
                _mobileInteractHeld74 = true;
            }

            // Jump button
            Rect jumpRect = new Rect(rx - 108f, by, 84f, 52f);
            _hudRects.Add(jumpRect);
            if (GUI.Button(jumpRect, Loc.T("Стрибок", "Jump"), UiStyles.Button))
                _mobileJumpPressed74 = true;

            // Attack button
            Rect atkRect = new Rect(rx - 108f, by - 62f, 84f, 52f);
            _hudRects.Add(atkRect);
            if (GUI.Button(atkRect, Loc.T("Удар", "Attack"), UiStyles.Button))
                _menuPending = AvatarStrike;

            // Actions (Social) & Miracles buttons
            Rect actRect = new Rect(rx - 14f, by - 78f, 92f, 46f);
            _hudRects.Add(actRect);
            if (GUI.Button(actRect, Loc.T("Дії", "Actions"), UiStyles.Button))
                _menuPending = () => { _menuOpen = !_menuOpen; if (_menuOpen) _miracleMenu = false; };

            Rect mirRect = new Rect(rx - 14f, by - 132f, 92f, 46f);
            _hudRects.Add(mirRect);
            if (GUI.Button(mirRect, Loc.T("Чудеса", "Miracles"), UiStyles.Button))
                _menuPending = () => { _miracleMenu = !_miracleMenu; if (_miracleMenu) _menuOpen = false; };

            // Exit Possession button (top-right below toggle)
            Rect exitRect = new Rect(vw - 148f, 92f, 134f, 34f);
            _hudRects.Add(exitRect);
            if (GUI.Button(exitRect, Loc.T("Вийти (Esc)", "Exit (Esc)"), UiStyles.Button))
                _menuPending = Exit;
        }
    }
}
