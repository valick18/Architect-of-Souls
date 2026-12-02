using UnityEngine;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.Graphics;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Fix pack 6: the god demolishes a building or a construction site with one click (power «Знести будівлю» in the
    /// «Будівництво» tab, or the building menu). The meteor's removal path is reused (RemoveBuildingCompletely: fire, view,
    /// the worker, the residents' home, the field / well node, the water flag); builders on a site stop; a site gives back the
    /// wood delivered to it, a finished building a quarter of its wood; a dust cloud and a notification.
    /// </summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Fix pack 6: the building under the click (within its footprint + 2), or null.</summary>
        public BuildingData BuildingNear(Vector3 dir)
        {
            dir.Normalize();
            float rp = _planet.Data.Radius;
            BuildingData best = null;
            float bestD = float.MaxValue;
            foreach (var rt in _runtimes)
            {
                var list = rt.Data.Buildings;
                for (int i = 0; i < list.Count; i++)
                {
                    var b = list[i];
                    if (b == null) continue;
                    float d = SphericalMath.ArcDistance(b.Position, dir, rp);
                    if (d > BuildingCatalog.Footprint(b.Type) * 0.5f + 2f || d >= bestD) continue;
                    bestD = d;
                    best = b;
                }
            }
            return best;
        }

        /// <summary>Fix pack 6: removes the building completely. False (with a message) when it is already gone.</summary>
        public bool GodDemolish(BuildingData b, out string message)
        {
            message = null;
            if (b == null) return false;
            var rt = GetRuntime(b.SettlementId);
            if (rt == null || !rt.Data.Buildings.Contains(b)) { message = "Цієї будівлі вже немає"; return false; }
            string name = b.Name;
            bool site = b.UnderConstruction;
            int homeless = 0;
            foreach (var v in rt.Residents)
            {
                if (v.HomeBuildingId == b.Id) homeless++;
                if (v.TargetBuildingId != b.Id) continue;
                v.TargetBuildingId = -1;   // builders of the site: the brain also drops a missing site
                if (v.Action == ActionType.Build && !v.Possessed) _brain.StopCurrent(v, rt);
            }
            float wood = site ? b.WoodDelivered : BuildingCatalog.WoodCost(b.Type, b.Level) * 0.25f;
            float size = BuildingCatalog.Footprint(b.Type);
            Vector3 at = b.Position.normalized;
            RemoveBuildingCompletely(rt, b);
            _roadsDirty = true;
            if (wood > 0.5f) rt.Stock.Wood += wood;
            // the dust of the fall: a ring of puffs over the footprint
            _planet.TryGetGround(at, out var ground, out _);
            SphericalMath.TangentBasis(at, out var t1, out var t2);
            GestureFx.Dust(ground, at);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                GestureFx.Dust(ground + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * size * 0.35f, at, 0.05f + k * 0.06f);
            }
            AudioManager.PlayAt(AudioManager.Sfx.Stone, ground);
            message = "«" + rt.Data.Name + "»: з волі бога " + (site ? "будову «" + name + "» розібрано" : "«" + name + "» знесено") +
                      " — лишився тільки пил" +
                      (homeless > 0 ? ". Без даху лишилося людей: " + homeless + ", вони шукатимуть нову домівку" : "") +
                      (wood >= 1f ? ". Деревини повернулося на склад: " + Mathf.RoundToInt(wood) : "") + ".";
            return true;
        }

        /// <summary>Stage 70: lets the Demolish power remove a planted or settlement tree (e.g. one growing inside a statue).</summary>
        public bool GodRemoveTreeNear70(Vector3 dir, out string message)
        {
            message = null;
            float R = _planet.Data.Radius;
            SettlementRuntime bestRt = null;
            VillageLife.Economy.ResourceNode bestNode = null;
            float bestD = 3.8f;
            foreach (var rt in _runtimes)
            {
                if (rt == null || rt.Nodes == null) continue;
                foreach (var n in rt.Nodes)
                {
                    if (n == null || n.Type != VillageLife.Economy.ResourceType.Wood) continue;
                    float d = SphericalMath.ArcDistance(n.Position, dir, R);
                    if (d < bestD) { bestD = d; bestNode = n; bestRt = rt; }
                }
            }
            if (bestNode == null || bestRt == null) return false;
            Vector3 at = bestNode.Position.normalized;
            bestNode.Amount = 0f;
            bestRt.Nodes.Remove(bestNode);
            // Destroy its visual tree object under the settlement's nature container
            var nature = NatureOf30(bestRt);
            if (nature != null)
            {
                Transform bestTr = null;
                float bestDist = 2.5f;
                for (int i = 0; i < nature.childCount; i++)
                {
                    var ch = nature.GetChild(i);
                    float d = SphericalMath.ArcDistance(_planet.DirectionOf(ch.position), at, R);
                    if (d < bestDist) { bestDist = d; bestTr = ch; }
                }
                if (bestTr != null) UnityEngine.Object.Destroy(bestTr.gameObject);
            }
            _planet.TryGetGround(at, out var ground, out _);
            GestureFx.Dust(ground, at);
            AudioManager.PlayAt(AudioManager.Sfx.Stone, ground);
            message = "Дерево прибрано.";
            return true;
        }

        // ---------- Stage 81: Unified Move Structure (Buildings, Cemeteries, Pastures, Statues, Markets) ----------

        public enum MovableKind81 { None, Building, Cemetery, Pasture, Statue, Market, Fountain }

        public sealed class MovableTarget81
        {
            public MovableKind81 Kind;
            public int SettlementId;
            public BuildingData Building;
            public int CemeteryYard;
            public StatueRecord Statue;
            public string DisplayName;
            public Vector3 CurrentPos;
            public float FootprintRadius;
            public bool NeedsWaterfront;
            public float YawOffsetDeg;

            public bool IsValid(SettlementManager mgr)
            {
                if (mgr == null || Kind == MovableKind81.None) return false;
                var rt = mgr.GetRuntime(SettlementId);
                if (rt == null || rt.Data == null || rt.Data.Erased) return false;
                switch (Kind)
                {
                    case MovableKind81.Building:
                        return Building != null && !Building.Burned && rt.Data.Buildings.Contains(Building);
                    case MovableKind81.Cemetery:
                        return rt.Data.HasCemetery && CemeteryYard >= 0 && CemeteryYard < YardCount(rt.Data);
                    case MovableKind81.Pasture:
                        return rt.Data.HasPasture;
                    case MovableKind81.Statue:
                        return Statue != null && rt.Data.Statues != null && rt.Data.Statues.Contains(Statue);
                    case MovableKind81.Market:
                        return rt.Data.Market34.sqrMagnitude > 0.5f && rt.Data.MarketBuilt34 >= 0.05f;
                    case MovableKind81.Fountain:
                        return mgr._roots.TryGetValue(SettlementId, out var fr) && fr != null && fr.transform.Find("TownFountain72") != null;
                    default:
                        return false;
                }
            }
        }

        public MovableTarget81 WrapBuildingMovable81(BuildingData b)
        {
            if (b == null) return null;
            return new MovableTarget81
            {
                Kind = MovableKind81.Building,
                SettlementId = b.SettlementId,
                Building = b,
                DisplayName = b.Name,
                CurrentPos = b.Position.normalized,
                FootprintRadius = Mathf.Max(2.0f, BuildingCatalog.Footprint(b.Type) * 0.55f),
                NeedsWaterfront = b.Type == BuildingType.Shipyard || b.Type == BuildingType.Watermill
            };
        }

        /// <summary>Stage 81: finds the nearest movable structure (building, statue, market, pasture, or cemetery) under a click.</summary>
        public MovableTarget81 FindMovableNear81(Vector3 dir)
        {
            if (_planet == null) return null;
            dir.Normalize();
            float R = _planet.Data.Radius;
            MovableTarget81 best = null;
            float bestScore = float.MaxValue;

            foreach (var rt in _runtimes)
            {
                if (rt == null || rt.Data == null || rt.Data.Erased) continue;
                var s = rt.Data;

                // 1. All buildings (including huts, pens, farms, wells, shipyards, watchtowers, etc.)
                if (s.Buildings != null)
                {
                    for (int i = 0; i < s.Buildings.Count; i++)
                    {
                        var b = s.Buildings[i];
                        if (b == null || b.Burned) continue;
                        float foot = BuildingCatalog.Footprint(b.Type);
                        float d = SphericalMath.ArcDistance(b.Position, dir, R);
                        if (d <= foot * 0.55f + 2.4f && d < bestScore)
                        {
                            bestScore = d;
                            best = WrapBuildingMovable81(b);
                        }
                    }
                }

                // 2. Memorial Statues
                if (s.Statues != null)
                {
                    for (int i = 0; i < s.Statues.Count; i++)
                    {
                        var st = s.Statues[i];
                        if (st == null || st.Position.sqrMagnitude < 0.5f) continue;
                        float d = SphericalMath.ArcDistance(st.Position, dir, R);
                        if (d <= 3.4f && d < bestScore)
                        {
                            bestScore = d;
                            best = new MovableTarget81
                            {
                                Kind = MovableKind81.Statue,
                                SettlementId = s.Id,
                                Statue = st,
                                DisplayName = "Статуя (" + (string.IsNullOrEmpty(st.Name) ? "Герой" : st.Name) + ")",
                                CurrentPos = st.Position.normalized,
                                FootprintRadius = 2.0f
                            };
                        }
                    }
                }

                // 3. Market (Ярмарок)
                if (s.Market34.sqrMagnitude > 0.5f && s.MarketBuilt34 >= 0.05f)
                {
                    float d = SphericalMath.ArcDistance(s.Market34, dir, R);
                    if (d <= 6.8f && d + 0.6f < bestScore)
                    {
                        bestScore = d + 0.6f;
                        best = new MovableTarget81
                        {
                            Kind = MovableKind81.Market,
                            SettlementId = s.Id,
                            DisplayName = "Ринок «" + s.Name + "»",
                            CurrentPos = s.Market34.normalized,
                            FootprintRadius = 5.6f
                        };
                    }
                }

                // 4. Livestock Pasture (Загін / Пасовище)
                if (s.HasPasture && s.Pasture.sqrMagnitude > 0.5f)
                {
                    float pr = PastureRadiusOf(s);
                    float d = SphericalMath.ArcDistance(s.Pasture, dir, R);
                    if (d <= pr + 1.8f && d + 1.2f < bestScore)
                    {
                        bestScore = d + 1.2f;
                        best = new MovableTarget81
                        {
                            Kind = MovableKind81.Pasture,
                            SettlementId = s.Id,
                            DisplayName = "Пасовище «" + s.Name + "»",
                            CurrentPos = s.Pasture.normalized,
                            FootprintRadius = pr
                        };
                    }
                }

                // 5. Cemeteries (main + inherited yards)
                if (s.HasCemetery)
                {
                    int yc = YardCount(s);
                    for (int k = 0; k < yc; k++)
                    {
                        Vector3 ycPos = YardCenter(s, k);
                        if (ycPos.sqrMagnitude < 0.5f) continue;
                        float cr = YardRadius(s, k);
                        float d = SphericalMath.ArcDistance(ycPos, dir, R);
                        if (d <= cr + 1.8f && d + 1.2f < bestScore)
                        {
                            bestScore = d + 1.2f;
                            best = new MovableTarget81
                            {
                                Kind = MovableKind81.Cemetery,
                                SettlementId = s.Id,
                                CemeteryYard = k,
                                DisplayName = k == 0 ? "Кладовище «" + s.Name + "»" : "Старе кладовище «" + s.Name + "»",
                                CurrentPos = ycPos.normalized,
                                FootprintRadius = cr
                            };
                        }
                    }
                }

                // 6. Town Fountain (TownFountain72)
                if (_roots.TryGetValue(s.Id, out var fRoot) && fRoot != null)
                {
                    var fTr = fRoot.transform.Find("TownFountain72");
                    if (fTr != null)
                    {
                        Vector3 fDir = _planet.DirectionOf(fTr.position);
                        float d = SphericalMath.ArcDistance(fDir, dir, R);
                        if (d <= 4.2f && d < bestScore)
                        {
                            bestScore = d;
                            best = new MovableTarget81
                            {
                                Kind = MovableKind81.Fountain,
                                SettlementId = s.Id,
                                DisplayName = "Фонтан «" + s.Name + "»",
                                CurrentPos = fDir,
                                FootprintRadius = 2.8f
                            };
                        }
                    }
                }
            }
            return best;
        }

        /// <summary>Stage 81: returns the live scene Transform of a movable structure for visual lift/highlight while carrying.</summary>
        public Transform GetMovableViewTransform81(MovableTarget81 t)
        {
            if (t == null) return null;
            switch (t.Kind)
            {
                case MovableKind81.Building:
                    if (t.Building != null && _buildingViews.TryGetValue(t.Building.Id, out var bv) && bv != null) return bv.transform;
                    return null;
                case MovableKind81.Cemetery:
                    if (_cemeteryViews.TryGetValue(t.SettlementId * 64 + t.CemeteryYard, out var cv) && cv != null) return cv.transform;
                    return null;
                case MovableKind81.Pasture:
                    if (_pastureViews.TryGetValue(t.SettlementId, out var pv) && pv != null) return pv.transform;
                    return null;
                case MovableKind81.Statue:
                    if (t.Statue != null && _statueViews.TryGetValue(t.Statue, out var sv) && sv != null) return sv.transform;
                    return null;
                case MovableKind81.Market:
                    if (_marketViews34.TryGetValue(t.SettlementId, out var mv) && mv != null) return mv.transform;
                    return null;
                case MovableKind81.Fountain:
                    if (_roots.TryGetValue(t.SettlementId, out var fr) && fr != null) return fr.transform.Find("TownFountain72");
                    return null;
                default:
                    return null;
            }
        }

        /// <summary>Stage 81: validates whether a movable structure can be placed at newDir (shared by live ghost preview & actual move).</summary>
        public bool CanPlaceMovable81(MovableTarget81 t, Vector3 newDir, out string reason)
        {
            reason = null;
            if (t == null || _planet == null || !t.IsValid(this)) { reason = "Об'єкт не знайдено."; return false; }
            Vector3 dir = newDir.normalized;
            float R = _planet.Data.Radius;

            if (t.Kind == MovableKind81.Building && t.NeedsWaterfront && t.Building != null)
            {
                bool hasWater = _planet.Data.IsWaterRaw(dir);
                float maxWaterArc = t.Building.Type == BuildingType.Shipyard ? 8.5f : 9.5f;
                Vector3 right = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 fwd = Vector3.Cross(right, dir).normalized;
                for (float arc = 1.5f; arc <= maxWaterArc && !hasWater; arc += 1.8f)
                {
                    float rad = arc / R;
                    for (int k = 0; k < 12; k++)
                    {
                        float a = k * 30f * Mathf.Deg2Rad;
                        Vector3 c = (dir + (right * Mathf.Cos(a) + fwd * Mathf.Sin(a)) * rad).normalized;
                        if (_planet.Data.IsWaterRaw(c)) { hasWater = true; break; }
                    }
                }
                if (!hasWater)
                {
                    reason = t.Building.Type == BuildingType.Shipyard
                        ? "Верф має стояти біля берега води!"
                        : "Водяний млин має стояти біля річки або озера!";
                    return false;
                }
                if (t.Building.Type == BuildingType.Watermill && _planet.Data.IsWater(dir))
                {
                    reason = "Поставте водяний млин на березі, а не у воді.";
                    return false;
                }
            }
            else if (_planet.Data.IsWater(dir))
            {
                bool canStilts = t.Kind == MovableKind81.Building && t.Building != null
                    && AllowedOnWater(t.Building.Type)
                    && _planet.Data.IsWaterRaw(dir)
                    && _planet.Data.WaterDepth(dir) <= MaxStiltDepth;
                if (!canStilts)
                {
                    reason = "Не можна перенести на воду!";
                    return false;
                }
            }

            // Check overlap against buildings
            float myR = Mathf.Max(1.6f, t.FootprintRadius);
            foreach (var otherRt in _runtimes)
            {
                if (otherRt == null || otherRt.Data == null || otherRt.Data.Erased || otherRt.Data.Buildings == null) continue;
                foreach (var o in otherRt.Data.Buildings)
                {
                    if (o == null || o.Burned) continue;
                    if (t.Kind == MovableKind81.Building && o == t.Building) continue;
                    float oR = BuildingCatalog.Footprint(o.Type) * 0.5f;
                    float minSep = (myR + oR) * 0.82f;
                    if (SphericalMath.ArcDistance(o.Position, dir, R) < minSep)
                    {
                        reason = "Тут занадто тісно — поруч «" + o.Name + "».";
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>Stage 81: moves any building, cemetery, pasture, statue, or market to a new valid spot.</summary>
        public bool GodMoveTarget81(MovableTarget81 t, Vector3 newDir, out string message)
        {
            if (!CanPlaceMovable81(t, newDir, out message)) return false;
            var rt = GetRuntime(t.SettlementId);
            if (rt == null || rt.Data == null) { message = "Поселення не знайдено."; return false; }
            var s = rt.Data;
            Vector3 dir = newDir.normalized;

            switch (t.Kind)
            {
                case MovableKind81.Building:
                {
                    var b = t.Building;
                    bool wasOnWater = _planet.Data.IsWaterRaw(b.Position);
                    b.Position = dir;
                    b.DoorPosition = Vector3.zero;
                    b.CustomYawDeg81 = (b.CustomYawDeg81 + t.YawOffsetDeg) % 360f;
                    bool nowOnWater = _planet.Data.IsWaterRaw(dir);
                    // Stage 81: rebuild stilt decks & connecting pier bridges immediately whenever a water building is moved off/onto water!
                    if (wasOnWater || nowOnWater || s.OnWater) BuildWalkways(s);
                    if (_buildingViews.TryGetValue(b.Id, out var oldView) && oldView != null)
                    {
                        UnityEngine.Object.Destroy(oldView.gameObject);
                        _buildingViews.Remove(b.Id);
                    }
                    Transform parent = _roots.TryGetValue(s.Id, out var rootGo) && rootGo != null ? rootGo.transform : transform;
                    var go = new GameObject("Building_" + b.Id);
                    go.transform.SetParent(parent, false);
                    var view = go.AddComponent<BuildingView>();
                    view.Init(b, _planet, rt.Camp);
                    _buildingViews[b.Id] = view;
                    break;
                }
                case MovableKind81.Cemetery:
                {
                    int k = t.CemeteryYard;
                    Vector3 baseToward = s.Center.normalized;
                    if (Mathf.Abs(t.YawOffsetDeg) > 0.1f)
                    {
                        Vector3 rel = SphericalMath.ProjectTangent(baseToward - dir, dir, Vector3.forward);
                        Vector3 rotRel = Quaternion.AngleAxis(t.YawOffsetDeg, dir) * rel;
                        baseToward = (dir + rotRel * 0.25f).normalized;
                    }
                    if (k == 0)
                    {
                        s.Cemetery = dir;
                        s.CemeteryToward = baseToward;
                        s.HasCemeteryToward = Mathf.Abs(t.YawOffsetDeg) > 0.1f;
                    }
                    else if (s.InheritedYards != null && k - 1 < s.InheritedYards.Count)
                    {
                        s.InheritedYards[k - 1].Center = dir;
                        s.InheritedYards[k - 1].Toward = baseToward;
                    }
                    int key = s.Id * 64 + k;
                    if (_cemeteryViews.TryGetValue(key, out var oldCv) && oldCv != null)
                    {
                        UnityEngine.Object.Destroy(oldCv.gameObject);
                        _cemeteryViews.Remove(key);
                    }
                    EnsureCemetery(rt);
                    break;
                }
                case MovableKind81.Pasture:
                {
                    Vector3 oldP = s.Pasture.normalized;
                    s.Pasture = dir;
                    s.PastureYaw81 = (s.PastureYaw81 + t.YawOffsetDeg) % 360f;
                    SpawnPasture(s);
                    // Move domesticated livestock grazing in this pasture along with the fence
                    var am = VillageLife.Animals.AnimalManager.Instance;
                    if (am != null)
                    {
                        Quaternion rot = Quaternion.FromToRotation(oldP, dir);
                        float pr = PastureRadiusOf(s) + 3.5f;
                        float R = _planet.Data.Radius;
                        foreach (var a in am.Animals)
                        {
                            if (a == null || !a.Alive || !a.Tame || a.OwnerSettlementId != s.Id) continue;
                            if (SphericalMath.ArcDistance(a.Position, oldP, R) <= pr)
                                a.Position = (rot * a.Position).normalized;
                        }
                    }
                    break;
                }
                case MovableKind81.Statue:
                {
                    var st = t.Statue;
                    st.Position = dir;
                    st.HeadingDeg = (st.HeadingDeg + t.YawOffsetDeg) % 360f;
                    if (_statueViews.TryGetValue(st, out var oldSv) && oldSv != null)
                    {
                        UnityEngine.Object.Destroy(oldSv.gameObject);
                        _statueViews.Remove(st);
                    }
                    SpawnStatueView(st);
                    break;
                }
                case MovableKind81.Market:
                {
                    s.Market34 = dir;
                    s.MarketYaw81 = (s.MarketYaw81 + t.YawOffsetDeg) % 360f;
                    if (_marketViews34.TryGetValue(s.Id, out var oldMv) && oldMv != null)
                    {
                        UnityEngine.Object.Destroy(oldMv);
                        _marketViews34.Remove(s.Id);
                    }
                    if (s.MarketBuilt34 >= 1f) SpawnMarket34(rt);
                    break;
                }
                case MovableKind81.Fountain:
                {
                    s.FountainPos81 = dir;
                    s.FountainYaw81 = (s.FountainYaw81 + t.YawOffsetDeg) % 360f;
                    if (_roots.TryGetValue(s.Id, out var fRoot) && fRoot != null)
                    {
                        var fTr = fRoot.transform.Find("TownFountain72");
                        if (fTr != null)
                        {
                            Vector3 gp = _planet.ApproxSurfacePoint(dir);
                            if (_planet.TryGetGround(dir, out var hit, out _)) gp = hit;
                            SphericalMath.TangentBasis(dir, out var ft1, out _);
                            Quaternion fRot = Quaternion.LookRotation(ft1, dir) * Quaternion.Euler(0f, s.FountainYaw81, 0f);
                            fTr.SetPositionAndRotation(gp, fRot);
                            fTr.gameObject.SetActive(true);
                        }
                    }
                    break;
                }
            }

            _roadsDirty = true;
            _groundSig.Remove(s.Id);
            _groundRegrow.Add(s.Id);
            _planet.TryGetGround(dir, out var ground, out _);
            GestureFx.Sparkles(ground + dir * 1.1f, dir, new Color(0.55f, 0.90f, 1f), 16, 1.1f, 0f);
            AudioManager.PlayAt(AudioManager.Sfx.Stone, ground);
            message = "«" + t.DisplayName + "» перенесено на нове місце!";
            return true;
        }

        /// <summary>Stage 81: compatibility wrapper for moving a single building.</summary>
        public bool GodMoveBuilding81(BuildingData b, Vector3 newDir, out string message)
        {
            return GodMoveTarget81(WrapBuildingMovable81(b), newDir, out message);
        }
    }
}
