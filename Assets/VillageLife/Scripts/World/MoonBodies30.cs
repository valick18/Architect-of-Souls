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
            var go = new GameObject("Moon" + (i + 1));
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = PlanetBuilder.BuildSphere(18, R * Size[i], "MoonBody" + i);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialFactory.GetLit(Colors[i], 0.05f, 0f);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _moons[i] = go.transform;
        }

        void LateUpdate()
        {
            if (_planet == null || _planet.Data == null) return;
            int count = Mathf.Clamp(Universe30.Moons, 0, 3);
            double minutes = _clock != null ? _clock.State.TotalMinutes : Time.time * 60.0;
            float R = _planet.Data.Radius;
            for (int i = 0; i < 3; i++)
            {
                bool on = i < count;
                if (_moons[i] == null) { if (!on) continue; Build(i); }
                if (_moons[i].gameObject.activeSelf != on) _moons[i].gameObject.SetActive(on);
                if (!on) continue;
                float a = (float)(minutes / (Days[i] * 1440.0) * 360.0 % 360.0) + i * 137f;
                Vector3 p = Quaternion.Euler(Tilt[i], 0f, 0f) * (Quaternion.Euler(0f, a, 0f) * Vector3.forward) * (R * Orbit[i]);
                _moons[i].position = _planet.Center + p;
                _moons[i].Rotate(Vector3.up, Time.deltaTime * 2f, Space.Self);
            }
        }
    }
}
