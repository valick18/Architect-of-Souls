using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.World;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 17: a meteor that burns like a comet. A glowing rock with a white-hot core and an orange coma enters
    /// the sky at a slant, accelerating and heating up: a long fiery tail (white, yellow, orange, red, fading),
    /// a shower of sparks, burning fragments that break off with their own tails, smoke puffs drifting behind and
    /// a flickering light on the ground under it. At the impact: a white flash, a fireball, an expanding shock
    /// ring, glowing debris, a rising smoke column and embers glowing in the crater. The game effect (crater,
    /// damage, a destroyed settlement) happens in the callback at the moment of the impact.
    /// </summary>
    public sealed class MeteorFx : MonoBehaviour
    {
        struct Bit { public Transform T; public Vector3 V; public float Life, MaxLife, Size; public bool Grow; }

        Vector3 _from, _to, _up, _back;
        float _t, _dur, _size, _after, _puffClock;
        Action _onImpact;
        bool _hit;
        Transform _rock, _core, _coma, _flash, _fireball;
        // Fix pack: the shock wave is a thin glowing band that runs over the ground and fades (it was an opaque
        // brown-orange disc), sized to the area the impact really destroys
        float _blast;
        GameObject _shock;
        Mesh _shockMesh;
        Material _shockMat;
        Vector3[] _shockVerts;
        const int ShockSegs = 48;
        const float ShockTime = 1.6f;
        Light _light;
        TrailRenderer _tail, _tailGlow;
        ParticleSystem _sparks, _embers;
        readonly List<Material> _owned = new List<Material>();
        readonly List<Bit> _bits = new List<Bit>();
        readonly List<Bit> _puffs = new List<Bit>();
        readonly List<Bit> _fragments = new List<Bit>();
        System.Random _rng;

        public static MeteorFx Launch(Vector3 ground, Vector3 up, float size, float seconds, Action onImpact, float blastRadius = -1f)
        {
            var go = new GameObject("Meteor");
            var fx = go.AddComponent<MeteorFx>();
            fx.Init(ground, up, size, seconds, onImpact, blastRadius);
            return fx;
        }

        static GameObject Prim(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = PrimitiveFactory.Create(name, type, parent, pos, scale, m);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        Material Glow(Color c, float intensity, bool soft, bool vertex, int uvMode)
        {
            var m = MaterialFactory.NewGlow(c, intensity, soft, vertex, uvMode);
            if (m != null) _owned.Add(m);
            return m;
        }

        static Gradient FireGradient(float alphaStart)
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.98f, 0.9f), 0f),
                    new GradientColorKey(new Color(1f, 0.85f, 0.35f), 0.12f),
                    new GradientColorKey(new Color(1f, 0.45f, 0.1f), 0.38f),
                    new GradientColorKey(new Color(0.75f, 0.12f, 0.05f), 0.7f),
                    new GradientColorKey(new Color(0.25f, 0.08f, 0.05f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(alphaStart, 0f), new GradientAlphaKey(alphaStart * 0.85f, 0.3f),
                    new GradientAlphaKey(alphaStart * 0.35f, 0.7f), new GradientAlphaKey(0f, 1f)
                });
            return g;
        }

        TrailRenderer AddTrail(Transform parent, string name, float time, float width, Material m, Gradient colors)
        {
            if (m == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = time;
            tr.minVertexDistance = 0.4f;
            tr.widthMultiplier = width;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.25f, 0.7f), new Keyframe(1f, 0f));
            tr.colorGradient = colors;
            tr.sharedMaterial = m;
            tr.textureMode = LineTextureMode.Stretch;
            tr.alignment = LineAlignment.View;
            tr.numCapVertices = 4;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            return tr;
        }

        ParticleSystem AddParticles(Transform parent, string name, Material m, float rate, float life, float speed, float sizeMin, float sizeMax, Gradient colors, float shapeRadius)
        {
            if (m == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.3f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.maxParticles = 600;
            main.gravityModifier = 0f;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = shapeRadius;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(colors);
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f)));
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = m;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();
            return ps;
        }

        void Init(Vector3 ground, Vector3 up, float size, float seconds, Action onImpact, float blastRadius)
        {
            _to = ground;
            _up = up.normalized;
            _size = Mathf.Max(0.5f, size);
            _blast = blastRadius > 0f ? blastRadius : 14f * _size;
            _dur = Mathf.Max(0.9f, seconds * 1.35f);   // a little slower: the comet must be seen
            _onImpact = onImpact;
            _rng = new System.Random(Environment.TickCount);
            Vector3 side = Vector3.Cross(_up, Vector3.forward);
            if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(_up, Vector3.right);
            side.Normalize();
            float turn = (float)_rng.NextDouble() * Mathf.PI * 2f;
            side = Quaternion.AngleAxis(turn * Mathf.Rad2Deg, _up) * side;
            _from = _to + _up * (210f * _size) + side * (150f * _size);
            _back = (_from - _to).normalized;
            transform.position = _from;

            _rock = AssetLibrary.Rock(1, false).Spawn("Rock", transform, Vector3.zero, Quaternion.identity, Vector3.one * (1.2f * _size)).transform;
            var rockHot = MaterialFactory.GetLit(new Color(1f, 0.42f, 0.12f), 0.1f, 4f);
            foreach (var mr in _rock.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = new Material[Mathf.Max(1, mr.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = rockHot;
                mr.sharedMaterials = mats;
            }
            var coreMat = Glow(new Color(1f, 0.95f, 0.8f, 1f), 4f, true, false, 0) ?? MaterialFactory.GetLit(new Color(1f, 0.9f, 0.6f), 0.1f, 7f);
            var comaMat = Glow(new Color(1f, 0.55f, 0.18f, 0.7f), 2.6f, true, false, 0) ?? MaterialFactory.GetLit(new Color(1f, 0.5f, 0.15f), 0.1f, 4f);
            _core = Prim("Core", PrimitiveType.Sphere, transform, Vector3.zero, Vector3.one * (2.1f * _size), coreMat).transform;
            _coma = Prim("Coma", PrimitiveType.Sphere, transform, Vector3.zero, Vector3.one * (4.2f * _size), comaMat).transform;

            _tail = AddTrail(transform, "Tail", 1.1f, 5.2f * _size, Glow(Color.white, 3.2f, false, true, 2), FireGradient(1f));
            _tailGlow = AddTrail(transform, "TailGlow", 2.2f, 12f * _size, Glow(Color.white, 1.4f, false, true, 2), FireGradient(0.45f));

            var sparkColors = FireGradient(1f);
            _sparks = AddParticles(transform, "Sparks", Glow(Color.white, 3f, false, true, 1), 90f, 0.9f, 7f * _size, 0.25f * _size, 0.9f * _size, sparkColors, 1.2f * _size);

            _light = new GameObject("MeteorLight").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.62f, 0.3f);
            _light.range = 70f * _size;
            _light.intensity = 4f;
            try { VillageLife.Audio.AudioManager.PlayAt(VillageLife.Audio.AudioManager.Sfx.Whoosh, _to, 1f); } catch { }   // Stage 19: the comet howls as it falls
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            UpdateBits(_puffs, dt, 0f);
            UpdateFragments(dt);
            if (!_hit)
            {
                _t += dt / _dur;
                float e = Mathf.Min(1f, _t * _t * (0.6f + 0.4f * _t));   // accelerating
                Vector3 p = Vector3.Lerp(_from, _to, e);
                transform.position = p;
                float heat = Mathf.Clamp01(0.35f + e);   // denser air, brighter fire
                if (_rock != null) _rock.Rotate(new Vector3(160f, 110f, 70f) * dt, Space.Self);
                float flicker = 0.88f + 0.24f * Mathf.PerlinNoise(Time.unscaledTime * 18f, 0.3f);
                if (_core != null) _core.localScale = Vector3.one * (2.1f * _size * flicker * (0.8f + heat * 0.4f));
                if (_coma != null) _coma.localScale = Vector3.one * (4.2f * _size * (0.75f + heat * 0.5f) * (0.95f + 0.1f * Mathf.Sin(Time.unscaledTime * 26f)));
                if (_tail != null) _tail.widthMultiplier = 5.2f * _size * (0.6f + heat * 0.6f);
                if (_tailGlow != null) _tailGlow.widthMultiplier = 12f * _size * (0.5f + heat * 0.7f);
                if (_sparks != null) { var em = _sparks.emission; em.rateOverTime = 60f + 220f * heat; }
                if (_light != null) _light.intensity = (3f + 9f * heat) * flicker;

                _puffClock += dt;
                if (_puffClock > 0.045f)
                {
                    _puffClock = 0f;
                    SpawnPuff(p + _back * (2.5f * _size));
                }
                if (e > 0.35f && _fragments.Count < 4 && _rng.NextDouble() < dt * 2.2) SpawnFragment(p);
                if (_t >= 1f) Impact();
                return;
            }
            _after += dt;
            float u = Mathf.Clamp01(_after / 3.4f);
            if (_flash != null) _flash.localScale = Vector3.one * (_size * 11f * (1f - u) * (1f - u) + 0.01f);
            if (_fireball != null)
            {
                float f = Mathf.Clamp01(_after / 1.4f);
                _fireball.localScale = Vector3.one * (_size * Mathf.Lerp(3f, 12f, Mathf.Sqrt(f)) * (1f - f * 0.6f));
                _fireball.position = _to + _up * (_size * (1.5f + f * 6f));
                if (f >= 1f) { Destroy(_fireball.gameObject); _fireball = null; }
            }
            UpdateShock();
            if (_light != null) _light.intensity = 16f * (1f - u) * (1f - u) + (_embers != null ? 0.8f : 0f);
            UpdateBits(_bits, dt, 14f);
            if (_after < 2.2f)
            {
                _puffClock += dt;
                if (_puffClock > 0.06f)
                {
                    _puffClock = 0f;
                    float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
                    Vector3 t1 = Vector3.Cross(_up, _back).normalized;
                    Vector3 t2 = Vector3.Cross(_up, t1);
                    SpawnPuff(_to + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * (1.5f * _size) + _up * 0.8f, true);
                }
            }
            if (_after > 3.2f && _embers != null)
            {
                var em = _embers.emission;
                em.rateOverTime = Mathf.Lerp(30f, 0f, Mathf.Clamp01((_after - 3.2f) / 3f));
            }
            if (_after > 7f) Destroy(gameObject);
        }

        void SpawnPuff(Vector3 at, bool column = false)
        {
            if (_puffs.Count > 70) return;
            float g = 0.18f + (float)_rng.NextDouble() * 0.12f;
            var m = MaterialFactory.Get(new Color(g, g * 0.95f, g * 0.9f));
            float s = (column ? 1.6f : 1.1f) * _size * (0.7f + (float)_rng.NextDouble() * 0.6f);
            var go = Prim("Smoke", PrimitiveType.Sphere, null, at, Vector3.one * s, m);
            Vector3 drift = column ? _up * (3.5f + (float)_rng.NextDouble() * 3f) : _back * 1.5f + _up * 0.6f;
            float life = column ? 3.5f : 2.2f;
            _puffs.Add(new Bit { T = go.transform, V = drift, Life = life, MaxLife = life, Size = s, Grow = true });
        }

        void SpawnFragment(Vector3 at)
        {
            Vector3 t1 = Vector3.Cross(_back, _up);
            if (t1.sqrMagnitude < 1e-4f) t1 = Vector3.Cross(_back, Vector3.right);
            t1.Normalize();
            Vector3 t2 = Vector3.Cross(_back, t1);
            float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
            Vector3 v = (-_back * 70f + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * 14f) * _size;
            float s = 0.35f * _size;
            var go = Prim("Fragment", PrimitiveType.Sphere, null, at, Vector3.one * s, MaterialFactory.GetLit(new Color(1f, 0.6f, 0.2f), 0.1f, 6f));
            AddTrail(go.transform, "FragmentTail", 0.5f, 1.4f * _size, Glow(Color.white, 2.6f, false, true, 2), FireGradient(0.9f));
            _fragments.Add(new Bit { T = go.transform, V = v, Life = 1.2f, MaxLife = 1.2f, Size = s });
        }

        void UpdateFragments(float dt)
        {
            for (int i = _fragments.Count - 1; i >= 0; i--)
            {
                var b = _fragments[i];
                if (b.T == null) { _fragments.RemoveAt(i); continue; }
                b.T.position += b.V * dt;
                b.Life -= dt;
                Vector3 rel = b.T.position - _to;
                bool landed = Vector3.Dot(rel, _up) < 0.3f;
                if (b.Life <= 0f || landed)
                {
                    if (landed) GestureFx.Sparkles(b.T.position, _up, new Color(1f, 0.6f, 0.2f), 14, 1f);
                    Destroy(b.T.gameObject);
                    _fragments.RemoveAt(i);
                    continue;
                }
                _fragments[i] = b;
            }
        }

        void UpdateBits(List<Bit> list, float dt, float gravity)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var b = list[i];
                if (b.T == null) { list.RemoveAt(i); continue; }
                b.V -= _up * (gravity * dt);
                b.T.position += b.V * dt;
                b.Life -= dt;
                float k = Mathf.Clamp01(b.Life / Mathf.Max(0.01f, b.MaxLife));
                float scale = b.Grow ? b.Size * (1f + (1f - k) * 2.2f) * Mathf.Clamp01(k * 3f) : b.Size * Mathf.Clamp01(b.Life / 1.5f);
                b.T.localScale = Vector3.one * Mathf.Max(0.001f, scale);
                if (!b.Grow) b.T.Rotate(new Vector3(300f, 200f, 0f) * dt, Space.Self);
                if (b.Life <= 0f) { Destroy(b.T.gameObject); list.RemoveAt(i); continue; }
                list[i] = b;
            }
        }

        void Impact()
        {
            _hit = true;
            _puffClock = 0f;
            transform.SetPositionAndRotation(_to, Quaternion.FromToRotation(Vector3.up, _up));
            if (_rock != null) _rock.gameObject.SetActive(false);
            if (_core != null) _core.gameObject.SetActive(false);
            if (_coma != null) _coma.gameObject.SetActive(false);
            if (_tail != null) _tail.emitting = false;
            if (_tailGlow != null) _tailGlow.emitting = false;
            if (_sparks != null) _sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            var flashMat = Glow(new Color(1f, 0.97f, 0.88f, 1f), 5f, true, false, 0) ?? MaterialFactory.GetLit(new Color(1f, 0.95f, 0.8f), 0.1f, 8f);
            _flash = Prim("Flash", PrimitiveType.Sphere, transform, Vector3.up * 0.5f, Vector3.one * (11f * _size), flashMat).transform;
            var fireMat = Glow(new Color(1f, 0.5f, 0.12f, 0.85f), 3f, true, false, 0) ?? MaterialFactory.GetLit(new Color(1f, 0.5f, 0.15f), 0.1f, 5f);
            _fireball = Prim("Fireball", PrimitiveType.Sphere, null, _to + _up * (1.5f * _size), Vector3.one * (3f * _size), fireMat).transform;
            _fireball.SetParent(transform, true);
            CreateShock();
            var emberColors = new Gradient();
            emberColors.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.75f, 0.3f), 0f), new GradientColorKey(new Color(0.9f, 0.25f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            _embers = AddParticles(transform, "Embers", Glow(Color.white, 2.4f, false, true, 1), 30f, 1.6f, 1.6f, 0.15f * _size, 0.45f * _size, emberColors, 3f * _size);

            var hot = MaterialFactory.GetLit(new Color(1f, 0.5f, 0.15f), 0.1f, 4f);
            var rock = MaterialFactory.Get(new Color(0.3f, 0.27f, 0.25f));
            Vector3 t1 = Vector3.Cross(_up, Vector3.forward);
            if (t1.sqrMagnitude < 0.01f) t1 = Vector3.Cross(_up, Vector3.right);
            t1.Normalize();
            Vector3 t2 = Vector3.Cross(_up, t1);
            for (int i = 0; i < 34; i++)
            {
                float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
                float sp = (6f + (float)_rng.NextDouble() * 14f) * Mathf.Sqrt(_size);
                Vector3 v = (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * sp + _up * (8f + (float)_rng.NextDouble() * 16f) * Mathf.Sqrt(_size);
                float s = (0.25f + (float)_rng.NextDouble() * 0.55f) * _size;
                var go = Prim("Debris", PrimitiveType.Cube, null, _to + _up * 0.5f, Vector3.one * s, i % 3 == 0 ? hot : rock);
                go.transform.SetParent(transform, true);
                float life = 1.6f + (float)_rng.NextDouble() * 1.4f;
                _bits.Add(new Bit { T = go.transform, V = v, Life = life, MaxLife = life, Size = s });
            }
            // Fix pack: dust is raised where the shock front passes: an inner and an outer ring, on the real ground
            var pl = Planet.Instance;
            for (int ring = 0; ring < 2; ring++)
            {
                int count = ring == 0 ? 10 : 16;
                float rr = _blast * (ring == 0 ? 0.35f : 0.8f);
                for (int i = 0; i < count; i++)
                {
                    float a = (i + ring * 0.5f) * Mathf.PI * 2f / count;
                    Vector3 p = _to + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * rr;
                    if (pl != null && pl.Data != null)
                    {
                        Vector3 d = pl.DirectionOf(p);
                        if (pl.Data.IsWater(d)) continue;
                        pl.TryGetGround(d, out p, out _);
                    }
                    GestureFx.Dust(p, _up, ring == 0 ? 0.08f + i * 0.01f : 0.3f + i * 0.012f);
                }
            }
            try
            {
                VillageLife.Audio.AudioManager.PlayAt(VillageLife.Audio.AudioManager.Sfx.Thunder, _to);
                VillageLife.Audio.AudioManager.PlayAt(VillageLife.Audio.AudioManager.Sfx.Thunder, _to, 0.7f);
            }
            catch { }
            try { _onImpact?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        }

        void CreateShock()
        {
            _shockMat = Glow(new Color(1f, 0.84f, 0.6f, 0.85f), 2.4f, false, false, 2);
            if (_shockMat == null) return;   // no glow shader: no wave at all rather than an opaque disc
            _shock = new GameObject("MeteorShock");
            _shockMesh = new Mesh { name = "MeteorShock" };
            _shockMesh.MarkDynamic();
            _shockVerts = new Vector3[(ShockSegs + 1) * 2];
            var uv = new Vector2[_shockVerts.Length];
            var tris = new int[ShockSegs * 12];
            for (int i = 0; i <= ShockSegs; i++)
            {
                uv[i * 2] = new Vector2(i / (float)ShockSegs, 0f);       // inner edge
                uv[i * 2 + 1] = new Vector2(i / (float)ShockSegs, 1f);   // outer edge
            }
            int k = 0;
            for (int i = 0; i < ShockSegs; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                tris[k++] = a; tris[k++] = c; tris[k++] = b; tris[k++] = b; tris[k++] = c; tris[k++] = d;
                tris[k++] = a; tris[k++] = b; tris[k++] = c; tris[k++] = b; tris[k++] = d; tris[k++] = c;   // both sides
            }
            _shockMesh.vertices = _shockVerts;
            _shockMesh.uv = uv;
            _shockMesh.triangles = tris;
            _shock.AddComponent<MeshFilter>().sharedMesh = _shockMesh;
            var mr = _shock.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _shockMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            UpdateShock();
        }

        /// <summary>The band runs out fast and slows down to 1.5x the blast radius, widens, follows the ground and fades out.</summary>
        void UpdateShock()
        {
            if (_shock == null || _shockMesh == null) return;
            float u = Mathf.Clamp01(_after / ShockTime);
            if (u >= 1f)
            {
                Destroy(_shock); _shock = null;
                Destroy(_shockMesh); _shockMesh = null;
                return;
            }
            float grow = 1f - (1f - u) * (1f - u) * (1f - u);
            float r = Mathf.Lerp(1.5f * _size, _blast * 1.5f, grow);
            float w = Mathf.Lerp(0.8f, 3.5f, u) * Mathf.Sqrt(_size);
            var planet = Planet.Instance;
            float R = planet != null && planet.Data != null ? planet.Data.Radius : 0f;
            Vector3 t1 = Vector3.Cross(_up, Vector3.forward);
            if (t1.sqrMagnitude < 0.01f) t1 = Vector3.Cross(_up, Vector3.right);
            t1.Normalize();
            Vector3 t2 = Vector3.Cross(_up, t1);
            for (int i = 0; i <= ShockSegs; i++)
            {
                float a = i * Mathf.PI * 2f / ShockSegs;
                Vector3 tan = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
                Vector3 g, up;
                if (R > 0f)
                {
                    Vector3 d = SphericalMath.Rotate(_up, tan, r / R);
                    planet.TryGetGround(d, out g, out _);
                    up = d;
                }
                else { g = _to + tan * r; up = _up; }
                Vector3 outward = Vector3.ProjectOnPlane(tan, up).normalized;
                Vector3 c = g + up * (0.25f + 0.45f * (1f - u));
                _shockVerts[i * 2] = c - outward * (w * 0.6f);
                _shockVerts[i * 2 + 1] = c + outward * (w * 0.4f);
            }
            _shockMesh.vertices = _shockVerts;
            _shockMesh.RecalculateBounds();
            float fade = 1f - u;
            if (_shockMat.HasProperty("_Intensity")) _shockMat.SetFloat("_Intensity", 2.4f * fade * fade);
        }

        void OnDestroy()
        {
            if (_shock != null) Destroy(_shock);
            if (_shockMesh != null) Destroy(_shockMesh);
            foreach (var b in _puffs) if (b.T != null) Destroy(b.T.gameObject);
            foreach (var b in _fragments) if (b.T != null) Destroy(b.T.gameObject);
            foreach (var m in _owned) if (m != null) Destroy(m);
        }
    }
}
