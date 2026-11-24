using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.World;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 11: the sun is a visible star - a white-hot core, a pulsing golden corona, a wide halo and slowly
    /// turning star spikes, warmer and redder near the horizon, hidden behind the planet like a real star.
    /// The moon follows the night side (with a slow phase wobble), glows softly and lends its light: a second,
    /// bluish directional light that brightens the night together with DayNightCycle's night ambient.
    /// Everything is camera-relative (like the star field), so it always looks infinitely far away.
    /// </summary>
    public sealed class CelestialBodies : MonoBehaviour
    {
        const float CoreDeg = 2.0f, CoronaDeg = 3.8f, HaloDeg = 7.4f, SpikeDeg = 0f, MoonDeg = 1.5f;

        DayNightCycle _dayNight;
        PlanetCamera _camera;
        Transform _root, _core, _corona, _halo, _spikeA, _spikeB, _moon, _moonHalo;
        Material _coreMat, _coronaMat, _haloMat, _spikeMat, _moonMat, _moonHaloMat;
        Light _moonLight;

        public void Init(DayNightCycle dayNight, PlanetCamera camera)
        {
            _dayNight = dayNight;
            _camera = camera;
            _root = new GameObject("Sky_SunAndMoon").transform;
            _coreMat = MaterialFactory.NewGlow(new Color(1f, 0.98f, 0.90f, 1f), 2.8f, false);
            _coronaMat = MaterialFactory.NewGlow(new Color(1f, 0.84f, 0.48f, 0.48f), 1.45f, true);
            _haloMat = MaterialFactory.NewGlow(new Color(1f, 0.72f, 0.36f, 0.20f), 0.95f, true);
            _spikeMat = null;   // Stage 48: removed harsh giant spike rays for a clean astronomical sun disc + soft corona
            _moonMat = MaterialFactory.NewGlow(new Color(0.82f, 0.86f, 0.95f, 0.95f), 1.25f, false);
            _moonHaloMat = MaterialFactory.NewGlow(new Color(0.55f, 0.65f, 0.95f, 0.3f), 0.9f, true);
            _core = Part("SunCore", _coreMat);
            _corona = Part("SunCorona", _coronaMat);
            _halo = Part("SunHalo", _haloMat);
            _spikeA = Part("SunSpikeA", _spikeMat);
            _spikeB = Part("SunSpikeB", _spikeMat);
            _moon = Part("Moon", _moonMat);
            _moonHalo = Part("MoonHalo", _moonHaloMat);

            _moonLight = new GameObject("MoonLight").AddComponent<Light>();
            _moonLight.transform.SetParent(_root, false);
            _moonLight.type = LightType.Directional;
            _moonLight.color = new Color(0.62f, 0.72f, 1f);
            _moonLight.intensity = 0f;
            _moonLight.shadows = LightShadows.None;
            _moonLight.renderMode = LightRenderMode.ForcePixel;
        }

        Transform Part(string name, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = PrimitiveFactory.GetMesh(PrimitiveType.Sphere);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = mat != null;
            return go.transform;
        }

        static float Size(float dist, float deg) => dist * Mathf.Tan(deg * Mathf.Deg2Rad) * 2f; // sphere primitive: diameter 1

        void LateUpdate()
        {
            if (_dayNight == null || _camera == null || _camera.Cam == null) return;
            if (VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife)
            {
                if (_root != null && _root.gameObject.activeSelf) _root.gameObject.SetActive(false);
                return;
            }
            if (_root != null && !_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
            var cam = _camera.Cam;
            Vector3 camPos = cam.transform.position;
            float dist = cam.farClipPlane * 0.8f;
            float t = Time.unscaledTime;

            // ---- the sun ----
            Vector3 sunDir = _dayNight.SunDirection.normalized;
            Vector3 sunPos = camPos + sunDir * dist;
            float elev = _dayNight.SunElevation(_camera.FocusDirection);
            float space = _dayNight.Space01;
            float horizon = (1f - MathUtil.SmoothRange(-0.05f, 0.3f, elev)) * (1f - space); // reddish near the horizon
            float pulse = 1f + 0.04f * Mathf.Sin(t * 1.7f) + 0.025f * Mathf.Sin(t * 4.3f);

            _core.position = sunPos;
            _core.localScale = Vector3.one * Size(dist, CoreDeg * Universe30.Current.Size);
            _corona.position = sunPos;
            _corona.localScale = Vector3.one * Size(dist, CoronaDeg * Universe30.Current.Size) * pulse;
            _halo.position = sunPos;
            _halo.localScale = Vector3.one * Size(dist, HaloDeg * Universe30.Current.Size) * (1f + horizon * 0.35f);
            Vector3 toCam = (camPos - sunPos).normalized;
            Quaternion face = Quaternion.LookRotation(-toCam, cam.transform.up);
            float spin = t * 3f;
            float spikeLen = Size(dist, SpikeDeg * Universe30.Current.Size) * pulse, spikeW = Size(dist, CoreDeg * Universe30.Current.Size) * 0.22f;
            _spikeA.position = sunPos;
            _spikeA.rotation = face * Quaternion.Euler(0f, 0f, spin);
            _spikeA.localScale = new Vector3(spikeLen, spikeW, spikeW);
            _spikeB.position = sunPos;
            _spikeB.rotation = face * Quaternion.Euler(0f, 0f, spin + 90f);
            _spikeB.localScale = new Vector3(spikeLen * 0.75f, spikeW, spikeW);

            if (_coreMat != null) _coreMat.SetColor("_BaseColor", Tint30(Color.Lerp(new Color(1f, 0.97f, 0.88f, 1f), new Color(1f, 0.72f, 0.42f, 1f), horizon)));
            if (_coronaMat != null) _coronaMat.SetColor("_BaseColor", Tint30(Color.Lerp(new Color(1f, 0.82f, 0.45f, 0.85f), new Color(1f, 0.5f, 0.25f, 0.9f), horizon)));
            if (_haloMat != null) _haloMat.SetColor("_BaseColor", Tint30(Color.Lerp(new Color(1f, 0.7f, 0.35f, 0.35f), new Color(1f, 0.42f, 0.2f, 0.5f), horizon)));

            // ---- the moon ----
            Vector3 moonDir = _dayNight.MoonDirection.normalized;
            Vector3 moonPos = camPos + moonDir * dist * 0.97f;
            _moon.position = moonPos;
            _moon.localScale = Vector3.one * Size(dist, MoonDeg);
            _moonHalo.position = moonPos;
            _moonHalo.localScale = Vector3.one * Size(dist, MoonDeg * 3.2f);
            // Stage 30 (task part 1.5): no moon, one, or up to three, as chosen when the world was created
            int moons = Universe30.Moons;
            bool m1 = moons >= 1 && !VillageLife.World.MoonBodies30.Active;   // Stage 30: the real moons circle the planet
            if (_moon.gameObject.activeSelf != m1) { _moon.gameObject.SetActive(m1); _moonHalo.gameObject.SetActive(m1); }
            ExtraMoons30(camPos, moonDir, dist, VillageLife.World.MoonBodies30.Active ? 0 : moons);

            // moonlight: only while the focus is in the night and the moon is above its horizon
            float moonUp = MathUtil.SmoothRange(-0.05f, 0.25f, Vector3.Dot(_camera.FocusDirection.normalized, moonDir));
            float night = _dayNight.Night01;
            _moonLight.transform.rotation = Quaternion.LookRotation(-moonDir);
            _moonLight.intensity = (moons >= 1 ? 1f : 0f) * night * moonUp * (1f - space) * (0.25f + 0.45f * DayNightCycle.NightBrightness);
        }

        static Color Tint30(Color c)
        {
            var t = Universe30.Current.Core;
            return new Color(c.r * t.r, c.g * t.g, c.b * t.b, c.a);
        }

        readonly Transform[] _extra30 = new Transform[2];

        void ExtraMoons30(Vector3 camPos, Vector3 moonDir, float dist, int moons)
        {
            for (int i = 0; i < _extra30.Length; i++)
            {
                bool on = moons >= i + 2;
                if (_extra30[i] == null)
                {
                    if (!on) continue;
                    var go = Instantiate(_moon.gameObject, _moon.parent);
                    go.name = "Moon" + (i + 2);
                    _extra30[i] = go.transform;
                }
                if (_extra30[i].gameObject.activeSelf != on) _extra30[i].gameObject.SetActive(on);
                if (!on) continue;
                Vector3 d = (Quaternion.AngleAxis(i == 0 ? 63f : -118f, Vector3.up) * moonDir).normalized;
                _extra30[i].position = camPos + d * dist * 0.97f;
                _extra30[i].localScale = Vector3.one * Size(dist, MoonDeg * (i == 0 ? 0.6f : 0.42f));
                _extra30[i].rotation = _moon.rotation;
            }
        }

        void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
        }
    }
}
