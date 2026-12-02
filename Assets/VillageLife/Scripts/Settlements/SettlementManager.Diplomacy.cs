using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Jobs;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// A trade caravan in flight (Stage 30: saved with the game, and its people are real villagers of the home village). Plain data, ticked by the
    /// SettlementManager whether rendered or not; a CaravanView only visualises it. Goes from its home campfire to
    /// the partner along the great circle, hands over the cargo, then walks back with the payment.
    /// </summary>
    [System.Serializable]   // Stage 30: caravans on the road are saved
    public sealed class Caravan
    {
        public int Id;
        public int FromId;               // home settlement (sender of the cargo)
        public int ToId;                 // trading partner
        public bool Returning;           // false: carrying Cargo to ToId; true: carrying Payment home
        public Stockpile Cargo = new Stockpile();
        public Stockpile Payment = new Stockpile();
        public Vector3 Start, End;       // unit directions of the current leg
        public float Distance;           // world units of the current leg
        public float Travelled;          // world units done on the current leg
        public Vector3 Position;         // unit direction now
        public Vector3 PreviousPosition; // unit direction one tick ago (views interpolate)
        public Color Banner = Color.white;
        /// <summary>Stage 21: game minutes the carts still stand loading (or unloading and loading) before the leg starts.</summary>
        public float LoadMinutes;
        public const float LoadTime = 45f;
        internal SettlementRuntime HomeRt, PartnerRt;
        /// <summary>Stage 30: a herd sold to the partner (the animals walk there themselves; the caravan brings the payment).</summary>
        public int LivestockHead30;
        public float LivestockValue30;
        public string LivestockText30;
        /// <summary>Stage 30: the villagers who go with the carts (away from the village until the caravan is back).</summary>
        public List<int> Escorts30 = new List<int>();
        /// <summary>Stage 33: the way by land (unit directions: start, turns, end) and the next turn the carts face.</summary>
        public List<Vector3> Route33 = new List<Vector3>();
        public Vector3 Heading33;
        /// <summary>Stage 34: this leg crosses water by boat; on land the people carry the goods in baskets.</summary>
        public bool ByBoat34;
        /// <summary>Stage 67: pulled by a hitched draft horse when the home settlement knows Carts (+45% speed &amp; +50% load!).</summary>
        public bool HorseDrawn67;

        public float Progress01 => Distance > 0.001f ? Mathf.Clamp01(Travelled / Distance) : 1f;
        public Stockpile Goods => Returning ? Payment : Cargo;
    }

    /// <summary>
    /// Fix pack (UI): what a council (or a running war) is heading towards, for the forecast of the Diplomacy window.
    /// </summary>
    public enum DiplomacyIntent { Alliance, BreakAlliance, War, Tribute, Envoys, Peace, Conquest,
        // Fix pack 6B (appended): two settlements become one
        Union }

    /// <summary>
    /// Fix pack (UI): one line of the diplomacy forecast. Built by SettlementManager.ForecastDiplomacy from the same rules
    /// and thresholds as the daily council (ForeignPolicy) and the daily war evaluation (EvaluateWar). Runtime only, never saved.
    /// </summary>
    public sealed class DiplomacyForecast
    {
        public SettlementData Actor;      // the side whose council (or war) decides
        public SettlementData Other;
        public DiplomacyIntent Intent;
        public bool Ready;                // every condition of the rule holds today
        public bool Certain;              // Ready without dice: it happens at the next daily evaluation
        public float DailyChance;         // Ready and not Certain: the chance of the rule per day (0..1)
        public float Closeness01;         // 0..1, how close the decisive value is to its threshold
        public int DaysEstimate = -1;     // rough days until the threshold at today's trend; -1 = unknown or not approaching
        public string Measure;            // the decisive value against its threshold
        public string Reason;             // why they are heading there
        public string Missing;            // what still has to change (null when Ready)
    }

    /// <summary>
    /// Interaction between civilisations (design doc 25.8): settlements discover each other, keep relations,
    /// trade by caravans, share technologies with their partners, quarrel over borders, and overcrowded villages
    /// send young families away to found daughter settlements.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float ContactDistance = 350f;       // arc units between campfires
        public const float CaravanSpeed = 3f;            // world units per game minute
        public const float CaravanViewDistance = 600f;   // caravan models are shown only this close to the camera
        public const float CaravanMaxLoad = 24f;   // Stage 18: carts carry more
        public const float TradeMinRelation = -20f;
        public const float QuarrelRelation = -50f;
        public const float TechShareChance = 0.3f;
        public const int MigrationIntervalDays = 3;
        /// <summary>Stage 30: from this size a village may send young people to found a new one.</summary>
        public const int ColonyPopulation30 = 14;   // Stage 73 (report 174403): let settlements colonize the planet once they reach 14+ people!
        public const float MigrationMinDistance = 80f;
        public const float MigrationMaxDistance = 160f;

        /// <summary>Raised when two settlements learn about each other (first contact or a daughter colony).</summary>
        public event Action<SettlementData, SettlementData> ContactMade;

        readonly List<Caravan> _caravans = new List<Caravan>();
        readonly Dictionary<int, CaravanView> _caravanViews = new Dictionary<int, CaravanView>();
        readonly List<VillagerData> _migrants = new List<VillagerData>();
        readonly List<int> _techScratch = new List<int>();
        Transform _caravanRoot;
        int _nextCaravanId = 1;

        public IReadOnlyList<Caravan> Caravans => _caravans;

        // ---------- contacts and relations ----------

        /// <summary>Repairs the parallel diplomacy lists (null after loading an old save, or uneven lengths).</summary>
        static void EnsureDiplomacy(SettlementData s)
        {
            if (s.Contacts == null) s.Contacts = new List<int>();
            if (s.ContactRelations == null) s.ContactRelations = new List<float>();
            if (s.ContactQuarrel == null) s.ContactQuarrel = new List<bool>();
            if (s.ContactTradesToday == null) s.ContactTradesToday = new List<int>();
            int n = s.Contacts.Count;
            while (s.ContactRelations.Count < n) s.ContactRelations.Add(0f);
            if (s.ContactRelations.Count > n) s.ContactRelations.RemoveRange(n, s.ContactRelations.Count - n);
            while (s.ContactQuarrel.Count < n) s.ContactQuarrel.Add(false);
            if (s.ContactQuarrel.Count > n) s.ContactQuarrel.RemoveRange(n, s.ContactQuarrel.Count - n);
            while (s.ContactTradesToday.Count < n) s.ContactTradesToday.Add(0);
            if (s.ContactTradesToday.Count > n) s.ContactTradesToday.RemoveRange(n, s.ContactTradesToday.Count - n);
        }

        static int ContactIndex(SettlementData s, int otherId) => s != null && s.Contacts != null ? s.Contacts.IndexOf(otherId) : -1;

        public bool AreInContact(SettlementData a, SettlementData b) => a != null && b != null && a != b && ContactIndex(a, b.Id) >= 0;

        public int ContactCount(SettlementData s) => s != null && s.Contacts != null ? s.Contacts.Count : 0;

        /// <summary>Relation of a towards b (-100..100); 0 when they have not met.</summary>
        public float Relation(SettlementData a, SettlementData b)
        {
            if (a == null || b == null || a == b) return 0f;
            EnsureDiplomacy(a);
            int i = ContactIndex(a, b.Id);
            return i >= 0 ? a.ContactRelations[i] : 0f;
        }

        /// <summary>True while a border dispute between a and b is going on (no trade).</summary>
        public bool IsQuarrelling(SettlementData a, SettlementData b)
        {
            if (a == null || b == null) return false;
            EnsureDiplomacy(a);
            int i = ContactIndex(a, b.Id);
            return i >= 0 && a.ContactQuarrel[i];
        }

        public static string RelationLabel(float relation) =>
            relation >= 50f ? "союзники" : relation >= 20f ? "друзі" : relation > -20f ? "нейтральні" :
            relation > QuarrelRelation ? "напружені" : "ворожі";

        bool AddContact(SettlementData a, SettlementData b, float relation, bool announce)
        {
            if (a == null || b == null || a == b) return false;
            EnsureDiplomacy(a);
            EnsureDiplomacy(b);
            int ia = ContactIndex(a, b.Id), ib = ContactIndex(b, a.Id);
            if (ia >= 0 && ib >= 0) return false;
            if (ia >= 0) relation = a.ContactRelations[ia];          // repair a one-sided contact
            else if (ib >= 0) relation = b.ContactRelations[ib];
            if (ia < 0 && ib < 0) relation += RaceBook.FirstContact(a.SpeciesId, b.SpeciesId);   // Stage 27: what their races think of each other
            relation = Mathf.Clamp(relation, -100f, 100f);
            if (ia < 0) { a.Contacts.Add(b.Id); a.ContactRelations.Add(relation); a.ContactQuarrel.Add(false); a.ContactTradesToday.Add(0); }
            if (ib < 0) { b.Contacts.Add(a.Id); b.ContactRelations.Add(relation); b.ContactQuarrel.Add(false); b.ContactTradesToday.Add(0); }
            if (announce) Notifications.Post("«" + a.Name + "» і «" + b.Name + "» дізналися одне про одного");
            ContactMade?.Invoke(a, b);
            return true;
        }

        void SetRelation(SettlementData a, SettlementData b, float value)
        {
            value = Mathf.Clamp(value, -100f, 100f);
            EnsureDiplomacy(a);
            EnsureDiplomacy(b);
            int ia = ContactIndex(a, b.Id), ib = ContactIndex(b, a.Id);
            if (ia >= 0) a.ContactRelations[ia] = value;
            if (ib >= 0) b.ContactRelations[ib] = value;
        }

        public void ChangeRelation(SettlementData a, SettlementData b, float delta) => SetRelation(a, b, Relation(a, b) + delta);

        void CountTradeToday(SettlementData a, SettlementData b)
        {
            int ia = ContactIndex(a, b.Id), ib = ContactIndex(b, a.Id);
            if (ia >= 0) a.ContactTradesToday[ia]++;
            if (ib >= 0) b.ContactTradesToday[ib]++;
        }

        /// <summary>A settlement knows its surroundings: explorers went out, or it is big enough to roam far.</summary>
        static bool HasExploredSurroundings(SettlementRuntime rt)
        {
            if (rt.Data.ExploredCount >= 2 || rt.Population >= 12) return true;
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (v.Alive && v.Profession == Profession.Explorer) return true;
            }
            return false;
        }

        /// <summary>Average aggression (or friendliness) of the adults; -1 when there are fewer than two adults.</summary>
        static float AverageAdultTrait(SettlementRuntime rt, bool aggression)
        {
            float sum = 0f;
            int n = 0;
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (!v.Alive || v.Traits == null) continue;
                if (SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) < LifeStage.Adult) continue;
                sum += aggression ? v.Traits.Aggression : v.Traits.Friendliness;
                n++;
            }
            return n >= 2 ? sum / n : -1f;
        }

        static bool IsAggressive(SettlementRuntime rt) => rt != null && AverageAdultTrait(rt, true) > 0.6f;

        static float FirstContactRelation(SettlementRuntime a, SettlementRuntime b)
        {
            float friendly = (Mathf.Max(0f, AverageAdultTrait(a, false)) + Mathf.Max(0f, AverageAdultTrait(b, false))) * 0.5f;
            float aggressive = (Mathf.Max(0f, AverageAdultTrait(a, true)) + Mathf.Max(0f, AverageAdultTrait(b, true))) * 0.5f;
            return Mathf.Clamp(5f + (friendly - 0.5f) * 30f - (aggressive - 0.5f) * 30f, -15f, 25f);
        }

        void HourlyDiplomacy()
        {
            float radius = _planet.Data.Radius;
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var a = _runtimes[i];
                if (a.Population == 0) continue;
                bool aExplored = HasExploredSurroundings(a);
                for (int j = i + 1; j < _runtimes.Count; j++)
                {
                    var b = _runtimes[j];
                    if (b.Population == 0 || AreInContact(a.Data, b.Data)) continue;
                    float range = ContactDistance * Mathf.Max(TechTree.ContactRangeFactor(a.Data), TechTree.ContactRangeFactor(b.Data));
                    if (SphericalMath.ArcDistance(a.Data.Center, b.Data.Center, radius) > range) continue;
                    if (!aExplored && !HasExploredSurroundings(b)) continue;
                    AddContact(a.Data, b.Data, FirstContactRelation(a, b), true);
                }
            }
        }

        void DailyDiplomacy(int day)
        {
            DailyRelations();
            DailyEconomy67();   // Stage 67: deeper settlement economy (workshops, taverns, factories, taxes & trade balance)
            DailyTrade();
            int count = _runtimes.Count; // migration adds runtimes: new colonies wait for tomorrow
            for (int i = 0; i < count; i++) TryMigrate(_runtimes[i], day);
        }

        /// <summary>Stage 67: estimates daily treasury coin income for a settlement from its economy (population taxes, workshops, taverns, mills, factories, trade).</summary>
        public float DailyEconomyIncome67(SettlementData s)
        {
            if (s == null || s.Erased || s.Population <= 0) return 0f;
            float income = s.Population * (TechTree.Has(s, TechId.Currency) ? 0.85f : 0.35f);
            if (s.Buildings != null)
            {
                foreach (var b in s.Buildings)
                {
                    if (b == null || !b.Usable || b.Burned) continue;
                    switch (b.Type)
                    {
                        case BuildingType.Workshop: income += 5f + b.Level * 2.5f; break;
                        case BuildingType.Smithy: income += 7f; break;
                        case BuildingType.Tavern: income += 6f; break;
                        case BuildingType.Bakery: case BuildingType.Dairy: case BuildingType.Smokehouse: case BuildingType.Winery: income += 4.5f; break;
                        case BuildingType.Windmill: case BuildingType.Watermill: case BuildingType.Apiary: income += 3.5f; break;
                        case BuildingType.Brickworks: case BuildingType.Glassworks: case BuildingType.SteelMill: case BuildingType.ConcretePlant: income += 10f; break;
                        case BuildingType.Shipyard: income += 8f; break;
                    }
                }
            }
            if (TechTree.Has(s, TechId.Carts)) income *= 1.18f;
            if (s.Path == (int)CivPath.Trade) income *= 1.25f;
            return income;
        }

        void DailyEconomy67()
        {
            for (int i = 0; i < _settlements.Count; i++)
            {
                var s = _settlements[i];
                if (s == null || s.Erased || s.Population <= 0 || s.Stock == null) continue;
                float earn = DailyEconomyIncome67(s);
                if (earn > 0f)
                {
                    s.Stock.Money += earn;
                    LedgerOf(s.Id).MoneyEarned += earn;
                }
            }
        }

        /// <summary>+1 per trade of the day, -2 when both sides are quarrelsome, old grudges slowly fade.</summary>
        void DailyRelations()
        {
            for (int i = 0; i < _settlements.Count; i++)
            {
                var a = _settlements[i];
                EnsureDiplomacy(a);
                for (int k = 0; k < a.Contacts.Count; k++)
                {
                    int otherId = a.Contacts[k];
                    if (otherId <= a.Id) continue; // each pair once
                    var b = GetSettlement(otherId);
                    if (b == null) continue;
                    EnsureDiplomacy(b);
                    int kb = ContactIndex(b, a.Id);
                    int trades = a.ContactTradesToday[k];
                    float before = a.ContactRelations[k];
                    bool hostile = IsAggressive(GetRuntime(a.Id)) && IsAggressive(GetRuntime(b.Id)) && !IsAllied(a, b);
                    float delta = trades;
                    if (hostile) delta -= 2f;
                    else if (before < 0f && trades == 0) delta += 1f;
                    delta += RaceBook.DailyDrift(a.SpeciesId, b.SpeciesId, before);   // Stage 27: the attitude the god set between the races
                    float after = Mathf.Clamp(before + delta, -100f, 100f);
                    SetRelation(a, b, after);
                    a.ContactTradesToday[k] = 0;
                    if (kb >= 0) b.ContactTradesToday[kb] = 0;

                    bool quarrel = a.ContactQuarrel[k];
                    if (!quarrel && after < QuarrelRelation)
                    {
                        SetQuarrel(a, b, true);
                        Notifications.Post("Між «" + a.Name + "» і «" + b.Name + "» спалахнула суперечка за кордони! Сусіди сваряться, каравани більше не ходять.");
                    }
                    else if (quarrel && after >= QuarrelRelation + 10f && !AtWar(a, b))
                    {
                        SetQuarrel(a, b, false);
                        Notifications.Post("«" + a.Name + "» і «" + b.Name + "» залагодили суперечку за кордони");
                    }
                }
            }
        }

        void SetQuarrel(SettlementData a, SettlementData b, bool value)
        {
            int ia = ContactIndex(a, b.Id), ib = ContactIndex(b, a.Id);
            if (ia >= 0) a.ContactQuarrel[ia] = value;
            if (ib >= 0) b.ContactQuarrel[ib] = value;
        }

        // ---------- trade ----------

        static float FoodSurplus(SettlementRuntime rt) => rt.Stock.Food - rt.Population * 8f;
        static bool LacksFood(SettlementRuntime rt) => rt.Stock.Food < rt.Population * 4f;
        static float WoodSurplus(SettlementRuntime rt) => rt.Stock.Wood - (Mathf.Max(20f, rt.Population * 2f) + rt.WoodDemand);
        static bool LacksWood(SettlementRuntime rt) => rt.Stock.Wood < Mathf.Max(6f, rt.WoodDemand);

        void DailyTrade()
        {
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var a = _runtimes[i];
                if (a.Population == 0) continue;
                var s = a.Data;
                EnsureDiplomacy(s);
                for (int k = 0; k < s.Contacts.Count; k++)
                {
                    if (s.Contacts[k] <= s.Id) continue; // each pair once
                    var b = GetRuntime(s.Contacts[k]);
                    if (b == null || b.Population == 0) continue;
                    if (s.ContactRelations[k] <= TradeMinRelation || s.ContactQuarrel[k]) continue;
                    if (AtWar(s, b.Data)) continue; // no trade with the enemy
                    if (CaravanBetween(s.Id, b.Data.Id)) continue; // one caravan per pair on the road
                    if (!TrySendCaravan(a, b)) TrySendCaravan(b, a);
                }
            }
        }

        bool CaravanBetween(int a, int b)
        {
            for (int i = 0; i < _caravans.Count; i++)
            {
                var c = _caravans[i];
                if ((c.FromId == a && c.ToId == b) || (c.FromId == b && c.ToId == a)) return true;
            }
            return false;
        }

        /// <summary>
        /// Stage 18: a caravan leaves with what the village can spare above its winter reserve and what the partner
        /// pays well for; a hungry village sends coins to buy food. Never sells the reserve.
        /// </summary>
        bool TrySendCaravan(SettlementRuntime from, SettlementRuntime to)
        {
            var cargo = new Stockpile();
            float load = CaravanMaxLoad * TechTree.CaravanLoadFactor(from.Data);
            float loaded = 0f;
            var led = LedgerOf(from.Data.Id);
            for (int pass = 0; pass < 2 && loaded < load; pass++)
                for (int i = 0; i < FoodInfo.Count && loaded < load; i++)
                {
                    var k = (FoodKind)i;
                    float spare = Mathf.Floor(Sellable(from, k));
                    if (spare < 1f) continue;
                    float theirs = to.Stock.GetFood(k);
                    float want = Mathf.Max(0f, to.Population * 2f + 4f - theirs) + (LacksFood(to) && FoodInfo.Edible(k) ? to.Population * 2f : 0f);
                    bool dear = PriceAt(to, k) > PriceAt(from, k) * (pass == 0 ? 1.05f : 0.9f);
                    if (want < 1f || !dear) continue;
                    float q = Mathf.Min(spare, want, load - loaded);
                    if (q < 1f) continue;
                    from.Stock.AddFood(k, -q);
                    cargo.AddFood(k, q);
                    led.SoldToday[i] += q;
                    loaded += q;
                }
            float wood = WoodSurplus(from);
            if (loaded < load && wood >= 2f && LacksWood(to)) loaded += MoveWood(from.Stock, cargo, Mathf.Min(load - loaded, Mathf.Floor(wood)));
            // a hungry village takes its coins along to buy food
            if (from.Stock.Food < WinterReserve(from) && from.Stock.Money >= 3f && FoodSurplus(to) > 2f)
            {
                float purse = Mathf.Floor(Mathf.Min(from.Stock.Money, 60f));
                from.Stock.Money -= purse;
                cargo.Money += purse;
            }
            if (cargo.Food + cargo.Wood + cargo.GetFood(FoodKind.Wheat) + cargo.GetFood(FoodKind.Flour) < 1f && cargo.Money < 1f) return false;
            var c = new Caravan
            {
                Id = _nextCaravanId++,
                FromId = from.Data.Id,
                ToId = to.Data.Id,
                Cargo = cargo,
                Banner = from.Data.Banner,
                HomeRt = from,
                PartnerRt = to,
                HorseDrawn67 = TechTree.Has(from.Data, TechId.Carts)
            };
            if (!AssignEscorts30(c, from, CaravanEscorts30)) { AddGoods(from.Stock, cargo); return false; }   // Stage 30: nobody can go
            StartLeg(c, CaravanParkSpot53(from, c.Id), CaravanParkSpot53(to, c.Id));
            _caravans.Add(c); // announced on arrival (one toast per trade)
            return true;
        }

        /// <summary>Stage 53: spreads caravan departure/arrival spots around the settlement perimeter so caravans never clump in the center.</summary>
        Vector3 CaravanParkSpot53(SettlementRuntime rt, int caravanId)
        {
            if (rt == null || _planet == null || _planet.Data == null) return Vector3.up;
            float R = _planet.Data.Radius;
            float dist = Mathf.Clamp(rt.Radius * 0.65f, 7.5f, 13.5f);
            SphericalMath.TangentBasis(rt.Camp, out var t1, out var t2);
            for (int k = 0; k < 8; k++)
            {
                float ang = (caravanId * 1.618f + k * 0.785f) * Mathf.PI * 2f;
                Vector3 cand = SphericalMath.Rotate(rt.Camp, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), dist / R);
                if (!_planet.Data.IsWater(cand)) return cand;
            }
            return rt.Camp;
        }

        void StartLeg(Caravan c, Vector3 from, Vector3 to)
        {
            c.Start = from.normalized;
            c.End = to.normalized;
            c.Distance = SphericalMath.ArcDistance(c.Start, c.End, _planet.Data.Radius);
            PlanRoute33(c);   // Stage 33: round lakes and seas, not across the water
            c.Travelled = 0f;
            c.Position = c.PreviousPosition = c.Start;
            c.LoadMinutes = Caravan.LoadTime;   // Stage 21: the goods are carried onto the carts first
        }

        /// <summary>Moves up to max units of food (perishables first, then everything edible). Stage 18: every food kind.</summary>
        static float MoveFood(Stockpile from, Stockpile into, float max)
        {
            max = Mathf.Max(0f, max);
            float moved = 0f;
            for (int pass = 0; pass < 2 && moved < max; pass++)
                for (int i = 0; i < FoodInfo.Count && moved < max; i++)
                {
                    var k = (FoodKind)i;
                    if (!FoodInfo.Edible(k) || (pass == 0) == FoodInfo.Keeps(k)) continue;
                    float q = Mathf.Min(from.GetFood(k), max - moved);
                    if (q <= 0f) continue;
                    from.AddFood(k, -q);
                    into.AddFood(k, q);
                    moved += q;
                }
            return moved;
        }

        static float MoveWood(Stockpile from, Stockpile into, float max)
        {
            float wood = Mathf.Min(Mathf.Max(0f, from.Wood), Mathf.Max(0f, max));
            from.Wood -= wood;
            into.Wood += wood;
            return wood;
        }

        static void AddGoods(Stockpile to, Stockpile goods)
        {
            for (int i = 0; i < FoodInfo.Count; i++) { float q = goods.GetFood((FoodKind)i); if (q > 0f) to.AddFood((FoodKind)i, q); }
            to.Wood += goods.Wood;
            to.Stone += goods.Stone;
            to.Money += goods.Money;
        }

        public static string DescribeGoods(Stockpile g)
        {
            if (g == null) return "нічого";
            var parts = new System.Collections.Generic.List<string>();
            for (int i = 0; i < FoodInfo.Count; i++)
            {
                float q = g.GetFood((FoodKind)i);
                if (q >= 0.5f) parts.Add(FoodInfo.Name((FoodKind)i).ToLowerInvariant() + " " + q.ToString("0"));
                if (parts.Count >= 4) break;
            }
            if (g.Wood >= 0.5f) parts.Add("деревина " + g.Wood.ToString("0"));
            if (g.Money >= 0.5f) parts.Add(g.Money.ToString("0") + " монет");
            return parts.Count > 0 ? string.Join(", ", parts) : "нічого";
        }

        bool CaravanValid(Caravan c)
        {
            // Dropped after ClearAll/Restore: the runtimes it belongs to no longer exist (ids may have been reused).
            return _runtimeById.TryGetValue(c.FromId, out var home) && ReferenceEquals(home, c.HomeRt) &&
                   _runtimeById.TryGetValue(c.ToId, out var partner) && ReferenceEquals(partner, c.PartnerRt);
        }

        void TickCaravans(float minutes)
        {
            if (_caravans.Count == 0) return;
            float radius = _planet.Data.Radius;
            for (int i = _caravans.Count - 1; i >= 0; i--)
            {
                var c = _caravans[i];
                if (!CaravanValid(c)) { RemoveCaravanAt(i); continue; }
                MoveEscorts30(c);   // Stage 30: the people walk with the carts
                c.PreviousPosition = c.Position;
                if (c.LoadMinutes > 0f) { c.LoadMinutes -= minutes; continue; }   // Stage 21: loading
                c.Travelled += CaravanSpeed * (c.HorseDrawn67 ? 1.45f : 1f) * minutes;
                if (c.Travelled < c.Distance)
                {
                    c.Position = RoutePoint33(c, c.Travelled);   // Stage 33: along the way by land
                    continue;
                }
                c.Position = c.End;
                if (!c.Returning)
                {
                    DeliverCaravan(c);
                    c.Returning = true;
                    StartLeg(c, c.PartnerRt.Camp, c.HomeRt.Camp);
                }
                else
                {
                    AddGoods(c.HomeRt.Stock, c.Payment); // back home with the payment
                    RemoveCaravanAt(i);
                }
            }
        }

        /// <summary>The caravan reached the partner: goods, payment, friendship and maybe a shared technology.</summary>
        void DeliverCaravan(Caravan c)
        {
            var home = c.HomeRt;
            var partner = c.PartnerRt;
            AddContact(home.Data, partner.Data, 10f, true);
            // Stage 18: the partner pays in coins at its own prices (barter when it has none), and a caravan with
            // coins buys what its home lacks from the partner's surplus.
            string brought = c.LivestockHead30 > 0
                ? c.LivestockText30 + (c.Cargo.Food + c.Cargo.Wood + c.Cargo.Money >= 0.5f ? ", " + DescribeGoods(c.Cargo) : "")   // Stage 30
                : DescribeGoods(c.Cargo);
            float value = 0f;
            var pled = LedgerOf(partner.Data.Id);
            for (int i = 0; i < FoodInfo.Count; i++)
            {
                float q = c.Cargo.GetFood((FoodKind)i);
                if (q <= 0f) continue;
                value += q * PriceAt(partner, (FoodKind)i);
                pled.BoughtToday[i] += q;
            }
            value += c.Cargo.Wood * 1.2f;
            value += c.LivestockValue30;   // Stage 30: the herd it drove here
            float purse = c.Cargo.Money;
            c.Cargo.Money = 0f;
            AddGoods(partner.Stock, c.Cargo);
            c.Cargo = new Stockpile();
            float coins = Mathf.Min(value, partner.Stock.Money);
            partner.Stock.Money -= coins;
            c.Payment.Money += coins;
            LedgerOf(home.Data.Id).MoneyEarned += coins;
            pled.MoneySpent += coins;
            float owed = value - coins;
            if (owed >= 1f)
            {
                float wood = WoodSurplus(partner), food = FoodSurplus(partner);
                if (wood >= 1f) owed -= MoveWood(partner.Stock, c.Payment, Mathf.Min(owed, Mathf.Floor(wood)));
                if (owed >= 1f && food >= 1f) MoveFood(partner.Stock, c.Payment, Mathf.Min(owed, Mathf.Floor(food)));
            }
            float budget = purse + (home.Stock.Food < WinterReserve(home) ? c.Payment.Money : 0f);
            float spent = 0f;
            if (budget >= 1f && home.Stock.Food + c.Payment.Food < WinterReserve(home) * 1.2f)
            {
                var hled = LedgerOf(home.Data.Id);
                for (int i = 0; i < FoodInfo.Count && spent < budget; i++)
                {
                    var k = (FoodKind)i;
                    if (!FoodInfo.Edible(k)) continue;
                    float price = PriceAt(partner, k);
                    float q = Mathf.Floor(Mathf.Min(Sellable(partner, k), (budget - spent) / Mathf.Max(0.1f, price), CaravanMaxLoad - c.Payment.Food));
                    if (q < 1f) continue;
                    partner.Stock.AddFood(k, -q);
                    c.Payment.AddFood(k, q);
                    spent += q * price;
                    hled.BoughtToday[i] += q;
                    pled.SoldToday[i] += q;
                }
                partner.Stock.Money += spent;
                pled.MoneyEarned += spent;
                hled.MoneySpent += spent;
            }
            c.Payment.Money = Mathf.Max(0f, purse + coins - spent);   // what is left of the purse and the earnings goes home

            float bond = 5f;
            if (TechTree.Has(home.Data, TechId.Currency) || TechTree.Has(partner.Data, TechId.Currency)) bond += 2f;
            if (home.Data.Path == (int)CivPath.Trade || partner.Data.Path == (int)CivPath.Trade) bond += 2f;
            ChangeRelation(home.Data, partner.Data, bond);
            CountTradeToday(home.Data, partner.Data);
            home.Data.TradesDone++;
            partner.Data.TradesDone++;
            bool paid = c.Payment.Food + c.Payment.Wood + c.Payment.Money >= 0.5f;
            Notifications.Post("Караван із «" + home.Data.Name + "» прибув до «" + partner.Data.Name + "» і привіз " + brought +
                               (paid ? ". Назад повезе " + DescribeGoods(c.Payment) : ". Надлишків немає, господарі щиро дякують"));

            if (_rng.NextDouble() < TechShareChance) ShareTechnology(home.Data, partner.Data);
        }

        bool ShareTechnology(SettlementData from, SettlementData to)
        {
            _techScratch.Clear();
            foreach (int t in from.Techs)
            {
                var def = TechTree.Get((TechId)t);
                if (def != null && TechTree.Available(to, def.Id) && !_techScratch.Contains(t)) _techScratch.Add(t);
            }
            if (_techScratch.Count == 0) return false;
            int id = _techScratch[_rng.Next(_techScratch.Count)];
            _techScratch.Clear();
            to.Techs.Add(id);
            from.TechsShared++;
            var tech = TechTree.Get((TechId)id);
            Notifications.Post("Купці з «" + from.Name + "» навчили «" + to.Name + "» технології: " + tech.Name + ". " + tech.Description);
            return true;
        }

        void RemoveCaravanAt(int index)
        {
            var c = _caravans[index];
            ReleaseEscorts30(c);   // Stage 30: the people are back home
            _caravans.RemoveAt(index);
            if (_caravanViews.TryGetValue(c.Id, out var view))
            {
                if (view != null) Destroy(view.gameObject);
                _caravanViews.Remove(c.Id);
            }
        }

        /// <summary>Creates / shows caravan models near the camera, hides the far ones. Called from Update.</summary>
        void UpdateCaravanViews(Vector3 camPos)
        {
            if (_caravans.Count == 0) return;
            float max = CaravanViewDistance * CaravanViewDistance;
            for (int i = 0; i < _caravans.Count; i++)
            {
                var c = _caravans[i];
                bool show = (camPos - _planet.ApproxSurfacePoint(c.Position)).sqrMagnitude < max;
                _caravanViews.TryGetValue(c.Id, out var view);
                if (view == null)
                {
                    if (!show) continue;
                    if (_caravanRoot == null)
                    {
                        var rootGo = new GameObject("Caravans");
                        rootGo.transform.SetParent(transform, false);
                        _caravanRoot = rootGo.transform;
                    }
                    var go = new GameObject("Caravan_" + c.Id);
                    go.transform.SetParent(_caravanRoot, false);
                    view = go.AddComponent<CaravanView>();
                    view.Init(c, _planet, _clock);
                    _caravanViews[c.Id] = view;
                }
                if (view.gameObject.activeSelf != show) view.gameObject.SetActive(show);
            }
        }

        /// <summary>Drops every caravan on the road and its model. Call from ClearAll().</summary>
        void ClearDiplomacy()
        {
            foreach (var pair in _caravanViews)
                if (pair.Value != null) Destroy(pair.Value.gameObject);
            _caravanViews.Clear();
            _caravans.Clear();
            _migrants.Clear();
            _techScratch.Clear();
            _nextCaravanId = 1;
        }

        // ---------- migration ----------

        void TryMigrate(SettlementRuntime rt, int day)
        {
            var s = rt.Data;
            int pop = rt.Population;
            if (pop < 6) return;
            // Stage 74 (report 165420): when a settlement reaches its era population cap (30/60/100/200), young pioneers promptly migrate to found new cities!
            int eraCap = TechTree.PopulationCap(s);
            bool atEraCap = pop >= eraCap - 2;
            int minInterval = atEraCap ? 1 : MigrationIntervalDays;
            if (day - s.LastMigrationDay < minInterval) return;
            s.LastMigrationDay = day;
            bool crowded = atEraCap || (pop > s.Beds + 6 && !FindBuildingSpot(rt, BuildingType.Hut).HasValue);
            if (!crowded)
            {
                if (pop < ColonyPopulation30 || day - s.FoundedDay < 8) return;
                float emptyPlanetBonus = _runtimes.Count < 4 ? 0.28f : 0f;
                float chance = Mathf.Clamp((pop - ColonyPopulation30 + 8) / 80f, 0.14f, 0.55f) + emptyPlanetBonus + (rt.Stock.Food / pop < 2f ? 0.15f : 0f);
                if (_rng.NextDouble() > chance) return;
            }
            var sp = SpeciesRegistry.Get(s.SpeciesId);
            _migrants.Clear();
            if (!PickMigrants(rt, sp, _migrants)) { _migrants.Clear(); return; }
            if (!FindMigrationSite(s, sp, out Vector3 site))
            {
                // Stage 74: if no free land for a new colony, relocate excess people to the least-populated friendly settlement that still has cap room!
                if (atEraCap)
                {
                    SettlementRuntime destRt = null;
                    int bestRoom = 0;
                    for (int ri = 0; ri < _runtimes.Count; ri++)
                    {
                        var o = _runtimes[ri];
                        if (o == null || o == rt || o.Population == 0 || o.Data.Erased) continue;
                        if (AtWarWithId(s, o.Data.Id) || AtWarWithId(o.Data, s.Id)) continue;
                        int room = TechTree.PopulationCap(o.Data) - o.Population;
                        if (room >= 2 && room > bestRoom) { bestRoom = room; destRt = o; }
                    }
                    if (destRt != null)
                    {
                        int moved = 0;
                        int maxMove = Mathf.Min(_migrants.Count, bestRoom);
                        for (int i = 0; i < maxMove; i++)
                        {
                            MoveVillagerTo(_migrants[i], rt, destRt);
                            moved++;
                        }
                        AssignHomes(destRt);
                        if (moved > 0)
                            Notifications.Post("«" + s.Name + "»: через перенаселення " + moved + " переселенців переїхали до «" + destRt.Data.Name + "»!", destRt.Camp);
                    }
                }
                _migrants.Clear();
                return;
            }

            var colony = CreateSettlement(site, null, sp);
            var ns = colony.Data;
            ns.MotherSettlementId = s.Id;
            ns.Banner = Color.Lerp(s.Banner, ns.Banner, 0.4f);
            foreach (int t in s.Techs) if (!ns.Techs.Contains(t)) ns.Techs.Add(t); // the founders carry their knowledge
            float provisions = Mathf.Floor(Mathf.Min(3f * _migrants.Count, Mathf.Max(0f, s.Stock.Food - pop * 2f)));
            if (provisions >= 1f) MoveFood(s.Stock, ns.Stock, provisions);

            string names = "";
            for (int i = 0; i < _migrants.Count; i++)
            {
                MoveVillagerTo(_migrants[i], rt, colony);
                names += (i > 0 ? ", " : "") + _migrants[i].FirstName;
            }
            AddContact(s, ns, 50f, false);
            s.MigrationsSent++;
            Notifications.Post("Група з «" + s.Name + "» заснувала нове поселення «" + ns.Name + "» (" + names + ")");
            if (!ns.HasWater) Notifications.Post("«" + ns.Name + "»: поблизу немає води! Переселенцям загрожує спрага.");
            _migrants.Clear();
        }

        static bool IsYoungAdult(VillagerData v, SpeciesDefinition sp) =>
            v.Alive && !v.IsCaptive && !v.Carried && !v.Sick && sp.StageOf(v.AgeYears) == LifeStage.Adult && v.AgeYears <= sp.AdultAge + 16f;

        static bool HasYoungChildren(VillagerData v, SettlementRuntime rt, SpeciesDefinition sp)
        {
            foreach (int id in v.ChildrenIds)
            {
                var ch = rt.GetVillager(id);
                if (ch != null && ch.Alive && ch.AgeYears < sp.AdultAge) return true;
            }
            return false;
        }

        /// <summary>2-4 young adults: a couple without small children (married first, else a courting pair) plus singles.</summary>
        bool PickMigrants(SettlementRuntime rt, SpeciesDefinition sp, List<VillagerData> result)
        {
            var residents = rt.Residents;
            int target = 2 + _rng.Next(3) + Mathf.Min(4, rt.Population / 40);   // Stage 30: a big village sends a bigger group
            VillagerData man = null, woman = null;
            float best = float.MinValue;
            // 1) a married couple with no small children
            for (int i = 0; i < residents.Count; i++)
            {
                var v = residents[i];
                if (v.Gender != Gender.Male || !v.IsMarried || !IsYoungAdult(v, sp) || HasYoungChildren(v, rt, sp)) continue;
                var wife = rt.GetVillager(v.SpouseId);
                if (wife == null || !IsYoungAdult(wife, sp) || HasYoungChildren(wife, rt, sp)) continue;
                float score = (float)_rng.NextDouble();
                if (score > best) { best = score; man = v; woman = wife; }
            }
            // 2) otherwise an unmarried pair that likes each other
            if (man == null)
            {
                for (int i = 0; i < residents.Count; i++)
                {
                    var v = residents[i];
                    if (v.Gender != Gender.Male || v.IsMarried || !IsYoungAdult(v, sp) || HasYoungChildren(v, rt, sp)) continue;
                    for (int j = 0; j < residents.Count; j++)
                    {
                        var o = residents[j];
                        if (o.Gender != Gender.Female || o.IsMarried || !IsYoungAdult(o, sp) || HasYoungChildren(o, rt, sp)) continue;
                        if (!SocialUtil.CanCourt(v, o)) continue;
                        float score = SocialUtil.ValueOf(v, o.Id) + SocialUtil.ValueOf(o, v.Id) + (float)_rng.NextDouble();
                        if (score > best) { best = score; man = v; woman = o; }
                    }
                }
            }
            if (man != null) { result.Add(man); result.Add(woman); }
            // 3) single adults join (or form the whole group when there is no couple — Stage 74: allow any healthy adult when overcrowded!)
            int eraCap = TechTree.PopulationCap(rt.Data);
            bool overCap = rt.Population >= eraCap - 2;
            if (overCap) target = Mathf.Clamp(Mathf.Max(target, rt.Population - eraCap + 4), 4, 10);
            int offset = residents.Count > 0 ? _rng.Next(residents.Count) : 0;
            for (int i = 0; i < residents.Count && result.Count < target; i++)
            {
                var v = residents[(i + offset) % residents.Count];
                if (result.Contains(v) || !v.Alive || v.IsCaptive || v.Carried || v.Possessed || v.CampaignId != 0 || v.Undertaker || rt.Data.LeaderId == v.Id) continue;
                if (!overCap && (v.IsMarried || !IsYoungAdult(v, sp) || HasYoungChildren(v, rt, sp))) continue;
                if (overCap && (v.AgeYears < sp.AdultAge || HasYoungChildren(v, rt, sp))) continue;
                result.Add(v);
            }
            if (result.Count < 2) return false;
            while (result.Count > 2 && rt.Population - result.Count < 4) result.RemoveAt(result.Count - 1);
            return rt.Population - result.Count >= 4;
        }

        /// <summary>
        /// Good land 80-160 units away, with global planet fallback so island cities can always found new colonies!
        /// </summary>
        bool FindMigrationSite(SettlementData from, SpeciesDefinition sp, out Vector3 site)
        {
            var data = _planet.Data;
            site = from.Center;
            float bestScore = float.MinValue;
            float year = _clock.State.YearProgress;
            SphericalMath.TangentBasis(from.Center, out var t1, out var t2);
            for (int i = 0; i < 18; i++)
            {
                float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
                float dist = MigrationMinDistance + (float)_rng.NextDouble() * (MigrationMaxDistance - MigrationMinDistance);
                Vector3 d = SphericalMath.Rotate(from.Center, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), dist / data.Radius);
                if (!CanSettleMigrants(d)) continue;
                var report = SiteEvaluator.Evaluate(data, d, sp, year);
                if (!report.Valid) continue;
                float score = report.Score + (report.Water > 0f ? 15f : 0f);
                if (score > bestScore) { bestScore = score; site = d; }
            }
            if (bestScore >= 25f) return true;

            // Stage 74: global planet fallback (48 samples anywhere on land, relaxed 55u spacing) so overcrowded island towns ALWAYS find a colony site!
            for (int i = 0; i < 48; i++)
            {
                float u = (float)_rng.NextDouble() * 2f - 1f;
                float theta = (float)_rng.NextDouble() * Mathf.PI * 2f;
                float s = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                Vector3 d = new Vector3(s * Mathf.Cos(theta), u, s * Mathf.Sin(theta));
                if (data.IsWater(d)) continue;
                bool farEnough = true;
                for (int r = 0; r < _runtimes.Count; r++)
                    if (SphericalMath.ArcDistance(d, _runtimes[r].Data.Center, data.Radius) < 55f) { farEnough = false; break; }
                if (!farEnough) continue;
                var report = SiteEvaluator.Evaluate(data, d, sp, year);
                if (!report.Valid) continue;
                float score = report.Score + (report.Water > 0f ? 15f : 0f);
                if (score > bestScore) { bestScore = score; site = d; }
            }
            return bestScore >= 10f;
        }

        bool CanSettleMigrants(Vector3 dir)
        {
            var data = _planet.Data;
            if (data.IsWater(dir)) return false;
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var rt = _runtimes[i];
                float d = SphericalMath.ArcDistance(dir, rt.Data.Center, data.Radius);
                if (d < Mathf.Max(MigrationMinDistance, rt.Data.Radius * 3f)) return false;
                if (d < rt.Data.Radius * 6f && rt.DangerAt(dir) > 0f) return false;
            }
            return true;
        }

        /// <summary>Moves a living villager to another settlement: data, registries, home and the scene object.</summary>
        void MoveVillagerTo(VillagerData v, SettlementRuntime from, SettlementRuntime to)
        {
            _brain.StopCurrent(v, from);   // frees the work spot / build site / talk partner, drops goods on the old stock
            from.RemoveResident(v);         // also removes it from the residents of its old home
            v.HomeBuildingId = -1;
            v.SettlementId = to.Data.Id;
            Vector3 p = FindLandNear(to.Camp, 6f);
            v.Position = v.PreviousPosition = v.Destination = p;
            v.HasLookAt = false;
            v.DecisionCounter = v.Id % VillagerBrain.DecisionInterval;
            to.AddResident(v);
            OnVillagerMigratedMonarchy68(from, to, v);   // Stage 68 (report 224359): former ruler relinquishes old throne immediately
            CarryKnowledge30(v, from, to);   // Stage 30 (task part 8): migrants bring what they know
            if (_views.TryGetValue(v.Id, out var view) && view != null && _roots.TryGetValue(to.Data.Id, out var root) && root != null)
                view.transform.SetParent(root.transform, true);
            // Stage 23: a mother (or whoever carries it) takes her baby along
            foreach (var ch in from.Residents.ToArray())
            {
                if (ch == null || ch == v || !ch.Alive || !SpeciesRegistry.Get(ch.SpeciesId).IsInfant(ch.AgeYears)) continue;
                if (ch.CarrierId == v.Id || ch.CarrierId < 0 && ch.MotherId == v.Id) { MoveVillagerTo(ch, from, to); ch.CarrierId = v.Id; ch.Position = ch.PreviousPosition = ch.Destination = v.Position; }
            }
        }

        // ---------- Fix pack (UI): read-only forecast of the foreign policy (Diplomacy window, tab «Наміри») ----------

        /// <summary>Fix pack (UI): days left of the truce between a and b (0 = no truce).</summary>
        public int TruceDaysLeft(SettlementData a, SettlementData b)
        {
            if (a == null || b == null || _clock == null) return 0;
            EnsureCiv(a);
            int day = _clock.State.Day, left = 0;
            for (int i = 0; i < a.Truces.Count; i++)
                if (a.Truces[i].OtherId == b.Id) left = Mathf.Max(left, a.Truces[i].UntilDay - day);
            return left;
        }

        /// <summary>
        /// Fix pack (UI): the predictable part of the daily change of the relation between a and b (not at war), from
        /// DailyRelations and ForeignPolicy: both peoples aggressive -2, an old grudge heals +1 while the relation is below
        /// zero, a grievance over 20 costs 2% of its size in its council, the Diplomacy discovery adds +0.5 per council,
        /// tribute -0.5. Caravans add +1 per trade on top (not counted: they depend on stocks and prices).
        /// </summary>
        public float RelationTrendPerDay(SettlementData a, SettlementData b)
        {
            if (a == null || b == null || a == b || !AreInContact(a, b) || AtWar(a, b)) return 0f;
            float rel = Relation(a, b);
            float d = 0f;
            bool hostile = IsAggressive(GetRuntime(a.Id)) && IsAggressive(GetRuntime(b.Id)) && !IsAllied(a, b);
            if (hostile) d -= 2f;
            else if (rel < 0f) d += 1f;
            float ga = GrievanceAgainst(a, b.Id), gb = GrievanceAgainst(b, a.Id);
            if (ga > 20f) d -= ga * 0.02f;
            if (gb > 20f) d -= gb * 0.02f;
            if (TechTree.CanAlly(a) && rel > -40f) d += 0.5f;
            if (TechTree.CanAlly(b) && rel > -40f) d += 0.5f;
            if (a.TributeTo == b.Id || b.TributeTo == a.Id) d -= 0.5f;
            return d;
        }

        /// <summary>
        /// Fix pack (UI): fills 'into' with what every council is heading towards (alliances, broken alliances, wars,
        /// tribute demands, peace envoys) and how the running wars may end (conquest, tribute, white peace). Uses the
        /// thresholds of ForeignPolicy and EvaluateWar; their dice are reported as daily chances and never rolled here.
        /// Read-only: changes no game state (only repairs the parallel diplomacy lists like every other query).
        /// </summary>
        public void ForecastDiplomacy(List<DiplomacyForecast> into)
        {
            if (into == null) return;
            into.Clear();
            if (_clock == null) return;
            int day = _clock.State.Day;
            for (int i = 0; i < _settlements.Count; i++)
            {
                var s = _settlements[i];
                if (s == null || s.Erased || s.Population == 0) continue;
                EnsureDiplomacy(s);
                EnsureCiv(s);
                for (int k = 0; k < s.Contacts.Count; k++)
                {
                    var o = GetSettlement(s.Contacts[k]);
                    if (o == null || o == s || o.Erased || o.Population == 0) continue;
                    EnsureDiplomacy(o);
                    EnsureCiv(o);
                    if (AtWar(s, o))
                    {
                        if (s.Id < o.Id || WarWith(o, s.Id) == null) ForecastWarEnd(s, o, day, into);
                        continue;
                    }
                    ForecastCouncil(s, o, s.ContactRelations[k], into);
                }
            }
            ForecastUnions6B(into);   // Fix pack 6B: «Об'єднання»
            // an alliance (or its end) concerns the pair: keep the line of the side that is closer to it
            for (int i = into.Count - 1; i >= 0; i--)
            {
                var f = into[i];
                if (f.Intent != DiplomacyIntent.Alliance && f.Intent != DiplomacyIntent.BreakAlliance) continue;
                for (int j = 0; j < i; j++)
                {
                    var g = into[j];
                    if (g.Intent != f.Intent) continue;
                    if (!((g.Actor == f.Actor && g.Other == f.Other) || (g.Actor == f.Other && g.Other == f.Actor))) continue;
                    if (FcBetter(f, g)) into[j] = f;
                    into.RemoveAt(i);
                    break;
                }
            }
        }

        /// <summary>Fix pack (UI): s's council about its neighbour o, in the order of ForeignPolicy.</summary>
        void ForecastCouncil(SettlementData s, SettlementData o, float rel, List<DiplomacyForecast> into)
        {
            var rt = GetRuntime(s.Id);
            var ort = GetRuntime(o.Id);
            if (rt == null || ort == null) return;
            float trend = RelationTrendPerDay(s, o);

            // allies: the council breaks the alliance below relation 15; allies neither fight nor demand tribute
            if (IsAllied(s, o))
            {
                int breakDays = FcDaysTo(rel, 14.99f, trend);
                if (rel < 30f || (breakDays >= 0 && breakDays <= 30))
                    into.Add(new DiplomacyForecast
                    {
                        Actor = s, Other = o, Intent = DiplomacyIntent.BreakAlliance,
                        Ready = rel < 15f, Certain = rel < 15f,
                        Closeness01 = Mathf.Clamp01((55f - rel) / 40f),
                        DaysEstimate = rel < 15f ? 0 : breakDays,
                        Measure = "стосунки " + FcFmt(rel) + ", союз розпадається нижче 15",
                        Reason = "союзники охололи одне до одного" + FcTrend(trend),
                        Missing = rel < 15f ? null : "стосунки мають упасти нижче 15"
                    });
                return;
            }

            bool truce = HasTruce(s, o);
            int truceLeft = truce ? TruceDaysLeft(s, o) : 0;
            float grv = GrievanceAgainst(s, o.Id);
            float my = MilitaryStrength(rt), their = MilitaryStrength(ort);
            float ratio = my / Mathf.Max(0.5f, their);
            float agg = LeaderTrait(s, TraitAggression), fr = LeaderTrait(s, TraitFriendliness);

            // alliance: relation 60 (40 against a common enemy) and a way to treat (Diplomacy, relation 80 or the enemy); 30% a day
            var common = CommonEnemy(s, o);
            float allyNeed = common != null ? 40f : 60f;
            bool canTreat = TechTree.CanAlly(s) || TechTree.CanAlly(o) || rel >= 80f || common != null;
            if (rel >= 20f || common != null)
            {
                bool ready = rel >= allyNeed && canTreat;
                string miss = null;
                if (rel < allyNeed) miss = "стосунки " + FcFmt(rel) + " з потрібних " + FcFmt(allyNeed);
                if (!canTreat) miss = FcJoin(miss, "потрібне відкриття «" + FcTechName(TechId.Diplomacy) + "» в одного з них, стосунки від 80 або спільний ворог");
                into.Add(new DiplomacyForecast
                {
                    Actor = s, Other = o, Intent = DiplomacyIntent.Alliance,
                    Ready = ready, DailyChance = 0.3f,
                    Closeness01 = Mathf.Clamp01(rel / allyNeed) * (canTreat ? 1f : 0.85f),
                    DaysEstimate = ready ? 0 : canTreat ? FcDaysTo(rel, allyNeed, trend) : -1,
                    Measure = "стосунки " + FcFmt(rel) + " з " + FcFmt(allyNeed),
                    Reason = (common != null ? "спільний ворог «" + common.Name + "»" : rel >= 50f ? "давня дружба" : "добрі сусіди") + FcTrend(trend),
                    Missing = miss
                });
            }

            // tribute demand: aggressive chief (over 0.6), relation under 10, strength over 2.2x; 15% a day.
            // A brave neighbour (bravery 0.55+) refuses and the demand becomes a war.
            if (!truce && o.TributeTo < 0 && s.TributeTo != o.Id && agg > 0.6f && rel < 10f && ratio > 1.6f)
            {
                bool ready = ratio > 2.2f;
                bool refuses = LeaderTrait(o, TraitBravery) >= 0.55f;
                into.Add(new DiplomacyForecast
                {
                    Actor = s, Other = o, Intent = DiplomacyIntent.Tribute,
                    Ready = ready, DailyChance = 0.15f,
                    Closeness01 = Mathf.Clamp01(ratio / 2.2f),
                    Measure = "сила " + ratio.ToString("0.0") + "× від сусіда, потрібно понад 2.2×",
                    Reason = "войовничий вождь і слабший сусід" + (refuses
                        ? "; «" + o.Name + "» відважне: відмовить, і почнеться війна"
                        : "; «" + o.Name + "», ймовірно, погодиться платити 10 днів"),
                    Missing = ready ? null : "перевага в силі має зрости до 2.2×"
                });
            }

            // declaration of war: no truce, relation under -60, a reason to fight (aggressive chief, grievance over 60 or
            // the war policy), strength over 1.2x, war weariness under 40; 25% a day
            bool wantsWar = agg > 0.55f || grv > 60f || s.Policy == (int)CivPolicy.War;
            if (rel < -20f || grv > 20f)
            {
                bool ready = !truce && rel < -60f && wantsWar && ratio > 1.2f && s.WarWeariness < 40f;
                string miss = null;
                if (truce) miss = "перемир'я ще " + truceLeft + " дн.";
                if (rel >= -60f) miss = FcJoin(miss, "стосунки " + FcFmt(rel) + ", рада оголошує війну лише нижче -60");
                if (!wantsWar) miss = FcJoin(miss, "вождь не войовничий, образа не сягає 60 і курс ради не «Війна»");
                if (ratio <= 1.2f) miss = FcJoin(miss, "сила лише " + ratio.ToString("0.0") + "× від сусіда, потрібно понад 1.2×");
                if (s.WarWeariness >= 40f) miss = FcJoin(miss, "втома від війни " + FcFmt(s.WarWeariness) + ", потрібно менше 40");
                int days = ready ? 0 : -1;
                if (!ready && wantsWar && ratio > 1.2f && s.WarWeariness < 40f)
                {
                    int relDays = rel < -60f ? 0 : FcDaysTo(rel, -60.01f, trend);
                    if (relDays >= 0) days = Mathf.Max(relDays, truceLeft);
                }
                string why = grv > 20f ? "образа " + FcFmt(grv) + ": " + GrievanceReason(s, o.Id) : rel < QuarrelRelation ? "суперечка за кордони" : "напружені стосунки";
                if (agg > 0.55f) why += "; войовничий вождь";
                if (s.Policy == (int)CivPolicy.War) why += "; курс ради «Війна»";
                into.Add(new DiplomacyForecast
                {
                    Actor = s, Other = o, Intent = DiplomacyIntent.War,
                    Ready = ready, DailyChance = 0.25f,
                    Closeness01 = Mathf.Clamp01((20f - rel) / 80f) * (ready ? 1f : 0.9f),
                    DaysEstimate = days,
                    Measure = "стосунки " + FcFmt(rel) + " (поріг війни -60)",
                    Reason = why + FcTrend(trend),
                    Missing = miss
                });
            }

            // peace envoys from a friendly chief while the relation is under -30; 20% a day, +6 and more
            if (rel < -30f && fr > 0.65f)
                into.Add(new DiplomacyForecast
                {
                    Actor = s, Other = o, Intent = DiplomacyIntent.Envoys,
                    Ready = true, DailyChance = 0.2f, Closeness01 = 0.5f, DaysEstimate = 0,
                    Measure = "стосунки " + FcFmt(rel),
                    Reason = "миролюбний вождь шле послів із дарами: стосунки +6 і більше"
                });
        }

        /// <summary>Fix pack (UI): how the war between a and b may end, in the order of EvaluateWar.</summary>
        void ForecastWarEnd(SettlementData a, SettlementData b, int day, List<DiplomacyForecast> into)
        {
            var ra = GetRuntime(a.Id);
            var rb = GetRuntime(b.Id);
            if (ra == null || rb == null) return;
            float sa = MilitaryStrength(ra), sb = MilitaryStrength(rb);
            var strong = sa >= sb ? a : b;
            var weak = strong == a ? b : a;
            float ratio = Mathf.Max(sa, sb) / Mathf.Max(0.5f, Mathf.Min(sa, sb));
            var wa = WarWith(a, b.Id);
            var wb = WarWith(b, a.Id);
            int days = wa != null ? day - wa.StartDay : wb != null ? day - wb.StartDay : 0;
            bool helperWar = (wa != null && wa.HelpingId >= 0) || (wb != null && wb.HelpingId >= 0);
            string helperNote = "";
            if (helperWar)
            {
                var helped = GetSettlement(wa != null && wa.HelpingId >= 0 ? wa.HelpingId : wb.HelpingId);
                if (helped != null) helperNote = "; це війна за союзника «" + helped.Name + "»: скінчиться й разом з його миром";
            }

            // conquest: at most 3 people left against 6+, strength over 2.5x, not a war for an ally
            if (!helperWar && weak.Population <= 3 && strong.Population >= 6 && ratio > 2.5f)
            {
                into.Add(new DiplomacyForecast
                {
                    Actor = strong, Other = weak, Intent = DiplomacyIntent.Conquest,
                    Ready = true, Certain = true, Closeness01 = 1f, DaysEstimate = 0,
                    Measure = "сила " + ratio.ToString("0.0") + "×, у «" + weak.Name + "» лише " + weak.Population + " мешк.",
                    Reason = "«" + weak.Name + "» знесилене: переможці приєднають його за найближчий день"
                });
                return;
            }

            // surrender with tribute: the weaker side is worn out (over 65) and the enemy over 1.5x stronger; 60% a day
            bool surrender = weak.WarWeariness > 65f && ratio > 1.5f;
            // white peace: both worn out (over 45), else the dice of a long war (over 12 days, 25%), diplomats (15%),
            // peaceful chiefs (friendliness over 0.7 after 3 days, 30%)
            float peaceful = (LeaderTrait(a, TraitFriendliness) + LeaderTrait(b, TraitFriendliness)) * 0.5f;
            bool tired = a.WarWeariness > 45f && b.WarWeariness > 45f;
            bool diplomats = TechTree.CanAlly(a) || TechTree.CanAlly(b);
            float none = 1f;
            if (days > 12) none *= 0.75f;
            if (diplomats) none *= 0.85f;
            if (peaceful > 0.7f && days > 3) none *= 0.7f;
            float white = tired ? 1f : 1f - none;
            float chance = surrender ? 0.6f + 0.4f * white : white;
            int toTired = Mathf.Max(FcDaysToWeariness(a.WarWeariness), FcDaysToWeariness(b.WarWeariness));

            string reason;
            if (tired) reason = "обидва поселення виснажені війною: мир без умов";
            else if (surrender) reason = "«" + weak.Name + "» виснажене (втома " + FcFmt(weak.WarWeariness) + "), а «" + strong.Name + "» сильніше в " + ratio.ToString("0.0") + "×: може здатися й платити данину";
            else
            {
                reason = null;
                if (days > 12) reason = FcJoin(reason, "війна затяглася (" + days + " дн.)");
                if (diplomats) reason = FcJoin(reason, "дипломати шукають миру");
                if (peaceful > 0.7f && days > 3) reason = FcJoin(reason, "миролюбні вожді");
                if (reason == null) reason = "сторони ще не втомилися від війни";
            }
            into.Add(new DiplomacyForecast
            {
                Actor = a, Other = b, Intent = DiplomacyIntent.Peace,
                Ready = tired || chance > 0f, Certain = tired, DailyChance = chance,
                Closeness01 = Mathf.Clamp01(Mathf.Max(Mathf.Min(a.WarWeariness, b.WarWeariness) / 45f, chance)),
                DaysEstimate = tired ? 0 : toTired,
                Measure = "втома від війни: «" + a.Name + "» " + FcFmt(a.WarWeariness) + ", «" + b.Name + "» " + FcFmt(b.WarWeariness) + " (мир, коли в обох понад 45)",
                Reason = reason + helperNote,
                Missing = tired ? null : "без умов помиряться, коли втома обох перевищить 45 (битви це прискорюють)"
            });
        }

        static bool FcBetter(DiplomacyForecast a, DiplomacyForecast b) => a.Ready != b.Ready ? a.Ready : a.Closeness01 > b.Closeness01;

        /// <summary>Days until value reaches target at 'trend' a day; -1 when it does not move towards it.</summary>
        static int FcDaysTo(float value, float target, float trend)
        {
            float gap = target - value;
            if (Mathf.Abs(gap) < 0.01f) return 0;
            if (Mathf.Abs(trend) < 0.01f || Mathf.Sign(gap) != Mathf.Sign(trend)) return -1;
            return Mathf.Min(999, Mathf.CeilToInt(gap / trend));
        }

        /// <summary>Days until war weariness passes 45 (DailyWars adds 1.5 a day at war; battles add more).</summary>
        static int FcDaysToWeariness(float weariness) => weariness > 45f ? 0 : Mathf.FloorToInt((45f - weariness) / 1.5f) + 1;

        static string FcFmt(float v) => Mathf.RoundToInt(v).ToString();

        static string FcJoin(string a, string b) => string.IsNullOrEmpty(a) ? b : a + "; " + b;

        static string FcTrend(float trend) =>
            Mathf.Abs(trend) < 0.05f ? "" : "; стосунки змінюються приблизно на " + trend.ToString("+0.0;-0.0") + " за день";

        static string FcTechName(TechId id)
        {
            var d = TechTree.Get(id);
            return d != null && !string.IsNullOrEmpty(d.Name) ? d.Name : "Дипломатія";
        }
    }
}
