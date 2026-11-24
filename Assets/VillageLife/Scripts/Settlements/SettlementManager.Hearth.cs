using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Graphics;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 25, fire in people's hands:
    /// - the village campfire no longer burns by itself: it starts unlit, a fire keeper walks to it, strikes sparks and
    ///   blows the tinder until it catches, then feeds it with logs from the stock. Unfed it burns low, falls to embers
    ///   and goes out (rain burns it faster); in the deep of the night nobody tends it (except in winter), in the
    ///   morning it is lit again (quickly from embers);
    /// - when the village has grown (a paved square, or a big village of houses) people put the old fire out for good
    ///   and clear the pit; the god can also clear it or bring it back (GodToggleHearth);
    /// - people light small fires of their own when they need them: away from the village at night or in winter, or
    ///   homeless in the cold; the fire dies when they leave;
    /// - rarely, a hot-tempered person who hates somebody sets the enemy's house on fire (a misdeed the village knows).
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const int HearthUnlit = 0, HearthLit = 1, HearthEmbers = 2, HearthCleared = 3;
        const float HearthMaxFuel = 300f, HearthLogFuel = 150f, HearthTwigFuel = 45f, HearthLowFuel = 50f;
        const float HearthEmberMinutes = 150f, HearthLightMinutes = 10f, HearthRelightMinutes = 3f;

        sealed class PersonalFire { public int SettlementId; public int OwnerId; public Vector3 Pos; public double Until; public SmallFireView View; }
        sealed class ArsonPlan { public int BuildingId; public int VictimId; public double GiveUp; }

        readonly Dictionary<int, CampfireController> _hearthViews = new Dictionary<int, CampfireController>();
        readonly List<PersonalFire> _personalFires = new List<PersonalFire>();
        readonly Dictionary<int, ArsonPlan> _arson = new Dictionary<int, ArsonPlan>();
        float _hearthOrderTimer;

        public static string HearthStateName(int state) =>
            state == HearthLit ? "горить" : state == HearthEmbers ? "жевріє" : state == HearthCleared ? "прибране" : "не розпалене";

        // ---------------------------------------------------------------- the village campfire

        void TickHearths(float minutes)
        {
            double now = _clock.State.TotalMinutes;
            _hearthOrderTimer -= minutes;
            bool order = _hearthOrderTimer <= 0f;
            if (order) _hearthOrderTimer = 4f;
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var rt = _runtimes[i];
                var s = rt.Data;
                TickHearthFire(s, minutes);
                if (s.HearthState != HearthCleared && rt.Population > 0) TickHearthKeeper(rt, minutes, now, order);
                SyncHearthView(s);
            }
            TickPersonalFires(now);
            TickArson(now);
        }

        void TickHearthFire(SettlementData s, float minutes)
        {
            float rain = s.IsRaining ? 2.5f : 1f;
            if (s.HearthState == HearthLit)
            {
                s.HearthFuel -= minutes * rain;
                if (s.HearthFuel <= 0f) { s.HearthFuel = 0f; s.HearthState = HearthEmbers; s.HearthEmbers = HearthEmberMinutes; }
            }
            else if (s.HearthState == HearthEmbers)
            {
                s.HearthEmbers -= minutes * rain;
                if (s.HearthEmbers <= 0f) { s.HearthEmbers = 0f; s.HearthState = HearthUnlit; }
            }
        }

        /// <summary>People want the fire burning except in the deep of the night (always in winter).</summary>
        bool HearthWanted(SettlementRuntime rt)
        {
            if (_clock.State.Season == Season.Winter) return true;
            float h = rt.LocalHour(rt.Data.Center);
            return !(h >= 0f && h < 5f);
        }

        static bool HearthNeedsHands(SettlementData s) =>
            s.HearthState == HearthUnlit || s.HearthState == HearthEmbers || s.HearthState == HearthLit && s.HearthFuel < HearthLowFuel;

        void TickHearthKeeper(SettlementRuntime rt, float minutes, double now, bool order)
        {
            var s = rt.Data;
            var keeper = s.HearthKeeper > 0 ? rt.GetVillager(s.HearthKeeper - 1) : null;
            if (keeper != null && (!KeeperFree(keeper, now, true) || now - s.HearthKeeperSince > 90.0 || VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(keeper))) keeper = null;   // Fix pack 3: a hungry keeper goes to eat
            if (keeper == null) { s.HearthKeeper = 0; s.HearthLight = 0f; }
            if (!HearthNeedsHands(s) || !HearthWanted(rt))
            {
                s.HearthKeeper = 0;
                s.HearthLight = 0f;
                return;
            }
            if (keeper == null)
            {
                if (!order) return;
                keeper = PickHearthKeeper(rt, now);
                if (keeper == null) return;
                s.HearthKeeper = keeper.Id + 1;
                s.HearthKeeperSince = now;
                s.HearthLight = 0f;
            }
            float R = _planet.Data.Radius;
            Vector3 spot = HearthSpot(s, keeper.Id);
            if (SphericalMath.ArcDistance(keeper.Position, spot, R) > 2.2f)
            {
                if (order && keeper.Action != ActionType.MoveOrder) _brain.OrderMove(keeper, rt, spot);
                return;
            }
            HoldVillager(keeper, 3f, s.Center);
            if (s.HearthState == HearthLit)
            {
                // feed the burning fire with a log (or brushwood when the stock has no wood)
                bool log = s.Stock.Wood >= 1f;
                if (log) s.Stock.Wood -= 1f;
                s.HearthFuel = Mathf.Min(HearthMaxFuel, s.HearthFuel + (log ? HearthLogFuel : HearthTwigFuel));
                VillagerView.Play(keeper.Id, Gesture.Offer);
                s.HearthKeeper = 0;
                return;
            }
            float need = s.HearthState == HearthEmbers ? HearthRelightMinutes : HearthLightMinutes;
            if (s.IsRaining) need *= 1.8f;
            float before = s.HearthLight;
            s.HearthLight = Mathf.Min(1f, s.HearthLight + minutes / need);
            if (before <= 0f || Mathf.FloorToInt(before * 3f) != Mathf.FloorToInt(s.HearthLight * 3f)) VillagerView.Play(keeper.Id, Gesture.Pet);
            if (s.HearthLight < 1f) return;
            bool first = !s.HearthEverLit;
            bool wood = s.Stock.Wood >= 1f;
            if (wood) s.Stock.Wood -= 1f;
            s.HearthState = HearthLit;
            s.HearthFuel = wood ? HearthLogFuel : HearthTwigFuel;
            s.HearthEmbers = 0f;
            s.HearthLight = 0f;
            s.HearthKeeper = 0;
            s.HearthEverLit = true;
            if (first)
            {
                bool she = keeper.Gender == Gender.Female;
                Karma.Good(keeper, 1, she ? "розпалила перше вогнище поселення" : "розпалив перше вогнище поселення");
                Notifications.Post("«" + s.Name + "»: " + keeper.FullName + (she ? " розпалила" : " розпалив") + " вогнище поселення", s.Center);
            }
        }

        bool KeeperFree(VillagerData v, double now, bool isKeeper)
        {
            if (v == null || !v.Alive || v.Possessed || v.Carried || v.Undertaker || v.Brawling || v.CampaignId != 0 || v.BurnMinutes > 0f) return false;
            if (SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) < LifeStage.Teen) return false;
            if (v.Action == ActionType.Sleep || v.Action == ActionType.Fight || v.Action == ActionType.Flee) return false;
            if (_arson.ContainsKey(v.Id)) return false;
            if (!isKeeper && (v.Action == ActionType.MoveOrder || v.HoldUntil > now)) return false;
            return true;
        }

        VillagerData PickHearthKeeper(SettlementRuntime rt, double now)
        {
            float R = _planet.Data.Radius;
            VillagerData best = null;
            float bestScore = float.MaxValue;
            foreach (var v in rt.Residents)
            {
                if (v.IsBound || !KeeperFree(v, now, false) || VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(v) || VillageLife.Villagers.AI.VillagerBrain.IsTendingNeeds(v)) continue;   // Fix pack 3
                float d = SphericalMath.ArcDistance(v.Position, rt.Data.Center, R);
                if (d > rt.Data.Radius * 1.3f) continue;
                float score = d - v.Traits.Diligence * 15f;
                if (score < bestScore) { bestScore = score; best = v; }
            }
            return best;
        }

        /// <summary>A place beside the pit (not in the flames), a little different per person.</summary>
        Vector3 HearthSpot(SettlementData s, int seed)
        {
            Vector3 c = s.Center.normalized;
            SphericalMath.TangentBasis(c, out var t1, out var t2);
            float a = (seed * 137.5f % 360f) * Mathf.Deg2Rad;
            Vector3 off = (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * (1.5f / _planet.Data.Radius);
            return (c + off).normalized;
        }

        void SyncHearthView(SettlementData s)
        {
            if (!_hearthViews.TryGetValue(s.Id, out var view) || view == null)
            {
                if (!_roots.TryGetValue(s.Id, out var root) || root == null) return;
                var camp = root.transform.Find("Campfire");
                if (camp == null) return;
                view = CampfireController.Attach(camp);
                _hearthViews[s.Id] = view;
            }
            bool lighting = s.HearthKeeper > 0 && s.HearthLight > 0f && s.HearthState != HearthLit;
            view.SetState(s.HearthState, lighting ? s.HearthLight : -1f, s.HearthFuel / HearthLogFuel);
        }

        void HourlyHearth(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (s.HearthState == HearthCleared || s.HearthGodKept) return;
            int houses = 0;
            foreach (var b in s.Buildings) if (b != null && b.Usable && !b.Burned && b.Type == BuildingType.Hut) houses++;
            if (s.PlazaLevel < 3 && !(rt.Population >= 40 && houses >= 9)) return;
            ClearHearth(s, "«" + s.Name + "» розрослося: люди загасили й прибрали старе вогнище, тепер кожна родина гріється біля власної печі");
        }

        void ClearHearth(SettlementData s, string message)
        {
            s.HearthState = HearthCleared;
            s.HearthFuel = s.HearthEmbers = s.HearthLight = 0f;
            s.HearthKeeper = 0;
            if (message != null) Notifications.Post(message, s.Center);
        }

        /// <summary>The god clears the village campfire or brings it back (unlit: the people light it).</summary>
        public bool GodToggleHearth(SettlementData s, out string message)
        {
            message = null;
            if (s == null) return false;
            if (s.HearthState == HearthCleared)
            {
                s.HearthState = HearthUnlit;
                s.HearthGodKept = true;
                message = "«" + s.Name + "»: вогнище повернуто, люди скоро його розпалять";
            }
            else
            {
                s.HearthGodKept = false;
                ClearHearth(s, null);
                message = "«" + s.Name + "»: вогнище загашено й прибрано";
            }
            Notifications.Post(message, s.Center);
            return true;
        }

        // ---------------------------------------------------------------- small fires of their own

        void HourlyPersonalFires(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (s.IsRaining) return;
            double now = _clock.State.TotalMinutes;
            float R = _planet.Data.Radius;
            bool winter = _clock.State.Season == Season.Winter;
            foreach (var v in rt.Residents)
            {
                if (v == null || !v.Alive || v.Possessed || v.Carried || v.Undertaker || v.Brawling || v.CampaignId != 0 || v.BurnMinutes > 0f) continue;
                if (v.Phase != ActionPhase.Performing || v.Action == ActionType.Fight || v.Action == ActionType.Flee || v.Action == ActionType.Pray || v.Action == ActionType.MoveOrder) continue;
                if (SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) < LifeStage.Teen || _arson.ContainsKey(v.Id)) continue;
                if (!winter && !rt.IsNightAt(v.Position)) continue;
                float fromCenter = SphericalMath.ArcDistance(v.Position, s.Center, R);
                bool away = fromCenter > s.Radius * 1.1f;
                bool homelessCold = v.HomeBuildingId < 0 && s.HearthState != HearthLit && fromCenter > 3f;
                if (!away && !homelessCold) continue;
                if (_planet.Data.IsWater(v.Position) || _rng.NextDouble() > 0.5) continue;
                if (PersonalFireNear(v.Position, 6f) != null) continue;
                LightPersonalFire(rt, v, now);
            }
        }

        PersonalFire PersonalFireNear(Vector3 dir, float dist)
        {
            float R = _planet.Data.Radius;
            foreach (var f in _personalFires) if (SphericalMath.ArcDistance(f.Pos, dir, R) < dist) return f;
            return null;
        }

        void LightPersonalFire(SettlementRuntime rt, VillagerData v, double now)
        {
            Vector3 spot = SphericalMath.RandomNearby(v.Position, 1.3f / _planet.Data.Radius, _rng);
            if (_planet.Data.IsWater(spot)) return;
            _personalFires.Add(new PersonalFire { SettlementId = rt.Data.Id, OwnerId = v.Id, Pos = spot, Until = now + 150.0 + _rng.NextDouble() * 90.0 });
            if (v.Action != ActionType.Sleep) { HoldVillager(v, 4f, spot); VillagerView.Play(v.Id, Gesture.Pet); }
        }

        void TickPersonalFires(double now)
        {
            float R = _planet.Data.Radius;
            for (int i = _personalFires.Count - 1; i >= 0; i--)
            {
                var f = _personalFires[i];
                var owner = GetVillager(f.OwnerId);
                var rt = GetRuntime(f.SettlementId);
                bool keep = now < f.Until && owner != null && owner.Alive && rt != null && !rt.Data.IsRaining;
                if (keep && SphericalMath.ArcDistance(owner.Position, f.Pos, R) > 8f)
                {
                    keep = false;   // the owner left: somebody else may still sit by it
                    foreach (var o in rt.Residents)
                        if (o != owner && o.Alive && SphericalMath.ArcDistance(o.Position, f.Pos, R) < 4f) { keep = true; f.OwnerId = o.Id; break; }
                }
                if (!keep)
                {
                    if (f.View != null) f.View.Extinguish();
                    _personalFires.RemoveAt(i);
                    continue;
                }
                if (f.View == null && _roots.TryGetValue(f.SettlementId, out var root) && root != null)
                    f.View = SmallFireView.Create(root.transform, WrathGround(f.Pos), f.Pos.normalized, (float)(_rng.NextDouble() * 360.0));
            }
        }

        // ---------------------------------------------------------------- arson after a bitter quarrel

        void HourlyArson(SettlementRuntime rt)
        {
            if (rt.Data.IsRaining) return;
            double now = _clock.State.TotalMinutes;
            foreach (var v in rt.Residents)
            {
                if (_arson.ContainsKey(v.Id) || !KeeperFree(v, now, false)) continue;
                bool wicked = v.Misdeeds >= 2 || (v.Traits.Aggression >= 0.55f && v.Traits.Friendliness <= 0.45f);
                if (!wicked) continue;
                if (SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) < LifeStage.Adult) continue;
                if (_rng.NextDouble() > (v.Misdeeds >= 3 ? 0.018 : 0.010)) continue;   // Stage 68: wicked villagers occasionally commit arson!
                Relationship worst = null;
                foreach (var r in v.Relationships) if (r != null && r.Value <= -30f && (worst == null || r.Value < worst.Value)) worst = r;
                VillagerData victim = worst != null ? GetVillager(worst.OtherId) : null;
                BuildingData home = null;
                SettlementRuntime owner = rt;
                if (victim != null && victim.Alive && victim.SpouseId != v.Id && victim.HomeBuildingId >= 0 && victim.HomeBuildingId != v.HomeBuildingId)
                    home = FindBuilding(victim.HomeBuildingId, out owner);
                // Stage 68: hardened wicked villagers can also torch a random neighbor's building even without a deep grudge!
                if (home == null && v.Misdeeds >= 2 && rt.Data.Buildings.Count > 1)
                {
                    var cand = rt.Data.Buildings[_rng.Next(rt.Data.Buildings.Count)];
                    if (cand != null && cand.Id != v.HomeBuildingId && cand.Usable && !cand.Burned && cand.Type != BuildingType.Well && cand.Type != BuildingType.Farm)
                    { home = cand; owner = rt; }
                }
                if (home == null || owner == null || !home.Usable || home.Burned || WrathState.IsBurning(home.Id, now)) continue;
                _arson[v.Id] = new ArsonPlan { BuildingId = home.Id, VictimId = victim != null ? victim.Id : -1, GiveUp = now + 180.0 };
                _brain.OrderMove(v, rt, SphericalMath.RandomNearby(home.Position, (BuildingCatalog.Footprint(home.Type) + 1.2f) / _planet.Data.Radius, _rng));
            }
        }

        void TickArson(double now)
        {
            if (_arson.Count == 0) return;
            float R = _planet.Data.Radius;
            List<int> done = null;
            foreach (var kv in _arson)
            {
                var v = GetVillager(kv.Key);
                var plan = kv.Value;
                var b = FindBuilding(plan.BuildingId, out var owner);
                var rt = v != null ? GetRuntime(v.SettlementId) : null;
                if (v == null || !v.Alive || v.Possessed || v.Carried || v.CampaignId != 0 || b == null || owner == null || rt == null || b.Burned || now > plan.GiveUp || WrathState.IsBurning(b.Id, now))
                {
                    (done ??= new List<int>()).Add(kv.Key);
                    continue;
                }
                float foot = BuildingCatalog.Footprint(b.Type);
                if (SphericalMath.ArcDistance(v.Position, b.Position, R) > foot + 2.6f)
                {
                    if (v.Action != ActionType.MoveOrder && v.HoldUntil <= now)
                        _brain.OrderMove(v, rt, SphericalMath.RandomNearby(b.Position, (foot + 1.2f) / R, _rng));
                    continue;
                }
                var victim = GetVillager(plan.VictimId);
                HoldVillager(v, 2f, b.Position);
                VillagerView.Play(v.Id, Gesture.Angry);
                ArsonIgnite(owner, b, 120f + (float)_rng.NextDouble() * 60f);
                v.Misdeeds++;
                string what = (v.Gender == Gender.Female ? "підпалила хату " : "підпалив хату ") + (victim != null ? victim.FullName : "сусіда");
                Karma.Bad(v, what, true);
                if (victim != null) { var rel = SocialUtil.Get(victim, v.Id, true); if (rel != null) rel.Value = -100f; }
                Notifications.Post("«" + owner.Data.Name + "»: " + v.FullName + " у люті " + what + "!", b.Position);
                (done ??= new List<int>()).Add(kv.Key);
            }
            if (done != null) foreach (int id in done) _arson.Remove(id);
        }

        /// <summary>A house fire started by a person (no thunder): the neighbours come to put it out (TickFirefight).</summary>
        void ArsonIgnite(SettlementRuntime rt, BuildingData b, float minutes)
        {
            double now = _clock.State.TotalMinutes;
            if (!WrathState.IsBurning(b.Id, now)) WrathState.FireStarted[b.Id] = now;
            WrathState.Extend(WrathState.FireUntil, b.Id, now + minutes);
            var view = GetBuildingView(b.Id);
            Vector3 at = view != null ? view.transform.position : WrathGround(b.Position);
            if (!_wrathFires.TryGetValue(b.Id, out var fx) || fx == null)
            {
                float foot = BuildingCatalog.Footprint(b.Type);
                fx = WrathFireFx.Spawn(at, b.Position, foot, foot * 1.15f);
                if (view != null) fx.transform.SetParent(view.transform, true);
                _wrathFires[b.Id] = fx;
            }
            foreach (var o in rt.Residents)
                if (o.Alive && !o.Carried && SphericalMath.ArcDistance(o.Position, b.Position, _planet.Data.Radius) < rt.Radius * 1.5f)
                    o.Happiness = Mathf.Max(0f, o.Happiness - 4f);
        }
    }
}
