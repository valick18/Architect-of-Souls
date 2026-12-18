using UnityEngine;
using VillageLife.Core;
using VillageLife.World;

namespace VillageLife.CameraSystem
{
    public enum ZoomLevel { Planet, Region, Settlement }

    /// <summary>
    /// Orbit camera for a spherical world. State = focus direction on the planet + altitude + heading.
    /// One continuous controller covers planet, region and settlement views; pitch is derived from
    /// altitude (top-down from space, isometric-like near the ground). All motion is smoothed.
    /// </summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class PlanetCamera : MonoBehaviour
    {
        public float MinAltitude = 4f;
        public float SettlementAltitude = 40f;
        public float RegionAltitude = 180f;
        public float PlanetAltitude = 1400f;
        public float MaxAltitude = 2100f;
        public float KeyPanSpeed = 0.8f;
        public float KeyRotateSpeed = 90f;
        public float Smoothing = 6f;
        public float GroundClearance = 1.5f;

        Planet _planet;
        UnityEngine.Camera _cam;
        Vector3 _focus = Vector3.forward, _targetFocus = Vector3.forward;
        Vector3 _heading = Vector3.up, _targetHeading = Vector3.up;
        float _altitude = 1400f, _targetAltitude = 1400f;
        float _pitchOffset, _targetPitchOffset;
        Transform _follow;

        public UnityEngine.Camera Cam => _cam;
        public float Altitude => (ExternalControl && _planet != null)
            ? Mathf.Max(MinAltitude, (transform.position - _planet.Center).magnitude - _planet.Data.Radius)
            : _altitude;
        public Vector3 FocusDirection => (ExternalControl && _planet != null && (transform.position - _planet.Center).sqrMagnitude > 1f)
            ? (transform.position - _planet.Center).normalized
            : _focus;
        public Transform FollowTarget => _follow;

        /// <summary>While true another controller (Possession.PossessionController) owns the camera transform:
        /// LateUpdate does nothing.</summary>
        public bool ExternalControl { get; set; }

        public ZoomLevel Level =>
            _altitude > RegionAltitude * 2.5f ? ZoomLevel.Planet :
            _altitude > SettlementAltitude * 2.5f ? ZoomLevel.Region : ZoomLevel.Settlement;

        public void Init(Planet planet)
        {
            _planet = planet;
            _cam = GetComponent<UnityEngine.Camera>();
            float r = planet.Data.Radius;
            RegionAltitude = r * 0.3f;
            PlanetAltitude = r * 2.3f;
            MaxAltitude = r * 3.5f;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            Teleport(Vector3.forward, PlanetAltitude);
        }

        public void Teleport(Vector3 dir, float altitude)
        {
            _focus = _targetFocus = dir.normalized;
            _altitude = _targetAltitude = Mathf.Clamp(altitude, MinAltitude, MaxAltitude);
            _heading = _targetHeading = SphericalMath.ProjectTangent(Vector3.up, _focus, Vector3.right);
            _follow = null;
            if (_planet != null) Apply();
        }

        public void FocusOn(Vector3 dir, float altitude, Transform follow = null)
        {
            _targetFocus = dir.normalized;
            _targetAltitude = Mathf.Clamp(altitude, MinAltitude, MaxAltitude);
            _follow = follow;
        }

        public void SetLevel(ZoomLevel level)
        {
            if (level == ZoomLevel.Planet) _follow = null;
            _targetAltitude = level == ZoomLevel.Planet ? PlanetAltitude :
                              level == ZoomLevel.Region ? RegionAltitude : SettlementAltitude;
        }

        public void StopFollowing() => _follow = null;

        /// <summary>Takes the camera back from an external controller: continues smoothly from the current
        /// camera transform and flies up to the given altitude above 'dir'.</summary>
        public void ResumeFrom(Vector3 dir, float altitude)
        {
            ExternalControl = false;
            if (_planet == null) return;
            Vector3 up = dir.sqrMagnitude > 1e-6f ? dir.normalized : _focus;
            Vector3 ground = _planet.Center + up * _planet.Data.SurfaceRadius(up);
            _heading = _targetHeading = SphericalMath.ProjectTangent(transform.forward, up, _heading);
            _focus = _targetFocus = up;
            _altitude = Mathf.Clamp((transform.position - ground).magnitude, MinAltitude, MaxAltitude);
            _targetAltitude = Mathf.Clamp(altitude, MinAltitude, MaxAltitude);
            _pitchOffset = _targetPitchOffset = 0f;
            _follow = null;
        }

        /// <summary>Drag-to-rotate the globe / pan the map, in screen pixels.</summary>
        public void PanPixels(Vector2 pixelDelta)
        {
            if (_planet == null || pixelDelta.sqrMagnitude < 0.0001f) return;
            _follow = null;
            float worldPerPixel = 2f * _altitude * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height);
            Vector3 up = _targetFocus;
            Vector3 fwd = SphericalMath.ProjectTangent(_targetHeading, up, Vector3.up);
            Vector3 right = Vector3.Cross(up, fwd);
            Vector3 move = -(right * pixelDelta.x + fwd * pixelDelta.y);
            MoveFocus(move, move.magnitude * worldPerPixel / _planet.Data.Radius);
        }

        void MoveFocus(Vector3 tangent, float angle)
        {
            if (angle <= 0f || tangent.sqrMagnitude < 1e-8f) return;
            angle = Mathf.Min(angle, 0.5f);
            Vector3 newFocus = SphericalMath.Rotate(_targetFocus, tangent, angle);
            _targetHeading = SphericalMath.ProjectTangent(_targetHeading, newFocus, tangent);
            _targetFocus = newFocus;
        }

        void RotateHeading(float degrees)
        {
            _targetHeading = Quaternion.AngleAxis(degrees, _targetFocus) * _targetHeading;
        }

        void LateUpdate()
        {
            if (_planet == null || ExternalControl) return;
            float dt = Time.unscaledDeltaTime;
            HandleKeys(dt);
            HandleMouse();
            HandleTouch70();

            if (_follow != null)
            {
                if (!_follow.gameObject.activeInHierarchy) _follow = null;
                else _targetFocus = _planet.DirectionOf(_follow.position);
            }

            float k = MathUtil.Damp(Smoothing, dt);
            _focus = Vector3.Slerp(_focus, _targetFocus, k).normalized;
            _altitude = Mathf.Exp(Mathf.Lerp(Mathf.Log(_altitude), Mathf.Log(_targetAltitude), k));
            _pitchOffset = Mathf.Lerp(_pitchOffset, _targetPitchOffset, k);
            _targetHeading = SphericalMath.ProjectTangent(_targetHeading, _targetFocus, Vector3.up);
            _heading = SphericalMath.ProjectTangent(Vector3.Slerp(_heading, _targetHeading, k), _focus, _targetHeading);
            Apply();
        }

        void HandleKeys(float dt)
        {
            Vector2 move = Vector2.zero;
            if (InputService.Held(GameAction.MoveForward)) move.y += 1f;
            if (InputService.Held(GameAction.MoveBack)) move.y -= 1f;
            if (InputService.Held(GameAction.MoveRight)) move.x += 1f;
            if (InputService.Held(GameAction.MoveLeft)) move.x -= 1f;
            if (move != Vector2.zero)
            {
                _follow = null;
                Vector3 up = _targetFocus;
                Vector3 fwd = SphericalMath.ProjectTangent(_targetHeading, up, Vector3.up);
                Vector3 right = Vector3.Cross(up, fwd);
                float speed = KeyPanSpeed * (InputService.Held(GameAction.FastMove) ? 3f : 1f);
                MoveFocus(right * move.x + fwd * move.y, speed * _altitude * dt / _planet.Data.Radius);
            }
            if (InputService.Held(GameAction.RotateLeft)) RotateHeading(-KeyRotateSpeed * dt);
            if (InputService.Held(GameAction.RotateRight)) RotateHeading(KeyRotateSpeed * dt);
            if (InputService.Pressed(GameAction.PlanetView)) SetLevel(ZoomLevel.Planet);
        }

        void HandleMouse()
        {
            if (!UiBlocker.IsPointerOverUi)
            {
                float s = InputService.Scroll;
                if (Mathf.Abs(s) > 0.01f)
                    _targetAltitude = Mathf.Clamp(_targetAltitude * Mathf.Pow(0.82f, s), MinAltitude, MaxAltitude);
            }
            if (InputService.MiddleHeld)
            {
                Vector2 d = InputService.PointerDelta;
                RotateHeading(d.x * 0.25f);
                _targetPitchOffset = Mathf.Clamp(_targetPitchOffset - d.y * 0.15f, -25f, 30f);
            }
        }

        bool _pinching70;
        float _prevPinchDist70;
        float _prevPinchAngle70;
        bool _touchPanning74;
        Vector2 _prevTouchPos74;

        /// <summary>Stage 70 + 74: Mobile 1-finger planet pan + 2-finger pinch-to-zoom &amp; twist rotate.</summary>
        void HandleTouch70()
        {
#if ENABLE_INPUT_SYSTEM
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts == null) { _pinching70 = false; _touchPanning74 = false; return; }
            Vector2 p0 = Vector2.zero, p1 = Vector2.zero;
            int found = 0;
            var list = ts.touches;
            for (int i = 0; i < list.Count && found < 2; i++)
            {
                if (!list[i].press.isPressed) continue;
                if (found == 0) p0 = list[i].position.ReadValue();
                else p1 = list[i].position.ReadValue();
                found++;
            }
            if (found == 1)
            {
                _pinching70 = false;
                if (UiBlocker.IsPointerOverUi) { _touchPanning74 = false; return; }
                if (_touchPanning74)
                {
                    Vector2 delta = p0 - _prevTouchPos74;
                    if (delta.sqrMagnitude > 4f && delta.sqrMagnitude < 40000f)
                    {
                        _follow = null;
                        Vector3 up = _targetFocus;
                        Vector3 fwd = SphericalMath.ProjectTangent(_targetHeading, up, Vector3.up);
                        Vector3 right = Vector3.Cross(up, fwd);
                        float scale = (_altitude / Mathf.Max(1f, _planet.Data.Radius)) * (1.85f / Mathf.Max(400f, Screen.height));
                        Vector3 pan = -right * (delta.x * scale) - fwd * (delta.y * scale);
                        if (pan.sqrMagnitude > 1e-10f) MoveFocus(pan.normalized, pan.magnitude);
                    }
                }
                _prevTouchPos74 = p0;
                _touchPanning74 = true;
                return;
            }
            _touchPanning74 = false;
            if (found < 2) { _pinching70 = false; return; }
            float dist = Vector2.Distance(p0, p1);
            float ang = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;
            if (_pinching70 && dist > 12f && _prevPinchDist70 > 12f)
            {
                float ratio = _prevPinchDist70 / dist;
                _targetAltitude = Mathf.Clamp(_targetAltitude * ratio, MinAltitude, MaxAltitude);
                float dAng = Mathf.DeltaAngle(_prevPinchAngle70, ang);
                if (Mathf.Abs(dAng) < 25f) RotateHeading(dAng * 0.85f);
            }
            _prevPinchDist70 = dist;
            _prevPinchAngle70 = ang;
            _pinching70 = true;
#endif
        }

        void Apply()
        {
            Vector3 c = _planet.Center;
            float r = _planet.Data.Radius;
            Vector3 up = _focus;
            // Long flights rise above the surface and descend at the destination (smooth level transition).
            float arc = SphericalMath.AngleRad(_focus, _targetFocus) * r;
            float alt = Mathf.Max(_altitude, Mathf.Min(arc * 0.6f, PlanetAltitude));
            Vector3 focusPoint = c + up * _planet.Data.SurfaceRadius(up);

            float t = Mathf.InverseLerp(Mathf.Log(MinAltitude), Mathf.Log(RegionAltitude * 2f), Mathf.Log(alt));
            float pitch = Mathf.Clamp(40f + 49f * Mathf.Pow(t, 2.5f) + _pitchOffset, 12f, 89.5f) * Mathf.Deg2Rad;
            Vector3 pos = focusPoint + (-_heading * Mathf.Cos(pitch) + up * Mathf.Sin(pitch)) * alt;

            // Never go below the terrain.
            Vector3 radial = pos - c;
            float dist = radial.magnitude;
            Vector3 pdir = radial / Mathf.Max(dist, 0.001f);
            float minR = _planet.Data.SurfaceRadius(pdir) + GroundClearance;
            if (dist < minR) pos = c + pdir * minR;

            transform.position = pos;
            Vector3 look = focusPoint - pos;
            if (look.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(look.normalized, up);
            // Stage 44: stronger dynamic nearClipPlane eliminates depth-buffer z-fighting on water shallows & roofs
            _cam.nearClipPlane = Mathf.Clamp(alt * 0.045f, 0.28f, 35f);
            // Stage 90 (report 133102): keep farClipPlane >= 4500 so orbiting moons & sky planets NEVER clip out when rotating!
            _cam.farClipPlane = Mathf.Max(alt + r * 2.2f, 4500f);
        }
    }
}
