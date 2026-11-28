using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Settlements;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 12: the seasons are visible. Grass and leaves blend smoothly through the year: fresh light green in
    /// spring, full green in summer, orange / red / yellow crowns and dry grass in autumn, snow on the ground and on
    /// the trees in winter (weaker near the equator, where winter is only a little greyer). Snow falls around the
    /// camera in winter outside the tropics. The change is done by swapping cached materials (SRP-batcher friendly),
    /// 32 steps per year. A notification greets every new season.
    /// </summary>
    public sealed class SeasonSystem : MonoBehaviour
    {
        const int StepsPerYear = 32;

        SimulationClock _clock;
        Planet _planet;
        SettlementManager _settlements;
        float _timer;
        int _step = -1;
        Season _lastSeason;
        bool _seasonInit;
        readonly Dictionary<Renderer, Material[]> _orig = new Dictionary<Renderer, Material[]>();
        readonly Dictionary<Renderer, Material[]> _applied = new Dictionary<Renderer, Material[]>();
        readonly List<Renderer> _scratch = new List<Renderer>();
        ParticleSystem _snow;
        float _snowRate;

        public static SeasonSystem Instance { get; private set; }

        static readonly string[] SeasonGreeting =
        {
            "Настала весна: тане сніг, зеленіє трава, ягоди ростуть швидше.",
            "Настало літо: тепло, довгі дні, найкращий час для полювання й рибалки.",
            "Настала осінь: листя жовтіє й червоніє, частіше йдуть дощі — час збирати запаси.",
            "Настала зима: випав сніг, ягід немає, люди їдять запаси й гріються біля вогнищ."
        };

        public void Init(SimulationClock clock, Planet planet, SettlementManager settlements)
        {
            Instance = this;
            _clock = clock;
            _planet = planet;
            _settlements = settlements;
        }

        /// <summary>Stage 68: immediately syncs seasonal terrain &amp; nature colors on save load so the planet never flashes 0.8s later!</summary>
        public void SyncImmediately68()
        {
            if (_clock == null || _planet == null) return;
            var t = _clock.State;
            _lastSeason = t.Season;
            _seasonInit = true;
            int step = Mathf.FloorToInt(t.YearProgress * StepsPerYear) % StepsPerYear;
            _step = step;
            _timer = 0.8f;
            float year = (step + 0.5f) / StepsPerYear;
            ApplyTerrain(year, true);
            ApplyNature(year, true);
        }

        void Update()
        {
            using var perf = new PerfScope(PerfProbe.Seasons);   // Stage 30: profiling
            if (_clock == null || _planet == null) return;
            var t = _clock.State;
            if (!_seasonInit) { _lastSeason = t.Season; _seasonInit = true; }
            else if (t.Season != _lastSeason)
            {
                _lastSeason = t.Season;
                if (_settlements != null && _settlements.TotalPopulation > 0) Notifications.Post(SeasonGreeting[(int)t.Season]);
            }
            UpdateSnow(t);
            _timer -= Time.unscaledDeltaTime;
            int step = Mathf.FloorToInt(t.YearProgress * StepsPerYear) % StepsPerYear;
            bool force = step != _step;
            if (!force && _timer > 0f) return;
            _timer = 3.5f;
            _step = step;
            float year = (step + 0.5f) / StepsPerYear;
            ApplyTerrain(year, force);
            ApplyNature(year, force);
        }

        // ---------------------------------------------------------------- colour keys

        /// <summary>Stage 44: sharp seasonal plateau so spring/summer/autumn/winter look unmistakable from day 1 of each season.</summary>
        static void Weights(float year, out float spring, out float summer, out float autumn, out float winter)
        {
            spring = summer = autumn = winter = 0f;
            float x = Mathf.Repeat(year, 1f) * 4f;   // 0..1 Spring, 1..2 Summer, 2..3 Autumn, 3..4 Winter
            int cur = Mathf.FloorToInt(x) % 4;
            float frac = x - Mathf.Floor(x);
            int next = (cur + 1) % 4;
            // Stay 100% in the current season for the first 75% of the season, then smoothly transition over the last 25%.
            // Stage 74 (report 180120): NEVER blend Autumn into Winter snow while the season is still Autumn!
            float blend = (cur != 2 && frac > 0.75f) ? Mathf.SmoothStep(0f, 1f, (frac - 0.75f) / 0.25f) : 0f;
            Set(cur, 1f - blend, ref spring, ref summer, ref autumn, ref winter);
            Set(next, blend, ref spring, ref summer, ref autumn, ref winter);
        }

        static void Set(int i, float w, ref float sp, ref float su, ref float au, ref float wi)
        {
            if (i == 0) sp += w; else if (i == 1) su += w; else if (i == 2) au += w; else wi += w;
        }

        /// <summary>Stage 30: the season step now (-1 before the first update) and its point in the year (for WildNature).</summary>
        public static int CurrentStep => Instance != null ? Instance._step : -1;
        public static float YearOfStep(int step) => (step + 0.5f) / StepsPerYear;

        /// <summary>Stage 30: the seasonal version of one material (green ones only), as Apply does for renderers.</summary>
        public static Material Seasonal(Material om, float year, bool foliage, float cold, int hash)
        {
            if (om == null || !om.HasProperty("_BaseColor")) return om;
            Color c = om.GetColor("_BaseColor");
            if (!IsGreen(c)) return om;
            float smooth = om.HasProperty("_Smoothness") ? om.GetFloat("_Smoothness") : 0.1f;
            return MaterialFactory.GetLit(Tint(c, year, foliage, cold, hash), smooth, 0f);
        }

        static bool IsGreen(Color c) => c.g > 0.14f && c.g > c.r * 0.88f && c.g > c.b * 1.08f;
        // Stage 67: preserve God-cooled glacier frost (high blue relative to red) and God-warmed warm-ochre zones across seasons!
        static bool IsLocalizedFrost67(Color c) => c.b > 0.86f && c.b - c.r > 0.09f;
        static bool IsLocalizedWarm67(Color c) => c.r > 0.68f && c.g > 0.58f && c.b < 0.42f && c.r > c.g;
        static bool IsSnowTerrain49(Color c) => c.r > 0.86f && c.g > 0.88f && c.b > 0.90f && !IsLocalizedFrost67(c);
        static bool IsSeasonableTerrain(Color c) => !IsLocalizedFrost67(c) && !IsLocalizedWarm67(c) && ((c.g > 0.14f && c.g > c.b * 1.04f && c.r < 0.86f) || IsSnowTerrain49(c));

        /// <summary>Stage 43 + 49: vivid seasonal palette; polar snow melts into tundra/grass in warm summer.</summary>
        static Color Tint(Color c, float year, bool foliage, float coldness, int hash)
        {
            Weights(year, out float sp, out float su, out float au, out float wi);
            Color baseC = (!foliage && IsSnowTerrain49(c)) ? new Color(0.46f, 0.56f, 0.36f) : c;
            // Spring: fresh bright blossom-green
            Color spring = Color.Lerp(baseC, foliage ? new Color(0.42f, 0.82f, 0.30f) : new Color(0.44f, 0.76f, 0.32f), foliage ? 0.42f : 0.34f);
            // Summer: rich deep warm green (no snow lying on summer ground!)
            Color summer = Color.Lerp(baseC, foliage ? new Color(0.18f, 0.56f, 0.16f) : new Color(0.26f, 0.58f, 0.20f), 0.28f);
            // Autumn: golden amber, crimson & russet foliage + dry golden grass
            Color autumn;
            if (foliage)
            {
                int k = Mathf.Abs(hash) % 3;
                Color leaf = k == 0 ? new Color(0.92f, 0.50f, 0.10f) : k == 1 ? new Color(0.82f, 0.20f, 0.10f) : new Color(0.92f, 0.78f, 0.18f);
                autumn = Color.Lerp(c, leaf, 0.88f * Mathf.Lerp(0.65f, 1f, coldness));
            }
            else autumn = Color.Lerp(c, new Color(0.72f, 0.56f, 0.24f), 0.68f * Mathf.Lerp(0.65f, 1f, coldness));
            // Winter: crisp white snow blanket on ground & frosted snow-laden trees
            Color snow = new Color(0.93f, 0.95f, 0.98f);
            Color winter = Color.Lerp(Color.Lerp(c, new Color(0.60f, 0.62f, 0.64f), 0.35f), snow, (foliage ? 0.78f : 0.88f) * Mathf.Lerp(0.55f, 1f, coldness));
            Color r = spring * sp + summer * su + autumn * au + winter * wi;
            // quantize: keeps the material cache small
            return new Color(Mathf.Round(r.r * 48f) / 48f, Mathf.Round(r.g * 48f) / 48f, Mathf.Round(r.b * 48f) / 48f, 1f);
        }

        static float Coldness(Vector3 dir)
        {
            float lat = Mathf.Abs(dir.normalized.y);   // 0 equator, 1 pole
            return Mathf.Clamp01(0.38f + lat * 0.85f);
        }

        // ---------------------------------------------------------------- applying

        /// <summary>Stage 67: tints one newly rebuilt PlanetChunk synchronously so terrain editing NEVER flashes white/raw.</summary>
        public void ApplyChunkImmediate67(PlanetChunk ch)
        {
            if (ch == null || ch.Renderer == null || _planet == null || _clock == null) return;
            int step = _step >= 0 ? _step : (Mathf.FloorToInt(_clock.State.YearProgress * StepsPerYear) % StepsPerYear);
            float year = (step + 0.5f) / StepsPerYear;
            float cold = Coldness(ch.Renderer.bounds.center - _planet.Center);
            _orig.Remove(ch.Renderer);
            _applied.Remove(ch.Renderer);
            Apply(ch.Renderer, year, false, cold, true);
        }

        void ApplyTerrain(float year, bool force)
        {
            var chunks = _planet.Chunks;
            for (int i = 0; i < chunks.Count; i++)
            {
                var ch = chunks[i];
                if (ch == null || ch.Renderer == null) continue;
                float cold = Coldness(ch.Renderer.bounds.center - _planet.Center);
                Apply(ch.Renderer, year, false, cold, force);
            }
        }

        void ApplyNature(float year, bool force)
        {
            if (_settlements == null) return;
            foreach (var root in _settlements.NatureRoots)
            {
                if (root == null || !root.gameObject.activeInHierarchy) continue;
                float cold = Coldness(root.position - _planet.Center);
                _scratch.Clear();
                root.GetComponentsInChildren(true, _scratch);
                for (int i = 0; i < _scratch.Count; i++) Apply(_scratch[i], year, true, cold, force);
            }
            // Stage 50: iterate cached GroundDetails.All directly (zero FindFirstObjectByType cost, tints every settlement)
            var allGd = GroundDetails.All;
            for (int g = 0; g < allGd.Count; g++)
            {
                var gd = allGd[g];
                if (gd == null || !gd.gameObject.activeInHierarchy) continue;
                _scratch.Clear();
                gd.GetComponentsInChildren(true, _scratch);
                for (int i = 0; i < _scratch.Count; i++)
                {
                    var r = _scratch[i];
                    if (r == null) continue;
                    Apply(r, year, true, Coldness(r.bounds.center - _planet.Center), force);
                }
            }
        }

        void Apply(Renderer r, float year, bool foliage, float cold, bool force)
        {
            if (r == null) return;
            if (!force && !Planet.CollidersDirty && _orig.ContainsKey(r)) return;
            var cur = r.sharedMaterials;
            bool known = _orig.TryGetValue(r, out var orig);
            if (known && _applied.TryGetValue(r, out var app) && !Same(cur, app)) known = false;   // rebuilt (terrain edit, regrowth)
            if (!known) { orig = cur; _orig[r] = orig; force = true; }
            if (!force) return;
            var mats = new Material[orig.Length];
            bool any = false;
            int hash = r.GetHashCode();
            for (int m = 0; m < orig.Length; m++)
            {
                var om = orig[m];
                if (om == null || !om.HasProperty("_BaseColor")) { mats[m] = om; continue; }
                Color c = om.GetColor("_BaseColor");
                if (foliage ? !IsGreen(c) : !IsSeasonableTerrain(c)) { mats[m] = om; continue; }
                float smooth = om.HasProperty("_Smoothness") ? om.GetFloat("_Smoothness") : 0.1f;
                mats[m] = MaterialFactory.GetLit(Tint(c, year, foliage, cold, hash + m * 7), smooth, 0f);
                any = true;
            }
            if (!any) { _applied[r] = cur; return; }
            r.sharedMaterials = mats;
            _applied[r] = mats;
        }

        static bool Same(Material[] a, Material[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // ---------------------------------------------------------------- snowfall

        void UpdateSnow(SimulationTime t)
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;
            Weights(t.YearProgress, out _, out _, out _, out float wi);
            Vector3 up = (cam.transform.position - _planet.Center).normalized;
            float alt = (cam.transform.position - _planet.Center).magnitude - _planet.Data.Radius;
            float want = wi > 0.35f && alt < 160f ? Mathf.Clamp01((wi - 0.35f) / 0.4f) * Coldness(up) * 500f : 0f;
            if (want <= 1f && _snow == null) return;
            if (_snow == null) CreateSnow();
            _snowRate = Mathf.MoveTowards(_snowRate, want, Time.unscaledDeltaTime * 200f);
            var em = _snow.emission;
            em.rateOverTime = _snowRate;
            _snow.transform.SetPositionAndRotation(cam.transform.position + up * 9f, Quaternion.FromToRotation(Vector3.up, up));
        }

        void CreateSnow()
        {
            var go = new GameObject("Snowfall");
            _snow = go.AddComponent<ParticleSystem>();
            _snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _snow.main;
            main.loop = true;
            main.startLifetime = 6f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.gravityModifier = 0f;
            var shape = _snow.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 1f, 40f);
            var vel = _snow.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.8f, -1.2f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var em = _snow.emission;
            em.rateOverTime = 0f;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            // Stage 73 (report 222326): soft circular snowflake texture + transparent blend so ambient winter snow NEVER renders as squares!
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float c = 31.5f;
            for (int ty = 0; ty < 64; ty++)
                for (int tx = 0; tx < 64; tx++)
                {
                    float dx = (tx - c) / c, dy = (ty - c) / c;
                    float r2 = dx * dx + dy * dy;
                    float a = r2 >= 1f ? 0f : Mathf.Pow(1f - r2, 1.85f);
                    tex.SetPixel(tx, ty, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            Material m = shader != null ? new Material(shader) : MaterialFactory.GetLit(Color.white, 0f, 1.2f);
            if (shader != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.98f, 0.99f, 1f, 0.92f));
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
                if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3000;
            }
            pr.sharedMaterial = m;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            _snow.Play();
        }
    }
}
