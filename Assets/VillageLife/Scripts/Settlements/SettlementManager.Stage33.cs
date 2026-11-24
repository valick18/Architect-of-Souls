using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Jobs;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 33.
    /// <para>Fields (report «показувати як на полях працюють люди»): the ploughman walks the furrows, a new place every
    /// hour (FieldWorkSpot33), the harvesters gather among the rows (UtilityScorer.FieldSpot33).</para>
    /// <para>Family names by trade (report «сім'я працювала лісорубами — жителі почали називати їх так-то, мельник
    /// мельником»): every day the village notes what each grown-up does (a trade, or the workshop / field he works at). After
    /// 14 days in a row of the same work the people may start calling the family after it: the head of the family (a
    /// married man, or a grown-up without a spouse), the spouse and the unmarried children who carry the old name get the
    /// new one (Рубан, Рибалко, Тесленко, Каменяр, Мельник, Пекаренко, Пасічник, Орач...). A name the god gave is never
    /// changed. The family tree and the life story show it.</para>
    /// </summary>
    public sealed partial class SettlementManager
    {
        const int TradeNameDays33 = 14;

        Vector3 FieldWorkSpot33(BuildingData b, SettlementRuntime rt, int step)
        {
            float R = _planet.Data.Radius;
            Vector3 up = b.Position.normalized;
            SphericalMath.TangentBasis(up, out var t1, out _);
            Vector3 fwd = Vector3.ProjectOnPlane(DoorOf(b, rt).normalized - up, up);
            if (fwd.sqrMagnitude < 1e-12f) fwd = t1;
            fwd.Normalize();
            Vector3 side = Vector3.Cross(up, fwd).normalized;
            int s = Mathf.Abs(step) % 8;
            int row = s / 2;                                                   // four furrows
            float along = ((s % 2 == 0) == (row % 2 == 0)) ? -2.3f : 2.3f;    // along one furrow, back along the next
            float across = -2.1f + row * 1.4f;
            return (up + (fwd * across + side * along) * (1f / R)).normalized;
        }

        void NoteTrade33(VillagerData w, BuildingData b)
        {
            if (w == null || b == null) return;
            w.TradeBuilding33 = b.Id;
            w.TradeBuildingType33 = (int)b.Type;
            w.TradeBuildingDay33 = _clock.State.Day;
        }

        static string TradeSurname33(int trade)
        {
            if (trade >= 100)
            {
                switch ((BuildingType)(trade - 100))
                {
                    case BuildingType.Windmill: case BuildingType.Watermill: return "Мельник";
                    case BuildingType.Bakery: return "Пекаренко";
                    case BuildingType.Apiary: return "Пасічник";
                    case BuildingType.Winery: return "Винник";
                    case BuildingType.Dairy: return "Сироватко";
                    case BuildingType.Smokehouse: return "Коптенко";
                    case BuildingType.Farm: return "Орач";
                }
                return null;
            }
            switch ((Profession)trade)
            {
                case Profession.Woodcutter: return "Рубан";
                case Profession.Fisher: return "Рибалко";
                case Profession.Builder: return "Тесленко";
                case Profession.Miner: return "Каменяр";
                case Profession.Hunter: return "Стрілець";
                case Profession.Herder: return "Пастушенко";
                case Profession.Healer: return "Знахаренко";
                case Profession.Scholar: return "Писаренко";
                case Profession.Explorer: return "Мандрика";
                case Profession.Gatherer: return "Ягідко";
            }
            return null;
        }

        static string TradeWhat33(int trade)
        {
            if (trade >= 100)
            {
                switch ((BuildingType)(trade - 100))
                {
                    case BuildingType.Windmill: case BuildingType.Watermill: return "меле зерно на млині";
                    case BuildingType.Bakery: return "пече хліб";
                    case BuildingType.Apiary: return "доглядає бджіл";
                    case BuildingType.Winery: return "робить вино";
                    case BuildingType.Dairy: return "робить сир";
                    case BuildingType.Smokehouse: return "коптить м'ясо й рибу";
                    case BuildingType.Farm: return "оре поле";
                }
                return "працює";
            }
            var def = ProfessionCatalog.Get((Profession)trade);
            return def != null && !string.IsNullOrEmpty(def.Verb) ? def.Verb : "працює";
        }

        void TradeNames33(SettlementRuntime rt)
        {
            if (rt == null || rt.Data == null) return;
            int day = _clock.State.Day;
            var people = new List<VillagerData>(rt.Residents);
            foreach (var v in people)
            {
                if (v == null || !v.Alive || v.IsCaptive) continue;
                var stage = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
                if (stage != LifeStage.Adult && stage != LifeStage.Elder) continue;
                if (v.TradeLastDay33 == day) continue;
                v.TradeLastDay33 = day;
                int trade = v.TradeBuildingType33 >= 0 && v.TradeBuildingDay33 >= day - 1 ? 100 + v.TradeBuildingType33
                          : v.Profession != Profession.None ? (int)v.Profession : -1;
                if (trade < 0 || TradeSurname33(trade) == null) { v.Trade33 = -1; v.TradeDays33 = 0; continue; }
                if (trade == v.Trade33) v.TradeDays33++;
                else { v.Trade33 = trade; v.TradeDays33 = 1; }
                if (v.TradeDays33 < TradeNameDays33 || v.FamilyNameByGod33) continue;
                var spouse = v.SpouseId >= 0 ? GetVillager(v.SpouseId) : null;
                if (spouse != null && !spouse.Alive) spouse = null;
                if (v.Gender == Gender.Female && spouse != null) continue;   // a wife's family goes by her husband
                string name = TradeSurname33(trade);
                string old = v.FamilyName ?? "";
                if (name == old || _rng.NextDouble() > 0.2) continue;
                var renamed = new List<VillagerData> { v };
                if (spouse != null && (spouse.FamilyName ?? "") == old && !spouse.FamilyNameByGod33) renamed.Add(spouse);
                foreach (var o in people)
                {
                    if (o == null || !o.Alive || o == v || o == spouse || o.FamilyNameByGod33) continue;
                    if (o.FatherId != v.Id && o.MotherId != v.Id) continue;
                    if (o.SpouseId >= 0 || (o.FamilyName ?? "") != old) continue;   // married children keep their own family
                    renamed.Add(o);
                }
                foreach (var o in renamed)
                {
                    o.FamilyName = name;
                    var rec = GenealogyBook.Get(o.Id);
                    if (rec != null) rec.FamilyName = name;
                    SyncStatueNames68(o);
                }
                AddHistory(v, day, "люди почали звати родину «" + name + "»: " + v.FirstName + " так довго " + TradeWhat33(trade));
                Notifications.Post("«" + rt.Data.Name + "»: " + v.FirstName + " " + old + " так довго " + TradeWhat33(trade) +
                                   ", що люди почали звати всю родину «" + name + "»");
            }
        }
    }
}
