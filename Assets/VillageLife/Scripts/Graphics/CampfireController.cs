using UnityEngine;
using VillageLife.Core;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 25: drives the village campfire built by WorldDecorator.CreateCampfire (children "FirePit", "Flame",
    /// "FireLight"). States (same numbers as SettlementManager.Hearth*): 0 an unlit pit, 1 burning, 2 glowing embers,
    /// 3 put out for good and cleared (the pit is gone). While somebody lights it, sparks fly first, then the
    /// flames grow; a burning fire short of wood burns lower.
    /// </summary>
    public sealed class CampfireController : MonoBehaviour
    {
        public const int Unlit = 0, Lit = 1, Embers = 2, Cleared = 3;
        const int SparkCount = 7;

        Transform _pit, _flame, _grow;
        Light _light;
        float _baseRange = 24f;
        GameObject _embers;
        Transform[] _sparks;
        Vector3[] _sparkVel;
        float[] _sparkLife;
        int _state = -1;
        float _ignite = -1f;   // 0..1 while being lit, -1 otherwise
        float _fuel01 = 1f;
        float _growNow = 1f;

        /// <summary>The controller of a campfire transform (added on first use).</summary>
        public static CampfireController Attach(Transform camp)
        {
            if (camp == null) return null;
            var c = camp.GetComponent<CampfireController>();
            if (c == null)
            {
                c = camp.gameObject.AddComponent<CampfireController>();
                c.Setup();
            }
            return c;
        }

        void Setup()
        {
            _pit = transform.Find("FirePit");
            _flame = transform.Find("Flame");
            var lt = transform.Find("FireLight");
            _light = lt != null ? lt.GetComponent<Light>() : GetComponentInChildren<Light>(true);
            if (_light != null) _baseRange = _light.range;
            if (_flame != null)
            {
                // FireFlicker animates the flame's own scale, so the growth is done by a pivot above it
                _grow = new GameObject("FlameGrow").transform;
                _grow.SetParent(transform, false);
                _grow.localPosition = _flame.localPosition;
                _grow.localRotation = Quaternion.identity;
                _grow.localScale = Vector3.one;
                _flame.SetParent(_grow, false);
                _flame.localPosition = Vector3.zero;
            }
            var glow = MaterialFactory.GetLit(new Color(1f, 0.36f, 0.08f), 0.1f, 2.2f);
            _embers = PrimitiveFactory.Create("Embers", PrimitiveType.Sphere, transform, new Vector3(0f, 0.16f, 0f), new Vector3(0.8f, 0.12f, 0.8f), glow);
            _embers.SetActive(false);
            var sparkMat = MaterialFactory.GetLit(new Color(1f, 0.82f, 0.35f), 0.1f, 3f);
            _sparks = new Transform[SparkCount];
            _sparkVel = new Vector3[SparkCount];
            _sparkLife = new float[SparkCount];
            for (int i = 0; i < SparkCount; i++)
            {
                _sparks[i] = PrimitiveFactory.Create("Spark", PrimitiveType.Cube, transform, new Vector3(0f, 0.2f, 0f), Vector3.one * 0.05f, sparkMat).transform;
                _sparks[i].gameObject.SetActive(false);
            }
        }

        /// <summary>state: Unlit / Lit / Embers / Cleared; ignite01: 0..1 while being lit (else below 0); fuel01: 0..1.</summary>
        public void SetState(int state, float ignite01, float fuel01)
        {
            if (_state != state && _state >= 0 && state == Lit && _ignite < 0f && ignite01 < 0f) _growNow = 0.2f;
            if (_state < 0) _growNow = state == Lit ? 0.55f + 0.45f * fuel01 : 0f;   // first call: no fade from the default look
            _state = state;
            _ignite = ignite01;
            _fuel01 = Mathf.Clamp01(fuel01);
        }

        void Update()
        {
            if (_state < 0) return;
            float dt = Time.deltaTime;
            bool cleared = _state == Cleared;
            bool igniting = _ignite >= 0f && !cleared;
            bool burning = (_state == Lit || igniting) && !cleared;
            if (_pit != null && _pit.gameObject.activeSelf == cleared) _pit.gameObject.SetActive(!cleared);

            float target = 0f;
            if (igniting) target = Mathf.Clamp01((_ignite - 0.3f) / 0.7f);
            else if (_state == Lit) target = 0.55f + 0.45f * _fuel01;
            _growNow = Mathf.MoveTowards(_growNow, target, dt * (igniting ? 1.2f : 0.6f));
            bool flameOn = burning && _growNow > 0.03f;
            if (_flame != null && _flame.gameObject.activeSelf != flameOn) _flame.gameObject.SetActive(flameOn);
            if (_grow != null) _grow.localScale = Vector3.one * Mathf.Max(0.05f, _growNow);

            if (_light != null)
            {
                bool lightOn = !cleared && (burning || _state == Embers);
                if (_light.enabled != lightOn) _light.enabled = lightOn;
                if (flameOn) _light.range = _baseRange * (0.25f + 0.75f * _growNow);   // FireFlicker drives the intensity
                else if (lightOn)
                {
                    _light.range = 4.5f;
                    _light.intensity = 0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 1.3f, 2.7f);
                }
            }

            bool embers = !cleared && (_state == Embers || igniting && _ignite < 0.6f || _state == Lit && _fuel01 < 0.25f);
            if (_embers != null)
            {
                if (_embers.activeSelf != embers) _embers.SetActive(embers);
                if (embers)
                {
                    float p = 0.9f + 0.15f * Mathf.PerlinNoise(Time.time * 0.9f, 5.3f);
                    _embers.transform.localScale = new Vector3(0.8f * p, 0.12f, 0.8f * p);
                }
            }

            bool sparks = igniting && _ignite < 0.55f;
            if (_sparks == null) return;
            for (int i = 0; i < _sparks.Length; i++)
            {
                var s = _sparks[i];
                if (s == null) continue;
                if (!sparks) { if (s.gameObject.activeSelf) s.gameObject.SetActive(false); continue; }
                _sparkLife[i] -= dt;
                if (_sparkLife[i] <= 0f || !s.gameObject.activeSelf)
                {
                    // a new spark from the flint and the tinder
                    _sparkLife[i] = 0.25f + Random.value * 0.45f;
                    s.localPosition = new Vector3((Random.value - 0.5f) * 0.3f, 0.2f, (Random.value - 0.5f) * 0.3f);
                    _sparkVel[i] = new Vector3((Random.value - 0.5f) * 1.6f, 1.2f + Random.value * 1.8f, (Random.value - 0.5f) * 1.6f);
                    s.gameObject.SetActive(Random.value < 0.8f);
                    continue;
                }
                _sparkVel[i] += Vector3.down * 4f * dt;
                s.localPosition += _sparkVel[i] * dt;
                s.localScale = Vector3.one * (0.03f + 0.05f * Mathf.Clamp01(_sparkLife[i] * 2f));
            }
        }
    }

    /// <summary>
    /// Stage 25: a small temporary fire people light for themselves (a few logs in a ring of stones, a flame and a
    /// point light). It flares up, flickers and dies down when put out.
    /// </summary>
    public sealed class SmallFireView : MonoBehaviour
    {
        static Material s_flame, s_core;
        Transform _flame, _core;
        Light _light;
        float _seed, _age, _out = -1f;

        public static SmallFireView Create(Transform parent, Vector3 ground, Vector3 up, float yawDeg)
        {
            var go = new GameObject("SmallFire");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(ground, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, yawDeg, 0f));
            var wood = MaterialFactory.Get(new Color(0.38f, 0.25f, 0.15f));
            var burnt = MaterialFactory.Get(new Color(0.13f, 0.11f, 0.10f));
            var stone = MaterialFactory.Get(new Color(0.50f, 0.49f, 0.46f));
            for (int i = 0; i < 3; i++)
            {
                var log = PrimitiveFactory.Create("Log", PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.08f, 0.3f, 0.08f), i == 0 ? burnt : wood);
                log.transform.localRotation = Quaternion.Euler(0f, i * 60f, 0f) * Quaternion.Euler(82f, 0f, 0f);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f;
                PrimitiveFactory.Create("Stone", PrimitiveType.Sphere, go.transform, new Vector3(Mathf.Cos(a) * 0.42f, 0.04f, Mathf.Sin(a) * 0.42f), new Vector3(0.16f, 0.1f, 0.14f), stone);
            }
            if (s_flame == null) s_flame = MaterialFactory.NewGlow(new Color(1f, 0.45f, 0.12f), 2.2f, true);
            if (s_flame == null) s_flame = MaterialFactory.GetLit(new Color(1f, 0.45f, 0.12f), 0.1f, 2.5f);
            if (s_core == null) s_core = MaterialFactory.GetLit(new Color(1f, 0.85f, 0.4f), 0.1f, 3f);
            var view = go.AddComponent<SmallFireView>();
            view._flame = PrimitiveFactory.Create("Flame", PrimitiveType.Sphere, go.transform, new Vector3(0f, 0.3f, 0f), new Vector3(0.24f, 0.42f, 0.24f), s_flame).transform;
            view._core = PrimitiveFactory.Create("FlameCore", PrimitiveType.Sphere, go.transform, new Vector3(0f, 0.24f, 0f), new Vector3(0.12f, 0.26f, 0.12f), s_core).transform;
            var light = new GameObject("SmallFireLight").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.58f, 0.25f);
            light.range = 8f;
            light.intensity = 1.6f;
            light.shadows = LightShadows.None;
            view._light = light;
            view._seed = Random.value * 10f;
            return view;
        }

        /// <summary>The fire dies down and disappears.</summary>
        public void Extinguish()
        {
            if (_out < 0f) _out = 0f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            float life = Mathf.Clamp01(_age / 1.5f);   // flares up
            if (_out >= 0f)
            {
                _out += dt;
                life *= Mathf.Clamp01(1f - _out / 2.5f);
                if (_out >= 2.5f) { Destroy(gameObject); return; }
            }
            float t = Time.time * 6f + _seed;
            float n = Mathf.PerlinNoise(t, _seed) * 0.5f + 0.75f;
            if (_flame != null)
            {
                _flame.localScale = new Vector3(0.24f * (0.9f + 0.15f * Mathf.Sin(t * 1.7f)), 0.42f * n, 0.24f * (0.9f + 0.15f * Mathf.Cos(t * 1.3f))) * Mathf.Max(0.02f, life);
                _flame.localRotation = Quaternion.Euler(0f, t * 20f, 0f);
            }
            if (_core != null) _core.localScale = new Vector3(0.12f, 0.26f * n, 0.12f) * Mathf.Max(0.02f, life);
            if (_light != null) _light.intensity = 1.6f * life * (0.75f + 0.4f * Mathf.PerlinNoise(_seed, t * 0.8f));
        }
    }
}
