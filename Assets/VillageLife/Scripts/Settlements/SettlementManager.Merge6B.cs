using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Fix pack 6B: two settlements become one - a close village conquered in war is annexed whole (War.Annex), and two
    /// long-allied close neighbours with very good relations may unite peacefully (DailyUnions6B, small daily chance).
    /// The smaller one hands over its people (with their homes and places), buildings, the nodes of its wells and fields,
    /// stock, knowledge and dangers; it leaves every diplomacy table and stays an empty shell that DailyAbandoned erases.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float UnionMinRelation = 80f;
        public const int UnionAllyDays = 20;
        public const float UnionChancePerDay = 0.03f;
        public const float AnnexFixedDistance = 90f;

        /// <summary>Runtime only (not saved): the day an alliance of a pair was first seen; after loading it counts again.</summary>
        readonly Dictionary<long, int> _allySince6B = new Dictionary<long, int>();

        static long PairKey6B(int a, int b) => a < b ? (long)a * 100000L + b : (long)b * 100000L + a;

        /// <summary>How far the absorbed village may lie: 2.5 radii of the survivor, at least 90 units.</summary>
        float MergeReach6B(SettlementData into) => Mathf.Max(AnnexFixedDistance, into.Radius * 2.5f);

        bool WarbandsInvolve6B(SettlementData s)
        {
            foreach (var o in _settlements)
                if (o != null && o != s && (HasWarbandBetween(s.Id, o.Id) || HasWarbandBetween(o.Id, s.Id))) return true;
            return false;
        }

        /// <summary>Why 'from' cannot join 'into' now (null = it can).</summary>
        string MergeBlocker6B(SettlementData into, SettlementData from)
        {
            if (into == null || from == null || into == from || into.Erased || from.Erased || into.Population == 0) return "немає поселення";
            if (into.SpeciesId != from.SpeciesId) return "різні народи";
            if (into.OnWater || from.OnWater) return "село на палях";
            float d = SphericalMath.ArcDistance(into.Center, from.Center, _planet.Data.Radius);
            if (d > MergeReach6B(into)) return "задалеко: " + d.ToString("0") + " од. (треба до " + MergeReach6B(into).ToString("0") + ")";
            if (WarbandsInvolve6B(into) || WarbandsInvolve6B(from)) return "триває військовий похід";
            return null;
        }

        /// <summary>Stage 67: calculates how many coins 'buyer' needs to peacefully purchase &amp; merge 'target'.</summary>
        public float BuyoutPrice67(SettlementData buyer, SettlementData target)
        {
            if (buyer == null || target == null) return 9999f;
            float basePrice = 40f + target.Population * 14f + (target.Buildings != null ? target.Buildings.Count * 9f : 0f) + (target.Techs != null ? target.Techs.Count * 6f : 0f);
            float rel = Relation(buyer, target);
            float discount = IsAllied(buyer, target) ? 0.68f : rel >= 30f ? 0.80f : rel >= 0f ? 0.92f : 1.15f;
            return Mathf.Max(60f, Mathf.Round(basePrice * discount));
        }

        /// <summary>Stage 67: purchases &amp; merges another settlement for treasury coins (peaceful economic annexation!).</summary>
        public bool BuyAndMergeSettlement67(SettlementData buyer, SettlementData target, out string message)
        {
            message = null;
            if (buyer == null || target == null || buyer == target || buyer.Erased || target.Erased || buyer.Population <= 0 || target.Population <= 0)
            { message = "Поселення недоступне для купівлі"; return false; }
            if (AtWar(buyer, target)) { message = "Не можна купити поселення під час війни — спершу укладіть мир"; return false; }
            if (WarbandsInvolve6B(buyer) || WarbandsInvolve6B(target)) { message = "Зараз триває військовий похід — зачекайте його завершення"; return false; }
            float price = BuyoutPrice67(buyer, target);
            if (buyer.Stock == null || buyer.Stock.Money < price)
            {
                message = "У скарбниці «" + buyer.Name + "» бракує монет (потрібно " + price.ToString("0") + ", зараз " + (buyer.Stock != null ? buyer.Stock.Money.ToString("0") : "0") + ")";
                return false;
            }
            buyer.Stock.Money -= price;
            LedgerOf(buyer.Id).MoneySpent += price;
            string boughtName = target.Name;
            int pop = target.Population;
            MergeSettlements6B(buyer, target, false);
            // Stage 68: preserve the bought settlement's name in a united compound name so it never vanishes!
            if (!string.IsNullOrEmpty(boughtName) && !buyer.Name.Contains(boughtName) && !buyer.Name.Contains("–"))
                buyer.Name = buyer.Name + "–" + boughtName;
            var brt = GetRuntime(buyer.Id);
            if (brt != null)
                foreach (var v in brt.Residents) if (v != null && v.Alive) v.Happiness = Mathf.Min(100f, v.Happiness + 8f);
            message = "КУПІВЛЯ ТА ОБ'ЄДНАННЯ: «" + buyer.Name + "» (приєднано «" + boughtName + "», " + pop + " мешк.) за " + price.ToString("0") + " монет!";
            Notifications.Post(message, buyer.Center);
            return true;
        }

        void MergeSettlements6B(SettlementData into, SettlementData from, bool conquest)
        {
            var irt = GetRuntime(into.Id);
            var frt = GetRuntime(from.Id);
            if (irt == null || frt == null) return;
            float R = _planet.Data.Radius;
            EnsureDiplomacy(from);
            EnsureCiv(from);
            if (AtWar(into, from)) EndWarPair(into, from);
            Transform root = _roots.TryGetValue(into.Id, out var rgo) && rgo != null ? rgo.transform : null;
            // 1. buildings keep their residents lists; the nodes of fields and wells go with them; views to the new root
            var moved = new List<BuildingData>(from.Buildings);
            from.Buildings.Clear();
            foreach (var b in moved)
            {
                if (b == null) continue;
                b.SettlementId = into.Id;
                irt.AddBuilding(b);
                var node = frt.GetNode(b.NodeId);
                if (node != null) { frt.RemoveNode(node); node.SettlementId = into.Id; irt.AddNode(node); }
                if (root != null && _buildingViews.TryGetValue(b.Id, out var bv) && bv != null) bv.transform.SetParent(root, true);
            }
            // 2. people stay where they are and keep their homes
            var people = new List<VillagerData>(frt.Residents);
            foreach (var v in people)
            {
                if (v == null) continue;
                int home = v.HomeBuildingId;
                _brain.StopCurrent(v, frt);
                frt.RemoveResident(v);
                v.SettlementId = into.Id;
                v.HomeBuildingId = home;
                v.DecisionCounter = v.Id % VillagerBrain.DecisionInterval;
                irt.AddResident(v);
                var hb = irt.GetBuilding(home);
                if (hb != null && !hb.Residents.Contains(v.Id)) hb.Residents.Add(v.Id);
                if (conquest) v.Happiness = Mathf.Max(0f, v.Happiness - 10f);
                if (root != null && _views.TryGetValue(v.Id, out var view) && view != null) view.transform.SetParent(root, true);
            }
            foreach (var v in _villagerList)
                if (v != null && v.HomeSettlementBeforeCapture == from.Id) v.HomeSettlementBeforeCapture = into.Id;   // prisoners go home to the united village
            // 3. stock (every food kind, wood, stone, wool, coins)
            var fs = from.Stock;
            var ts = into.Stock;
            for (int k = 0; k < FoodInfo.Count; k++)
            {
                float a = fs.GetFood((FoodKind)k);
                if (a > 0f) ts.AddFood((FoodKind)k, a);
            }
            ts.Wood += fs.Wood; ts.Stone += fs.Stone; ts.Wool += fs.Wool; ts.Money += fs.Money;
            from.Stock = new Stockpile { Berries = 0f, Wood = 0f };
            // 4. knowledge, dens (their models move along), water of the absorbed site, territory
            foreach (int t in from.Techs) if (!into.Techs.Contains(t)) into.Techs.Add(t);
            foreach (var z in from.Dangers)
            {
                if (z == null || into.Dangers.Exists(x => x.Id == z.Id)) continue;
                into.Dangers.Add(z);
                if (root != null && _dangerObjects.TryGetValue(z.Id, out var den) && den != null) den.transform.SetParent(root, true);
            }
            from.Dangers.Clear();
            if (root != null)
                foreach (var p in SiteSurvey.FindShorePoints(_planet.Data, from.Center, from.Radius * 1.5f, 3))
                    if (irt.FindWaterAnywhere(p, 10f) == null)
                        WorldDecorator.CreateWaterPoint(root, _planet, CreateNode(irt, ResourceType.Water, p, 0f, 0f));
            if (from.HasWater) into.HasWater = true;
            // Stage 26: the dead come along too: bodies waiting for burial and every cemetery of the absorbed village,
            // which stays where it is with all its graves (it used to vanish with the empty shell)
            InheritCemeteries26(irt, frt);
            float dist = SphericalMath.ArcDistance(into.Center, from.Center, R);
            into.Radius = Mathf.Max(into.Radius, dist * 0.6f + 10f + from.Radius * 0.3f);   // Stage 26: no cap: the borders take in both villages
            // 5. diplomacy: the survivor inherits the contacts, the absorbed name leaves every table and caravan
            for (int i = 0; i < from.Contacts.Count; i++)
            {
                var o = GetSettlement(from.Contacts[i]);
                if (o == null || o == into || o.Erased || AreInContact(into, o)) continue;
                AddContact(into, o, i < from.ContactRelations.Count ? from.ContactRelations[i] : 0f, false);
            }
            CleanDiplomacy6B(from);
            // Stage 71 (report 151412): immediately erase the absorbed shell so it NEVER shows up as "Abandoned" — it is now 100% part of `into`!
            from.AbsorbedBy = into.Id;
            from.ExtinctReported = true;
            from.LeaderId = -1;
            from.TributeTo = -1;
            from.AbandonedDay = _clock.State.Day;
            from.Erased = true;
            if (_roots.TryGetValue(from.Id, out var oldRoot) && oldRoot != null)
            {
                Destroy(oldRoot);
                _roots.Remove(from.Id);
            }
            if (_deckViews.TryGetValue(from.Id, out var oldDeck) && oldDeck != null)
            {
                Destroy(oldDeck);
                _deckViews.Remove(from.Id);
            }
            Walkways.RemoveOwner(from.Id);
            BuildWalkways(into);
            _roadsDirty = true;
            _allySince6B.Remove(PairKey6B(into.Id, from.Id));
        }

        void CleanDiplomacy6B(SettlementData gone)
        {
            foreach (var o in _settlements)
            {
                if (o == null || o == gone) continue;
                EnsureDiplomacy(o);
                EnsureCiv(o);
                if (AtWar(o, gone)) EndWarPair(o, gone);
                o.Allies.Remove(gone.Id);
                o.Truces.RemoveAll(t => t.OtherId == gone.Id);
                if (o.TributeTo == gone.Id) o.TributeTo = -1;
                int i = o.Contacts.IndexOf(gone.Id);
                if (i < 0) continue;
                o.Contacts.RemoveAt(i);
                if (i < o.ContactRelations.Count) o.ContactRelations.RemoveAt(i);
                if (i < o.ContactQuarrel.Count) o.ContactQuarrel.RemoveAt(i);
                if (o.ContactTradesToday != null && i < o.ContactTradesToday.Count) o.ContactTradesToday.RemoveAt(i);
            }
            gone.Allies.Clear();
            gone.Truces.Clear();
            gone.Contacts.Clear();
            gone.ContactRelations.Clear();
            gone.ContactQuarrel.Clear();
            if (gone.ContactTradesToday != null) gone.ContactTradesToday.Clear();
            for (int k = _caravans.Count - 1; k >= 0; k--)
                if (_caravans[k].FromId == gone.Id || _caravans[k].ToId == gone.Id) RemoveCaravanAt(k);
        }

        /// <summary>Daily: long-allied close neighbours with relations of 80+ may unite (3% a day, one union a day).</summary>
        void DailyUnions6B(int day)
        {
            for (int i = 0; i < _settlements.Count; i++)
            {
                var a = _settlements[i];
                if (a == null || a.Erased || a.Population == 0) continue;
                EnsureCiv(a);
                for (int k = 0; k < a.Allies.Count; k++)
                {
                    var b = GetSettlement(a.Allies[k]);
                    if (b == null || b.Id <= a.Id || b.Erased || b.Population == 0) continue;
                    long key = PairKey6B(a.Id, b.Id);
                    if (!_allySince6B.TryGetValue(key, out int since)) { _allySince6B[key] = day; continue; }
                    if (day - since < UnionAllyDays || AtWar(a, b) || Relation(a, b) < UnionMinRelation) continue;
                    var into = a.Population >= b.Population ? a : b;
                    var from = into == a ? b : a;
                    if (MergeBlocker6B(into, from) != null || _rng.NextDouble() >= UnionChancePerDay) continue;
                    string fromName = from.Name;
                    int pop = from.Population;
                    MergeSettlements6B(into, from, false);
                    Notifications.Post("ОБ'ЄДНАННЯ: давні союзники «" + into.Name + "» і «" + fromName + "» стали одним поселенням «" + into.Name +
                                       "»: " + pop + " мешк. перейшли разом із хатами й запасами.", into.Center);
                    return;   // the lists changed: one union a day
                }
            }
            var stale = new List<long>();
            foreach (var kv in _allySince6B)
            {
                var a = GetSettlement((int)(kv.Key / 100000L));
                var b = GetSettlement((int)(kv.Key % 100000L));
                if (a == null || b == null || !IsAllied(a, b)) stale.Add(kv.Key);
            }
            foreach (long k in stale) _allySince6B.Remove(k);
        }

        /// <summary>Fix pack (UI) forecast, kind «Об'єднання»: every allied pair and how far it is from a union.</summary>
        void ForecastUnions6B(List<DiplomacyForecast> into)
        {
            int day = _clock.State.Day;
            foreach (var a in _settlements)
            {
                if (a == null || a.Erased || a.Population == 0) continue;
                EnsureCiv(a);
                foreach (int id in a.Allies)
                {
                    var b = GetSettlement(id);
                    if (b == null || b.Id <= a.Id || b.Erased || b.Population == 0) continue;
                    var big = a.Population >= b.Population ? a : b;
                    var small = big == a ? b : a;
                    int days = _allySince6B.TryGetValue(PairKey6B(a.Id, b.Id), out int since) ? day - since : 0;
                    float rel = Relation(a, b);
                    string block = MergeBlocker6B(big, small);
                    bool ready = block == null && days >= UnionAllyDays && rel >= UnionMinRelation;
                    var miss = new List<string>();
                    if (rel < UnionMinRelation) miss.Add("стосунки " + rel.ToString("0") + " з " + UnionMinRelation.ToString("0"));
                    if (days < UnionAllyDays) miss.Add("союз " + days + " з " + UnionAllyDays + " дн.");
                    if (block != null) miss.Add(block);
                    into.Add(new DiplomacyForecast
                    {
                        Actor = big, Other = small, Intent = DiplomacyIntent.Union, Ready = ready, Certain = false,
                        DailyChance = ready ? UnionChancePerDay : 0f,
                        Closeness01 = Mathf.Clamp01(0.5f * Mathf.Clamp01(rel / UnionMinRelation) + 0.5f * Mathf.Clamp01(days / (float)UnionAllyDays)),
                        DaysEstimate = !ready && block == null && rel >= UnionMinRelation ? Mathf.Max(0, UnionAllyDays - days) : -1,
                        Measure = "стосунки " + rel.ToString("0") + "/" + UnionMinRelation.ToString("0") + ", у союзі " + days + "/" + UnionAllyDays + " дн.",
                        Reason = "давні союзники-сусіди з дуже добрими стосунками можуть мирно стати одним поселенням",
                        Missing = ready ? null : string.Join("; ", miss)
                    });
                }
            }
        }
    }
}
