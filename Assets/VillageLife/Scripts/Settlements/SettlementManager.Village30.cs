using System.Collections.Generic;
using UnityEngine;
using VillageLife.Animals;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 30 (owner's requests):
    /// - One cemetery of a fixed greatest size (MaxCemeteryRadius30, never onto houses, fields or the pasture). When it is
    ///   full, a new grave takes the place of the oldest one; every burial stays in the cemetery list (CemeteryView.VisualSlot).
    /// - Surplus livestock is sold to a trading partner with a caravan (the animals are driven to the buyer, the caravan
    ///   brings the payment) or slaughtered for meat (AnimalManager.ManageHerd30).
    /// - Garden plots are no longer cleared as "built ground" (that removed every plot an hour after the garden was
    ///   fenced, so nothing could be planted); gardens left without plots get them back (RepairGardens30).
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float MaxCemeteryRadius30 = 11f;

        /// <summary>The widest the own cemetery may be: MaxCemeteryRadius30 and a clear metre to every building and the pasture.</summary>
        float MaxYardRadius30(SettlementRuntime rt)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            float room = MaxCemeteryRadius30;
            foreach (var b in s.Buildings)
            {
                if (b == null) continue;
                float foot = b.Type == BuildingType.Farm ? FieldHalf * 1.42f : BuildingCatalog.Footprint(b.Type);
                room = Mathf.Min(room, SphericalMath.ArcDistance(b.Position, s.Cemetery, R) - foot - 1f);
            }
            if (s.HasPasture) room = Mathf.Min(room, SphericalMath.ArcDistance(s.Pasture, s.Cemetery, R) - PastureRadiusOf(s) - 1f);
            return Mathf.Max(CemeteryView.FenceRadius, Mathf.Floor(room * 2f) * 0.5f);
        }

        /// <summary>For the cemetery window: graves that can be seen (one per place) and all burials.</summary>
        public int VisibleGraves30(SettlementData s, int yard)
        {
            if (s == null || s.Graves == null) return 0;
            int cap = CemeteryView.CapacityFor(YardRadius(s, yard));
            var places = new HashSet<int>();
            foreach (var g in s.Graves) if (g != null && g.Yard == yard && g.HasSlot && g.Slot >= 0) places.Add(CemeteryView.VisualSlot(g.Slot, cap));
            return places.Count;
        }

        // ------------------------------------------------------------------ livestock

        static float LivestockPrice30(AnimalData a) =>
            4f + a.Info.Meat * 1.5f + (a.Info.Product != AnimalProduct.None ? 6f : 0f);

        /// <summary>
        /// Sells the first animals of the list to the best trading partner (in contact, not quarrelling, not at war, with
        /// room for them): they are driven to the buyer and a caravan goes along and brings the payment. Returns how many.
        /// </summary>
        public int SellLivestock30(SettlementRuntime from, List<AnimalData> animals)
        {
            var am = AnimalManager.Instance;
            if (am == null || from == null || animals == null || animals.Count == 0) return 0;
            var s = from.Data;
            EnsureDiplomacy(s);
            SettlementRuntime buyer = null;
            float best = float.MaxValue;
            int buyerRoom = 0;
            for (int k = 0; k < s.Contacts.Count; k++)
            {
                var b = GetRuntime(s.Contacts[k]);
                if (b == null || b == from || b.Population == 0 || b.Data.Erased) continue;
                if (s.ContactRelations[k] <= TradeMinRelation || s.ContactQuarrel[k] || AtWar(s, b.Data)) continue;
                if (CaravanBetween(s.Id, b.Data.Id)) continue;
                int room = (b.Data.HasPasture ? PastureCapacity(b.Data) : 6) - am.TameCount(b.Data.Id);
                if (room <= 0) continue;
                float score = SphericalMath.ArcDistance(s.Center, b.Data.Center, _planet.Data.Radius) - room * 10f;
                if (score < best) { best = score; buyer = b; buyerRoom = room; }
            }
            if (buyer == null) return 0;
            int n = Mathf.Min(animals.Count, buyerRoom);
            var c = new Caravan { Id = _nextCaravanId++, FromId = s.Id, ToId = buyer.Data.Id, Banner = s.Banner, HomeRt = from, PartnerRt = buyer };
            if (!AssignEscorts30(c, from, CaravanEscorts30)) return 0;   // nobody can drive the herd: kept (or slaughtered)
            var kinds = new Dictionary<string, int>();
            for (int i = 0; i < n; i++)
            {
                var a = animals[i];
                c.LivestockValue30 += LivestockPrice30(a);
                string name = AnimalManager.KindName(a.Kind).ToLowerInvariant();
                kinds[name] = kinds.TryGetValue(name, out var q) ? q + 1 : 1;
                am.TransferTame30(a, buyer.Data.Id);
            }
            var parts = new List<string>();
            foreach (var kv in kinds) parts.Add(kv.Key + " " + kv.Value);
            c.LivestockHead30 = n;
            c.LivestockText30 = "худобу (" + string.Join(", ", parts) + ")";
            StartLeg(c, from.Camp, buyer.Camp);
            _caravans.Add(c);
            Notifications.Post("«" + s.Name + "»: загони переповнені, караван жене на продаж до «" + buyer.Data.Name + "» " + c.LivestockText30, s.Center);
            return n;
        }

        // ------------------------------------------------------------------ gardens

        /// <summary>A fenced garden whose plots were lost (cleared by the old rule, an older save) gets its plots back.</summary>
        void RepairGardens30(SettlementRuntime rt)
        {
            if (rt.Population == 0) return;
            float R = _planet.Data.Radius;
            for (int i = 0; i < rt.Data.Buildings.Count; i++)
            {
                var b = rt.Data.Buildings[i];
                if (b == null || b.Type != BuildingType.Garden || b.CropStage != 1 || !b.Usable || b.Burned) continue;
                bool any = false;
                foreach (var n in rt.Nodes)
                    if (n != null && FloraInfo.IsGarden(n.Flora) && SphericalMath.ArcDistance(n.Position, b.Position, R) < 3.5f) { any = true; break; }
                if (any) continue;
                b.CropStage = 0;
                CreateGardenPlots27(rt, b);
            }
        }
    }
}
