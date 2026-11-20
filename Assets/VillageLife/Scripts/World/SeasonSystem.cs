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
            if (_timer > 0f) return;
            _timer = 2f;
            int step = Mathf.FloorToInt(t.YearProgress * StepsPerYear) % StepsPerYear;
            bool force = step != _step;
            _step = step;
            float year = (step + 0.5f) / StepsPerYear;
            ApplyTerrain(year, force);
            ApplyNature(year, force);
        }

        // ---------------------------------------------------------------- colour keys

        /// <summary>Weights of the four season keys (centres at 1/8, 3/8, 5/8, 7/8 of the year).</summary>
        static void Weights(float year, out float spring, out float summer, out float autumn, out float winter)
        {
            spring = summer = autumn = winter = 0f;
            float x = Mathf.Repeat(year - 0.125f, 1f) * 4f;   // 0 = mid spring
            int a = Mathf.FloorToInt(x) % 4;
            float f = Mathf.SmoothStep(0f, 1f, x - Mathf.Floor(x));
            int b = (a + 1) % 4;
            Set(a, 1f - f, ref spring, ref summer, ref autumn, ref winter);
            Set(b, f, ref spring, ref summer, ref autumn, ref winter);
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

        static bool IsGreen(Color c) => c.g > 0.16f && c.g > c.r * 1.05f && c.g > c.b * 1.1f;

        /// <summary>coldness 0 (tropics) .. 1 (cold lands).</summary>
        static Color Tint(Color c, float year, bool foliage, float coldness, int hash)
        {
            Weights(year, out float sp, out float su, out float au, out float wi);
            Color spring = Color.Lerp(c, new Color(0.48f, 0.78f, 0.36f), 0.25f);
            Color autumn;
            if (foliage)
            {
                int k = Mathf.Abs(hash) % 3;
                Color leaf = k == 0 ? new Color(0.88f, 0.52f, 0.14f) : k == 1 ? new Color(0.78f, 0.26f, 0.12f) : new Color(0.86f, 0.74f, 0.24f);
                autumn = Color.Lerp(c, leaf, 0.75f * Mathf.Lerp(0.4f, 1f, coldness));
            }
            else autumn = Color.Lerp(c, new Color(0.62f, 0.55f, 0.28f), 0.45f * Mathf.Lerp(0.5f, 1f, coldness));
            Color snow = new Color(0.9f, 0.92f, 0.95f);
            Color winter = Color.Lerp(Color.Lerp(c, new Color(0.55f, 0.55f, 0.45f), 0.25f), snow, (foliage ? 0.6f : 0.72f) * coldness);
            Color r = spring * sp + c * su + autumn * au + winter * wi;
            // quantize: keeps the material cache small
            return new Color(Mathf.Round(r.r * 48f) / 48f, Mathf.Round(r.g * 48f) / 48f, Mathf.Round(r.b * 48f) / 48f, 1f);
        }

        static float Coldness(Vector3 dir)
        {
            float lat = Mathf.Abs(dir.normalized.y);   // 0 equator, 1 pole
            return Mathf.Clamp01((lat - 0.22f) / 0.35f);
        }

        // ---------------------------------------------------------------- applying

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
        }

        void Apply(Renderer r, float year, bool foliage, float cold, bool force)
        {
            if (r == null) return;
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
                if (!IsGreen(c)) { mats[m] = om; continue; }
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
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Material m = shader != null ? new Material(shader) : MaterialFactory.GetLit(Color.white, 0f, 1.2f);
            if (shader != null && m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            pr.sharedMaterial = m;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            _snow.Play();
        }
    }
}
