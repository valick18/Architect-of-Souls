using UnityEngine;
using VillageLife.Villagers;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 28: keeps the genealogy (GenealogyBook) in step with the life of the planet: every person who appears
    /// (born, created, resurrected, loaded), every union and its end, every death and disappearance. After loading an
    /// older save the book is filled from what is known: the living, the graves, the bodies and the missing (their
    /// saved data holds the parents and children). Information only: it never limits marriages or births.
    /// </summary>
    public sealed partial class SettlementManager
    {
        void RegisterPerson28(VillagerData v, SettlementRuntime rt)
        {
            if (v == null) return;
            GenealogyBook.Register(v, _clock != null ? _clock.State.Day : 1, rt != null ? rt.Data.Name : null);
        }

        /// <summary>Fills the book with everybody known from graves, bodies and the missing (only what it does not know yet).</summary>
        void BootstrapGenealogy28()
        {
            foreach (var s in _settlements)
            {
                if (s == null) continue;
                if (s.Graves != null)
                    foreach (var g in s.Graves)
                    {
                        if (g == null || g.Raised || string.IsNullOrEmpty(g.Json)) continue;
                        var d = Parse28(g.Json);
                        if (d != null && GetVillager(d.Id) == null) GenealogyBook.RegisterDead(d, g.BuriedDay, g.Cause, false, s.Name);
                    }
                if (s.Corpses != null)
                    foreach (var c in s.Corpses)
                    {
                        if (c == null || string.IsNullOrEmpty(c.Json)) continue;
                        var d = Parse28(c.Json);
                        if (d != null && GetVillager(d.Id) == null) GenealogyBook.RegisterDead(d, c.DiedDay, c.Cause, false, s.Name);
                    }
                if (s.Missing != null)
                    foreach (var m in s.Missing)
                    {
                        if (m == null || m.Raised || string.IsNullOrEmpty(m.Json)) continue;
                        var d = Parse28(m.Json);
                        if (d != null && GetVillager(d.Id) == null) GenealogyBook.RegisterDead(d, m.DiedDay, m.Cause, true, m.SettlementName);
                    }
            }
        }

        static VillagerData Parse28(string json)
        {
            try { return JsonUtility.FromJson<VillagerData>(json); } catch { return null; }
        }

        /// <summary>Daily: love affairs enter the book as unions, unions that ended without a word are closed.</summary>
        void DailyGenealogy28(int day)
        {
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (v == null || !v.Alive) continue;
                if (v.LoverId >= 0) GenealogyBook.BeginUnion(v.Id, v.LoverId, day, false);
                if (v.SpouseId >= 0) GenealogyBook.BeginUnion(v.Id, v.SpouseId, day, true);
            }
            GenealogyBook.Sync(_villagerList, day);
        }
    }
}
