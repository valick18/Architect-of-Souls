using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.Core;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 30 (owner: "the moon is not visible at all and far away"): the moons chosen at the creation of the world
    /// are real bodies circling the planet (none to three, Universe30.Moons): big enough to be seen from orbit and from
    /// the ground, lit by the sun (a dark side, phases), on tilted orbits at 2.0, 2.6 and 3.2 planet radii, a full
    /// circle in 8, 13 and 21 game days. The tiny sky disc of the old moon (CelestialBodies) is no longer drawn; its
    /// moonlight stays while there is at least one moon.
    /// </summary>
    public sealed class MoonBodies30 : MonoBehaviour
    {
        public static bool Active { get; private set; }
        static readonly float[] Orbit = { 2.0f, 2.6f, 3.2f }, Size = { 0.16f, 0.11f, 0.08f }, Days = { 8f, 13f, 21f }, Tilt = { 6f, -11f, 17f };
        static readonly Color[] Colors = { new Color(0.80f, 0.80f, 0.82f), new Color(0.78f, 0.62f, 0.52f), new Color(0.62f, 0.70f, 0.82f) };

        Planet _planet;
        SimulationClock _clock;
        readonly Transform[] _moons = new Transform[3];
        readonly MeshRenderer[] _moonMrs = new MeshRenderer[3];
        readonly GameObject[] _colonyMarkers = new GameObject[3];
        readonly GameObject[] _atmoHalos82 = new GameObject[3];
        readonly float[] _lastTerra82 = { -1f, -1f, -1f };

        public void Init(Planet planet, SimulationClock clock)
        {
            _planet = planet;
            _clock = clock;
            Active = true;
        }

        void OnDestroy() { Active = false; }

        void Build(int i)
        {
            float R = _planet.Data.Radius;
            float mrR = R * Size[i];
            var go = new GameObject("Moon" + (i + 1));
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = PlanetBuilder.BuildSphere(18, mrR, "MoonBody" + i);
            var sc = go.AddComponent<SphereCollider>();
            sc.radius = mrR;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialFactory.GetLit(Colors[i], 0.05f, 0f);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _moons[i] = go.transform;
            _moonMrs[i] = mr;

            // Stage 82: translucent sky-blue orbital atmosphere halo revealed as the moon is terraformed!
            var halo = new GameObject("OrbitalAtmoHalo82_" + i);
            halo.transform.SetParent(go.transform, false);
            halo.AddComponent<MeshFilter>().sharedMesh = PlanetBuilder.BuildSphere(16, mrR * 1.07f, "MoonAtmoHalo" + i);
            var hmr = halo.AddComponent<MeshRenderer>();
            hmr.sharedMaterial = MaterialFactory.NewGlow(new Color(0.32f, 0.72f, 1.0f, 0.24f), 0.75f, true, false, 0)
                                 ?? MaterialFactory.Get(new Color(0.32f, 0.72f, 1.0f));
            hmr.shadowCastingMode = ShadowCastingMode.Off;
            hmr.receiveShadows = false;
            halo.SetActive(false);
            _atmoHalos82[i] = halo;

            // Stage 74 (report 004100): miniature visible Lunar Dome Colony + glowing lights on the orbital Moon surface!
            var marker = new GameObject("OrbitalColonyMarker_" + i);
            marker.transform.SetParent(go.transform, false);
            var domeMat = MaterialFactory.NewGlow(new Color(0.45f, 0.88f, 1.0f, 0.92f), 1.8f, false, false, 0) ?? MaterialFactory.Get(new Color(0.45f, 0.88f, 1.0f));
            var ringMat = MaterialFactory.GetLit(new Color(0.85f, 0.88f, 0.92f), 0.35f, 0.4f);
            var amberMat = MaterialFactory.NewGlow(new Color(1.0f, 0.82f, 0.25f, 1f), 2.4f, false, false, 0) ?? ringMat;
            float s = Mathf.Max(1.2f, mrR * 0.22f);
            PrimitiveFactory.Create("MiniDome", PrimitiveType.Sphere, marker.transform, new Vector3(0f, mrR * 0.96f, 0f), Vector3.one * s, domeMat);
            PrimitiveFactory.Create("MiniRing", PrimitiveType.Cylinder, marker.transform, new Vector3(0f, mrR * 0.95f, 0f), new Vector3(s * 1.25f, s * 0.14f, s * 1.25f), ringMat);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + 0.4f;
                PrimitiveFactory.Create("MiniLight" + k, PrimitiveType.Sphere, marker.transform,
                    new Vector3(Mathf.Cos(a) * s * 0.72f, mrR * 0.98f, Mathf.Sin(a) * s * 0.72f), Vector3.one * (s * 0.18f), amberMat);
            }
            marker.SetActive(false);
            _colonyMarkers[i] = marker;
        }

        void LateUpdate()
        {
            if (_planet == null || _planet.Data == null) return;
            int count = Mathf.Clamp(Universe30.Moons, 0, 3);
            var sp = VillageLife.Rocketry.SpaceProgram74.Instance;
            int colonized = (sp != null && sp.ColonyFounded) ? sp.ColonizedMoons : 0;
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
                // Stage 82: smoothly greenify orbital moon & enable atmosphere halo as Terraforming progresses
                var lp = VillageLife.Rocketry.LunarProgram82.Instance;
                float terra = lp != null ? lp.GetTerraforming01(i) : 0f;
                if (Mathf.Abs(terra - _lastTerra82[i]) > 0.015f && _moonMrs[i] != null)
                {
                    _lastTerra82[i] = terra;
                    Color c = lp != null ? lp.GetMoonGroundColor(i, Colors[i]) : Colors[i];
                    _moonMrs[i].sharedMaterial = MaterialFactory.GetLit(c, terra > 0.2f ? 0.14f : 0.05f, 0f);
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
