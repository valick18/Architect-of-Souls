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
    /// Stage 14, fire and survival:
    /// - a person can be set on fire (the god's fire, a miracle): flames on the body, panic, running to the water,
    ///   burns hurt and can kill; water, rain or people beating the flames down put it out;
    /// - villagers fight house fires: the brave ones come running, throw water and can save the house if enough of
    ///   them help in time (a well nearby and rain help); too late and the house burns down as before;
    /// - the god in a human body can carry a body in a coffin to the cemetery and bury it, throw water on a fire
    ///   and beat out the flames on a burning person.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float PersonBurnMinutes = 40f;
        readonly Dictionary<int, WrathFireFx> _personFires = new Dictionary<int, WrathFireFx>();
        readonly Dictionary<int, float> _fireWater = new Dictionary<int, float>();
        float _firefightTimer;

        // ---------------------------------------------------------------- burning people

        public bool IgniteVillager(VillagerData v, float minutes)
        {
            if (v == null || !v.Alive) return false;
            bool fresh = v.BurnMinutes <= 0f;
            v.BurnMinutes = Mathf.Max(v.BurnMinutes, minutes);
            if (!fresh) return true;
            var view = GetView(v.Id);
            if (view != null && (!_personFires.TryGetValue(v.Id, out var old) || old == null))
            {
                var fx = WrathFireFx.Spawn(view.transform.position, view.transform.up, 0.7f, 1.7f, 600f);
                fx.transform.SetParent(view.transform, true);
                _personFires[v.Id] = fx;
                FloatingText.Spawn(view.transform.position + view.transform.up * 2.3f, view.transform.up, "Горю!", new Color(1f, 0.5f, 0.2f), 20, 0f, 1.6f);
            }
            VillagerView.Play(v.Id, Gesture.Startled, 0f);
            v.SetNeed(NeedType.Safety, 0f);
            return true;
        }

        public void ExtinguishVillager(VillagerData v, string how)
        {
            if (v == null) return;
            v.BurnMinutes = 0f;
            if (_personFires.TryGetValue(v.Id, out var fx) && fx != null) fx.Stop();
            _personFires.Remove(v.Id);
            var view = GetView(v.Id);
            if (view != null) GestureFx.Splash(view.transform.position + view.transform.up * 1.2f, view.transform.up);
            if (how != null && v.Alive) Notifications.Post(v.FullName + ": " + how, v.Position);
        }

        void TickBurning(float minutes)
        {
            float R = _planet.Data.Radius;
            for (int i = _villagerList.Count - 1; i >= 0; i--)
            {
                var v = _villagerList[i];
                if (v.BurnMinutes <= 0f) { if (_personFires.ContainsKey(v.Id)) ExtinguishVillager(v, null); continue; }
                var rt = GetRuntime(v.SettlementId);
                bool rain = rt != null && rt.Data.IsRaining;
                if (_planet.Data.IsWater(v.Position) || ShoreUtil.NearestWater(_planet.Data, v.Position, 1.2f, out _, out _))
                {
                    ExtinguishVillager(v, v.Gender == Gender.Female ? "кинулася у воду й загасила полум'я" : "кинувся у воду й загасив полум'я");
                    continue;
                }
                v.BurnMinutes -= minutes * (rain ? 3f : 1f);
                v.Health -= minutes * 1.1f;
                v.Happiness = Mathf.Max(0f, v.Happiness - minutes * 0.3f);
                v.SetNeed(NeedType.Safety, 0f);
                if (v.Health <= 0f)
                {
                    v.BurnMinutes = 0f;
                    if (_personFires.TryGetValue(v.Id, out var fx) && fx != null) fx.Stop();
                    _personFires.Remove(v.Id);
                    if (rt != null) _brain.Kill(v, rt, "вогню");
                    continue;
                }
                if (v.BurnMinutes <= 0f) { ExtinguishVillager(v, null); continue; }
                if (rt == null) continue;
                // people around beat the flames down
                int helpers = 0;
                foreach (var o in rt.Residents)
                {
                    if (o == v || !o.Alive || o.Possessed || o.Carried || o.Undertaker || o.BurnMinutes > 0f || o.CampaignId != 0) continue;
                    float d = SphericalMath.ArcDistance(o.Position, v.Position, R);
                    if (d > 12f) continue;
                    bool close = o.SpouseId == v.Id || SocialUtil.Related(o, v) || SocialUtil.ValueOf(o, v.Id) >= 40f;
                    if (!close && o.Traits.Bravery < 0.5f) continue;
                    if (d < 1.8f)
                    {
                        helpers++;
                        var ov = GetView(o.Id);
                        if (ov != null && ov.CurrentGesture == Gesture.None && _rng.NextDouble() < 0.2) ov.PlayGesture(Gesture.Comfort, 0f, 0f, v.Id);
                    }
                    else if (o.Action != ActionType.MoveOrder && _rng.NextDouble() < 0.1) _brain.OrderMove(o, rt, v.Position);
                }
                if (helpers > 0)
                {
                    v.BurnMinutes -= minutes * 4f * helpers;
                    if (v.BurnMinutes <= 0f) { ExtinguishVillager(v, "люди збили полум'я"); continue; }
                }
                // panic: run to the water when it is close, else run about
                if (v.Possessed || v.Carried || v.Undertaker || v.Brawling || v.CampaignId != 0) continue;
                if (v.Action == ActionType.MoveOrder && v.Phase == ActionPhase.Moving) continue;
                v.HoldUntil = 0;
                Vector3 shore = ShoreUtil.SnapToShore(_planet.Data, v.Position, 22f, 0.3f);
                Vector3 to = SphericalMath.ArcDistance(shore, v.Position, R) > 0.5f ? shore : SphericalMath.RandomNearby(v.Position, 8f / R, _rng);
                if (!_planet.Data.IsWater(to)) _brain.OrderMove(v, rt, to);
            }
        }

        // ---------------------------------------------------------------- fighting house fires

        BuildingData FindBuilding(int id, out SettlementRuntime owner)
        {
            foreach (var rt in _runtimes)
            {
                var b = rt.GetBuilding(id);
                if (b != null && rt.Data.Buildings.Contains(b)) { owner = rt; return b; }
            }
            owner = null;
            return null;
        }

        void TickFirefight(float minutes)
        {
            if (WrathState.FireUntil.Count == 0) return;
            double now = _clock.State.TotalMinutes;
            float R = _planet.Data.Radius;
            _firefightTimer -= minutes;
            bool recruit = _firefightTimer <= 0f;
            if (recruit) _firefightTimer = 6f;
            List<int> saved = null;
            foreach (var kv in WrathState.FireUntil)
            {
                if (kv.Value <= now) continue;
                var b = FindBuilding(kv.Key, out var owner);
                if (b == null) continue;
                float foot = BuildingCatalog.Footprint(b.Type);
                int helpers = 0, called = 0;
                bool well = false;
                foreach (var ob in owner.Data.Buildings)
                    if (ob != null && ob.Type == BuildingType.Well && ob.Usable && SphericalMath.ArcDistance(ob.Position, b.Position, R) < 25f) { well = true; break; }
                foreach (var v in owner.Residents)
                {
                    if (!v.Alive || v.IsBound || v.Possessed || v.Carried || v.Undertaker || v.Brawling || v.CampaignId != 0 || v.BurnMinutes > 0f) continue;
                    if (SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) < LifeStage.Teen) continue;
                    if (VillageLife.Villagers.AI.VillagerBrain.HasLethalNeed(v)) continue;   // Fix pack 3: half dead of thirst / hunger: drinks first
                    float d = SphericalMath.ArcDistance(v.Position, b.Position, R);
                    if (d <= foot + 2.8f) { helpers++; ThrowWater(v, b); continue; }
                    if (recruit && called < 6 && d < owner.Radius * 1.6f && v.Traits.Bravery > 0.25f && v.Action != ActionType.MoveOrder && v.HoldUntil <= now)
                    {
                        Vector3 spot = SphericalMath.RandomNearby(b.Position, (foot + 1.8f) / R, _rng);
                        if (!_planet.Data.IsWater(spot) && _brain.OrderMove(v, owner, spot)) called++;
                    }
                }
                if (helpers == 0) continue;
                float water = helpers * minutes * (well ? 1.5f : 1f) * (owner.Data.IsRaining ? 2f : 1f);
                if (AddFireWater(b, water)) (saved ??= new List<int>()).Add(b.Id);
            }
            if (saved != null) foreach (int id in saved) PutOutBuilding(id, false);
        }

        /// <summary>Adds thrown water (person-minutes); true when the fire is beaten.</summary>
        bool AddFireWater(BuildingData b, float water)
        {
            _fireWater.TryGetValue(b.Id, out var w);
            w += water;
            _fireWater[b.Id] = w;
            return w >= BuildingCatalog.Footprint(b.Type) * 22f;
        }

        void ThrowWater(VillagerData v, BuildingData b)
        {
            HoldVillager(v, 3f, b.Position);
            v.FireBucketUntil92 = Time.time + 2.8f;
            var view = GetView(v.Id);
            if (view == null || view.CurrentGesture != Gesture.None || _rng.NextDouble() > 0.35) return;
            view.PlayGesture(Gesture.PrankSplash, 0f, 0f, -1);
            var bv = GetBuildingView(b.Id);
            Vector3 p = bv != null ? bv.transform.position + bv.transform.up * 1.6f : WrathGround(b.Position);
            Vector3 up = b.Position.normalized;
            GestureFx.Splash(p, up, 0.72f);
            GestureFx.Sparkles(p, up, new Color(0.45f, 0.85f, 1.0f), 10, 1.25f, 0f);
        }

        void PutOutBuilding(int id, bool byGod)
        {
            double now = _clock.State.TotalMinutes;
            float p = WrathState.FireProgress(id, now);
            WrathState.FireUntil.Remove(id);
            WrathState.FireStarted.Remove(id);
            _fireWater.Remove(id);
            if (_wrathFires.TryGetValue(id, out var fx) && fx != null) fx.Stop();
            _wrathFires.Remove(id);
            var b = FindBuilding(id, out var rt);
            if (b == null) return;
            if (p > 0.8f) { BurnDown(rt, b); return; }   // too late: only the frame is left
            foreach (var v in rt.Residents)
                if (v.Alive && SphericalMath.ArcDistance(v.Position, b.Position, _planet.Data.Radius) < BuildingCatalog.Footprint(b.Type) + 4f)
                {
                    v.Happiness = Mathf.Min(100f, v.Happiness + 6f);
                    Karma.Good(v, 1, "гасив(ла) пожежу: " + b.Name.ToLower());   // Stage 23
                    if (_rng.NextDouble() < 0.5) VillagerView.Play(v.Id, Gesture.Cheer, 0f, Random.value * 0.4f, -1);
                }
            Notifications.Post("«" + rt.Data.Name + "»: " + (byGod ? "ви разом із людьми загасили " : "люди загасили ") + "пожежу, «" + b.Name + "» врятовано!", b.Position);
        }

        /// <summary>Stage 14: the god's body throws water on a burning building (minutes = game minutes of work).</summary>
        public bool GodThrowWater(BuildingData b, float minutes)
        {
            if (b == null || !WrathState.IsBurning(b.Id, _clock.State.TotalMinutes)) return false;
            if (AddFireWater(b, minutes * 3f)) PutOutBuilding(b.Id, true);
            return true;
        }

        /// <summary>Stage 14: a burning building or a burning person within dist world units.</summary>
        public bool FireNear(Vector3 dir, float dist)
        {
            double now = _clock.State.TotalMinutes;
            float R = _planet.Data.Radius;
            foreach (var kv in WrathState.FireUntil)
            {
                if (kv.Value <= now) continue;
                var b = FindBuilding(kv.Key, out _);
                if (b != null && SphericalMath.ArcDistance(b.Position, dir, R) < dist) return true;
            }
            foreach (var id in _personFires.Keys)
            {
                var v = GetVillager(id);
                if (v != null && v.BurnMinutes > 0f && SphericalMath.ArcDistance(v.Position, dir, R) < dist) return true;
            }
            return false;
        }

        public bool IsBurning(BuildingData b) => b != null && WrathState.IsBurning(b.Id, _clock.State.TotalMinutes);

        // ---------------------------------------------------------------- the god's body at a funeral

        public CorpseRecord GodCarried(VillagerData god, out SettlementData owner)
        {
            owner = null;
            if (god == null) return null;
            foreach (var s in _settlements)
            {
                if (s.Corpses == null) continue;
                foreach (var c in s.Corpses) if (c.ByGod && c.CarrierId == god.Id) { owner = s; return c; }
            }
            return null;
        }

        public bool GodPickUpCorpse(VillagerData god, CorpseRecord c, SettlementData s, out string message)
        {
            message = null;
            var rt = s != null ? GetRuntime(s.Id) : null;
            if (rt == null || c == null) { message = "Тіла немає"; return false; }
            if (c.CarrierId >= 0) ReleaseUndertaker(c);
            if (!ReservePlot(rt, c)) { message = "Немає місця для могили"; return false; }
            c.CarrierId = god.Id;
            c.ByGod = true;
            c.Phase = 1;
            c.PhaseMinutes = 0f;
            if (_corpseViews.TryGetValue(c.VillagerId, out var cv) && cv != null)
            {
                cv.MakeCoffin();
                var gv = GetView(god.Id);
                cv.SetCarriers(gv != null ? gv.transform : null, null);
            }
            CallMourners(rt, c, PlotDirection(s, c));
            FuneralGloat(rt, c);
            message = "Ви поклали " + c.Name + " у домовину. Несіть її на кладовище, село збирається на похорон";
            return true;
        }

        public float GodDistanceToPlot(VillagerData god, CorpseRecord c, SettlementData s) =>
            SphericalMath.ArcDistance(god.Position, PlotDirection(s, c), _planet.Data.Radius);

        /// <summary>Digging and burying by the god's body; done = the grave is closed.</summary>
        public void GodBury(VillagerData god, CorpseRecord c, SettlementData s, float minutes, out bool done)
        {
            done = false;
            var rt = GetRuntime(s.Id);
            if (rt == null) return;
            float R = _planet.Data.Radius;
            Vector3 grave = PlotDirection(s, c);
            _corpseViews.TryGetValue(c.VillagerId, out var cv);
            if (c.Phase < 2)
            {
                c.Phase = 2;
                c.Position = SphericalMath.MoveTowards(grave, god.Position, -1.2f / R);
                if (cv != null) cv.PutDown();
            }
            c.PhaseMinutes += minutes;
            GrieveAtGrave(rt, c, grave, minutes);
            float k = c.PhaseMinutes / BurialWorkMinutes;
            if (cv != null && k > 0.7f) { c.Position = grave; cv.SetSink((k - 0.7f) / 0.3f); }
            if (c.PhaseMinutes >= BurialWorkMinutes) { Bury(rt, c); done = true; }
        }

        public void GodDropCorpse(VillagerData god)
        {
            var c = GodCarried(god, out _);
            if (c == null) return;
            if (_corpseViews.TryGetValue(c.VillagerId, out var cv) && cv != null) cv.PutDown();
            ReleaseUndertaker(c);
        }
    }
}
