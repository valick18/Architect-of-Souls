using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 71 (reports 150555, 150709):
    /// 1. Toxic Atmosphere (God-only): turns planet atmosphere visibly toxic green; villagers choke and suffocate.
    /// 2. Acid Rain (God-only): green toxic storm over a settlement; villagers run indoors to shelter (safe inside homes!),
    ///    while those left outdoors sicken and die.
    /// 3. Shrink Land (God-only): carves dry land below sea level to cut peninsulas/islands apart.
    /// </summary>
    public sealed partial class SettlementManager
    {
        double _toxicAtmoUntil71;
        bool _toxicAtmoVisualOn71;
        Color _savedAtmoColor71 = new Color(0.32f, 0.62f, 0.96f, 1f);
        Color _savedFogColor71 = new Color(0.55f, 0.72f, 0.88f, 1f);
        float _toxicTickTimer71;

        sealed class AcidRainStorm71
        {
            public int SettlementId;
            public Vector3 Center;
            public float Radius;
            public double EndsAt;
            public GameObject CloudGo;
        }
        readonly List<AcidRainStorm71> _acidStorms71 = new List<AcidRainStorm71>();
        float _acidTickTimer71;

        public bool IsToxicAtmosphereActive71 => _clock != null && _clock.State.TotalMinutes < _toxicAtmoUntil71;
        public bool IsPlanetMelted71 { get; private set; }
        Color _savedWaterShallow71 = new Color(0.20f, 0.56f, 0.78f, 1f);
        Color _savedWaterDeep71 = new Color(0.06f, 0.22f, 0.44f, 1f);
        Color _savedAmbient71 = new Color(0.45f, 0.48f, 0.52f, 1f);
        float _meltTickTimer71;

        /// <summary>Stage 71 (report 155148): Melt Planet — turns oceans into glowing lava and the entire planet into volcanic ash (or restores it if clicked again).</summary>
        public bool WrathMeltPlanet71(out string message, out float harm)
        {
            harm = 0f;
            if (_planet == null) { message = "Недоступно"; return false; }
            if (IsPlanetMelted71)
            {
                ApplyMeltPlanetVisual71(false);
                message = "Бог охолодив планету — океани й природа повертаються до життя!";
                Notifications.Post(message);
                return true;
            }
            ApplyMeltPlanetVisual71(true);
            // Burn all buildings across the planet to volcanic ash
            for (int r = 0; r < _runtimes.Count; r++)
            {
                var rt = _runtimes[r];
                if (rt?.Data == null || rt.Data.Erased) continue;
                foreach (var b in rt.Data.Buildings) if (b != null) b.Burned = true;
            }
            harm = 80f;
            message = "РОЗПЛАВЛЕННЯ ПЛАНЕТИ: океани закипіли розплавленою лавою, а вся суша перетворилася на вулканічний попіл!";
            Notifications.Post(message);
            return true;
        }

        void ApplyMeltPlanetVisual71(bool melt)
        {
            IsPlanetMelted71 = melt;
            if (WildNature.Instance != null) WildNature.Instance.PlanetAsh71 = melt;
            Material water = MaterialFactory.Water();
            Material atmo = MaterialFactory.Atmosphere();
            if (melt)
            {
                _savedAmbient71 = RenderSettings.ambientLight;
                _savedFogColor71 = RenderSettings.fogColor;
                if (water != null)
                {
                    if (water.HasProperty("_ShallowColor")) _savedWaterShallow71 = water.GetColor("_ShallowColor");
                    if (water.HasProperty("_DeepColor")) _savedWaterDeep71 = water.GetColor("_DeepColor");
                    Color lavaBright = new Color(1.0f, 0.44f, 0.06f, 1f);
                    Color lavaDeep = new Color(0.72f, 0.12f, 0.02f, 1f);
                    if (water.HasProperty("_ShallowColor")) water.SetColor("_ShallowColor", lavaBright);
                    if (water.HasProperty("_DeepColor")) water.SetColor("_DeepColor", lavaDeep);
                    if (water.HasProperty("_Color")) water.SetColor("_Color", lavaBright);
                    if (water.HasProperty("_BaseColor")) water.SetColor("_BaseColor", lavaBright);
                }
                if (atmo != null)
                {
                    if (atmo.HasProperty("_Color")) _savedAtmoColor71 = atmo.GetColor("_Color");
                    Color ashGlow = new Color(0.85f, 0.28f, 0.08f, 1f);
                    if (atmo.HasProperty("_Color")) atmo.SetColor("_Color", ashGlow);
                    if (atmo.HasProperty("_BaseColor")) atmo.SetColor("_BaseColor", ashGlow);
                    if (atmo.HasProperty("_HorizonColor")) atmo.SetColor("_HorizonColor", ashGlow);
                }
                RenderSettings.fogColor = new Color(0.28f, 0.14f, 0.10f, 1f);
                RenderSettings.ambientLight = new Color(0.32f, 0.18f, 0.14f, 1f);
                // Re-tint planet terrain renderers to dark volcanic ash
                foreach (var mr in _planet.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null || mr.sharedMaterial == null) continue;
                    if (mr.sharedMaterial == water || mr.sharedMaterial == atmo) continue;
                    if (mr.sharedMaterial.HasProperty("_Color")) mr.sharedMaterial.SetColor("_Color", new Color(0.22f, 0.20f, 0.20f, 1f));
                    if (mr.sharedMaterial.HasProperty("_BaseColor")) mr.sharedMaterial.SetColor("_BaseColor", new Color(0.22f, 0.20f, 0.20f, 1f));
                }
            }
            else
            {
                if (water != null)
                {
                    if (water.HasProperty("_ShallowColor")) water.SetColor("_ShallowColor", _savedWaterShallow71);
                    if (water.HasProperty("_DeepColor")) water.SetColor("_DeepColor", _savedWaterDeep71);
                    if (water.HasProperty("_Color")) water.SetColor("_Color", _savedWaterShallow71);
                    if (water.HasProperty("_BaseColor")) water.SetColor("_BaseColor", _savedWaterShallow71);
                }
                if (atmo != null)
                {
                    if (atmo.HasProperty("_Color")) atmo.SetColor("_Color", _savedAtmoColor71);
                    if (atmo.HasProperty("_BaseColor")) atmo.SetColor("_BaseColor", _savedAtmoColor71);
                    if (atmo.HasProperty("_HorizonColor")) atmo.SetColor("_HorizonColor", _savedAtmoColor71);
                }
                RenderSettings.fogColor = _savedFogColor71;
                RenderSettings.ambientLight = _savedAmbient71;
                foreach (var mr in _planet.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null || mr.sharedMaterial == null) continue;
                    if (mr.sharedMaterial == water || mr.sharedMaterial == atmo) continue;
                    if (mr.sharedMaterial.HasProperty("_Color")) mr.sharedMaterial.SetColor("_Color", Color.white);
                    if (mr.sharedMaterial.HasProperty("_BaseColor")) mr.sharedMaterial.SetColor("_BaseColor", Color.white);
                }
            }
        }

        /// <summary>Stage 71 (report 150555): God poisons the planet's atmosphere (green halo + suffocation), or clears it if already active.</summary>
        public bool WrathToxicAtmosphere71(out string message, out float harm)
        {
            harm = 0f;
            if (_clock == null) { message = "Недоступно"; return false; }
            if (IsToxicAtmosphereActive71)
            {
                _toxicAtmoUntil71 = 0;
                ApplyToxicAtmosphereVisual71(false);
                message = "Бог очистив атмосферу планети — небо знову блакитне й придатне для дихання!";
                Notifications.Post(message);
                return true;
            }
            _toxicAtmoUntil71 = _clock.State.TotalMinutes + 720.0;   // 12 game hours of lethal planet-wide toxic air
            ApplyToxicAtmosphereVisual71(true);
            harm = 45f;
            message = "ОТРУЙНА АТМОСФЕРА: небо позеленіло, повітря стало непридатним для життя — люди задихаються!";
            Notifications.Post(message);
            return true;
        }

        void ApplyToxicAtmosphereVisual71(bool on)
        {
            if (on == _toxicAtmoVisualOn71) return;
            _toxicAtmoVisualOn71 = on;
            Material atmo = MaterialFactory.Atmosphere();
            if (on)
            {
                _savedFogColor71 = RenderSettings.fogColor;
                if (atmo != null && atmo.HasProperty("_Color")) _savedAtmoColor71 = atmo.GetColor("_Color");
                Color toxicGreen = new Color(0.18f, 0.86f, 0.24f, 1f);
                if (atmo != null)
                {
                    if (atmo.HasProperty("_Color")) atmo.SetColor("_Color", toxicGreen);
                    if (atmo.HasProperty("_BaseColor")) atmo.SetColor("_BaseColor", toxicGreen);
                    if (atmo.HasProperty("_HorizonColor")) atmo.SetColor("_HorizonColor", toxicGreen);
                }
                RenderSettings.fogColor = new Color(0.24f, 0.52f, 0.24f, 1f);
            }
            else
            {
                if (atmo != null)
                {
                    if (atmo.HasProperty("_Color")) atmo.SetColor("_Color", _savedAtmoColor71);
                    if (atmo.HasProperty("_BaseColor")) atmo.SetColor("_BaseColor", _savedAtmoColor71);
                    if (atmo.HasProperty("_HorizonColor")) atmo.SetColor("_HorizonColor", _savedAtmoColor71);
                }
                RenderSettings.fogColor = _savedFogColor71;
            }
        }

        public bool IsAcidRainNear71(Vector3 dir)
        {
            if (_acidStorms71.Count == 0 || _planet == null) return false;
            float R = _planet.Data.Radius;
            for (int i = 0; i < _acidStorms71.Count; i++)
                if (SphericalMath.ArcDistance(dir, _acidStorms71[i].Center, R) <= _acidStorms71[i].Radius + 75f)
                    return true;
            return false;
        }

        /// <summary>Stage 71 + 72 (reports 150555, 170020): God unleashes Acid Rain using the real EnvironmentFx rain system tinted toxic green!</summary>
        public bool WrathAcidRain71(Vector3 dir, out string message, out float harm)
        {
            harm = 0f;
            if (_clock == null || _planet == null) { message = "Недоступно"; return false; }
            var s = NearestSettlement(dir, 75f);
            Vector3 center = s != null ? s.Center.normalized : dir.normalized;
            float rad = s != null ? Mathf.Max(24f, s.Radius + 10f) : 24f;

            _acidStorms71.Add(new AcidRainStorm71
            {
                SettlementId = s != null ? s.Id : -1,
                Center = center,
                Radius = rad,
                EndsAt = _clock.State.TotalMinutes + 240.0,   // 4 game hours
                CloudGo = null
            });

            // Immediately send residents running indoors to shelter from the acid rain!
            if (s != null)
            {
                var rt = GetRuntime(s.Id);
                if (rt != null)
                {
                    foreach (var v in rt.Residents)
                    {
                        if (v == null || !v.Alive || v.Possessed || v.Carried || v.CampaignId != 0) continue;
                        var home = rt.GetBuilding(v.HomeBuildingId);
                        if (home != null && home.Usable && !home.Burned)
                            _brain.OrderMove(v, rt, home.Position);
                    }
                }
            }

            harm = 28f;
            message = s != null
                ? "КИСЛОТНИЙ ДОЩ над «" + s.Name + "»! Люди тікають ховатися у будинки — ті, хто лишиться надворі, захворіють і загинуть!"
                : "КИСЛОТНИЙ ДОЩ накрив місцевість!";
            Notifications.Post(message, center);
            return true;
        }

        /// <summary>Stage 71 (report 150709): Shrink Land — lowers terrain below sea level so God can cut land bridges &amp; separate settlements!</summary>
        public bool WrathShrinkLand71(Vector3 dir, out string message)
        {
            if (_planet == null || _planet.Data == null) { message = "Недоступно"; return false; }
            dir.Normalize();
            float R = _planet.Data.Radius;
            // Only protect the immediate footprint of buildings & campfires (6.5u) so God can freely slice land right outside a village!
            foreach (var s in _settlements)
            {
                if (s == null || s.Erased) continue;
                if (SphericalMath.ArcDistance(dir, s.Center, R) < 7.5f)
                { message = "Надто близько до вогнища поселення «" + s.Name + "»"; return false; }
                foreach (var b in s.Buildings)
                {
                    if (b == null) continue;
                    if (SphericalMath.ArcDistance(dir, b.Position, R) < 6.5f)
                    { message = "Надто близько до будівлі — відсуньте трохи вбік"; return false; }
                }
            }
            var edit = TerrainShaper.Plateau(dir, 8.5f, 5.0f, -3.5f);
            TerrainShaper.Apply(_planet, edit);
            message = "Суходіл зменшено — ділянку опущено під воду!";
            Notifications.Post(message, dir);
            return true;
        }

        /// <summary>Called from SettlementManager.Update to tick Toxic Atmosphere &amp; Acid Rain storms.</summary>
        void TickDisasters71()
        {
            if (_clock == null || _planet == null) return;
            double now = _clock.State.TotalMinutes;
            float effSpeed = _clock.EffectiveSpeed;

            // 0. Melted Planet lethal volcanic heat (staggered max 4 kills/tick — zero freeze!)
            if (IsPlanetMelted71 && effSpeed > 0.001f)
            {
                _meltTickTimer71 += Time.deltaTime * Mathf.Min(effSpeed, 8f);
                if (_meltTickTimer71 >= 0.8f)
                {
                    _meltTickTimer71 = 0f;
                    int kills = 0;
                    for (int r = 0; r < _runtimes.Count && kills < 4; r++)
                    {
                        var rt = _runtimes[r];
                        if (rt == null || rt.Data.Erased) continue;
                        for (int i = 0; i < rt.Residents.Count && kills < 4; i++)
                        {
                            var v = rt.Residents[i];
                            if (v == null || !v.Alive) continue;
                            v.Health = 0f;
                            _brain.Kill(v, rt, "розплавлення планети");
                            kills++;
                        }
                    }
                }
            }

            // 1. Toxic Atmosphere
            if (IsToxicAtmosphereActive71)
            {
                if (!_toxicAtmoVisualOn71) ApplyToxicAtmosphereVisual71(true);
                if (effSpeed > 0.001f)
                {
                    _toxicTickTimer71 += Time.deltaTime * Mathf.Min(effSpeed, 8f);
                    if (_toxicTickTimer71 >= 0.55f)
                    {
                        _toxicTickTimer71 = 0f;
                        // Stage 71 + 74 (report 171935): lethal planet-wide toxic atmosphere — wipes out all settlements cleanly without frame freezes
                        int killsThisTick = 0;
                        for (int r = 0; r < _runtimes.Count; r++)
                        {
                            var rt = _runtimes[r];
                            if (rt == null || rt.Data.Erased) continue;
                            for (int i = 0; i < rt.Residents.Count; i++)
                            {
                                var v = rt.Residents[i];
                                if (v == null || !v.Alive) continue;
                                float dmg = 7.5f + (v.Id % 5) * 1.5f;
                                if (v.Health - dmg <= 0f)
                                {
                                    if (killsThisTick >= 14) { v.Health = 1f; continue; }
                                    killsThisTick++;
                                    v.Health = 0f;
                                    _brain.Kill(v, rt, "задухи в отруйній атмосфері");
                                    continue;
                                }
                                v.Health -= dmg;
                                if (killsThisTick == 0 && _rng.NextDouble() < 0.015)
                                {
                                    var view = GetView(v.Id);
                                    if (view != null)
                                        FloatingText.Spawn(view.transform.position + view.transform.up * 2f, view.transform.up,
                                            "Задихаюсь!", new Color(0.45f, 0.96f, 0.35f), 12, 0f, 1.1f);
                                }
                            }
                        }
                    }
                }
            }
            else if (_toxicAtmoVisualOn71)
            {
                ApplyToxicAtmosphereVisual71(false);
                Notifications.Post("Отруйна атмосфера розсіялася — повітря знову чисте.");
            }

            // 2. Acid Rain Storms
            if (_acidStorms71.Count > 0)
            {
                float R = _planet.Data.Radius;
                bool tickDamage = false;
                if (effSpeed > 0.001f)
                {
                    _acidTickTimer71 += Time.deltaTime * Mathf.Min(effSpeed, 8f);
                    if (_acidTickTimer71 >= 1.6f) { _acidTickTimer71 = 0f; tickDamage = true; }
                }

                for (int i = _acidStorms71.Count - 1; i >= 0; i--)
                {
                    var st = _acidStorms71[i];
                    if (now >= st.EndsAt)
                    {
                        if (st.CloudGo != null) Destroy(st.CloudGo);
                        _acidStorms71.RemoveAt(i);
                        continue;
                    }
                    if (!tickDamage) continue;

                    for (int r = 0; r < _runtimes.Count; r++)
                    {
                        var rt = _runtimes[r];
                        if (rt == null || rt.Data.Erased) continue;
                        if (st.SettlementId >= 0 && rt.Data.Id != st.SettlementId) continue;
                        for (int k = 0; k < rt.Residents.Count; k++)
                        {
                            var v = rt.Residents[k];
                            if (v == null || !v.Alive || v.Possessed || v.Carried) continue;
                            if (SphericalMath.ArcDistance(v.Position, st.Center, R) > st.Radius) continue;

                            // Check if villager is safely indoors inside a usable home!
                            var home = rt.GetBuilding(v.HomeBuildingId);
                            bool safeIndoors = home != null && home.Usable && !home.Burned &&
                                               SphericalMath.ArcDistance(v.Position, home.Position, R) <= 3.8f;
                            if (safeIndoors) continue;

                            // Still outdoors: tell them to run home AND apply acid sickness/damage!
                            if (home != null && home.Usable && !home.Burned && v.Action != ActionType.MoveOrder)
                                _brain.OrderMove(v, rt, home.Position);

                            v.Sick = true;
                            float admg = 5.0f + (v.Id % 5) * 1.1f;
                            if (v.Health - admg <= 0f)
                            {
                                v.Health = 0f;
                                _brain.Kill(v, rt, "хвороби від кислотного дощу");
                                break;   // cap acid kills smoothly per settlement per tick
                            }
                            v.Health -= admg;
                        }
                    }
                }
            }
        }
    }
}
