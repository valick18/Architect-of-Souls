using System;
using System.Collections.Generic;
using UnityEngine;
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
    /// A trade caravan in flight (runtime only: caravans on the road are not saved). Plain data, ticked by the
    /// SettlementManager whether rendered or not; a CaravanView only visualises it. Goes from its home campfire to
    /// the partner along the great circle, hands over the cargo, then walks back with the payment.
    /// </summary>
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

        public float Progress01 => Distance > 0.001f ? Mathf.Clamp01(Travelled / Distance) : 1f;
        public Stockpile Goods => Returning ? Payment : Cargo;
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

        void ChangeRelation(SettlementData a, SettlementData b, float delta) => SetRelation(a, b, Relation(a, b) + delta);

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
            DailyTrade();
            int count = _runtimes.Count; // migration adds runtimes: new colonies wait for tomorrow
            for (int i = 0; i < count; i++) TryMigrate(_runtimes[i], day);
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
                PartnerRt = to
            };
            StartLeg(c, from.Camp, to.Camp);
            _caravans.Add(c); // announced on arrival (one toast per trade)
            return true;
        }

        void StartLeg(Caravan c, Vector3 from, Vector3 to)
        {
            c.Start = from.normalized;
            c.End = to.normalized;
            c.Distance = SphericalMath.ArcDistance(c.Start, c.End, _planet.Data.Radius);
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
                c.PreviousPosition = c.Position;
                if (c.LoadMinutes > 0f) { c.LoadMinutes -= minutes; continue; }   // Stage 21: loading
                c.Travelled += CaravanSpeed * minutes;
                if (c.Travelled < c.Distance)
                {
                    c.Position = SphericalMath.MoveTowards(c.Start, c.End, c.Travelled / radius);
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
            string brought = DescribeGoods(c.Cargo);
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
            if (pop < 6 || !(pop > s.Beds + 6 || pop > 35)) return;
            if (day - s.LastMigrationDay < MigrationIntervalDays) return;
            s.LastMigrationDay = day; // also when nobody leaves: try again in 3 days
            var sp = SpeciesRegistry.Get(s.SpeciesId);
            _migrants.Clear();
            if (!PickMigrants(rt, sp, _migrants)) { _migrants.Clear(); return; }
            if (!FindMigrationSite(s, sp, out Vector3 site)) { _migrants.Clear(); return; }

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
            int target = 2 + _rng.Next(3);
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
            // 3) single young adults join (or form the whole group when there is no couple)
            int offset = residents.Count > 0 ? _rng.Next(residents.Count) : 0;
            for (int i = 0; i < residents.Count && result.Count < target; i++)
            {
                var v = residents[(i + offset) % residents.Count];
                if (result.Contains(v) || v.IsMarried || !IsYoungAdult(v, sp) || HasYoungChildren(v, rt, sp)) continue;
                result.Add(v);
            }
            if (result.Count < 2) return false;
            while (result.Count > 2 && rt.Population - result.Count < 4) result.RemoveAt(result.Count - 1);
            return rt.Population - result.Count >= 4;
        }

        /// <summary>
        /// Good land 80-160 units away. CanFoundAt's spacing (6 settlement radii) would forbid any spot that close
        /// to the mother village, so migration uses a relaxed spacing of max(80, 3 radii) from every settlement.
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
            return bestScore >= 25f;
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
            if (_views.TryGetValue(v.Id, out var view) && view != null && _roots.TryGetValue(to.Data.Id, out var root) && root != null)
                view.transform.SetParent(root.transform, true);
            // Stage 23: a mother (or whoever carries it) takes her baby along
            foreach (var ch in from.Residents.ToArray())
            {
                if (ch == null || ch == v || !ch.Alive || !SpeciesRegistry.Get(ch.SpeciesId).IsInfant(ch.AgeYears)) continue;
                if (ch.CarrierId == v.Id || ch.CarrierId < 0 && ch.MotherId == v.Id) { MoveVillagerTo(ch, from, to); ch.CarrierId = v.Id; ch.Position = ch.PreviousPosition = ch.Destination = v.Position; }
            }
        }
    }
}
