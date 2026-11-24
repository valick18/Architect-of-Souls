using UnityEngine;
using VillageLife.Core;

namespace VillageLife.Graphics
{
    /// <summary>Gentle wind sway for trees near the camera (cheap: skipped when far away).</summary>
    public sealed class WindSway : MonoBehaviour
    {
        public static Transform CameraTransform;
        Quaternion _base;
        Vector3 _pos;
        float _phase, _amp;
        int _id;

        void Start()
        {
            _base = transform.localRotation;
            _pos = transform.position;
            _phase = (_pos.x + _pos.z) * 0.37f;
            _amp = 1.2f + Mathf.Repeat(_phase, 1f);
            _id = GetHashCode();
        }

        void Update()
        {
            if (CameraTransform == null || ((Time.frameCount + _id) & 1) != 0) return;
            if ((CameraTransform.position - _pos).sqrMagnitude > 85f * 85f) return;
            float t = Time.time * 1.3f + _phase;
            transform.localRotation = _base * Quaternion.Euler(Mathf.Sin(t) * _amp, 0f, Mathf.Sin(t * 0.73f + 1.3f) * _amp * 0.7f);
        }
    }

    /// <summary>Animated campfire flame and flickering light.</summary>
    public sealed class FireFlicker : MonoBehaviour
    {
        Light _light;
        float _baseIntensity;
        float _seed;

        public void Init(Light light)
        {
            _light = light;
            _baseIntensity = light != null ? light.intensity : 1f;
            _seed = Random.value * 10f;
        }

        void Update()
        {
            float t = Time.time * 6f + _seed;
            float n = Mathf.PerlinNoise(t, _seed) * 0.6f + 0.7f;
            transform.localScale = new Vector3(0.9f + 0.15f * Mathf.Sin(t * 1.7f), n, 0.9f + 0.15f * Mathf.Cos(t * 1.3f));
            transform.localRotation = Quaternion.Euler(0f, t * 20f, 0f);
            if (_light != null) _light.intensity = _baseIntensity * (0.75f + 0.4f * Mathf.PerlinNoise(_seed, t * 0.8f));
        }
    }

    /// <summary>Divine effects: column of light, lightning bolt, sparkle ring. All self-destroying.</summary>
    public sealed class DivineEffect : MonoBehaviour
    {
        Material _mat;
        Light _light;
        float _life, _age, _baseAlpha, _lightIntensity;
        Color _color;
        bool _grow;

        /// <summary>Vertical beam of light at a surface point (up = surface normal).</summary>
        public static void Beam(Vector3 groundPoint, Vector3 up, Color color, float radius = 2.2f, float height = 60f, float life = 2.2f)
        {
            var mat = MaterialFactory.NewGlow(color, 2.2f, true);
            var go = new GameObject("DivineBeam");
            go.transform.SetPositionAndRotation(groundPoint, Quaternion.FromToRotation(Vector3.up, up));
            if (mat != null)
            {
                var beam = new GameObject("Beam");
                beam.transform.SetParent(go.transform, false);
                beam.transform.localScale = new Vector3(radius, height, radius);
                beam.AddComponent<MeshFilter>().sharedMesh = AssetLibrary.BeamMesh();
                var mr = beam.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var light = new GameObject("BeamLight").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.transform.localPosition = Vector3.up * 3f;
            light.type = LightType.Point;
            light.color = color;
            light.range = radius * 8f;
            light.intensity = 4f;
            go.AddComponent<DivineEffect>().Setup(mat, light, color, life, true);
        }

        public static void Lightning(Vector3 groundPoint, Vector3 up)
        {
            var go = new GameObject("Lightning");
            go.transform.SetPositionAndRotation(groundPoint, Quaternion.FromToRotation(Vector3.up, up));
            AssetLibrary.Lightning(Random.Range(0, 100000), 70f).Spawn("Bolt", go.transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
            var light = new GameObject("Flash").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.transform.localPosition = Vector3.up * 8f;
            light.type = LightType.Point;
            light.color = new Color(0.8f, 0.88f, 1f);
            light.range = 70f;
            light.intensity = 9f;
            go.AddComponent<DivineEffect>().Setup(null, light, Color.white, 0.45f, false);
        }

        void Setup(Material mat, Light light, Color color, float life, bool grow)
        {
            _mat = mat;
            _light = light;
            _color = color;
            _life = life;
            _grow = grow;
            _baseAlpha = color.a;
            _lightIntensity = light != null ? light.intensity : 0f;
        }

        void Update()
        {
            _age += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_age / _life);
            float fade = k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) / 0.85f;
            if (!_grow) fade = 1f - k;
            if (_mat != null) _mat.SetColor("_BaseColor", new Color(_color.r, _color.g, _color.b, _baseAlpha * fade));
            if (_light != null) _light.intensity = _lightIntensity * fade;
            if (_age >= _life)
            {
                if (_mat != null) Destroy(_mat);
                Destroy(gameObject);
            }
        }
    }
}
