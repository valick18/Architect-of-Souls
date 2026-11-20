using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Settlements;
using VillageLife.World;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Look of the world: atmosphere halo, star field, drifting low-poly clouds, post-processing (bloom, ACES
    /// tonemapping, colour grading, vignette, SMAA), altitude-dependent fog and rain around the camera when the
    /// settlement in view is under a rain cloud.
    /// </summary>
    public sealed class EnvironmentFx : MonoBehaviour
    {
        Planet _planet;
        PlanetCamera _camera;
        DayNightCycle _dayNight;
        SettlementManager _settlements;
        Transform _clouds;
        readonly List<Renderer> _cloudRenderers = new List<Renderer>();
        Transform _stars;
        Material _starMat;
        ParticleSystem _rain;
        Material _rainMat;
        Volume _volume;
        ColorAdjustments _colorAdj;
        UniversalAdditionalCameraData _camData;
        GameObject _atmosphere;
        bool _post = true, _cloudsOn = true, _shadows = true, _atmosphereOn = true, _fogOn = true;

        public static EnvironmentFx Instance { get; private set; }

        /// <summary>Bloom / tonemapping / colour grading / vignette / SMAA. Persisted in PlayerPrefs "VL_Gfx_Post".</summary>
        public bool PostProcessing { get => _post; set { _post = value; Save("VL_Gfx_Post", value); ApplyPostProcessing(); } }
        /// <summary>Drifting clouds. Persisted in "VL_Gfx_Clouds".</summary>
        public bool Clouds { get => _cloudsOn; set { _cloudsOn = value; Save("VL_Gfx_Clouds", value); ApplyClouds(); } }
        /// <summary>Sun light shadows (soft / none). Persisted in "VL_Gfx_Shadows".</summary>
        public bool Shadows { get => _shadows; set { _shadows = value; Save("VL_Gfx_Shadows", value); ApplyShadows(); } }
        /// <summary>Atmosphere halo around the planet. Persisted in "VL_Gfx_Atmosphere".</summary>
        public bool Atmosphere { get => _atmosphereOn; set { _atmosphereOn = value; Save("VL_Gfx_Atmosphere", value); ApplyAtmosphere(); } }
        /// <summary>Ground fog. Persisted in "VL_Gfx_Fog".</summary>
        public bool Fog { get => _fogOn; set { _fogOn = value; Save("VL_Gfx_Fog", value); if (!value) RenderSettings.fog = false; } }

        static void Save(string key, bool v) => PlayerPrefs.SetInt(key, v ? 1 : 0);

        void Awake()
        {
            Instance = this;
            _post = PlayerPrefs.GetInt("VL_Gfx_Post", 1) != 0;
            _cloudsOn = PlayerPrefs.GetInt("VL_Gfx_Clouds", 1) != 0;
            _shadows = PlayerPrefs.GetInt("VL_Gfx_Shadows", 1) != 0;
            _atmosphereOn = PlayerPrefs.GetInt("VL_Gfx_Atmosphere", 1) != 0;
            _fogOn = PlayerPrefs.GetInt("VL_Gfx_Fog", 1) != 0;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void ApplyPostProcessing()
        {
            if (_volume != null) _volume.enabled = _post;
            if (_camData != null) _camData.renderPostProcessing = _post;
        }

        void ApplyClouds()
        {
            if (_clouds != null) _clouds.gameObject.SetActive(_cloudsOn);
        }

        void ApplyShadows()
        {
            var sun = RenderSettings.sun;
            if (sun != null) sun.shadows = _shadows ? LightShadows.Soft : LightShadows.None;
        }

        void ApplyAtmosphere()
        {
            if (_atmosphere != null) _atmosphere.SetActive(_atmosphereOn);
        }

        public void Init(Planet planet, PlanetCamera camera, DayNightCycle dayNight, SettlementManager settlements)
        {
            _planet = planet;
            _camera = camera;
            _dayNight = dayNight;
            _settlements = settlements;
            WindSway.CameraTransform = camera.transform;
            BuildAtmosphere();
            BuildStars();
            BuildClouds();
            BuildRain();
            SetupPostProcessing();
            ApplyPostProcessing();
            ApplyClouds();
            ApplyShadows();
            ApplyAtmosphere();
        }

        void BuildAtmosphere()
        {
            var mat = MaterialFactory.Atmosphere();
            if (mat == null) return;
            var go = new GameObject("Atmosphere");
            _atmosphere = go;
            go.transform.SetParent(_planet.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = PlanetBuilder.BuildSphere(24, _planet.Data.Radius * 1.075f, "Atmosphere");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>
        /// The sky. Stage 30 (owner): 1400 square white-yellow quads became 4200 round stars of five colours (blue giants,
        /// white, yellow, orange and red stars) of different sizes, a few bright ones among them, and the soft band of a
        /// galaxy across the sky. The quads were drawn as squares (no round fade): they now use the round particle fade.
        /// </summary>
        void BuildStars()
        {
            _starMat = MaterialFactory.NewGlow(Color.white, 1.6f, false, true, 1);
            if (_starMat == null) return;
            var rng = new System.Random(77);
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            Color[] kinds = { new Color(0.62f, 0.75f, 1f), new Color(0.95f, 0.96f, 1f), new Color(1f, 0.95f, 0.78f), new Color(1f, 0.8f, 0.55f), new Color(1f, 0.6f, 0.5f) };
            float[] weights = { 0.12f, 0.28f, 0.28f, 0.18f, 0.14f };
            Vector3 bandAxis = new Vector3(0.3f, 0.9f, 0.2f).normalized;
            void Star(Vector3 d, float s, Color c)
            {
                SphericalMath.TangentBasis(d, out var t1, out var t2);
                int b = verts.Count;
                verts.Add(d + (-t1 - t2) * s); verts.Add(d + (t1 - t2) * s); verts.Add(d + (t1 + t2) * s); verts.Add(d + (-t1 + t2) * s);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
                for (int k = 0; k < 4; k++) cols.Add(c);
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            for (int i = 0; i < 4200; i++)
            {
                Vector3 d = SphericalMath.RandomDirection(rng);
                if (i % 3 == 0)   // a third of them crowd into the band of the galaxy
                {
                    d = Vector3.ProjectOnPlane(d, bandAxis).normalized + bandAxis * (float)(rng.NextDouble() - 0.5) * 0.25f;
                    d.Normalize();
                }
                float r = (float)rng.NextDouble(), acc = 0f;
                int kind = 2;
                for (int k = 0; k < weights.Length; k++) { acc += weights[k]; if (r <= acc) { kind = k; break; } }
                bool bright = rng.NextDouble() < 0.03;
                float s = bright ? 0.008f + (float)rng.NextDouble() * 0.005f : 0.0025f + (float)System.Math.Pow(rng.NextDouble(), 3) * 0.004f;
                Color c = kinds[kind] * (bright ? 1.2f : 0.45f + (float)rng.NextDouble() * 0.55f);
                c.a = 1f;
                Star(d, s, c);
            }
            for (int i = 0; i < 90; i++)   // the soft glow of the band
            {
                Vector3 d = Vector3.ProjectOnPlane(SphericalMath.RandomDirection(rng), bandAxis).normalized;
                Star(d, 0.05f + (float)rng.NextDouble() * 0.05f, new Color(0.55f, 0.55f, 0.75f, 1f) * 0.07f);
            }
            var mesh = new Mesh { name = "Stars" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            var go = new GameObject("Stars");
            _stars = go.transform;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _starMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        void BuildClouds()
        {
            _clouds = new GameObject("Clouds").transform;
            _clouds.SetParent(_planet.transform, false);
            var rng = new System.Random(91);
            float r = _planet.Data.Radius + _planet.Data.Settings.LandHeight + 26f;
            for (int i = 0; i < 70; i++)
            {
                Vector3 d = SphericalMath.RandomDirection(rng);
                if (Mathf.Abs(d.y) > 0.92f) continue;
                var go = AssetLibrary.Cloud(rng.Next(AssetLibrary.Variants)).Spawn("Cloud", _clouds);
                go.transform.position = d * (r + (float)rng.NextDouble() * 14f);
                go.transform.rotation = Quaternion.FromToRotation(Vector3.up, d) * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                go.transform.localScale = Vector3.one * (1.2f + (float)rng.NextDouble() * 1.6f);
                var mr = go.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.On;
                _cloudRenderers.Add(mr);
            }
        }

        void BuildRain()
        {
            _rainMat = MaterialFactory.NewGlow(new Color(0.7f, 0.8f, 1f, 0.35f), 1f, false, true);
            if (_rainMat == null) return;
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            _rain = go.AddComponent<ParticleSystem>();
            _rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _rain.main;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = 32f;
            main.startSize = 0.06f;
            main.startColor = new Color(0.75f, 0.85f, 1f, 0.5f);
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = _rain.emission;
            emission.rateOverTime = 2200f;
            var shape = _rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(60f, 60f, 1f);
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = _rainMat;
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = 0.04f;
            pr.lengthScale = 1f;
        }

        void SetupPostProcessing()
        {
            var cam = _camera.Cam;
            var data = cam.GetUniversalAdditionalCameraData();
            _camData = data;
            if (data != null)
            {
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
            }
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.65f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true);
            _colorAdj = color;
            color.postExposure.Override(0.25f);
            color.contrast.Override(10f);
            color.saturation.Override(14f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.45f);
            var volume = new GameObject("PostProcessing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
            _volume = volume;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.shadowDistance < 160f)
                urp.shadowDistance = 160f;
        }

        void LateUpdate()
        {
            if (_camera == null) return;
            Vector3 camPos = _camera.transform.position;
            float alt = _camera.Altitude;
            float night = 1f - MathUtil.SmoothRange(-0.12f, 0.2f, _dayNight.SunElevation(_camera.FocusDirection));
            float space = MathUtil.SmoothRange(_camera.SettlementAltitude * 3f, _camera.RegionAltitude * 3f, alt);
            float starAlpha = Mathf.Max(night, space * 0.9f);

            if (_stars != null)
            {
                float far = _camera.Cam.farClipPlane * 0.92f;
                _stars.position = camPos;
                _stars.localScale = Vector3.one * far;
                _starMat.SetColor("_BaseColor", new Color(1f, 1f, 1f, starAlpha));
            }

            // Stage 11: the eye adapts to the dark - more exposure at night near the ground
            if (_colorAdj != null)
                _colorAdj.postExposure.Override(0.25f + night * (1f - space) * 0.9f * DayNightCycle.NightBrightness);

            if (_clouds != null && _cloudsOn)
            {
                _clouds.Rotate(Vector3.up, 0.25f * Time.deltaTime, Space.World);
                for (int i = 0; i < _cloudRenderers.Count; i++)
                {
                    var mr = _cloudRenderers[i];
                    bool near = (mr.transform.position - camPos).sqrMagnitude < 75f * 75f;
                    mr.enabled = !near;
                }
            }

            // Fog only close to the ground: atmosphere depth without greying the planet from orbit.
            float fog = 1f - MathUtil.SmoothRange(_camera.SettlementAltitude * 1.5f, _camera.RegionAltitude * 0.9f, alt);
            RenderSettings.fog = _fogOn && fog > 0.01f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = _camera.Cam.backgroundColor;
            RenderSettings.fogDensity = 0.0065f * fog;

            if (_rain != null)
            {
                bool raining = alt < _camera.RegionAltitude * 0.7f && _settlements.IsRainingNear(_camera.FocusDirection);
                Vector3 up = _camera.FocusDirection;
                _rain.transform.position = _planet.ApproxSurfacePoint(up) + up * 30f + (camPos - _planet.ApproxSurfacePoint(up)) * 0.3f;
                _rain.transform.rotation = Quaternion.FromToRotation(Vector3.forward, -up);
                if (raining && !_rain.isPlaying) _rain.Play();
                else if (!raining && _rain.isPlaying) _rain.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
