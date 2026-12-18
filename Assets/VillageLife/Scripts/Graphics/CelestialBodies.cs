using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.World;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 11: the sun is a visible star - a white-hot core, a pulsing golden corona, a wide halo and slowly
    /// turning star spikes, warmer and redder near the horizon, hidden behind the planet like a real star.
    /// The moon follows the night side (with a slow phase wobble), glows softly and lends its light: a second,
    /// bluish directional light that brightens the night together with DayNightCycle's night ambient.
    /// Everything is camera-relative (like the star field), so it always looks infinitely far away.
    /// </summary>
    public sealed class CelestialBodies : MonoBehaviour
    {
        const float CoreDeg = 2.0f, CoronaDeg = 3.8f, HaloDeg = 7.4f, SpikeDeg = 0f, MoonDeg = 1.5f;

        DayNightCycle _dayNight;
        PlanetCamera _camera;
        Transform _root, _core, _corona, _halo, _spikeA, _spikeB, _moon, _moonHalo;
        Material _coreMat, _coronaMat, _haloMat, _spikeMat, _moonMat, _moonHaloMat;
        Light _moonLight;

        public void Init(DayNightCycle dayNight, PlanetCamera camera)
        {
            _dayNight = dayNight;
            _camera = camera;
            _root = new GameObject("Sky_SunAndMoon").transform;
            _coreMat = MaterialFactory.NewGlow(new Color(1f, 0.98f, 0.90f, 1f), 2.8f, false);
            _coronaMat = MaterialFactory.NewGlow(new Color(1f, 0.84f, 0.48f, 0.48f), 1.45f, true);
            _haloMat = MaterialFactory.NewGlow(new Color(1f, 0.72f, 0.36f, 0.20f), 0.95f, true);
            _spikeMat = null;   // Stage 48: removed harsh giant spike rays for a clean astronomical sun disc + soft corona
            _moonMat = MaterialFactory.NewGlow(new Color(0.82f, 0.86f, 0.95f, 0.95f), 1.25f, false);
            _moonHaloMat = MaterialFactory.NewGlow(new Color(0.55f, 0.65f, 0.95f, 0.3f), 0.9f, true);
            _core = Part("SunCore", _coreMat);
            _corona = Part("SunCorona", _coronaMat);
            _halo = Part("SunHalo", _haloMat);
            _spikeA = Part("SunSpikeA", _spikeMat);
            _spikeB = Part("SunSpikeB", _spikeMat);
            _moon = Part("Moon", _moonMat);
            _moonHalo = Part("MoonHalo", _moonHaloMat);

            _moonLight = new GameObject("MoonLight").AddComponent<Light>();
            _moonLight.transform.SetParent(_root, false);
            _moonLight.type = LightType.Directional;
            _moonLight.color = new Color(0.62f, 0.72f, 1f);
            _moonLight.intensity = 0f;
            _moonLight.shadows = LightShadows.None;
            _moonLight.renderMode = LightRenderMode.ForcePixel;
        }

        Transform Part(string name, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = PrimitiveFactory.GetMesh(PrimitiveType.Sphere);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = mat != null;
            return go.transform;
        }

        static float Size(float dist, float deg) => dist * Mathf.Tan(deg * Mathf.Deg2Rad) * 2f; // sphere primitive: diameter 1

        void LateUpdate()
        {
            if (_dayNight == null || _camera == null || _camera.Cam == null) return;
            if (VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife)
            {
                if (_root != null && _root.gameObject.activeSelf) _root.gameObject.SetActive(false);
                return;
            }
            if (_root != null && !_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
            var cam = _camera.Cam;
            Vector3 camPos = cam.transform.position;
            float dist = cam.farClipPlane * 0.8f;
            float t = Time.unscaledTime;

            // ---- the sun ----
            Vector3 sunDir = _dayNight.SunDirection.normalized;
            Vector3 sunPos = camPos + sunDir * dist;
            float elev = _dayNight.SunElevation(_camera.FocusDirection);
            float space = _dayNight.Space01;
            float horizon = (1f - MathUtil.SmoothRange(-0.05f, 0.3f, elev)) * (1f - space); // reddish near the horizon
            float pulse = 1f + 0.04f * Mathf.Sin(t * 1.7f) + 0.025f * Mathf.Sin(t * 4.3f);

            _core.position = sunPos;
            _core.localScale = Vector3.one * Size(dist, CoreDeg * Universe30.Current.Size);
            _corona.position = sunPos;
            _corona.localScale = Vector3.one * Size(dist, CoronaDeg * Universe30.Current.Size) * pulse;
            _halo.position = sunPos;
            _halo.localScale = Vector3.one * Size(dist, HaloDeg * Universe30.Current.Size) * (1f + horizon * 0.35f);
            Vector3 toCam = (camPos - sunPos).normalized;
            Quaternion face = Quaternion.LookRotation(-toCam, cam.transform.up);
            float spin = t * 3f;
            float spikeLen = Size(dist, SpikeDeg * Universe30.Current.Size) * pulse, spikeW = Size(dist, CoreDeg * Universe30.Current.Size) * 0.22f;
            _spikeA.position = sunPos;
            _spikeA.rotation = face * Quaternion.Euler(0f, 0f, spin);
            _spikeA.localScale = new Vector3(spikeLen, spikeW, spikeW);
            _spikeB.position = sunPos;
            _spikeB.rotation = face * Quaternion.Euler(0f, 0f, spin + 90f);
            _spikeB.localScale = new Vector3(spikeLen * 0.75f, spikeW, spikeW);

            if (_coreMat != null) _coreMat.SetColor("_BaseColor", Tint30(Color.Lerp(new Color(1f, 0.97f, 0.88f, 1f), new Color(1f, 0.72f, 0.42f, 1f), horizon)));
            if (_coronaMat != null) _coronaMat.SetColor("_BaseColor", Tint30(Color.Lerp(new Color(1f, 0.82f, 0.45f, 0.85f), new Color(1f, 0.5f, 0.25f, 0.9f), horizon)));
            if (_haloMat != null) _haloMat.SetColor("_BaseColor", Tint30(Color.Lerp(new Color(1f, 0.7f, 0.35f, 0.35f), new Color(1f, 0.42f, 0.2f, 0.5f), horizon)));

            // ---- the moon ----
            Vector3 moonDir = _dayNight.MoonDirection.normalized;
            Vector3 moonPos = camPos + moonDir * dist * 0.97f;
            _moon.position = moonPos;
            _moon.localScale = Vector3.one * Size(dist, MoonDeg);
            _moonHalo.position = moonPos;
            _moonHalo.localScale = Vector3.one * Size(dist, MoonDeg * 3.2f);
            // Stage 30 (task part 1.5): no moon, one, or up to three, as chosen when the world was created
            int moons = Universe30.Moons;
            bool m1 = moons >= 1 && !VillageLife.World.MoonBodies30.Active;   // Stage 30: the real moons circle the planet
            if (_moon.gameObject.activeSelf != m1) { _moon.gameObject.SetActive(m1); _moonHalo.gameObject.SetActive(m1); }
            ExtraMoons30(camPos, moonDir, dist, VillageLife.World.MoonBodies30.Active ? 0 : moons);

            // moonlight: only while the focus is in the night and the moon is above its horizon
            float moonUp = MathUtil.SmoothRange(-0.05f, 0.25f, Vector3.Dot(_camera.FocusDirection.normalized, moonDir));
            float night = _dayNight.Night01;
            _moonLight.transform.rotation = Quaternion.LookRotation(-moonDir);
            _moonLight.intensity = (moons >= 1 ? 1f : 0f) * night * moonUp * (1f - space) * (0.25f + 0.45f * DayNightCycle.NightBrightness);

            // Stage 86: distant sibling planets of the solar system visible in the night & orbital sky
            UpdateSiblingPlanets86(camPos, sunDir, dist, Mathf.Max(night, space));
        }

        static Color Tint30(Color c)
        {
            var t = Universe30.Current.Core;
            return new Color(c.r * t.r, c.g * t.g, c.b * t.b, c.a);
        }

        readonly Transform[] _extra30 = new Transform[2];
        readonly Transform[] _siblings86 = new Transform[7];
        readonly Material[] _siblingMats86 = new Material[7];
        readonly Texture2D[] _siblingTex86 = new Texture2D[7];
        readonly Transform[] _siblingRings86 = new Transform[7];
        readonly Material[] _siblingRingMats86 = new Material[7];
        readonly GameObject[] _siblingAtmos86 = new GameObject[7];
        int _siblingSystemSeed86 = -1;
        static Mesh _siblingSphereMesh86, _siblingRingMesh86;
        static Texture2D _siblingRingTex86;

        void UpdateSiblingPlanets86(Vector3 camPos, Vector3 sunDir, float dist, float vis)
        {
            var list = Universe30.SystemPlanets;
            int sel = Universe30.SelectedPlanetIndex;
            if (_siblingSystemSeed86 != Universe30.SystemSeed)
            {
                ClearSiblings86();
                _siblingSystemSeed86 = Universe30.SystemSeed;
            }

            // Place strictly behind main planet & atmosphere (94% of farClipPlane) so they NEVER clip the atmosphere!
            float farDist = _camera != null && _camera.Cam != null ? _camera.Cam.farClipPlane * 0.94f : dist * 1.15f;
            float t = Time.unscaledTime;
            int visibleIdx = 0;
            for (int i = 0; i < _siblings86.Length; i++)
            {
                // Stage 90 (report_20261210_115501): keep sibling planets stably active (never pop out of existence at dawn!)
                bool on = i < list.Count && i != sel;
                if (_siblings86[i] == null)
                {
                    if (!on) continue;
                    BuildSiblingPlanet86(i, list[i]);
                }
                if (_siblings86[i] == null) continue;
                if (_siblings86[i].gameObject.activeSelf != on) _siblings86[i].gameObject.SetActive(on);
                if (!on) continue;

                var sp = list[i];
                // Smooth inertial space direction (independent of sunDir ticks -> ZERO jerky jumps!)
                float az = (sp.StartAngle * Mathf.Rad2Deg) + visibleIdx * 64f + t * sp.OrbitSpeed * 0.45f;
                float tilt = -8f + ((visibleIdx % 3) - 1) * 9f;
                Vector3 dir = (Quaternion.AngleAxis(az, Vector3.up) * Quaternion.AngleAxis(tilt, Vector3.right) * Vector3.forward).normalized;
                _siblings86[i].position = camPos + dir * farDist;

                // Realistic distant planet angular size
                float deg = Mathf.Clamp(0.85f + sp.VisualSize * 0.65f, 1.05f, 2.50f);
                _siblings86[i].localScale = Vector3.one * (Size(farDist, deg) * 0.5f);
                _siblings86[i].Rotate(Vector3.up, Time.unscaledDeltaTime * (5.5f + (i % 3) * 1.6f), Space.Self);

                // Rotate gas/ice giant rings visibly around their own axis!
                if (_siblingRings86[i] != null)
                    _siblingRings86[i].Rotate(Vector3.up, Time.unscaledDeltaTime * 9.5f, Space.Self);
                visibleIdx++;
            }
        }

        void BuildSiblingPlanet86(int i, Universe30.SolarPlanet sp)
        {
            if (_siblingSphereMesh86 == null)
                _siblingSphereMesh86 = BuildUvSphere86(36, 20);

            var go = new GameObject("SiblingPlanet86_" + i);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _siblingSphereMesh86;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var tex = GenerateSiblingTexture86(sp);
            _siblingTex86[i] = tex;
            // Real 3D Lit material so the planet receives sunlight & casts a real day/night terminator!
            var baseMat = MaterialFactory.GetLit(Color.white, sp.Kind == Universe30.PlanetKind.Oceanic ? 0.35f : 0.12f, 0f);
            var mat = new Material(baseMat) { hideFlags = HideFlags.HideAndDontSave };
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            mat.SetColor("_BaseColor", Color.white);
            mr.sharedMaterial = mat;
            _siblingMats86[i] = mat;

            // Translucent atmospheric rim halo for habitable & giant worlds
            if (sp.Habitable || sp.Kind == Universe30.PlanetKind.GasGiant || sp.Kind == Universe30.PlanetKind.IceGiant)
            {
                var atmo = new GameObject("Atmo86_" + i);
                atmo.transform.SetParent(go.transform, false);
                atmo.transform.localScale = Vector3.one * 1.07f;
                atmo.AddComponent<MeshFilter>().sharedMesh = _siblingSphereMesh86;
                var amr = atmo.AddComponent<MeshRenderer>();
                Color ac = sp.Kind == Universe30.PlanetKind.Arid ? new Color(0.95f, 0.72f, 0.45f, 0.18f)
                         : sp.Kind == Universe30.PlanetKind.GasGiant ? new Color(0.96f, 0.80f, 0.56f, 0.16f)
                         : new Color(0.38f, 0.74f, 1.00f, 0.22f);
                amr.sharedMaterial = MaterialFactory.NewGlow(ac, 0.55f, true, false, 0) ?? MaterialFactory.Get(ac);
                amr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                amr.receiveShadows = false;
                _siblingAtmos86[i] = atmo;
            }

            // Real 3D tilted planetary ring mesh using Sprites/Default (guarantees full RGBA alpha + Cassini band texture!)
            if (sp.HasRings)
            {
                if (_siblingRingMesh86 == null) _siblingRingMesh86 = BuildRingMesh86(1.36f, 2.38f, 72);
                if (_siblingRingTex86 == null) _siblingRingTex86 = BuildRingTexture86();
                var ring = new GameObject("Ring86_" + i);
                ring.transform.SetParent(go.transform, false);
                // Natural shallow Saturn-like tilt (horizontal-ish, never an upright vertical hoop!)
                ring.transform.localRotation = Quaternion.Euler(18f, 0f, 14f);
                ring.AddComponent<MeshFilter>().sharedMesh = _siblingRingMesh86;
                var rmr = ring.AddComponent<MeshRenderer>();
                Color rc = new Color(sp.RingColor.r, sp.RingColor.g, sp.RingColor.b, 0.86f);
                var sh = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
                var rmat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave, mainTexture = _siblingRingTex86, color = rc };
                rmr.sharedMaterial = rmat;
                rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rmr.receiveShadows = false;
                _siblingRingMats86[i] = rmat;
                _siblingRings86[i] = ring.transform;
            }

            _siblings86[i] = go.transform;
        }

        static Mesh BuildUvSphere86(int lonSegs, int latSegs)
        {
            var m = new Mesh { name = "SiblingUvSphere86" };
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
                    verts[vi] = n;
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
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildRingMesh86(float innerR, float outerR, int segs)
        {
            var m = new Mesh { name = "SiblingRingMesh86" };
            var verts = new Vector3[(segs + 1) * 4];
            var norms = new Vector3[(segs + 1) * 4];
            var uvs = new Vector2[(segs + 1) * 4];
            var tris = new int[segs * 12];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                int b = i * 2;
                verts[b] = new Vector3(c * innerR, 0f, s * innerR);
                verts[b + 1] = new Vector3(c * outerR, 0f, s * outerR);
                norms[b] = norms[b + 1] = Vector3.up;
                uvs[b] = new Vector2(u, 0f);
                uvs[b + 1] = new Vector2(u, 1f);
                int bt = (segs + 1) * 2 + b;
                verts[bt] = verts[b];
                verts[bt + 1] = verts[b + 1];
                norms[bt] = norms[bt + 1] = Vector3.down;
                uvs[bt] = new Vector2(u, 0f);
                uvs[bt + 1] = new Vector2(u, 1f);
            }
            int ti = 0, off = (segs + 1) * 2;
            for (int i = 0; i < segs; i++)
            {
                int b = i * 2;
                tris[ti++] = b; tris[ti++] = b + 2; tris[ti++] = b + 1;
                tris[ti++] = b + 1; tris[ti++] = b + 2; tris[ti++] = b + 3;
                int bt = off + b;
                tris[ti++] = bt; tris[ti++] = bt + 1; tris[ti++] = bt + 2;
                tris[ti++] = bt + 1; tris[ti++] = bt + 3; tris[ti++] = bt + 2;
            }
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static Texture2D BuildRingTexture86()
        {
            const int W = 256, H = 64;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "SiblingRingTex86", wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H; // 0 = inner edge, 1 = outer edge
                float radial = 0f;
                if (v > 0.05f && v < 0.22f) radial = 0.35f * Mathf.Sin((v - 0.05f) / 0.17f * Mathf.PI);
                else if (v >= 0.24f && v < 0.62f) radial = 0.85f + 0.15f * Mathf.Sin(v * 58f);
                else if (v >= 0.68f && v <= 0.94f) radial = 0.62f + 0.18f * Mathf.Sin(v * 72f);
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float ang = u * Mathf.PI * 2f;
                    // Seamless azimuthal dust streaks so ring rotation is clearly visible!
                    float swirl = 0.72f + 0.28f * Mathf.PerlinNoise(Mathf.Cos(ang) * 2.2f + 3f, Mathf.Sin(ang) * 2.2f + v * 6f + 3f);
                    float a = Mathf.Clamp01(radial * swirl);
                    float lum = 0.78f + 0.22f * swirl;
                    tex.SetPixel(x, y, new Color(lum, lum, lum, a));
                }
            }
            tex.Apply();
            return tex;
        }

        static Texture2D GenerateSiblingTexture86(Universe30.SolarPlanet sp)
        {
            const int W = 256, H = 128;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = "SiblingTex_" + sp.Name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            float ox = (sp.Seed % 997) * 0.13f;
            float oy = ((sp.Seed / 997) % 997) * 0.17f;

            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                float lat = (v - 0.5f) * Mathf.PI;
                float absLat = Mathf.Abs(v - 0.5f) * 2f;
                float cosLat = Mathf.Cos(lat);
                float sinLat = Mathf.Sin(lat);
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float lon = u * Mathf.PI * 2f;
                    // Seamless 3D sphere sampling coordinates mapped onto Perlin planes
                    float sx = cosLat * Mathf.Cos(lon), sy = sinLat, sz = cosLat * Mathf.Sin(lon);
                    float n1 = Mathf.PerlinNoise(sx * 1.8f + sz * 1.1f + ox, sy * 1.8f - sz * 0.7f + oy);
                    float n2 = Mathf.PerlinNoise(sx * 4.2f - sz * 2.5f + ox * 1.7f, sy * 4.2f + oy * 1.3f);
                    float f = n1 * 0.68f + n2 * 0.32f;
                    Color c;

                    switch (sp.Kind)
                    {
                        case Universe30.PlanetKind.GasGiant:
                        {
                            float band = Mathf.Sin(v * 34f + n1 * 0.85f) * 0.5f + 0.5f;
                            float fine = Mathf.Sin(v * 82f + n2 * 0.65f) * 0.5f + 0.5f;
                            float eq = 1f - absLat * 0.35f;
                            c = Color.Lerp(sp.ColorMain * 0.72f, sp.ColorAccent, (band * 0.72f + fine * 0.28f) * eq);
                            break;
                        }
                        case Universe30.PlanetKind.IceGiant:
                        {
                            float band = Mathf.Sin(v * 16f + n1 * 1.5f) * 0.5f + 0.5f;
                            c = Color.Lerp(sp.ColorMain * 0.78f, sp.ColorAccent, band * 0.65f + n2 * 0.25f);
                            break;
                        }
                        case Universe30.PlanetKind.Molten:
                        {
                            float lava = Mathf.SmoothStep(0.62f, 0.78f, f);
                            c = Color.Lerp(new Color(0.18f, 0.14f, 0.14f), new Color(1.00f, 0.44f, 0.10f), lava);
                            break;
                        }
                        case Universe30.PlanetKind.Arid:
                        {
                            Color rock = Color.Lerp(new Color(0.62f, 0.36f, 0.20f), new Color(0.88f, 0.66f, 0.38f), f);
                            c = f < 0.34f ? new Color(0.22f, 0.42f, 0.58f) : rock;
                            if (absLat > 0.84f) c = Color.Lerp(c, new Color(0.88f, 0.90f, 0.92f), (absLat - 0.84f) * 6f);
                            break;
                        }
                        case Universe30.PlanetKind.Tundra:
                        {
                            c = f < 0.46f ? new Color(0.16f, 0.34f, 0.52f)
                              : f < 0.62f ? new Color(0.36f, 0.48f, 0.44f)
                                          : new Color(0.82f, 0.88f, 0.94f);
                            if (absLat > 0.72f) c = Color.Lerp(c, new Color(0.92f, 0.95f, 0.98f), (absLat - 0.72f) * 3.5f);
                            break;
                        }
                        case Universe30.PlanetKind.Oceanic:
                        {
                            c = f < 0.64f ? Color.Lerp(new Color(0.08f, 0.26f, 0.56f), new Color(0.14f, 0.46f, 0.76f), f / 0.64f)
                                          : Color.Lerp(new Color(0.24f, 0.58f, 0.30f), new Color(0.56f, 0.66f, 0.40f), (f - 0.64f) * 2.8f);
                            if (absLat > 0.82f) c = Color.Lerp(c, Color.white, (absLat - 0.82f) * 5.5f);
                            break;
                        }
                        default: // Terran
                        {
                            if (f < 0.48f) c = Color.Lerp(new Color(0.08f, 0.24f, 0.52f), new Color(0.14f, 0.44f, 0.72f), f / 0.48f);
                            else if (f < 0.53f) c = new Color(0.82f, 0.74f, 0.50f);
                            else if (f < 0.72f) c = Color.Lerp(new Color(0.18f, 0.50f, 0.22f), new Color(0.32f, 0.60f, 0.26f), (f - 0.53f) * 5f);
                            else c = new Color(0.48f, 0.44f, 0.40f);
                            if (absLat > 0.78f) c = Color.Lerp(c, new Color(0.92f, 0.95f, 0.98f), (absLat - 0.78f) * 4.5f);
                            break;
                        }
                    }

                    // Soft swirling white clouds on habitable planets
                    if (sp.Habitable)
                    {
                        float cl = Mathf.PerlinNoise(sx * 3.1f + ox + 17f, sy * 3.1f + sz * 1.9f + oy + 9f);
                        float clA = Mathf.SmoothStep(0.60f, 0.84f, cl) * 0.48f;
                        c = Color.Lerp(c, Color.white, clA);
                    }
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        void ClearSiblings86()
        {
            for (int i = 0; i < _siblings86.Length; i++)
            {
                if (_siblings86[i] != null) { Destroy(_siblings86[i].gameObject); _siblings86[i] = null; }
                if (_siblingMats86[i] != null) { Destroy(_siblingMats86[i]); _siblingMats86[i] = null; }
                if (_siblingRingMats86[i] != null) { Destroy(_siblingRingMats86[i]); _siblingRingMats86[i] = null; }
                if (_siblingTex86[i] != null) { Destroy(_siblingTex86[i]); _siblingTex86[i] = null; }
                _siblingRings86[i] = null;
                _siblingAtmos86[i] = null;
            }
        }

        void ExtraMoons30(Vector3 camPos, Vector3 moonDir, float dist, int moons)
        {
            for (int i = 0; i < _extra30.Length; i++)
            {
                bool on = moons >= i + 2;
                if (_extra30[i] == null)
                {
                    if (!on) continue;
                    var go = Instantiate(_moon.gameObject, _moon.parent);
                    go.name = "Moon" + (i + 2);
                    _extra30[i] = go.transform;
                }
                if (_extra30[i].gameObject.activeSelf != on) _extra30[i].gameObject.SetActive(on);
                if (!on) continue;
                Vector3 d = (Quaternion.AngleAxis(i == 0 ? 63f : -118f, Vector3.up) * moonDir).normalized;
                _extra30[i].position = camPos + d * dist * 0.97f;
                _extra30[i].localScale = Vector3.one * Size(dist, MoonDeg * (i == 0 ? 0.6f : 0.42f));
                _extra30[i].rotation = _moon.rotation;
            }
        }

        void OnDestroy()
        {
            ClearSiblings86();
            if (_root != null) Destroy(_root.gameObject);
        }
    }
}
