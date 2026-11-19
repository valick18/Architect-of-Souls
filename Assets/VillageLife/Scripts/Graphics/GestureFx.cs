using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 12: small self-destroying effects that make interactions readable: impact sparks, dizzy stars,
    /// rising hearts, water splashes, golden sparkles, anger puffs, tears and dust. Optional delay so an effect
    /// lands on the impact frame of a gesture. Uses cached lit/emissive materials (no per-effect material).
    /// </summary>
    public sealed class GestureFx : MonoBehaviour
    {
        struct Bit
        {
            public Transform T;
            public Vector3 Vel;
            public float Spin, Grow, Size;
        }

        readonly List<Bit> _bits = new List<Bit>();
        float _age, _life, _delay, _gravity, _orbit;
        Vector3 _up;
        Light _light;
        float _lightI;
        bool _started;
        System.Action _build;

        static GestureFx Make(string name, Vector3 pos, Vector3 up, float life, float delay)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(pos, Quaternion.FromToRotation(Vector3.up, up));
            var fx = go.AddComponent<GestureFx>();
            fx._up = up.normalized;
            fx._life = life;
            fx._delay = delay;
            return fx;
        }

        void AddBit(PrimitiveType type, Material m, Vector3 localPos, Vector3 vel, float size, float spin = 0f, float grow = 0f)
        {
            var go = PrimitiveFactory.Create("Bit", type, transform, localPos, Vector3.one * size, m);
            var r = go.GetComponent<MeshRenderer>();
            if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _bits.Add(new Bit { T = go.transform, Vel = vel, Spin = spin, Grow = grow, Size = size });
        }

        void AddLight(Color c, float range, float intensity)
        {
            _light = new GameObject("FxLight").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.type = LightType.Point;
            _light.color = c;
            _light.range = range;
            _light.intensity = intensity;
            _light.shadows = LightShadows.None;
            _lightI = intensity;
        }

        static Vector3 RandDir(float upBias)
        {
            Vector3 d = Random.onUnitSphere;
            d.y = Mathf.Abs(d.y) * upBias + d.y * (1f - upBias);
            return d.normalized;
        }

        /// <summary>Impact spark burst (white-yellow, or red for a heavy blow).</summary>
        public static void Hit(Vector3 pos, Vector3 up, bool heavy, float delay = 0f)
        {
            var fx = Make("HitFx", pos, up, 0.45f, delay);
            fx._build = () =>
            {
                var m = MaterialFactory.GetLit(heavy ? new Color(1f, 0.45f, 0.25f) : new Color(1f, 0.92f, 0.55f), 0.2f, 5f);
                int n = heavy ? 12 : 8;
                for (int i = 0; i < n; i++) fx.AddBit(PrimitiveType.Cube, m, Vector3.zero, RandDir(0.3f) * Random.Range(2.5f, 5f), Random.Range(0.04f, 0.08f), 720f);
                fx.AddBit(PrimitiveType.Sphere, MaterialFactory.GetLit(new Color(1f, 1f, 0.85f), 0.1f, 6f), Vector3.zero, Vector3.zero, heavy ? 0.35f : 0.22f, 0f, -1.8f);
                fx.AddLight(new Color(1f, 0.85f, 0.6f), 5f, heavy ? 3f : 1.8f);
                fx._gravity = 6f;
            };
        }

        /// <summary>Dizzy stars circling above a head.</summary>
        public static void Stars(Vector3 head, Vector3 up, float delay = 0f)
        {
            var fx = Make("StarsFx", head + up * 0.35f, up, 1.6f, delay);
            fx._build = () =>
            {
                var m = MaterialFactory.GetLit(new Color(1f, 0.9f, 0.3f), 0.2f, 4f);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f;
                    fx.AddBit(PrimitiveType.Cube, m, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.3f, Vector3.zero, 0.07f, 360f);
                }
                fx._orbit = 300f;
            };
        }

        /// <summary>Hearts rising from between two people (romance, hugs, kisses).</summary>
        public static void Hearts(Vector3 pos, Vector3 up, int count, float delay = 0f)
        {
            var fx = Make("HeartsFx", pos, up, 2.2f, delay);
            fx._build = () =>
            {
                var m = MaterialFactory.GetLit(new Color(1f, 0.3f, 0.45f), 0.3f, 3f);
                for (int i = 0; i < count; i++)
                {
                    Vector3 lp = new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0f, 0.3f), Random.Range(-0.35f, 0.35f));
                    Vector3 v = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.6f, 1.1f), Random.Range(-0.2f, 0.2f));
                    // a heart: two lobes and a point (a rotated cube)
                    var root = new GameObject("Heart").transform;
                    root.SetParent(fx.transform, false);
                    root.localPosition = lp;
                    float s = Random.Range(0.09f, 0.14f);
                    root.localScale = Vector3.one * s;
                    PrimitiveFactory.Create("L", PrimitiveType.Sphere, root, new Vector3(-0.32f, 0.25f, 0f), Vector3.one * 0.8f, m);
                    PrimitiveFactory.Create("R", PrimitiveType.Sphere, root, new Vector3(0.32f, 0.25f, 0f), Vector3.one * 0.8f, m);
                    var tip = PrimitiveFactory.Create("T", PrimitiveType.Cube, root, new Vector3(0f, -0.12f, 0f), new Vector3(0.82f, 0.82f, 0.6f), m);
                    tip.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    fx._bits.Add(new Bit { T = root, Vel = v, Spin = Random.Range(-60f, 60f), Grow = 0f, Size = s });
                }
                fx._gravity = -0.2f;
            };
        }

        /// <summary>Water splash on a person (prank).</summary>
        public static void Splash(Vector3 pos, Vector3 up, float delay = 0f)
        {
            var fx = Make("SplashFx", pos, up, 0.9f, delay);
            fx._build = () =>
            {
                var m = MaterialFactory.GetLit(new Color(0.55f, 0.75f, 1f), 0.9f, 0.6f);
                for (int i = 0; i < 16; i++) fx.AddBit(PrimitiveType.Sphere, m, Vector3.zero, RandDir(0.7f) * Random.Range(1.5f, 3.2f), Random.Range(0.05f, 0.1f));
                fx._gravity = 9f;
            };
        }

        /// <summary>Golden sparkles (blessing, healing, a miracle), optionally a soft light.</summary>
        public static void Sparkles(Vector3 pos, Vector3 up, Color color, int count, float life = 1.8f, float delay = 0f)
        {
            var fx = Make("SparkleFx", pos, up, life, delay);
            fx._build = () =>
            {
                var m = MaterialFactory.GetLit(color, 0.2f, 5f);
                for (int i = 0; i < count; i++)
                {
                    Vector3 lp = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0f, 1.8f), Random.Range(-0.6f, 0.6f));
                    fx.AddBit(PrimitiveType.Cube, m, lp, new Vector3(0f, Random.Range(0.3f, 0.9f), 0f), Random.Range(0.04f, 0.08f), 360f, -0.02f);
                }
                fx.AddLight(color, 7f, 2.2f);
                fx._gravity = -0.3f;
            };
        }

        /// <summary>Red anger puffs above a head.</summary>
        public static void Anger(Vector3 head, Vector3 up, float delay = 0f)
        {
            var fx = Make("AngerFx", head + up * 0.3f, up, 1.2f, delay);
            fx._build = () =>
            {
                var m = MaterialFactory.GetLit(new Color(0.95f, 0.15f, 0.1f), 0.2f, 3f);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f + 0.4f;
                    fx.AddBit(PrimitiveType.Cube, m, new Vector3(Mathf.Cos(a) * 0.12f, 0.1f, Mathf.Sin(a) * 0.12f), new Vector3(Mathf.Cos(a) * 0.3f, 0.4f, Mathf.Sin(a) * 0.3f), 0.07f, 200f);
                }
            };
        }

        /// <summary>Dust cloud (a fall, a stomp, digging).</summary>
        public static void Dust(Vector3 pos, Vector3 up, float delay = 0f)
        {
            var fx = Make("DustFx", pos, up, 1.1f, delay);
            fx._build = () =>
            {
                var m = MaterialFactory.Get(new Color(0.62f, 0.55f, 0.44f));
                for (int i = 0; i < 9; i++)
                {
                    Vector3 v = new Vector3(Random.Range(-1f, 1f), Random.Range(0.2f, 0.6f), Random.Range(-1f, 1f));
                    fx.AddBit(PrimitiveType.Sphere, m, Vector3.up * 0.1f, v, Random.Range(0.12f, 0.2f), 0f, 0.4f);
                }
                fx._gravity = 0.4f;
            };
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (_delay > 0f) { _delay -= dt; return; }
            if (!_started)
            {
                _started = true;
                _build?.Invoke();
                _build = null;
            }
            _age += dt;
            float k = Mathf.Clamp01(_age / Mathf.Max(0.01f, _life));
            for (int i = 0; i < _bits.Count; i++)
            {
                var b = _bits[i];
                if (b.T == null) continue;
                b.Vel += Vector3.down * _gravity * dt;
                b.T.localPosition += b.Vel * dt;
                if (_orbit != 0f) b.T.localPosition = Quaternion.Euler(0f, _orbit * dt, 0f) * b.T.localPosition;
                if (b.Spin != 0f) b.T.localRotation *= Quaternion.Euler(b.Spin * dt, b.Spin * 0.7f * dt, 0f);
                float s = Mathf.Max(0f, b.Size * (1f + b.Grow * _age)) * (k > 0.7f ? 1f - (k - 0.7f) / 0.3f : 1f);
                b.T.localScale = Vector3.one * s;
                _bits[i] = b;
            }
            if (_light != null) _light.intensity = _lightI * (1f - k);
            if (_age >= _life) Destroy(gameObject);
        }
    }
}
