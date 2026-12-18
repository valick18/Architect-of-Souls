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
        Material _snowMat;
        Texture2D _snowTex;
        Texture2D _cloudTex90;
        Material _cloudMat90, _stormCloudMat90;
        Mesh _cloudPatchMesh90;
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
            if (_clouds != null) _clouds.gameObject.SetActive(_cloudsOn && _planetHasClouds90);
        }

        void ApplyShadows()
        {
            var sun = RenderSettings.sun;
            if (sun != null) sun.shadows = _shadows ? LightShadows.Soft : LightShadows.None;
        }

        void ApplyAtmosphere()
        {
            if (_atmosphere != null) _atmosphere.SetActive(_atmosphereOn && _planetHasAtmo90);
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
            go.AddComponent<MeshFilter>().sharedMesh = PlanetBuilder.BuildSphere(24, _planet.Data.Radius * 1.105f, "Atmosphere");   // Stage 68 (report 230405): slightly larger atmosphere shell so higher clouds stay strictly inside
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>
        /// Deep-space starfield: ~5500 crisp pinpoint stars of realistic spectral classes and varied magnitudes,
        /// subtle 4-point diffraction sparkles on the brightest hero stars, and a soft ethereal Milky Way band.
        /// </summary>
        void BuildStars()
        {
            _starMat = MaterialFactory.NewGlow(Color.white, 1.35f, false, true, 1);
            if (_starMat == null) return;
            // Stage 81: render starfield in Background queue so stars NEVER bleed or overlap on top of the planet in the Main Menu!
            _starMat.renderQueue = 1000;
            var rng = new System.Random(77);
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            // Spectral classes: O/B blue-white, A pure white, F cream, G pale gold, K warm amber, M soft coral
            Color[] kinds =
            {
                new Color(0.68f, 0.82f, 1.00f),
                new Color(0.95f, 0.97f, 1.00f),
                new Color(1.00f, 0.97f, 0.88f),
                new Color(1.00f, 0.90f, 0.70f),
                new Color(1.00f, 0.76f, 0.52f),
                new Color(0.96f, 0.62f, 0.50f)
            };
            float[] weights = { 0.14f, 0.30f, 0.24f, 0.16f, 0.10f, 0.06f };
            Vector3 bandAxis = new Vector3(0.32f, 0.88f, 0.35f).normalized;

            void Quad(Vector3 d, Vector3 uAxis, Vector3 vAxis, float su, float sv, Color c)
            {
                int b = verts.Count;
                verts.Add(d - uAxis * su - vAxis * sv);
                verts.Add(d + uAxis * su - vAxis * sv);
                verts.Add(d + uAxis * su + vAxis * sv);
                verts.Add(d - uAxis * su + vAxis * sv);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
                for (int k = 0; k < 4; k++) cols.Add(c);
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }

            void Star(Vector3 d, float s, Color c)
            {
                SphericalMath.TangentBasis(d, out var t1, out var t2);
                Quad(d, t1, t2, s, s, c);
            }

            // 1. Soft, wide, ultra-subtle Milky Way galactic dust wisps (drawn first, behind stars)
            for (int i = 0; i < 140; i++)
            {
                Vector3 d = Vector3.ProjectOnPlane(SphericalMath.RandomDirection(rng), bandAxis).normalized;
                float spread = ((float)rng.NextDouble() + (float)rng.NextDouble() - 1f) * 0.16f;
                d = (d + bandAxis * spread).normalized;
                float size = 0.09f + (float)rng.NextDouble() * 0.11f;
                bool warmCore = rng.NextDouble() < 0.25;
                Color dust = warmCore
                    ? new Color(0.55f, 0.48f, 0.68f, 1f) * (0.022f + (float)rng.NextDouble() * 0.016f)
                    : new Color(0.36f, 0.46f, 0.72f, 1f) * (0.020f + (float)rng.NextDouble() * 0.018f);
                dust.a = 1f;
                Star(d, size, dust);
            }

            // 2. Crisp pinpoint starfield (~5500 stars)
            int heroCount = 0;
            for (int i = 0; i < 5500; i++)
            {
                Vector3 d = SphericalMath.RandomDirection(rng);
                if (i % 3 == 0)   // ~33% concentrated softly along the Milky Way band
                {
                    float g = ((float)rng.NextDouble() + (float)rng.NextDouble() + (float)rng.NextDouble() - 1.5f) * 0.16f;
                    d = (Vector3.ProjectOnPlane(d, bandAxis).normalized + bandAxis * g).normalized;
                }
                float r = (float)rng.NextDouble(), acc = 0f;
                int kind = 1;
                for (int k = 0; k < weights.Length; k++) { acc += weights[k]; if (r <= acc) { kind = k; break; } }

                double tier = rng.NextDouble();
                if (tier < 0.008 && heroCount < 45)
                {
                    // Hero bright star: crisp hot core + soft colored halo + delicate 4-point sparkle
                    heroCount++;
                    float sCore = 0.0020f + (float)rng.NextDouble() * 0.0010f;
                    SphericalMath.TangentBasis(d, out var t1, out var t2);
                    Color halo = kinds[kind] * 0.42f; halo.a = 1f;
                    Color core = Color.Lerp(kinds[kind], Color.white, 0.65f) * 1.35f; core.a = 1f;
                    Color spike = Color.Lerp(kinds[kind], Color.white, 0.45f) * 0.55f; spike.a = 1f;
                    Quad(d, t1, t2, sCore * 2.4f, sCore * 2.4f, halo);
                    Quad(d, t1, t2, sCore * 4.2f, sCore * 0.42f, spike);
                    Quad(d, t1, t2, sCore * 0.42f, sCore * 4.2f, spike);
                    Quad(d, t1, t2, sCore, sCore, core);
                }
                else if (tier < 0.13)
                {
                    // Medium star: clean pinpoint
                    float s = 0.0014f + (float)rng.NextDouble() * 0.0009f;
                    Color c = kinds[kind] * (0.65f + (float)rng.NextDouble() * 0.45f);
                    c.a = 1f;
                    Star(d, s, c);
                }
                else
                {
                    // Faint background star: tiny crisp pinpoint
                    float mag = (float)System.Math.Pow(rng.NextDouble(), 2.2);
                    float s = 0.00075f + mag * 0.00070f;
                    Color c = kinds[kind] * (0.28f + mag * 0.52f);
                    c.a = 1f;
                    Star(d, s, c);
                }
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

        static Texture2D BuildEarthCloudShellTex90()
        {
            // Stage 90 (report_20261210_114424): Realistic seamless spherical weather-front cloud texture (domain-warped 5-octave 3D noise!)
            // Looks like real Earth clouds (sweeping cyclones, soft wispy fronts, translucent edges — ZERO plastic balls!)
            const int W = 512, H = 256;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true)
            {
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                float phi = (v - 0.5f) * Mathf.PI; // -pi/2 .. +pi/2
                float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                // Trade-wind latitude bands + polar thinning
                float latBand = 1f - Mathf.SmoothStep(0.78f, 0.98f, Mathf.Abs(sp)) * 0.45f;
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float th = u * Mathf.PI * 2f;
                    // Seamless 3D unit-sphere coordinates (zero UV seam at longitude 0/360!)
                    Vector3 d = new Vector3(cp * Mathf.Cos(th), sp, cp * Mathf.Sin(th));

                    // Domain warping for authentic swirling atmospheric fronts & jet-stream curls
                    float wx = Noise3D.Fbm(d * 2.4f + new Vector3(1.7f, 0.3f, 2.1f), 401, 3) - 0.5f;
                    float wy = Noise3D.Fbm(d * 2.4f + new Vector3(5.3f, 2.9f, 1.1f), 409, 3) - 0.5f;
                    float wz = Noise3D.Fbm(d * 2.4f + new Vector3(2.8f, 6.1f, 4.4f), 419, 3) - 0.5f;
                    Vector3 q = d * 3.1f + new Vector3(wx, wy, wz) * 1.45f;

                    float nMain = Noise3D.Fbm(q, 503, 5);
                    float nWisp = Noise3D.Fbm(q * 2.8f + new Vector3(3.2f, 1.4f, 0.9f), 521, 3);
                    float raw = (nMain * 0.72f + nWisp * 0.28f) * latBand;

                    // Crisp realistic cloud coverage (~42% sky covered, soft wispy semi-transparent borders)
                    float cov = Mathf.Clamp01((raw - 0.37f) * 3.2f);
                    float alpha = Mathf.Pow(cov, 0.95f) * 0.92f;
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                    byte shade = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(226f, 255f, cov)), 0, 255);
                    px[y * W + x] = new Color32(shade, shade, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static Mesh BuildUvCloudSphere90(float radius)
        {
            const int latSegs = 40, lonSegs = 80;
            var verts = new Vector3[(latSegs + 1) * (lonSegs + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[latSegs * lonSegs * 6];
            int vi = 0;
            for (int iy = 0; iy <= latSegs; iy++)
            {
                float v = iy / (float)latSegs;
                float phi = (v - 0.5f) * Mathf.PI;
                float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                for (int ix = 0; ix <= lonSegs; ix++)
                {
                    float u = ix / (float)lonSegs;
                    float th = u * Mathf.PI * 2f;
                    verts[vi] = new Vector3(cp * Mathf.Cos(th), sp, cp * Mathf.Sin(th)) * radius;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }
            int ti = 0, stride = lonSegs + 1;
            for (int iy = 0; iy < latSegs; iy++)
                for (int ix = 0; ix < lonSegs; ix++)
                {
                    int a = iy * stride + ix, b = a + 1, c = a + stride, d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            var m = new Mesh { name = "EarthCloudShell90" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            return m;
        }

        bool _planetHasAtmo90 = true;
        bool _planetHasClouds90 = true;
        readonly List<Transform> _cloudTransforms90 = new List<Transform>();
        readonly List<Vector3> _cloudBaseScales90 = new List<Vector3>();

        /// <summary>Stage 90: controls atmosphere halo and clouds per planet based on terraforming stage.</summary>
        public void SetPlanetEnvironment90(bool hasAtmosphere, bool hasClouds)
        {
            _planetHasAtmo90 = hasAtmosphere;
            _planetHasClouds90 = hasClouds;
            if (_atmosphere != null) _atmosphere.SetActive(_atmosphereOn && _planetHasAtmo90);
            if (_clouds != null) _clouds.gameObject.SetActive(_cloudsOn && _planetHasClouds90);
        }

        void BuildClouds()
        {
            _clouds = new GameObject("Clouds").transform;
            _clouds.SetParent(_planet.transform, false);
            _cloudRenderers.Clear();
            _cloudTransforms90.Clear();
            _cloudBaseScales90.Clear();

            float baseR = _planet.Data.Radius;
            _cloudTex90 = BuildEarthCloudShellTex90();
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            _cloudMat90 = new Material(sh);
            if (_cloudMat90.HasProperty("_BaseMap")) _cloudMat90.SetTexture("_BaseMap", _cloudTex90);
            if (_cloudMat90.HasProperty("_MainTex")) _cloudMat90.SetTexture("_MainTex", _cloudTex90);
            if (_cloudMat90.HasProperty("_BaseColor")) _cloudMat90.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.78f));
            if (_cloudMat90.HasProperty("_Color")) _cloudMat90.SetColor("_Color", new Color(1f, 1f, 1f, 0.78f));
            if (_cloudMat90.HasProperty("_Surface")) _cloudMat90.SetFloat("_Surface", 1f);
            if (_cloudMat90.HasProperty("_Blend")) _cloudMat90.SetFloat("_Blend", 0f);
            if (_cloudMat90.HasProperty("_SrcBlend")) _cloudMat90.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (_cloudMat90.HasProperty("_DstBlend")) _cloudMat90.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (_cloudMat90.HasProperty("_ZWrite")) _cloudMat90.SetFloat("_ZWrite", 0f);
            if (_cloudMat90.HasProperty("_Cull")) _cloudMat90.SetFloat("_Cull", 0f);
            _cloudMat90.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _cloudMat90.renderQueue = 3010;

            var shellGo = new GameObject("EarthCloudShell90");
            shellGo.transform.SetParent(_clouds, false);
            // Stage 91 (report 114848): raise cloud deck cleanly above the highest mountain peaks so clouds NEVER clip through mountains!
            shellGo.AddComponent<MeshFilter>().sharedMesh = BuildUvCloudSphere90(baseR + 34f);
            var mr = shellGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _cloudMat90;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _cloudRenderers.Add(mr);
        }

        Texture2D BuildSnowflakeTex73()
        {
            // Stage 81: Crisp 6-pointed crystalline snowflake with soft fluffy halo (no plain dots!)
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float c = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - c) / c, dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f) { tex.SetPixel(x, y, Color.clear); continue; }
                    float ang = Mathf.Atan2(dy, dx);
                    // 6-fold crystal symmetry + subtle feathery side-branches
                    float spokes = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 3f)), 10f);
                    float branches = Mathf.Pow(Mathf.Abs(Mathf.Cos((ang + r * 2.2f) * 3f)), 8f) * Mathf.SmoothStep(0.25f, 0.7f, r);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - r * 1.15f), 2.0f);
                    float crystal = Mathf.Clamp01((spokes * 0.85f + branches * 0.45f) * (1f - r) * 1.65f);
                    float softHalo = Mathf.Pow(1f - r, 2.6f) * 0.35f;
                    float a = Mathf.Clamp01(Mathf.Max(core, crystal) + softHalo);
                    tex.SetPixel(x, y, new Color(0.97f, 0.99f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        void BuildRain()
        {
            _rainMat = MaterialFactory.NewGlow(new Color(0.7f, 0.8f, 1f, 0.35f), 1f, false, true);
            if (_rainMat == null) return;
            // Stage 73 (report 183711): soft circular radial snowflake material so winter snow NEVER renders as ugly squares!
            _snowTex = BuildSnowflakeTex73();
            Shader snowSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (snowSh != null)
            {
                _snowMat = new Material(snowSh);
                if (_snowMat.HasProperty("_BaseMap")) _snowMat.SetTexture("_BaseMap", _snowTex);
                if (_snowMat.HasProperty("_MainTex")) _snowMat.SetTexture("_MainTex", _snowTex);
                if (_snowMat.HasProperty("_Surface")) _snowMat.SetFloat("_Surface", 1f); // Transparent
                if (_snowMat.HasProperty("_Blend")) _snowMat.SetFloat("_Blend", 0f);     // Alpha
                if (_snowMat.HasProperty("_SrcBlend")) _snowMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (_snowMat.HasProperty("_DstBlend")) _snowMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (_snowMat.HasProperty("_ZWrite")) _snowMat.SetFloat("_ZWrite", 0f);
                _snowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _snowMat.renderQueue = 3000;
            }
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
            bloom.threshold.Override(0.92f);
            bloom.intensity.Override(0.62f);
            bloom.scatter.Override(0.68f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true);
            _colorAdj = color;
            color.postExposure.Override(0.26f);
            color.contrast.Override(14f);
            color.saturation.Override(20f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.50f);
            var volume = new GameObject("PostProcessing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
            _volume = volume;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.shadowDistance < 260f)
                urp.shadowDistance = 260f;
        }

        void LateUpdate()
        {
            if (_camera == null) return;
            if (VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife)
            {
                if (_stars != null && _stars.gameObject.activeSelf) _stars.gameObject.SetActive(false);
                if (_rain != null && _rain.isPlaying) _rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (_colorAdj != null) _colorAdj.postExposure.Override(0.25f);
                return;
            }
            if (_stars != null && !_stars.gameObject.activeSelf) _stars.gameObject.SetActive(true);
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

            // Stage 11 + 68 + 89: gentle night exposure so foliage stays dark while village lights pop
            if (_colorAdj != null)
                _colorAdj.postExposure.Override(0.18f + night * night * (1f - space) * 0.28f * DayNightCycle.NightBrightness);

            if (_clouds != null && _cloudsOn && _planetHasClouds90)
            {
                _clouds.Rotate(Vector3.up, 0.28f * Time.deltaTime, Space.World);
                // Smoothly fade the real-life atmospheric cloud shell: clearly visible in Region & Planet orbit,
                // seamlessly fading out only as the camera descends close into a settlement!
                float cloudVis = MathUtil.SmoothRange(_camera.SettlementAltitude * 0.85f, _camera.RegionAltitude * 0.65f, alt);
                float dayLit = Mathf.Lerp(0.36f, 1.0f, 1f - night);
                if (_cloudMat90 != null)
                {
                    Color c = new Color(0.98f * dayLit, 0.99f * dayLit, 1.00f * dayLit, 0.88f * cloudVis);
                    if (_cloudMat90.HasProperty("_BaseColor")) _cloudMat90.SetColor("_BaseColor", c);
                    if (_cloudMat90.HasProperty("_Color")) _cloudMat90.SetColor("_Color", c);
                }
                bool anyVisible = cloudVis > 0.02f;
                for (int i = 0; i < _cloudRenderers.Count; i++)
                    if (_cloudRenderers[i] != null && _cloudRenderers[i].enabled != anyVisible)
                        _cloudRenderers[i].enabled = anyVisible;
            }

            // Fog only close to the ground: atmosphere depth without greying the planet from orbit.
            float fog = 1f - MathUtil.SmoothRange(_camera.SettlementAltitude * 1.5f, _camera.RegionAltitude * 0.9f, alt);
            RenderSettings.fog = _fogOn && fog > 0.01f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = _camera.Cam.backgroundColor;
            RenderSettings.fogDensity = 0.0065f * fog;

            if (_rain != null)
            {
                // Stage 72 + 73 (reports 170020, 173355, 173915, 174029):
                // Acid precipitation: bright glowing toxic green (drifting radioactive snow in Winter, thick acid rain in warm seasons, visible from higher altitude).
                // Normal precipitation: drifting white snowflakes in Winter, rain streaks in warm seasons.
                bool acid = _settlements != null && _settlements.IsAcidRainNear71(_camera.FocusDirection);
                float maxAlt = acid ? _camera.RegionAltitude * 2.4f : _camera.RegionAltitude * 1.65f;
                bool raining = alt < maxAlt && (acid || _settlements.IsRainingNear(_camera.FocusDirection));
                if (raining)
                {
                    bool winter = SeasonSystem.IsLocalWinter90(_camera.FocusDirection);
                    var rm = _rain.main;
                    var pr = _rain.GetComponent<ParticleSystemRenderer>();
                    if (winter)
                    {
                        // Stage 90 (reports 111627 & 111656): realistic fine soft snowflakes (0.07..0.15m, NOT 0.44m giant stars!)
                        rm.startLifetime = 5.5f;
                        rm.startSpeed = acid ? 5.0f : new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
                        rm.startSize = acid ? new ParticleSystem.MinMaxCurve(0.14f, 0.24f) : new ParticleSystem.MinMaxCurve(0.07f, 0.15f);
                        rm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                        rm.startColor = acid ? new Color(0.24f, 1.0f, 0.16f, 0.90f) : new Color(0.97f, 0.99f, 1f, 0.78f);
                        var rotLife = _rain.rotationOverLifetime;
                        rotLife.enabled = true;
                        rotLife.z = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);
                        var noise = _rain.noise;
                        noise.enabled = true;
                        noise.strength = 1.6f;
                        noise.frequency = 0.35f;
                        noise.scrollSpeed = 0.45f;
                        if (_snowMat != null)
                        {
                            Color sc = acid ? new Color(0.24f, 1.0f, 0.16f, 0.95f) : new Color(0.98f, 0.99f, 1f, 0.95f);
                            if (_snowMat.HasProperty("_BaseColor")) _snowMat.SetColor("_BaseColor", sc);
                            if (_snowMat.HasProperty("_Color")) _snowMat.SetColor("_Color", sc);
                            if (pr != null) pr.sharedMaterial = _snowMat;
                        }
                        if (pr != null) pr.renderMode = ParticleSystemRenderMode.Billboard;
                    }
                    else
                    {
                        var rotLife = _rain.rotationOverLifetime; rotLife.enabled = false;
                        var noise = _rain.noise; noise.enabled = false;
                        rm.startLifetime = 1.15f;
                        rm.startSpeed = 32f;
                        rm.startSize = acid ? 0.13f : 0.06f;
                        rm.startColor = acid ? new Color(0.24f, 1.0f, 0.16f, 0.90f) : new Color(0.75f, 0.85f, 1f, 0.5f);
                        if (_rainMat != null)
                        {
                            _rainMat.SetColor("_BaseColor", acid ? new Color(0.22f, 1.0f, 0.14f, 0.85f) : new Color(0.7f, 0.8f, 1f, 0.35f));
                            if (pr != null) pr.sharedMaterial = _rainMat;
                        }
                        if (pr != null) pr.renderMode = ParticleSystemRenderMode.Stretch;
                    }
                }
                Vector3 up = _camera.FocusDirection;
                _rain.transform.position = _planet.ApproxSurfacePoint(up) + up * 30f + (camPos - _planet.ApproxSurfacePoint(up)) * 0.3f;
                _rain.transform.rotation = Quaternion.FromToRotation(Vector3.forward, -up);
                if (raining && !_rain.isPlaying) _rain.Play();
                else if (!raining && _rain.isPlaying) _rain.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
