using System;
using UnityEngine;
using VillageLife.Animals;
using VillageLife.Buildings;
using VillageLife.Economy;
using VillageLife.Jobs;
using VillageLife.Technologies;
using VillageLife.World;

namespace VillageLife.Villagers.AI
{
    /// <summary>
    /// Autonomous behaviour. Every tick: age, update needs, execute the current action (move, then perform).
    /// Every few ticks (staggered) or when an action ends: re-score all actions with the UtilityScorer and switch
    /// only if the new option is clearly better (hysteresis). Critical needs interrupt work and orders.
    /// Pure C#: no scene access, so it runs for unrendered settlements and in editor self-checks.
    /// </summary>
    public sealed class VillagerBrain
    {
        public const int DecisionInterval = 6;
        /// <summary>How long a direct order of the god is obeyed (game minutes, ~3 hours).</summary>
        public const double OrderMinutes = 180.0;

        readonly PlanetData _planet;
        readonly System.Random _rng;
        readonly UtilityScorer _scorer;

        public event Action<VillagerData, string> Died;
        public event Action<VillagerData> TaskCompleted;
        public event Action<BuildingData, VillagerData> BuildingCompleted;

        enum MoveResult { Moving, Arrived, Blocked }

        /// <summary>Runtime state of an animal-related action (Hunt, Tame, Fight, Herd). Not saved: after loading
        /// such an action simply ends and the villager decides again.</summary>
        sealed class AnimalJob
        {
            public int AnimalId = -1;
            public double Started;
            public float Timer;
            public int Attempts;
            public float Meat;
            public float Duration;
        }

        readonly System.Collections.Generic.Dictionary<int, AnimalJob> _jobs = new System.Collections.Generic.Dictionary<int, AnimalJob>();

        /// <summary>
        /// Fix pack 5: runtime watch of a walk (not saved): how far the villager tried to walk since it last got 2 units
        /// further. A walk never timed out: a walker pressed against a fence, a wall or a crowd kept its action (eating
        /// included) for ever and starved there. Every 12 units tried in vain it goes one level up (Pathfinder.Stuck).
        /// Stage 31 (bug report «чоловік забагався і бігав туди сюди»): progress was «2 units away from the anchor», so a
        /// walker that ran to and fro (the steering round a house or a fence flipped sides, or the crowd pushed it back)
        /// moved more than 2 units every swing, reset the watch every time and was never seen as stuck: it ran back and
        /// forth for ever. Now progress means getting at least 2 units CLOSER to the destination than ever before on this
        /// walk; 20 units walked without that is a level (fresh route first, after three levels the walk is given up and
        /// the villager decides again). A new destination starts a new watch. Chasing a moving animal keeps the old rule.
        /// </summary>
        sealed class WalkWatch { public Vector3 Anchor; public float Tried; public int Level; public Vector3 Dest; public float Best = float.MaxValue; public float TriedNear; }
        const float StuckWalkNear31 = 8f;   // Stage 68 (report 225030): recover from stuck walks much faster (was 20f -> 750+ min)
        // Stage 32 (report 20261121_143212: 14 suspects «йде вже 320 хв і не рухається», 0.4 .. 3 units from the goal:
        // Sleep, Play, Study, Eat, Flee): the walker stood a step from its spot, pushed back by the crowd, a wall or the
        // rails, and the watch only counted «not closer», so it kept walking on the spot for hours. Now a walker that is
        // within 1.5 units of its goal and has tried 3 units without getting there counts as arrived and does what it came
        // for where it stands; and one that is blocked a few steps away (an occupied bed spot, the water's edge) does the
        // same for the actions that can be done anywhere near.
        bool _nearArrive32;
        static bool DoesInPlace32(ActionType a) =>
            a == ActionType.Sleep || a == ActionType.Rest || a == ActionType.Play || a == ActionType.Study || a == ActionType.Socialize ||
            a == ActionType.Wander || a == ActionType.Idle || a == ActionType.Celebrate || a == ActionType.PlayMusic || a == ActionType.Flee || a == ActionType.MoveOrder;
        readonly System.Collections.Generic.Dictionary<int, WalkWatch> _walks = new System.Collections.Generic.Dictionary<int, WalkWatch>();
        const float StuckWalk = 8f, StuckProgress = 2f;
        /// <summary>Fix pack 5 + Stage 68: from this level on the walk is given up (the villager decides again).</summary>
        const int StuckGiveUp = 2;

        static bool IsAnimalAction(ActionType a) => a == ActionType.Hunt || a == ActionType.Tame || a == ActionType.Fight;

        public VillagerBrain(PlanetData planet, int seed)
        {
            _planet = planet;
            _rng = new System.Random(seed);
            _scorer = new UtilityScorer(planet, _rng);
        }

        public UtilityScorer Scorer => _scorer;

        public void Tick(VillagerData v, IVillageContext c, SpeciesDefinition sp, float minutes)
        {
            if (!v.Alive) return;
            v.PreviousPosition = v.Position;
            float ageYears = sp.AgeDeltaYears(v.AgeYears, minutes);
            float adultYears = minutes / sp.MinutesPerYear;
            v.AgeYears += ageYears;
            if (v.Pregnant) v.PregnancyYears += adultYears;
            if (v.BirthCooldownYears > 0f) v.BirthCooldownYears -= adultYears;
            NeedsModel.Update(v, c, sp, minutes, _planet.Radius);
            if (v.Health <= 0f) { Kill(v, c, null); return; }
            if (v.Possessed) return; // controlled directly by the player (possession)
            if (v.Brawling) return;  // fighting the possessed body: PossessionController moves it
            if (v.CampaignId != 0) return; // on a war campaign: SettlementManager.Campaign moves it
            if (v.Undertaker) return; // Stage 12: a funeral: SettlementManager.Funeral moves it
            if (v.Carried) return; // held by the god's hand
            if (v.IsBound) return; // a prisoner bound at the stake: SettlementManager.Captives keeps, feeds and waters him
            if (sp.IsInfant(v.AgeYears)) { TickInfant(v, c); return; }   // Stage 23: a baby rides on the mother's shoulder
            if (v.HoldUntil > c.NowMinutes) // Stage 14: kneeling, mourning or listening: stands still
            {
                // Fix pack 3: hunger or thirst ends any hold (workshop duty, mourning, listening, kneeling). A hold was
                // never re-evaluated here, so a worker kept at a workshop or a mourner at a grave could starve standing.
                if (!HasUrgentNeed(v)) return;
                v.HoldUntil = 0;
                v.DecisionCounter = DecisionInterval;   // decide right away below
            }
            // Stage 92: When WorkplaceSystem92 is actively driving this worker on shift (hauling/working/delivering/hunting),
            // let them walk cleanly to their real work target and perform WITHOUT UtilityScorer overwriting them back to Wander!
            if (v.WorkplaceControlled92)
            {
                if (HasUrgentNeed(v) || v.Need(NeedType.Sleep) < 18f || v.Need(NeedType.Safety) < 25f)
                {
                    v.WorkplaceControlled92 = false;
                    v.VisualCargo92 = 0;
                }
                else
                {
                    if (v.Phase == ActionPhase.Moving && v.Destination.sqrMagnitude > 0.5f)
                    {
                        var res = Move(v, sp.WalkSpeed * 1.1f * minutes);
                        if (res == MoveResult.Arrived) v.Phase = ActionPhase.Performing;
                    }
                    return;
                }
            }
            // Stage 24: whoever finds himself in the water (a new river, a flood, dropped there) swims to the shore
            if (_planet.IsWater(v.Position) && (v.Phase != ActionPhase.Moving || _planet.IsWater(v.Destination)))
            {
                Vector3 shore = NearestShore(v.Position);
                if (shore != v.Position)
                {
                    var swim = ActionChoice.None(ActionType.MoveOrder, shore);
                    swim.Score = 1f;
                    v.OrderUntil = 0;
                    Start(v, c, swim);
                }
            }
            bool finished = Execute(v, c, sp, minutes);
            if (finished) Finish(v, c);
            // Stage 30, safety net: a villager about to die of hunger inside its own village while the store is full gets
            // a ration where it stands (the family brings food). It should no longer happen; when it does, it is counted
            // in EmergencyMeals30 (shown in the F3 overlay) so a new cause of starving can be found.
            if (v.Need(NeedType.Food) < NeedInfo.Critical * 0.4f && c.Stock.Food >= 1f &&
                SphericalMath.ArcDistance(v.Position, c.Camp, _planet.Radius) < c.Radius * 1.5f && c.Stock.TakeFood(out var ration))
            {
                AddFood(v, ration, c.FoodBonus);
                EmergencyMeals30++;
            }
            v.DecisionCounter++;
            if (finished || v.DecisionCounter >= DecisionInterval)
            {
                v.DecisionCounter = 0;
                Decide(v, c, sp, finished);
            }
        }

        // ---------- Stage 23: babies ----------

        static bool CanCarry(VillagerData carrier, VillagerData baby)
        {
            if (carrier == null || carrier == baby || !carrier.Alive || carrier.SettlementId != baby.SettlementId) return false;
            var sp = SpeciesRegistry.Get(carrier.SpeciesId);
            return sp.StageOf(carrier.AgeYears) >= LifeStage.Teen && !sp.IsInfant(carrier.AgeYears);
        }

        /// <summary>
        /// Stage 23: for its first day a newborn does not walk: it is tied to the shoulder of its mother (the father
        /// or a nurse when she is gone, see SettlementManager.HourlyInfants), goes wherever she goes and is fed by her.
        /// </summary>
        void TickInfant(VillagerData v, IVillageContext c)
        {
            var carrier = c.GetVillager(v.CarrierId);
            if (!CanCarry(carrier, v)) carrier = c.GetVillager(v.MotherId);
            if (!CanCarry(carrier, v)) carrier = c.GetVillager(v.FatherId);
            if (!CanCarry(carrier, v)) carrier = null;
            v.CarrierId = carrier != null ? carrier.Id : -1;
            if (carrier != null) v.Position = carrier.Position;
            v.Destination = v.Position;
            v.Action = ActionType.Rest;
            v.Phase = ActionPhase.Performing;
            v.HasLookAt = false;
            v.Task.Active = false;
            v.OrderUntil = 0;
            v.TargetNodeId = -1;
            v.PartnerId = -1;
            // the mother (or the village) feeds and soothes it
            v.SetNeed(NeedType.Food, Mathf.Max(v.Need(NeedType.Food), 80f));
            v.SetNeed(NeedType.Water, Mathf.Max(v.Need(NeedType.Water), 80f));
            v.SetNeed(NeedType.Sleep, Mathf.Max(v.Need(NeedType.Sleep), 70f));
            v.SetNeed(NeedType.Safety, carrier != null ? 100f : Mathf.Max(v.Need(NeedType.Safety), 60f));
            v.SetNeed(NeedType.Social, Mathf.Max(v.Need(NeedType.Social), carrier != null ? 90f : 60f));
            v.SetNeed(NeedType.Rest, 100f);
        }

        // ---------- player / god commands ----------

        /// <summary>Stage 15: the god sends the villager somewhere: nothing interrupts the walk.</summary>
        public bool GodMove(VillagerData v, IVillageContext c, Vector3 dir)
        {
            if (!OrderMove(v, c, dir)) return false;
            v.OrderAction = ActionType.MoveOrder;
            v.OrderUntil = c.NowMinutes + OrderMinutes;
            v.HoldUntil = 0;
            return true;
        }

        /// <summary>
        /// Fix pack 5: courtship. Two single adults who like each other go to meet and talk (SettlementManager.Life picks
        /// the pair and the hour). It is their own wish, not an order of the god (no OrderUntil), so hunger, thirst and
        /// danger still come first and the talk ends as any other.
        /// </summary>
        public bool StartCourtship(VillagerData v, VillagerData p, IVillageContext c)
        {
            if (v == null || p == null || v == p || !v.Alive || !p.Alive || v.Carried || p.Carried || v.Possessed || p.Possessed) return false;
            if (v.OrderUntil > c.NowMinutes || p.OrderUntil > c.NowMinutes) return false;
            var ch = ActionChoice.None(ActionType.Socialize, p.Position);
            ch.PartnerId = p.Id;
            ch.Score = 0.8f;
            Start(v, c, ch);
            return v.Action == ActionType.Socialize && v.PartnerId == p.Id;
        }

        public bool OrderMove(VillagerData v, IVillageContext c, Vector3 dir)
        {
            dir.Normalize();
            if (_planet.IsWater(dir)) return false;
            v.Task.Active = false;
            var ch = ActionChoice.None(ActionType.MoveOrder, dir);
            ch.Score = 1f;
            Start(v, c, ch);
            return true;
        }

        public bool AssignTask(VillagerData v, IVillageContext c, SpeciesDefinition sp, ResourceNode node, TaskPriority priority)
        {
            if (node == null || node.Type == ResourceType.Water || sp.StageOf(v.AgeYears) == LifeStage.Child) return false;
            v.Task.Active = true;
            v.Task.NodeId = node.Id;
            v.Task.BuildingId = -1;
            v.Task.Resource = node.Type;
            v.Task.Priority = priority;
            Decide(v, c, sp, true);
            return true;
        }

        public bool AssignBuild(VillagerData v, IVillageContext c, SpeciesDefinition sp, BuildingData site, TaskPriority priority)
        {
            if (site == null || !site.UnderConstruction || sp.StageOf(v.AgeYears) == LifeStage.Child) return false;
            v.Task.Active = true;
            v.Task.NodeId = -1;
            v.Task.BuildingId = site.Id;
            v.Task.Priority = priority;
            Decide(v, c, sp, true);
            return true;
        }

        /// <summary>
        /// Direct order of the god (context menu, villager panel): builds the action through the UtilityScorer and
        /// starts it at once. The villager obeys it (Decide does not replace it) until it finishes, OrderMinutes
        /// pass, or a survival need becomes critical. Work and Build orders also set a god's task, so the villager
        /// keeps at it afterwards like a dragged-on task.
        /// </summary>
        public bool Command(VillagerData v, IVillageContext c, SpeciesDefinition sp, ActionType type, int targetId = -1) =>
            Command(v, c, sp, type, targetId, out _);

        public bool Command(VillagerData v, IVillageContext c, SpeciesDefinition sp, ActionType type, int targetId, out string reason)
        {
            reason = null;
            if (v == null || !v.Alive) { reason = "Цієї людини вже немає"; return false; }
            if (v.Carried) { reason = v.FirstName + " зараз у руці бога"; return false; }
            if (v.Possessed) { reason = v.FirstName + " зараз під вашим керуванням"; return false; }
            // Stage 15: a direct order of the god is obeyed always, even hungry, thirsty, tired or scared.
            // Fix pack 3: ... but not when food or water is already at the critical line: first eat / drink.
            string starving = LethalRefusal(v, type);
            if (starving != null) { reason = starving; return false; }
            if (!_scorer.TryCommand(v, c, sp, type, targetId, out var ch, out reason)) return false;

            if (type == ActionType.Work)
            {
                var node = c.GetNode(ch.NodeId);
                if (node == null) { reason = "Немає цілі"; return false; }
                v.Task.Active = true;
                v.Task.NodeId = node.Id;
                v.Task.BuildingId = -1;
                v.Task.Resource = node.Type;
                v.Task.Priority = TaskPriority.High;
            }
            else if (type == ActionType.Build)
            {
                v.Task.Active = true;
                v.Task.NodeId = -1;
                v.Task.BuildingId = ch.BuildingId;
                v.Task.Priority = TaskPriority.High;
            }

            Start(v, c, ch);
            if (v.Action != type) { v.OrderUntil = 0; reason = v.FirstName + " не може цього зробити зараз"; return false; }
            v.OrderAction = type;
            v.OrderUntil = c.NowMinutes + OrderMinutes;
            v.DecisionCounter = 0;
            if (type == ActionType.Socialize)
            {
                var p = c.GetVillager(v.PartnerId);
                if (p != null && p.PartnerId == v.Id)
                {
                    p.OrderAction = ActionType.Socialize;
                    p.OrderUntil = v.OrderUntil;
                }
            }
            return true;
        }

        /// <summary>True while the villager is carrying out a direct order of the god.</summary>
        public static bool IsObeying(VillagerData v, double now) => v != null && v.OrderUntil > now && v.Action == v.OrderAction;

        static bool IsOrdered(VillagerData v, IVillageContext c) => v.OrderUntil > c.NowMinutes && v.Action == v.OrderAction;

        /// <summary>Survival needs (food, water, sleep, safety) below NeedInfo.Critical break and refuse orders.</summary>
        public static bool HasCriticalNeed(VillagerData v) =>
            v.Need(NeedType.Food) < NeedInfo.Critical || v.Need(NeedType.Water) < NeedInfo.Critical ||
            v.Need(NeedType.Sleep) < NeedInfo.Critical || v.Need(NeedType.Safety) < NeedInfo.Critical;

        // Fix pack 3: survival tiers. Urgent: time to drop everything and go to eat / drink; it leaves about four hours
        // before the need runs out (even while working: food -5.9/h, water -9.8/h), enough to walk to the stores, a
        // bush, a spring or the shore. Lethal: below NeedInfo.Critical; even an order of the god gives way.
        public const float UrgentFood = 35f, UrgentWater = 50f;   // Fix pack 6B: water was 45

        /// <summary>Fix pack 3: hungry or thirsty enough to leave work, duties and gatherings and go to eat / drink.</summary>
        public static bool HasUrgentNeed(VillagerData v) =>
            v != null && (v.Need(NeedType.Food) < UrgentFood || v.Need(NeedType.Water) < UrgentWater);

        /// <summary>Fix pack 3: food or water below the critical line.</summary>
        public static bool HasLethalNeed(VillagerData v) =>
            v != null && (v.Need(NeedType.Food) < NeedInfo.Critical || v.Need(NeedType.Water) < NeedInfo.Critical);

        /// <summary>Fix pack 3: eating or drinking (or on the way to it): nobody should call the villager away now.</summary>
        /// <summary>Stage 30: rations handed to starving villagers by the safety net (since the game started).</summary>
        public static int EmergencyMeals30;

        public static bool IsTendingNeeds(VillagerData v) => v != null && (v.Action == ActionType.Eat || v.Action == ActionType.Drink);

        /// <summary>Fix pack 3: reason to refuse a new order while food or water is critical (eating and drinking are fine), or null.</summary>
        static string LethalRefusal(VillagerData v, ActionType type)
        {
            if (type == ActionType.Eat || type == ActionType.Drink) return null;
            bool f = v.Gender == Gender.Female;
            if (v.Need(NeedType.Water) < NeedInfo.Critical)
                return v.FirstName + " надто " + (f ? "спрагла" : "спраглий") + ", щоб слухатися: спершу нап'ється";
            if (v.Need(NeedType.Food) < NeedInfo.Critical)
                return v.FirstName + " надто " + (f ? "голодна" : "голодний") + ", щоб слухатися: спершу поїсть";
            return null;
        }

        /// <summary>Reason to refuse an order because of a critical need the order does not satisfy, or null.</summary>
        static string CriticalRefusal(VillagerData v, ActionType type)
        {
            bool f = v.Gender == Gender.Female;
            if (v.Need(NeedType.Water) < NeedInfo.Critical && type != ActionType.Drink)
                return v.FirstName + " надто " + (f ? "спрагла" : "спраглий") + ", щоб слухатися: спершу нап'ється";
            if (v.Need(NeedType.Food) < NeedInfo.Critical && type != ActionType.Eat)
                return v.FirstName + " надто " + (f ? "голодна" : "голодний") + ", щоб слухатися: спершу поїсть";
            if (v.Need(NeedType.Safety) < NeedInfo.Critical && type != ActionType.Flee && type != ActionType.Sleep)
                return v.FirstName + " надто " + (f ? "налякана" : "наляканий") + ", щоб слухатися";
            if (v.Need(NeedType.Sleep) < NeedInfo.Critical && type != ActionType.Sleep && type != ActionType.Rest)
                return v.FirstName + " ледве тримається на ногах: спершу треба поспати";
            return null;
        }

        /// <summary>Keeps an ordered action in Decide; clears the order when it ended, expired or a need is critical.</summary>
        static bool KeepsOrder(VillagerData v, IVillageContext c, bool forced)
        {
            if (v.OrderUntil <= 0) return false;
            // Stage 15: needs never cancelled it. Fix pack 3: food or water at the critical line does (an order to eat or
            // to drink excepted): a long ordered walk or task no longer starves the villager; the task itself stays.
            bool starving = (v.Need(NeedType.Food) < NeedInfo.Critical && v.OrderAction != ActionType.Eat) ||
                            (v.Need(NeedType.Water) < NeedInfo.Critical && v.OrderAction != ActionType.Drink);
            if (forced || v.Action != v.OrderAction || c.NowMinutes >= v.OrderUntil || starving)
            {
                v.OrderUntil = 0;
                return false;
            }
            return true;
        }

        public void StopCurrent(VillagerData v, IVillageContext c)
        {
            v.OrderUntil = 0;
            v.Task.Active = false;
            Finish(v, c);
        }

        /// <summary>The god's hand put the villager down at a new place.</summary>
        public void PlaceAt(VillagerData v, IVillageContext c, Vector3 dir)
        {
            Release(v, c);
            ToIdle(v);
            v.Position = v.PreviousPosition = v.Destination = dir.normalized;
            v.Carried = false;
        }

        public void Kill(VillagerData v, IVillageContext c, string cause)
        {
            if (!v.Alive) return;
            if (cause == null)
                cause = v.Need(NeedType.Water) <= 0f ? "спраги" : v.Need(NeedType.Food) <= 0f ? "голоду" : "виснаження";
            Release(v, c);
            ToIdle(v);
            _walks.Remove(v.Id);   // Fix pack 5
            v.Alive = false;
            v.Sick = false;
            Died?.Invoke(v, cause);
        }

        // ---------- decision ----------

        void Decide(VillagerData v, IVillageContext c, SpeciesDefinition sp, bool forced)
        {
            if (v.Task.Active)
            {
                if (v.Task.NodeId >= 0)
                {
                    var tn = c.GetNode(v.Task.NodeId);
                    if (tn == null || (!tn.Available && !(v.Action == ActionType.Work && v.Delivering))) v.Task.Active = false;
                }
                else if (v.Task.BuildingId >= 0)
                {
                    var tb = c.GetBuilding(v.Task.BuildingId);
                    if (tb == null || !tb.UnderConstruction) v.Task.Active = false;
                }
            }
            if (KeepsOrder(v, c, forced)) return;   // obeying a direct order of the god
            if (TendNeeds(v, c, forced)) return;    // Fix pack 3: hunger and thirst come before tasks, work and gatherings
            // Stage 15: a task the god gave (dragging onto a tree, bush, quarry or building site) comes before everything
            // else; only when food or water is about to kill the villager it eats / drinks first and then goes back to it
            if (v.Task.Active && v.Task.Priority >= TaskPriority.High &&
                v.Need(NeedType.Food) >= 8f && v.Need(NeedType.Water) >= 8f)
            {
                var gt = _scorer.GodTask(v, c, sp);
                if (gt.Score > 0f)
                {
                    if (forced || v.Action != gt.Type) Start(v, c, gt);
                    return;
                }
            }
            var best = _scorer.Best(v, c, sp);
            if (!forced && v.Action != ActionType.Idle)
            {
                if (best.Type == v.Action && v.Action != ActionType.Wander && v.Action != ActionType.Play) return;
                if (best.Score < _scorer.CurrentScore(v, c) * 1.25f + 0.05f) return;
            }
            Start(v, c, best);
        }

        /// <summary>
        /// Fix pack 3: survival first. With an urgent need (UrgentFood / UrgentWater) the villager drops work, building,
        /// a delivery, the god's task, a festival, a talk or a walk the village sent it on, eats / drinks and then decides
        /// again (a god's task stays active, so it goes back to it). Before, the hysteresis (CurrentScore * 1.25) let a
        /// high-priority task (x1.3 x priority), a delivery (2.0) or a MoveOrder (1.6) outscore a hungry stomach, and the
        /// god's task ignored needs above 8. A fight with a predator or a flight from danger ends first unless critical.
        /// </summary>
        bool TendNeeds(VillagerData v, IVillageContext c, bool forced)
        {
            if (!HasUrgentNeed(v)) return false;
            if (!forced && IsTendingNeeds(v)) return true;   // already on the way to food / water
            if (!forced && !HasLethalNeed(v) && (v.Action == ActionType.Fight || v.Action == ActionType.Flee)) return false;
            var ch = _scorer.SurvivalChoice(v, c);
            if (ch.Score <= 0f) return false;   // nothing to eat or drink within reach: the usual choice
            Start(v, c, ch);
            return v.Action == ch.Type;
        }

        void Start(VillagerData v, IVillageContext c, ActionChoice ch)
        {
            Release(v, c);
            v.Action = ch.Type;
            v.Phase = ActionPhase.Moving;
            v.Destination = ch.Target;
            v.ActionMinutes = 0f;
            v.ActionDuration = 0f;
            v.TargetNodeId = ch.NodeId;
            v.TargetBuildingId = -1;
            v.PartnerId = -1;
            v.Delivering = false;
            v.HasLookAt = false;
            switch (ch.Type)
            {
                case ActionType.Idle:
                    v.Phase = ActionPhase.Performing;
                    v.ActionDuration = Mathf.Lerp(3f, 15f, (float)_rng.NextDouble()) * (1.6f - v.Traits.Diligence);
                    break;
                case ActionType.Rest:
                    // Stage 88: when the settlement has Music tech, ~28% of resting villagers pick up an instrument and play by the fire/tavern!
                    {
                        var st88 = VillageLife.Core.GameRoot.Instance != null && VillageLife.Core.GameRoot.Instance.SettlementSystem != null
                            ? VillageLife.Core.GameRoot.Instance.SettlementSystem.GetSettlement(v.SettlementId) : null;
                        if (v.AgeYears >= 12f && v.Need(NeedType.Rest) > 45f && v.Need(NeedType.Sleep) > 35f &&
                            VillageLife.Technologies.TechTree.Has(st88, VillageLife.Technologies.TechId.Music) && _rng.NextDouble() < 0.28)
                        {
                            v.Action = ActionType.PlayMusic;
                            v.Phase = ActionPhase.Moving;
                            v.Destination = SphericalMath.MoveTowards(c.Camp, v.Position, 3.0f / _planet.Radius);
                            v.ActionDuration = Mathf.Lerp(28f, 55f, (float)_rng.NextDouble());
                            v.HasLookAt = true;
                            v.LookAt = c.Camp;
                            break;
                        }
                    }
                    v.Phase = ActionPhase.Performing;
                    break;
                case ActionType.PlayMusic:
                    v.ActionDuration = Mathf.Lerp(28f, 55f, (float)_rng.NextDouble());
                    v.HasLookAt = true;
                    v.LookAt = c.Camp;
                    break;
                case ActionType.Work:
                    var n = c.GetNode(ch.NodeId);
                    if (n == null) { ToIdle(v); return; }
                    n.Workers++;
                    v.WorkType = n.Type;
                    break;
                case ActionType.Build:
                    var site = c.GetBuilding(ch.BuildingId);
                    if (site == null) { ToIdle(v); return; }
                    site.Builders++;
                    v.TargetBuildingId = site.Id;
                    v.BuildStep = site.WoodNeeded > 0.01f ? 0 : 2;
                    v.WorkType = ResourceType.Wood;
                    break;
                case ActionType.Heal:
                    v.PartnerId = ch.PartnerId;
                    break;
                case ActionType.Hunt:
                case ActionType.Tame:
                case ActionType.Fight:
                {
                    var an = c.GetAnimal(ch.AnimalId);
                    if (an == null || !an.Alive) { ToIdle(v); return; }
                    if (ch.Type == ActionType.Tame)
                    {
                        if (an.Tame || (an.TamerId >= 0 && an.TamerId != v.Id)) { ToIdle(v); return; }
                        an.TamerId = v.Id;
                    }
                    _jobs[v.Id] = new AnimalJob { AnimalId = an.Id, Started = c.NowMinutes, Timer = 0f };
                    break;
                }
                case ActionType.Herd:
                    _jobs[v.Id] = new AnimalJob { Started = c.NowMinutes, Duration = Mathf.Lerp(90f, 160f, (float)_rng.NextDouble()) };
                    break;
                case ActionType.Socialize:
                    var p = c.GetVillager(ch.PartnerId);
                    if (p == null || !p.Alive || p == v || p.Carried || p.Possessed) { ToIdle(v); return; }
                    Release(p, c);
                    Vector3 meet = Vector3.Slerp(v.Position, p.Position, 0.5f).normalized;
                    if (_planet.IsWater(meet)) meet = p.Position;
                    float duration = Mathf.Lerp(25f, 50f, (float)_rng.NextDouble());
                    Engage(v, p, meet, duration);
                    Engage(p, v, meet, duration);
                    SocialUtil.CountMeeting(v, p);
                    break;
            }
            if (ch.Type == ActionType.Study && ch.BuildingId >= 0) v.TargetBuildingId = ch.BuildingId;   // Fix pack 6B: a lesson at the school
            if (v.Phase == ActionPhase.Moving && SphericalMath.ArcDistance(v.Position, v.Destination, _planet.Radius) < 0.65f)
                v.Phase = ActionPhase.Performing;
        }

        void Engage(VillagerData a, VillagerData b, Vector3 meet, float duration)
        {
            a.Action = ActionType.Socialize;
            a.Phase = ActionPhase.Moving;
            a.PartnerId = b.Id;
            a.TargetNodeId = -1;
            a.TargetBuildingId = -1;
            a.Delivering = false;
            a.ActionMinutes = 0f;
            a.ActionDuration = duration;
            a.HasLookAt = false;
            a.Destination = SphericalMath.MoveTowards(meet, a.Position, 0.7f / _planet.Radius);
        }

        void Release(VillagerData v, IVillageContext c)
        {
            if (v.Action == ActionType.Work && v.TargetNodeId >= 0 && !v.Delivering)
            {
                var n = c.GetNode(v.TargetNodeId);
                if (n != null) n.Workers = Mathf.Max(0, n.Workers - 1);
            }
            if (v.Action == ActionType.Build && v.TargetBuildingId >= 0)
            {
                var b = c.GetBuilding(v.TargetBuildingId);
                if (b != null)
                {
                    b.Builders = Mathf.Max(0, b.Builders - 1);
                    if (v.BuildStep == 1 && v.CarryAmount > 0f && b.UnderConstruction) b.WoodDelivered += v.CarryAmount; // drops the wood at the site
                    else if (v.CarryAmount > 0f) c.Stock.AddCarry(v.CarryType, v.CarryAmount, v.CarryCrop);
                    v.CarryAmount = 0f;
                }
            }
            // Goods in hand are not lost when plans change: they are put on the common stock.
            if (v.CarryAmount > 0f) { c.Stock.AddCarry(v.CarryType, v.CarryAmount, v.CarryCrop); v.CarryAmount = 0f; }
            if (_jobs.TryGetValue(v.Id, out var job))
            {
                if (job.Meat > 0f) c.Stock.Meat += job.Meat;   // the hunter's catch goes to the stock
                if (job.AnimalId >= 0)
                {
                    var an = c.GetAnimal(job.AnimalId);
                    if (an != null && an.TamerId == v.Id) an.TamerId = -1;
                }
                _jobs.Remove(v.Id);
            }
            if (v.Action == ActionType.Work || v.Action == ActionType.Build) { v.TargetNodeId = -1; v.TargetBuildingId = -1; }
            if (v.Action == ActionType.Socialize && v.PartnerId >= 0)
            {
                var p = c.GetVillager(v.PartnerId);
                v.PartnerId = -1;
                if (p != null && p.PartnerId == v.Id) { p.PartnerId = -1; ToIdle(p); }
            }
        }

        static void ToIdle(VillagerData v)
        {
            v.Action = ActionType.Idle;
            v.Phase = ActionPhase.Performing;
            v.ActionMinutes = 0f;
            v.ActionDuration = 3f;
            v.Destination = v.Position;
            v.TargetNodeId = -1;
            v.TargetBuildingId = -1;
            v.PartnerId = -1;
            v.Delivering = false;
            v.HasLookAt = false;
        }

        void Finish(VillagerData v, IVillageContext c)
        {
            Release(v, c);
            ToIdle(v);
        }

        // ---------- execution ----------

        bool Execute(VillagerData v, IVillageContext c, SpeciesDefinition sp, float minutes)
        {
            if (v.Phase == ActionPhase.Moving && !v.Delivering && IsAnimalAction(v.Action))
            {
                int track = TrackAnimal(v, c);
                if (track == 1) return true;
            }
            if (v.Phase == ActionPhase.Moving)
            {
                // Stage 68: horses NEVER appear out of nowhere! Villagers can ride ONLY if the settlement actually tamed horses,
                // capped to the settlement's real tame horse count (tamed by «Коневод» / HorseTamer)!
                if (!v.Possessed)
                {
                    bool eligibleRide = sp.StageOf(v.AgeYears) == LifeStage.Adult && !v.InArms && !v.Carried &&
                                        c.KnowsTech(VillageLife.Technologies.TechId.HorseRiding) &&
                                        (v.Action == ActionType.Explore || v.Action == ActionType.Hunt || v.Profession == Profession.HorseTamer || Dist(v.Position, v.Destination) > 15f);
                    if (eligibleRide)
                    {
                        if (!v.Mounted67)
                        {
                            int tameHorses = AnimalManager.Instance != null ? AnimalManager.Instance.CountTameHorses68(v.SettlementId) : 0;
                            if (tameHorses > 0)
                            {
                                int alreadyMounted = 0;
                                var rt68 = VillageLife.Core.GameRoot.Instance?.SettlementSystem?.GetRuntime(v.SettlementId);
                                if (rt68 != null)
                                    for (int ri = 0; ri < rt68.Residents.Count; ri++)
                                        if (rt68.Residents[ri] != null && rt68.Residents[ri].Alive && rt68.Residents[ri].Mounted67) alreadyMounted++;
                                if (alreadyMounted < tameHorses) v.Mounted67 = true;
                            }
                        }
                    }
                    else v.Mounted67 = false;
                }
                float speed = sp.WalkSpeed * SpeedFactor(v, sp) * v.WalkSpeedFactor61() * (v.Mounted67 ? 1.65f : 1f) * (v.Action == ActionType.Flee ? 1.7f : 1f) *
                              (v.Action == ActionType.Fight ? 1.5f : 1f) * (v.Action == ActionType.Tame && NearTarget(v, c, 8f) ? 0.4f : 1f) *
                              (v.Action == ActionType.Play ? 1.3f : 1f) * (v.Need(NeedType.Rest) < 15f ? 0.7f : 1f) *
                              (c.IsRaining ? 0.9f : 1f);
                var r = Move(v, speed * minutes);
                if (r == MoveResult.Blocked)
                {
                    if (Pathfinder.ReachableGoal != null)
                        v.Position = Pathfinder.ReachableGoal(v, v.Position);
                    // Fix pack 6B / Stage 68: a blocked drinker or eater satisfies their survival need in place instead of re-picking the blocked path forever
                    if (v.Action == ActionType.Drink) { v.Phase = ActionPhase.Performing; v.ActionMinutes = 0f; return false; }
                    if (v.Action == ActionType.Eat && (NearStock30(v, c) || (v.TargetNodeId < 0 && c.Stock.Food >= 1f))) { v.Phase = ActionPhase.Performing; v.ActionMinutes = 0f; return false; }
                    // Stage 32 / Stage 68: blocked on an action that can be performed where the villager stands
                    if (DoesInPlace32(v.Action))
                    {
                        v.Phase = ActionPhase.Performing;
                        v.ActionMinutes = 0f;
                        return OnArrive(v, c);
                    }
                    return true;
                }
                if (r == MoveResult.Moving)
                {
                    // Stage 30: a hungry walker already at the store does not have to fight its way to its exact spot
                    if (v.Action == ActionType.Eat && v.Need(NeedType.Food) < UrgentFood && NearStock30(v, c, 2.5f)) { v.Phase = ActionPhase.Performing; v.ActionMinutes = 0f; }
                    return false;
                }
                v.Phase = ActionPhase.Performing;
                v.ActionMinutes = 0f;
                return OnArrive(v, c);
            }
            v.ActionMinutes += minutes;
            if (v.Phase != ActionPhase.Moving && !v.Possessed && v.Mounted67) v.Mounted67 = false;
            return Perform(v, c, sp, minutes);
        }

        /// <summary>Stage 24: the nearest dry ground (or a deck) within 80 units, else the point itself.</summary>
        Vector3 NearestShore(Vector3 from)
        {
            if (!_planet.IsWater(from)) return from;
            SphericalMath.TangentBasis(from, out var t1, out var t2);
            for (float r = 1.5f; r <= 80f; r += 1.5f)
                for (int k = 0; k < 24; k++)
                {
                    float a = k * Mathf.PI * 2f / 24f;
                    Vector3 d = SphericalMath.Rotate(from, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / _planet.Radius);
                    if (!_planet.IsWater(d)) return d;
                }
            return from;
        }

        /// <summary>Stage 35: the nearest dry point (land, a deck or a pier) within maxDistance of a point in the water
        /// (the point itself when none is found).</summary>
        Vector3 NearestDry35(Vector3 at, float maxDistance)
        {
            Vector3 up = at.normalized;
            if (!_planet.IsWater(up)) return at;
            SphericalMath.TangentBasis(up, out var t1, out var t2);
            for (float r = 0.6f; r <= maxDistance; r += 0.6f)
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI * 2f / 16f;
                    Vector3 d = SphericalMath.Rotate(up, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / _planet.Radius);
                    if (!_planet.IsWater(d)) return d;
                }
            return at;
        }

        /// <summary>Stage 35: the step straight on would go into the water (the walker is at the edge of a pier, a deck or a
        /// footbridge): a step turned 25..105 degrees to either side that stays dry, so the walker follows the edge round
        /// to the way on (the path grid may miss a narrow pier). The position itself when every way is water.</summary>
        Vector3 SlideAlongEdge35(Vector3 position, Vector3 waypoint, float maxAngle)
        {
            Vector3 up = position.normalized;
            SphericalMath.TangentBasis(up, out var t1, out _);
            Vector3 want = SphericalMath.ProjectTangent(waypoint - up, up, t1).normalized;
            float[] turns = { 25f, -25f, 50f, -50f, 75f, -75f, 105f, -105f };
            for (int i = 0; i < turns.Length; i++)
            {
                Vector3 d = Quaternion.AngleAxis(turns[i], up) * want;
                Vector3 step = SphericalMath.Rotate(up, d, maxAngle);
                if (!_planet.IsWater(step)) return step;
            }
            return position;
        }

        MoveResult Move(VillagerData v, float distance)
        {
            // Stage 24: people never walk into the water by themselves, but whoever is in it swims (slower, tiring)
            bool swimming = _planet.IsWater(v.Position);
            if (_planet.IsWater(v.Destination))
            {
                if (!swimming && v.Action != ActionType.Drink)
                {
                    // Stage 35 (report «застряють на краю пристані»): a goal just off a deck or a pier (a stroll, a meal ring,
                    // a talk round the square of a village on stilts) moves to the nearest dry place instead of stopping the walker
                    Vector3 dry = NearestDry35(v.Destination, 7f);
                    if (_planet.IsWater(dry)) return MoveResult.Blocked;
                    v.Destination = dry;
                }
                if (swimming) v.Destination = NearestShore(v.Position);
            }
            if (swimming)
            {
                distance *= 0.55f;
                v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) - distance * 0.4f);
            }
            // Fix pack 5: a goal on the rails of a fence moves just off them (it could never be reached)
            if (Pathfinder.ReachableGoal != null && !swimming) v.Destination = Pathfinder.ReachableGoal(v, v.Destination);
            float maxAngle = distance / _planet.Radius;
            if (SphericalMath.AngleRad(v.Position, v.Destination) <= maxAngle)
            {
                v.Position = v.Destination;
                if (_walks.TryGetValue(v.Id, out var done)) { done.Anchor = v.Position; done.Tried = 0f; done.Level = 0; }   // Fix pack 5
                return MoveResult.Arrived;
            }
            if (v.Action == ActionType.Drink && SphericalMath.ArcDistance(v.Position, v.Destination, _planet.Radius) <= 2.8f)
            {
                return MoveResult.Arrived;
            }
            _nearArrive32 = false;
            if (WatchWalk(v, distance)) return MoveResult.Blocked;   // Fix pack 5: stuck for long: give the action up
            if (_nearArrive32) return MoveResult.Arrived;            // Stage 32: a step from the goal and pushed back: it is there
            Vector3 waypoint = Pathfinder.Steer(v, _planet.Radius);   // Stage 19: round houses and trees, not through them
            Vector3 next = SphericalMath.MoveTowards(v.Position, waypoint, maxAngle);
            if (CrowdAvoidance.Resolver != null)
            {
                Vector3 steered = CrowdAvoidance.Resolver(v, v.Position, next);   // Stage 12: people and walls block the way
                if (!_planet.IsWater(steered) || swimming) next = steered;
            }
            if (_planet.IsWater(next) && !swimming)
            {
                if (v.Action == ActionType.Drink) return MoveResult.Arrived;
                next = SlideAlongEdge35(v.Position, waypoint, maxAngle);   // Stage 35: along the edge of the pier, not into it
                if (_planet.IsWater(next)) return MoveResult.Blocked;
            }
            v.Position = next;
            return MoveResult.Moving;
        }

        /// <summary>Fix pack 5: counts a step of a walk; true when the walker has been stuck so long that it gives the action up.</summary>
        bool WatchWalk(VillagerData v, float distance)
        {
            if (!_walks.TryGetValue(v.Id, out var w)) _walks[v.Id] = w = new WalkWatch { Anchor = v.Position, Dest = v.Destination };
            // Stage 31: a new destination (a new action or a new target) starts a new watch
            if (Dist(v.Destination, w.Dest) > 3f) { w.Dest = v.Destination; w.Best = float.MaxValue; w.TriedNear = 0f; w.Tried = 0f; w.Level = 0; w.Anchor = v.Position; }
            bool chasing = IsAnimalAction(v.Action);
            if (!chasing)
            {
                float left = Dist(v.Position, v.Destination);
                if (left < w.Best - StuckProgress || w.Best == float.MaxValue) { w.Best = left; w.TriedNear = 0f; w.Level = 0; w.Anchor = v.Position; w.Tried = 0f; return false; }
                w.TriedNear += distance;
                if (left < 1.5f && w.TriedNear >= 3f) { w.TriedNear = 0f; _nearArrive32 = true; return false; }   // Stage 32
                if (w.TriedNear < StuckWalkNear31) return false;
                w.TriedNear = 0f;
                w.Level++;
                Pathfinder.Forget(v.Id);   // level 1 and up: a fresh route (through the gate)
                Pathfinder.Stuck?.Invoke(v, w.Level);
                return w.Level >= StuckGiveUp;
            }
            if (Dist(v.Position, w.Anchor) > StuckProgress) { w.Anchor = v.Position; w.Tried = 0f; w.Level = 0; return false; }
            w.Tried += distance;
            if (w.Tried < StuckWalk) return false;
            w.Tried = 0f;
            w.Level++;
            Pathfinder.Forget(v.Id);   // level 1 and up: a fresh route (through the gate)
            Pathfinder.Stuck?.Invoke(v, w.Level);
            return w.Level >= StuckGiveUp;
        }

        /// <summary>Stage 30: an eater from the stock (no food node) within reach of the store door / the campfire stock.</summary>
        bool NearStock30(VillagerData v, IVillageContext c, float reach = 5.5f)
        {
            if (v.TargetNodeId >= 0 && c.GetNode(v.TargetNodeId) != null) return false;   // eats from a bush or the fish, not from the store
            if (c.Stock.Food < 1f) return false;
            return SphericalMath.ArcDistance(v.Position, c.StockPoint(v.Position), _planet.Radius) < reach;
        }

        /// <summary>Fix pack 6B: close enough to the village water (its spring / well, or any water edge) to drink.</summary>
        bool NearDrinkingWater6B(VillagerData v, IVillageContext c)
        {
            var n = c.GetNode(v.TargetNodeId);
            if (n != null && SphericalMath.ArcDistance(v.Position, n.Position, _planet.Radius) < 4f) return true;
            return ShoreUtil.NearestWater(_planet, v.Position, 2.5f, out _, out _);
        }

        /// <summary>
        /// Fix pack 6B: a lesson at the school (Study with TargetBuildingId = the school). Pupils add a little knowledge and
        /// practise a skill (x1.6 with a scholar teaching next to the school); a teaching scholar adds more than by the fire.
        /// Returns false when this is no lesson (an adult whose school is gone studies by the fire as before).
        /// </summary>
        bool PerformSchool6B(VillagerData v, IVillageContext c, SpeciesDefinition sp, float minutes, out bool done)
        {
            done = true;
            var stage = sp.StageOf(v.AgeYears);
            var school = c.GetBuilding(v.TargetBuildingId);
            if (school == null || school.Type != BuildingType.School || !school.Usable || school.Burned)
            {
                v.TargetBuildingId = -1;
                return stage < LifeStage.Adult;   // the pupils go home
            }
            float hours = minutes / 60f;
            v.HasLookAt = true;
            v.LookAt = school.Position;
            if (stage >= LifeStage.Adult)
            {
                c.AddResearch(hours * (0.5f + v.Traits.Intelligence) * 1.8f);   // teaching (a scholar by the fire: x1.6)
                done = v.ActionMinutes > 150f || !c.IsSchoolHours(v.Position) || v.Need(NeedType.Rest) < 20f;
                return true;
            }
            float teacher = c.TeachersNear(school.Position, BuildingCatalog.Footprint(school.Type) + 5f) > 0 ? 1.6f : 1f;
            c.AddResearch(hours * (0.12f + 0.18f * v.Traits.Intelligence) * teacher);
            v.AddXp((SkillType)((v.Id + (int)(c.NowMinutes / 60.0)) % SkillInfo.Count), hours * 0.5f * teacher);
            v.SetNeed(NeedType.Social, v.Need(NeedType.Social) + minutes * 0.08f);
            done = v.ActionMinutes > 180f || !c.IsSchoolHours(v.Position) || v.Need(NeedType.Rest) < 20f || HasUrgentNeed(v);
            return true;
        }

        bool OnArrive(VillagerData v, IVillageContext c)
        {
            if (v.Delivering)
            {
                if (v.CarryAmount > 0f) c.Stock.AddCarry(v.CarryType, v.CarryAmount, v.CarryCrop);
                v.CarryAmount = 0f;
                if (_jobs.TryGetValue(v.Id, out var hj) && hj.Meat > 0f) { c.Stock.Meat += hj.Meat; hj.Meat = 0f; }
                if (v.Task.Active && v.Task.NodeId >= 0)
                {
                    var tn = c.GetNode(v.Task.NodeId);
                    if (tn == null || !tn.Available) { v.Task.Active = false; TaskCompleted?.Invoke(v); }
                }
                return true;
            }
            switch (v.Action)
            {
                case ActionType.Wander:
                case ActionType.MoveOrder:
                case ActionType.Flee:
                case ActionType.Play:
                    return true;
                case ActionType.Explore:
                    c.OnExplored(v, v.Position);
                    return true;
                case ActionType.Build:
                    return BuildStepArrive(v, c);
            }
            return false;
        }

        /// <summary>Builder logistics: fetch wood at the stock, carry it to the site, then construct.</summary>
        bool BuildStepArrive(VillagerData v, IVillageContext c)
        {
            var site = c.GetBuilding(v.TargetBuildingId);
            if (site == null || !site.UnderConstruction) return true;
            if (v.BuildStep == 0)
            {
                float take = c.Stock.TakeWood(Mathf.Min(4f, Mathf.Ceil(site.WoodNeeded)));
                if (take < 1f) return true;
                v.CarryType = ResourceType.Wood;
                v.CarryAmount = take;
                v.BuildStep = 1;
                v.Phase = ActionPhase.Moving;
                v.Destination = _scorer.BuildSpot(site, v.Id);
                return false;
            }
            if (v.BuildStep == 1)
            {
                site.WoodDelivered += v.CarryAmount;
                v.CarryAmount = 0f;
                if (site.WoodNeeded > 0.01f) return true; // fetch more (re-decided right away)
                v.BuildStep = 2;
            }
            return false;
        }

        bool Perform(VillagerData v, IVillageContext c, SpeciesDefinition sp, float minutes)
        {
            switch (v.Action)
            {
                case ActionType.Idle:
                    return v.ActionMinutes >= v.ActionDuration;
                case ActionType.Rest:   // an ordered rest lasts at least half an hour
                    return (v.Need(NeedType.Rest) >= 95f && !(IsOrdered(v, c) && v.ActionMinutes < 30f)) || v.ActionMinutes > 120f;
                case ActionType.Sleep:  // sent home: stays in at least 45 minutes
                    return (v.Need(NeedType.Sleep) >= 99f && !WorkShifts.IsRestTime(v, c) && !(IsOrdered(v, c) && v.ActionMinutes < 45f)) || v.ActionMinutes > 840f;   // fix pack: shifts
                case ActionType.Drink:
                    { var wn33 = c.GetNode(v.TargetNodeId); if (wn33 != null) { v.HasLookAt = true; v.LookAt = wn33.Position; } }   // Stage 33: faces the well / the water
                    if (v.ActionMinutes < 8f) return false;
                    v.SetNeed(NeedType.Water, 100f);
                    return true;
                case ActionType.Eat:
                    return PerformEat(v, c);
                case ActionType.Socialize:
                    return PerformSocial(v, c, minutes);
                case ActionType.Work:
                    return PerformWork(v, c, sp);
                case ActionType.Build:
                    return PerformBuild(v, c, sp, minutes);
                case ActionType.Study:
                    if (v.TargetBuildingId >= 0 && PerformSchool6B(v, c, sp, minutes, out bool schoolDone)) return schoolDone;   // Fix pack 6B
                    c.AddResearch(minutes / 60f * (0.5f + v.Traits.Intelligence) * (v.Profession == Profession.Scholar ? 1.6f : 0.8f));
                    v.HasLookAt = true;
                    v.LookAt = c.Camp;
                    return v.ActionMinutes > 100f || v.Need(NeedType.Rest) < 20f;
                case ActionType.Heal:
                    return PerformHeal(v, c);
                case ActionType.Celebrate:
                    v.SetNeed(NeedType.Social, v.Need(NeedType.Social) + minutes * 0.6f);
                    v.Happiness = Mathf.Min(100f, v.Happiness + minutes * 0.15f);
                    v.HasLookAt = true;
                    v.LookAt = c.Camp;
                    if (!c.IsFestival) return !IsOrdered(v, c) || v.ActionMinutes > 60f;   // ordered: a small feast of its own
                    return v.ActionMinutes > 120f;
                case ActionType.Hunt:
                    return PerformHunt(v, c, minutes);
                case ActionType.Tame:
                    return PerformTame(v, c, minutes);
                case ActionType.Herd:
                    return PerformHerd(v, c);
                case ActionType.Fight:
                    return PerformFight(v, c, minutes);
                case ActionType.Pray:
                    v.HasLookAt = true;
                    v.LookAt = c.Camp;
                    c.OnPrayed(v, minutes);
                    v.SetNeed(NeedType.Safety, v.Need(NeedType.Safety) + minutes * 0.3f);
                    if (!c.HasOpenPrayer && !c.UnderAttack) return !IsOrdered(v, c) || v.ActionMinutes > 30f;
                    return v.ActionMinutes > 45f;
                case ActionType.PlayMusic:
                    v.HasLookAt = true;
                    v.LookAt = c.Camp;
                    v.SetNeed(NeedType.Social, v.Need(NeedType.Social) + minutes * 0.55f);
                    v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) + minutes * 0.20f);
                    v.Happiness = Mathf.Min(100f, v.Happiness + minutes * 0.22f);
                    return v.ActionMinutes >= v.ActionDuration || v.Need(NeedType.Sleep) < 20f;
                default:
                    return true;
            }
        }

        // ---------- Stage 7: animals ----------

        float Dist(Vector3 a, Vector3 b) => SphericalMath.ArcDistance(a, b, _planet.Radius);

        bool NearTarget(VillagerData v, IVillageContext c, float range)
        {
            if (!_jobs.TryGetValue(v.Id, out var job)) return false;
            var a = c.GetAnimal(job.AnimalId);
            return a != null && Dist(v.Position, a.Position) < range;
        }

        static float MaxMinutes(ActionType t) => t == ActionType.Hunt ? 180f : t == ActionType.Tame ? 150f : 90f;

        /// <summary>Follows a moving animal while walking to it. Returns 1 when the action is over.</summary>
        int TrackAnimal(VillagerData v, IVillageContext c)
        {
            if (!_jobs.TryGetValue(v.Id, out var job)) return 1;
            var a = c.GetAnimal(job.AnimalId);
            bool gone = a == null || !a.Alive || (a.Tame && v.Action != ActionType.Fight) || (v.Action == ActionType.Fight && a.Tame);
            if (gone || c.NowMinutes - job.Started > MaxMinutes(v.Action))
            {
                if (job.Meat > 0f) { StartAnimalDelivery(v, c); return 0; }
                return 1;
            }
            float gap = v.Action == ActionType.Hunt ? UtilityScorer.HuntRange - 1f : v.Action == ActionType.Tame ? UtilityScorer.TameGap : UtilityScorer.FightGap;
            v.Destination = _scorer.Approach(a.Position, v.Position, gap);
            if (_planet.IsWater(v.Destination)) v.Destination = v.Position;
            return 0;
        }

        bool StartAnimalDelivery(VillagerData v, IVillageContext c)
        {
            v.Delivering = true;
            v.HasLookAt = false;
            v.Phase = ActionPhase.Moving;
            v.Destination = _scorer.AroundPoint(c.StockPoint(v.Position), 1.4f + (v.Id % 3) * 0.5f, v.Id + 7);
            return false;
        }

        /// <summary>Hunter: keeps within spear range of the prey and throws every few minutes; the catch is carried
        /// to the stock as meat.</summary>
        bool PerformHunt(VillagerData v, IVillageContext c, float minutes)
        {
            if (!_jobs.TryGetValue(v.Id, out var job)) return true;
            var a = c.GetAnimal(job.AnimalId);
            if (a == null || !a.Alive || a.Tame) return job.Meat > 0f ? StartAnimalDelivery(v, c) : true;
            if (c.NowMinutes - job.Started > MaxMinutes(ActionType.Hunt) || v.Health < 30f) return true;
            float d = Dist(v.Position, a.Position);
            v.LookAt = a.Position;
            v.HasLookAt = true;
            if (d > UtilityScorer.HuntRange * 1.3f)
            {
                v.Phase = ActionPhase.Moving;
                v.Destination = _scorer.Approach(a.Position, v.Position, UtilityScorer.HuntRange - 1f);
                return false;
            }
            job.Timer -= minutes;
            if (job.Timer > 0f) return false;
            job.Timer = 2.5f;
            bool hunter = v.Profession == Profession.Hunter;
            bool tech = c.KnowsTech(TechId.Hunting);
            float chance = 0.35f + (hunter ? 0.25f : 0f) + 0.15f * v.Traits.Bravery + (tech ? 0.1f : 0f) - (d > UtilityScorer.HuntRange * 0.85f ? 0.1f : 0f);
            if (_rng.NextDouble() >= chance) return false;
            float dmg = Mathf.Lerp(22f, 40f, (float)_rng.NextDouble()) * (hunter ? 1.4f : 1f) * (tech ? 1.2f : 1f);
            float meat = a.Info.Meat * (hunter ? 1.2f : 1f);
            if (!c.DamageAnimal(v, a, dmg)) return false;
            job.Meat += meat;
            v.WorkUnitsDone++;
            v.AddXp(SkillType.Gathering, 0.5f);
            return StartAnimalDelivery(v, c);
        }

        /// <summary>Tamer: approaches slowly, then tries every few minutes; success depends on friendliness,
        /// intelligence, profession and the kind. Too many failures startle the animal.</summary>
        bool PerformTame(VillagerData v, IVillageContext c, float minutes)
        {
            if (!_jobs.TryGetValue(v.Id, out var job)) return true;
            var a = c.GetAnimal(job.AnimalId);
            if (a == null || !a.Alive || a.Tame) return true;
            if (a.TamerId >= 0 && a.TamerId != v.Id) return true;
            a.TamerId = v.Id;
            if (c.NowMinutes - job.Started > MaxMinutes(ActionType.Tame) || v.Health < 30f) return true;
            float d = Dist(v.Position, a.Position);
            v.LookAt = a.Position;
            v.HasLookAt = true;
            if (d > UtilityScorer.TameGap + 1.2f)
            {
                v.Phase = ActionPhase.Moving;
                v.Destination = _scorer.Approach(a.Position, v.Position, UtilityScorer.TameGap);
                return false;
            }
            job.Timer -= minutes;
            if (job.Timer > 0f) return false;
            job.Timer = 6f;
            job.Attempts++;
            var info = a.Info;
            float chance = 0.10f + 0.22f * v.Traits.Friendliness + 0.08f * v.Traits.Intelligence +
                           (v.Profession == Profession.HorseTamer ? 0.24f : v.Profession == Profession.Herder ? 0.18f : v.Profession == Profession.Hunter ? 0.05f : 0f) +
                           info.TameEase + (c.KnowsTech(TechId.Herding) ? 0.05f : 0f) + a.TameProgress * 0.3f;
            if (_rng.NextDouble() < chance)
            {
                if (c.TameAnimal(v, a)) v.Happiness = Mathf.Min(100f, v.Happiness + 8f);
                return true;
            }
            a.TameProgress = Mathf.Min(1f, a.TameProgress + 0.1f);
            if (job.Attempts >= 5)
            {
                a.TamerId = -1;
                c.DamageAnimal(v, a, 0.01f);   // startled: prey runs off, a wolf may turn on the tamer
                return true;
            }
            return false;
        }

        /// <summary>Herder: walks with the tame animals around the pen (they follow), then collects milk, eggs and
        /// wool into the stock.</summary>
        bool PerformHerd(VillagerData v, IVillageContext c)
        {
            if (!_jobs.TryGetValue(v.Id, out var job)) return true;
            if (c.TameAnimalCount == 0) return true;
            v.HasLookAt = false;
            if (c.NowMinutes - job.Started > job.Duration || v.Need(NeedType.Rest) < 15f)
            {
                c.CollectAnimalProduce();
                return true;
            }
            if (v.ActionMinutes > 8f + (v.Id % 5))
            {
                v.Phase = ActionPhase.Moving;
                v.Destination = _scorer.RandomAround(c.PenPoint, 5f, 16f);
                v.ActionMinutes = 0f;
            }
            return false;
        }

        /// <summary>Fighter: closes in on a predator attacking the village and strikes; hunters hit harder.</summary>
        bool PerformFight(VillagerData v, IVillageContext c, float minutes)
        {
            if (!_jobs.TryGetValue(v.Id, out var job)) return true;
            var a = c.GetAnimal(job.AnimalId);
            if (a == null || !a.Alive || a.Tame) return true;
            if (c.NowMinutes - job.Started > MaxMinutes(ActionType.Fight) || v.Health < 25f) return true;
            float d = Dist(v.Position, a.Position);
            v.LookAt = a.Position;
            v.HasLookAt = true;
            if (d > UtilityScorer.FightGap + 1.1f)
            {
                v.Phase = ActionPhase.Moving;
                v.Destination = _scorer.Approach(a.Position, v.Position, UtilityScorer.FightGap);
                return false;
            }
            job.Timer -= minutes;
            if (job.Timer > 0f) return false;
            job.Timer = 1.5f;
            bool hunter = v.Profession == Profession.Hunter;
            if (_rng.NextDouble() >= 0.45f + 0.2f * v.Traits.Bravery + (hunter ? 0.2f : 0f)) return false;
            float dmg = Mathf.Lerp(10f, 20f, (float)_rng.NextDouble()) * (hunter ? 1.5f : 1f) * (c.KnowsTech(TechId.Hunting) ? 1.2f : 1f) * (0.8f + 0.4f * v.Traits.Aggression);
            float meat = a.Info.Meat * 0.5f;
            if (!c.DamageAnimal(v, a, dmg)) return false;
            job.Meat += meat;
            v.Happiness = Mathf.Min(100f, v.Happiness + 10f);
            v.SetNeed(NeedType.Safety, v.Need(NeedType.Safety) + 20f);
            return true;
        }

        bool PerformEat(VillagerData v, IVillageContext c)
        {
            var node = v.TargetNodeId >= 0 ? c.GetNode(v.TargetNodeId) : null;
            if (node != null)
            {
                if (!node.Available) return true;
                v.LookAt = node.Position;
                v.HasLookAt = true;
            }
            float duration = node != null && node.Type == ResourceType.Fish ? 45f : 15f;
            if (v.ActionMinutes < duration) return false;
            if (node != null) { if (node.TakeUnit()) AddFood(v, node.Type, 1f); }
            else if (c.Stock.TakeFood(out var type)) AddFood(v, type, c.FoodBonus);
            return true;
        }

        static void AddFood(VillagerData v, ResourceType type, float bonus) => v.SetNeed(NeedType.Food, v.Need(NeedType.Food) + ResourceInfo.FoodValue(type) * bonus);

        bool PerformHeal(VillagerData v, IVillageContext c)
        {
            var p = c.GetVillager(v.PartnerId);
            if (p == null || !p.Alive || !p.Sick) return true;
            v.LookAt = p.Position;
            v.HasLookAt = true;
            if (v.ActionMinutes < 40f) return false;
            p.SickHours = Mathf.Max(0f, p.SickHours - 24f);
            p.Health = Mathf.Min(100f, p.Health + 15f);
            if (_rng.NextDouble() < (v.Profession == Profession.Healer ? 0.75 : 0.35)) p.Sick = false;
            // Stage 26: nursing teaches both: the nurse learns the herbs, the patient watches and learns to treat himself
            v.HealingXp += 0.6f * (0.6f + 0.8f * (v.Traits != null ? v.Traits.LearningAptitude : 0.5f));
            p.HealingXp += (v.Profession == Profession.Healer ? 0.5f : 0.25f) * (0.6f + 0.8f * (p.Traits != null ? p.Traits.LearningAptitude : 0.5f));
            p.TreatedUntil = System.Math.Max(p.TreatedUntil, c.NowMinutes + 8 * 60);
            SocialUtil.Change(v, p, 8f);
            Karma.Good(v, p.Sick ? 1 : 2, (p.Sick ? "доглядав(ла) хворого " : "вилікував(ла) ") + p.FirstName);   // Stage 23
            return true;
        }

        bool PerformSocial(VillagerData v, IVillageContext c, float minutes)
        {
            var p = c.GetVillager(v.PartnerId);
            if (p == null || !p.Alive || p.PartnerId != v.Id || p.Carried) return true;
            v.LookAt = p.Position;
            v.HasLookAt = true;
            if (p.Phase == ActionPhase.Performing && v.Id < p.Id) SocialUtil.Interact(v, p, minutes, _rng);
            return v.ActionMinutes >= v.ActionDuration;
        }

        float Ability(VillagerData v, IVillageContext c, SpeciesDefinition sp, SkillType skill)
        {
            var stage = sp.StageOf(v.AgeYears);
            float a = (0.8f + 0.4f * v.Traits.Diligence) * (stage == LifeStage.Elder ? 0.8f : stage == LifeStage.Teen ? 0.85f : 1f);
            a *= SkillInfo.SpeedFactor(v.SkillLevel(skill));
            if (c.IsRaining) a *= 0.85f;
            if (c.NowMinutes < v.InspiredUntil) a *= 1.8f;
            a *= VillageLife.God.WrathState.WorkFactor(c.SettlementId, c.NowMinutes);
            if (v.Sick) a *= 0.5f;
            a *= v.WorkSpeedFactor61();   // Stage 90: wire arm/eye injuries & prosthetics into work speed
            return a * c.WorkBonus(skill);
        }

        bool PerformWork(VillagerData v, IVillageContext c, SpeciesDefinition sp)
        {
            var n = c.GetNode(v.TargetNodeId);
            if (n == null || !n.Available) return v.CarryAmount > 0f ? StartDelivery(v, c, n) : true;
            var def = ProfessionCatalog.ForResource(n.Type);
            if (def == null) return true;
            v.LookAt = n.Position;
            v.HasLookAt = true;
            var skill = SkillInfo.ForResource(n.Type);
            float perUnit = def.MinutesPerUnit / Ability(v, c, sp, skill);
            if (v.ActionMinutes < perUnit) return false;
            v.ActionMinutes -= perUnit;
            if (n.TakeUnit())
            {
                if (v.CarryAmount > 0f && (v.CarryType != n.Type || v.CarryCrop != n.Crop)) v.CarryAmount = 0f;
                v.CarryType = n.Type;
                v.CarryCrop = n.Crop;   // Stage 18: wheat, potatoes... from a field
                v.CarryAmount += 1f;
                v.WorkUnitsDone++;
                v.AddXp(skill, 1f);
            }
            if (v.CarryAmount >= def.CarryCapacity || !n.Available) return StartDelivery(v, c, n);
            return false;
        }

        bool PerformBuild(VillagerData v, IVillageContext c, SpeciesDefinition sp, float minutes)
        {
            var site = c.GetBuilding(v.TargetBuildingId);
            if (site == null || !site.UnderConstruction) return true;
            if (v.BuildStep < 2) return BuildStepArrive(v, c);
            if (site.WoodNeeded > 0.01f) return true;
            v.LookAt = site.Position;
            v.HasLookAt = true;
            if (site.Blockers <= 0) site.WorkDone += minutes * Ability(v, c, sp, SkillType.Building);   // Stage 24: first the site is cleared
            v.AddXp(SkillType.Building, minutes / 30f);
            if (site.WorkDone >= site.WorkRequired)
            {
                site.Level = site.TargetLevel;
                site.WorkDone = 0f;
                site.WoodDelivered = 0f;
                if (v.Task.Active && v.Task.BuildingId == site.Id) v.Task.Active = false;
                BuildingCompleted?.Invoke(site, v);
                return true;
            }
            return v.ActionMinutes > 150f;
        }

        bool StartDelivery(VillagerData v, IVillageContext c, ResourceNode n)
        {
            if (v.CarryAmount <= 0f) return true;
            if (n != null) n.Workers = Mathf.Max(0, n.Workers - 1);
            v.TargetNodeId = -1;
            v.Delivering = true;
            v.HasLookAt = false;
            v.Phase = ActionPhase.Moving;
            v.Destination = _scorer.AroundPoint(c.StockPoint(v.Position), 1.4f + (v.Id % 3) * 0.5f, v.Id + 7);
            return false;
        }

        public static float SpeedFactor(VillagerData v, SpeciesDefinition s)
        {
            float stage;
            switch (s.StageOf(v.AgeYears))
            {
                case LifeStage.Child: stage = 0.7f; break;
                case LifeStage.Teen: stage = 0.95f; break;
                case LifeStage.Elder: stage = 0.7f; break;
                default: stage = 1f; break;
            }
            return stage * v.Appearance.Height;
        }
    }
}
