using System.Collections.Generic;
using UnityEngine;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 30: the caravans are driven by real people of the home village (they were two painted mannequins).
    /// When a caravan sets out, up to two healthy grown-ups of the village (not leaders of a war band, prisoners, the
    /// possessed, the undertaker or a mother carrying her baby; at least two grown-ups stay at home) go with it: their
    /// figures leave the village, they walk beside the cart in their own look and clothes (CaravanView builds their
    /// models) and come back to the campfire with the payment. While away they do no work at home. Nobody free: no
    /// caravan. Caravans and their people are saved (Caravan is serializable, VillagerData.CaravanId30), so after a
    /// reload the carts are where they were and the same people walk with them.
    /// </summary>
    public sealed partial class SettlementManager
    {
        const int CaravanEscorts30 = 2;

        /// <summary>Stage 30: caravans on the road (diagnostics).</summary>
        public int CaravanCount30 => _caravans.Count;

        bool AssignEscorts30(Caravan c, SettlementRuntime home, int want)
        {
            if (c == null || home == null) return false;
            if (c.Escorts30 == null) c.Escorts30 = new List<int>();
            var pool = new List<VillagerData>();
            int grown = 0;
            foreach (var v in home.Residents)
            {
                if (v == null || !v.Alive) continue;
                var sp = SpeciesRegistry.Get(v.SpeciesId);
                var stage = sp.StageOf(v.AgeYears);
                if (stage == LifeStage.Adult || stage == LifeStage.Elder) grown++;
                if (stage != LifeStage.Adult || v.Possessed || v.Carried || v.IsCaptive || v.CampaignId != 0 || v.CaravanId30 != 0 || v.Undertaker) continue;
                if (v.Sick || v.Health < 50f || CarriesBaby30(home, v)) continue;
                pool.Add(v);
            }
            want = Mathf.Min(want, pool.Count, Mathf.Max(0, grown - 2));
            if (want <= 0 && pool.Count > 0 && grown >= 3) want = 1;
            if (want <= 0) return false;
            pool.Sort((a, b) => a.Id.CompareTo(b.Id));
            int start = Mathf.Abs(c.Id * 7) % pool.Count;   // not always the same people
            for (int k = 0; k < want; k++)
            {
                var v = pool[(start + k) % pool.Count];
                v.CaravanId30 = c.Id;
                c.Escorts30.Add(v.Id);
                ShowEscort30(v, false);
            }
            return c.Escorts30.Count > 0;
        }

        static bool CarriesBaby30(SettlementRuntime home, VillagerData v)
        {
            foreach (var ch in home.Residents) if (ch != null && ch.Alive && ch.CarrierId == v.Id) return true;
            return false;
        }

        void ShowEscort30(VillagerData v, bool visible)
        {
            var view = GetView(v.Id);
            if (view != null && view.gameObject.activeSelf != visible) view.gameObject.SetActive(visible);
        }

        /// <summary>The people stay with their cart (their position is the caravan's while they are away).</summary>
        void MoveEscorts30(Caravan c)
        {
            if (c.Escorts30 == null) return;
            Vector3 p = _planet.ApproxSurfacePoint(c.Position);
            for (int i = 0; i < c.Escorts30.Count; i++)
            {
                var v = GetVillager(c.Escorts30[i]);
                if (v == null || !v.Alive || v.CaravanId30 != c.Id) continue;
                v.PreviousPosition = v.Position;
                v.Position = p;
                v.Destination = p;
            }
        }

        /// <summary>The caravan is over (back home, or it could not go on): its people are at the home campfire again.</summary>
        void ReleaseEscorts30(Caravan c)
        {
            if (c == null || c.Escorts30 == null) return;
            float R = _planet.Data.Radius;
            for (int i = 0; i < c.Escorts30.Count; i++)
            {
                var v = GetVillager(c.Escorts30[i]);
                if (v == null || v.CaravanId30 != c.Id) continue;
                v.CaravanId30 = 0;
                var home = GetRuntime(v.SettlementId);
                if (home != null)
                {
                    Vector3 d = home.Camp.normalized;
                    SphericalMath.TangentBasis(d, out var t1, out var t2);
                    float a = (v.Id % 12) * 0.52f;
                    d = SphericalMath.Rotate(d, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), (2.5f + i) / R);
                    if (_planet.Data.IsWater(d)) d = home.Camp.normalized;
                    Vector3 p = _planet.ApproxSurfacePoint(d);
                    v.Position = v.PreviousPosition = v.Destination = p;
                }
                if (v.Alive) ShowEscort30(v, true);
            }
            c.Escorts30.Clear();
        }

        /// <summary>Caravans of a loaded save (null in older saves: none on the road, everybody at home).</summary>
        public void RestoreCaravans30(List<Caravan> list)
        {
            var alive = new HashSet<int>();
            if (list != null)
                foreach (var c in list)
                {
                    if (c == null) continue;
                    c.HomeRt = GetRuntime(c.FromId);
                    c.PartnerRt = GetRuntime(c.ToId);
                    if (c.HomeRt == null || c.PartnerRt == null) continue;
                    if (c.Escorts30 == null) c.Escorts30 = new List<int>();
                    if (c.Cargo == null) c.Cargo = new VillageLife.Economy.Stockpile();
                    if (c.Payment == null) c.Payment = new VillageLife.Economy.Stockpile();
                    _caravans.Add(c);
                    alive.Add(c.Id);
                    if (c.Id >= _nextCaravanId) _nextCaravanId = c.Id + 1;
                }
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (v == null || v.CaravanId30 == 0) continue;
                if (alive.Contains(v.CaravanId30)) { ShowEscort30(v, false); continue; }
                // the caravan was not saved (or is gone): the person is at home
                var lost = new Caravan { Id = v.CaravanId30 };
                lost.Escorts30.Add(v.Id);
                ReleaseEscorts30(lost);
            }
        }
    }
}
