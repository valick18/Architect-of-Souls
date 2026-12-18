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
    /// Stage 12 / Stage 90 (report_20261209_200636): realistic volumetric ParticleSystem fire for burning buildings:
    /// layered additive flame tongues (white-gold core -> orange -> crimson), soft translucent billowing smoke plume,
    /// rising glowing sparks/embers, and a flickering warm point light. Zero opaque primitive spheres!
    /// </summary>
    public sealed class WrathFireFx : MonoBehaviour
    {
        static Texture2D s_flameTex, s_smokeTex;
        static Material s_flameMat, s_smokeMat, s_emberMat;

        ParticleSystem _flamePs, _smokePs, _emberPs;
        Light _light;
        float _age, _maxAge, _seed, _fadeOut = -1f, _size, _height;
        bool _stoppedEmission;

        public static WrathFireFx Spawn(Vector3 groundPoint, Vector3 up, float size, float height = 0f, float maxRealSeconds = 900f)
        {
            var go = new GameObject("WrathFire");
            go.transform.SetPositionAndRotation(groundPoint, Quaternion.FromToRotation(Vector3.up, up));
            var fx = go.AddComponent<WrathFireFx>();
            fx.Build(size, height > 0f ? height : size * 1.15f, maxRealSeconds);
            return fx;
        }

        static void EnsureAssets90()
        {
            if (s_flameTex == null)
            {
                const int S = 64;
                s_flameTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                s_smokeTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                float c = (S - 1) * 0.5f;
                for (int y = 0; y < S; y++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        float dx = (x - c) / c;
                        float dy = (y - c) / c;
                        // Teardrop soft flame wisp
                        float fy = (dy + 0.15f) * 0.85f;
                        float fx = dx * (1f + Mathf.Max(0f, dy) * 0.55f);
                        float fr = Mathf.Sqrt(fx * fx + fy * fy);
                        float n1 = Mathf.PerlinNoise(x * 0.11f + 3.1f, y * 0.11f + 1.7f);
                        float fa = Mathf.Clamp01(Mathf.Pow(Mathf.Clamp01(1f - fr), 1.85f) * (0.72f + 0.45f * n1));
                        s_flameTex.SetPixel(x, y, new Color(1f, 1f, 1f, fa));

                        // Soft cloudy billowing smoke puff
                        float sr = Mathf.Sqrt(dx * dx + dy * dy);
                        float n2 = Mathf.PerlinNoise(x * 0.08f + 11.4f, y * 0.08f + 7.2f);
                        float n3 = Mathf.PerlinNoise(x * 0.17f + 2.3f, y * 0.17f + 5.9f);
                        float cloud = Mathf.Clamp01(1f - sr) * (0.55f + 0.35f * n2 + 0.20f * n3);
                        float sa = Mathf.Pow(Mathf.Clamp01(cloud), 1.75f);
                        s_smokeTex.SetPixel(x, y, new Color(1f, 1f, 1f, sa));
                    }
                }
                s_flameTex.Apply();
                s_smokeTex.Apply();
            }

            if (s_flameMat == null)
                s_flameMat = MakeParticleMat90(s_flameTex, additive: true);
            if (s_smokeMat == null)
                s_smokeMat = MakeParticleMat90(s_smokeTex, additive: false);
            if (s_emberMat == null)
                s_emberMat = MakeParticleMat90(s_flameTex, additive: true);
        }

        static Material MakeParticleMat90(Texture2D tex, bool additive)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var m = new Material(sh);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = additive ? 3050 : 3020;
            return m;
        }

        void Build(float size, float height, float maxRealSeconds)
        {
            EnsureAssets90();
            _size = Mathf.Max(1f, size);
            _height = Mathf.Max(1.5f, height);
            _maxAge = maxRealSeconds;
            _seed = Random.value * 100f;

            // 1. Volumetric additive flames climbing walls & roof
            var flameGo = new GameObject("FlamePS");
            flameGo.transform.SetParent(transform, false);
            flameGo.transform.localPosition = Vector3.up * (_height * 0.22f);
            flameGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // emit upward (+Y of parent)
            _flamePs = flameGo.AddComponent<ParticleSystem>();
            var fm = _flamePs.main;
            fm.loop = true;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(_height * 0.75f, _height * 1.45f);
            fm.startSize = new ParticleSystem.MinMaxCurve(_size * 0.55f, _size * 1.05f);
            fm.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            fm.maxParticles = 90;
            fm.simulationSpace = ParticleSystemSimulationSpace.Local;
            var fe = _flamePs.emission;
            fe.rateOverTime = 46f;
            var fsh = _flamePs.shape;
            fsh.shapeType = ParticleSystemShapeType.Cone;
            fsh.angle = 14f;
            fsh.radius = _size * 0.42f;
            var fcol = _flamePs.colorOverLifetime;
            fcol.enabled = true;
            var fGrad = new Gradient();
            fGrad.SetKeys(
                new[] {
                    new GradientColorKey(new Color(1.00f, 0.94f, 0.62f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.52f, 0.10f), 0.35f),
                    new GradientColorKey(new Color(0.86f, 0.18f, 0.04f), 0.78f),
                    new GradientColorKey(new Color(0.35f, 0.06f, 0.02f), 1.00f)
                },
                new[] {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.88f, 0.12f),
                    new GradientAlphaKey(0.65f, 0.62f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            fcol.color = fGrad;
            var fsz = _flamePs.sizeOverLifetime;
            fsz.enabled = true;
            fsz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.65f), new Keyframe(0.28f, 1.05f), new Keyframe(1f, 0.18f)));
            var fnoise = _flamePs.noise;
            fnoise.enabled = true;
            fnoise.strength = 0.55f;
            fnoise.frequency = 1.6f;
            var fr = flameGo.GetComponent<ParticleSystemRenderer>();
            fr.sharedMaterial = s_flameMat;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fr.receiveShadows = false;

            // 2. Soft translucent billowing smoke column (fades smoothly, never solid black balls!)
            var smokeGo = new GameObject("SmokePS");
            smokeGo.transform.SetParent(transform, false);
            smokeGo.transform.localPosition = Vector3.up * (_height * 0.75f);
            smokeGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            _smokePs = smokeGo.AddComponent<ParticleSystem>();
            var sm = _smokePs.main;
            sm.loop = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.8f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(_height * 0.55f, _height * 1.05f);
            sm.startSize = new ParticleSystem.MinMaxCurve(_size * 0.65f, _size * 1.15f);
            sm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.283f);
            sm.maxParticles = 60;
            sm.simulationSpace = ParticleSystemSimulationSpace.Local;
            var se = _smokePs.emission;
            se.rateOverTime = 14f;
            var ssh = _smokePs.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 18f;
            ssh.radius = _size * 0.35f;
            var scol = _smokePs.colorOverLifetime;
            scol.enabled = true;
            var sGrad = new Gradient();
            sGrad.SetKeys(
                new[] {
                    new GradientColorKey(new Color(0.26f, 0.22f, 0.20f), 0.00f),
                    new GradientColorKey(new Color(0.20f, 0.20f, 0.21f), 0.45f),
                    new GradientColorKey(new Color(0.32f, 0.33f, 0.35f), 1.00f)
                },
                new[] {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.42f, 0.18f),
                    new GradientAlphaKey(0.28f, 0.65f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            scol.color = sGrad;
            var ssz = _smokePs.sizeOverLifetime;
            ssz.enabled = true;
            ssz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(0.55f, 1.65f), new Keyframe(1f, 2.55f)));
            var srot = _smokePs.rotationOverLifetime;
            srot.enabled = true;
            srot.z = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);
            var snoise = _smokePs.noise;
            snoise.enabled = true;
            snoise.strength = 0.75f;
            snoise.frequency = 0.55f;
            var sr = smokeGo.GetComponent<ParticleSystemRenderer>();
            sr.sharedMaterial = s_smokeMat;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;

            // 3. Rising glowing sparks / embers
            var emberGo = new GameObject("EmberPS");
            emberGo.transform.SetParent(transform, false);
            emberGo.transform.localPosition = Vector3.up * (_height * 0.45f);
            emberGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            _emberPs = emberGo.AddComponent<ParticleSystem>();
            var em = _emberPs.main;
            em.loop = true;
            em.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
            em.startSpeed = new ParticleSystem.MinMaxCurve(_height * 1.1f, _height * 2.2f);
            em.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            em.startColor = new Color(1.00f, 0.72f, 0.22f, 1f);
            em.maxParticles = 50;
            em.simulationSpace = ParticleSystemSimulationSpace.Local;
            var ee = _emberPs.emission;
            ee.rateOverTime = 20f;
            var esh = _emberPs.shape;
            esh.shapeType = ParticleSystemShapeType.Cone;
            esh.angle = 26f;
            esh.radius = _size * 0.42f;
            var enoise = _emberPs.noise;
            enoise.enabled = true;
            enoise.strength = 1.25f;
            enoise.frequency = 1.8f;
            var ecol = _emberPs.colorOverLifetime;
            ecol.enabled = true;
            var eGrad = new Gradient();
            eGrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.88f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.32f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.65f), new GradientAlphaKey(0f, 1f) });
            ecol.color = eGrad;
            var er = emberGo.GetComponent<ParticleSystemRenderer>();
            er.sharedMaterial = s_emberMat;
            er.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            er.receiveShadows = false;

            // 4. Flickering warm firelight
            _light = new GameObject("FireLight").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.transform.localPosition = Vector3.up * (_height * 0.75f);
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.52f, 0.16f);
            _light.range = 15f + _size * 3f;
            _light.intensity = 4.2f;
        }

        /// <summary>Fades the fire out and destroys it.</summary>
        public void Stop()
        {
            if (_fadeOut < 0f) _fadeOut = 0f;
            if (!_stoppedEmission)
            {
                _stoppedEmission = true;
                if (_flamePs != null) _flamePs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (_smokePs != null) _smokePs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (_emberPs != null) _emberPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        void Update()
        {
            _age += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(0.45f + _age / 8f);
            if (_fadeOut >= 0f)
            {
                _fadeOut += Time.unscaledDeltaTime;
                k *= 1f - Mathf.Clamp01(_fadeOut / 3.2f);
                if (_fadeOut >= 3.8f) { Destroy(gameObject); return; }
            }
            else if (_age > _maxAge) Stop();

            if (_light != null)
            {
                float t = Time.time * 7.5f + _seed;
                float flicker = 0.72f + 0.38f * Mathf.PerlinNoise(_seed, t * 0.7f) + 0.16f * Mathf.Sin(t * 2.3f);
                _light.intensity = 4.2f * k * flicker;
            }
        }
    }
}
