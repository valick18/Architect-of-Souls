using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Settlements;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 71 (report 145807): Wildfire / Forest Fires!
    /// Triggered by God's Fire power on forests OR by evil/arsonist villagers.
    /// Spreads to neighbouring wooded areas, burns live trees via WildNature clearings,
    /// and leaves charred black tree trunks that remain for 5 game days before disappearing.
    /// </summary>
    public sealed partial class WildNature
    {
        sealed class ForestFire71
        {
            public Vector3 Dir;
            public float Radius;
            public float AgeSec;
            public float DurationSec;
            public int Generation;
            public bool SpreadDone;
            public GameObject FlameGo;
            public Light FireLight;
        }

        sealed class CharredGrove71
        {
            public Vector3 Dir;
            public int DisappearDay;
            public GameObject TrunksGo;
        }

        readonly List<ForestFire71> _forestFires71 = new List<ForestFire71>();
        readonly List<CharredGrove71> _charredGroves71 = new List<CharredGrove71>();
        Transform _fireRoot71;

        /// <summary>Ignites a forest fire at dir (called by GodPower.Fire or an evil arsonist villager).</summary>
        public bool IgniteForest71(Vector3 dir, float radius = 10f, bool byArsonist = false, string arsonistName = null, int generation = 0)
        {
            if (_planet == null || _planet.Data == null) return false;
            dir.Normalize();
            if (_planet.Data.IsWater(dir)) return false;
            if (_forestFires71.Count >= 18) return false;

            float R = _planet.Data.Radius;
            // Stage 73 (report 171652): keep arson & natural fire spread safely away from settlements (24u buffer beyond settlement edge)
            if ((byArsonist || generation > 0) && _settlements != null && _settlements.Settlements != null)
            {
                var list = _settlements.Settlements;
                for (int si = 0; si < list.Count; si++)
                {
                    var st = list[si];
                    if (st == null) continue;
                    if (SphericalMath.ArcDistance(st.Center, dir, R) < st.Radius + 24f) return false;
                }
            }
            for (int i = 0; i < _forestFires71.Count; i++)
                if (SphericalMath.ArcDistance(_forestFires71[i].Dir, dir, R) < radius * 0.65f) return false;

            if (_fireRoot71 == null)
            {
                var rgo = new GameObject("ForestFires71");
                rgo.transform.SetParent(transform, false);
                _fireRoot71 = rgo.transform;
            }

            Vector3 groundPos = _planet.ApproxSurfacePoint(dir);
            if (_planet.TryGetGround(dir, out var gp, out _)) groundPos = gp;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir);

            var go = new GameObject("ForestFire71");
            go.transform.SetParent(_fireRoot71, false);
            go.transform.SetPositionAndRotation(groundPos, rot);

            // Stage 71 (report 161207): detailed soft-glowing ParticleSystem wildfire flames + glowing embers + translucent rising smoke (using VL_Glow shader!)
            var firePs = go.AddComponent<ParticleSystem>();
            var fMain = firePs.main;
            fMain.loop = true;
            fMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            fMain.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
            fMain.startSize = new ParticleSystem.MinMaxCurve(0.85f, 1.85f);
            fMain.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.36f, 0.04f, 0.95f), new Color(1.0f, 0.86f, 0.16f, 0.90f));
            fMain.maxParticles = 140;
            fMain.simulationSpace = ParticleSystemSimulationSpace.Local;
            var fEm = firePs.emission;
            fEm.rateOverTime = 85f;
            var fSh = firePs.shape;
            fSh.shapeType = ParticleSystemShapeType.Circle;
            fSh.radius = Mathf.Clamp(radius * 0.55f, 2.5f, 8f);
            fSh.rotation = new Vector3(-90f, 0f, 0f);   // emit upward (+Y)
            var fSize = firePs.sizeOverLifetime;
            fSize.enabled = true;
            fSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.30f, 1.15f), new Keyframe(1f, 0.02f)));
            var fCol = firePs.colorOverLifetime;
            fCol.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.92f, 0.35f), 0f), new GradientColorKey(new Color(1f, 0.38f, 0.04f), 0.55f), new GradientColorKey(new Color(0.55f, 0.08f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.80f, 0.65f), new GradientAlphaKey(0f, 1f) }
            );
            fCol.color = grad;
            var fRen = go.GetComponent<ParticleSystemRenderer>();
            if (fRen != null)
                fRen.sharedMaterial = MaterialFactory.NewGlow(new Color(1.0f, 0.52f, 0.10f, 0.92f), 2.8f, true, true, 1)
                                      ?? MaterialFactory.GetLit(new Color(1.0f, 0.55f, 0.12f), 0.1f, 0f);

            var smokeGo = new GameObject("FireSmoke");
            smokeGo.transform.SetParent(go.transform, false);
            smokeGo.transform.localPosition = Vector3.up * 1.6f;
            var sPs = smokeGo.AddComponent<ParticleSystem>();
            var sMain = sPs.main;
            sMain.loop = true;
            sMain.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            sMain.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.0f);
            sMain.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.4f);
            sMain.startColor = new Color(0.14f, 0.13f, 0.13f, 0.55f);
            sMain.maxParticles = 60;
            sMain.simulationSpace = ParticleSystemSimulationSpace.Local;
            var sEm = sPs.emission;
            sEm.rateOverTime = 22f;
            var sSh = sPs.shape;
            sSh.shapeType = ParticleSystemShapeType.Circle;
            sSh.radius = Mathf.Clamp(radius * 0.50f, 2f, 7f);
            sSh.rotation = new Vector3(-90f, 0f, 0f);
            var sRen = smokeGo.GetComponent<ParticleSystemRenderer>();
            if (sRen != null)
                sRen.sharedMaterial = MaterialFactory.NewGlow(new Color(0.16f, 0.15f, 0.15f, 0.45f), 0.7f, true, true, 1)
                                      ?? MaterialFactory.GetLit(new Color(0.20f, 0.19f, 0.19f), 0.05f, 0f);

            Light lt = null;
            if (generation == 0)
            {
                var lgo = new GameObject("FireLight");
                lgo.transform.SetParent(go.transform, false);
                lgo.transform.localPosition = Vector3.up * 2.8f;
                lt = lgo.AddComponent<Light>();
                lt.type = LightType.Point;
                lt.color = new Color(1f, 0.52f, 0.12f);
                lt.intensity = 2.6f;
                lt.range = radius * 2.2f;
            }

            _forestFires71.Add(new ForestFire71
            {
                Dir = dir,
                Radius = radius,
                AgeSec = 0f,
                DurationSec = 14f + generation * 2f,
                Generation = generation,
                SpreadDone = false,
                FlameGo = go,
                FireLight = lt
            });

            if (generation == 0)
            {
                string msg = byArsonist && !string.IsNullOrEmpty(arsonistName)
                    ? "ПІДПАЛ ЛІСУ: " + arsonistName + " навмисно підпалив(ла) ліс! Вогонь шириться деревами!"
                    : "ЛІСОВА ПОЖЕЖА: полум'я охопило дерева і швидко перекидається на сусідній ліс!";
                Notifications.Post(msg, dir);
            }
            return true;
        }

        void SpawnCharredTrunks71(Vector3 dir, float radius)
        {
            if (_planet == null || _planet.Data == null) return;
            if (_fireRoot71 == null)
            {
                var rgo = new GameObject("ForestFires71");
                rgo.transform.SetParent(transform, false);
                _fireRoot71 = rgo.transform;
            }
            int today = GameRoot.Instance != null && GameRoot.Instance.Clock != null ? GameRoot.Instance.Clock.State.Day : 0;
            var go = new GameObject("CharredTrunks71");
            go.transform.SetParent(_fireRoot71, false);
            var charMat = MaterialFactory.GetLit(new Color(0.11f, 0.10f, 0.10f), 0.04f, 0f);
            float R = _planet.Data.Radius;
            SphericalMath.TangentBasis(dir, out var t1, out var t2);
            int count = Mathf.Clamp(Mathf.RoundToInt(radius * 0.5f), 3, 7);
            for (int k = 0; k < count; k++)
            {
                float a = k * 2.39996f + dir.x * 13f;
                float r = radius * (0.18f + (k / (float)count) * 0.68f);
                Vector3 td = SphericalMath.Rotate(dir, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / R);
                if (_planet.Data.IsWater(td)) continue;
                // Stage 90 (report 124317): ONLY leave charred tree trunks where trees actually grow (never in bare Desert/Beach/Snow/Mountain!)
                var bKind = _planet.Data.Sample(td).Biome;
                if (bKind != Biome.Forest) continue;
                Vector3 gp = _planet.ApproxSurfacePoint(td);
                if (_planet.TryGetGround(td, out var hit, out _)) gp = hit;
                float h = 1.4f + (k % 3) * 0.55f;
                var trunk = PrimitiveFactory.Create("CharredTrunk" + k, PrimitiveType.Cylinder, go.transform, Vector3.zero,
                    new Vector3(0.24f, h * 0.5f, 0.24f), charMat);
                trunk.transform.SetPositionAndRotation(gp + td * (h * 0.45f), Quaternion.FromToRotation(Vector3.up, td) * Quaternion.Euler((k % 3 - 1) * 7f, k * 45f, 0f));
            }
            _charredGroves71.Add(new CharredGrove71
            {
                Dir = dir,
                DisappearDay = today + 5,   // Stage 71 (report 145807): charred trunks remain for 5 game days, then disappear!
                TrunksGo = go
            });
        }

        void TickForestFires71()
        {
            if (_forestFires71.Count == 0 && _charredGroves71.Count == 0) return;
            var root = GameRoot.Instance;
            float speed = root != null && root.Clock != null ? root.Clock.EffectiveSpeed : 1f;
            float dt = Time.deltaTime * Mathf.Clamp(speed, 0f, 8f);
            float R = _planet != null && _planet.Data != null ? _planet.Data.Radius : 200f;

            for (int i = _forestFires71.Count - 1; i >= 0; i--)
            {
                var ff = _forestFires71[i];
                // Stage 72 (report 165930): rain extinguishes forest fires immediately!
                if (_settlements != null && _settlements.IsRainingNear(ff.Dir))
                {
                    if (ff.FlameGo != null) Destroy(ff.FlameGo);
                    _forestFires71.RemoveAt(i);
                    continue;
                }
                ff.AgeSec += dt;
                if (ff.FlameGo != null)
                {
                    float pulse = 0.88f + 0.22f * Mathf.Sin(Time.time * 11f + i * 2.1f);
                    float fade = Mathf.Clamp01(1f - Mathf.Max(0f, (ff.AgeSec - ff.DurationSec * 0.72f) / (ff.DurationSec * 0.28f)));
                    ff.FlameGo.transform.localScale = new Vector3(1f, pulse * Mathf.Max(0.15f, fade), 1f);
                    if (ff.FireLight != null) ff.FireLight.intensity = 2.6f * pulse * fade;
                }

                // Spread to neighbouring trees midway through burn (up to 3 hops)
                if (!ff.SpreadDone && ff.AgeSec >= ff.DurationSec * 0.42f && ff.Generation < 3)
                {
                    ff.SpreadDone = true;
                    SphericalMath.TangentBasis(ff.Dir, out var t1, out var t2);
                    int hops = ff.Generation == 0 ? 3 : 2;
                    for (int h = 0; h < hops; h++)
                    {
                        float a = Random.Range(0f, Mathf.PI * 2f);
                        float d = ff.Radius * Random.Range(0.95f, 1.45f);
                        Vector3 next = SphericalMath.Rotate(ff.Dir, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), d / R);
                        if (_planet.Data.IsWater(next)) continue;
                        if (_planet.Data.ElevationAt(next) > 16f) continue;
                        IgniteForest71(next, ff.Radius * 0.85f, false, null, ff.Generation + 1);
                    }
                }

                if (ff.AgeSec >= ff.DurationSec)
                {
                    // Trees burned down: clear live forest & leave charred trunks for 5 game days!
                    AddClearing(ff.Dir, ff.Radius * 0.95f);
                    SpawnCharredTrunks71(ff.Dir, ff.Radius * 0.85f);
                    if (ff.FlameGo != null) Destroy(ff.FlameGo);
                    _forestFires71.RemoveAt(i);
                }
            }

            // Clean up charred trunks after 5 game days
            int today = root != null && root.Clock != null ? root.Clock.State.Day : 0;
            for (int i = _charredGroves71.Count - 1; i >= 0; i--)
            {
                if (today >= _charredGroves71[i].DisappearDay)
                {
                    if (_charredGroves71[i].TrunksGo != null) Destroy(_charredGroves71[i].TrunksGo);
                    _charredGroves71.RemoveAt(i);
                }
            }
        }
    }
}
