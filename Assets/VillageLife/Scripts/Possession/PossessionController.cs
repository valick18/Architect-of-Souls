using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using VillageLife.Buildings;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Interaction;
using VillageLife.Jobs;
using VillageLife.Settlements;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Possession
{
    /// <summary>
    /// Possession: the god enters a villager's body (G on the selected villager or "Вселитися" in the context menu)
    /// and walks around in a third-person over-the-shoulder view. WASD moves relative to the camera yaw on the
    /// tangent plane, Shift runs, Space jumps, RMB + mouse orbits, the wheel zooms, R interacts with the nearest
    /// tree / bush / fishing spot / water / stock point / building site / villager. G or Esc leaves the body.
    /// The brain keeps updating the needs (VillagerBrain skips possessed villagers after NeedsModel.Update).
    /// </summary>
    public sealed partial class PossessionController : MonoBehaviour
    {
        public const float InteractRange = 2.5f;
        public const float MinZoom = 2.5f, MaxZoom = 12f;
        const float StockRange = 3f;
        const float JumpVelocity = 4.2f, Gravity = 13f;

        public static PossessionController Instance { get; private set; }

        SettlementManager _settlements;
        Planet _planet;
        PlanetCamera _camera;
        InteractionController _interaction;
        SimulationClock _clock;

        VillagerData _target;
        VillagerView _view;
        Vector3 _camFwd = Vector3.forward;          // smoothed camera yaw: tangent vector at the villager's position
        Vector3 _camFwdTarget = Vector3.forward;    // Stage 82: target yaw driven by mouse input
        float _pitch = 18f, _pitchTarget = 18f, _zoom = 5f, _zoomTarget = 5f;
        float _shoulderRightCur82 = 0.48f, _shoulderUpCur82 = 0.12f;
        Vector3 _camPos, _smoothFeet82;
        Quaternion _camRotCur82 = Quaternion.identity;
        bool _camInit;
        float _jumpHeight, _jumpVel;
        float _workTimer, _actionHold;
        Vector3 _lastDir;
        readonly RaycastHit[] _hits = new RaycastHit[16];
        static readonly MethodInfo CompletedMethod =
            typeof(SettlementManager).GetMethod("OnBuildingCompleted", BindingFlags.Instance | BindingFlags.NonPublic);

        // current interaction target (refreshed every frame)
        enum TargetKind { None, Node, Water, Stock, Site, Villager, Animal, Corpse, Fire, Building67 }   // Stage 14 + 67: all usable village buildings!
        TargetKind _kind;
        ResourceNode _node;
        BuildingData _site;
        BuildingData _usableBuilding67;
        VillagerData _other;
        CorpseRecord _corpse;          // Stage 14: a body in reach
        SettlementData _corpseOwner;
        BuildingData _fireBuilding;    // Stage 14: a burning building in reach
        Vector3 _targetDir;
        string _prompt;
        string _flash;
        float _flashUntil;

        GUIStyle _promptStyle, _hintStyle;

        public bool IsActive => _target != null;
        public VillagerData Target => _target;

        public void Init(SettlementManager settlements, Planet planet, PlanetCamera camera, InteractionController interaction, SimulationClock clock)
        {
            Instance = this;
            _settlements = settlements;
            _planet = planet;
            _camera = camera;
            _interaction = interaction;
            _clock = clock;
            _settlements.VillagerRemoved += OnVillagerRemoved;
        }

        void OnDestroy()
        {
            if (_settlements != null) _settlements.VillagerRemoved -= OnVillagerRemoved;
            if (Instance == this) Instance = null;
        }

        void OnVillagerRemoved(VillagerData v)
        {
            if (_target == null || v != _target) return;
            Notifications.Post("Тіло " + v.FirstName + " загинуло — ваш дух повертається на небеса");
            Exit();
        }

        // ---------------------------------------------------------------- enter / exit

        public void Enter(VillagerData v)
        {
            if (v == null || !v.Alive || _settlements == null || _camera == null) return;
            if (v == _target) return;
            if (v.Carried) { Notifications.Post(v.FirstName + ": спершу опустіть людину на землю"); return; }
            var view = _settlements.GetView(v.Id);
            if (view == null) { Notifications.Post(v.FirstName + ": тіло зараз недоступне"); return; }
            if (_target != null) Exit();

            _settlements.Stop(v);   // releases the brain's reservations (node workers, builders, orders)
            _target = v;
            _view = view;
            v.Possessed = true;
            v.Destination = v.Position;
            v.PreviousPosition = v.Position;
            v.Phase = ActionPhase.Performing;
            v.Action = ActionType.Idle;
            v.HasLookAt = false;
            v.TargetNodeId = -1;
            v.Delivering = false;

            if (_interaction != null) _interaction.Select(null);
            if (ContextMenuPanel.Instance != null) ContextMenuPanel.Instance.Close();
            _camera.ExternalControl = true;
            _camera.StopFollowing();

            Vector3 up = v.Position.normalized;
            _camFwd = _camFwdTarget = SphericalMath.ProjectTangent(view.transform.forward, up, _camera.transform.forward);
            _pitch = _pitchTarget = 18f;
            _zoom = _zoomTarget = 5f;
            _shoulderRightCur82 = 0.48f;
            _shoulderUpCur82 = 0.12f;
            _camInit = false;
            _jumpHeight = _jumpVel = 0f;
            _workTimer = 0f;
            _lastDir = up;

            _planet.TryGetGround(up, out var ground, out _);
            DivineEffect.Beam(ground, up, new Color(1f, 0.92f, 0.6f, 0.85f), 1.6f, 40f, 1.8f);
            Notifications.Post("Ви вселилися в тіло: " + v.FullName);
        }

        public void Exit()
        {
            var v = _target;
            if (v == null) return;
            ReleaseAllBrawlers();
            HideAura();
            _menuPending = null;
            if (v.Alive && _planet.Data.IsWater(v.Position))
            {
                Vector3 shore = FindShore(v.Position);
                v.Position = v.PreviousPosition = v.Destination = shore;
            }
            _inWater = _swimMoving = _combatMode82 = _cursorFreeToggle82 = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _target = null;
            var view = _view;
            _view = null;
            if (view != null) view.ArmedForFight = false;   // Stage 25
            v.Possessed = false;
            v.HasLookAt = false;
            if (v.Alive)
            {
                // nothing was reserved through the brain while possessed: clear the ids so Release does not touch counters
                v.TargetNodeId = -1;
                v.TargetBuildingId = -1;
                v.PartnerId = -1;
                v.BuildStep = 0;
                v.Delivering = false;
                v.PreviousPosition = v.Position;
                v.Destination = v.Position;
                v.Phase = ActionPhase.Performing;
                v.Action = ActionType.Idle;
                _settlements.Stop(v);   // the brain restarts from a clean state (carried goods go to the stock)
                _planet.TryGetGround(v.Position, out var ground, out _);
                DivineEffect.Beam(ground, v.Position.normalized, new Color(1f, 0.92f, 0.6f, 0.6f), 1.2f, 40f, 1.4f);
            }
            if (_camera != null)
            {
                _camera.ResumeFrom(v.Position, _camera.SettlementAltitude * 0.6f);
                if (v.Alive && view != null)
                {
                    if (_interaction != null) _interaction.Select(view);
                    _camera.FocusOn(v.Position, _camera.SettlementAltitude * 0.6f, view.transform);
                }
            }
            _kind = TargetKind.None;
            _prompt = null;
        }

        // ---------------------------------------------------------------- per frame

        void Update()
        {
            if (_settlements == null || _planet == null) return;
            if (_target == null)
            {
                if (_interaction != null && _interaction.Mode == InteractionMode.Normal && InputService.Pressed(GameAction.Possess))
                {
                    var sel = _interaction.Selected;
                    if (sel != null && sel.Data != null) Enter(sel.Data);
                }
                return;
            }
            if (!_target.Alive)
            {
                Notifications.Post("Тіло " + _target.FirstName + " загинуло — ваш дух повертається на небеса");
                Exit();
                return;
            }
            if (_settlements.GetVillager(_target.Id) != _target) { Exit(); return; }   // e.g. a save was loaded
            if (_view == null)
            {
                _view = _settlements.GetView(_target.Id);
                if (_view == null) { Exit(); return; }
            }
            if (InputService.Pressed(GameAction.Possess) || InputService.Pressed(GameAction.Cancel)) { Exit(); return; }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _target.Carried = false;
            UpdateMobileTouch74(dt);
            HandleLook(dt);
            bool moving = HandleMovement(dt);
            FindTarget();
            HandleInteract(dt, moving);
            HandleSocial();
            if (_target == null) return;
            TickSwim(dt);
            if (_target == null || !_target.Alive) return;
            TickCombat(dt);
            if (_target == null) return;
            HandleMenuKey();
            HandleMiracleKeys();   // Stage 12
            if (_menuPending != null) { var a = _menuPending; _menuPending = null; a(); }
        }

        /// <summary>A menu button pressed in OnGUI runs here (never in the middle of an IMGUI pass).</summary>
        System.Action _menuPending;

        // ---------------------------------------------------------------- Stage 8: X attack, Z prank, V romance

        void HandleSocial()
        {
            // Stage 82 (report 095918): X toggles Combat Mode ON/OFF; LMB fires / strikes while in Combat Mode!
            if (InputService.Pressed(GameAction.Attack))
            {
                _combatMode82 = !_combatMode82;
                Flash(_combatMode82
                    ? Loc.T("Бойовий режим УВІМК (ЛКМ — вогонь/удар, X — вийти)", "Combat mode ON (LMB — fire/strike, X — exit)")
                    : Loc.T("Бойовий режим ВИМК", "Combat mode OFF"));
                return;
            }
            if (_combatMode82 && LeftPressed() && !UiBlocker.IsPointerOverUi)
            {
                AvatarStrike();
                return;
            }
            bool prank = InputService.Pressed(GameAction.Prank);
            bool romance = InputService.Pressed(GameAction.Romance);
            if (!prank && !romance) return;
            if (_kind != TargetKind.Villager || _other == null)
            {
                Flash("Підійдіть ближче до людини");
                return;
            }
            var o = _other;
            string msg;
            if (prank)
            {
                if (_settlements.GodAvatarPrank(_target, o, out msg))
                    PrankGestures(o, _settlements.LastAvatarPrank, _settlements.LastAvatarPrankAngry);   // Stage 12
                Perform(ActionType.Celebrate);
                _actionHold = 1.2f;
            }
            else
            {
                _settlements.GodAvatarRomance(_target, o, out msg);
                RomanceGestures(o, _settlements.LastAvatarRomance);   // Stage 12
                Perform(ActionType.Socialize);
                _actionHold = 1.4f;
            }
            if (!string.IsNullOrEmpty(msg)) Flash(msg);
        }

        bool _cursorFreeToggle82;

        static bool AltPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && (Keyboard.current.leftAltKey.wasPressedThisFrame || Keyboard.current.rightAltKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.LeftAlt) || Input.GetKeyDown(KeyCode.RightAlt);
#endif
        }

        void OnDisable()
        {
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        static bool LeftPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        static bool RightHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.rightButton.isPressed;
#else
            return Input.GetMouseButton(1);
#endif
        }

        void HandleLook(float dt)
        {
            Vector3 up = _target.Position.normalized;
            _camFwdTarget = SphericalMath.ProjectTangent(_camFwdTarget, up, _view.transform.forward);
            _camFwd = SphericalMath.ProjectTangent(_camFwd, up, _camFwdTarget);
            bool overUi = UiBlocker.IsPointerOverUi;
            // Stage 82: free mouse-look in Possession mode without holding RMB! Press Alt once to toggle free-cursor + RMB-drag mode.
            if (AltPressed())
            {
                _cursorFreeToggle82 = !_cursorFreeToggle82;
                Flash(_cursorFreeToggle82
                    ? Loc.T("Курсор вільний (ПКМ — крутити камеру, Alt — назад)", "Cursor free (hold RMB to rotate camera, Alt to lock)")
                    : Loc.T("Вільна камера мишею (Alt — показати курсор)", "Free mouse-look (Alt to show cursor)"));
            }
            bool freeCursor = _menuOpen || MainMenuPanel.IsBlocking || _cursorFreeToggle82;
            if (freeCursor)
            {
                if (Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
                if (RightHeld())
                {
                    Vector2 d = InputService.PointerDelta;
                    float dx = Mathf.Clamp(d.x, -80f, 80f);
                    float dy = Mathf.Clamp(d.y, -80f, 80f);
                    _camFwdTarget = SphericalMath.ProjectTangent(Quaternion.AngleAxis(dx * 0.25f, up) * _camFwdTarget, up, _camFwdTarget);
                    _pitchTarget = Mathf.Clamp(_pitchTarget - dy * 0.2f, -20f, 70f);
                }
            }
            else
            {
                if (Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
                Vector2 d = InputService.PointerDelta;
                if (d.sqrMagnitude > 1e-6f)
                {
                    float dx = Mathf.Clamp(d.x, -80f, 80f);
                    float dy = Mathf.Clamp(d.y, -80f, 80f);
                    _camFwdTarget = SphericalMath.ProjectTangent(Quaternion.AngleAxis(dx * 0.22f, up) * _camFwdTarget, up, _camFwdTarget);
                    _pitchTarget = Mathf.Clamp(_pitchTarget - dy * 0.18f, -20f, 70f);
                }
            }
            // Stage 82: balanced responsive damping — silky smooth rotation without sluggish "jelly" lag
            float lookT = MathUtil.Damp(20f, dt);
            _camFwd = SphericalMath.ProjectTangent(Vector3.Slerp(_camFwd, _camFwdTarget, lookT), up, _camFwdTarget);
            _pitch = Mathf.Lerp(_pitch, _pitchTarget, lookT);

            // In Combat Mode, smoothly orient the villager toward the camera aim direction so weapon aligns with crosshair
            if (_combatMode82 && _target != null)
            {
                _target.HasLookAt = true;
                _target.LookAt = (_target.Position + _camFwd * (12f / _planet.Data.Radius)).normalized;
            }
            if (!overUi)
            {
                float s = InputService.Scroll;
                if (Mathf.Abs(s) > 0.01f) _zoomTarget = Mathf.Clamp(_zoomTarget * Mathf.Pow(0.85f, s), MinZoom, MaxZoom);
            }
            _zoom = Mathf.Lerp(_zoom, _zoomTarget, MathUtil.Damp(10f, dt));
        }

        /// <summary>WASD on the tangent plane relative to the camera yaw. Returns true while walking.</summary>
        bool HandleMovement(float dt)
        {
            var v = _target;
            Vector3 up = v.Position.normalized;
            var sp = SpeciesRegistry.Get(v.SpeciesId);

            // jump (Space = the Pause key; or Mobile Jump button)
            if ((InputService.Pressed(GameAction.Pause) || _mobileJumpPressed74) && _jumpHeight <= 0f && !Deep(up)) _jumpVel = JumpVelocity;
            if (_jumpHeight > 0f || _jumpVel > 0f)
            {
                _jumpVel -= Gravity * dt;
                _jumpHeight += _jumpVel * dt;
                if (_jumpHeight <= 0f) { _jumpHeight = 0f; _jumpVel = 0f; }
            }

            Vector2 input = _mobileMove74;
            if (InputService.Held(GameAction.MoveForward)) input.y += 1f;
            if (InputService.Held(GameAction.MoveBack)) input.y -= 1f;
            if (InputService.Held(GameAction.MoveRight)) input.x += 1f;
            if (InputService.Held(GameAction.MoveLeft)) input.x -= 1f;
            if (input.sqrMagnitude < 0.01f)
            {
                _swimMoving = false;
                v.PreviousPosition = v.Position;
                if (v.Phase == ActionPhase.Moving) { v.Phase = ActionPhase.Performing; v.Action = ActionType.Idle; }
                return false;
            }
            if (input.sqrMagnitude > 1f) input.Normalize();
            bool run = InputService.Held(GameAction.FastMove) || _mobileRun74;
            Vector3 fwd = _camFwd;
            Vector3 right = Vector3.Cross(up, fwd);
            var pd = _planet.Data;
            bool swimming = Deep(up);   // Stage 24: shallow shore water is waded, not swum
            float speed = Mathf.Max(0.3f, sp.WalkSpeed) * 3.2f * VillagerBrain.SpeedFactor(v, sp) *
                          (v.Mounted67 ? 1.85f : 1f) *
                          (run ? (swimming ? 1.3f : 1.9f) : 1f) * (v.Need(NeedType.Rest) < 15f ? 0.7f : 1f) *
                          (swimming ? 0.5f : 1f) * (_blocking ? 0.5f : 1f);
            float angle = speed * dt / _planet.Data.Radius;
            Vector3 move = right * input.x + fwd * input.y;
            Vector3 next = SphericalMath.Rotate(up, move.normalized, angle);
            // Stage 9: water is no longer a wall (you swim), and people, buildings, trees and animals block the way
            next = ResolveCollisions(up, next);
            if (!swimming && Deep(next) && !_inWater) Flash("Ви заходите у воду й пливете (сили витрачаються, Shift: швидше)");
            _swimMoving = Deep(next);
            next.Normalize();
            v.Position = v.PreviousPosition = v.Destination = next;
            CarryBabies28(v, next);   // Stage 28: the baby in her sling goes along (also while the simulation is paused)
            v.Phase = ActionPhase.Moving;
            v.Action = ActionType.Wander;
            v.HasLookAt = false;
            _actionHold = 0f;
            _workTimer = 0f;
            if (run) v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) - dt * 0.25f);
            return true;
        }

        /// <summary>Stage 28 + 89: only real infants stay with the possessed carrier; grown children immediately detach.</summary>
        void CarryBabies28(VillagerData carrier, Vector3 at)
        {
            var all = _settlements.Villagers;
            for (int i = 0; i < all.Count; i++)
            {
                var b = all[i];
                if (b == null || b == carrier || !b.Alive || b.CarrierId != carrier.Id) continue;
                var bsp = SpeciesRegistry.Get(b.SpeciesId);
                if (bsp == null || !bsp.IsInfant(b.AgeYears))
                {
                    b.CarrierId = -1;
                    continue;
                }
                b.Position = b.PreviousPosition = b.Destination = at;
            }
        }

        void LateUpdate()
        {
            if (_target == null || _view == null || _camera == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Vector3 c = _planet.Center;
            Vector3 feet = _view.transform.position;
            Vector3 up = (feet - c).normalized;
            if (_jumpHeight > 0f)
            {
                feet += up * _jumpHeight;
                _view.transform.position = feet;   // VillagerView re-grounds it next Update, so the offset never accumulates
            }

            var sp = SpeciesRegistry.Get(_target.SpeciesId);
            var stage = sp.StageOf(_target.AgeYears);
            float h = 1.55f * sp.BodyScale * (stage == LifeStage.Child ? 0.6f : stage == LifeStage.Teen ? 0.85f : 1f);
            if (Deep(_target.Position))
            {
                feet = SwimPose(c, up, h);
                _jumpHeight = 0f;
            }
            _camFwd = SphericalMath.ProjectTangent(_camFwd, up, _view.transform.forward);
            Vector3 right = Vector3.Cross(up, _camFwd);

            // Stage 82: smooth radial (vertical) feet tracking to eliminate micro-jitters on uneven terrain
            if (!_camInit)
            {
                _smoothFeet82 = feet;
            }
            else
            {
                float prevRad = (_smoothFeet82 - c).magnitude;
                float curRad = (feet - c).magnitude;
                float smoothRad = Mathf.Lerp(prevRad, curRad, MathUtil.Damp(16f, dt));
                _smoothFeet82 = c + up * smoothRad;
            }

            float zoomScale = Mathf.Clamp(_zoom / 5f, 0.65f, 1.35f);
            // Stage 82: smooth over-the-right-shoulder transition when toggling Combat Mode (X)
            float targetRight = _combatMode82 ? 0.72f : 0.48f;
            float targetUp = _combatMode82 ? 0.24f : 0.12f;
            float shT = MathUtil.Damp(10f, dt);
            _shoulderRightCur82 = Mathf.Lerp(_shoulderRightCur82, targetRight, shT);
            _shoulderUpCur82 = Mathf.Lerp(_shoulderUpCur82, targetUp, shT);

            Vector3 head = _smoothFeet82 + up * h;
            Vector3 pivot = head + right * (_shoulderRightCur82 * zoomScale) + up * _shoulderUpCur82;
            float p = _pitch * Mathf.Deg2Rad;
            Vector3 back = (-_camFwd * Mathf.Cos(p) + up * Mathf.Sin(p)).normalized;

            // no clipping into the terrain: ray from the head to the wanted camera position
            float dist = _zoom;
            float hit = CastTerrain(head, (pivot + back * dist - head).normalized, (pivot + back * dist - head).magnitude + 0.3f);
            float full = (pivot + back * dist - head).magnitude;
            if (hit < full + 0.3f) dist = Mathf.Max(0.4f, dist * Mathf.Clamp01((hit - 0.3f) / Mathf.Max(full, 0.01f)));
            // Stage 12: nor into houses (the walls were seen from inside and looked transparent)
            {
                Vector3 camDir = (pivot + back * dist - head);
                float camLen = camDir.magnitude;
                if (camLen > 0.01f)
                {
                    float hb = CastBuildings(head, camDir / camLen, camLen + 0.4f);
                    if (hb < camLen + 0.4f) dist = Mathf.Max(0.45f, dist * Mathf.Clamp01((hb - 0.4f) / camLen));
                }
            }
            Vector3 desired = pivot + back * dist;
            Vector3 radial = desired - c;
            float minR = _planet.Data.SurfaceRadius(radial.normalized) + 0.35f;
            if (radial.magnitude < minR) desired = c + radial.normalized * minR;

            Vector3 offset = desired - pivot;
            Vector3 current = _camInit ? _camPos - pivot : offset;
            if (offset.magnitude < current.magnitude) current = current.normalized * offset.magnitude;   // pull in at once
            current = Vector3.Slerp(current, offset, MathUtil.Damp(14f, dt));
            _camPos = pivot + current;

            var t = _camera.transform;
            Vector3 aimDir = (_camFwd * Mathf.Cos(p) - up * Mathf.Sin(p)).normalized;
            Vector3 lookAt = pivot + aimDir * 12f;
            Vector3 look = lookAt - _camPos;
            t.position = _camPos;
            if (look.sqrMagnitude > 1e-6f)
            {
                Quaternion desiredRot = Quaternion.LookRotation(look.normalized, up);
                _camRotCur82 = _camInit ? Quaternion.Slerp(_camRotCur82, desiredRot, MathUtil.Damp(22f, dt)) : desiredRot;
                t.rotation = _camRotCur82;
            }
            _camInit = true;
            var cam = _camera.Cam;
            if (cam != null)
            {
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = _planet.Data.Radius * 2.2f + 50f;
            }
            UpdateAura();
        }

        /// <summary>Stage 12: distance along the ray to the first building wall / roof (upright cylinders), or maxDist.</summary>
        float CastBuildings(Vector3 from, Vector3 dir, float maxDist)
        {
            float best = maxDist;
            float R = _planet.Data.Radius;
            Vector3 me = _target.Position;
            foreach (var s in _settlements.Settlements)
            {
                if (SphericalMath.ArcDistance(s.Center, me, R) > s.Radius * 4f + 40f) continue;
                foreach (var b in s.Buildings)
                {
                    if (b == null || b.Type == BuildingType.Farm) continue;
                    if (SphericalMath.ArcDistance(b.Position, me, R) > 30f) continue;
                    float rad = BuildingCatalog.Footprint(b.Type) * (b.Type == BuildingType.Pen ? 1f : 0.8f);
                    float height = b.Type == BuildingType.Watchtower ? 7.5f : b.Type == BuildingType.Pen ? 1.4f : b.Type == BuildingType.Well ? 2.2f : 5.2f;
                    if (SphericalMath.ArcDistance(b.Position, me, R) < rad * 0.9f) continue;   // standing inside it: ignore
                    Vector3 axis = b.Position.normalized;
                    _planet.TryGetGround(axis, out var basePt, out _);
                    Vector3 o = from - basePt;
                    Vector3 op = o - axis * Vector3.Dot(o, axis);
                    Vector3 dp = dir - axis * Vector3.Dot(dir, axis);
                    float a = Vector3.Dot(dp, dp), bq = 2f * Vector3.Dot(op, dp), c = Vector3.Dot(op, op) - rad * rad;
                    if (a < 1e-6f) continue;
                    float disc = bq * bq - 4f * a * c;
                    if (disc < 0f) continue;
                    float sq = Mathf.Sqrt(disc);
                    float t0 = (-bq - sq) / (2f * a), t1 = (-bq + sq) / (2f * a);
                    float t = t0 > 0f ? t0 : (t1 > 0f && c < 0f ? 0f : -1f);
                    if (t < 0f || t >= best) continue;
                    float hAt = Vector3.Dot(o + dir * t, axis);
                    if (hAt < -0.5f || hAt > height) continue;
                    best = t;
                }
            }
            return best;
        }

        float CastTerrain(Vector3 from, Vector3 dir, float maxDist)
        {
            if (dir.sqrMagnitude < 1e-6f) return maxDist;
            int n = Physics.RaycastNonAlloc(from, dir, _hits, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = maxDist;
            for (int i = 0; i < n; i++)
            {
                if (_hits[i].distance >= best) continue;
                if (_hits[i].collider != null && _hits[i].collider.GetComponentInParent<PlanetChunk>() != null) best = _hits[i].distance;
            }
            return best;
        }

        // ---------------------------------------------------------------- Stage 13: HUD area

        /// <summary>True while the god walks in a human body (the HUD is shown).</summary>
        public bool HudActive => _target != null;
        /// <summary>Lowest y of the HUD at the top of the screen (news lines start below it).</summary>
        public float TopHudBottom { get; private set; } = 52f;

        readonly List<Rect> _hudRects = new List<Rect>();
        HudArea _hudArea;

        /// <summary>The possession HUD as a UI area: news lines, speech bubbles and floating texts keep out of it.</summary>
        sealed class HudArea : IUiPanel
        {
            readonly PossessionController _owner;
            public HudArea(PossessionController owner) => _owner = owner;
            public bool ContainsPointer(Vector2 p)
            {
                if (_owner == null || !_owner.HudActive) return false;
                var list = _owner._hudRects;
                for (int i = 0; i < list.Count; i++) if (list[i].Contains(p)) return true;
                return false;
            }
        }

        void Flash(string text)
        {
            _flash = text;
            _flashUntil = Time.unscaledTime + 2.2f;
        }

        // ---------------------------------------------------------------- interaction target

        static int Capacity(ResourceType t)
        {
            var def = ProfessionCatalog.ForResource(t);
            return def != null ? Mathf.Max(1, def.CarryCapacity) : 3;
        }

        string CarryText(VillagerData v) =>
            v.CarryAmount > 0f ? ResourceInfo.GetName(v.CarryType) + " ×" + Mathf.RoundToInt(v.CarryAmount) : null;

        /// <summary>Stage 13: the current target keeps this much extra reach, so people walking past do not steal it.</summary>
        const float TargetStick = 0.9f;

        void FindTarget()
        {
            var prevKind = _kind;
            var prevOther = _other;
            var prevAnimal = _animal;
            var prevNode = _node;
            var prevSite = _site;
            _kind = TargetKind.None;
            _node = null; _site = null; _usableBuilding67 = null; _other = null;
            _prompt = null;
            var v = _target;
            var rt = _settlements.GetRuntime(v.SettlementId);
            float R = _planet.Data.Radius;
            Vector3 pos = v.Position;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            bool child = sp.StageOf(v.AgeYears) == LifeStage.Child;
            float best = float.MaxValue;
            // Stage 13: while the interaction window is open the person in it stays the target
            if (_menuOpen && prevKind == TargetKind.Villager && prevOther != null && prevOther.Alive && !prevOther.Carried && !prevOther.InArms &&
                SphericalMath.ArcDistance(pos, prevOther.Position, R) < InteractRange * 2.2f)
            {
                _kind = TargetKind.Villager;
                _other = prevOther;
                _targetDir = prevOther.Position;
                _animal = null;
                _prompt = BuildPrompt(v, rt, child);
                return;
            }

            var all = _settlements.Villagers;
            for (int i = 0; i < all.Count; i++)
            {
                var o = all[i];
                // Stage 28: not her own baby in the sling. Stage 29: no baby in ANYONE's arms: it stands exactly where its carrier
                // stands, so it won the tie (or kept the target by TargetStick) and blows aimed at the adult went to the child,
                // where GodAvatarAttack refuses them («Рука не піднімається на дитину»). The carrier is the target.
                if (o == v || o == null || !o.Alive || o.Carried || o.InArms) continue;
                float d = SphericalMath.ArcDistance(pos, o.Position, R);
                if (prevKind == TargetKind.Villager && o == prevOther) d -= TargetStick;
                if (d < InteractRange && d < best) { best = d; _kind = TargetKind.Villager; _other = o; _targetDir = o.Position; }
            }
            _animal = null;
            var am = VillageLife.Animals.AnimalManager.Instance;
            if (am != null)
            {
                var animals = am.Animals;
                for (int i = 0; i < animals.Count; i++)
                {
                    var a = animals[i];
                    if (a == null || !a.Alive) continue;
                    float d = SphericalMath.ArcDistance(pos, a.Position, R) - a.Info.Size * 0.4f;
                    if (prevKind == TargetKind.Animal && a == prevAnimal) d -= TargetStick;
                    if (d < InteractRange && d < best) { best = d; _kind = TargetKind.Animal; _animal = a; _other = null; _targetDir = a.Position; }
                }
            }
            // Stage 14: the coffin you carry, bodies, burning buildings
            _corpse = null; _corpseOwner = null; _fireBuilding = null;
            var carried = _settlements.GodCarried(v, out var carriedOwner);
            if (carried != null)
            {
                _kind = TargetKind.Corpse;
                _other = null; _animal = null; _node = null; _site = null;
                float toGrave = _settlements.GodDistanceToPlot(v, carried, carriedOwner);
                _targetDir = pos;
                _prompt = toGrave <= 2.4f ? "поховати " + carried.Name + " (утримуйте)"
                                          : "домовина на плечі: до могили " + Mathf.CeilToInt(toGrave) + " кр. · Tab: покласти";
                return;
            }
            if (!child)
            {
                var body = _settlements.NearestCorpse(pos, InteractRange + 0.6f, out var bodyOwner);
                if (body != null && !body.ByGod)
                {
                    float d = SphericalMath.ArcDistance(pos, body.Position, R) - 0.6f;
                    if (d < InteractRange && d < best) { best = d; _kind = TargetKind.Corpse; _corpse = body; _corpseOwner = bodyOwner; _other = null; _animal = null; _targetDir = body.Position; }
                }
                foreach (var s in _settlements.Settlements)
                    foreach (var b in s.Buildings)
                    {
                        if (b == null || !_settlements.IsBurning(b)) continue;
                        float d = SphericalMath.ArcDistance(pos, b.Position, R) - BuildingCatalog.Footprint(b.Type);
                        if (d < InteractRange + 0.8f && d < best) { best = d; _kind = TargetKind.Fire; _fireBuilding = b; _other = null; _animal = null; _targetDir = b.Position; }
                    }
            }
            if (rt != null && _kind != TargetKind.Fire)
            {
                foreach (var n in rt.Nodes)
                {
                    if (n == null || !n.Available) continue;
                    if (child && (n.Type == ResourceType.Wood || n.Type == ResourceType.Fish || n.Type == ResourceType.Stone)) continue;
                    float d = SphericalMath.ArcDistance(pos, n.Position, R);
                    if (n.Type == ResourceType.Fish || n.Type == ResourceType.Water) d -= 1.5f;   // spots lie off the shore
                    if ((prevKind == TargetKind.Node || prevKind == TargetKind.Water) && n == prevNode) d -= TargetStick;
                    if (d < InteractRange && d < best)
                    {
                        best = d;
                        _kind = n.Type == ResourceType.Water ? TargetKind.Water : TargetKind.Node;
                        _node = n; _other = null; _targetDir = n.Position;
                    }
                }
                if (!child)
                    foreach (var b in rt.Data.Buildings)
                    {
                        if (b == null || !b.UnderConstruction) continue;
                        float d = SphericalMath.ArcDistance(pos, b.Position, R) - BuildingCatalog.Footprint(b.Type) * 0.5f;
                        if (v.CarryAmount > 0f && v.CarryType == ResourceType.Wood && b.WoodNeeded > 0.01f) d -= 1f;
                        if (prevKind == TargetKind.Site && b == prevSite) d -= TargetStick;
                        if (d < InteractRange && d < best)
                        {
                            best = d;
                            _kind = TargetKind.Site;
                            _site = b; _node = null; _other = null; _targetDir = b.Position;
                        }
                    }
                Vector3 stock = rt.StockPoint(pos);
                float ds = SphericalMath.ArcDistance(pos, stock, R) - 0.5f;
                if (v.CarryAmount > 0f && !(v.CarryType == ResourceType.Wood && _kind == TargetKind.Site)) ds -= 1f;
                if (prevKind == TargetKind.Stock) ds -= TargetStick;
                if (ds < StockRange && ds < best)
                {
                    best = ds;
                    _kind = TargetKind.Stock;
                    _site = null; _node = null; _other = null; _usableBuilding67 = null; _targetDir = stock;
                }
                // Stage 67: ALL usable settlement buildings (Farms, Gardens, Workshops, Smithies, Mills, Bakeries, Factories, Schools, Houses)
                if (_kind == TargetKind.None || best > 1.8f)
                {
                    foreach (var b in rt.Data.Buildings)
                    {
                        if (b == null || !b.Usable || b.Burned || b.Type == BuildingType.Storehouse || b.Type == BuildingType.Watchtower) continue;
                        float d = SphericalMath.ArcDistance(pos, b.Position, R) - BuildingCatalog.Footprint(b.Type) * 0.65f;
                        if (d < InteractRange + 0.6f && d < best)
                        {
                            best = d;
                            _kind = TargetKind.Building67;
                            _usableBuilding67 = b; _site = null; _node = null; _other = null; _targetDir = b.Position;
                        }
                    }
                }
            }
            if (_kind != TargetKind.Animal) _animal = null;
            _prompt = BuildPrompt(v, rt, child);
        }

        string BuildPrompt(VillagerData v, SettlementRuntime rt, bool child)
        {
            switch (_kind)
            {
                case TargetKind.Node:
                {
                    if (v.CarryAmount > 0f && v.CarryType != _node.Type) return "спершу віднесіть на склад: " + CarryText(v);
                    if (v.CarryAmount >= Capacity(_node.Type)) return "ноша повна — віднесіть на склад";
                    string what = _node.Type == ResourceType.Wood ? (_node.Felled ? "брати колоди" : "рубати дерево") : _node.Type == ResourceType.Berries ? "збирати ягоди" :
                                  _node.Type == ResourceType.Stone ? "добувати камінь" : "ловити рибу";
                    return what + " (утримуйте)";
                }
                case TargetKind.Water: return "набрати води й напитися (утримуйте)";
                case TargetKind.Stock:
                    if (v.CarryAmount > 0f) return "віднести на склад: " + CarryText(v);
                    if (v.Need(NeedType.Food) < 90f && rt.Stock.Food >= 1f) return "поїсти зі складу";
                    if (!child && rt.Stock.Wood >= 1f && SiteNeedsWood(rt)) return "взяти деревину для будови";
                    return v.Need(NeedType.Food) < 90f ? "склад порожній — їжі немає" : "склад (ви не голодні)";
                case TargetKind.Site:
                    if (_site.WoodNeeded > 0.01f)
                        return v.CarryAmount > 0f && v.CarryType == ResourceType.Wood
                            ? "віднести деревину на будову: " + _site.Name
                            : _site.Name + ": бракує деревини " + Mathf.CeilToInt(_site.WoodNeeded) + " — візьміть її на складі";
                    return "будувати " + _site.Name + " (" + Mathf.RoundToInt(_site.Progress01 * 100f) + "%, утримуйте)";
                case TargetKind.Corpse: return _corpse != null ? "покласти " + _corpse.Name + " у домовину й нести на кладовище" : null;
                case TargetKind.Fire: return _fireBuilding != null ? "гасити пожежу: «" + _fireBuilding.Name + "» (утримуйте)" : null;
                case TargetKind.Animal:
                {
                    var info = _animal.Info;
                    string key = InputService.KeyName(GameAction.Attack);
                    if (_animal.Tame)
                    {
                        if (_animal.Kind == VillageLife.Animals.AnimalKind.Horse)
                            return v.Mounted67 ? "злізти з коня" : "сісти верхи на коня (" + key + ": вдарити)";
                        if (_animal.Produce >= 0.4f || _animal.Produce2 >= 0.4f)
                            return "зібрати продукцію (" + VillageLife.Animals.AnimalInfo.ProductName(info.Product) + ") та погладити " + info.Accusative;
                        return "погладити " + info.Accusative + " (" + key + ": вдарити)";
                    }
                    if (info.Tameable)
                        return "приручити " + info.Accusative + " (утримуйте · " + key + ": полювати)";
                    return key + ": " + (info.Dangerous ? "битися з " : "полювати на ") + info.Accusative + (info.Dangerous ? " (небезпечно!)" : "");
                }
                case TargetKind.Building67:
                {
                    if (_usableBuilding67 == null) return null;
                    var bt = _usableBuilding67.Type;
                    if (bt == BuildingType.Farm || bt == BuildingType.Garden) return "зібрати врожай: " + _usableBuilding67.Name + " (утримуйте)";
                    if (bt == BuildingType.School || bt == BuildingType.Shrine) return "вивчати науки й мудрість: " + _usableBuilding67.Name + " (утримуйте)";
                    if (bt == BuildingType.Hut || bt == BuildingType.Castle) return "перепочити в «" + _usableBuilding67.Name + "» (утримуйте)";
                    if (bt == BuildingType.Well) return "напитися води з колодязя (утримуйте)";
                    if (bt == BuildingType.Tavern) return "відпочити в корчмі (утримуйте)";
                    return "працювати у «" + _usableBuilding67.Name + "» (утримуйте)";
                }
                case TargetKind.Villager:
                {
                    var o = _other;
                    if (o.BurnMinutes > 0f) return "збити полум'я з " + o.FirstName + "!";   // Stage 14
                    var osp = SpeciesRegistry.Get(o.SpeciesId);
                    if (o.Sick && !child) return "лікувати " + o.FirstName + " (утримуйте)";
                    if (osp.StageOf(o.AgeYears) == LifeStage.Child)
                        return (o.Mood < 50f || o.Need(NeedType.Social) < 40f ? "заспокоїти дитину " : "погратися з дитиною ") + o.FirstName;
                    return "поговорити з " + o.FirstName + " (" + InputService.KeyName(GameAction.Attack) + " напасти, " +
                           InputService.KeyName(GameAction.Prank) + " пакість, " + InputService.KeyName(GameAction.Romance) + " залицятися)";
                }
            }
            return null;
        }

        static bool SiteNeedsWood(SettlementRuntime rt)
        {
            foreach (var b in rt.Data.Buildings) if (b.UnderConstruction && b.WoodNeeded > 0.01f) return true;
            return false;
        }

        // ---------------------------------------------------------------- R: act with your own hands

        void Perform(ActionType a)
        {
            var v = _target;
            v.Action = a;
            v.Phase = ActionPhase.Performing;
            v.LookAt = _targetDir;
            v.HasLookAt = true;
        }

        void HandleInteract(float dt, bool moving)
        {
            var v = _target;
            if (moving) return;
            bool pressed = InputService.Pressed(GameAction.Interact) || _mobileInteractPressed74;
            bool held = InputService.Held(GameAction.Interact) || _mobileInteractHeld74;
            if (!held && !pressed)
            {
                _workTimer = 0f;
                if (_actionHold > 0f) { _actionHold -= dt; return; }
                if (v.Action != ActionType.Idle) { v.Action = ActionType.Idle; v.HasLookAt = false; }
                v.Phase = ActionPhase.Performing;
                return;
            }
            var rt = _settlements.GetRuntime(v.SettlementId);
            if (_kind == TargetKind.None || rt == null)
            {
                if (pressed) Flash("Поруч немає нічого, з чим можна взаємодіяти");
                return;
            }
            switch (_kind)
            {
                case TargetKind.Node: WorkNode(dt, pressed); break;
                case TargetKind.Water:
                    Perform(ActionType.Drink);
                    v.SetNeed(NeedType.Water, v.Need(NeedType.Water) + dt * 25f);
                    if (pressed && v.Need(NeedType.Water) >= 99f) Flash(v.FirstName + " не хоче пити");
                    break;
                case TargetKind.Stock: if (pressed) UseStock(rt); break;
                case TargetKind.Site: WorkSite(rt, dt, pressed); break;
                case TargetKind.Villager:
                    if (_other != null && _other.BurnMinutes > 0f)   // Stage 14: beat the flames down
                    {
                        if (pressed)
                        {
                            VillagerView.Play(v.Id, Gesture.Comfort, 0f, 0f, _other.Id);
                            _settlements.ExtinguishVillager(_other, "ви збили з нього полум'я");
                            Flash("Ви збили полум'я з " + _other.FirstName);
                        }
                        break;
                    }
                    MeetVillager(dt);
                    break;
                case TargetKind.Corpse: CorpseAct(dt, pressed); break;
                case TargetKind.Fire:
                    if (_fireBuilding != null && _settlements.GodThrowWater(_fireBuilding, dt * 6f))
                    {
                        Perform(ActionType.Build);
                        var mv = VillagerView.Find(v.Id);
                        if (mv != null && mv.CurrentGesture == Gesture.None) { mv.PlayGesture(Gesture.PrankSplash); GestureFx.Splash(GroundOf(_fireBuilding.Position) + _fireBuilding.Position.normalized * 1.4f, _fireBuilding.Position.normalized, 0.4f); }
                        if (pressed) Flash("Ви хлюпаєте воду на вогонь — утримуйте");
                    }
                    else if (pressed) Flash("Пожежу вже загашено");
                    break;
                case TargetKind.Animal:
                    if (_animal != null)
                    {
                        if (_animal.Tame)
                        {
                            if (!pressed) break;
                            // Stage 67: mount/dismount tame horse!
                            if (_animal.Kind == VillageLife.Animals.AnimalKind.Horse)
                            {
                                v.Mounted67 = !v.Mounted67;
                                Flash(v.Mounted67 ? "Ви осідлали коня! Швидкість руху значно зросла" : "Ви злізли з коня");
                                break;
                            }
                            // Stage 67: collect milk / eggs / wool (herding)
                            if (_animal.Produce >= 0.4f || _animal.Produce2 >= 0.4f)
                            {
                                var am = VillageLife.Animals.AnimalManager.Instance;
                                float got = am != null ? am.CollectProduce(v.SettlementId, rt.Stock) : 0f;
                                Perform(ActionType.Herd);
                                _actionHold = 1.2f;
                                if (got > 0.1f) { Flash("Зібрано продукцію худоби (+" + got.ToString("0.0") + ") на склад!"); break; }
                            }
                            Perform(ActionType.Tame);
                            _actionHold = 1.2f;
                            VillagerView.Play(v.Id, Gesture.Pet, 0f);
                            VillageLife.Graphics.GestureFx.Hearts(GroundOf(_animal.Position) + _animal.Position.normalized * 1.1f, _animal.Position.normalized, 2, 0.5f);
                            v.Happiness = Mathf.Min(100f, v.Happiness + 2f);
                            Flash("Ви гладите " + _animal.Info.Accusative + ". Тварина задоволена");
                        }
                        else if (_animal.Info.Tameable)
                        {
                            // Stage 67 + 90: hand-tame wild tameable animal using unified 0..1 TameProgress scale!
                            Perform(ActionType.Tame);
                            _animal.TameProgress = Mathf.Clamp01(_animal.TameProgress + dt * 0.36f);
                            if (_animal.TameProgress >= 1f)
                            {
                                var am = VillageLife.Animals.AnimalManager.Instance;
                                if (am != null && am.Tame(_animal, v.SettlementId))
                                {
                                    VillageLife.Graphics.GestureFx.Hearts(GroundOf(_animal.Position) + _animal.Position.normalized * 1.2f, _animal.Position.normalized, 4, 0.5f);
                                    Flash("Ви приручили " + _animal.Info.Accusative + "! Тепер тварина належить поселенню");
                                }
                            }
                            else if (pressed) Flash("Ви приручаєте " + _animal.Info.Accusative + "... (" + Mathf.RoundToInt(_animal.TameProgress * 100f) + "%)");
                        }
                        else if (pressed) Flash("Дика тварина не підпускає. " + InputService.KeyName(GameAction.Attack) + ": напасти");
                    }
                    break;
                case TargetKind.Building67:
                    WorkUsableBuilding67(rt, dt, pressed);
                    break;
            }
        }

        /// <summary>Stage 67: lets God in a human body perform EVERY normal villager building job (farming, crafting, studying, resting, drinking at wells).</summary>
        void WorkUsableBuilding67(SettlementRuntime rt, float dt, bool pressed)
        {
            var v = _target;
            var b = _usableBuilding67;
            if (b == null || rt == null) return;
            var bt = b.Type;
            if (bt == BuildingType.Well)
            {
                Perform(ActionType.Drink);
                v.SetNeed(NeedType.Water, Mathf.Min(100f, v.Need(NeedType.Water) + dt * 30f));
                if (pressed) Flash("Ви п'єте холодну воду з колодязя");
                return;
            }
            if (bt == BuildingType.Hut || bt == BuildingType.Castle || bt == BuildingType.Tavern)
            {
                Perform(ActionType.Rest);
                v.SetNeed(NeedType.Rest, Mathf.Min(100f, v.Need(NeedType.Rest) + dt * 24f));
                v.SetNeed(NeedType.Sleep, Mathf.Min(100f, v.Need(NeedType.Sleep) + dt * 20f));
                v.Health = Mathf.Min(100f, v.Health + dt * 6f);
                if (bt == BuildingType.Tavern) v.Happiness = Mathf.Min(100f, v.Happiness + dt * 8f);
                if (pressed) Flash("Ви перепочиваєте у «" + b.Name + "» — сили відновлюються");
                return;
            }
            if (bt == BuildingType.School || bt == BuildingType.Shrine)
            {
                // Study & generate knowledge (without praying!)
                Perform(ActionType.Study);
                _workTimer += dt;
                if (_workTimer < 1.6f) return;
                _workTimer -= 1.6f;
                rt.Data.ResearchPoints += 3.5f;
                v.AddXp(SkillType.Building, 0.5f);
                Flash("+3.5 знань для «" + rt.Data.Name + "»");
                return;
            }
            if (bt == BuildingType.Farm || bt == BuildingType.Garden)
            {
                Perform(ActionType.Work);
                _workTimer += dt;
                if (_workTimer < 1.5f) return;
                _workTimer -= 1.5f;
                rt.Stock.AddFood(bt == BuildingType.Garden ? FoodKind.Fruit : FoodKind.Wheat, 2f);
                v.AddXp(SkillType.Gathering, 1f);
                v.WorkUnitsDone++;
                Flash("+2 врожаю на склад «" + rt.Data.Name + "»");
                return;
            }
            // Any workshop, smithy, mill, bakery, dairy, smokehouse, winery, or industrial era plant
            Perform(ActionType.Build);
            _workTimer += dt;
            if (_workTimer < 1.7f) return;
            _workTimer -= 1.7f;
            v.WorkUnitsDone++;
            v.AddXp(SkillType.Building, 1f);
            switch (bt)
            {
                case BuildingType.Bakery: rt.Stock.AddFood(FoodKind.Bread, 2f); Flash("Спечено +2 хліба на склад"); break;
                case BuildingType.Windmill: case BuildingType.Watermill: rt.Stock.AddFood(FoodKind.Flour, 2f); Flash("Змолото +2 борошна на склад"); break;
                case BuildingType.Dairy: rt.Stock.AddFood(FoodKind.Cheese, 2f); Flash("Зроблено +2 сиру на склад"); break;
                case BuildingType.Smokehouse: rt.Stock.AddFood(FoodKind.SmokedMeat, 2f); Flash("Закопчено +2 м'яса на склад"); break;
                case BuildingType.Apiary: rt.Stock.AddFood(FoodKind.Honey, 2f); Flash("Зібрано +2 меду на склад"); break;
                case BuildingType.Winery: rt.Stock.AddFood(FoodKind.Wine, 2f); Flash("Зроблено +2 вина на склад"); break;
                case BuildingType.ClayPit: rt.Stock.Clay += 3f; Flash("Добуто +3 глини на склад"); break;
                case BuildingType.Brickworks: rt.Stock.Brick += 2f; Flash("Випалено +2 цегли на склад"); break;
                case BuildingType.SandQuarry: rt.Stock.Sand += 3f; Flash("Добуто +3 піску на склад"); break;
                case BuildingType.Glassworks: rt.Stock.Glass += 2f; Flash("Зварено +2 скла на склад"); break;
                case BuildingType.SteelMill: rt.Stock.Steel += 2f; Flash("Виплавлено +2 сталі на склад"); break;
                case BuildingType.ConcretePlant: rt.Stock.Concrete += 2f; Flash("Виготовлено +2 бетону на склад"); break;
                case BuildingType.CopperMine: rt.Stock.Copper += 2f; Flash("Добуто +2 міді на склад"); break;
                case BuildingType.IronMine: rt.Stock.Iron += 2f; Flash("Добуто +2 заліза на склад"); break;
                case BuildingType.GoldSilverMine: rt.Stock.Silver += 1.5f; rt.Stock.Gold += 0.8f; Flash("Добуто +1.5 срібла та +0.8 золота"); break;
                case BuildingType.Smithy: rt.Stock.Nails += 4f; Flash("Викувано +4 цвяхів у кузні"); break;
                default: rt.Stock.Money += 4f; rt.Stock.Wood += 1f; Flash("Робота у «" + b.Name + "»: +4 монети, +1 деревини"); break;
            }
        }

        /// <summary>Stage 14: lay the body into a coffin and carry it; at the grave dig and bury it.</summary>
        void CorpseAct(float dt, bool pressed)
        {
            var v = _target;
            var carried = _settlements.GodCarried(v, out var owner);
            if (carried == null)
            {
                if (!pressed || _corpse == null) return;
                VillagerView.Play(v.Id, Gesture.Bow, 1f);
                _settlements.GodPickUpCorpse(v, _corpse, _corpseOwner, out string m);
                if (m != null) Flash(m);
                _actionHold = 1.2f;
                return;
            }
            float dist = _settlements.GodDistanceToPlot(v, carried, owner);
            if (dist > 2.4f) { if (pressed) Flash("До могили ще " + Mathf.CeilToInt(dist) + " кроків"); return; }
            Perform(ActionType.Build);
            var mv = VillagerView.Find(v.Id);
            if (mv != null && mv.CurrentGesture == Gesture.None) mv.PlayGesture(Gesture.Dig, 3f);
            string name = carried.Name;
            _settlements.GodBury(v, carried, owner, dt * 20f, out bool done);
            if (done) { Flash("Ви поховали " + name + ". Село прощається біля могили"); _actionHold = 1.5f; }
        }

        void WorkNode(float dt, bool pressed)
        {
            var v = _target;
            var n = _node;
            if (v.CarryAmount > 0f && v.CarryType != n.Type) { if (pressed) Flash("Руки зайняті: " + CarryText(v)); return; }
            int cap = Capacity(n.Type);
            if (v.CarryAmount >= cap) { if (pressed) Flash("Ноша повна — віднесіть на склад"); _actionHold = 0f; return; }
            Perform(ActionType.Work);
            v.WorkType = n.Type;
            var def = ProfessionCatalog.ForResource(n.Type);
            var skill = SkillInfo.ForResource(n.Type);
            float interval = (def != null ? def.MinutesPerUnit : 20f) / 8f / (1f + 0.12f * v.SkillLevel(skill));
            _workTimer += dt;
            if (_workTimer < interval) return;
            _workTimer -= interval;
            if (!n.TakeUnit()) { Flash("Тут більше нічого немає"); return; }
            if (v.CarryAmount > 0f && v.CarryType != n.Type) v.CarryAmount = 0f;
            v.CarryType = n.Type;
            v.CarryAmount += 1f;
            v.WorkUnitsDone++;
            v.AddXp(skill, 1f);
            Flash("+1 " + ResourceInfo.GetName(n.Type) + " (" + Mathf.RoundToInt(v.CarryAmount) + "/" + cap + ")");
        }

        void UseStock(SettlementRuntime rt)
        {
            var v = _target;
            if (v.CarryAmount > 0f)
            {
                rt.Stock.Add(v.CarryType, v.CarryAmount);
                Flash("На склад: " + CarryText(v));
                v.CarryAmount = 0f;
                Perform(ActionType.Idle);
                _actionHold = 0.6f;
                return;
            }
            bool child = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) == LifeStage.Child;
            if (v.Need(NeedType.Food) < 90f && rt.Stock.TakeFood(out var type))
            {
                v.SetNeed(NeedType.Food, v.Need(NeedType.Food) + ResourceInfo.FoodValue(type) * rt.FoodBonus);
                Perform(ActionType.Eat);
                _actionHold = 1.5f;
                Flash(v.FirstName + " їсть: " + ResourceInfo.GetName(type));
                return;
            }
            if (!child && SiteNeedsWood(rt))
            {
                float got = rt.Stock.TakeWood(Capacity(ResourceType.Wood));
                if (got >= 1f)
                {
                    v.CarryType = ResourceType.Wood;
                    v.CarryAmount = got;
                    Flash("Взято деревини: " + Mathf.RoundToInt(got) + " — несіть на будову");
                    return;
                }
            }
            Flash(v.Need(NeedType.Food) < 90f ? "На складі немає їжі" : "Ви не голодні");
        }

        void WorkSite(SettlementRuntime rt, float dt, bool pressed)
        {
            var v = _target;
            var site = _site;
            if (site.WoodNeeded > 0.01f)
            {
                if (!pressed) return;
                if (v.CarryAmount > 0f && v.CarryType == ResourceType.Wood)
                {
                    float put = Mathf.Min(v.CarryAmount, site.WoodNeeded);
                    site.WoodDelivered += put;
                    v.CarryAmount -= put;
                    if (v.CarryAmount < 0.01f) v.CarryAmount = 0f;
                    Flash(site.Name + ": +" + Mathf.RoundToInt(put) + " деревини" + (site.WoodNeeded > 0.01f ? ", треба ще " + Mathf.CeilToInt(site.WoodNeeded) : ", можна будувати!"));
                    Perform(ActionType.Idle);
                    _actionHold = 0.6f;
                }
                else Flash(site.Name + ": бракує деревини — візьміть її на складі (R біля складу)");
                return;
            }
            Perform(ActionType.Build);
            v.BuildStep = 2;
            v.TargetBuildingId = site.Id;
            site.WorkDone += dt * 6f * (1f + 0.15f * v.SkillLevel(SkillType.Building)) * (v.Sick ? 0.5f : 1f);
            v.AddXp(SkillType.Building, dt / 5f);
            if (site.WorkDone < site.WorkRequired) return;
            site.Level = site.TargetLevel;
            site.WorkDone = 0f;
            site.WoodDelivered = 0f;
            v.TargetBuildingId = -1;
            v.BuildStep = 0;
            v.Action = ActionType.Idle;
            bool notified = false;
            if (CompletedMethod != null)
            {
                try { CompletedMethod.Invoke(_settlements, new object[] { site, v }); notified = true; }
                catch (System.Exception e) { Debug.LogWarning("Possession: building completion handler failed: " + e.Message); }
            }
            if (!notified) Notifications.Post("«" + rt.Data.Name + "»: збудовано " + site.Name + "! Будівельник: " + v.FirstName + " (з божою рукою)");
        }

        void MeetVillager(float dt)
        {
            var v = _target;
            var o = _other;
            bool child = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) == LifeStage.Child;
            bool otherChild = SpeciesRegistry.Get(o.SpeciesId).StageOf(o.AgeYears) == LifeStage.Child;
            o.LookAt = v.Position;      // the other villager turns to face you
            o.HasLookAt = true;
            bool firstFrame = _workTimer <= 0f;
            _workTimer += dt;
            if (o.Sick && !child)
            {
                Perform(ActionType.Heal);
                if (_workTimer < 2.5f) return;
                _workTimer = 0.001f;
                o.Health = Mathf.Min(100f, o.Health + 8f);
                if (Random.value < 0.35f)
                {
                    o.Sick = false;
                    o.SickHours = 0f;
                    Notifications.Post(v.FirstName + " (божа рука) вилікував(ла) " + o.FirstName);
                }
                else Flash(o.FirstName + ": здоров'я " + Mathf.RoundToInt(o.Health));
                return;
            }
            if (firstFrame) SocialUtil.CountMeeting(v, o);
            if (otherChild)
            {
                Perform(ActionType.Play);
                o.SetNeed(NeedType.Social, o.Need(NeedType.Social) + dt * 6f);
                o.Mood = Mathf.Clamp(o.Mood + dt * 3f, 0f, 100f);
                o.Happiness = Mathf.Clamp(o.Happiness + dt * 1.5f, 0f, 100f);
            }
            else
            {
                Perform(ActionType.Socialize);
                o.SetNeed(NeedType.Social, o.Need(NeedType.Social) + dt * 5f);
            }
            v.SetNeed(NeedType.Social, v.Need(NeedType.Social) + dt * 5f);
            if (_workTimer < 2f) return;
            _workTimer = 0.001f;
            SocialUtil.Change(v, o, 2.5f);
            Flash(o.FirstName + ": " + SocialUtil.Label(SocialUtil.ValueOf(v, o.Id)));
        }

        // ---------------------------------------------------------------- HUD

        static Color NeedColor(float v01) =>
            v01 < 0.25f ? new Color(0.9f, 0.3f, 0.25f) : v01 < 0.5f ? new Color(0.95f, 0.75f, 0.25f) : new Color(0.4f, 0.8f, 0.4f);

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            var v = _target;
            if (_hudArea == null) _hudArea = new HudArea(this);
            if (v == null) { _hudRects.Clear(); UiBlocker.Unregister(_hudArea); return; }
            UiBlocker.Register(_hudArea);
            _hudRects.Clear();
            UiStyles.Ensure();
            UiScale.Apply();
            GUI.depth = -40;
            if (_promptStyle == null)
            {
                _promptStyle = new GUIStyle(UiStyles.Header) { alignment = TextAnchor.MiddleCenter, fontSize = 17, wordWrap = true };
                _hintStyle = new GUIStyle(UiStyles.Small) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            }
            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;

            // Stage 82 (report 095918): crisp center aiming crosshair when in Combat Mode with firearms!
            var homeS82 = _settlements != null ? _settlements.GetSettlement(v.SettlementId) : null;
            if (_combatMode82 && VillageLife.Combat.ModernWeapons76.HasFirearm(homeS82))
            {
                float cx = vw * 0.5f, cy = vh * 0.5f;
                var prevC = GUI.color;
                GUI.color = new Color(1f, 0.92f, 0.45f, 0.88f);
                const float arm = 8f, gap = 4f, thick = 2f;
                GUI.DrawTexture(new Rect(cx - gap - arm, cy - thick * 0.5f, arm, thick), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx + gap, cy - thick * 0.5f, arm, thick), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - thick * 0.5f, cy - gap - arm, thick, arm), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - thick * 0.5f, cy + gap, thick, arm), Texture2D.whiteTexture);
                GUI.color = new Color(1f, 0.25f, 0.20f, 0.95f);
                GUI.DrawTexture(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), Texture2D.whiteTexture);
                GUI.color = prevC;
            }

            // Stage 81: minimal, sleek Health-only badge at top-left (needs don't drain while possessed!)
            const float cw = 216f;
            float ch = v.Sick ? 62f : 46f;
            Rect card = new Rect(14f, 56f, cw, ch);
            GUI.Box(card, GUIContent.none, UiStyles.Panel);
            _hudRects.Add(card);
            float x = card.x + 10f, y = card.y + 6f, w = cw - 20f;
            GUI.Label(new Rect(x, y, w, 18f), Loc.Tr(v.FullName), UiStyles.Small);
            y += 20f;
            UiStyles.Bar(new Rect(x, y + 3f, w, 9f), Mathf.Clamp01(v.Health / 100f), NeedColor(v.Health / 100f));
            if (v.Sick)
            {
                y += 16f;
                GUI.Label(new Rect(x, y, w, 16f), Loc.Tr("Хворіє"), UiStyles.Warning);
            }

            // Stage 81: ultra-compact bottom prompt with hide/show toggle button!
            float pw = Mathf.Min(420f, vw - 80f);
            float py = vh - 68f;
            if (_flash != null && Time.unscaledTime < _flashUntil)
            {
                var fr = new Rect((vw - pw) * 0.5f, py - 30f, pw, 24f);
                GUI.Box(fr, GUIContent.none, UiStyles.Panel);
                GUI.Label(fr, Loc.Tr(_flash), _hintStyle);
            }

            // Small toggle button to hide/show Possession prompt & hints
            Rect hideBtn = new Rect(vw - 98f, vh - 34f, 84f, 22f);
            _hudRects.Add(hideBtn);
            if (GUI.Button(hideBtn, _hidePossessionHints81 ? Loc.T("Підказки ▲", "Hints ▲") : Loc.T("Сховати ▼", "Hide ▼"), UiStyles.Button))
                _hidePossessionHints81 = !_hidePossessionHints81;

            if (!_hidePossessionHints81)
            {
                string key = InputService.KeyName(GameAction.Interact);
                if (_prompt != null)
                {
                    _promptStyle.fontSize = 14;
                    Rect pr = new Rect((vw - pw) * 0.5f, py, pw, 28f);
                    GUI.Box(pr, GUIContent.none, UiStyles.Panel);
                    GUI.Label(pr, Loc.Tr(key + ": " + _prompt), _promptStyle);
                    _hudRects.Add(pr);
                }
                float hw = Mathf.Min(640f, vw - 220f);
                Rect hr = new Rect((vw - hw) * 0.5f, vh - 36f, hw, 28f);
                GUI.Box(hr, GUIContent.none, UiStyles.Panel);
                GUI.Label(hr, Loc.T("R дія · X бій · ЛКМ атака · B блок · Alt курсор · Tab дії · G вихід", "R action · X combat · LMB attack · B block · Alt cursor · Tab actions · G exit"), _hintStyle);
                _hudRects.Add(hr);
            }
            LateGui(vw, vh);
        }

        bool _hidePossessionHints81;

        void LateGui(float vw, float vh)
        {
            DrawCombatHud(vw, vh);
            DrawSocialMenu(vw, vh);
            DrawMiracleMenu(vw, vh);   // Stage 12
            DrawMobileTouchHud74(vw, vh);
        }

        static void Row(float x, ref float y, float w, string label, float v01)
        {
            GUI.Label(new Rect(x, y, 110f, 18f), label, UiStyles.Small);
            UiStyles.Bar(new Rect(x + 112f, y + 5f, w - 112f, 9f), v01, NeedColor(v01));
            y += 19f;
        }
    }
}
