using System.Collections.Generic;
using UnityEngine;
using VillageLife.Economy;
using VillageLife.Villagers;

namespace VillageLife.Settlements
{
    /// <summary>Stage 30: a war party on the road or in battle, as written into the save.</summary>
    [System.Serializable]
    public sealed class WarbandRecord30
    {
        public int Id, FromId, ToId, Phase;
        public Vector3 Start, End, Position, Heading;
        public float Distance, Travelled, BattleMinutes;
        public Stockpile Loot = new Stockpile();
        public Color Banner = Color.white;
        public List<int> Members = new List<int>();
        public List<int> Defenders = new List<int>();
    }

    /// <summary>
    /// Stage 30: war campaigns are saved. They were runtime only: after a reload every warrior stood at home, the war
    /// went on but the march, the battle under way and the loot carried home were lost. Now each warband is written
    /// with its phase (march / battle / way home), its leg, the place it has reached, the battle time left, the loot,
    /// its warriors (and prisoners walking with it) and the defenders it is fighting; after loading they go on from
    /// exactly there (the warriors' own positions are saved with them). Only the god's presence in a body is not
    /// restored (possession never is), so a band the god led marches on without him. Bands whose village is gone, or
    /// whose members are all gone, are dropped and their people are at home. Older saves: no bands, as before.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public List<WarbandRecord30> CaptureWarbands30()
        {
            var list = new List<WarbandRecord30>();
            foreach (var wb in _warbands)
            {
                if (wb == null) continue;
                var rec = new WarbandRecord30
                {
                    Id = wb.Id, FromId = wb.FromId, ToId = wb.ToId, Phase = wb.Phase,
                    Start = wb.Start, End = wb.End, Position = wb.Position, Heading = wb.Heading,
                    Distance = wb.Distance, Travelled = wb.Travelled, BattleMinutes = wb.BattleMinutes,
                    Loot = wb.Loot ?? new Stockpile(), Banner = wb.Banner
                };
                foreach (var m in wb.Members) if (m != null && m.Alive) rec.Members.Add(m.Id);
                foreach (var d in wb.Defenders) if (d != null && d.Alive) rec.Defenders.Add(d.Id);
                if (rec.Members.Count > 0) list.Add(rec);
            }
            return list;
        }

        /// <summary>Puts the saved war parties back on the road (after the villagers and their views exist).</summary>
        public void RestoreWarbands30(List<WarbandRecord30> list)
        {
            if (list == null) return;
            foreach (var rec in list)
            {
                if (rec == null || rec.Members == null) continue;
                var home = GetRuntime(rec.FromId);
                if (home == null) continue;
                var wb = new Warband
                {
                    Id = rec.Id, FromId = rec.FromId, ToId = rec.ToId, Phase = Mathf.Clamp(rec.Phase, 0, 2),
                    Start = rec.Start, End = rec.End, Position = rec.Position, Heading = rec.Heading,
                    Distance = rec.Distance, Travelled = rec.Travelled, BattleMinutes = rec.BattleMinutes,
                    Loot = rec.Loot ?? new Stockpile(), Banner = rec.Banner, LedByGod = false,
                    HomeRt = home, TargetRt = GetRuntime(rec.ToId)
                };
                foreach (int id in rec.Members)
                {
                    var v = GetVillager(id);
                    if (v == null || !v.Alive || v.SettlementId != rec.FromId || v.CampaignId != 0) continue;
                    v.CampaignId = wb.Id;
                    v.Action = ActionType.Wander;
                    v.Phase = ActionPhase.Moving;
                    v.HasLookAt = false;
                    if (_views.TryGetValue(v.Id, out var view) && view != null) view.transform.SetParent(transform, true);   // visible far from home
                    wb.Members.Add(v);
                }
                if (wb.Members.Count == 0) continue;
                if (wb.TargetRt == null && wb.Phase != 2) { wb.Phase = 2; StartWarbandLeg(wb, wb.Position, home.Camp); }   // the enemy is gone: home
                if (wb.Phase == 1 && rec.Defenders != null)
                    foreach (int id in rec.Defenders)
                    {
                        var d = GetVillager(id);
                        if (d == null || !d.Alive || d.CampaignId != 0) continue;
                        d.CampaignId = -wb.Id;   // defending against this warband
                        wb.Defenders.Add(d);
                    }
                _warbands.Add(wb);
                if (wb.Id >= _nextWarbandId) _nextWarbandId = wb.Id + 1;
            }
        }

        /// <summary>Stage 81: D-Day amphibious landing — deploys real soldiers from an assault ship onto an enemy beach.</summary>
        public int SpawnNavalAssaultWarband81(int fromId, int toId, Vector3 beachWaterDir, int maxCount)
        {
            var home = GetRuntime(fromId);
            var target = GetRuntime(toId);
            if (home == null || target == null || home == target) return 0;

            Vector3 landDir = Vector3.Slerp(beachWaterDir.normalized, target.Camp.normalized, 0.22f).normalized;
            if (_planet != null && _planet.Data.IsWater(landDir))
                landDir = Vector3.Slerp(beachWaterDir.normalized, target.Camp.normalized, 0.55f).normalized;

            var chosen = new List<VillagerData>();
            for (int i = 0; i < home.Residents.Count && chosen.Count < maxCount; i++)
            {
                var v = home.Residents[i];
                if (v == null || !v.Alive || v.Carried || v.CampaignId != 0 || v.IsCaptive || v.ReturningHome) continue;
                if (DraftWeight(v, DraftRule(home.Data)) <= 0f) continue;
                chosen.Add(v);
            }
            if (chosen.Count == 0) return 0;

            var wb = new Warband
            {
                Id = _nextWarbandId++,
                FromId = fromId,
                ToId = toId,
                Phase = 0,
                Banner = Color.HSVToRGB((fromId * 0.27f) % 1f, 0.72f, 0.88f),
                HomeRt = home,
                TargetRt = target
            };

            for (int i = 0; i < chosen.Count; i++)
            {
                var v = chosen[i];
                v.CampaignId = wb.Id;
                v.Position = landDir;
                v.Action = ActionType.Wander;
                v.Phase = ActionPhase.Moving;
                v.HasLookAt = false;
                if (_views.TryGetValue(v.Id, out var view) && view != null)
                {
                    view.transform.SetParent(transform, true);
                    if (_planet != null) view.transform.position = _planet.ApproxSurfacePoint(landDir);
                }
                wb.Members.Add(v);
            }

            StartWarbandLeg(wb, landDir, target.Camp);
            _warbands.Add(wb);
            return chosen.Count;
        }
    }
}
