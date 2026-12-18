using UnityEngine;
using VillageLife.Animals;
using VillageLife.Buildings;
using VillageLife.Economy;
using VillageLife.Jobs;
using VillageLife.Technologies;
using VillageLife.World;

namespace VillageLife.Villagers.AI
{
    public struct ActionChoice
    {
        public ActionType Type;
        public Vector3 Target;
        public int NodeId;
        public int PartnerId;
        public int BuildingId;
        /// <summary>Animal target of Hunt, Tame and Fight (-1 = none).</summary>
        public int AnimalId;
        public float Score;

        public static ActionChoice None(ActionType t, Vector3 at) =>
            new ActionChoice { Type = t, Target = at, NodeId = -1, PartnerId = -1, BuildingId = -1, AnimalId = -1, Score = 0f };
    }

    /// <summary>
    /// Utility AI: scores every possible action from needs (quadratic urgency, +1 when critical), personality,
    /// time of day, weather, settlement needs (food stock, wood for building sites), priorities, professions,
    /// skills and player tasks, and picks the best one. Villagers WITHOUT a profession still choose useful work
    /// by what the settlement lacks, so the village organises itself without the player.
    /// Targets are spread out (personal sleeping spots, approach points beside trees, ring around buildings),
    /// so villagers never pile up on a single point.
    /// </summary>
    public sealed class UtilityScorer
    {
        readonly PlanetData _planet;
        readonly System.Random _rng;
        static readonly ResourceType[] HarvestTypes = { ResourceType.Berries, ResourceType.Fish, ResourceType.Wood, ResourceType.Stone };

        public UtilityScorer(PlanetData planet, System.Random rng)
        {
            _planet = planet;
            _rng = rng;
        }

        public static float Urgency(float need)
        {
            float u = (100f - need) / 100f;
            u *= u;
            if (need < NeedInfo.Critical) u += 1f;
            return u;
        }

        public static float WorkBase(VillagerData v) => 0.35f + 0.35f * v.Traits.Diligence;

        /// <summary>Point at 'distance' units from center in a direction derived from seed (spreads people out).</summary>
        public Vector3 AroundPoint(Vector3 center, float distance, int seed)
        {
            SphericalMath.TangentBasis(center, out var t1, out var t2);
            for (int i = 0; i < 6; i++)
            {
                float a = (seed * 2.399963f) + i * 1.1f;
                Vector3 d = SphericalMath.Rotate(center, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), distance / _planet.Radius);
                if (!_planet.IsWater(d)) return d;
            }
            return center;
        }

        public Vector3 RandomAround(Vector3 center, float minDist, float maxDist)
        {
            float dist = Mathf.Lerp(minDist, maxDist, (float)_rng.NextDouble());
            return AroundPoint(center, dist, _rng.Next(100000));
        }

        /// <summary>Stand beside a target (tree, bush) instead of inside it.</summary>
        public Vector3 Approach(Vector3 target, Vector3 from, float gap)
        {
            float d = SphericalMath.ArcDistance(target, from, _planet.Radius);
            if (d <= gap) return from;
            Vector3 p = SphericalMath.MoveTowards(target, from, gap / _planet.Radius);
            return _planet.IsWater(p) ? target : p;
        }

        /// <summary>Stage 33: a place among the rows of a field round its centre (0.9-2.5 units from it).</summary>
        public Vector3 FieldSpot33(Vector3 center, int seed)
        {
            Vector3 up = center.normalized;
            SphericalMath.TangentBasis(up, out var t1, out var t2);
            int s = Mathf.Abs(seed);
            float a = s * 2.39996f;
            float r = 0.9f + (s * 37 % 17) / 17f * 1.6f;
            Vector3 p = (up + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * (r / _planet.Radius)).normalized;
            return _planet.IsWater(p) ? up : p;
        }

        /// <summary>Stage 33 (report «житель застряг у школі»): the yard of the school lay on a ring round its door, so half of
        /// the places were inside the walls and the children walked into them for hours. Now the places are rows in front
        /// of the door, away from the building; the teacher stands at the door facing them.</summary>
        public Vector3 YardSpot33(BuildingData b, int seed, bool teacher)
        {
            Vector3 center = b.Position.normalized;
            Vector3 up = b.DoorPosition.sqrMagnitude > 0.5f ? b.DoorPosition.normalized : center;
            SphericalMath.TangentBasis(up, out var t1, out _);
            Vector3 outward = Vector3.ProjectOnPlane(up - center, up);
            if (outward.sqrMagnitude < 1e-12f) outward = t1;
            outward.Normalize();
            Vector3 side = Vector3.Cross(up, outward).normalized;
            int s = Mathf.Abs(seed);
            float d = teacher ? 1.5f : 2.1f + (s % 3) * 0.45f;   // Stage 68: safely outside the school walls & footprint so children never get blocked 0.4m from the door
            float l = teacher ? 0.5f : ((s % 5) - 2) * 0.4f;
            Vector3 p = (up + (outward * d + side * l) * (1f / _planet.Radius)).normalized;
            return _planet.IsWater(p) ? up : p;
        }

        public Vector3 BuildSpot(BuildingData b, int seed) => AroundPoint(b.Position, BuildingCatalog.Footprint(b.Type) + 0.9f, seed);

        public ActionChoice Best(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var best = ActionChoice.None(ActionType.Idle, v.Position);
            best.Score = 0.06f;
            Consider(ref best, Eat(v, c));
            Consider(ref best, Drink(v, c));
            Consider(ref best, Sleep(v, c));
            Consider(ref best, Rest(v, c));
            Consider(ref best, Social(v, c));
            Consider(ref best, Flee(v, c));
            Consider(ref best, Work(v, c, sp));
            Consider(ref best, Build(v, c, sp));
            Consider(ref best, Play(v, c, sp));
            Consider(ref best, Study(v, c, sp));
            Consider(ref best, School6B(v, c, sp));   // Fix pack 6B: children go to school by day
            Consider(ref best, Explore(v, c, sp));
            Consider(ref best, HealOther(v, c, sp));
            Consider(ref best, Celebrate(v, c));
            Consider(ref best, Hunt(v, c, sp));
            Consider(ref best, Tame(v, c, sp));
            Consider(ref best, Herd(v, c, sp));
            Consider(ref best, Fight(v, c, sp));
            Consider(ref best, Pray(v, c, sp));
            Consider(ref best, Wander(v, c));
            return best;
        }

        static void Consider(ref ActionChoice best, ActionChoice candidate)
        {
            if (candidate.Score > best.Score) best = candidate;
        }

        /// <summary>Score of what the villager is doing now (hysteresis, so actions are not abandoned at once).</summary>
        public float CurrentScore(VillagerData v, IVillageContext c)
        {
            switch (v.Action)
            {
                case ActionType.Eat:
                case ActionType.Drink: return 3f;
                case ActionType.Flee: return 2.5f;
                case ActionType.MoveOrder: return 1.6f;
                case ActionType.Sleep:
                    // Stage 71 (report 134836): wake up promptly once morning comes and sleep is restored!
                    if (!WorkShifts.IsRestTime(v, c) && v.Need(NeedType.Sleep) > 65f) return 0.05f;
                    return Urgency(v.Need(NeedType.Sleep)) + (WorkShifts.IsRestTime(v, c) ? 0.85f : 0.05f);   // fix pack: shifts
                case ActionType.Rest:
                    if (!WorkShifts.IsRestTime(v, c) && v.Need(NeedType.Rest) > 75f) return 0.08f;
                    return Urgency(v.Need(NeedType.Rest)) * 0.75f + 0.12f;
                case ActionType.Socialize: return 0.7f;
                case ActionType.Work:
                    if (v.Delivering) return 2f;
                    return WorkBase(v) * (v.Task.Active ? PriorityInfo.Multiplier(v.Task.Priority) * 1.3f : 1f);
                case ActionType.Build:
                    if (v.BuildStep == 1) return 2f;
                    return WorkBase(v) * (v.Task.Active ? PriorityInfo.Multiplier(v.Task.Priority) * 1.3f : 1f);
                case ActionType.Play: return 0.3f;
                case ActionType.Study: return 0.55f;
                case ActionType.Explore: return 0.6f;
                case ActionType.Heal: return 1.2f;
                case ActionType.Celebrate: return c.IsFestival ? 1.4f : 0f;
                case ActionType.Wander: return 0.15f;
                case ActionType.Hunt:
                    if (VillageLife.God.CommandmentsSystem90.Instance != null && VillageLife.God.CommandmentsSystem90.Instance.IsHuntingForbidden(v)) return 0f;
                    return v.Delivering ? 2f : WorkBase(v) * 1.15f;
                case ActionType.Tame: return WorkBase(v) * 1.1f;
                case ActionType.Herd: return WorkBase(v) * 1.05f;
                case ActionType.Fight: return 2.3f;
                case ActionType.Pray:
                    if (VillageLife.God.CommandmentsSystem90.Instance != null && VillageLife.God.CommandmentsSystem90.Instance.IsDevotionActive(v)) return 0.72f;
                    return c.UnderAttack || c.HasOpenPrayer ? 0.45f : 0f;
                case ActionType.PlayMusic: return 0.78f;   // Stage 90: keep playing music instead of being cancelled by Idle/Wander
                default: return 0f;
            }
        }

        // ---------- direct orders of the god (VillagerBrain.Command) ----------

        static string Suffix(VillagerData v, string male, string female) => v.Gender == Gender.Female ? female : male;

        /// <summary>
        /// Builds the action for a direct order regardless of how much the villager wants it (needs above the usual
        /// thresholds are fine). targetId: node id (Eat, Work), villager id (Socialize, Heal) or building id (Build);
        /// -1 picks the best target itself. Returns false with a Ukrainian reason when the order is impossible.
        /// </summary>
        public bool TryCommand(VillagerData v, IVillageContext c, SpeciesDefinition sp, ActionType type, int targetId, out ActionChoice ch, out string reason)
        {
            reason = null;
            ch = ActionChoice.None(type, v.Position);
            ch.Score = 1f;
            var stage = sp.StageOf(v.AgeYears);
            string who = v.FirstName;
            switch (type)
            {
                case ActionType.Idle:
                case ActionType.Rest:
                    ch.Target = v.Position;
                    return true;
                case ActionType.Wander:
                    var w = Wander(v, c);
                    if (w.Score <= 0f) { reason = who + ": тут нікуди піти"; return false; }
                    ch.Target = w.Target;
                    return true;
                case ActionType.Sleep:
                case ActionType.Flee:
                    ch.Target = c.SleepSpot(v);
                    return true;
                case ActionType.Eat:
                {
                    var food = targetId >= 0 ? c.GetNode(targetId) : null;
                    if (food == null && c.Stock.Food >= 1f)
                    {
                        ch.Target = c.EatSpot30(v);   // Stage 30: in front of the store door, never inside the store
                        return true;
                    }
                    if (food == null)
                        food = c.FindNode(ResourceType.Berries, v.Position, c.Radius * 3f, v, false)
                               ?? c.FindNode(ResourceType.Fish, v.Position, c.Radius * 4f, v, false);
                    if (food == null || !food.Available || !ResourceInfo.IsFood(food.Type)) { reason = "У запасах і поблизу немає їжі"; return false; }
                    ch.NodeId = food.Id;
                    ch.Target = Approach(food.Position, v.Position, 1.1f);
                    return true;
                }
                case ActionType.Drink:
                {
                    var water = c.FindNode(ResourceType.Water, v.Position, c.Radius * 4.5f, v, false);
                    if (water == null) { reason = "Поблизу немає води"; return false; }
                    ch.NodeId = water.Id;
                    ch.Target = AroundPoint(water.Position, 0.6f + (v.Id % 3) * 0.5f, v.Id);
                    return true;
                }
                case ActionType.Socialize:
                {
                    var p = targetId >= 0 ? c.GetVillager(targetId) : c.FindSocialPartner(v, c.Radius * 3f);
                    if (p == null || p == v || !p.Alive || p.Carried) { reason = who + ": поруч немає з ким поговорити"; return false; }
                    ch.PartnerId = p.Id;
                    ch.Target = p.Position;
                    return true;
                }
                case ActionType.Work:
                {
                    if (IsRoyalty47(v)) { reason = who + " належить до королівської родини: вони правлять і віддають накази, а не працюють"; return false; }
                    if (stage == LifeStage.Child) { reason = who + " ще дитина і не може працювати"; return false; }
                    ResourceNode node = targetId >= 0 ? c.GetNode(targetId) : null;
                    if (node == null)
                    {
                        var best = Work(v, c, sp);
                        node = best.NodeId >= 0 ? c.GetNode(best.NodeId) : null;
                    }
                    if (node == null || node.Type == ResourceType.Water || !node.Available) { reason = "Поблизу немає доступної роботи"; return false; }
                    ch.NodeId = node.Id;
                    ch.Target = Approach(node.Position, v.Position, 1.1f);
                    return true;
                }
                case ActionType.Build:
                {
                    if (IsRoyalty47(v)) { reason = who + " належить до королівської родини: вони правлять і віддають накази, а не будують власноруч"; return false; }
                    if (stage == LifeStage.Child) { reason = who + " ще дитина і не може будувати"; return false; }
                    var site = targetId >= 0 ? c.GetBuilding(targetId) : c.FindBuildSite(v);
                    if (site == null || !site.UnderConstruction) { reason = "У поселенні немає будов, які треба будувати"; return false; }
                    bool needWood = site.WoodNeeded > 0.01f;
                    if (needWood && c.Stock.Wood < 1f) { reason = "На складі немає деревини для будівництва"; return false; }
                    ch.BuildingId = site.Id;
                    ch.Target = needWood ? AroundPoint(c.StockPoint(v.Position), 1.6f, v.Id) : BuildSpot(site, v.Id);
                    return true;
                }
                case ActionType.Study:
                    if (stage == LifeStage.Child) { reason = who + " ще мал" + Suffix(v, "ий", "а") + " для навчання: діти граються"; return false; }
                    ch.Target = AroundPoint(c.Camp, 2.6f + (v.Id % 3) * 0.5f, v.Id + 31);
                    return true;
                case ActionType.Explore:
                    if (stage < LifeStage.Teen) { reason = who + " ще мал" + Suffix(v, "ий", "а") + ", щоб ходити далеко"; return false; }
                    if (v.Sick) { reason = who + " хворіє і не може йти далеко"; return false; }
                    ch.Target = c.ExploreTarget(v);
                    return true;
                case ActionType.Heal:
                {
                    if (stage < LifeStage.Adult) { reason = "Лікувати можуть лише дорослі"; return false; }
                    if (v.Sick) { reason = who + " сам" + Suffix(v, "", "а") + " хворіє"; return false; }
                    var sick = targetId >= 0 ? c.GetVillager(targetId) : c.FindSick(v, c.Radius * 6f);
                    if (sick == null || sick == v || !sick.Alive || !sick.Sick) { reason = "У поселенні немає хворих"; return false; }
                    ch.PartnerId = sick.Id;
                    ch.Target = Approach(sick.Position, v.Position, 0.9f);
                    return true;
                }
                case ActionType.Celebrate:
                    if (v.Sick) { reason = who + " хворіє: не до свята"; return false; }
                    ch.Target = AroundPoint(c.Camp, 3.2f + (v.Id % 4) * 0.9f, v.Id + 17);
                    return true;
                case ActionType.Play:
                    if (stage != LifeStage.Child) { reason = "Гратися люблять діти"; return false; }
                    ch.Target = RandomAround(c.Camp, 2f, 9f);
                    return true;
                case ActionType.Hunt:
                {
                    if (stage == LifeStage.Child) { reason = who + " ще дитина і не може полювати"; return false; }
                    if (v.Sick) { reason = who + " хворіє і не може полювати"; return false; }
                    var prey = targetId >= 0 ? c.GetAnimal(targetId) : c.NearestAnimal(v.Position, c.Radius * 5f, true, true);
                    if (prey == null || !prey.Alive || prey.Tame) { reason = "Поблизу немає дичини"; return false; }
                    ch.AnimalId = prey.Id;
                    ch.Target = Approach(prey.Position, v.Position, HuntRange - 1f);
                    return true;
                }
                case ActionType.Tame:
                {
                    if (stage < LifeStage.Teen) { reason = who + " ще мал" + Suffix(v, "ий", "а") + ", щоб приручати звірів"; return false; }
                    if (!c.KnowsTech(TechId.Taming)) { reason = "Люди ще не вміють приручати тварин: потрібне відкриття «Приручення»"; return false; }
                    var wild = targetId >= 0 ? c.GetAnimal(targetId) : c.FindTameable(v, c.Radius * 5f);
                    if (wild == null || !wild.Alive || wild.Tame || !wild.Info.Tameable) { reason = "Поблизу немає тварин, яких можна приручити"; return false; }
                    if (wild.TamerId >= 0 && wild.TamerId != v.Id) { reason = "Цю тварину вже приручає інша людина"; return false; }
                    ch.AnimalId = wild.Id;
                    ch.Target = Approach(wild.Position, v.Position, TameGap);
                    return true;
                }
                case ActionType.Herd:
                    if (stage < LifeStage.Teen) { reason = who + " ще мал" + Suffix(v, "ий", "а") + ", щоб пасти худобу"; return false; }
                    if (c.TameAnimalCount == 0) { reason = "У поселенні немає свійських тварин"; return false; }
                    ch.Target = AroundPoint(c.PenPoint, 3f + (v.Id % 3), v.Id + 5);
                    return true;
                case ActionType.Fight:
                {
                    if (stage < LifeStage.Teen) { reason = "Діти не можуть битися з хижаками"; return false; }
                    if (v.Health < 30f) { reason = who + " поранен" + Suffix(v, "ий", "а") + " і не може битися"; return false; }
                    var enemy = targetId >= 0 ? c.GetAnimal(targetId) : c.NearestThreat(v.Position, c.Radius * 3f) ?? c.NearestAnimal(v.Position, c.Radius * 2f, true, false);
                    if (enemy == null || !enemy.Alive || enemy.Tame) { reason = "Поблизу немає хижаків"; return false; }
                    ch.AnimalId = enemy.Id;
                    ch.Target = Approach(enemy.Position, v.Position, FightGap);
                    return true;
                }
                case ActionType.Pray:
                    ch.Target = AroundPoint(c.Camp, 2.2f + (v.Id % 4) * 0.5f, v.Id + 53);
                    return true;
                default:
                    reason = "Щоб відправити людину в точку, клацніть ПКМ по землі";
                    return false;
            }
        }

        ActionChoice Eat(VillagerData v, IVillageContext c)
        {
            var ch = ActionChoice.None(ActionType.Eat, v.Position);
            float need = v.Need(NeedType.Food);
            if (need > 80f) return ch;
            float s = Urgency(need) * 1.5f;
            if (need < 55f) s += (55f - need) * 0.08f;
            if (c.Stock.Food >= 1f)
            {
                ch.Target = AroundPoint(c.StockPoint(v.Position), 1.8f + (v.Id % 4) * 0.6f, v.Id);
                ch.Score = s;
                return ch;
            }
            var node = c.FindNode(ResourceType.Berries, v.Position, c.Radius * 3f, v, false)
                       ?? c.FindNode(ResourceType.Fish, v.Position, c.Radius * 4f, v, false);
            if (node == null) return ch;
            ch.NodeId = node.Id;
            ch.Target = Approach(node.Position, v.Position, 1.1f);
            ch.Score = s * 0.95f;
            return ch;
        }

        ActionChoice Drink(VillagerData v, IVillageContext c)
        {
            var ch = ActionChoice.None(ActionType.Drink, v.Position);
            float need = v.Need(NeedType.Water);
            if (need > 80f) return ch;
            var node = c.FindNode(ResourceType.Water, v.Position, c.Radius * 4.5f, v, false);
            // Fix pack 6B: thirsty and no safe water in reach: any water of the village, even near a den or far away
            if (node == null && need < VillagerBrain.UrgentWater) node = c.FindWaterAnywhere(v.Position, c.Radius * 9f);
            if (node == null)
            {
                // Stage 15 + 71 (report 151054): walk right to the actual water's edge to drink, never empty air!
                if (need > 70f) return ch;
                Vector3 shore = ShoreUtil.SnapToShore(_planet, v.Position, c.Radius * 10f, 0.35f);
                if (_planet.IsWater(shore) || SphericalMath.ArcDistance(shore, v.Position, _planet.Radius) < 0.3f) return ch;
                ch.Target = shore;
                float s0 = Urgency(need) * 2.0f;
                if (need < 55f) s0 += (55f - need) * 0.12f;
                ch.Score = s0;
                return ch;
            }
            ch.NodeId = node.Id;
            // Stage 71 (report 151054): if water node is a shoreline spot rather than an inland well, stand right at the water edge!
            Vector3 drinkPos = Approach(node.Position, v.Position, 0.55f);
            if (ShoreUtil.NearestWater(_planet, node.Position, 8f, out _, out _))
            {
                Vector3 edge = ShoreUtil.SnapToShore(_planet, node.Position, 8f, 0.35f);
                if (!_planet.IsWater(edge)) drinkPos = edge;
            }
            ch.Target = drinkPos;
            float s = Urgency(need) * 2.0f;
            if (need < 55f) s += (55f - need) * 0.12f;
            // Fix pack 6B: far water: set off in good time (before work, before the night)
            if (need < 70f) s += 0.12f + Mathf.Clamp01(SphericalMath.ArcDistance(v.Position, node.Position, _planet.Radius) / 120f) * 0.35f;
            ch.Score = s;
            return ch;
        }

        ActionChoice Sleep(VillagerData v, IVillageContext c)
        {
            var ch = ActionChoice.None(ActionType.Sleep, v.Position);
            float need = v.Need(NeedType.Sleep);
            bool restTime = WorkShifts.IsRestTime(v, c);
            // Stage 71 (report 134836): don't lie down and sleep in broad daylight unless truly exhausted (< 25)
            if (!restTime && need >= 25f) return ch;
            if (need > 90f) return ch;
            ch.Target = c.SleepSpot(v);
            ch.Score = Urgency(need) + (restTime ? 0.55f : -0.15f);   // fix pack: the night shift sleeps by day
            return ch;
        }

        ActionChoice Rest(VillagerData v, IVillageContext c)
        {
            var ch = ActionChoice.None(ActionType.Rest, v.Position);
            float need = v.Need(NeedType.Rest);
            // Stage 71 (report 134836): only sit/rest when actually tired (< 58), not idling all day
            if (need > 58f) return ch;
            ch.Score = Urgency(need) * 0.75f;
            // Stage 17: in the rain or at night people rest under a roof / by the fire, not out in the field
            if (c.IsRaining || c.IsNightAt(v.Position)) { ch.Target = c.SleepSpot(v); ch.Score *= 1.1f; }
            return ch;
        }

        /// <summary>Stage 17: the season now (people plan ahead for the winter).</summary>
        static VillageLife.Core.Season CurrentSeason()
        {
            var root = VillageLife.Core.GameRoot.Instance;
            return root != null && root.Clock != null ? root.Clock.State.Season : VillageLife.Core.Season.Summer;
        }

        static ActionChoice Social(VillagerData v, IVillageContext c)
        {
            var ch = ActionChoice.None(ActionType.Socialize, v.Position);
            float need = v.Need(NeedType.Social);
            if (need > 75f) return ch;
            var partner = c.FindSocialPartner(v, c.Radius * 2f);
            if (partner == null) return ch;
            ch.PartnerId = partner.Id;
            ch.Target = partner.Position;
            ch.Score = Urgency(need) * (0.6f + 0.8f * v.Traits.Sociability);
            return ch;
        }

        ActionChoice Flee(VillagerData v, IVillageContext c)
        {
            var ch = ActionChoice.None(ActionType.Flee, v.Position);
            float danger = c.DangerAt(v.Position);
            float safety = v.Need(NeedType.Safety);
            // Stage 30 (task part 3): children, the old, the sick and the wounded hide at home while a beast is in the village
            var stage = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
            bool weak = stage == LifeStage.Child || stage == LifeStage.Elder || v.Sick || v.Health < 35f;
            bool beastNear = weak && c.UnderAttack && c.NearestThreat(v.Position, c.Radius * 1.5f + 10f) != null;
            if (danger <= 0f && safety > 45f && !beastNear) return ch;
            ch.Target = c.SleepSpot(v);
            ch.Score = (100f - safety) / 100f * 1.6f * (1.3f - 0.6f * v.Traits.Bravery) + (danger > 0f ? 0.6f : 0f) + (beastNear ? 1.2f : 0f);
            return ch;
        }

        static bool IsRoyalty47(VillagerData v) => v != null && v.RoyalTitle42 != 0 && v.RoyalTitle42 != (int)VillageLife.Settlements.RoyalStatus42.DeceasedMonarch;

        float WorkFactor(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            if (IsRoyalty47(v)) return 0f;   // Stage 47: royal family rules & issues orders, never performs manual labor
            var stage = sp.StageOf(v.AgeYears);
            if (stage == LifeStage.Child) return 0f;
            float s = WorkBase(v) * (v.Need(NeedType.Rest) > 25f ? 1f : 0.3f);
            if (stage == LifeStage.Elder) s *= 0.75f;
            if (stage == LifeStage.Teen) s *= 0.7f;
            // fix pack: little work in your own rest time; the night shift works at night, only a bit slower in the dark
            if (WorkShifts.IsRestTime(v, c)) s *= 0.3f;
            else if (c.IsNightAt(v.Position)) s *= 0.9f;
            if (c.IsRaining) s *= 0.85f;
            if (c.NowMinutes < v.InspiredUntil) s *= 1.3f;
            if (v.Sick) s *= 0.3f;
            if (c.IsFestival) s *= 0.3f;
            return s;
        }

        static float ProfessionBias(VillagerData v, ResourceType res)
        {
            if (v.Profession == Profession.None) return 1f;
            var def = ProfessionCatalog.Get(v.Profession);
            if (def != null && def.Harvests && def.Resource == res) return 1.8f;
            return 0.5f;
        }

        ActionChoice Work(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var none = ActionChoice.None(ActionType.Work, v.Position);
            float s0 = WorkFactor(v, c, sp);
            if (s0 <= 0f) return none;
            if (v.Task.Active && v.Task.NodeId >= 0)
            {
                var tn = c.GetNode(v.Task.NodeId);
                if (tn == null || !tn.Available) return none;
                var tc = none;
                tc.NodeId = tn.Id;
                tc.Target = Approach(tn.Position, v.Position, 1.1f);
                tc.Score = s0 * PriorityInfo.Multiplier(v.Task.Priority) * 1.3f;
                return tc;
            }
            float pop = Mathf.Max(1, c.Population);
            // Stage 17: foresight: in autumn the village fills its stores for the winter (food and firewood)
            var season = CurrentSeason();
            float reserve = season == VillageLife.Core.Season.Autumn ? 11f : season == VillageLife.Core.Season.Winter ? 8f : 6f;
            float firewood = season == VillageLife.Core.Season.Autumn || season == VillageLife.Core.Season.Winter ? pop * 1.2f : 0f;
            float foodNeed = Mathf.Clamp01(1f - c.Stock.Food / (pop * reserve + 6f));
            float woodNeed = Mathf.Clamp01((c.WoodDemand + firewood + 6f - c.Stock.Wood) / (c.WoodDemand + firewood + 6f));
            // A hungry worker eats from the stores first instead of walking off to work on an empty stomach
            if (v.Need(NeedType.Food) < 45f && c.Stock.Food >= 1f) s0 *= 0.6f;
            bool night = c.IsNightAt(v.Position);
            float darkReach = c.Radius * (WorkShifts.IsNightShift(v, c) ? 2.2f : 1.5f);   // fix pack: the night shift works round the village
            var best = none;
            float stoneDemand = 8f + pop * 0.8f;   // Stage 14: stone for stone houses
            float stoneNeed = Mathf.Clamp01((stoneDemand - c.Stock.Stone) / stoneDemand);
            foreach (var res in HarvestTypes)
            {
                // Stage 90: Sacred Forest commandment forbids chopping living trees (unless secret heretic)
                if (res == ResourceType.Wood && VillageLife.God.CommandmentsSystem90.Instance != null && VillageLife.God.CommandmentsSystem90.Instance.IsLoggingForbidden(v)) continue;
                bool wood = res == ResourceType.Wood || res == ResourceType.Stone;
                float need = res == ResourceType.Wood ? woodNeed : res == ResourceType.Stone ? Mathf.Max(stoneNeed * 1.15f, c.Stock.Stone < 35f ? 0.85f : stoneNeed) : Mathf.Max(foodNeed, 0.35f);
                var cat = wood ? WorkCategory.Wood : WorkCategory.Food;
                float skill = SkillInfo.SpeedFactor(v.SkillLevel(SkillInfo.ForResource(res)));
                float s = s0 * (0.2f + 1.1f * need) * PriorityInfo.Multiplier(c.PriorityFor(cat)) * ProfessionBias(v, res) * skill;
                if (res == ResourceType.Fish) s *= 0.9f;
                if (s <= best.Score) continue;
                var node = c.FindNode(res, v.Position, c.Radius * 4f, v, true);
                if (node == null) continue;
                // Stage 68: strongly prioritize tending & harvesting farm fields so people visibly work on fields!
                if (node.Crop >= 0) s *= (v.Profession == Profession.Gatherer ? 1.45f : 1.25f);
                // Stage 17: nobody goes to a tree by the wolves' den unless brave, and nobody walks far in the dark
                if (c.DangerAt(node.Position) > 0f && v.Traits.Bravery < 0.7f) continue;
                if (night && SphericalMath.ArcDistance(node.Position, c.Camp, _planet.Radius) > darkReach) continue;
                best.NodeId = node.Id;
                // Stage 33: a harvest is gathered among the rows of the field, not in its middle
                best.Target = node.Crop >= 0 ? FieldSpot33(node.Position, v.Id * 7 + v.WorkUnitsDone) : Approach(node.Position, v.Position, 1.1f);
                best.Score = s;
            }
            return best;
        }

        /// <summary>Stage 15: the god's task as a choice, whatever the needs and the hour (score 0 when it cannot be done).</summary>
        public ActionChoice GodTask(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var none = ActionChoice.None(ActionType.Idle, v.Position);
            if (!v.Task.Active || sp.StageOf(v.AgeYears) == LifeStage.Child) return none;
            if (v.Task.NodeId >= 0)
            {
                var tn = c.GetNode(v.Task.NodeId);
                if (tn == null || !tn.Available) return none;
                var ch = ActionChoice.None(ActionType.Work, v.Position);
                ch.NodeId = tn.Id;
                ch.Target = Approach(tn.Position, v.Position, 1.1f);
                ch.Score = 5f;
                return ch;
            }
            if (v.Task.BuildingId >= 0)
            {
                var site = c.GetBuilding(v.Task.BuildingId);
                if (site == null || !site.UnderConstruction) return none;
                bool needWood = site.WoodNeeded > 0.01f;
                if (needWood && c.Stock.Wood < 1f) return none;
                var ch = ActionChoice.None(ActionType.Build, v.Position);
                ch.BuildingId = site.Id;
                ch.Target = needWood ? AroundPoint(c.StockPoint(v.Position), 1.6f, v.Id) : BuildSpot(site, v.Id);
                ch.Score = 5f;
                return ch;
            }
            return none;
        }

        /// <summary>
        /// Fix pack 3: what an urgently hungry or thirsty villager does first (VillagerBrain.TendNeeds): drink or eat,
        /// the more pressing need first (water runs out faster), with a target in reach. Score 0 when nothing is in reach.
        /// </summary>
        public ActionChoice SurvivalChoice(VillagerData v, IVillageContext c)
        {
            var none = ActionChoice.None(ActionType.Idle, v.Position);
            float food = v.Need(NeedType.Food), water = v.Need(NeedType.Water);
            bool hungry = food < VillagerBrain.UrgentFood, thirsty = water < VillagerBrain.UrgentWater;
            if (!hungry && !thirsty) return none;
            var drink = thirsty ? Drink(v, c) : none;
            var eat = hungry ? Eat(v, c) : none;
            bool drinkFirst = thirsty && (!hungry || water / VillagerBrain.UrgentWater <= food / VillagerBrain.UrgentFood);
            var first = drinkFirst ? drink : eat;
            var second = drinkFirst ? eat : drink;
            if (first.Score > 0f) { first.Score = Mathf.Max(first.Score, 3f); return first; }
            if (second.Score > 0f) { second.Score = Mathf.Max(second.Score, 3f); return second; }
            return none;
        }

        ActionChoice Build(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var none = ActionChoice.None(ActionType.Build, v.Position);
            float s0 = WorkFactor(v, c, sp);
            if (s0 <= 0f) return none;
            BuildingData site = null;
            float mult;
            if (v.Task.Active && v.Task.BuildingId >= 0)
            {
                site = c.GetBuilding(v.Task.BuildingId);
                if (site == null || !site.UnderConstruction) return none;
                mult = PriorityInfo.Multiplier(v.Task.Priority) * 1.3f;
            }
            else
            {
                site = c.FindBuildSite(v);
                if (site == null) return none;
                // Stage 90 (report 124039): never start rebuilding charred ruins while fire is still actively burning in the settlement!
                if (site.Burned && VillageLife.God.WrathState.FireUntil.Count > 0) return none;
                mult = PriorityInfo.Multiplier(c.PriorityFor(WorkCategory.Build)) *
                       (v.Profession == Profession.Builder ? 2.15f : v.Profession == Profession.None ? 1.25f : 0.85f);
                if (site.OrderedByGod) mult *= 3f;   // Stage 15: what the god ordered is built first
                if (Settlements.SettlementRuntime.FamilyHome != null && Settlements.SettlementRuntime.FamilyHome(v, site)) mult *= 2.5f;   // Stage 23: parents help their children
            }
            bool needWood = site.WoodNeeded > 0.01f;
            if (needWood && c.Stock.Wood < 1f) return none;
            var ch = none;
            ch.BuildingId = site.Id;
            ch.Target = needWood ? AroundPoint(c.StockPoint(v.Position), 1.6f, v.Id) : BuildSpot(site, v.Id);
            ch.Score = s0 * 1.28f * mult * SkillInfo.SpeedFactor(v.SkillLevel(SkillType.Building));
            return ch;
        }

        ActionChoice Play(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var ch = ActionChoice.None(ActionType.Play, v.Position);
            if (sp.StageOf(v.AgeYears) != LifeStage.Child || c.IsNightAt(v.Position)) return ch;
            Vector3 around = c.Camp;
            var mother = c.GetVillager(v.MotherId);
            if (mother != null && mother.Alive && _rng.NextDouble() < 0.5) around = mother.Position;
            ch.Target = RandomAround(around, 2f, 9f);
            ch.Score = 0.32f + 0.2f * v.Traits.Curiosity;
            return ch;
        }

        ActionChoice Study(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var ch = ActionChoice.None(ActionType.Study, v.Position);
            var stage = sp.StageOf(v.AgeYears);
            if (stage == LifeStage.Child || c.IsNightAt(v.Position) && v.Need(NeedType.Sleep) < 60f) return ch;
            float s;
            if (v.Profession == Profession.Scholar) s = WorkFactor(v, c, sp) * 1.25f;
            else if (stage == LifeStage.Elder) s = 0.2f + 0.3f * v.Traits.Intelligence;
            else if (v.Profession == Profession.None && v.Traits.Intelligence > 0.75f) s = 0.18f;
            else return ch;
            // Fix pack 6B: in school hours a scholar teaches at the school
            if (v.Profession == Profession.Scholar && c.IsSchoolHours(v.Position))
            {
                var school = c.FindSchool(v.Position, c.Radius * 2.5f);
                if (school != null) { ch.BuildingId = school.Id; ch.Target = YardSpot33(school, v.Id + 7, true); ch.Score = s; return ch; }
            }
            // Stage 30: grown-ups study at home (or in a ring round the camp), not all at the campfire
            ch.Target = v.HomeBuildingId >= 0 ? AroundPoint(c.SleepSpot(v), 1.6f, v.Id + 31) : AroundPoint(c.Camp, 3.2f + (v.Id % 5) * 1.1f, v.Id + 31);
            ch.Score = s;
            return ch;
        }

        /// <summary>Fix pack 6B: children (and teens, less when they have a trade) walk to a usable school in the school hours
        /// (8-16 local time) and learn there. Needs, sleep, danger, raids and festivals come first; never at night.</summary>
        ActionChoice School6B(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var ch = ActionChoice.None(ActionType.Study, v.Position);
            var stage = sp.StageOf(v.AgeYears);
            if (stage != LifeStage.Child && stage != LifeStage.Teen) return ch;
            if (v.AgeYears < 3f || sp.IsInfant(v.AgeYears) || v.Sick || v.IsCaptive || VillagerBrain.HasUrgentNeed(v)) return ch;
            if (!c.IsSchoolHours(v.Position) || c.IsNightAt(v.Position) || c.UnderAttack || c.IsFestival) return ch;
            if (v.Need(NeedType.Sleep) < 30f || v.Need(NeedType.Rest) < 25f || v.Need(NeedType.Safety) < 45f) return ch;
            var school = c.FindSchool(v.Position, c.Radius * 2.5f);
            if (school == null || c.DangerAt(school.Position) > 0f) return ch;
            ch.BuildingId = school.Id;
            ch.Target = YardSpot33(school, v.Id + 53, false);   // Stage 33: rows in the yard in front of the door, never inside the walls   // Stage 30: the whole yard, not 2 units of it
            ch.Score = stage == LifeStage.Child ? 0.58f + 0.2f * v.Traits.Curiosity : 0.36f + 0.2f * v.Traits.Intelligence;
            if (stage == LifeStage.Teen && v.Profession != Profession.None) ch.Score *= 0.6f;
            return ch;
        }

        /// <summary>Stage 71 (report 143756): fast check whether an open-water barrier lies between a and b, so hunters/tamers/explorers never jam against the shoreline chasing targets across the sea.</summary>
        bool CrossesWater71(Vector3 a, Vector3 b)
        {
            for (int k = 1; k <= 5; k++)
            {
                Vector3 p = Vector3.Slerp(a.normalized, b.normalized, k / 6f).normalized;
                if (_planet.IsWater(p)) return true;
            }
            return false;
        }

        ActionChoice Explore(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var ch = ActionChoice.None(ActionType.Explore, v.Position);
            var stage = sp.StageOf(v.AgeYears);
            if (stage < LifeStage.Teen || stage == LifeStage.Elder || c.IsNightAt(v.Position) || v.Sick) return ch;
            float s;
            if (v.Profession == Profession.Explorer) s = WorkFactor(v, c, sp) * 1.3f;
            else if (v.Profession == Profession.None && v.Traits.Curiosity > 0.78f) s = 0.16f;
            else return ch;
            Vector3 target = c.ExploreTarget(v);
            if (CrossesWater71(v.Position, target)) return ch;
            ch.Target = target;
            ch.Score = s;
            return ch;
        }

        ActionChoice HealOther(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var ch = ActionChoice.None(ActionType.Heal, v.Position);
            if (sp.StageOf(v.AgeYears) < LifeStage.Adult || v.Sick) return ch;
            bool healer = v.Profession == Profession.Healer;
            if (!healer && v.Traits.Friendliness < 0.7f) return ch;
            var sick = c.FindSick(v, c.Radius * 3f);
            if (sick == null) return ch;
            ch.PartnerId = sick.Id;
            ch.Target = Approach(sick.Position, v.Position, 0.9f);
            ch.Score = healer ? 1.3f : 0.45f;
            return ch;
        }

        ActionChoice Celebrate(VillagerData v, IVillageContext c)
        {
            var ch = ActionChoice.None(ActionType.Celebrate, v.Position);
            if (!c.IsFestival || v.Sick) return ch;
            float spread = Mathf.Clamp(c.Population * 0.04f, 0f, 8f);
            ch.Target = AroundPoint(c.Camp, 3.6f + (v.Id % 6) * (0.9f + spread * 0.14f), v.Id + 17);
            ch.Score = 1.35f;
            return ch;
        }

        // ---------- Stage 7: hunting, taming, herding, fighting predators, praying ----------

        /// <summary>Spear / bow range of a hunter (world units).</summary>
        public const float HuntRange = 7f;
        public const float TameGap = 1.4f;
        public const float FightGap = 1.1f;

        float FoodShortage(IVillageContext c)
        {
            float pop = Mathf.Max(1, c.Population);
            return Mathf.Clamp01(1f - c.Stock.Food / (pop * 6f + 6f));
        }

        ActionChoice Hunt(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var ch = ActionChoice.None(ActionType.Hunt, v.Position);
            if (VillageLife.God.CommandmentsSystem90.Instance != null && VillageLife.God.CommandmentsSystem90.Instance.IsHuntingForbidden(v)) return ch;
            var stage = sp.StageOf(v.AgeYears);
            if (IsRoyalty47(v) || stage == LifeStage.Child || stage == LifeStage.Elder || v.Sick || v.Health < 40f) return ch;
            bool hunter = v.Profession == Profession.Hunter;
            bool tech = c.KnowsTech(TechId.Hunting);
            float s0 = WorkFactor(v, c, sp);
            if (s0 <= 0f) return ch;
            float need = FoodShortage(c);
            float s;
            // Stage 68: hunters actively hunt wild game; brave adults also hunt when food isn't overflowing!
            if (hunter) s = s0 * (tech ? 1.85f : 1.35f) * (0.78f + 0.65f * need);
            else if (tech && stage == LifeStage.Adult && (need > 0.25f || v.Traits.Bravery > 0.65f) && (v.Profession == Profession.None || v.Profession == Profession.Gatherer))
                s = s0 * Mathf.Max(0.45f, need) * (0.55f + 0.55f * v.Traits.Bravery);
            else return ch;
            s *= PriorityInfo.Multiplier(c.PriorityFor(WorkCategory.Food));
            // Stage 71 (report 143756): cap hunting range & reject prey across open ocean so hunters never pile up on the shore!
            float huntRadius = Mathf.Min(75f, Mathf.Max(32f, c.Radius * 1.5f));
            var prey = c.NearestAnimal(v.Position, huntRadius, true, true);
            if (prey == null || CrossesWater71(v.Position, prey.Position)) return ch;
            ch.AnimalId = prey.Id;
            ch.Target = Approach(prey.Position, v.Position, HuntRange - 1f);
            ch.Score = s;
            return ch;
        }

        ActionChoice Tame(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var ch = ActionChoice.None(ActionType.Tame, v.Position);
            if (sp.StageOf(v.AgeYears) != LifeStage.Adult || v.Sick || !c.KnowsTech(TechId.Taming)) return ch;
            bool horseTamer = v.Profession == Profession.HorseTamer;
            bool herder = v.Profession == Profession.Herder;
            int tame = c.TameAnimalCount;
            bool needStarterHerd = tame < 4;
            if (!horseTamer && !herder && !needStarterHerd && v.Profession != Profession.None && v.Profession != Profession.Hunter) return ch;
            if (!horseTamer && !herder && v.Traits.Friendliness < (needStarterHerd ? 0.35f : 0.55f)) return ch;
            int cap = c.Population * 2 + 4;
            if (c.KnowsTech(TechId.Herding)) cap += cap / 2;
            if ((c.PenPoint - c.Camp).sqrMagnitude > 1e-10f) cap += 8;
            if (tame >= cap) return ch;
            float s0 = WorkFactor(v, c, sp);
            if (s0 <= 0f) return ch;
            // Stage 68 + 71 + 81: actively seek reachable wild livestock & horses on the same landmass so pens never sit empty!
            float tameRadius = Mathf.Min(115f, Mathf.Max(55f, c.Radius * 2.2f));
            AnimalData a = horseTamer && AnimalManager.Instance != null
                ? AnimalManager.Instance.FindWildHorse68(v.Position, tameRadius)
                : null;
            if (a != null && CrossesWater71(v.Position, a.Position)) a = null;
            if (a == null) a = c.FindTameable(v, tameRadius);
            if (a == null || CrossesWater71(v.Position, a.Position)) return ch;
            ch.AnimalId = a.Id;
            ch.Target = Approach(a.Position, v.Position, TameGap);
            ch.Score = s0 * (horseTamer ? 1.75f : herder ? 1.55f : (needStarterHerd ? 1.15f : 0.55f)) * (needStarterHerd ? 1.35f : 1f);
            return ch;
        }

        ActionChoice Herd(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var ch = ActionChoice.None(ActionType.Herd, v.Position);
            var stage = sp.StageOf(v.AgeYears);
            if (IsRoyalty47(v) || stage == LifeStage.Child || v.Sick || c.TameAnimalCount == 0) return ch;
            bool herder = v.Profession == Profession.Herder;
            float s0 = WorkFactor(v, c, sp);
            if (s0 <= 0f) return ch;
            float s;
            if (herder) s = s0 * 1.3f;
            else if (v.Profession == Profession.None && c.KnowsTech(TechId.Herding) && c.AnimalProduce > c.Population * 0.5f + 3f) s = s0 * 0.45f;
            else return ch;
            ch.Target = AroundPoint(c.PenPoint, 3f + (v.Id % 3), v.Id + 5);
            ch.Score = s;
            return ch;
        }

        ActionChoice Fight(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var ch = ActionChoice.None(ActionType.Fight, v.Position);
            var stage = sp.StageOf(v.AgeYears);
            if (stage == LifeStage.Child || stage == LifeStage.Elder || v.Sick || v.Health < 35f) return ch;
            bool hunter = v.Profession == Profession.Hunter;
            var threat = c.NearestThreat(v.Position, c.Radius * 2.5f);
            if (threat == null) return ch;
            // Stage 30 (task part 3): a parent stands up for a child the beast is after or close to, even without much courage
            bool parent = stage == LifeStage.Adult && ChildInDanger30(v, c, threat);
            if (!hunter && !parent && (v.Traits.Bravery < 0.55f || stage == LifeStage.Teen && v.Traits.Bravery < 0.8f)) return ch;
            ch.AnimalId = threat.Id;
            ch.Target = Approach(threat.Position, v.Position, FightGap);
            ch.Score = hunter ? 2.7f : parent ? 2.4f : 1.6f + 0.9f * v.Traits.Bravery;
            return ch;
        }

        /// <summary>Stage 30: a child (of this villager) is the beast's target or within 15 units of it.</summary>
        bool ChildInDanger30(VillagerData v, IVillageContext c, AnimalData threat)
        {
            if (v.ChildrenIds == null || threat == null) return false;
            for (int i = 0; i < v.ChildrenIds.Count; i++)
            {
                var kid = c.GetVillager(v.ChildrenIds[i]);
                if (kid == null || !kid.Alive) continue;
                if (SpeciesRegistry.Get(kid.SpeciesId).StageOf(kid.AgeYears) != LifeStage.Child) continue;
                if (threat.TargetVillagerId == kid.Id || SphericalMath.ArcDistance(kid.Position, threat.Position, _planet.Radius) < 15f) return true;
            }
            return false;
        }

        ActionChoice Pray(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var ch = ActionChoice.None(ActionType.Pray, v.Position);
            bool devotion = VillageLife.God.CommandmentsSystem90.Instance != null && VillageLife.God.CommandmentsSystem90.Instance.IsDevotionActive(v);
            bool prayer = c.HasOpenPrayer || devotion, raid = c.UnderAttack;
            if (!prayer && !raid) return ch;
            var stage = sp.StageOf(v.AgeYears);
            if (stage == LifeStage.Child && !raid) return ch;
            if (c.IsNightAt(v.Position) && v.Need(NeedType.Sleep) < 60f) return ch;
            float s = prayer ? (devotion ? 0.58f : 0.2f) + 0.15f * (1f - v.Traits.Diligence) + (stage == LifeStage.Elder ? 0.1f : 0f) : 0f;
            if (raid) s = Mathf.Max(s, stage == LifeStage.Elder ? 0.9f : 0.35f * (1f - v.Traits.Bravery));
            float spread = Mathf.Clamp(c.Population * 0.035f, 0f, 7f);
            ch.Target = (v.HomeBuildingId >= 0 && (v.Id & 1) == 0)
                ? AroundPoint(c.SleepSpot(v), 1.8f + (v.Id % 3) * 0.5f, v.Id + 53)
                : AroundPoint(c.Camp, 3.2f + (v.Id % 6) * (0.65f + spread * 0.12f), v.Id + 53);
            ch.Score = s;
            return ch;
        }

        ActionChoice Wander(VillagerData v, IVillageContext c)
        {
            var ch = ActionChoice.None(ActionType.Wander, v.Position);
            float range = c.Radius * (0.45f + v.Traits.Curiosity * 0.55f);
            bool brave = v.Traits.Bravery > 0.7f;
            for (int i = 0; i < 6; i++)
            {
                // Stage 71 (report 134625): spread daytime strolls across the whole settlement instead of clumping at the central plaza
                Vector3 d = SphericalMath.RandomNearby(c.Camp, range / _planet.Radius, _rng);
                if (_planet.IsWater(d) || (!brave && c.DangerAt(d) > 0f)) continue;
                if (SphericalMath.ArcDistance(d, c.Camp, _planet.Radius) < 4.5f) continue;
                ch.Target = d;
                ch.Score = (0.16f + 0.18f * v.Traits.Curiosity) * (c.IsNightAt(v.Position) ? 0.3f : 1f);
                return ch;
            }
            return ch;
        }
    }
}
