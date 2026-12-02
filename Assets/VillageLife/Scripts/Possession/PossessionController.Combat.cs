using System.Collections.Generic;
using UnityEngine;
using VillageLife.Animals;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Possession
{
    /// <summary>
    /// Stage 9 for the god in a human body: collisions (people, buildings, trees, campfires, animals), swimming with
    /// stamina and drowning, hand-to-hand fights (X strike with combos and weapons from the village's techs, B block,
    /// Space dodge), opponents that chase and hit back, defenders who join, enemies at war who attack on sight,
    /// fights with animals (meat from prey), and the Tab menu of social actions.
    /// </summary>
    public sealed partial class PossessionController
    {
        public const float BodyRadius = 0.32f;
        public const float MeleeRange = 1.25f;
        public const float BrawlLeash = 25f;
        public const int MaxBrawlers = 4;

        sealed class Brawler
        {
            public VillagerData V;
            public float Cooldown;
            public float Calm;
            public float PendingHit = -1f;   // Stage 12: seconds until the swing that started lands
        }

        readonly List<Brawler> _brawlers = new List<Brawler>();
        readonly List<KeyValuePair<VillagerData, float>> _followers = new List<KeyValuePair<VillagerData, float>>();
        float _attackCooldown, _lastStrike, _aggroTimer, _followTimer, _blessCooldown, _drownFlash;
        int _combo;
        bool _blocking, _inWater, _swimMoving, _menuOpen, _combatMode82;
        AnimalData _animal;
        Vector2 _menuScroll;
        static readonly AvatarAct[] MenuActs =
        {
            AvatarAct.Joke, AvatarAct.Hug, AvatarAct.Praise, AvatarAct.Comfort, AvatarAct.Gift, AvatarAct.Teach,
            AvatarAct.Reconcile, AvatarAct.Bless, AvatarAct.Gossip, AvatarAct.Insult, AvatarAct.Rob
        };

        // ---------------------------------------------------------------- collisions

        /// <summary>Pushes the next position out of every obstacle (sliding along it).</summary>
        Vector3 ResolveCollisions(Vector3 from, Vector3 next)
        {
            var me = _target;
            float R = _planet.Data.Radius;
            bool airborne = _jumpHeight > 0.5f;
            Vector3 p = next;
            for (int pass = 0; pass < 2; pass++)
            {
                var all = _settlements.Villagers;
                for (int i = 0; i < all.Count; i++)
                {
                    var o = all[i];
                    if (o == me || o == null || !o.Alive || o.Carried) continue;
                    // Stage 28: a baby in a sling rides on its carrier (its position IS the carrier's): it is never an obstacle.
                    // It was: the mother pushed against her own baby, Push saw distance 0 and froze her on the spot.
                    if (o.CarrierId >= 0) continue;
                    Push(ref p, from, o.Position, BodyRadius + 0.3f, R);
                }
                var list = _settlements.Settlements;
                for (int i = 0; i < list.Count; i++)
                {
                    var s = list[i];
                    if (SphericalMath.ArcDistance(p, s.Center, R) > s.Radius * 4f + 15f) continue;
                    if (!airborne && s.HearthState != SettlementManager.HearthCleared) Push(ref p, from, s.Center, 0.75f, R); // Stage 44: cleared campfire no longer blocks walking on plazas
                    foreach (var b in s.Buildings)
                    {
                        if (b == null || b.Type == BuildingType.Farm || b.Type == BuildingType.Pen) continue;   // fields and pens: below
                        Push(ref p, from, b.Position, BuildingCatalog.Footprint(b.Type) * 0.6f, R);   // Stage 24: the real walls
                    }
                    var rt = _settlements.GetRuntime(s.Id);
                    if (rt == null) continue;
                    foreach (var n in rt.Nodes)
                        if (n != null && n.Type == ResourceType.Wood && n.Available) Push(ref p, from, n.Position, 0.45f, R);
                    if (!airborne) p = _settlements.KeepOffFences(rt, from, p);   // Stage 24: fences of pens, the pasture, cemeteries; fields
                }
                var am = AnimalManager.Instance;
                if (am != null)
                {
                    var animals = am.Animals;
                    for (int i = 0; i < animals.Count; i++)
                    {
                        var a = animals[i];
                        if (a == null || !a.Alive) continue;
                        float size = a.Info.Size;
                        if (airborne && size < 0.8f) continue;
                        Push(ref p, from, a.Position, BodyRadius + size * 0.3f, R);
                    }
                }
            }
            return p.normalized;
        }

        static void Push(ref Vector3 p, Vector3 from, Vector3 center, float min, float R)
        {
            float d = SphericalMath.ArcDistance(p, center, R);
            if (d >= min || d > 30f) return;
            if (d < 1e-4f) return;   // Stage 28: exactly on it (a carried thing, a body overlapping): no push, never a freeze
            Vector3 t = SphericalMath.ProjectTangent(p - center, center, from - center);
            p = SphericalMath.Rotate(center.normalized, t, min / R);
        }

        // ---------------------------------------------------------------- swimming

        void TickSwim(float dt)
        {
            var v = _target;
            _inWater = Deep(v.Position);
            if (!_inWater) return;
            v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) - dt * (_swimMoving ? 0.6f : 0.3f));
            if (v.Need(NeedType.Water) < 90f) v.SetNeed(NeedType.Water, v.Need(NeedType.Water) + dt * 2f);
            if (v.Need(NeedType.Rest) > 3f) return;
            v.Health -= dt * 3f;
            _drownFlash -= dt;
            if (_drownFlash <= 0f) { _drownFlash = 2f; Flash("Ви тонете! Пливіть до берега!"); }
            if (v.Health <= 0f)
            {
                var rt = _settlements.GetRuntime(v.SettlementId);
                if (rt != null) _settlements.Brain.Kill(v, rt, "утоплення");
            }
        }

        /// <summary>Nearest land point (for leaving the body in water).</summary>
        Vector3 FindShore(Vector3 from)
        {
            var pd = _planet.Data;
            float R = pd.Radius;
            if (!pd.IsWater(from)) return from;
            SphericalMath.TangentBasis(from, out var t1, out var t2);
            for (float r = 1f; r < 120f; r += 1.5f)
                for (int k = 0; k < 24; k++)
                {
                    float a = k * Mathf.PI * 2f / 24f;
                    Vector3 d = SphericalMath.Rotate(from, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / R);
                    if (!pd.IsWater(d)) return d;
                }
            var home = _settlements.GetSettlement(_target.SettlementId);
            return home != null ? home.Center : from;
        }

        /// <summary>Puts the body on the water surface: horizontal while swimming, upright while treading water.
        /// Returns the "feet" point the camera should use.</summary>
        /// <summary>Stage 24: deep enough to swim: the water is over half a unit deep and the rendered ground lies under its
        /// surface (no more swimming over the beach where the shore mesh is above the water).</summary>
        bool Deep(Vector3 d)
        {
            var pd = _planet.Data;
            if (!pd.IsWater(d) || pd.WaterDepth(d) < 0.6f) return false;
            float surface = pd.Radius + Mathf.Max(0f, pd.WaterLevelAt(d));
            return !_planet.TryGetGround(d, out var g, out _) || (g - _planet.Center).magnitude < surface + 0.05f;
        }

        Vector3 SwimPose(Vector3 c, Vector3 up, float height)
        {
            // Stage 24: the surface of a lake in the hills is above sea level
            float R = _planet.Data.Radius + Mathf.Max(0f, _planet.Data.WaterLevelAt(up));
            var tr = _view.transform;
            if (_swimMoving)
            {
                // rebuilt from the heading every frame: VillagerView slerps from the current rotation, so tilting the
                // previous value would accumulate
                Vector3 heading = SphericalMath.ProjectTangent(tr.forward, up, _camFwd);
                Vector3 right = Vector3.Cross(up, heading);
                tr.position = c + up * (R - 0.45f);
                tr.rotation = Quaternion.AngleAxis(70f, right) * Quaternion.LookRotation(heading, up);
            }
            else tr.position = c + up * (R - height * 0.78f);
            return c + up * (R - height + 0.5f);
        }

        // ---------------------------------------------------------------- weapons

        static float WeaponFactor(SettlementData s)
        {
            float k = 1f;
            if (TechTree.Has(s, TechId.Hunting)) k *= 1.15f;
            if (TechTree.Has(s, TechId.Bronze)) k *= 1.2f;
            if (TechTree.Has(s, TechId.Iron)) k *= 1.3f;
            if (TechTree.Has(s, TechId.Warfare)) k *= 1.15f;
            return k;
        }

        // Stage 25 + 82: named after the weapon VillagerView puts in the body's hand (including modern firearms!)
        static string WeaponName(SettlementData s)
        {
            var gun = VillageLife.Combat.ModernWeapons76.BestFirearm(s);
            if (gun == VillageLife.Combat.ModernWeapons76.FirearmKind.AssaultRifle) return Loc.T("штурмова гвинтівка", "assault rifle");
            if (gun == VillageLife.Combat.ModernWeapons76.FirearmKind.Pistol) return Loc.T("пістолет", "pistol");
            if (gun == VillageLife.Combat.ModernWeapons76.FirearmKind.Revolver) return Loc.T("револьвер", "revolver");
            return VillagerView.WeaponTierOf(s) >= 2 ? "залізний меч і щит" : VillagerView.WeaponTierOf(s) == 1 ? "бронзовий короткий меч" :
                TechTree.Has(s, TechId.Hunting) ? "спис" : TechTree.Has(s, TechId.StoneTools) ? "кам'яний кийок" : "кулаки";
        }

        // ---------------------------------------------------------------- the player's strikes

        void AvatarStrike()
        {
            var v = _target;
            if (_attackCooldown > 0f) return;
            _attackCooldown = 0.55f;
            float now = Time.unscaledTime;
            _combo = now - _lastStrike < 1.2f ? Mathf.Min(3, _combo + 1) : 1;
            _lastStrike = now;
            var home = _settlements.GetSettlement(v.SettlementId);
            float strength = Mathf.Sqrt(WeaponFactor(home)) * (1f + 0.15f * (_combo - 1));
            if (v.Need(NeedType.Rest) < 10f) { strength *= 0.5f; Flash("Ви виснажені: удари слабкі"); }
            if (_inWater) strength *= 0.5f;
            v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) - 1.5f);
            Perform(ActionType.Fight);
            _actionHold = 0.6f;

            // Stage 82: exact 3D crosshair raycast aiming for firearms! No melee arm-swing gesture when shooting a gun!
            if (VillageLife.Combat.ModernWeapons76.HasFirearm(home) && VillageLife.Combat.ModernWeapons76.Instance != null && Camera.main != null)
            {
                var gun = VillageLife.Combat.ModernWeapons76.BestFirearm(home);
                var cam = Camera.main;
                Ray aimRay = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                Vector3 muzzle = ChestOf(v) + cam.transform.right * 0.16f + cam.transform.forward * 0.35f;
                float maxRange = 36f;
                float terrainDist = maxRange;
                Vector3 aimPoint = aimRay.origin + aimRay.direction * maxRange;
                if (Physics.Raycast(aimRay, out var hitInfo, maxRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    terrainDist = hitInfo.distance;
                    aimPoint = hitInfo.point;
                }

                // Check exact ray distance against all alive villagers within 34 units
                float R = _planet.Data.Radius;
                VillagerData hitV = null;
                float bestT = terrainDist + 0.6f;
                var allV = _settlements.Villagers;
                for (int i = 0; i < allV.Count; i++)
                {
                    var o = allV[i];
                    if (o == null || o == v || !o.Alive || o.Carried) continue;
                    if (SphericalMath.ArcDistance(v.Position, o.Position, R) > 34f) continue;
                    Vector3 center = ChestOf(o);
                    Vector3 rel = center - aimRay.origin;
                    float proj = Vector3.Dot(rel, aimRay.direction);
                    if (proj <= 0.5f || proj >= bestT) continue;
                    float perpSqr = (rel - aimRay.direction * proj).sqrMagnitude;
                    if (perpSqr <= 0.68f * 0.68f) { bestT = proj; hitV = o; aimPoint = center; }
                }

                // Also check exact ray distance against all alive animals within 34 units
                AnimalData hitA = null;
                var am = AnimalManager.Instance;
                if (am != null && am.Animals != null)
                {
                    var allA = am.Animals;
                    for (int i = 0; i < allA.Count; i++)
                    {
                        var a = allA[i];
                        if (a == null || !a.Alive) continue;
                        if (SphericalMath.ArcDistance(v.Position, a.Position, R) > 34f) continue;
                        Vector3 center = _planet.ApproxSurfacePoint(a.Position) + a.Position.normalized * Mathf.Max(0.45f, a.Info.Size * 0.55f);
                        Vector3 rel = center - aimRay.origin;
                        float proj = Vector3.Dot(rel, aimRay.direction);
                        if (proj <= 0.5f || proj >= bestT) continue;
                        float rad = Mathf.Max(0.65f, a.Info.Size * 0.95f);
                        if ((rel - aimRay.direction * proj).sqrMagnitude <= rad * rad)
                        {
                            bestT = proj; hitA = a; hitV = null; aimPoint = center;
                        }
                    }
                }

                VillageLife.Combat.ModernWeapons76.Instance.SpawnTracer(muzzle, aimPoint);
                float gunMul = gun == VillageLife.Combat.ModernWeapons76.FirearmKind.AssaultRifle ? 2.4f : gun == VillageLife.Combat.ModernWeapons76.FirearmKind.Pistol ? 1.8f : 1.5f;
                if (hitV != null)
                {
                    float before = hitV.Health;
                    _settlements.GodAvatarAttack(v, hitV, strength * gunMul, out string msg, out bool fightsBack, isFirearm: true);
                    ShowStrikeOnVillager(hitV, Mathf.Max(0f, before - Mathf.Max(0f, hitV.Health)), !hitV.Alive, true, 0.06f);
                    Flash(string.IsNullOrEmpty(msg) ? Loc.T("Влучання!", "Hit!") : msg);
                    if (hitV.Alive && fightsBack && FindBrawler(hitV) == null) StartBrawl(hitV, null);
                    if (hitV.Alive) CallDefenders(hitV);
                    return;
                }
                if (hitA != null)
                {
                    ShowStrikeOnAnimal(hitA.Position, 0.06f);
                    HitAnimal(hitA, strength * gunMul);
                    return;
                }
                return;
            }

            // Stage 12: a real, readable melee blow (wind-up, impact, recovery) — only for melee weapons, never firearms!
            var swing = StrikeFor(home, _combo);
            if (_inWater) swing = Gesture.Punch;
            int swingTarget = _kind == TargetKind.Villager && _other != null ? _other.Id : -1;
            VillagerView.Play(v.Id, swing, 0f, 0f, swingTarget);
            float impact = ImpactDelay(swing);

            if (_kind == TargetKind.Villager && _other != null)
            {
                var o = _other;
                float before = o.Health;
                bool wasChild = IsChildOf(o);
                _settlements.GodAvatarAttack(v, o, strength, out string msg, out bool fightsBack);
                if (!wasChild) ShowStrikeOnVillager(o, Mathf.Max(0f, before - Mathf.Max(0f, o.Health)), !o.Alive, _combo >= 3, impact);
                if (!string.IsNullOrEmpty(msg)) Flash((_combo > 1 ? "Комбо ×" + _combo + "! " : "") + msg);
                var b = FindBrawler(o);
                if (b != null) b.Calm = 30f;
                if (o.Alive && fightsBack && b == null) StartBrawl(o, null);
                if (o.Alive) CallDefenders(o);
                return;
            }
            if (_animal != null && _animal.Alive)
            {
                ShowStrikeOnAnimal(_animal.Position, impact);
                HitAnimal(_animal, strength);
                return;
            }
            Flash("Ви б'єте повітря");
        }

        void HitAnimal(AnimalData a, float strength)
        {
            var v = _target;
            var rt = _settlements.GetRuntime(v.SettlementId);
            if (rt == null) return;
            var info = a.Info;
            float dmg = (12f + Random.value * 10f) * strength;
            bool tame = a.Tame;
            int owner = a.OwnerSettlementId;
            bool killed = rt.DamageAnimal(v, a, dmg);
            if (tame)
            {
                v.Misdeeds++;
                var ownerS = owner >= 0 ? _settlements.GetSettlement(owner) : null;
                var home = _settlements.GetSettlement(v.SettlementId);
                if (ownerS != null && home != null && ownerS != home) _settlements.AddGrievance(ownerS, home, killed ? 15f : 5f, "напад на худобу");
            }
            if (killed)
            {
                float meat = Mathf.Max(1f, Mathf.Round(info.Meat));
                rt.Stock.Meat += meat;
                v.Victories++;
                Flash("Ви вполювали " + info.Accusative + "! +" + meat.ToString("0") + " м'яса на склад «" + rt.Data.Name + "»");
            }
            else Flash(info.Name + ": здоров'я " + Mathf.RoundToInt(Mathf.Max(0f, a.Health)) + (info.Dangerous && !tame ? " — нападає на вас!" : " — тікає"));
        }

        // ---------------------------------------------------------------- opponents

        Brawler FindBrawler(VillagerData o)
        {
            for (int i = 0; i < _brawlers.Count; i++) if (_brawlers[i].V == o) return _brawlers[i];
            return null;
        }

        static bool IsChildOf(VillagerData v) => SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) == LifeStage.Child;

        bool StartBrawl(VillagerData o, string reason)
        {
            if (o == null || !o.Alive || o.Possessed || o.Carried || o.Brawling || o.CampaignId != 0 || IsChildOf(o)) return false;
            if (_brawlers.Count >= MaxBrawlers) return false;
            _settlements.Stop(o);
            o.Brawling = true;
            o.Destination = o.Position;
            _brawlers.Add(new Brawler { V = o, Cooldown = 0.7f + Random.value * 0.5f, Calm = 30f });
            if (!string.IsNullOrEmpty(reason)) Flash(reason);
            return true;
        }

        void EndBrawl(int index, string text, bool flee)
        {
            var b = _brawlers[index];
            _brawlers.RemoveAt(index);
            var o = b.V;
            if (o == null) return;
            o.Brawling = false;
            if (o.Alive)
            {
                o.PreviousPosition = o.Position;
                o.Destination = o.Position;
                o.Action = ActionType.Idle;
                o.Phase = ActionPhase.Performing;
                o.HasLookAt = false;
                _settlements.Stop(o);
                if (flee && _target != null)
                {
                    Vector3 away = (o.Position + (o.Position - _target.Position).normalized * (8f / _planet.Data.Radius)).normalized;
                    if (!_planet.Data.IsWater(away)) _settlements.OrderMove(o, away);
                }
            }
            if (!string.IsNullOrEmpty(text)) Flash(text);
        }

        void ReleaseAllBrawlers()
        {
            for (int i = _brawlers.Count - 1; i >= 0; i--) EndBrawl(i, null, false);
            _followers.Clear();
            _menuOpen = false;
        }

        /// <summary>Family, friends and enemies-at-war of the victim standing nearby join the fight.</summary>
        void CallDefenders(VillagerData victim)
        {
            var me = _target;
            float R = _planet.Data.Radius;
            var mine = _settlements.GetSettlement(me.SettlementId);
            int joined = 0;
            var all = _settlements.Villagers;
            for (int i = 0; i < all.Count && joined < 2 && _brawlers.Count < MaxBrawlers; i++)
            {
                var w = all[i];
                if (w == me || w == victim || !w.Alive || w.Brawling || w.Possessed || w.Traits == null || !_settlements.MayFight(w, true, true, false)) continue;   // war draft
                if (SphericalMath.ArcDistance(w.Position, victim.Position, R) > 10f) continue;
                bool family = w.Id == victim.SpouseId || SocialUtil.Related(w, victim);
                bool friend = SocialUtil.ValueOf(w, victim.Id) >= 40f;
                bool enemy = mine != null && _settlements.AtWar(mine, _settlements.GetSettlement(w.SettlementId));
                if (!(family || friend || enemy) || w.Traits.Bravery < 0.5f) continue;
                if (StartBrawl(w, "На захист " + victim.FirstName + " кидається " + w.FirstName + "!")) joined++;
            }
        }

        void TickCombat(float dt)
        {
            var me = _target;
            float R = _planet.Data.Radius;
            if (_attackCooldown > 0f) _attackCooldown -= dt;
            if (_blessCooldown > 0f) _blessCooldown -= dt;
            _blocking = InputService.Held(GameAction.Block) && !_inWater;
            if (_view != null) _view.ArmedForFight = (_combatMode82 || _brawlers.Count > 0 || _blocking) && !_inWater;   // Stage 25 + 82: weapon & uniform stay steadily equipped in combat mode
            if (_blocking && me.Action == ActionType.Idle) { me.Action = ActionType.Fight; me.Phase = ActionPhase.Performing; }
            if (_blocking) VillagerView.Play(me.Id, Gesture.Block, 0.25f);   // Stage 12: forearms up while B is held

            // enemies of a settlement at war attack on sight
            _aggroTimer -= dt;
            if (_aggroTimer <= 0f)
            {
                _aggroTimer = 1f;
                var mine = _settlements.GetSettlement(me.SettlementId);
                if (mine != null && _settlements.AtWarAny(mine))
                {
                    var all = _settlements.Villagers;
                    for (int i = 0; i < all.Count && _brawlers.Count < MaxBrawlers; i++)
                    {
                        var w = all[i];
                        if (w == me || !w.Alive || w.Brawling || w.Possessed || w.Traits == null || w.Traits.Bravery < 0.45f || !_settlements.MayFight(w, true, true, true)) continue;
                        if (SphericalMath.ArcDistance(w.Position, me.Position, R) > 12f) continue;
                        var ws = _settlements.GetSettlement(w.SettlementId);
                        if (!_settlements.AtWar(mine, ws)) continue;
                        StartBrawl(w, "Вороги з «" + ws.Name + "» помітили вас: " + w.FirstName + " нападає!");
                    }
                }
            }

            for (int i = _brawlers.Count - 1; i >= 0; i--)
            {
                var b = _brawlers[i];
                var o = b.V;
                if (o == null || !o.Alive) { if (o != null) o.Brawling = false; _brawlers.RemoveAt(i); continue; }
                float d = SphericalMath.ArcDistance(o.Position, me.Position, R);
                if (d > BrawlLeash) { EndBrawl(i, o.FirstName + " відстав(ла)", false); continue; }
                if (o.Health < 20f) { me.Victories++; VillagerView.Play(o.Id, Gesture.Cower, 1.2f); EndBrawl(i, o.FirstName + " здається й тікає!", true); continue; }
                b.Calm -= dt;
                if (b.Calm <= 0f) { EndBrawl(i, o.FirstName + " охолов(ла) і йде геть", false); continue; }

                Vector3 up = o.Position.normalized;
                var oHome82 = _settlements.GetSettlement(o.SettlementId);
                var oGun82 = VillageLife.Combat.ModernWeapons76.BestFirearm(oHome82);
                if (oGun82 != VillageLife.Combat.ModernWeapons76.FirearmKind.None)
                {
                    // Stage 82: AI villagers with firearms engage at ranged distance and shoot real bullets with realistic imperfect accuracy!
                    float gunRange = oGun82 == VillageLife.Combat.ModernWeapons76.FirearmKind.AssaultRifle ? 16f : 12f;
                    if (d > gunRange)
                    {
                        var sp = SpeciesRegistry.Get(o.SpeciesId);
                        float speed = Mathf.Max(0.3f, sp.WalkSpeed) * 3.2f * 1.5f * VillagerBrain.SpeedFactor(o, sp);
                        float step = Mathf.Min(d - gunRange * 0.85f, speed * dt);
                        Vector3 dir = SphericalMath.ProjectTangent(me.Position - o.Position, up, me.Position);
                        Vector3 nxt = SphericalMath.Rotate(up, dir, Mathf.Max(0f, step) / R);
                        if (!_planet.Data.IsWater(nxt))
                        {
                            o.Position = nxt;
                            o.Action = ActionType.Wander;
                            o.Phase = ActionPhase.Moving;
                            o.HasLookAt = false;
                        }
                    }
                    else
                    {
                        o.Action = ActionType.Fight;
                        o.Phase = ActionPhase.Performing;
                        o.LookAt = me.Position;
                        o.HasLookAt = true;
                        b.Cooldown -= dt;
                        if (b.Cooldown <= 0f)
                        {
                            b.Cooldown = oGun82 == VillageLife.Combat.ModernWeapons76.FirearmKind.AssaultRifle
                                ? (0.70f + Random.value * 0.45f)
                                : (1.10f + Random.value * 0.55f);
                            b.Calm = 30f;
                            float baseAcc = oGun82 == VillageLife.Combat.ModernWeapons76.FirearmKind.AssaultRifle ? 0.60f
                                : oGun82 == VillageLife.Combat.ModernWeapons76.FirearmKind.Pistol ? 0.54f : 0.48f;
                            float hitChance = Mathf.Clamp(baseAcc - Mathf.Clamp01(d / 28f) * 0.18f, 0.22f, 0.72f);
                            bool hit = Random.value <= hitChance;
                            Vector3 muzzle = ChestOf(o);
                            Vector3 targetPt = ChestOf(me);
                            if (!hit)
                            {
                                Vector3 side = Vector3.Cross(me.Position.normalized, (targetPt - muzzle).normalized).normalized;
                                float missSide = (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.95f, 2.3f);
                                float missUp = Random.Range(-0.25f, 1.15f);
                                targetPt += side * missSide + me.Position.normalized * missUp;
                            }
                            if (VillageLife.Combat.ModernWeapons76.Instance != null)
                                VillageLife.Combat.ModernWeapons76.Instance.SpawnTracer(muzzle, targetPt);
                            if (hit)
                            {
                                EnemyHit(o);
                                if (!me.Alive) return;
                            }
                            else
                            {
                                FloatingText.Spawn(ChestOf(me), me.Position.normalized, Loc.T("Мимо", "Miss"), new Color(0.85f, 0.85f, 0.9f), 14);
                            }
                        }
                    }
                    o.PreviousPosition = o.Position;
                    o.Destination = o.Position;
                    continue;
                }

                if (d > MeleeRange)
                {
                    var sp = SpeciesRegistry.Get(o.SpeciesId);
                    float speed = Mathf.Max(0.3f, sp.WalkSpeed) * 3.2f * 1.6f * VillagerBrain.SpeedFactor(o, sp);
                    float step = Mathf.Min(d - MeleeRange * 0.8f, speed * dt);
                    Vector3 dir = SphericalMath.ProjectTangent(me.Position - o.Position, up, me.Position);
                    Vector3 nxt = SphericalMath.Rotate(up, dir, Mathf.Max(0f, step) / R);
                    if (!_planet.Data.IsWater(nxt))
                    {
                        o.Position = nxt;
                        o.Action = ActionType.Wander;
                        o.Phase = ActionPhase.Moving;
                        o.HasLookAt = false;
                    }
                    else
                    {
                        o.Action = ActionType.Idle;   // stays on the shore: it cannot follow you into the water
                        o.Phase = ActionPhase.Performing;
                        o.LookAt = me.Position;
                        o.HasLookAt = true;
                    }
                }
                else
                {
                    o.Action = ActionType.Fight;
                    o.Phase = ActionPhase.Performing;
                    o.LookAt = me.Position;
                    o.HasLookAt = true;
                    b.Cooldown -= dt;
                    if (b.PendingHit < 0f && b.Cooldown <= 0f)
                    {
                        b.Cooldown = 1.2f + Random.value * 0.8f;
                        b.Calm = 30f;
                        b.PendingHit = StartEnemySwing(o);   // Stage 12: the swing is visible before it lands
                    }
                }
                if (b.PendingHit >= 0f)
                {
                    b.PendingHit -= dt;
                    if (b.PendingHit < 0f)
                    {
                        if (d <= MeleeRange * 1.6f) EnemyHit(o);
                        else FloatingText.Spawn(ChestOf(me), me.Position.normalized, "Мимо", new Color(0.85f, 0.85f, 0.9f), 16);
                        if (!me.Alive) return;
                    }
                }
                o.PreviousPosition = o.Position;
                o.Destination = o.Position;
            }

            // followers walk after you
            _followTimer -= dt;
            if (_followTimer <= 0f && _followers.Count > 0)
            {
                _followTimer = 1.5f;
                float t = Time.unscaledTime;
                for (int i = _followers.Count - 1; i >= 0; i--)
                {
                    var f = _followers[i].Key;
                    if (f == null || !f.Alive || f.Brawling || t > _followers[i].Value) { _followers.RemoveAt(i); continue; }
                    if (SphericalMath.ArcDistance(f.Position, me.Position, R) < 2.5f) continue;
                    Vector3 spot = SphericalMath.MoveTowards(me.Position, f.Position, 1.6f / R);
                    if (!_planet.Data.IsWater(spot)) _settlements.OrderMove(f, spot);
                }
            }
        }

        void EnemyHit(VillagerData o)
        {
            var me = _target;
            Vector3 upMe = me.Position.normalized;
            Vector3 chest = ChestOf(me);
            if (_jumpHeight > 0.35f) { Flash(o.FirstName + " промахується: ви ухилилися!"); FloatingText.Spawn(chest, upMe, "Ухилення!", GoodColor, 18); return; }
            if (!_blocking && Random.value < 0.2f)
            {
                VillagerView.Play(me.Id, Gesture.Dodge, 0f, 0f, o.Id);
                FloatingText.Spawn(chest, upMe, "Промах", new Color(0.85f, 0.85f, 0.9f), 17);
                Flash(o.FirstName + " замахнувся(лась), але схибив(ла)");
                return;
            }
            var os = _settlements.GetSettlement(o.SettlementId);
            float dmg = (5f + Random.value * 7f) * (0.6f + o.Traits.Aggression * 0.6f) * Mathf.Sqrt(WeaponFactor(os)) * Mathf.Clamp(o.Health / 100f, 0.4f, 1f);
            if (_blocking)
            {
                dmg *= 0.2f;
                me.SetNeed(NeedType.Rest, me.Need(NeedType.Rest) - 3f);
                Flash("Блок! " + o.FirstName + " б'є у захист (-" + dmg.ToString("0") + ")");
                VillagerView.Play(me.Id, Gesture.BlockImpact, 0f, 0f, o.Id);
                GestureFx.Hit(chest + upMe * 0.2f, upMe, false);
                FloatingText.Spawn(chest, upMe, "Блок -" + dmg.ToString("0"), new Color(0.7f, 0.85f, 1f), 17);
            }
            else
            {
                bool heavy = dmg > 10f;
                VillagerView.Play(me.Id, heavy ? Gesture.HeavyHit : Gesture.HitReact, 0f, 0f, o.Id);
                GestureFx.Hit(chest, upMe, heavy);
                FloatingText.Spawn(chest, upMe, "-" + Mathf.RoundToInt(dmg), DamageColor, heavy ? 22 : 18);
            }
            me.Health -= dmg;
            if (me.Health <= 0f)
            {
                me.Health = 0f;
                o.Victories++;
                var rt = _settlements.GetRuntime(me.SettlementId);
                if (rt != null) _settlements.Brain.Kill(me, rt, "ран у бійці з " + o.FullName);
                return;
            }
            if (!_blocking) Flash(o.FirstName + " влучає! Ваше здоров'я " + Mathf.RoundToInt(me.Health));
        }

        // ---------------------------------------------------------------- Tab: social menu

        void HandleMenuKey()
        {
            if (InputService.Pressed(GameAction.SocialMenu)) _menuOpen = !_menuOpen;
        }

        void RunAct(AvatarAct act, VillagerData o)
        {
            if (act == AvatarAct.Bless && _blessCooldown > 0f) { Flash("Диво ще не відновилося: " + Mathf.CeilToInt(_blessCooldown) + " с"); return; }
            if (!_settlements.GodAvatarSocial(_target, o, act, out string msg, out bool provoked)) { if (msg != null) Flash(msg); return; }
            if (act == AvatarAct.Bless) _blessCooldown = 20f;
            ActGestures(act, o, provoked);   // Stage 12
            Perform(act == AvatarAct.Insult || act == AvatarAct.Rob ? ActionType.Fight : act == AvatarAct.Joke ? ActionType.Celebrate : ActionType.Socialize);
            _actionHold = 0.9f;
            if (provoked) StartBrawl(o, null);
            if (act == AvatarAct.Rob && o.Alive) CallDefenders(o);
            if (msg != null) Flash(msg);
        }

        void Challenge(VillagerData o)
        {
            var t = o.Traits;
            if (t != null && t.Bravery + t.Aggression * 0.5f > 0.6f && o.Health > 40f)
            {
                SocialUtil.Change(_target, o, -5f);
                StartBrawl(o, o.FirstName + " приймає виклик! Бій!");
            }
            else
            {
                o.Happiness = Mathf.Max(0f, o.Happiness - 5f);
                Flash(o.FirstName + " відмовляється битися й відходить");
            }
        }

        void SelfAct(int kind)
        {
            var v = _target;
            float R = _planet.Data.Radius;
            switch (kind)
            {
                case 0: // rest
                    Perform(ActionType.Rest);
                    _actionHold = 3f;
                    v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) + 15f);
                    Flash("Ви сідаєте перепочити");
                    break;
                case 1: // pray
                    Perform(ActionType.Pray);
                    _actionHold = 3f;
                    v.SetNeed(NeedType.Safety, v.Need(NeedType.Safety) + 20f);
                    v.Happiness = Mathf.Min(100f, v.Happiness + 3f);
                    _settlements.FaithSink?.Invoke(1f);
                    VillagerView.Play(v.Id, Gesture.PrayKneel, 3f);
                    Flash("Ви молитеся самому собі. Дивне відчуття, але люди навколо надихаються");
                    break;
                case 2: // dance
                {
                    Perform(ActionType.Celebrate);
                    _actionHold = 4f;
                    VillagerView.Play(v.Id, Gesture.Cheer, 2f);
                    int n = 0;
                    foreach (var o in _settlements.Villagers)
                    {
                        if (o == v || !o.Alive || SphericalMath.ArcDistance(o.Position, v.Position, R) > 8f) continue;
                        o.Happiness = Mathf.Min(100f, o.Happiness + 3f);
                        o.SetNeed(NeedType.Social, o.Need(NeedType.Social) + 5f);
                        SocialUtil.Change(v, o, 1f);
                        n++;
                    }
                    Flash(n > 0 ? "Ви танцюєте, і " + n + " людей радіють разом з вами" : "Ви танцюєте наодинці");
                    break;
                }
                case 3: // call people
                {
                    int n = 0;
                    foreach (var o in _settlements.Villagers)
                    {
                        if (o == v || !o.Alive || o.Brawling || o.Possessed || IsChildOf(o)) continue;
                        if (SphericalMath.ArcDistance(o.Position, v.Position, R) > 25f || SocialUtil.ValueOf(o, v.Id) < 0f) continue;
                        Vector3 spot = SphericalMath.MoveTowards(v.Position, o.Position, 2f / R);
                        if (!_planet.Data.IsWater(spot) && _settlements.OrderMove(o, spot)) n++;
                        if (n >= 6) break;
                    }
                    Perform(ActionType.Celebrate);
                    _actionHold = 1.5f;
                    VillagerView.Play(v.Id, Gesture.Wave, 1.4f);
                    Flash(n > 0 ? "Ви кличете людей: підходять " + n : "Ніхто не відгукнувся");
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- Stage 11: a soft divine light at night

        Light _aura;

        void UpdateAura()
        {
            var dn = GameRoot.Instance != null ? GameRoot.Instance.DayNight : null;
            float night = dn != null ? dn.Night01 : 0f;
            float k = night * DayNightCycle.NightBrightness;
            if (k < 0.02f || _view == null)
            {
                if (_aura != null) _aura.enabled = false;
                return;
            }
            if (_aura == null)
            {
                _aura = new GameObject("GodAura").AddComponent<Light>();
                _aura.type = LightType.Point;
                _aura.color = new Color(1f, 0.9f, 0.72f);
                _aura.shadows = LightShadows.None;
            }
            _aura.enabled = true;
            Vector3 up = (_view.transform.position - _planet.Center).normalized;
            _aura.transform.position = _view.transform.position + up * 2.2f;
            _aura.range = 18f;
            _aura.intensity = 1.6f * k;
        }

        void HideAura()
        {
            if (_aura != null) _aura.enabled = false;
        }

        // ---------------------------------------------------------------- HUD

        void DrawCombatHud(float vw, float vh)
        {
            var v = _target;
            var home = _settlements.GetSettlement(v.SettlementId);
            // Stage 81: move Weapon status cleanly into top-left under the Health bar & hide it when Hints are hidden!
            if (!_hidePossessionHints81)
            {
                string state = WeaponName(home) + (_blocking ? " · БЛОК" : "") + (_combo > 1 && Time.unscaledTime - _lastStrike < 1.2f ? " · ×" + _combo : "") +
                               (_inWater ? " · плавання" : "");
                float wy = v.Sick ? 122f : 106f;
                var stateRect = new Rect(14f, wy, 216f, 22f);
                GUI.Box(stateRect, GUIContent.none, UiStyles.Panel);
                GUI.Label(stateRect, Loc.Tr(state), _hintStyle);
                _hudRects.Add(stateRect);
            }

            if (_brawlers.Count == 0) { TopHudBottom = 52f; return; }
            float w = 280f, x = vw * 0.5f - w * 0.5f, y = 60f;
            var fightBox = new Rect(x, y, w, 30f + _brawlers.Count * 22f);
            GUI.Box(fightBox, GUIContent.none, UiStyles.Panel);
            _hudRects.Add(fightBox);
            TopHudBottom = fightBox.yMax + 4f;
            GUI.Label(new Rect(x + 10f, y + 4f, w - 20f, 22f), Loc.Tr("Бійка!"), UiStyles.Header);
            y += 28f;
            foreach (var b in _brawlers)
            {
                if (b.V == null) continue;
                GUI.Label(new Rect(x + 10f, y, 110f, 20f), Loc.Tr(b.V.FirstName), UiStyles.Small);
                UiStyles.Bar(new Rect(x + 122f, y + 5f, w - 132f, 9f), b.V.Health / 100f, new Color(0.9f, 0.3f, 0.25f));
                y += 22f;
            }
        }

        void DrawSocialMenu(float vw, float vh)
        {
            if (!_menuOpen) return;
            var v = _target;
            var o = _kind == TargetKind.Villager ? _other : null;
            float w = 300f, h = Mathf.Min(520f, vh - 160f);
            Rect r = new Rect(vw - w - 14f, Mathf.Max(60f, vh * 0.5f - h * 0.5f), w, h);
            _hudRects.Add(r);
            GUILayout.BeginArea(r, UiStyles.Panel);
            GUILayout.Label(Loc.Tr(o != null ? "Взаємодія: " + o.FirstName : "Ваші дії"), UiStyles.Header);
            if (o != null)
                GUILayout.Label(Loc.Tr(SocialUtil.Label(SocialUtil.ValueOf(v, o.Id)) + " (" + Mathf.RoundToInt(SocialUtil.ValueOf(v, o.Id)) + ")" +
                                (o.SettlementId != v.SettlementId ? " · з іншого поселення" : "")), UiStyles.Small);
            _menuScroll = GUILayout.BeginScrollView(_menuScroll);
            if (o != null)
            {
                foreach (var act in MenuActs)
                {
                    string label = _settlements.AvatarActLabel(v, o, act);
                    if (label == null) continue;
                    if (UiStyles.IconButton("socialize", Loc.Tr(label), UiStyles.Button, 26f)) { var a = act; _menuPending = () => RunAct(a, o); }
                }
                if (!IsChildOf(o))
                {
                    if (UiStyles.IconButton("follow", Loc.Tr("Покликати за собою"), UiStyles.Button, 26f)) _menuPending = () => Follow(o);
                    if (UiStyles.IconButton("fight", Loc.Tr("Викликати на бій"), UiStyles.Button, 26f)) _menuPending = () => Challenge(o);
                    if (UiStyles.IconButton("matchmake", Loc.Tr("Залицятися (V)"), UiStyles.Button, 26f)) _menuPending = () => Romance(o);
                }
                GUILayout.Space(6f);
            }
            else GUILayout.Label(Loc.Tr("Підійдіть до людини, щоб побачити дії з нею."), UiStyles.Small);
            if (_settlements.GodCarried(v, out _) != null &&
                UiStyles.IconButton("history", Loc.Tr("Покласти домовину"), UiStyles.Button, 26f))
                _menuPending = () => { _settlements.GodDropCorpse(_target); Flash("Ви поклали домовину на землю"); };   // Stage 14
            if (UiStyles.IconButton("rest", Loc.Tr("Відпочити"), UiStyles.Button, 26f)) _menuPending = () => SelfAct(0);
            if (UiStyles.IconButton("pray", Loc.Tr("Помолитися"), UiStyles.Button, 26f)) _menuPending = () => SelfAct(1);
            if (UiStyles.IconButton("celebrate", Loc.Tr("Танцювати"), UiStyles.Button, 26f)) _menuPending = () => SelfAct(2);
            if (UiStyles.IconButton("socialize", Loc.Tr("Покликати людей"), UiStyles.Button, 26f)) _menuPending = () => SelfAct(3);
            var mine = _settlements.GetSettlement(v.SettlementId);
            if (mine != null && _settlements.AtWarAny(mine) &&
                UiStyles.IconButton("fight", Loc.Tr("Повести загін на ворога"), UiStyles.Button, 26f))
                _menuPending = () => { _settlements.GodLeadWarband(_target, out string m); if (m != null) Flash(m); };
            GUILayout.EndScrollView();
            if (GUILayout.Button(Loc.Tr("Закрити") + " (" + InputService.KeyName(GameAction.SocialMenu) + ")", UiStyles.Button)) _menuOpen = false;
            GUILayout.EndArea();
        }

        void Follow(VillagerData o)
        {
            var v = _target;
            if (o == null || !o.Alive || v == null) return;
            if (SocialUtil.ValueOf(o, v.Id) >= 10f || o.Id == v.SpouseId)
            {
                _followers.Add(new KeyValuePair<VillagerData, float>(o, Time.unscaledTime + 90f));
                Flash(o.FirstName + " йде за вами");
            }
            else Flash(o.FirstName + " вам не довіряє й не піде");
        }

        void Romance(VillagerData o)
        {
            if (o == null || !o.Alive) return;
            _settlements.GodAvatarRomance(_target, o, out string msg);
            RomanceGestures(o, _settlements.LastAvatarRomance);   // Stage 12
            Perform(ActionType.Socialize);
            _actionHold = 0.8f;
            if (msg != null) Flash(msg);
        }
    }
}
