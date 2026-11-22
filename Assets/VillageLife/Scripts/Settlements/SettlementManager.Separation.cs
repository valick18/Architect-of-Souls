using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 25: people never stand inside each other. The crowd resolver only bends the path of a walker; people who
    /// stand still, and every fighter (battles move them straight at the nearest foe, so several of them used to end up
    /// on one spot), are kept apart here after each tick: a pair closer than its gap is pushed apart along the line
    /// between them (each half the overlap; the god's body is never pushed, it only pushes). Gaps: 0.62 for people,
    /// 0.95 in a fight, 1.05 between two opponents of a fistfight, 0.5 for two people talking to each other.
    /// Sleepers indoors, carried people, babies and people in the water are left alone. A spatial hash keeps it cheap.
    /// </summary>
    public sealed partial class SettlementManager
    {
        const float SepCell = 1.2f;
        readonly Dictionary<long, List<VillagerData>> _sepGrid = new Dictionary<long, List<VillagerData>>();
        readonly List<List<VillagerData>> _sepPool = new List<List<VillagerData>>();
        readonly List<VillagerData> _sepList = new List<VillagerData>();
        readonly HashSet<long> _fistPairs = new HashSet<long>();

        static long SepKey(int x, int y, int z) => ((long)(x & 0x1FFFFF) << 42) | ((long)(y & 0x1FFFFF) << 21) | (long)(z & 0x1FFFFF);
        static long PairKey(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        bool SepEligible(VillagerData v)
        {
            if (v == null || !v.Alive || v.Carried || v.CarrierId >= 0) return false;
            if (v.Action == ActionType.Sleep && v.Phase == ActionPhase.Performing) return false;   // indoors / lying
            if (SpeciesRegistry.Get(v.SpeciesId).IsInfant(v.AgeYears)) return false;
            bool fighter = v.Brawling || v.CampaignId != 0 || v.Action == ActionType.Fight;
            if (!fighter && !v.Possessed && v.Phase == ActionPhase.Moving) return false;      // walkers: the crowd resolver
            if (!fighter && !v.Possessed)
            {
                var s = GetSettlement(v.SettlementId);
                if (s != null && s.Detail != SimulationDetail.Full) return false;
            }
            return true;
        }

        void SeparateCrowds()
        {
            float R = _planet.Data.Radius;
            foreach (var kv in _sepGrid) { kv.Value.Clear(); _sepPool.Add(kv.Value); }
            _sepGrid.Clear();
            _sepList.Clear();
            _fistPairs.Clear();
            foreach (var f in _fistfights) if (f.A != null && f.B != null) _fistPairs.Add(PairKey(f.A.Id, f.B.Id));
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (!SepEligible(v)) continue;
                Vector3 p = v.Position * (R / SepCell);
                long key = SepKey(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
                if (!_sepGrid.TryGetValue(key, out var cell))
                {
                    if (_sepPool.Count > 0) { cell = _sepPool[_sepPool.Count - 1]; _sepPool.RemoveAt(_sepPool.Count - 1); }
                    else cell = new List<VillagerData>(4);
                    _sepGrid[key] = cell;
                }
                cell.Add(v);
                _sepList.Add(v);
            }
            if (_sepList.Count >= 2)
            {
                for (int i = 0; i < _sepList.Count; i++)
                {
                    var a = _sepList[i];
                    Vector3 p = a.Position * (R / SepCell);
                    int cx = Mathf.FloorToInt(p.x), cy = Mathf.FloorToInt(p.y), cz = Mathf.FloorToInt(p.z);
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dz = -1; dz <= 1; dz++)
                            {
                                if (!_sepGrid.TryGetValue(SepKey(cx + dx, cy + dy, cz + dz), out var cell)) continue;
                                for (int k = 0; k < cell.Count; k++)
                                {
                                    var b = cell[k];
                                    if (b.Id <= a.Id) continue;   // each pair once
                                    SeparatePair(a, b, R);
                                }
                            }
                }
            }
            PushOutOfBuildings43(R);
        }

        /// <summary>Stage 43: prevents villagers from walking/clipping straight through solid building walls & fences.</summary>
        void PushOutOfBuildings43(float R)
        {
            for (int r = 0; r < _runtimes.Count; r++)
            {
                var rt = _runtimes[r];
                if (rt == null || rt.Data == null || rt.Data.Erased || rt.Data.Detail != SimulationDetail.Full) continue;
                var blds = rt.Data.Buildings;
                if (blds == null || blds.Count == 0) continue;
                var res = rt.Residents;
                for (int i = 0; i < res.Count; i++)
                {
                    var v = res[i];
                    if (v == null || !v.Alive || v.Carried || v.CarrierId >= 0 || v.Possessed) continue;
                    if (v.Action == ActionType.Sleep && v.Phase == ActionPhase.Performing) continue;
                    for (int bi = 0; bi < blds.Count; bi++)
                    {
                        var b = blds[bi];
                        if (b == null || b.UnderConstruction || b.Burned) continue;
                        if (b.Type == BuildingType.Farm || b.Type == BuildingType.Garden || b.Type == BuildingType.Pen || b.Type == BuildingType.Watchtower) continue;
                        // Only allow entering own home when sleeping/going home at door, or school when studying
                        if (b.Id == v.TargetBuildingId && (v.Action == ActionType.Study || v.Action == ActionType.Build)) continue;
                        if (b.Id == v.HomeBuildingId && v.Action == ActionType.Sleep) continue;
                        float rad = VillageLife.Buildings.BuildingCatalog.Footprint(b.Type) * 0.96f + 0.35f;
                        if (rad < 0.9f) continue;
                        float dist = SphericalMath.ArcDistance(v.Position, b.Position, R);
                        if (dist < rad)
                        {
                            Vector3 up = v.Position.normalized;
                            Vector3 away = dist > 1e-3f ? SphericalMath.ProjectTangent(v.Position - b.Position, up, up) : Vector3.Cross(up, Vector3.right);
                            if (away.sqrMagnitude > 1e-10f)
                                Nudge(v, away.normalized, rad - dist + 0.12f, R);
                            break;
                        }
                    }
                }
            }
        }

        float PairGap(VillagerData a, VillagerData b)
        {
            if (_fistPairs.Contains(PairKey(a.Id, b.Id))) return 1.05f;
            bool fight = a.Brawling || b.Brawling || a.Action == ActionType.Fight || b.Action == ActionType.Fight;
            if (fight) return 0.95f;
            bool talk = a.Action == ActionType.Socialize && a.PartnerId == b.Id || b.Action == ActionType.Socialize && b.PartnerId == a.Id;
            if (talk || a.SpouseId == b.Id && (a.Action == ActionType.Socialize || b.Action == ActionType.Socialize)) return 0.5f;
            return PersonGap + 0.02f;
        }

        void SeparatePair(VillagerData a, VillagerData b, float R)
        {
            float gap = PairGap(a, b);
            float d = SphericalMath.ArcDistance(a.Position, b.Position, R);
            if (d >= gap) return;
            if (a.Possessed && b.Possessed) return;
            Vector3 up = Vector3.Slerp(a.Position, b.Position, 0.5f).normalized;
            Vector3 axis;
            if (d < 1e-3f)
            {
                // exactly on one spot: split them along a direction fixed by their ids
                SphericalMath.TangentBasis(up, out var t1, out var t2);
                float ang = ((a.Id * 7919 + b.Id * 104729) % 360) * Mathf.Deg2Rad;
                axis = t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang);
            }
            else axis = SphericalMath.ProjectTangent(b.Position - a.Position, up, up);
            if (axis.sqrMagnitude < 1e-12f) return;
            axis.Normalize();
            float overlap = Mathf.Min(gap - d, 0.4f);   // at most 0.4 per tick: they step apart, no jump
            float shareA = a.Possessed ? 0f : b.Possessed ? 1f : 0.5f;
            if (shareA > 0f) Nudge(a, -axis, overlap * shareA, R);
            if (shareA < 1f) Nudge(b, axis, overlap * (1f - shareA), R);
        }

        void Nudge(VillagerData v, Vector3 dir, float dist, float R)
        {
            if (dist <= 1e-4f) return;
            Vector3 up = v.Position.normalized;
            Vector3 t = SphericalMath.ProjectTangent(dir, up, dir);
            if (t.sqrMagnitude < 1e-12f) return;
            Vector3 nxt = SphericalMath.Rotate(up, t.normalized, dist / R);
            if (_planet.Data.IsWater(nxt) && !_planet.Data.IsWater(v.Position)) return;   // never pushed into the water
            v.Position = nxt;
            if (v.Phase == ActionPhase.Performing && !v.Brawling && v.CampaignId == 0) v.Destination = nxt;
        }
    }
}
