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
        SimulationClock _clock;
        Light _sun;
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

        static readonly Color DaySky = new Color(0.53f, 0.75f, 0.95f);
        static readonly Color DuskSky = new Color(0.52f, 0.50f, 0.56f);   // Stage 68 (report 225030): soft twilight instead of fiery orange flash when panning across the terminator
        static readonly Color NightSky = new Color(0.03f, 0.05f, 0.12f);
        static readonly Color BrightNightSky = new Color(0.09f, 0.13f, 0.27f);
        static readonly Color Space = new Color(0.01f, 0.01f, 0.03f);

        public void Init(SimulationClock clock, Light sun, PlanetCamera camera)
        {
            _clock = clock;
            _sun = sun;
            _camera = camera;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        }

        /// <summary>Sine of the sun elevation at a surface direction (&gt;0 = daytime).</summary>
        public float SunElevation(Vector3 dir) => Vector3.Dot(dir.normalized, SunDirection);

        void LateUpdate()
        {
            if (_clock == null) return;
            if (VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife) return;   // Stage 58: Afterlife owns sky, sun & ambient
            var t = _clock.State;
            float declination = 23.4f * Mathf.Sin(2f * Mathf.PI * t.YearProgress);
            float sunLon = (12f - t.HourOfDay) * 15f;
            SunDirection = SphericalMath.FromLatLon(declination, sunLon);
            _sun.transform.rotation = Quaternion.LookRotation(-SunDirection);
            float wobble = 35f * Mathf.Sin(2f * Mathf.PI * (float)(t.TotalMinutes / (SimulationTime.MinutesPerDay * 8.0)));
            MoonDirection = SphericalMath.FromLatLon(-declination * 0.6f + wobble * 0.3f, sunLon + 180f + wobble);

            float elev = SunElevation(_camera.FocusDirection);
            float day = MathUtil.SmoothRange(-0.1f, 0.25f, elev);
            float space = MathUtil.SmoothRange(_camera.SettlementAltitude * 3f, _camera.RegionAltitude * 3f, _camera.Altitude);

            float nb = NightBrightness;
            Night01 = 1f - day;
            Space01 = space;
            Color local = Color.Lerp(Color.Lerp(NightSky, BrightNightSky, nb), DuskSky, MathUtil.SmoothRange(-0.15f, 0.02f, elev));
            local = Color.Lerp(local, DaySky, MathUtil.SmoothRange(0.02f, 0.3f, elev));
            _camera.Cam.backgroundColor = Color.Lerp(local, Space, space);

            // Stage 11: night ambient is moonlit blue and much brighter (NightBrightness, settings slider)
            Color nightSkyAmb = Color.Lerp(new Color(0.10f, 0.12f, 0.22f), new Color(0.30f, 0.36f, 0.55f), nb);
            Color nightEqAmb = Color.Lerp(new Color(0.08f, 0.08f, 0.14f), new Color(0.24f, 0.27f, 0.40f), nb);
            Color nightGroundAmb = Color.Lerp(new Color(0.04f, 0.04f, 0.06f), new Color(0.13f, 0.14f, 0.20f), nb);
            Color skyAmb = Color.Lerp(nightSkyAmb, new Color(0.52f, 0.60f, 0.72f), day);
            Color eqAmb = Color.Lerp(nightEqAmb, new Color(0.46f, 0.44f, 0.40f), day);
            Color groundAmb = Color.Lerp(nightGroundAmb, new Color(0.26f, 0.24f, 0.20f), day);
            Color spaceAmb = new Color(0.22f, 0.24f, 0.30f);
            RenderSettings.ambientSkyColor = Color.Lerp(skyAmb, spaceAmb, space);
            RenderSettings.ambientEquatorColor = Color.Lerp(eqAmb, spaceAmb, space);
            RenderSettings.ambientGroundColor = Color.Lerp(groundAmb, spaceAmb * 0.6f, space);
            RenderSettings.ambientLight = RenderSettings.ambientSkyColor;
            // In orbital/space view (including Main Menu), sun light is pure natural daylight; near horizon use gentle warm gold (no fiery orange flash)
            Color groundSun = Color.Lerp(new Color(1f, 0.80f, 0.64f), new Color(1f, 0.96f, 0.9f), MathUtil.SmoothRange(0.02f, 0.35f, elev));
            Color spaceSun = new Color(1f, 0.98f, 0.95f);
            _sun.color = Color.Lerp(groundSun, spaceSun, space) * Universe30.Current.Light;   // Stage 30: the chosen star
            _sun.intensity = Mathf.Lerp(1.35f, Mathf.Lerp(0.05f, 1.35f, MathUtil.SmoothRange(-0.02f, 0.22f, elev)), 1f - space) * Universe30.Current.Intensity;
        }
    }
}
