using UnityEngine;
using VillageLife.CameraSystem;
using VillageLife.Core;

namespace VillageLife.World
{
    /// <summary>
    /// Physically consistent day/night: one sun circles the planet once per game day, with seasonal
    /// declination, so every settlement has its own local time. Sky and ambient follow the camera focus.
    /// </summary>
    public sealed class DayNightCycle : MonoBehaviour
    {
        public static DayNightCycle Instance { get; private set; }
        SimulationClock _clock;
        Light _sun;
        Light _moonLight83;
        float _smoothedElev90;
        bool _elevInit90;
        PlanetCamera _camera;

        public Vector3 SunDirection { get; private set; } = Vector3.right;
        /// <summary>Stage 11: the moon stays over the night side with a slow 8-day wobble.</summary>
        public Vector3 MoonDirection { get; private set; } = Vector3.left;
        /// <summary>0 = day at the camera focus, 1 = deep night.</summary>
        public float Night01 { get; private set; }
        /// <summary>0 = near the ground, 1 = the camera is in space.</summary>
        public float Space01 { get; private set; }

        const string NightKey = "VL_Gfx_NightBrightness";
        static float _nightBrightness = -1f;
        /// <summary>How bright nights are (0 = realistic dark, 1 = clearly visible). Saved in PlayerPrefs.</summary>
        public static float NightBrightness
        {
            get { if (_nightBrightness < 0f) _nightBrightness = PlayerPrefs.GetFloat(NightKey, 0.65f); return _nightBrightness; }
            set { _nightBrightness = Mathf.Clamp01(value); PlayerPrefs.SetFloat(NightKey, _nightBrightness); }
        }

        // Stage 83: richer cerulean day sky, warm lavender-gold twilight, and luminous sapphire night sky
        static readonly Color DaySky = new Color(0.42f, 0.74f, 0.98f);
        static readonly Color DuskSky = new Color(0.62f, 0.47f, 0.56f);
        static readonly Color NightSky = new Color(0.03f, 0.06f, 0.16f);
        static readonly Color BrightNightSky = new Color(0.09f, 0.16f, 0.34f);
        static readonly Color Space = new Color(0.01f, 0.015f, 0.035f);
        Vector3 _pauseFocus91;

        public void Init(SimulationClock clock, Light sun, PlanetCamera camera)
        {
            _clock = clock;
            _sun = sun;
            _camera = camera;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;

            // Stage 83: soft silvery-sapphire directional moonlight so night scenes keep crisp 3D volume
            if (_moonLight83 == null)
            {
                var moonGo = new GameObject("MoonDirectionalLight83");
                moonGo.transform.SetParent(transform, false);
                _moonLight83 = moonGo.AddComponent<Light>();
                _moonLight83.type = LightType.Directional;
                _moonLight83.shadows = LightShadows.None;
                _moonLight83.color = new Color(0.56f, 0.74f, 1.00f);
                _moonLight83.intensity = 0f;
            }
        }

        /// <summary>Sine of the sun elevation at a surface direction (&gt;0 = daytime).</summary>
        public float SunElevation(Vector3 dir) => Vector3.Dot(dir.normalized, SunDirection);

        void LateUpdate()
        {
            Instance = this;
            if (_clock == null) return;
            if (VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife)
            {
                if (_moonLight83 != null && _moonLight83.enabled) _moonLight83.enabled = false;
                return;   // Stage 58: Afterlife owns sky, sun & ambient
            }
            if (_moonLight83 != null && !_moonLight83.enabled) _moonLight83.enabled = true;
            var t = _clock.State;
            float declination = 23.4f * Mathf.Sin(2f * Mathf.PI * t.YearProgress);
            float sunLon = (12f - t.HourOfDay) * 15f;
            SunDirection = SphericalMath.FromLatLon(declination, sunLon);
            _sun.transform.rotation = Quaternion.LookRotation(-SunDirection);
            float wobble = 35f * Mathf.Sin(2f * Mathf.PI * (float)(t.TotalMinutes / (SimulationTime.MinutesPerDay * 8.0)));
            MoonDirection = SphericalMath.FromLatLon(-declination * 0.6f + wobble * 0.3f, sunLon + 180f + wobble);

            float elev = SunElevation(_camera.FocusDirection);
            // Stage 91 (report 130819): Never snap from daytime to dark night when pressing Pause!
            // While paused, preserve the current lighting elevation unless the player actually rotates to another side of the planet.
            bool extremeFast = !t.IsPaused && (t.Speed >= 32f || (_clock != null && _clock.IsSkipping));
            float targetElev;
            if (t.IsPaused && _elevInit90)
            {
                if (_pauseFocus91.sqrMagnitude < 0.5f) _pauseFocus91 = _camera.FocusDirection;
                bool rotatedFar = Vector3.Dot(_camera.FocusDirection.normalized, _pauseFocus91.normalized) < 0.94f;
                targetElev = rotatedFar ? elev : _smoothedElev90;
            }
            else
            {
                _pauseFocus91 = Vector3.zero;
                targetElev = extremeFast ? Mathf.Lerp(elev, 0.42f, 0.72f) : elev;
            }
            if (!_elevInit90) { _smoothedElev90 = targetElev; _elevInit90 = true; }
            else _smoothedElev90 = Mathf.Lerp(_smoothedElev90, targetElev, 1f - Mathf.Exp(-7.5f * Time.unscaledDeltaTime));
            elev = _smoothedElev90;
            float day = MathUtil.SmoothRange(-0.1f, 0.25f, elev);
            float space = MathUtil.SmoothRange(_camera.SettlementAltitude * 3f, _camera.RegionAltitude * 3f, _camera.Altitude);

            float nb = NightBrightness;
            Night01 = 1f - day;
            Space01 = space;
            Color local = Color.Lerp(Color.Lerp(NightSky, BrightNightSky, nb), DuskSky, MathUtil.SmoothRange(-0.15f, 0.02f, elev));
            local = Color.Lerp(local, DaySky, MathUtil.SmoothRange(0.02f, 0.3f, elev));
            _camera.Cam.backgroundColor = Color.Lerp(local, Space, space);

            // Stage 83 + 91: rich atmospheric moonlit night ambient (never pitch-black void!)
            Color nightSkyAmb = Color.Lerp(new Color(0.11f, 0.16f, 0.28f), new Color(0.20f, 0.28f, 0.44f), nb);
            Color nightEqAmb = Color.Lerp(new Color(0.08f, 0.12f, 0.22f), new Color(0.15f, 0.22f, 0.34f), nb);
            Color nightGroundAmb = Color.Lerp(new Color(0.05f, 0.08f, 0.14f), new Color(0.10f, 0.14f, 0.22f), nb);
            Color skyAmb = Color.Lerp(nightSkyAmb, new Color(0.56f, 0.70f, 0.88f), day);
            Color eqAmb = Color.Lerp(nightEqAmb, new Color(0.54f, 0.52f, 0.46f), day);
            Color groundAmb = Color.Lerp(nightGroundAmb, new Color(0.30f, 0.32f, 0.25f), day);
            Color spaceAmb = new Color(0.08f, 0.10f, 0.16f);
            RenderSettings.ambientSkyColor = Color.Lerp(skyAmb, spaceAmb, space);
            RenderSettings.ambientEquatorColor = Color.Lerp(eqAmb, spaceAmb, space);
            RenderSettings.ambientGroundColor = Color.Lerp(groundAmb, spaceAmb * 0.5f, space);
            RenderSettings.ambientLight = RenderSettings.ambientSkyColor;

            // Sun light: warm golden-hour tint near horizon, crisp bright daylight overhead
            Color groundSun = Color.Lerp(new Color(1f, 0.82f, 0.60f), new Color(1f, 0.97f, 0.91f), MathUtil.SmoothRange(0.02f, 0.35f, elev));
            Color spaceSun = new Color(1f, 0.98f, 0.95f);
            _sun.color = Color.Lerp(groundSun, spaceSun, space) * Universe30.Current.Light;
            _sun.intensity = Mathf.Lerp(1.52f, Mathf.Lerp(0.04f, 1.58f, MathUtil.SmoothRange(-0.02f, 0.22f, elev)), 1f - space) * Universe30.Current.Intensity;
            // Stage 91 (report 131033): smoothly fade directional shadows to 0 when zooming out to regional/orbital altitude so distant shadow cascades NEVER flicker!
            float shadowFade = 1f - MathUtil.SmoothRange(115f, 210f, _camera.Altitude);
            _sun.shadowStrength = 0.76f * shadowFade;

            // Subtle directional moonlight near the surface so roofs/trees keep silhouettes without glowing
            if (_moonLight83 != null)
            {
                Vector3 moonDir = (MoonDirection.sqrMagnitude > 0.01f) ? MoonDirection.normalized : -SunDirection;
                _moonLight83.transform.rotation = Quaternion.LookRotation(-moonDir);
                _moonLight83.intensity = Night01 * (1f - space) * (0.12f + 0.16f * nb);
            }
        }
    }
}
