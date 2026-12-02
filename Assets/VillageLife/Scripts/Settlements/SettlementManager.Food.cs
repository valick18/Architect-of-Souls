using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>Stage 18: per-settlement food book-keeping for the storehouse window (yesterday's figures, per FoodKind).</summary>
    public sealed class FoodLedger
    {
        public readonly float[] Produced = new float[FoodInfo.Count], Consumed = new float[FoodInfo.Count], Sold = new float[FoodInfo.Count];
        public readonly float[] Bought = new float[FoodInfo.Count], Spoiled = new float[FoodInfo.Count];
        public readonly float[] Made = new float[FoodInfo.Count], Used = new float[FoodInfo.Count];   // today, crafting
        public readonly float[] SoldToday = new float[FoodInfo.Count], BoughtToday = new float[FoodInfo.Count], SpoiledToday = new float[FoodInfo.Count];
        public readonly float[] Last = new float[FoodInfo.Count];
        public bool HasLast;
        public float MoneyEarned, MoneySpent;
    }

    /// <summary>
    /// Stage 18: farming, food crafts, bees and the food market.
    /// Fields: every finished field grows one crop (chosen by the village from what it lacks, the climate, the
    /// season and its technologies; the god can choose): soil is prepared and sown by a farmer, the crop sprouts,
    /// grows, ripens and is harvested by the villagers like any other work (the harvest goes to its own kind in the
    /// store). Workshops (windmill, bakery, dairy, smokehouse, pantry) need a worker standing at the door and
    /// turn raw food into lasting food. Apiaries make honey from flowers and pollinate the fields around them.
    /// Every day food spoils, the ledger is closed and the winter reserve is computed; only what is above the
    /// reserve may be sold.
    /// </summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Units of food one person eats in a day (two meals and a snack).</summary>
        public const float EatPerDay = 2.4f;
        readonly Dictionary<int, FoodLedger> _ledgers = new Dictionary<int, FoodLedger>();

        public FoodLedger LedgerOf(int settlementId)
        {
            if (!_ledgers.TryGetValue(settlementId, out var l)) { l = new FoodLedger(); _ledgers[settlementId] = l; }
            return l;
        }

        static Season NowSeason() => GameRoot.Instance != null && GameRoot.Instance.Clock != null ? GameRoot.Instance.Clock.State.Season : Season.Summer;
        static int NowDayOfSeason() => GameRoot.Instance != null && GameRoot.Instance.Clock != null ? (GameRoot.Instance.Clock.State.Day - 1) % SimulationTime.DaysPerSeason : 0;

        /// <summary>Food the village must keep for the coming lean months (whole winter in autumn, the rest of it in winter).</summary>
        public float WinterReserve(SettlementRuntime rt)
        {
            float pop = Mathf.Max(1, rt.Population);
            int left = SimulationTime.DaysPerSeason - NowDayOfSeason();
            float days;
            switch (NowSeason())
            {
                case Season.Autumn: days = SimulationTime.DaysPerSeason + left * 0.5f; break;
                case Season.Winter: days = left + 1f; break;
                case Season.Summer: days = SimulationTime.DaysPerSeason * 0.6f; break;
                default: days = 3f; break;
            }
            return pop * EatPerDay * days * 0.8f + pop * 2f;
        }

        /// <summary>How much of a kind may be sold without touching the reserve (perishables keep two days' worth).</summary>
        public float Sellable(SettlementRuntime rt, FoodKind k)
        {
            var st = rt.Stock;
            float have = st.GetFood(k);
            if (have < 2f) return 0f;
            float total = Mathf.Max(1f, st.Food + st.GetFood(FoodKind.Wheat) + st.GetFood(FoodKind.Flour));
            float reserve = WinterReserve(rt);
            float surplus = total - reserve;
            if (surplus <= 0f) return 0f;
            float share = have / total;
            float keep = FoodInfo.Keeps(k) ? reserve * share : Mathf.Min(have, rt.Population * EatPerDay * 2f * share * 3f);
            return Mathf.Max(0f, Mathf.Min(have - keep, surplus * share * 1.5f));
        }

        /// <summary>Market price of a kind here: dearer when scarce, cheaper when plentiful.</summary>
        public float PriceAt(SettlementRuntime rt, FoodKind k)
        {
            float have = rt.Stock.GetFood(k);
            float want = Mathf.Max(2f, rt.Population * (FoodInfo.Edible(k) ? 1.5f : 0.8f));
            float ratio = Mathf.Clamp((want + 4f) / (have + 4f), 0.4f, 2.6f);
            float hunger = rt.Stock.Food < WinterReserve(rt) * 0.5f && FoodInfo.Edible(k) ? 1.4f : 1f;
            return FoodInfo.BasePrice(k) * ratio * hunger;
        }

        /// <summary>Stage 68: If a settlement is low on food, wood, or stone and has coins, it buys supplies from a peaceful neighbor with surplus!</summary>
        void DailyResourcePurchase68(SettlementRuntime rt)
        {
            var buyer = rt.Data;
            if (buyer == null || buyer.Erased || rt.Population <= 0 || buyer.Stock == null || buyer.Stock.Money < 18f) return;
            bool needFood = buyer.Stock.Food < rt.Population * 4.2f;
            bool needWood = !needFood && buyer.Stock.Wood < 14f;
            bool needStone = !needFood && !needWood && buyer.Stock.Stone < 10f;
            if (!needFood && !needWood && !needStone) return;

            SettlementData seller = null;
            float bestSurplus = 0f;
            for (int i = 0; i < _settlements.Count; i++)
            {
                var s = _settlements[i];
                if (s == null || s == buyer || s.Erased || s.Population <= 0 || s.Stock == null) continue;
                if (AtWar(buyer, s)) continue;
                float surplus = needFood ? (s.Stock.Food - s.Population * 7f)
                              : needWood ? (s.Stock.Wood - 35f)
                              : (s.Stock.Stone - 25f);
                if (surplus > 18f && surplus > bestSurplus) { bestSurplus = surplus; seller = s; }
            }
            if (seller == null) return;
            float qty = Mathf.Min(25f, bestSurplus * 0.4f);
            float price = Mathf.Round(qty * 0.8f);
            if (buyer.Stock.Money < price) return;

            buyer.Stock.Money -= price;
            seller.Stock.Money += price;
            string resName;
            if (needFood)
            {
                float taken = 0f;
                for (int k = 0; k < FoodInfo.Count && taken < qty; k++)
                {
                    var fk = (FoodKind)k;
                    float avail = seller.Stock.GetFood(fk);
                    if (avail <= 2f) continue;
                    float take = Mathf.Min(qty - taken, avail * 0.5f);
                    seller.Stock.AddFood(fk, -take);
                    buyer.Stock.AddFood(fk, take);
                    taken += take;
                }
                resName = Mathf.RoundToInt(taken) + " їжі";
            }
            else if (needWood)
            {
                seller.Stock.Wood -= qty;
                buyer.Stock.Wood += qty;
                resName = Mathf.RoundToInt(qty) + " деревини";
            }
            else
            {
                seller.Stock.Stone -= qty;
                buyer.Stock.Stone += qty;
                resName = Mathf.RoundToInt(qty) + " каменю";
            }
            Notifications.Post("ТОРГІВЛЯ: «" + buyer.Name + "» купило " + resName + " у «" + seller.Name + "» за " + price.ToString("0") + " монет.", buyer.Center);
        }

        // ---------------------------------------------------------------- hourly

        void HourlyFood(SettlementRuntime rt)
        {
            var s = rt.Data;
            int pop = rt.Population;
            int workers = 0;
            foreach (var b in s.Buildings)
            {
                if (b == null) continue;
                b.Producing = false;
                if (!b.Usable || b.Burned || b.UnderConstruction) { ReleaseWorker(b); continue; }
                if (b.Type == BuildingType.Farm) TickField(rt, b, ref workers);
                else if (b.Type == BuildingType.Greenhouse)
                {
                    // Stage 68: Glass Greenhouse grows fresh vegetables YEAR-ROUND (even in harsh Winter!)
                    b.Producing = true;
                    float chemBonus = TechTree.Has(s, TechId.Chemistry) ? 1.20f : 1f;
                    rt.Stock.AddFood((b.Id & 1) == 0 ? FoodKind.Potato : FoodKind.Cabbage, 1.35f * chemBonus);
                }
                else if (IsWorkshop(b.Type)) TickWorkshop(rt, b, ref workers);
                else if (b.Type == BuildingType.Watchtower) TickTower34(rt, b, ref workers);   // Stage 34: a sentry on the tower
                else if (b.Type == BuildingType.Barn || b.Type == BuildingType.Pen) TickBarn34(rt, b, ref workers); // Stage 34 + 81: livestock raised in barns & pens!
            }
            // Stage 70: Hospital (4 tiers + Doctor) & Library (2 tiers + adult reading)
            HourlyCivic70(rt, ref workers);
            // Stage 68: Auto-plan a Greenhouse once «Теплиці» tech is unlocked
            if (TechTree.Has(s, TechId.Greenhouses) && pop >= 8)
            {
                int gh = 0;
                foreach (var b in s.Buildings) if (b != null && b.Type == BuildingType.Greenhouse) gh++;
                if (gh < 2 && _rng.NextDouble() < 0.06)
                {
                    var spot = FindBuildingSpot(rt, BuildingType.Greenhouse);
                    if (spot.HasValue) PlaceBuilding(rt, BuildingType.Greenhouse, spot.Value, false);
                }
            }
        }

        static bool IsWorkshop(BuildingType t) =>
            t == BuildingType.Windmill || t == BuildingType.Bakery || t == BuildingType.Dairy || t == BuildingType.Smokehouse || t == BuildingType.Pantry || t == BuildingType.Apiary ||
            t == BuildingType.Watermill || t == BuildingType.Winery;

        /// <summary>
        /// Keeps one villager at the building (walks there, then works with a gesture). True when the worker is there now.
        /// Never takes the god's people, mourners, bearers, the sick, the hungry or someone the god gave an order.
        /// </summary>
        bool TendBuilding(SettlementRuntime rt, BuildingData b, Gesture gesture, ref int workers)
        {
            int max = Mathf.Max(2, rt.Population / 2);
            var w = b.WorkerId >= 0 ? rt.GetVillager(b.WorkerId) : null;
            if (w != null && !CanWork(w)) { ReleaseWorker(b); w = null; }
            if (w != null && WorkShifts.IsRestTime(w, rt)) { ReleaseWorker(b); w = null; }   // fix pack: the shift changes at dusk and dawn
            // Fix pack 3: the worker is eating or drinking: the workshop waits this hour (OrderMove used to drag him away)
            if (w != null && VillagerBrain.IsTendingNeeds(w)) { workers++; return false; }
            bool night = rt.IsNightAt(b.Position);
            if (w == null)
            {
                if (workers >= max || rt.Population < 3) return false;
                float best = float.MaxValue;
                foreach (var o in rt.Residents)
                {
                    if (!CanWork(o) || IsBusyElsewhere(rt, o)) continue;
                    if (o.Action != ActionType.Idle && o.Action != ActionType.Wander && o.Action != ActionType.Rest && o.Action != ActionType.Socialize && o.Action != ActionType.Work) continue;
                    if (WorkShifts.IsRestTime(o, rt)) continue;   // fix pack: nobody is fetched in their own rest time
                    float d = SphericalMath.ArcDistance(o.Position, b.Position, _planet.Data.Radius);
                    if (!night && WorkShifts.IsNightShift(o, rt)) d += 15f;   // by day the day shift goes first
                    if (o.TradeBuilding33 == b.Id) d -= 12f;   // Stage 33: the one who worked here before comes again (the miller, the baker)
                    else if (o.Profession != Jobs.Profession.None && o.Profession != Jobs.Profession.Builder) d += 25f;
                    if (d < best) { best = d; w = o; }
                }
                if (w == null) return false;
                b.WorkerId = w.Id;
            }
            workers++;
            // Stage 33 (report: «показувати як на полях працюють люди, а не входять всередину як у дім»): the ploughman walks the
            // furrows of the field, a new place every hour, instead of standing at its gate
            Vector3 spot = b.Type == BuildingType.Farm ? FieldWorkSpot33(b, rt, w.Id + (int)(_clock.State.TotalMinutes / 60.0))
                                                     : SphericalMath.MoveTowards(b.DoorPosition.sqrMagnitude > 0.5f ? b.DoorPosition : b.Position, b.Position, -0.6f / _planet.Data.Radius);
            float dist = SphericalMath.ArcDistance(w.Position, spot, _planet.Data.Radius);
            float reach = b.Type == BuildingType.Farm ? 4.4f : 2.2f;
            bool onField = b.Type == BuildingType.Farm && SphericalMath.ArcDistance(w.Position, b.Position, _planet.Data.Radius) <= 4.4f;
            if (dist > reach && !onField)
            {
                if (w.Action != ActionType.MoveOrder || SphericalMath.ArcDistance(w.Destination, spot, _planet.Data.Radius) > 2f) _brain.OrderMove(w, rt, spot);
                return false;
            }
            HoldVillager(w, 50f, b.Position);
            var view = GetView(w.Id);
            if (gesture != Gesture.None && view != null && view.CurrentGesture == Gesture.None) view.PlayGesture(gesture, 3f);
            NoteTrade33(w, b);   // Stage 33: the people remember who works where (family names by trade)
            return true;
        }

        bool CanWork(VillagerData o)
        {
            if (o == null || !o.Alive || o.Possessed || o.Carried || o.Brawling || o.Undertaker || o.CampaignId != 0 || o.BurnMinutes > 0f || o.Sick) return false;
            if (VillagerBrain.HasCriticalNeed(o) || o.Need(NeedType.Sleep) < 20f) return false;
            if (VillagerBrain.HasUrgentNeed(o)) return false;   // Fix pack 3: hungry / thirsty workers are let go to eat and drink
            var stage = SpeciesRegistry.Get(o.SpeciesId).StageOf(o.AgeYears);
            if (stage != LifeStage.Adult && stage != LifeStage.Teen) return false;
            return !IsObeying(o);
        }

        bool IsBusyElsewhere(SettlementRuntime rt, VillagerData o)
        {
            foreach (var b in rt.Data.Buildings) if (b != null && b.WorkerId == o.Id) return true;
            return false;
        }

        void ReleaseWorker(BuildingData b)
        {
            if (b.WorkerId < 0) return;
            var w = GetVillager(b.WorkerId);
            b.WorkerId = -1;
            if (w != null) w.HoldUntil = 0;
        }

        // ---------------------------------------------------------------- fields

        /// <summary>Crops this village knows how to grow.</summary>
        public bool KnowsCrop(SettlementData s, CropKind c)
        {
            switch (c)
            {
                case CropKind.Wheat: return TechTree.Has(s, TechId.Farming);
                case CropKind.Rice: return TechTree.Has(s, TechId.RiceFarming);
                case CropKind.Flowers: return TechTree.Has(s, TechId.Floriculture);
                case CropKind.Grapes: return TechTree.Has(s, TechId.Viticulture);
                default: return TechTree.Has(s, TechId.Gardening);
            }
        }

        public static string CropLockReason(CropKind c)
        {
            switch (c)
            {
                case CropKind.Wheat: return "Потрібна технологія «Землеробство».";
                case CropKind.Rice: return "Потрібна технологія «Рисівництво».";
                case CropKind.Flowers: return "Потрібна технологія «Квітникарство».";
                case CropKind.Grapes: return "Потрібна технологія «Виноградарство».";
            }
            return "Потрібна технологія «Городництво».";
        }

        /// <summary>The god (or the council) chooses what a field grows. The field is ploughed again for the new crop.</summary>
        public bool SetCrop(BuildingData b, CropKind c, out string message)
        {
            message = null;
            var rt = GetRuntime(b.SettlementId);
            if (rt == null || b.Type != BuildingType.Farm) return false;
            if (!KnowsCrop(rt.Data, c)) { message = "Заблоковано: " + CropLockReason(c); return false; }
            b.Crop = (int)c;
            b.CropStage = 0;
            b.CropDays = 0f;
            var n = rt.GetNode(b.NodeId);
            if (n != null) { n.Amount = 0f; n.RegenPerDay = 0f; n.Crop = c == CropKind.Flowers ? -1 : (int)CropInfo.Product(c); }
            message = "«" + rt.Data.Name + "»: поле засіють — " + CropInfo.Name(c).ToLowerInvariant();
            return true;
        }

        CropKind ChooseCrop(SettlementRuntime rt, BuildingData field)
        {
            var s = rt.Data;
            var sample = _planet.Data.Sample(field.Position);
            var season = NowSeason();
            int[] count = new int[CropInfo.Count];
            bool apiary = false, mill = false;
            foreach (var b in s.Buildings)
            {
                if (b == null) continue;
                if (b.Type == BuildingType.Farm && b != field && b.Crop >= 0 && b.Crop < CropInfo.Count) count[b.Crop]++;
                if (b.Type == BuildingType.Apiary) apiary = true;
                if (b.Type == BuildingType.Windmill) mill = true;
            }
            bool water = ShoreUtil.NearestWater(_planet.Data, field.Position, 14f, out _, out _);
            CropKind best = CropKind.Wheat;
            float bestScore = -1f;
            for (int i = 0; i < CropInfo.Count; i++)
            {
                var c = (CropKind)i;
                if (!KnowsCrop(s, c)) continue;
                float score = CropInfo.Climate(c, sample.TemperatureC, sample.Moisture);
                if (!CropInfo.CanSow(c, season)) score *= 0.35f;
                if (c == CropKind.Rice && !water) score *= 0.2f;
                if (c == CropKind.Flowers)
                {
                    // Stage 30: flower fields were almost never sown: without an apiary the first one scored half of a
                    // poor food crop and any further one 0.05, so a village that knew «Квітникарство» grew none.
                    // Now a village of 6+ keeps one flower field (and one more for every 6 fields), more eagerly with bees.
                    int fields = 0;
                    foreach (var bb in s.Buildings) if (bb != null && bb.Type == BuildingType.Farm) fields++;
                    int want = rt.Population >= 6 ? 1 + fields / 6 : 0;
                    score = count[i] < want ? score * (apiary ? 2.6f : 1.8f) : 0.05f;
                }
                else
                {
                    var product = CropInfo.Product(c);
                    float have = s.Stock.GetFood(product);
                    float need = Mathf.Clamp01(1f - have / (rt.Population * 3f + 10f));
                    score *= 0.6f + need;
                    if (c == CropKind.Wheat && mill) score *= 1.4f;
                    if (FoodInfo.Keeps(product) && season == Season.Summer) score *= 1.2f;   // winter is coming
                }
                score /= 1f + count[i] * 0.8f;   // variety: not every field the same
                score *= 0.9f + (float)_rng.NextDouble() * 0.2f;
                if (score > bestScore) { bestScore = score; best = c; }
            }
            return best;
        }

        /// <summary>Is there a working apiary within reach of this point (bees pollinate, +20% harvest).</summary>
        bool Pollinated(SettlementData s, Vector3 at)
        {
            foreach (var b in s.Buildings)
                if (b != null && b.Type == BuildingType.Apiary && b.Usable && !b.Burned && SphericalMath.ArcDistance(b.Position, at, _planet.Data.Radius) < 40f) return true;
            return false;
        }

        void TickField(SettlementRuntime rt, BuildingData b, ref int workers)
        {
            var s = rt.Data;
            if (b.Crop < 0)
            {
                if (!TechTree.Has(s, TechId.Farming)) return;
                var c = ChooseCrop(rt, b);
                SetCrop(b, c, out _);
            }
            var crop = (CropKind)Mathf.Clamp(b.Crop, 0, CropInfo.Count - 1);
            var node = rt.GetNode(b.NodeId);
            if (node != null)
            {
                node.RegenPerDay = 0f;
                node.Crop = crop == CropKind.Flowers ? -1 : (int)CropInfo.Product(crop);
            }
            var season = NowSeason();
            var sample = _planet.Data.Sample(b.Position);
            float climate = CropInfo.Climate(crop, sample.TemperatureC + _planet.Data.SeasonalOffset(b.Position, (NowDayOfSeason() + (int)season * 7) / 28f), sample.Moisture);
            // Stage 76A: Strict 4-season realistic field lifecycle
            // Winter = dormant snow-dusted bare furrows (Greenhouses still produce year-round!)
            // Spring = ploughing (0) -> sowing (1) -> sprouts (2)
            // Summer = growing (3) -> ripening (4)
            // Autumn = ready harvest (5) -> farmers harvest & physically carry crops to Storehouse -> stubble (6)
            if (season == Season.Winter)
            {
                ReleaseWorker(b);
                if (node != null) node.Amount = 0f;
                b.CropStage = 0;
                b.CropDays = 0f;
                b.Producing = false;
                return;
            }

            switch (b.CropStage)
            {
                case 0:   // Spring: ploughing
                case 1:   // Spring: sowing
                    if (season == Season.Autumn)
                    {
                        // Too late in autumn to sow a fresh crop; wait for spring
                        if (node != null) node.Amount = 0f;
                        b.Producing = false;
                        return;
                    }
                    bool tended = TendBuilding(rt, b, Gesture.Dig, ref workers);
                    if (tended || rt.Population >= 8)
                    {
                        b.CropDays += tended ? 0.35f : 0.22f;
                        b.Producing = true;
                        if (b.CropDays >= 0.25f)
                        {
                            b.CropDays = 0f;
                            b.CropStage++;
                            if (b.CropStage == 2) ReleaseWorker(b);
                        }
                    }
                    return;
                case 2: case 3: case 4:
                {
                    if (season == Season.Summer && _rng.NextDouble() < 0.12) TendBuilding(rt, b, Gesture.Dig, ref workers);
                    else ReleaseWorker(b);

                    // Stage progression tightly aligned with Spring -> Summer -> Autumn
                    float speed = season == Season.Summer ? 1.25f : season == Season.Autumn ? 1.8f : 0.9f;
                    if (s.IsRaining) speed *= 1.1f;
                    else if (NaturalEvents78.IsDroughtActive && !TechTree.Has(s, TechId.Irrigation)) speed *= 0.45f;
                    if (TechTree.Has(s, TechId.Irrigation)) speed *= 1.15f;
                    bool watered = ShoreUtil.NearestWater(_planet.Data, b.Position, 14f, out _, out _);
                    if (watered) speed *= 1.15f;
                    b.CropDays += speed * Mathf.Max(0.25f, climate) / 24f;

                    if (season == Season.Spring)
                    {
                        b.CropStage = b.CropDays >= 2.2f ? 3 : 2;
                    }
                    else if (season == Season.Summer)
                    {
                        b.CropStage = b.CropDays >= 5.2f ? 4 : 3;
                    }
                    else // Season.Autumn: ripen into full harvest!
                    {
                        b.CropStage = 5;
                        if (node != null && crop != CropKind.Flowers)
                        {
                            float yield = CropInfo.BaseYield(crop) * TechTree.FarmYieldFactor(s) * Mathf.Clamp(climate, 0.45f, 1.4f) * (Pollinated(s, b.Position) ? 1.2f : 1f) * (watered ? 1.25f : 1f);
                            node.MaxAmount = Mathf.Max(node.MaxAmount, yield);
                            node.Amount = yield;
                            Notifications.Post("«" + s.Name + "»: осінній урожай дозрів — " + CropInfo.FieldName(crop).ToLowerInvariant() + ", люди йдуть збирати", b.Position);
                        }
                    }
                    return;
                }
                case 5:   // Autumn: ready for physical harvest & carry to storehouse
                    if (crop == CropKind.Flowers) return;
                    if (node == null || node.Amount < 1f)
                    {
                        b.CropStage = 6;
                        b.CropDays = 0f;
                        if (node != null) node.Amount = 0f;
                    }
                    return;
                default:  // Stage 6: harvested stubble until next spring
                    if (node != null) node.Amount = 0f;
                    if (season == Season.Spring)
                    {
                        b.CropDays = 0f;
                        b.CropStage = 0;
                        if (_rng.NextDouble() < 0.5) SetCrop(b, ChooseCrop(rt, b), out _);
                    }
                    return;
            }
        }

        // ---------------------------------------------------------------- workshops

        void TickWorkshop(SettlementRuntime rt, BuildingData b, ref int workers)
        {
            var st = rt.Stock;
            var led = LedgerOf(rt.Data.Id);
            var season = NowSeason();
            float day = rt.IsNightAt(b.Position) ? 0f : 1f;
            switch (b.Type)
            {
                case BuildingType.Apiary:
                {
                    if (season == Season.Winter || day == 0f) return;
                    float flowers = 0.5f;
                    foreach (var f in rt.Data.Buildings)
                        if (f != null && f.Type == BuildingType.Farm && f.Crop == (int)CropKind.Flowers && f.CropStage >= 4 &&
                            SphericalMath.ArcDistance(f.Position, b.Position, _planet.Data.Radius) < 45f) flowers += 0.6f;
                    float honey = 0.12f * Mathf.Min(flowers, 2.3f) * (season == Season.Summer ? 1.3f : 1f);
                    st.AddFood(FoodKind.Honey, honey);
                    led.Made[(int)FoodKind.Honey] += honey;
                    b.Producing = true;
                    if (_rng.NextDouble() < 0.15) TendBuilding(rt, b, Gesture.Pet, ref workers);
                    return;
                }
                case BuildingType.Windmill: Craft(rt, b, FoodKind.Wheat, 4f, FoodKind.Flour, 3.2f, Gesture.Hammer, ref workers); return;
                case BuildingType.Watermill:   // Stage 21: only by water, faster than the windmill
                    if (!ShoreUtil.NearestWater(_planet.Data, b.Position, 16f, out _, out _)) { ReleaseWorker(b); return; }
                    Craft(rt, b, FoodKind.Wheat, 6f, FoodKind.Flour, 5f, Gesture.Hammer, ref workers); return;
                case BuildingType.Winery: Craft(rt, b, FoodKind.Grapes, 3f, FoodKind.Wine, 2f, Gesture.Hammer, ref workers); return;
                case BuildingType.Bakery: Craft(rt, b, FoodKind.Flour, 2f, FoodKind.Bread, 3f, Gesture.Hammer, ref workers); return;
                case BuildingType.Dairy:
                    if (!Craft(rt, b, FoodKind.Milk, 3f, FoodKind.Cheese, 2f, Gesture.Hammer, ref workers)) return;
                    if (_rng.NextDouble() < 0.35) { st.AddFood(FoodKind.Butter, 1f); led.Made[(int)FoodKind.Butter] += 1f; }
                    return;
                case BuildingType.Smokehouse:
                    if (st.Meat >= 2f) Craft(rt, b, FoodKind.Meat, 2f, FoodKind.SmokedMeat, 2f, Gesture.Hammer, ref workers);
                    else Craft(rt, b, FoodKind.Fish, 2f, FoodKind.SmokedFish, 2f, Gesture.Hammer, ref workers);
                    return;
                case BuildingType.Pantry:
                    if (st.GetFood(FoodKind.Fruit) >= 2f) Craft(rt, b, FoodKind.Fruit, 2f, FoodKind.DriedFruit, 1.6f, Gesture.Hammer, ref workers);
                    else if (st.Berries > rt.Population * 2f + 3f) Craft(rt, b, FoodKind.Berries, 3f, FoodKind.Jam, 2f, Gesture.Hammer, ref workers);
                    return;
            }
        }

        /// <summary>One hour of a workshop: input -> output, full speed with a worker at the door, slow without.</summary>
        bool Craft(SettlementRuntime rt, BuildingData b, FoodKind input, float inAmount, FoodKind output, float outAmount, Gesture gesture, ref int workers)
        {
            var st = rt.Stock;
            if (st.GetFood(input) < 1f) { ReleaseWorker(b); return false; }
            bool here = TendBuilding(rt, b, gesture, ref workers);
            float rate = here ? 1f : 0.25f;
            if (rt.IsNightAt(b.Position) && !here) rate *= 0.3f;   // fix pack: with a worker of the night shift at the door it runs at full speed
            float use = Mathf.Min(st.GetFood(input), inAmount * rate);
            if (use <= 0.01f) return false;
            st.AddFood(input, -use);
            float made = outAmount * use / inAmount * TechTree.GeneralWorkBonus(rt.Data);
            st.AddFood(output, made);
            var led = LedgerOf(rt.Data.Id);
            led.Used[(int)input] += use;
            led.Made[(int)output] += made;
            b.Producing = here || rate > 0.2f;
            return true;
        }

        // ---------------------------------------------------------------- daily

        void DailyFood(SettlementRuntime rt)
        {
            DailyResourcePurchase68(rt);
            var st = rt.Stock;
            var led = LedgerOf(rt.Data.Id);
            float decay = TechTree.FoodDecayFactor(rt.Data);
            float eaten = rt.Population * EatPerDay;
            float edible = Mathf.Max(1f, st.Food);
            for (int i = 0; i < FoodInfo.Count; i++)
            {
                var k = (FoodKind)i;
                // the five old kinds already spoil in DailyTechEffects; the new ones spoil here
                bool old = k == FoodKind.Berries || k == FoodKind.Fish || k == FoodKind.Meat || k == FoodKind.Milk || k == FoodKind.Eggs;
                float have = st.GetFood(k);
                float spoil = old ? 0f : have * FoodInfo.SpoilPerDay(k) * decay;
                if (spoil > 0f) st.AddFood(k, -spoil);
                led.SpoiledToday[i] += spoil;
                float now = st.GetFood(k);
                float consumed = FoodInfo.Edible(k) ? eaten * Mathf.Clamp01(have / edible) : 0f;
                float delta = led.HasLast ? now - led.Last[i] : 0f;
                float produced = Mathf.Max(0f, delta + consumed + led.SoldToday[i] + led.SpoiledToday[i] - led.BoughtToday[i] - led.Made[i] + led.Used[i]) + led.Made[i];
                led.Produced[i] = produced;
                led.Consumed[i] = consumed + led.Used[i];
                led.Sold[i] = led.SoldToday[i];
                led.Bought[i] = led.BoughtToday[i];
                led.Spoiled[i] = led.SpoiledToday[i];
                led.Last[i] = now;
                led.SoldToday[i] = led.BoughtToday[i] = led.SpoiledToday[i] = led.Made[i] = led.Used[i] = 0f;
            }
            led.HasLast = true;
            st.Money += rt.Population * 0.25f * (TechTree.Has(rt.Data, TechId.Currency) ? 2f : 1f);   // crafts and small trade at home
            // Wild fruit trees and bushes around the village give fruit in summer and autumn.
            var season = NowSeason();
            if (season == Season.Summer || season == Season.Autumn)
            {
                int trees = 0;
                foreach (var n in rt.Nodes) if (n != null && n.Type == ResourceType.Wood && !n.Felled) trees++;
                float fruit = Mathf.Min(6f, trees * 0.08f) * (TechTree.Has(rt.Data, TechId.Gathering) ? 1.3f : 1f);
                if (fruit > 0.2f) { st.AddFood(FoodKind.Fruit, fruit); led.Made[(int)FoodKind.Fruit] += fruit; }
            }
            if (season == Season.Autumn && NowDayOfSeason() == 0)
                Notifications.Post("«" + rt.Data.Name + "»: осінь — люди запасаються на зиму (потрібно ≈" + WinterReserve(rt).ToString("0") + " їжі, є " + st.Food.ToString("0") + ")", rt.Camp);
        }

        /// <summary>Stage 18: what the council plans for food: storehouse first, then mill, bakery, smokehouse, pantry, dairy, apiary.</summary>
        BuildingType? PlanFoodBuilding(SettlementRuntime rt, int pop)
        {
            var s = rt.Data;
            int fields = 0, stores = 0, mills = 0, bakeries = 0, dairies = 0, smoke = 0, pantries = 0, apiaries = 0, flowers = 0;
            foreach (var b in s.Buildings)
            {
                if (b == null) continue;
                switch (b.Type)
                {
                    case BuildingType.Farm: fields++; if (b.Crop == (int)CropKind.Flowers) flowers++; break;
                    case BuildingType.Storehouse: stores++; break;
                    case BuildingType.Windmill: mills++; break;
                    case BuildingType.Bakery: bakeries++; break;
                    case BuildingType.Dairy: dairies++; break;
                    case BuildingType.Smokehouse: smoke++; break;
                    case BuildingType.Pantry: pantries++; break;
                    case BuildingType.Apiary: apiaries++; break;
                }
            }
            var season = NowSeason();
            var st = s.Stock;
            bool winterSoon = season == Season.Summer || season == Season.Autumn;
            if (stores == 0 && pop >= 3) return BuildingType.Storehouse;
            if (TechTree.Has(s, TechId.Farming) && fields < 1 + pop / 6 && st.Food < WinterReserve(rt) * 1.3f) return BuildingType.Farm;
            if (mills == 0 && BuildingCatalog.Unlocked(BuildingType.Windmill, s) && (st.GetFood(FoodKind.Wheat) > 6f || fields > 0)) return BuildingType.Windmill;
            if (bakeries == 0 && BuildingCatalog.Unlocked(BuildingType.Bakery, s) && mills > 0) return BuildingType.Bakery;
            if (smoke == 0 && BuildingCatalog.Unlocked(BuildingType.Smokehouse, s) && winterSoon && st.Meat + st.Fish > 6f) return BuildingType.Smokehouse;
            if (pantries == 0 && BuildingCatalog.Unlocked(BuildingType.Pantry, s) && winterSoon && pop >= 6) return BuildingType.Pantry;
            if (dairies == 0 && BuildingCatalog.Unlocked(BuildingType.Dairy, s) && st.Milk > 4f) return BuildingType.Dairy;
            if (apiaries == 0 && BuildingCatalog.Unlocked(BuildingType.Apiary, s) && pop >= 6) return BuildingType.Apiary;
            if (!HasBuildingOf(s, BuildingType.Winery) && BuildingCatalog.Unlocked(BuildingType.Winery, s) && st.GetFood(FoodKind.Grapes) > 8f) return BuildingType.Winery;   // Stage 21
            if (stores < 2 && pop >= 18) return BuildingType.Storehouse;
            return null;
        }

        static bool HasBuildingOf(SettlementData s, BuildingType t)
        {
            foreach (var b in s.Buildings) if (b != null && b.Type == t) return true;
            return false;
        }

        /// <summary>True when the village has a finished storehouse (its goods are shown there, not in the basket by the fire).</summary>
        public bool HasStorehouse(SettlementData s)
        {
            foreach (var b in s.Buildings) if (b != null && b.Type == BuildingType.Storehouse && b.Usable && !b.Burned) return true;
            return false;
        }
    }
}
