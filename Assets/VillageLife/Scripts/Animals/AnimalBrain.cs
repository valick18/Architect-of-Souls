using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Animals
{
    /// <summary>The animals living around one settlement (wild ones of its land plus its own tame herd).</summary>
    public sealed class AnimalArea
    {
        public int SettlementId;
        public SettlementRuntime Runtime;      // null for animals whose settlement is gone
        public readonly List<AnimalData> Animals = new List<AnimalData>();
        /// <summary>Predators threatening the village right now (read by SettlementRuntime.DangerAt).</summary>
        public readonly List<AnimalData> Threats = new List<AnimalData>();
        public readonly Dictionary<int, AnimalData> Leaders = new Dictionary<int, AnimalData>();
        public Vector3 Pen;
        public bool HasPen;
        /// <summary>Stage 14: every finished pen of the village; each kind of animal gets its own (big herds share out).</summary>
        public readonly List<Vector3> Pens = new List<Vector3>();
        public readonly List<Vector3> Barns = new List<Vector3>();
        public readonly Dictionary<int, int> PenOf = new Dictionary<int, int>();
        public readonly List<Vector3> Coops = new List<Vector3>();
        public bool HasCoop => Coops.Count > 0;
        public bool HasBarn => Barns.Count > 0;

        public int PenIndex(AnimalData a) => HasPen && PenOf.TryGetValue(a.Id, out var i) && i >= 0 && i < Pens.Count ? i : 0;
        public Vector3 PenFor(AnimalData a) => HasPen && Pens.Count > 0 ? Pens[PenIndex(a)] : (HasBarn ? Barns[Mathf.Abs(a.Id) % Barns.Count] : Pen);
        public Vector3 BarnFor(AnimalData a) => HasBarn ? Barns[Mathf.Abs(a.Id) % Barns.Count] : PenFor(a);
        public Vector3 CoopFor(AnimalData a) => Coops.Count > 0 ? Coops[Mathf.Abs(a.Id) % Coops.Count] : PenFor(a);
        /// <summary>Stage 12: the fenced pasture of the village (tame animals graze there by day).</summary>
        public Vector3 Pasture;
        public bool HasPasture;
        public float PastureRadius = 7.5f;
        public VillagerData Herder;
        public float UtcHour = 12f;
        public double Now;
        public float PendingMinutes;
        public float RespawnMinutes;

        public Vector3 Camp => Runtime != null ? Runtime.Camp : Pen;
        public float Radius => Runtime != null ? Runtime.Radius : 35f;

        public bool IsNight(Vector3 dir)
        {
            if (Runtime != null) return Runtime.IsNightAt(dir);
            float h = SphericalMath.LocalSolarHour(UtcHour, dir);
            return h < 6f || h >= 21f;
        }

        public AnimalData Find(int id)
        {
            if (id < 0) return null;
            for (int i = 0; i < Animals.Count; i++) if (Animals[i].Id == id) return Animals[i];
            return null;
        }

        public void RebuildLeaders()
        {
            Leaders.Clear();
            for (int i = 0; i < Animals.Count; i++)
            {
                var a = Animals[i];
                if (!a.Alive) continue;
                if (!Leaders.TryGetValue(a.HerdId, out var l) || a.Id < l.Id) Leaders[a.HerdId] = a;
            }
        }
    }

    /// <summary>
    /// Animal behaviour (pure C#, no scene access): wander and graze with herd cohesion, sleep at night,
    /// prey flee from predators and villagers, predators hunt prey and - at night, when starving or in a pack
    /// raid - attack villagers. Tame animals stay by the pen and follow a herder. Dogs drive predators away.
    /// </summary>
    public sealed class AnimalBrain
    {
        readonly PlanetData _planet;
        readonly System.Random _rng;

        /// <summary>A predator killed a villager (the manager calls SettlementManager.Brain.Kill).</summary>
        public event Action<AnimalData, VillagerData, SettlementRuntime> VillagerKilled;
        /// <summary>killer, victim.</summary>
        public event Action<AnimalData, AnimalData> AnimalKilled;

        public AnimalBrain(PlanetData planet, int seed)
        {
            _planet = planet;
            _rng = new System.Random(seed);
        }

        float R => _planet.Radius;
        float Dist(Vector3 a, Vector3 b) => SphericalMath.ArcDistance(a, b, R);
        float Rand(float a, float b) => Mathf.Lerp(a, b, (float)_rng.NextDouble());

        public void Tick(AnimalData a, AnimalArea area, float minutes)
        {
            if (!a.Alive) return;
            if (AnimalManager.Instance != null && AnimalManager.Instance.PossessedAnimalId48 == a.Id) return;   // Stage 68: player has full control
            var info = a.Info;
            // sub-step safe: keep PreviousPosition from the first sub-step when AnimalManager runs sub > 1
            if (minutes <= 1.05f || a.PreviousPosition.sqrMagnitude < 0.5f) a.PreviousPosition = a.Position;
            a.Speed = 0f;
            a.AgeDays += minutes / 1440f;
            a.StateMinutes += minutes;
            if (a.AttackCooldown > 0f) a.AttackCooldown -= minutes;
            if (a.LungeTimer > 0f) a.LungeTimer -= minutes;
            float hungerRate = info.Diet == AnimalDiet.Predator ? 100f / 2400f : 100f / 1500f;
            a.Hunger = Mathf.Max(0f, a.Hunger - hungerRate * minutes);
            if (a.Health < info.MaxHealth && a.State != AnimalState.Attack && a.State != AnimalState.Chase)
                a.Health = Mathf.Min(info.MaxHealth, a.Health + minutes * info.MaxHealth / 1440f);
            if (a.Tame) Produce(a, info, minutes);
            if (a.Raider && area.Now > a.RaidUntil) EndRaid(a, area);

            bool night = area.IsNight(a.Position);
            a.ThinkCounter++;
            bool done = a.StateMinutes >= a.StateDuration && a.State != AnimalState.Chase && a.State != AnimalState.Attack;
            if (a.ThinkCounter >= 4 || done)
            {
                a.ThinkCounter = 0;
                Think(a, info, area, night, done);
            }
            Act(a, info, area, minutes);
        }

        static void Produce(AnimalData a, AnimalKindInfo info, float minutes)
        {
            if (a.Hunger < 25f) return;
            float days = minutes / 1440f;
            if (info.Product != AnimalProduct.None) a.Produce = Mathf.Min(info.ProductPerDay * 3f, a.Produce + info.ProductPerDay * days);
            if (info.Product2 != AnimalProduct.None) a.Produce2 = Mathf.Min(info.Product2PerDay * 3f, a.Produce2 + info.Product2PerDay * days);
        }

        // ---------- decisions ----------

        void SetState(AnimalData a, AnimalState s, Vector3 dest, float duration)
        {
            a.State = s;
            a.Destination = dest;
            a.StateMinutes = 0f;
            a.StateDuration = duration;
        }

        void Think(AnimalData a, AnimalKindInfo info, AnimalArea area, bool night, bool done)
        {
            if (a.Raider) { ThinkRaid(a, info, area); return; }
            // ongoing fights and chases keep going (Act ends them)
            if ((a.State == AnimalState.Chase || a.State == AnimalState.Attack) && (a.TargetAnimalId >= 0 || a.TargetVillagerId >= 0)) return;
            if (a.State == AnimalState.Flee && !done) return;
            if (a.State == AnimalState.Eat && !done) return;

            // provoked: dangerous animals fight back against the villager who hurt them
            if (a.ProvokerId >= 0)
            {
                var p = area.Runtime?.GetVillager(a.ProvokerId);
                if (p == null || !p.Alive || Dist(p.Position, a.Position) > 30f) a.ProvokerId = -1;
                else if (info.Dangerous && a.Health > info.MaxHealth * 0.25f && a.Kind != AnimalKind.Dog && !Shooed(a, area))
                {
                    TryChaseVillager30(a, p, area);   // Stage 30
                    return;
                }
                else if (!a.Tame) { FleeFrom(a, p.Position, info, area); return; }
            }

            if (a.Kind == AnimalKind.Dog) { ThinkDog(a, info, area, night); return; }

            // prey (and the small fox) run from danger
            if (info.Diet != AnimalDiet.Predator || a.Kind == AnimalKind.Fox)
            {
                float predRange = a.State == AnimalState.Sleep ? 6.5f : (a.Tame ? 11f : 10f);
                var threat = NearestPredator(a, area, predRange);
                if (threat != null)
                {
                    if (a.Tame) SetState(a, AnimalState.Flee, area.HasPen || area.HasPasture ? PenSpot(a, area) : Ring(area.Camp, 2f, 5f), 30f);   // Stage 30: into the pen
                    else FleeFrom(a, threat.Position, info, area);
                    return;
                }
                if (!a.Tame && info.Shyness > 0f)
                {
                    var v = ScaryVillager(a, info, area, a.State == AnimalState.Sleep ? 0.38f : 1f);
                    if (v != null && !(a.Kind == AnimalKind.Fox && night && a.Hunger < 50f)) { FleeFrom(a, v.Position, info, area); return; }
                }
            }

            if (!a.Tame && info.Diet == AnimalDiet.Predator && ThinkHunt(a, info, area, night)) return;

            if (a.Tame) { ThinkTame(a, info, area, night); return; }

            // daily rhythm of wild animals
            bool sleepTime = info.Nocturnal ? !night && a.Hunger > 40f : night;
            if (sleepTime)
            {
                if (a.State != AnimalState.Sleep) { a.TargetsTried = 0; SetState(a, AnimalState.Sleep, a.Position, Rand(60f, 180f)); }   // Stage 30: a new day, a new hunt
                return;
            }
            if (a.State == AnimalState.Sleep && !done) { SetState(a, AnimalState.Idle, a.Position, 1f); }
            if (!done && a.State != AnimalState.Sleep && a.State != AnimalState.Idle) return;
            ChooseLeisure(a, info, area);
        }

        /// <summary>Wild animals fear humans and keep well outside every inhabited settlement.</summary>
        float WildKeep(AnimalArea area) => area.Runtime != null && area.Runtime.Population > 0 ? area.Radius * 2.0f + 12f : 0f;

        /// <summary>Stage 30: an animal the god drove away keeps much farther from that village for a few days.</summary>
        float WildKeep(AnimalArea area, AnimalData a) => Shooed(a, area) ? Mathf.Max(WildKeep(area), area.Radius * 4f + 20f) : WildKeep(area);

        /// <summary>Stage 30: true while the animal is banished from the village of this area.</summary>
        bool Shooed(AnimalData a, AnimalArea area) =>
            a.ShooedUntil > 0.0 && area != null && area.Runtime != null && area.Now < a.ShooedUntil && Dist(area.Camp, a.ShooedFrom) < 2f;

        /// <summary>
        /// Stage 30 (task part 5): «Прогнати» on the animal card. The chase, the raid and the grudge end; a wild animal runs
        /// off well beyond the village and stays away (no hunting of its people, no fighting back there) for three days.
        /// A tame animal just calms down.
        /// </summary>
        public void DriveAway(AnimalData a, AnimalArea area, double now)
        {
            if (a == null || !a.Alive) return;
            a.Raider = false;
            a.ProvokerId = -1;
            a.TargetAnimalId = -1;
            a.TargetVillagerId = -1;
            if (a.Tame) { SetState(a, AnimalState.Idle, a.Position, Rand(2f, 6f)); return; }
            Vector3 camp = area != null ? area.Camp : a.Position;
            float far = area != null ? area.Radius * 4.5f + 25f : 40f;
            Vector3 dest = a.Position;
            for (int i = 0; i < 8; i++)
            {
                Vector3 away = Dist(a.Position, camp) < 0.5f ? Ring(camp, far, far + 10f) : SphericalMath.MoveTowards(camp, a.Position, far / R);
                if (i > 0) away = SphericalMath.RandomNearby(away, (8f + i * 4f) / R, _rng);
                if (!_planet.IsWater(away)) { dest = away; break; }
            }
            a.Home = dest;
            a.ShooedFrom = camp;
            a.ShooedUntil = now + 3.0 * 24.0 * 60.0;
            SetState(a, AnimalState.Flee, dest, 120f);
        }

        /// <summary>Stage 40: every animal area of the world (set by AnimalManager).</summary>
        public System.Collections.Generic.List<AnimalArea> Areas40;

        /// <summary>
        /// Stage 40 (report «дикі тварини чомусь бігають по поселенню, хоча повинні боятися людей»): a wild animal kept
        /// only out of the village of its OWN area; with six villages close together the herds of one wandered and
        /// grazed between the houses of the next. This finds the inhabited village (of any area) whose keep-out ring
        /// the point lies in, nearest first.
        /// </summary>
        bool InVillage40(Vector3 p, AnimalData a, out Vector3 camp, out float keep)
        {
            camp = Vector3.zero;
            keep = 0f;
            if (Areas40 == null) return false;
            float best = float.MaxValue;
            for (int i = 0; i < Areas40.Count; i++)
            {
                var ar = Areas40[i];
                if (ar == null || ar.Runtime == null || ar.Runtime.Population <= 0 || ar.Runtime.Data == null || ar.Runtime.Data.Erased) continue;
                float k = WildKeep(ar, a);
                float d = Dist(p, ar.Camp);
                if (d < k && d < best) { best = d; camp = ar.Camp; keep = k; }
            }
            return keep > 0f;
        }

        /// <summary>Stage 82 (report 091428): finds a dry-land escape point away from 'awayFrom', fanning along the coast if straight back hits water.</summary>
        bool FindEscapeLand82(Vector3 pos, Vector3 awayFrom, float dist, out Vector3 dest)
        {
            Vector3 up = pos.normalized;
            Vector3 away = SphericalMath.ProjectTangent(pos - awayFrom, up, Vector3.right);
            if (away.sqrMagnitude < 1e-6f) SphericalMath.TangentBasis(up, out away, out _);
            away.Normalize();
            Vector3 side = Vector3.Cross(up, away).normalized;
            float[] angles = { 0f, 35f, -35f, 70f, -70f, 105f, -105f, 140f, -140f };
            float[] scales = { 1.0f, 0.55f };
            for (int si = 0; si < scales.Length; si++)
            {
                float d = dist * scales[si];
                for (int i = 0; i < angles.Length; i++)
                {
                    float rad = angles[i] * Mathf.Deg2Rad;
                    Vector3 dir = (away * Mathf.Cos(rad) + side * Mathf.Sin(rad)).normalized;
                    Vector3 cand = SphericalMath.Rotate(up, dir, d / R);
                    if (!_planet.IsWater(cand) && Dist(pos, cand) > 2.2f)
                    {
                        dest = cand;
                        return true;
                    }
                }
            }
            dest = pos;
            return false;
        }

        void ChooseLeisure(AnimalData a, AnimalKindInfo info, AnimalArea area)
        {
            // Stage 40+ & 82 (report 091428): wild animals flee out of any inhabited village, steering along the coast if straight away is water!
            if (!a.Tame && !a.Raider && InVillage40(a.Position, a, out var vcamp, out float vkeep))
            {
                float inside0 = Dist(a.Position, vcamp);
                float push0 = Mathf.Max(8f, vkeep - inside0 + Rand(6f, 14f));
                if (FindEscapeLand82(a.Position, vcamp, push0, out var out0))
                {
                    a.Home = Vector3.Slerp(a.Home, out0, 0.45f).normalized;
                    SetState(a, AnimalState.Flee, out0, 50f);
                    return;
                }
            }
            // Stage 17 & 82: a wild animal that strayed into the village leaves it instead of grazing between the houses
            float keep = a.Tame ? 0f : WildKeep(area, a);   // Stage 30
            if (keep > 0f && Dist(a.Position, area.Camp) < keep)
            {
                float inside = Dist(a.Position, area.Camp);
                float push = Mathf.Max(8f, keep - inside + Rand(3f, 10f));
                if (FindEscapeLand82(a.Position, area.Camp, push, out var outside))
                {
                    a.Home = Vector3.Slerp(a.Home, outside, 0.45f).normalized;
                    SetState(a, AnimalState.Wander, outside, 40f);
                    return;
                }
            }
            double roll = _rng.NextDouble();
            bool grazer = info.Diet != AnimalDiet.Predator;
            // Stage 49 + 81 + 82: wild animals actively roam across dry land instead of standing still in one shoreline pile
            if (roll < 0.88)
            {
                Vector3 dest = WildTarget(a, area);
                for (int tries = 0; tries < 6 && (_planet.IsWater(dest) || Dist(a.Position, dest) < 1.8f); tries++)
                    dest = WildTarget(a, area);
                if (_planet.IsWater(dest) || Dist(a.Position, dest) < 1.8f)
                    dest = Ring(a.Position, 6f, 18f);
                if (!_planet.IsWater(dest) && Dist(a.Position, dest) >= 1.8f)
                {
                    SetState(a, AnimalState.Wander, dest, 50f);
                    return;
                }
            }
            if (grazer && roll < 0.96)
            {
                SetState(a, AnimalState.Graze, a.Position, Rand(2.5f, 6f));
                return;
            }
            SetState(a, AnimalState.Idle, a.Position, Rand(1.5f, 3.5f));
        }

        Vector3 WildTarget(AnimalData a, AnimalArea area)
        {
            area.Leaders.TryGetValue(a.HerdId, out var leader);
            Vector3 t;
            if (leader != null && leader != a && leader.Alive && Dist(leader.Position, a.Position) < 60f)
            {
                // Stage 17: herd mates keep their own place around the leader (no pile of animals on one spot)
                SphericalMath.TangentBasis(leader.Position, out var t1, out var t2);
                float ang = (a.Id * 2.39996f) + Rand(-0.6f, 0.6f);
                t = SphericalMath.Rotate(leader.Position, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), Rand(2.5f, 7f) / R);
            }
            else
            {
                // Stage 49: wider roaming & free planetary migration across continents
                float hop = area.Runtime == null ? 34f : 24f;
                t = SphericalMath.RandomNearby(a.Home, hop / R, _rng);
                a.Home = Vector3.Slerp(a.Home, t, area.Runtime == null ? 0.55f : 0.30f).normalized;
                if (area.Runtime != null && Dist(a.Home, area.Camp) > Mathf.Max(area.Radius * 8.5f, WildKeep(area, a) + 45f))
                    a.Home = Vector3.Slerp(a.Home, area.Camp, 0.08f).normalized;
            }
            // Stage 17: wild animals live around the village, not in it: targets and homes stay outside its edge
            float keep = WildKeep(area, a);   // Stage 30: farther while banished
            if (keep > 0f)
            {
                float d = Dist(t, area.Camp);
                if (d < keep) t = SphericalMath.MoveTowards(t, area.Camp, -(keep - d + Rand(2f, 8f)) / R);
                float hd = Dist(a.Home, area.Camp);
                if (hd < keep + 6f) a.Home = SphericalMath.MoveTowards(a.Home, area.Camp, -(keep + 10f - hd) / R);
            }
            // Stage 40: and never into a neighbouring village either (target and home)
            if (!a.Tame)
            {
                if (InVillage40(t, a, out var vc, out float vk)) t = SphericalMath.MoveTowards(t, vc, -(vk - Dist(t, vc) + Rand(2f, 8f)) / R);
                if (InVillage40(a.Home, a, out var hc, out float hk)) a.Home = SphericalMath.MoveTowards(a.Home, hc, -(hk + 10f - Dist(a.Home, hc)) / R);
            }
            return _planet.IsWater(t) ? a.Position : t;
        }

        /// <summary>Stage 17: without a pen or pasture tame animals graze at the edge of the village, each kind in its own spot.</summary>
        Vector3 EdgeMeadow(AnimalData a, AnimalArea area)
        {
            Vector3 c = area.Camp;
            SphericalMath.TangentBasis(c, out var t1, out var t2);
            float ang = ((int)a.Kind * 1.7f) + 0.4f;
            Vector3 spot = SphericalMath.Rotate(c, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), (area.Radius * 1.25f + 4f) / R);
            if (_planet.IsWater(spot)) spot = c;
            return Ring(spot, 0.8f, 5.5f);
        }

        void ThinkTame(AnimalData a, AnimalKindInfo info, AnimalArea area, bool night)
        {
            // Poultry (chickens & ducks) stay neatly in/around their Coop if the settlement has one
            if (info.Bird && area.HasCoop)
            {
                Vector3 coop = area.CoopFor(a);
                float cDist = Dist(a.Position, coop);
                if (night)
                {
                    if (cDist > 2.2f) { SetState(a, AnimalState.Follow, Ring(coop, 0.3f, 1.6f), 40f); return; }
                    if (a.State != AnimalState.Sleep) SetState(a, AnimalState.Sleep, a.Position, Rand(60f, 160f));
                    return;
                }
                if (cDist > 2.6f && a.State != AnimalState.Wander) { SetState(a, AnimalState.Wander, Ring(coop, 0.4f, 1.9f), 25f); return; }
                if (a.State == AnimalState.Follow || a.State == AnimalState.Wander) return;
                double rB = _rng.NextDouble();
                if (rB < 0.5) SetState(a, AnimalState.Graze, a.Position, Rand(8f, 20f));
                else if (rB < 0.85) SetState(a, AnimalState.Wander, Ring(coop, 0.4f, 2.0f), 20f);
                else SetState(a, AnimalState.Idle, a.Position, Rand(4f, 12f));
                return;
            }
            // Stage 73 (reports 173025, 173242): Seasonal herding + strict enclosure containment!
            // Winter -> shelter inside/tightly at Barn (if built); Warm seasons -> graze outdoors strictly inside Pen (or Pasture).
            bool winter73 = VillageLife.Core.GameRoot.Instance != null && VillageLife.Core.GameRoot.Instance.Clock != null && VillageLife.Core.GameRoot.Instance.Clock.State.Season == VillageLife.Core.Season.Winter;
            bool inBarn73 = winter73 && area.HasBarn;
            bool inPen73 = !inBarn73 && area.HasPen;
            Vector3 homeSpot = inBarn73 ? area.BarnFor(a) : (inPen73 ? area.PenFor(a) : (area.HasPasture ? area.Pasture : (area.HasBarn ? area.BarnFor(a) : area.Camp)));
            float homeDist = Dist(a.Position, homeSpot);
            float homeR = inBarn73 ? 1.85f : (inPen73 ? 3.7f : (area.HasPasture ? Mathf.Max(2.5f, area.PastureRadius - 1.2f) : 3.5f));
            Vector3 insideTarget = Ring(homeSpot, 0.35f, Mathf.Max(0.8f, homeR - 0.55f));
            if (night)
            {
                if (homeDist > homeR) { SetState(a, AnimalState.Follow, insideTarget, 50f); return; }
                if (a.State != AnimalState.Sleep) SetState(a, AnimalState.Sleep, a.Position, Rand(60f, 160f));
                return;
            }
            if (homeDist > homeR + 0.25f)
            {
                SetState(a, AnimalState.Follow, insideTarget, 35f);
                return;
            }
            if (a.State == AnimalState.Follow || a.State == AnimalState.Wander) return;
            double roll = _rng.NextDouble();
            if (roll < 0.52) SetState(a, AnimalState.Graze, a.Position, Rand(8f, 25f));
            else if (roll < 0.86) SetState(a, AnimalState.Wander, insideTarget, 26f);
            else SetState(a, AnimalState.Idle, a.Position, Rand(4f, 12f));
        }

        Vector3 PenSpot(AnimalData a, AnimalArea area) =>
            area.HasPen && (area.IsNight(a.Position) || !area.HasPasture) ? Ring(area.PenFor(a), 0.5f, 3.0f) :
            area.HasPasture ? PastureSpot(a, area) : EdgeMeadow(a, area);

        /// <summary>Stage 14: a point in the animal's own sector of the pasture (one sector per pen / kind).</summary>
        Vector3 PastureSpot(AnimalData a, AnimalArea area)
        {
            int n = Mathf.Max(1, area.HasPen ? area.Pens.Count : 1);
            if (n <= 1) return Ring(area.Pasture, 0.5f, area.PastureRadius - 1.5f);
            int i = area.PenIndex(a);
            SphericalMath.TangentBasis(area.Pasture, out var t1, out var t2);
            for (int k = 0; k < 6; k++)
            {
                float ang = (i + 0.15f + 0.7f * (float)_rng.NextDouble()) * Mathf.PI * 2f / n;
                Vector3 d = SphericalMath.Rotate(area.Pasture, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), Rand(1.5f, area.PastureRadius - 1.5f) / R);
                if (!_planet.IsWater(d)) return d;
            }
            return area.Pasture;
        }

        void ThinkDog(AnimalData a, AnimalKindInfo info, AnimalArea area, bool night)
        {
            // Stage 67: domesticated dogs NEVER sit in pens! Each dog bonds with a specific villager owner,
            // roams beside them, sleeps near their house, and fiercely protects them from predators & attackers!
            VillagerData owner = null;
            if (area.Runtime != null)
            {
                if (a.OwnerVillagerId67 >= 0)
                {
                    owner = area.Runtime.GetVillager(a.OwnerVillagerId67);
                    if (owner == null || !owner.Alive) { a.OwnerVillagerId67 = -1; owner = null; }
                }
                if (owner == null && area.Runtime.Residents.Count > 0)
                {
                    // Pick an adult resident (prefer one who does not yet have a dog)
                    VillagerData fallback = null;
                    for (int i = 0; i < area.Runtime.Residents.Count; i++)
                    {
                        var r = area.Runtime.Residents[i];
                        if (r == null || !r.Alive || r.IsCaptive) continue;
                        if (fallback == null) fallback = r;
                        bool taken = false;
                        for (int k = 0; k < area.Animals.Count; k++)
                            if (area.Animals[k].Alive && area.Animals[k].Kind == AnimalKind.Dog && area.Animals[k].OwnerVillagerId67 == r.Id) { taken = true; break; }
                        if (!taken && r.AgeYears >= 14f) { owner = r; break; }
                    }
                    owner = owner ?? fallback;
                    if (owner != null) a.OwnerVillagerId67 = owner.Id;
                }
            }

            // 1. Highest priority: protect owner (and village) from any wild predator or threat!
            AnimalData enemy = null;
            float best = 28f;
            Vector3 guardCenter = owner != null ? owner.Position : area.Camp;
            for (int i = 0; i < area.Animals.Count; i++)
            {
                var o = area.Animals[i];
                if (!o.Alive || o.Tame || !AnimalInfo.IsPredator(o.Kind)) continue;
                float dOwner = owner != null ? Dist(o.Position, owner.Position) : float.MaxValue;
                bool attackingOwner = owner != null && o.TargetVillagerId == owner.Id;
                float d = attackingOwner ? 0f : Mathf.Min(dOwner, Mathf.Min(Dist(o.Position, a.Position), Dist(o.Position, area.Camp)));
                if (d < best) { best = d; enemy = o; }
            }
            if (enemy != null && a.Health > info.MaxHealth * 0.25f)
            {
                a.TargetAnimalId = enemy.Id;
                a.TargetVillagerId = -1;
                SetState(a, AnimalState.Chase, enemy.Position, 35f);
                return;
            }

            // 2. Defend owner if owner is in a fight with a hostile villager/invader
            if (owner != null && owner.Action == ActionType.Fight && area.Runtime != null && a.Health > info.MaxHealth * 0.3f)
            {
                if (Dist(a.Position, owner.Position) > 3.5f)
                {
                    SetState(a, AnimalState.Follow, Ring(owner.Position, 1.0f, 2.2f), 12f);
                    return;
                }
            }

            // 3. Free loyal companionship: follow owner smoothly by day, guard/sleep beside owner's house or campfire at night (NEVER trapped in pens!)
            if (owner != null)
            {
                float dOwner = Dist(a.Position, owner.Position);
                if (night && owner.Action == ActionType.Sleep)
                {
                    if (dOwner > 4.2f)
                    {
                        if (a.State != AnimalState.Follow || Dist(a.Destination, owner.Position) > 3.2f)
                            SetState(a, AnimalState.Follow, Ring(owner.Position, 1.4f, 3.0f), 30f);
                        return;
                    }
                    if (a.State != AnimalState.Sleep) SetState(a, AnimalState.Sleep, a.Position, Rand(45f, 120f));
                    return;
                }
                if (dOwner > 7.5f)
                {
                    // Stage 68 (report 225419): don't pick a random new Ring spot every 4 ticks while already following the owner — only refresh destination if owner moved away from it!
                    if (a.State != AnimalState.Follow || Dist(a.Destination, owner.Position) > 3.8f)
                        SetState(a, AnimalState.Follow, Ring(owner.Position, 1.5f, 3.2f), 25f);
                    return;
                }
                if (a.State == AnimalState.Follow || a.State == AnimalState.Wander) return;
                double roll = _rng.NextDouble();
                if (roll < 0.55) SetState(a, AnimalState.Wander, Ring(owner.Position, 1.4f, 4.8f), 22f);
                else SetState(a, AnimalState.Idle, a.Position, Rand(5f, 12f));
                return;
            }

            // Fallback when ownerless: patrol freely around the village center (never inside pens)
            if (night && a.State != AnimalState.Sleep && Dist(a.Position, area.Camp) < 8f)
            {
                SetState(a, AnimalState.Sleep, a.Position, Rand(45f, 110f));
                return;
            }
            if (Dist(a.Position, area.Camp) > 12f) { SetState(a, AnimalState.Follow, Ring(area.Camp, 2f, 7f), 25f); return; }
            if (a.State != AnimalState.Wander) SetState(a, AnimalState.Wander, Ring(area.Camp, 2f, 10f), 20f);
        }

        bool ThinkHunt(AnimalData a, AnimalKindInfo info, AnimalArea area, bool night)
        {
            bool hungry = a.Hunger < 45f || (info.Nocturnal && night && a.Hunger < 75f);
            // villagers: wolves and bears attack lonely adults far outside the village at night only when starving
            if (info.AttacksVillagers && area.Runtime != null && area.Runtime.Population >= 5 && !Shooed(a, area))   // Stage 30 + Stage 64
            {
                var v = NearestVillager(a, area, a.Kind == AnimalKind.Bear ? 5f : 10f);
                if (v != null)
                {
                    bool outside = Dist(v.Position, area.Camp) > area.Radius * 1.15f;
                    bool attack = a.Kind == AnimalKind.Bear ? _rng.NextDouble() < 0.08 || (night && a.Hunger < 25f)
                                                            : night && hungry && outside && a.Hunger < 25f;
                    if (attack) { TryChaseVillager30(a, v, area); return true; }
                }
            }
            if (!hungry) return false;
            AnimalData prey = null;
            float bestScore = float.MaxValue;
            float range = a.Kind == AnimalKind.Fox ? 22f : 32f;
            for (int i = 0; i < area.Animals.Count; i++)
            {
                var o = area.Animals[i];
                if (!o.Alive || o == a || !AnimalInfo.IsPrey(o.Kind)) continue;
                if (!CanPrey(a.Kind, o.Kind)) continue;
                if (o.Tame && !(night || a.Kind == AnimalKind.Fox)) continue;
                float d = Dist(o.Position, a.Position);
                if (d > range) continue;
                float score = d - (o.Tame ? 6f : 0f) - (o.Health < o.MaxHealth * 0.5f ? 5f : 0f);
                if (score < bestScore) { bestScore = score; prey = o; }
            }
            if (prey == null) return false;
            a.TargetAnimalId = prey.Id;
            a.TargetVillagerId = -1;
            SetState(a, AnimalState.Chase, prey.Position, 30f);
            return true;
        }

        static bool CanPrey(AnimalKind hunter, AnimalKind prey)
        {
            switch (hunter)
            {
                case AnimalKind.Fox: return prey == AnimalKind.Rabbit || prey == AnimalKind.Chicken || prey == AnimalKind.Duck;
                case AnimalKind.Wolf: return prey != AnimalKind.Horse && prey != AnimalKind.Boar;
                case AnimalKind.Bear: return prey == AnimalKind.Deer || prey == AnimalKind.Boar || prey == AnimalKind.Sheep || prey == AnimalKind.Goat || prey == AnimalKind.Cow || prey == AnimalKind.Rabbit;
                default: return false;
            }
        }

        void ThinkRaid(AnimalData a, AnimalKindInfo info, AnimalArea area)
        {
            if (a.Health < info.MaxHealth * 0.35f || PackBroken30(a, area)) { Retreat30(a, area); return; }   // Stage 30: wounded, or the pack broke
            if ((a.State == AnimalState.Chase || a.State == AnimalState.Attack) && a.TargetVillagerId >= 0)
            {
                var cur = area.Runtime?.GetVillager(a.TargetVillagerId);
                if (cur != null && cur.Alive) return;
            }
            VillagerData target = null;
            if (a.ProvokerId >= 0) target = area.Runtime?.GetVillager(a.ProvokerId);
            if (target == null || !target.Alive) target = NearestVillager(a, area, 22f);
            if (target != null) { TryChaseVillager30(a, target, area); return; }   // Stage 30: limited targets
            // charge into the village; take the herd if no people are around
            var herdPrey = NearestTameAnimal(a, area, 15f);
            if (herdPrey != null)
            {
                a.TargetAnimalId = herdPrey.Id;
                a.TargetVillagerId = -1;
                SetState(a, AnimalState.Chase, herdPrey.Position, 20f);
                return;
            }
            SetState(a, AnimalState.Raid, Ring(area.Camp, 1f, 6f), 20f);
        }

        void EndRaid(AnimalData a, AnimalArea area)
        {
            a.Raider = false;
            a.TargetVillagerId = -1;
            a.TargetAnimalId = -1;
            Vector3 away = area.Runtime != null ? SphericalMath.MoveTowards(area.Camp, a.Position, area.Radius * 3.5f / R) : a.Position;
            if (_planet.IsWater(away)) away = a.Position;
            a.Home = away;
            SetState(a, AnimalState.Flee, away, 90f);
        }

        /// <summary>Stage 30: raised when villagers fighting together drove an attacking animal off (AnimalManager posts it).</summary>
        public event Action<AnimalData, AnimalArea> DrivenOff;

        /// <summary>Stage 30: how many villagers one animal goes for in one attack.</summary>
        static int MaxTargets30(AnimalData a) => a.Kind == AnimalKind.Bear || a.Kind == AnimalKind.Wolf ? 2 : 1;

        /// <summary>Stage 30: chases v unless the animal already went for its limit of people: then it gives up and leaves.</summary>
        bool TryChaseVillager30(AnimalData a, VillagerData v, AnimalArea area)
        {
            if (v == null) return false;
            if (a.TargetVillagerId == v.Id && (a.State == AnimalState.Chase || a.State == AnimalState.Attack)) return true;
            if (a.TargetsTried >= MaxTargets30(a)) { Retreat30(a, area); return false; }
            a.TargetsTried++;
            StartChaseVillager(a, v);
            return true;
        }

        /// <summary>Stage 30: the attack is over: the animal runs well beyond the village and keeps away from it for a day.</summary>
        void Retreat30(AnimalData a, AnimalArea area)
        {
            a.TargetsTried = 0;
            a.ProvokerId = -1;
            if (area == null || area.Runtime == null) { a.Raider = false; ClearTarget(a); return; }
            EndRaid(a, area);
            a.ShooedFrom = area.Camp;
            a.ShooedUntil = Math.Max(a.ShooedUntil, area.Now + 24.0 * 60.0);
        }

        /// <summary>Stage 30: enough villagers fight the animal right where it is (a wounded one gives way sooner).</summary>
        bool GroupStands30(AnimalData a, AnimalKindInfo info, AnimalArea area)
        {
            int need = a.Kind == AnimalKind.Bear ? 4 : a.Kind == AnimalKind.Wolf ? 3 : 2;
            if (a.Health < info.MaxHealth * 0.6f) need--;
            need = Mathf.Max(1, need);
            var res = area.Runtime.Residents;
            int n = 0;
            for (int i = 0; i < res.Count; i++)
            {
                var v = res[i];
                if (v == null || !v.Alive || v.Action != ActionType.Fight) continue;
                if (Dist(v.Position, a.Position) > 8f) continue;
                if (++n >= need) return true;
            }
            return false;
        }

        /// <summary>Stage 30: a raiding pack goes home when half of it is gone or it has taken a third of its size in victims.</summary>
        bool PackBroken30(AnimalData a, AnimalArea area)
        {
            int alive = 0, victims = 0;
            for (int i = 0; i < area.Animals.Count; i++)
            {
                var o = area.Animals[i];
                if (o == null || o.HerdId != a.HerdId || o.Kind != a.Kind) continue;
                victims += o.Victims;
                if (o.Alive && o.Raider) alive++;
            }
            int size = Mathf.Max(a.PackSize, alive);
            return alive * 2 < size || victims >= Mathf.Max(1, (size + 2) / 3);
        }

        void StartChaseVillager(AnimalData a, VillagerData v)
        {
            a.TargetVillagerId = v.Id;
            a.TargetAnimalId = -1;
            SetState(a, AnimalState.Chase, v.Position, a.Raider ? 60f : 25f);
        }

        void FleeFrom(AnimalData a, Vector3 from, AnimalKindInfo info, AnimalArea area)
        {
            Vector3 dest = a.Position;
            float dist = Rand(16f, 26f);
            for (int i = 0; i < 5; i++)
            {
                Vector3 away = SphericalMath.MoveTowards(a.Position, from, -dist / R);
                if (i > 0) away = SphericalMath.RandomNearby(away, (6f + i * 3f) / R, _rng);
                if (!_planet.IsWater(away)) { dest = away; break; }
            }
            a.Home = Vector3.Slerp(a.Home, dest, 0.3f).normalized;
            SetState(a, AnimalState.Flee, dest, 25f);
        }

        AnimalData NearestPredator(AnimalData a, AnimalArea area, float range)
        {
            AnimalData best = null;
            float bestD = range;
            for (int i = 0; i < area.Animals.Count; i++)
            {
                var o = area.Animals[i];
                if (!o.Alive || o == a || o.Tame || !AnimalInfo.IsPredator(o.Kind)) continue;
                if (a.Kind == AnimalKind.Fox && o.Kind == AnimalKind.Fox) continue;
                if (o.Kind == AnimalKind.Fox && !CanPrey(AnimalKind.Fox, a.Kind)) continue;
                bool active = o.State == AnimalState.Chase || o.State == AnimalState.Attack || o.State == AnimalState.Raid || o.Raider;
                float d = Dist(o.Position, a.Position);
                if (!active) d *= 2f;    // a resting predator is noticed only close by
                if (d < bestD) { bestD = d; best = o; }
            }
            return best;
        }

        VillagerData ScaryVillager(AnimalData a, AnimalKindInfo info, AnimalArea area, float factor)
        {
            if (area.Runtime == null) return null;
            VillagerData best = null;
            float bestD = info.Shyness * factor;
            var list = area.Runtime.Residents;
            for (int i = 0; i < list.Count; i++)
            {
                var v = list[i];
                if (!v.Alive || v.Carried) continue;
                if (v.Id == a.TamerId) continue;   // a patient tamer does not scare it
                float d = Dist(v.Position, a.Position);
                // hunters sneak; taming villagers move slowly
                if (v.Action == ActionType.Hunt) d /= 0.5f;
                else if (v.Action == ActionType.Tame) d /= 0.6f;
                if (d < bestD) { bestD = d; best = v; }
            }
            return best;
        }

        VillagerData NearestVillager(AnimalData a, AnimalArea area, float range)
        {
            if (area.Runtime == null) return null;
            VillagerData best = null;
            float bestD = range;
            var list = area.Runtime.Residents;
            for (int i = 0; i < list.Count; i++)
            {
                var v = list[i];
                if (!v.Alive || v.Carried || v.InArms) continue;   // Stage 29: never target carried babies
                if (SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) == LifeStage.Child) continue;   // Stage 64: predators never slaughter infants/children!
                float d = Dist(v.Position, a.Position);
                if (v.Action == ActionType.Fight) d -= 4f;   // fighters draw the pack
                if (d < bestD) { bestD = d; best = v; }
            }
            return best;
        }

        AnimalData NearestTameAnimal(AnimalData a, AnimalArea area, float range)
        {
            AnimalData best = null;
            float bestD = range;
            for (int i = 0; i < area.Animals.Count; i++)
            {
                var o = area.Animals[i];
                if (!o.Alive || !o.Tame || o.Kind == AnimalKind.Dog) continue;
                float d = Dist(o.Position, a.Position);
                if (d < bestD) { bestD = d; best = o; }
            }
            return best;
        }

        /// <summary>Random land point between minDist and maxDist units from center.</summary>
        public Vector3 Ring(Vector3 center, float minDist, float maxDist)
        {
            SphericalMath.TangentBasis(center, out var t1, out var t2);
            for (int i = 0; i < 6; i++)
            {
                float ang = (float)_rng.NextDouble() * Mathf.PI * 2f;
                Vector3 d = SphericalMath.Rotate(center, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), Rand(minDist, maxDist) / R);
                if (!_planet.IsWater(d)) return d;
            }
            return center;
        }
        // ---------- execution ----------

        static float Reach(AnimalKindInfo info) => 0.7f + info.Size * 0.45f;

        void Act(AnimalData a, AnimalKindInfo info, AnimalArea area, float minutes)
        {
            switch (a.State)
            {
                case AnimalState.Graze:
                    if (info.Diet != AnimalDiet.Predator) a.Hunger = Mathf.Min(100f, a.Hunger + minutes * 0.35f);
                    break;
                case AnimalState.Eat:
                    a.Hunger = Mathf.Min(100f, a.Hunger + minutes * 1.5f);
                    break;
                case AnimalState.Wander:
                case AnimalState.Follow:
                case AnimalState.Raid:
                {
                    float speed = a.State == AnimalState.Raid ? info.RunSpeed : info.WalkSpeed * (a.State == AnimalState.Follow ? 1.15f : 1f);
                    if (MoveTo(a, a.Destination, speed, minutes, 0f)) Arrived(a, info);
                    break;
                }
                case AnimalState.Flee:
                {
                    float f = a.Tame ? 0.8f : 0.72f;
                    if (a.Health < info.MaxHealth * 0.5f) f *= 0.75f;
                    if (MoveTo(a, a.Destination, info.RunSpeed * f, minutes, 0f)) Arrived(a, info);
                    break;
                }
                case AnimalState.Chase:
                case AnimalState.Attack:
                    ActFight(a, info, area, minutes);
                    break;
            }
        }

        void Arrived(AnimalData a, AnimalKindInfo info)
        {
            bool graze = info.Diet != AnimalDiet.Predator && _rng.NextDouble() < 0.5;
            a.State = graze ? AnimalState.Graze : AnimalState.Idle;
            a.StateMinutes = 0f;
            a.StateDuration = graze ? Rand(6f, 18f) : Rand(2f, 8f);
            a.Destination = a.Position;
        }

        void ClearTarget(AnimalData a)
        {
            a.TargetAnimalId = -1;
            a.TargetVillagerId = -1;
            a.State = AnimalState.Idle;
            a.StateMinutes = 0f;
            a.StateDuration = Rand(2f, 6f);
            a.Destination = a.Position;
        }

        void ActFight(AnimalData a, AnimalKindInfo info, AnimalArea area, float minutes)
        {
            VillagerData v = a.TargetVillagerId >= 0 ? area.Runtime?.GetVillager(a.TargetVillagerId) : null;
            AnimalData t = v == null && a.TargetAnimalId >= 0 ? area.Find(a.TargetAnimalId) : null;
            bool valid = v != null ? v.Alive && !v.Carried : t != null && t.Alive;
            if (!valid) { ClearTarget(a); return; }
            Vector3 tp = v != null ? v.Position : t.Position;
            float d = Dist(a.Position, tp);
            if (d > 50f || (a.State == AnimalState.Chase && a.StateMinutes > a.StateDuration)) { ClearTarget(a); return; }   // Stage 30: raiders give up a long chase too
            if (v != null && area.Runtime != null)
            {
                // Stage 30 (task part 3): no chase far beyond the village, and a group of defenders drives the animal off
                bool crowd = GroupStands30(a, info, area);
                if (crowd || Dist(a.Position, area.Camp) > area.Radius * 3f + 30f)
                {
                    Retreat30(a, area);
                    if (crowd) DrivenOff?.Invoke(a, area);
                    return;
                }
            }
            float reach = Reach(info) + (t != null ? t.Info.Size * 0.3f : 0.3f);
            if (a.State == AnimalState.Chase)
            {
                // stalk slowly, then sprint
                float speed = d > 12f && !a.Raider ? info.WalkSpeed * 1.4f : info.RunSpeed;
                a.Destination = tp;
                if (MoveTo(a, tp, speed, minutes, reach * 0.8f) || Dist(a.Position, tp) <= reach)
                {
                    a.State = AnimalState.Attack;
                    a.StateMinutes = 0f;
                    a.StateDuration = 30f;
                }
                return;
            }
            // Attack
            if (d > reach * 1.8f) { a.State = AnimalState.Chase; a.StateMinutes = 0f; a.StateDuration = a.Raider ? 60f : 20f; return; }
            if (d > reach) MoveTo(a, tp, info.RunSpeed, minutes, reach * 0.8f);
            a.Destination = tp;
            if (a.AttackCooldown > 0f) return;
            a.AttackCooldown = 1.2f;
            a.LungeTimer = 0.6f;
            float dmg = info.Damage * Rand(0.7f, 1.3f);
            if (v != null) BiteVillager(a, v, area, dmg);
            else BiteAnimal(a, t, area, dmg);
        }

        void BiteVillager(AnimalData a, VillagerData v, AnimalArea area, float dmg)
        {
            dmg *= v.Action == ActionType.Fight ? 0.50f : 0.65f;   // Stage 64: fairer survival balance when player isn't watching
            v.Health -= dmg;
            v.SetNeed(NeedType.Safety, v.Need(NeedType.Safety) - 25f);
            if (v.Health > 0f)
            {
                // Small struggling villages don't get wiped out: predator backs off after wounding a villager
                if (area != null && area.Runtime != null && area.Runtime.Population <= 4) Retreat30(a, area);
                return;
            }
            v.Health = 0f;
            VillagerKilled?.Invoke(a, v, area.Runtime);
            a.TargetVillagerId = -1;
            a.Victims++;
            a.Hunger = Mathf.Min(100f, a.Hunger + 40f);
            Retreat30(a, area);
        }

        void BiteAnimal(AnimalData a, AnimalData t, AnimalArea area, float dmg)
        {
            t.Health -= dmg;
            if (t.Health > 0f)
            {
                if (AnimalInfo.IsPredator(t.Kind) || t.Info.Dangerous)
                {
                    if (t.Kind != AnimalKind.Fox && (t.State != AnimalState.Attack || t.TargetAnimalId < 0))
                    {
                        t.TargetAnimalId = a.Id;
                        t.TargetVillagerId = -1;
                        t.State = AnimalState.Chase;
                        t.StateMinutes = 0f;
                        t.StateDuration = 20f;
                    }
                    else if (t.Kind == AnimalKind.Fox) FleeFrom(t, a.Position, t.Info, area);
                }
                else FleeFrom(t, a.Position, t.Info, area);
                return;
            }
            Die(t, area.Now, a.Info.Name);
            AnimalKilled?.Invoke(a, t);
            a.TargetAnimalId = -1;
            if (a.Kind == AnimalKind.Dog) { ClearTarget(a); return; }
            a.Hunger = 100f;
            if (a.Raider) { a.State = AnimalState.Raid; a.StateMinutes = 0f; a.StateDuration = 3f; a.ThinkCounter = 4; return; }
            SetState(a, AnimalState.Eat, a.Position, Rand(30f, 60f));
        }

        public static void Die(AnimalData a, double now, string cause)
        {
            if (!a.Alive) return;
            a.Alive = false;
            a.Health = 0f;
            a.State = AnimalState.Dead;
            a.DiedAt = now;
            a.DeathCause = cause;
            a.TargetAnimalId = -1;
            a.TargetVillagerId = -1;
            a.Speed = 0f;
        }

        /// <summary>A villager hurts an animal (hunting, fighting). Dangerous animals fight back, prey flees.
        /// Returns true when the animal died.</summary>
        public bool Damage(AnimalData a, float amount, VillagerData by, AnimalArea area)
        {
            if (a == null || !a.Alive) return false;
            a.Health -= amount;
            if (a.Health <= 0f)
            {
                Die(a, area != null ? area.Now : 0.0, by != null ? by.FirstName : "людина");
                return true;
            }
            if (by == null || area == null) return false;
            a.ProvokerId = by.Id;
            var info = a.Info;
            // Stage 30 (task part 3): a badly wounded beast runs away; a fighting one keeps its victim instead of turning on
            // every villager that hits it (it used to jump from one to the next through the whole crowd)
            bool busy = a.TargetVillagerId >= 0 && a.TargetVillagerId != by.Id && (a.State == AnimalState.Chase || a.State == AnimalState.Attack);
            if (!a.Tame && info.Dangerous && a.Health < info.MaxHealth * 0.35f) Retreat30(a, area);
            else if (busy && info.Dangerous) { }
            else if (info.Dangerous && !a.Tame && a.Health > info.MaxHealth * 0.25f && !Shooed(a, area)) TryChaseVillager30(a, by, area);
            else if (!a.Tame) FleeFrom(a, by.Position, info, area);
            return false;
        }

        bool MoveTo(AnimalData a, Vector3 dest, float speed, float minutes, float stopAt)
        {
            if (minutes <= 0f) return false;
            float dist = Dist(a.Position, dest);
            float step = speed * minutes;
            if (dist - stopAt <= step)
            {
                float go = Mathf.Max(0f, dist - stopAt);
                if (go > 0f)
                {
                    Vector3 p = SphericalMath.MoveTowards(a.Position, dest, go / R);
                    if (!_planet.IsWater(p)) a.Position = p;
                }
                a.Speed = go / minutes;
                return true;
            }
            Vector3 next = SphericalMath.MoveTowards(a.Position, dest, step / R);
            if (_planet.IsWater(next))
            {
                // Stage 64: steer smoothly around lake/ocean shorelines instead of freezing against the bank!
                Vector3 tan = SphericalMath.ProjectTangent(dest - a.Position, a.Position, Vector3.up);
                if (tan.sqrMagnitude > 1e-8f)
                {
                    tan.Normalize();
                    Vector3 side = Vector3.Cross(a.Position.normalized, tan).normalized;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 altDir = (tan * 0.55f + side * (s * 0.84f)).normalized;
                        Vector3 alt = SphericalMath.Rotate(a.Position, altDir, step / R);
                        if (!_planet.IsWater(alt)) { a.Position = alt; a.Speed = speed * 0.8f; return false; }
                    }
                }
                a.Destination = a.Position;
                return true;
            }
            a.Position = next;
            a.Speed = speed;
            return false;
        }

        /// <summary>Cheap tick for far-away areas: hunger, healing and tame products only, no movement.</summary>
        public void TickAggregated(AnimalData a, float minutes)
        {
            if (!a.Alive) return;
            // sub-step safe: keep PreviousPosition from the first sub-step when AnimalManager runs sub > 1
            if (minutes <= 1.05f || a.PreviousPosition.sqrMagnitude < 0.5f) a.PreviousPosition = a.Position;
            a.Speed = 0f;
            a.AgeDays += minutes / 1440f;
            a.Hunger = Mathf.Clamp(a.Hunger + minutes * 0.02f, 0f, 100f);
            a.Health = Mathf.Min(a.Info.MaxHealth, a.Health + minutes * a.Info.MaxHealth / 1440f);
            if (a.Tame) Produce(a, a.Info, minutes);
            if (a.Raider) { a.Raider = false; a.State = AnimalState.Idle; }
        }
    }
}
