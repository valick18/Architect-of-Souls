using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;

namespace VillageLife.God
{
    /// <summary>
    /// Runtime state of the god's wrath and of long disasters (drought, curse, harsh winter, burning buildings),
    /// per settlement id. Timers are game minutes. Not saved: a load clears every running disaster (by design).
    /// Ticked hourly by SettlementManager.WrathHourly (called from GodPowers).
    /// </summary>
    public static class WrathState
    {
        /// <summary>Settlement id -> game minute when the drought ends (no rain, more thirst, fish fade).</summary>
        public static readonly Dictionary<int, double> DroughtUntil = new Dictionary<int, double>();
        /// <summary>Settlement id -> game minute when the curse ends (sadness, work slower).</summary>
        public static readonly Dictionary<int, double> CurseUntil = new Dictionary<int, double>();
        /// <summary>Settlement id -> game minute when the harsh winter ends (double food use, berries stop).</summary>
        public static readonly Dictionary<int, double> ColdUntil = new Dictionary<int, double>();
        /// <summary>Building id -> game minute when the fire burns out.</summary>
        public static readonly Dictionary<int, double> FireUntil = new Dictionary<int, double>();

        public static bool Active(Dictionary<int, double> map, int settlementId, double now) =>
            map.TryGetValue(settlementId, out var until) && until > now;

        public static void Extend(Dictionary<int, double> map, int id, double until)
        {
            if (map.TryGetValue(id, out var old) && old > until) return;
            map[id] = until;
        }

        public static bool IsDrought(int settlementId, double now) => Active(DroughtUntil, settlementId, now);
        public static bool IsCursed(int settlementId, double now) => Active(CurseUntil, settlementId, now);
        public static bool IsHarshWinter(int settlementId, double now) => Active(ColdUntil, settlementId, now);
        public static bool IsBurning(int buildingId, double now) => Active(FireUntil, buildingId, now);

        /// <summary>Stage 12: building id -> game minute when the fire started (for the charring of the building).</summary>
        public static readonly Dictionary<int, double> FireStarted = new Dictionary<int, double>();

        /// <summary>0 at ignition .. 1 when the fire burns out; -1 when the building is not burning.</summary>
        public static float FireProgress(int buildingId, double now)
        {
            if (!FireUntil.TryGetValue(buildingId, out var until) || until <= now) return -1f;
            if (!FireStarted.TryGetValue(buildingId, out var start)) return 0.5f;
            return Mathf.Clamp01((float)((now - start) / System.Math.Max(1.0, until - start)));
        }

        /// <summary>Work speed multiplier of a settlement (0.6 while cursed). Hook for VillagerBrain.Ability.</summary>
        public static float WorkFactor(int settlementId, double now) => IsCursed(settlementId, now) ? 0.6f : 1f;

        public static void ClearAll()
        {
            DroughtUntil.Clear();
            CurseUntil.Clear();
            ColdUntil.Clear();
            FireUntil.Clear();
            FireStarted.Clear();
        }
    }

    /// <summary>Ukrainian texts of the god's wrath.</summary>
    public static class WrathText
    {
        public static string Died(bool female) => female ? "загинула" : "загинув";
        public static string Wounded(bool female) => female ? "тяжко поранена" : "тяжко поранений";

        public static string Fear(float faith) => " Люди тремтять від страху (+" + faith.ToString("0") + " віри страху).";

        static readonly string[] Terror =
        {
            "Боги розгнівані!", "Небо карає нас!", "Чим ми прогнівили Творця?", "Помилуй нас, Боже!"
        };

        public static string Cry(int seed) => Terror[Mathf.Abs(seed) % Terror.Length];
    }

    /// <summary>
    /// Stage 12: a burning building. Flame tongues climb the walls and lick over the roof (not a hearth at the
    /// foot of the house), embers fly up, a thick smoke column billows and spreads, the light flickers. The fire
    /// grows during the first seconds; Stop() lets it die down. The building itself chars (BuildingView reads
    /// WrathState.FireProgress) and becomes a burnt frame when the fire burns out.
    /// </summary>
    public sealed class WrathFireFx : MonoBehaviour
    {
        struct Tongue { public Transform T; public Vector3 Base; public float Size, Phase; }
        struct Puff { public Transform T; public float Age, Life, Size; public Vector3 Drift; }

        readonly List<Tongue> _tongues = new List<Tongue>();
        readonly List<Puff> _smoke = new List<Puff>();
        readonly List<Puff> _embers = new List<Puff>();
        readonly List<Material> _owned = new List<Material>();
        Light _light;
        float _age, _maxAge, _seed, _fadeOut = -1f, _size, _height;
        Material _smokeMat, _emberMat;

        public static WrathFireFx Spawn(Vector3 groundPoint, Vector3 up, float size, float height = 0f, float maxRealSeconds = 900f)
        {
            var go = new GameObject("WrathFire");
            go.transform.SetPositionAndRotation(groundPoint, Quaternion.FromToRotation(Vector3.up, up));
            var fx = go.AddComponent<WrathFireFx>();
            fx.Build(size, height > 0f ? height : size * 1.15f, maxRealSeconds);
            return fx;
        }

        void Build(float size, float height, float maxRealSeconds)
        {
            _size = Mathf.Max(1f, size);
            _height = Mathf.Max(1.5f, height);
            _maxAge = maxRealSeconds;
            _seed = Random.value * 100f;
            var flameMat = MaterialFactory.NewGlow(new Color(1f, 0.42f, 0.08f, 0.9f), 3.2f, true);
            if (flameMat == null) flameMat = MaterialFactory.GetLit(new Color(1f, 0.42f, 0.08f), 0.1f, 4f);
            else _owned.Add(flameMat);
            var coreMat = MaterialFactory.GetLit(new Color(1f, 0.82f, 0.3f), 0.1f, 6f);
            float r = _size * 0.62f;
            // tongues on the walls (three heights) and over the roof
            for (int i = 0; i < 16; i++)
            {
                float a = i * 2.39996f + _seed;
                float h = i < 12 ? _height * (0.2f + 0.3f * (i % 3)) : _height * (0.85f + 0.1f * (i - 12));
                float rr = i < 12 ? r : r * 0.35f * (i - 11) * 0.5f;
                Vector3 p = new Vector3(Mathf.Cos(a) * rr, h, Mathf.Sin(a) * rr);
                float sz = _size * (i < 12 ? 0.32f : 0.42f);
                var f = PrimitiveFactory.Create("Flame", PrimitiveType.Sphere, transform, p, Vector3.one * sz, i % 3 == 0 ? coreMat : flameMat);
                DisableShadows(f);
                _tongues.Add(new Tongue { T = f.transform, Base = p, Size = sz, Phase = Random.value * 10f });
            }
            _smokeMat = MaterialFactory.Get(new Color(0.16f, 0.15f, 0.14f));
            for (int i = 0; i < 10; i++)
            {
                var sgo = PrimitiveFactory.Create("Smoke", PrimitiveType.Sphere, transform, Vector3.up * _height, Vector3.one * 0.1f, _smokeMat);
                DisableShadows(sgo);
                _smoke.Add(new Puff { T = sgo.transform, Age = i * 0.6f, Life = 6f, Size = _size * (0.6f + Random.value * 0.4f), Drift = new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f)) });
            }
            _emberMat = MaterialFactory.GetLit(new Color(1f, 0.6f, 0.2f), 0.1f, 6f);
            for (int i = 0; i < 18; i++)
            {
                var e = PrimitiveFactory.Create("Ember", PrimitiveType.Cube, transform, Vector3.up * _height * 0.5f, Vector3.one * 0.06f, _emberMat);
                DisableShadows(e);
                _embers.Add(new Puff { T = e.transform, Age = Random.value * 2.5f, Life = 2.5f, Size = 0.05f + Random.value * 0.04f, Drift = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) });
            }
            _light = new GameObject("FireLight").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.transform.localPosition = Vector3.up * (_height * 0.7f);
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.55f, 0.2f);
            _light.range = 16f + _size * 3f;
            _light.intensity = 4.5f;
        }

        static void DisableShadows(GameObject go)
        {
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Fades the fire out and destroys it.</summary>
        public void Stop() { if (_fadeOut < 0f) _fadeOut = 0f; }

        void Update()
        {
            float dt = Time.deltaTime;
            _age += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(0.35f + _age / 12f);   // the fire spreads over the first seconds
            if (_fadeOut >= 0f)
            {
                _fadeOut += Time.unscaledDeltaTime;
                k *= 1f - Mathf.Clamp01(_fadeOut / 3f);
                if (_fadeOut >= 3f) { Destroy(gameObject); return; }
            }
            else if (_age > _maxAge) Stop();
            float t = Time.time * 6f + _seed;
            for (int i = 0; i < _tongues.Count; i++)
            {
                var tg = _tongues[i];
                if (tg.T == null) continue;
                float n = Mathf.PerlinNoise(t + tg.Phase, _seed + i);
                float s = tg.Size * (0.55f + 0.6f * n) * k;
                tg.T.localScale = new Vector3(s * 0.8f, s * (1.8f + 1.2f * n), s * 0.8f);
                tg.T.localPosition = tg.Base + Vector3.up * (s * (0.6f + 0.5f * n));
            }
            for (int i = 0; i < _smoke.Count; i++)
            {
                var p = _smoke[i];
                if (p.T == null) continue;
                p.Age += dt;
                if (p.Age > p.Life) { p.Age -= p.Life; }
                float u = p.Age / p.Life;
                p.T.localPosition = new Vector3(0f, _height + u * _height * 3.2f, 0f) + p.Drift * (u * _height * 1.5f);
                p.T.localScale = Vector3.one * (p.Size * (0.6f + u * 2.4f) * k * (u > 0.8f ? (1f - u) * 5f : 1f));
                _smoke[i] = p;
            }
            for (int i = 0; i < _embers.Count; i++)
            {
                var e = _embers[i];
                if (e.T == null) continue;
                e.Age += dt;
                if (e.Age > e.Life) { e.Age = 0f; e.Drift = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)); }
                float u = e.Age / e.Life;
                e.T.localPosition = new Vector3(0f, _height * (0.4f + u * 2.2f), 0f) + e.Drift * (_size * 0.5f + u * 1.5f);
                e.T.localScale = Vector3.one * (e.Size * (1f - u) * k);
                e.T.localRotation = Quaternion.Euler(u * 400f, u * 300f, 0f);
                _embers[i] = e;
            }
            if (_light != null) _light.intensity = 4.5f * k * (0.7f + 0.5f * Mathf.PerlinNoise(_seed, t * 0.6f));
        }

        void OnDestroy()
        {
            for (int i = 0; i < _owned.Count; i++) if (_owned[i] != null) Destroy(_owned[i]);
        }
    }
}
