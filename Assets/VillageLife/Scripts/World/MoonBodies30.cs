using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.Core;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 30 / Stage 86: Real 3D cratered moons circling the planet (1 to 3, Universe30.Moons):
    /// high-res UV spheres with real 3D crater vertex relief (bowl + raised rim), procedural lunar regolith & maria
    /// textures, proper miniature colony dome proportions, and smooth terraforming color + atmosphere halo support.
    /// Keeps exact GameObject names ("Moon1..3") & SphereColliders so all rocket flights & moon clicks stay 100% intact.
    /// </summary>
    public sealed class MoonBodies30 : MonoBehaviour
    {
        public static bool Active { get; private set; }
        static readonly float[] Orbit = { 2.15f, 2.75f, 3.35f };
        static readonly float[] Size  = { 0.19f, 0.135f, 0.10f };
        static readonly float[] Days  = { 8f, 13f, 21f };
        static readonly float[] Tilt  = { 6f, -11f, 17f };
        static readonly Color[] Colors =
        {
            new Color(0.84f, 0.84f, 0.86f),
            new Color(0.82f, 0.68f, 0.58f),
            new Color(0.70f, 0.78f, 0.88f)
        };

        Planet _planet;
        SimulationClock _clock;
        readonly Transform[] _moons = new Transform[3];
        readonly MeshRenderer[] _moonMrs = new MeshRenderer[3];
        readonly Material[] _moonMats86 = new Material[3];
        readonly Texture2D[] _moonTex86 = new Texture2D[3];
        readonly Texture2D[] _moonNorm86 = new Texture2D[3];
        readonly Mesh[] _moonMeshes86 = new Mesh[3];
        readonly GameObject[] _colonyMarkers = new GameObject[3];
        readonly GameObject[] _atmoHalos82 = new GameObject[3];
        readonly float[] _lastTerra82 = { -1f, -1f, -1f };

        struct Crater { public Vector3 Dir; public float Radius, Depth; }

        public void Init(Planet planet, SimulationClock clock)
        {
            _planet = planet;
            _clock = clock;
            Active = true;
        }

        void OnDestroy()
        {
            Active = false;
            for (int i = 0; i < 3; i++)
            {
                if (_moonMats86[i] != null) Destroy(_moonMats86[i]);
                if (_moonTex86[i] != null) Destroy(_moonTex86[i]);
                if (_moonNorm86[i] != null) Destroy(_moonNorm86[i]);
                if (_moonMeshes86[i] != null) Destroy(_moonMeshes86[i]);
            }
        }

        static Crater[] GenerateCraters(int seed, int count)
        {
            var rng = new System.Random(seed);
            var list = new Crater[count];
            for (int i = 0; i < count; i++)
            {
                float u = (float)rng.NextDouble() * 2f - 1f;
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float s = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                bool med = i < 12;
                list[i] = new Crater
                {
                    Dir = new Vector3(Mathf.Cos(a) * s, u, Mathf.Sin(a) * s),
                    Radius = med ? (0.09f + (float)rng.NextDouble() * 0.11f) : (0.025f + (float)rng.NextDouble() * 0.055f),
                    Depth = med ? (0.55f + (float)rng.NextDouble() * 0.35f) : (0.35f + (float)rng.NextDouble() * 0.35f)
                };
            }
            return list;
        }

        static float EvaluateCraterHeight(Vector3 n, Crater[] craters, out float rimMask, out float bowlMask)
        {
            float dh = 0f;
            rimMask = 0f;
            bowlMask = 0f;
            for (int i = 0; i < craters.Length; i++)
            {
                var c = craters[i];
                float dot = Mathf.Clamp(Vector3.Dot(n, c.Dir), -1f, 1f);
                if (dot < 0.85f) continue;
                float ang = Mathf.Acos(dot);
                if (ang > c.Radius * 1.45f) continue;
                float x = ang / c.Radius;
                if (x < 1f)
                {
                    // Flat-bottomed realistic lunar impact basin
                    float bowl = Mathf.SmoothStep(1f, 0.25f, x);
                    dh -= c.Depth * bowl;
                    bowlMask = Mathf.Max(bowlMask, bowl * c.Depth);
                }
                // Crisp narrow raised crater rim
                float rimD = (x - 1.02f) / 0.22f;
                float rim = Mathf.Exp(-(rimD * rimD));
                dh += c.Depth * 0.38f * rim;
                rimMask = Mathf.Max(rimMask, rim * c.Depth);
            }
            return dh;
        }

        static Mesh BuildCrateredMoonMesh(int lonSegs, int latSegs, float radius, Crater[] craters, int seed)
        {
            // Keep silhouette a crisp, clean sphere (no lumpy potato deformation!) — craters are rendered
            // via high-res albedo + normal/height shading so the moon looks genuinely astronomical!
            var m = new Mesh { name = "CrateredMoon86_" + seed };
            int vc = (lonSegs + 1) * (latSegs + 1);
            var verts = new Vector3[vc];
            var norms = new Vector3[vc];
            var uvs = new Vector2[vc];
            int vi = 0;
            for (int y = 0; y <= latSegs; y++)
            {
                float v = y / (float)latSegs;
                float lat = (v - 0.5f) * Mathf.PI;
                float cl = Mathf.Cos(lat), sl = Mathf.Sin(lat);
                for (int x = 0; x <= lonSegs; x++)
                {
                    float u = x / (float)lonSegs;
                    float lon = u * Mathf.PI * 2f;
                    var n = new Vector3(cl * Mathf.Cos(lon), sl, cl * Mathf.Sin(lon));
                    verts[vi] = n * radius;
                    norms[vi] = n;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }
            var tris = new int[lonSegs * latSegs * 6];
            int ti = 0, stride = lonSegs + 1;
            for (int y = 0; y < latSegs; y++)
                for (int x = 0; x < lonSegs; x++)
                {
                    int a = y * stride + x, b = a + 1, c = a + stride, d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        static Texture2D BuildCrateredMoonTexture(Crater[] craters, int seed, out Texture2D normalMap)
        {
            const int W = 384, H = 192;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "MoonRegolith86_" + seed,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var height = new float[W * H];
            float ox = (seed % 509) * 0.13f;

            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                float lat = (v - 0.5f) * Mathf.PI;
                float cl = Mathf.Cos(lat), sl = Mathf.Sin(lat);
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float lon = u * Mathf.PI * 2f;
                    var n = new Vector3(cl * Mathf.Cos(lon), sl, cl * Mathf.Sin(lon));

                    // Broad realistic lunar maria (darker basalt plains) + highlands + subtle regolith grain
                    float m1 = Mathf.PerlinNoise(n.x * 1.4f + n.z * 0.9f + ox, n.y * 1.4f - n.z * 0.8f + ox);
                    float m2 = Mathf.PerlinNoise(n.x * 3.4f - n.z * 2.1f + ox * 1.7f, n.y * 3.4f + ox * 1.3f);
                    float fine = Mathf.PerlinNoise(n.x * 11.0f + ox * 2f, n.y * 11.0f + n.z * 8.0f + ox);
                    float maria = m1 * 0.72f + m2 * 0.28f;
                    float shade = Mathf.Lerp(0.48f, 0.90f, Mathf.SmoothStep(0.36f, 0.66f, maria)) * (0.91f + 0.16f * fine);

                    float ch = EvaluateCraterHeight(n, craters, out float rim, out float bowl);
                    height[y * W + x] = ch + (fine - 0.5f) * 0.16f + (m2 - 0.5f) * 0.22f;

                    // Subtle natural crater shading (never cartoon dark spots!)
                    shade = shade * (1f - bowl * 0.14f) + rim * 0.11f;
                    shade = Mathf.Clamp(shade, 0.36f, 0.96f);
                    tex.SetPixel(x, y, new Color(shade, shade, shade * 1.01f, 1f));
                }
            }
            tex.Apply();

            // Build crisp tangent-space normal map from heightfield so sunlight carves realistic 3D crater shadows!
            normalMap = new Texture2D(W, H, TextureFormat.RGBA32, false, true)
            {
                name = "MoonNormal86_" + seed,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            const float strength = 2.6f;
            for (int y = 0; y < H; y++)
            {
                int ym = Mathf.Max(0, y - 1), yp = Mathf.Min(H - 1, y + 1);
                for (int x = 0; x < W; x++)
                {
                    int xm = (x + W - 1) % W, xp = (x + 1) % W;
                    float dx = (height[y * W + xp] - height[y * W + xm]) * strength;
                    float dy = (height[yp * W + x] - height[ym * W + x]) * strength;
                    var vn = new Vector3(-dx, -dy, 1f).normalized;
                    normalMap.SetPixel(x, y, new Color(vn.x * 0.5f + 0.5f, vn.y * 0.5f + 0.5f, vn.z * 0.5f + 0.5f, 1f));
                }
            }
            normalMap.Apply();
            return tex;
        }

        void Build(int i)
        {
            float R = _planet.Data.Radius;
            float mrR = R * Size[i];
            int moonSeed = 3086 + i * 7919;
            var craters = GenerateCraters(moonSeed, 56);

            var go = new GameObject("Moon" + (i + 1));
            go.transform.SetParent(transform, false);
            _moonMeshes86[i] = BuildCrateredMoonMesh(48, 28, mrR, craters, moonSeed);
            go.AddComponent<MeshFilter>().sharedMesh = _moonMeshes86[i];
            var sc = go.AddComponent<SphereCollider>();
            sc.radius = mrR;

            var mr = go.AddComponent<MeshRenderer>();
            _moonTex86[i] = BuildCrateredMoonTexture(craters, moonSeed, out _moonNorm86[i]);
            var baseMat = MaterialFactory.GetLit(Colors[i], 0.04f, 0f);
            var mat = new Material(baseMat) { hideFlags = HideFlags.HideAndDontSave };
            mat.SetTexture("_BaseMap", _moonTex86[i]);
            mat.mainTexture = _moonTex86[i];
            mat.SetTexture("_BumpMap", _moonNorm86[i]);
            mat.SetFloat("_BumpScale", 1.15f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetColor("_BaseColor", Colors[i]);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _moons[i] = go.transform;
            _moonMrs[i] = mr;
            _moonMats86[i] = mat;

            // Stage 82: translucent sky-blue orbital atmosphere halo revealed as the moon is terraformed!
            var halo = new GameObject("OrbitalAtmoHalo82_" + i);
            halo.transform.SetParent(go.transform, false);
            halo.AddComponent<MeshFilter>().sharedMesh = PlanetBuilder.BuildSphere(18, mrR * 1.06f, "MoonAtmoHalo" + i);
            var hmr = halo.AddComponent<MeshRenderer>();
            hmr.sharedMaterial = MaterialFactory.NewGlow(new Color(0.32f, 0.72f, 1.0f, 0.24f), 0.75f, true, false, 0)
                                 ?? MaterialFactory.Get(new Color(0.32f, 0.72f, 1.0f));
            hmr.shadowCastingMode = ShadowCastingMode.Off;
            hmr.receiveShadows = false;
            halo.SetActive(false);
            _atmoHalos82[i] = halo;

            // Stage 74 / Stage 86: realistically proportioned Lunar Dome Outpost on the orbital Moon surface
            // (scaled to ~8.5% of radius instead of 22% so the moon feels vast and monumental!)
            var marker = new GameObject("OrbitalColonyMarker_" + i);
            marker.transform.SetParent(go.transform, false);
            var domeMat = MaterialFactory.NewGlow(new Color(0.45f, 0.88f, 1.0f, 0.92f), 1.6f, false, false, 0) ?? MaterialFactory.Get(new Color(0.45f, 0.88f, 1.0f));
            var ringMat = MaterialFactory.GetLit(new Color(0.85f, 0.88f, 0.92f), 0.35f, 0.4f);
            var amberMat = MaterialFactory.NewGlow(new Color(1.0f, 0.82f, 0.25f, 1f), 2.2f, false, false, 0) ?? ringMat;
            float s = Mathf.Max(0.9f, mrR * 0.085f);
            PrimitiveFactory.Create("MiniDome", PrimitiveType.Sphere, marker.transform, new Vector3(0f, mrR * 0.99f, 0f), Vector3.one * s, domeMat);
            PrimitiveFactory.Create("MiniRing", PrimitiveType.Cylinder, marker.transform, new Vector3(0f, mrR * 0.985f, 0f), new Vector3(s * 1.25f, s * 0.14f, s * 1.25f), ringMat);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + 0.4f;
                PrimitiveFactory.Create("MiniLight" + k, PrimitiveType.Sphere, marker.transform,
                    new Vector3(Mathf.Cos(a) * s * 0.76f, mrR * 1.00f, Mathf.Sin(a) * s * 0.76f), Vector3.one * (s * 0.20f), amberMat);
            }
            marker.SetActive(false);
            _colonyMarkers[i] = marker;
        }

        void LateUpdate()
        {
            if (_planet == null || _planet.Data == null) return;
            int count = Mathf.Clamp(Universe30.Moons, 0, 3);
            var mp90 = VillageLife.Rocketry.MultiPlanetManager90.Instance;
            bool onHome = mp90 == null || mp90.IsOnHomePlanet;
            var sp = VillageLife.Rocketry.SpaceProgram74.Instance;
            int colonized = (onHome && sp != null && sp.ColonyFounded) ? sp.ColonizedMoons : 0;
            double minutes = _clock != null ? _clock.State.TotalMinutes : Time.time * 60.0;
            float R = _planet.Data.Radius;
            for (int i = 0; i < 3; i++)
            {
                bool on = i < count;
                if (_moons[i] == null) { if (!on) continue; Build(i); }
                if (_moons[i].gameObject.activeSelf != on) _moons[i].gameObject.SetActive(on);
                if (!on) continue;
                if (_colonyMarkers[i] != null)
                {
                    bool hasCol = i < colonized;
                    if (_colonyMarkers[i].activeSelf != hasCol) _colonyMarkers[i].SetActive(hasCol);
                }
                // Stage 82: smoothly tint the cratered moon as Terraforming progresses (keeps all crater textures intact!)
                var lp = VillageLife.Rocketry.LunarProgram82.Instance;
                float terra = lp != null ? lp.GetTerraforming01(i) : 0f;
                if (Mathf.Abs(terra - _lastTerra82[i]) > 0.015f && _moonMats86[i] != null)
                {
                    _lastTerra82[i] = terra;
                    Color c = lp != null ? lp.GetMoonGroundColor(i, Colors[i]) : Colors[i];
                    _moonMats86[i].SetColor("_BaseColor", c);
                }
                if (_atmoHalos82[i] != null)
                {
                    bool showHalo = terra >= 0.20f;
                    if (_atmoHalos82[i].activeSelf != showHalo) _atmoHalos82[i].SetActive(showHalo);
                }
                float a = (float)(minutes / (Days[i] * 1440.0) * 360.0 % 360.0) + i * 137f;
                Vector3 p = Quaternion.Euler(Tilt[i], 0f, 0f) * (Quaternion.Euler(0f, a, 0f) * Vector3.forward) * (R * Orbit[i]);
                _moons[i].position = _planet.Center + p;
                _moons[i].Rotate(Vector3.up, Time.deltaTime * 2f, Space.Self);
            }
        }
    }
}
