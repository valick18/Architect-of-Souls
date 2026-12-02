using System.Collections.Generic;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 12: death leaves a body. It lies where the person died; after about an hour an adult of the village
    /// (a relative if one is near) walks over, carries it across the shoulders to the cemetery (chosen and fenced at
    /// the first death, at the edge of the village), digs a grave and buries it while family and friends gather and
    /// mourn. Graves get a cross, or a stone once the village knows masonry, and flowers for a few days.
    /// Stage 26: one cemetery per settlement that grows (one plot always free), kept for ever (SettlementManager.Cemetery26).
    /// Until the burial the god can resurrect the person (god power "Воскресіння" or a miracle in a human body).
    /// Bodies and graves are saved with the settlement (the body keeps the full villager data as JSON).
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float BurialDelayMinutes = 50f;
        public const float BurialWorkMinutes = 60f;
        /// <summary>Stage 13: after this long anybody able (teens too, even when hungry or afraid) buries the body.</summary>
        public const float UrgentBurialMinutes = 240f;
        /// <summary>Stage 17: game minutes for one gravedigger to dig a grave (helpers at the grave dig faster).</summary>
        public const float GraveDigMinutes = 75f;
        readonly Dictionary<int, GravePitView> _pits = new Dictionary<int, GravePitView>();

        readonly Dictionary<int, CorpseView> _corpseViews = new Dictionary<int, CorpseView>();
        readonly Dictionary<int, CemeteryView> _cemeteryViews = new Dictionary<int, CemeteryView>();

        public event System.Action<CorpseRecord> CorpseRemoved;

        static void EnsureFuneralLists(SettlementData s)
        {
            if (s.Corpses == null) s.Corpses = new List<CorpseRecord>();
            if (s.Graves == null) s.Graves = new List<GraveData>();
            if (s.MoreCemeteries == null) s.MoreCemeteries = new List<Vector3>();
            if (s.InheritedYards == null) s.InheritedYards = new List<CemeteryYard>();   // Stage 26
        }

        // Stage 26: yards, slots and the growing cemetery live in SettlementManager.Cemetery26.cs

        /// <summary>Stage 67: cemeteries always spawn close to the town outskirts (never 4x-7x radius away).</summary>
        bool FindCemeterySpot(SettlementRuntime rt, out Vector3 spot)
        {
            float fr = CemeteryView.FenceRadius + 0.8f;
            float r = Mathf.Clamp(rt.Radius, 6f, 26f);
            System.Func<Vector3, bool> open = d => YardSpotOpen(rt, d);
            // 1. Prefer right on the near outskirts with open gate
            if (FindFreeSpot(rt, r * 0.85f, r * 1.45f, fr + 0.8f, out spot, open)) return true;
            if (FindFreeSpot(rt, r * 0.85f, r * 1.55f, fr + 0.4f, out spot)) return true;
            // 2. Slightly further outskirt ring (still clearly beside the settlement!)
            if (FindFreeSpot(rt, r * 1.25f, r * 2.05f, fr + 0.6f, out spot, open)) return true;
            if (FindFreeSpot(rt, r * 1.25f, r * 2.15f, fr * 0.9f, out spot)) return true;
            // 3. Last resort: compact fallback still capped within 2.8x radius
            return FindFreeSpot(rt, r * 1.5f, r * 2.8f, fr * 0.72f, out spot);
        }

        /// <summary>
        /// Reserves a grave for the body. Stage 26: always in the settlement's one cemetery (yard 0), on its first free plot;
        /// the fence then grows if needed so that one more plot stays free for the next funeral.
        /// </summary>
        bool ReservePlot(SettlementRuntime rt, CorpseRecord c)
        {
            var s = rt.Data;
            EnsureFuneralLists(s);
            EnsureCemetery(rt);
            if (!s.HasCemetery) return false;
            if (c.HasPlot && c.Yard == 0 && !SlotBusy(s, 0, c.Slot, c)) return true;   // keeps the plot (and the pit) it has
            c.Yard = 0;
            c.Slot = FreeSlot(s, 0, c);
            c.HasPlot = true;
            if (GrowYard26(rt)) EnsureCemetery(rt);
            return true;
        }

        // ---------------------------------------------------------------- bodies

        /// <summary>Called from ProcessDeaths before the living view is destroyed.</summary>
        void SpawnCorpse(VillagerData v, string cause)
        {
            DiagnosticsRecorder.Death(v, cause);   // Stage 30: every death goes into the session log
            if (TakeVaporized(v.Id)) return;   // Stage 19: nothing is left of those the meteor hit
            var rt = GetRuntime(v.SettlementId);
            if (rt == null) return;   // Stage 26: the body is kept even when the village is not drawn (it was lost before)
            var s = rt.Data;
            EnsureFuneralLists(s);
            Vector3 pos = v.Position.normalized;
            float heading = 0f;
            if (_views.TryGetValue(v.Id, out var view) && view != null)
            {
                pos = _planet.DirectionOf(view.transform.position);
                SphericalMath.TangentBasis(pos, out var t1, out var t2);
                Vector3 f = SphericalMath.ProjectTangent(view.transform.forward, pos, t1);
                heading = Mathf.Atan2(Vector3.Dot(f, t2), Vector3.Dot(f, t1)) * Mathf.Rad2Deg;
            }
            if (_planet.Data.IsWater(pos)) pos = ShoreUtil.SnapToShore(_planet.Data, pos, 20f, 0.8f);
            bool wasCarried = v.Carried, wasPossessed = v.Possessed;
            v.Carried = false;
            v.Possessed = false;
            v.Brawling = false;
            v.Undertaker = false;
            string json = JsonUtility.ToJson(v);
            v.Carried = wasCarried;
            v.Possessed = wasPossessed;
            var rec = new CorpseRecord
            {
                VillagerId = v.Id, SettlementId = s.Id, Name = v.FullName, Cause = cause, AgeYears = v.AgeYears,
                Female = v.Gender == Gender.Female, Position = pos, HeadingDeg = heading, DiedDay = _clock.State.Day,
                DiedAt = _clock.State.TotalMinutes, Json = json, CarrierId = -1
            };
            rec.Found = BodyNoticed27(rt, rec);   // Stage 27: a body far from the village may lie unfound
            s.Corpses.Add(rec);
            SpawnCorpseView(rec, v, true);
        }

        void SpawnCorpseView(CorpseRecord rec, VillagerData data, bool fresh)
        {
            if (!_roots.TryGetValue(rec.SettlementId, out var root) || root == null) return;
            var go = new GameObject("Corpse");
            go.transform.SetParent(root.transform, false);
            var cv = go.AddComponent<CorpseView>();
            cv.Init(rec, data, _planet, fresh);
            _corpseViews[rec.VillagerId] = cv;
        }

        void RemoveCorpse(SettlementData s, CorpseRecord rec)
        {
            s.Corpses.Remove(rec);
            if (_corpseViews.TryGetValue(rec.VillagerId, out var cv)) { if (cv != null) Destroy(cv.gameObject); _corpseViews.Remove(rec.VillagerId); }
            ReleaseUndertaker(rec);
            CorpseRemoved?.Invoke(rec);
        }

        /// <summary>Stage 14: stops a villager wherever it is and lets the brain take over again.</summary>
        void FreeFuneralWalker(VillagerData u)
        {
            if (u == null) return;
            u.Undertaker = false;
            if (!u.Alive || u.Possessed) return;
            u.Action = ActionType.Idle;
            u.Phase = ActionPhase.Performing;
            u.HasLookAt = false;
            u.Destination = u.Position;
            var rt = GetRuntime(u.SettlementId);
            if (rt != null) _brain.StopCurrent(u, rt);
        }

        /// <summary>Stage 14: makes a villager stand still for a while (kneeling, mourning, listening).</summary>
        public void HoldVillager(VillagerData o, float minutes, Vector3 lookAt)
        {
            if (o == null || !o.Alive || o.Possessed || o.Undertaker || o.Carried || o.Brawling || o.CampaignId != 0) return;
            var rt = GetRuntime(o.SettlementId);
            if (rt != null && o.HoldUntil <= _clock.State.TotalMinutes) _brain.StopCurrent(o, rt);
            o.HoldUntil = System.Math.Max(o.HoldUntil, _clock.State.TotalMinutes + minutes);
            o.Action = ActionType.Idle;
            o.Phase = ActionPhase.Performing;
            o.Destination = o.Position;
            o.LookAt = lookAt;
            o.HasLookAt = true;
        }

        void ReleaseMourners(CorpseRecord rec)
        {
            if (rec.Mourners == null) return;
            foreach (int id in rec.Mourners) { var o = GetVillager(id); if (o != null) { o.HoldUntil = 0; o.MourningFor = -1; } }
            rec.Mourners = null;
        }

        /// <summary>Stage 17: the gravedigger goes back to his life; the half-dug pit is filled in (the plot is given up).</summary>
        void ReleaseDigger(CorpseRecord rec, bool keepPit)
        {
            if (rec.DiggerId >= 0) { var d = GetVillager(rec.DiggerId); rec.DiggerId = -1; FreeFuneralWalker(d); }
            if (keepPit) return;
            rec.DugMinutes = 0f;
            if (_pits.TryGetValue(rec.VillagerId, out var pit)) { if (pit != null) Destroy(pit.gameObject); _pits.Remove(rec.VillagerId); }
        }

        GravePitView PitFor(SettlementData s, CorpseRecord c, Vector3 grave)
        {
            if (_pits.TryGetValue(c.VillagerId, out var pit) && pit != null) return pit;
            if (!_roots.TryGetValue(s.Id, out var root) || root == null) return null;
            pit = GravePitView.Create(root.transform, _planet, grave, CemeteryView.Forward(YardCenter(s, c.Yard), YardToward(s, c.Yard)), HeapSide(c));   // Stage 25
            _pits[c.VillagerId] = pit;
            return pit;
        }

        /// <summary>
        /// Stage 25: the side of the pit the earth is heaped on (+1 = the yard's right, -1 = left): into the gap
        /// between the two graves of a side, so the path and the fence stay free; workers stand on the other side.
        /// </summary>
        static float HeapSide(CorpseRecord c)
        {
            float x = CemeteryView.GraveOffset(c.Slot).x;
            float sx = x >= 0f ? 1f : -1f;
            return CemeteryView.ColumnOf(c.Slot) % 2 == 0 ? sx : -sx;   // Stage 26: columns come in pairs out to any width
        }

        /// <summary>Stage 25: a point in the grave's own frame (along = towards the gate / foot end, across = to its right).</summary>
        Vector3 PitSpot(SettlementData s, CorpseRecord c, Vector3 grave, float along, float across)
        {
            Vector3 up = grave.normalized;
            Vector3 f = Tangent(up, CemeteryView.Forward(YardCenter(s, c.Yard), YardToward(s, c.Yard)), Vector3.forward);
            Vector3 right = Vector3.Cross(up, f).normalized;   // the pit's local +X
            return InsideYard(s, c.Yard, grave, Offset(up, f * along + right * across));   // Fix pack 5: never on the rails
        }

        /// <summary>Stage 25: the one fixed place of the gravedigger: beside the pit's long side, opposite the heap.</summary>
        Vector3 DiggerSpot(SettlementData s, CorpseRecord c, Vector3 grave) => PitSpot(s, c, grave, 0.45f, -HeapSide(c) * 0.95f);

        /// <summary>Stage 25: the leading bearer digs and fills beside the digger (same side, nearer the head).</summary>
        Vector3 LeaderPitSpot(SettlementData s, CorpseRecord c, Vector3 grave) => PitSpot(s, c, grave, -0.6f, -HeapSide(c) * 0.95f);

        /// <summary>Stage 25: the first helper works at the foot end, in the gap before the next row.</summary>
        Vector3 FootPitSpot(SettlementData s, CorpseRecord c, Vector3 grave) => PitSpot(s, c, grave, 1.55f, 0f);

        /// <summary>Stage 25: stands still on the spot (no leftover interpolation from the last step).</summary>
        static void StandStill(VillagerData u)
        {
            u.PreviousPosition = u.Position;
            u.Destination = u.Position;
            u.Phase = ActionPhase.Performing;
        }

        /// <summary>
        /// Stage 17: the gravedigger walks to the reserved plot with his spade and digs the grave while the bearers
        /// fetch the body; when it is ready he waits by its head for the procession.
        /// </summary>
        void TickGraveDigger(SettlementRuntime rt, CorpseRecord c, float minutes)
        {
            if (c.DiggerId < 0) return;
            var d = GetVillager(c.DiggerId);
            if (d == null || !d.Alive || d.Possessed || d.Carried || d.Brawling || d.CampaignId != 0 || !c.HasPlot ||
                VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(d))   // Fix pack 3: a hungry / thirsty gravedigger goes to eat (the pit stays)
            {
                if (d != null) FreeFuneralWalker(d);
                c.DiggerId = -1;
                return;
            }
            Vector3 grave = PlotDirection(rt.Data, c);
            var pit = PitFor(rt.Data, c, grave);
            // Stage 25: ONE fixed spot beside the pit for walking, digging and waiting (it used to walk between two
            // spots: here and in the burial phase, every tick), and once there it stays put: no reach test that a
            // tiny offset could fail, so it never flips back to walking
            Vector3 spot = DiggerSpot(rt.Data, c, grave);
            bool settled = d.Phase == ActionPhase.Performing && SphericalMath.ArcDistance(d.Position, spot, _planet.Data.Radius) <= 0.6f;
            if (!settled && !StepToward(d, spot, 1.8f * minutes, 0.3f)) return;
            StandStill(d);
            if (c.DugMinutes >= GraveDigMinutes)
            {
                if (pit != null) pit.SetDug(1f, false);
                d.Action = ActionType.Idle;   // waits by the grave for the procession, facing it
                d.LookAt = grave;
                d.HasLookAt = true;
                return;
            }
            DigAt(d, grave);
            c.DugMinutes += minutes;
            if (pit != null) pit.SetDug(c.DugMinutes / GraveDigMinutes, true);
            if (c.DugMinutes >= GraveDigMinutes)
            {
                var view = GetView(d.Id);
                if (view != null) FloatingText.Spawn(view.transform.position + view.transform.up * 2.3f, view.transform.up, "Могила готова", new Color(0.85f, 0.75f, 0.6f), 15, 0f, 1.8f);
            }
        }

        void ReleaseUndertaker(CorpseRecord rec)
        {
            ReleaseDigger(rec, false);
            if (rec.HelperId >= 0) { var h = GetVillager(rec.HelperId); rec.HelperId = -1; FreeFuneralWalker(h); }
            if (rec.Helpers != null) { foreach (int id in rec.Helpers) FreeFuneralWalker(GetVillager(id)); rec.Helpers = null; }
            if (rec.ByGod)
            {
                rec.ByGod = false;
                rec.CarrierId = -1;
                rec.Phase = 0;
                rec.PhaseMinutes = 0f;
                rec.HasPlot = false;
                ReleaseMourners(rec);
                return;
            }
            if (rec.CarrierId < 0) return;
            var u = GetVillager(rec.CarrierId);
            rec.CarrierId = -1;
            rec.Phase = 0;
            rec.PhaseMinutes = 0f;
            rec.HasPlot = false;
            ReleaseMourners(rec);
            FreeFuneralWalker(u);
        }

        /// <summary>The body nearest to dir within maxDist world units (any settlement).</summary>
        public CorpseRecord NearestCorpse(Vector3 dir, float maxDist, out SettlementData owner)
        {
            owner = null;
            CorpseRecord best = null;
            float bestD = maxDist;
            foreach (var s in _settlements)
            {
                if (s.Corpses == null) continue;
                foreach (var c in s.Corpses)
                {
                    float d = SphericalMath.ArcDistance(c.Position, dir, _planet.Data.Radius);
                    if (d < bestD) { bestD = d; best = c; owner = s; }
                }
            }
            return best;
        }

        public int CorpseCount
        {
            get { int n = 0; foreach (var s in _settlements) if (s.Corpses != null) n += s.Corpses.Count; return n; }
        }

        // ---------------------------------------------------------------- cemetery

        void EnsureCemetery(SettlementRuntime rt)
        {
            var s = rt.Data;
            EnsureFuneralLists(s);
            ConvertYards26(rt);   // Stage 26: old saves: slots, one cemetery
            if (!s.HasCemetery)
            {
                if (s.Erased || !FindCemeterySpot(rt, out var spot)) return;
                s.Cemetery = spot;
                s.HasCemetery = true;
                s.CemeteryRadius = CemeteryView.FenceRadius;
                s.HasCemeteryToward = false;
                Notifications.Post("«" + s.Name + "»: люди облаштували кладовище на краю селища", spot);
            }
            else if (!s.Erased && CemeterySlopeDiff82(s.Cemetery, Mathf.Max(CemeteryView.FenceRadius, s.CemeteryRadius)) > 1.35f)
            {
                // Stage 82 (report 112536): automatically relocate legacy cliffside cemeteries onto flat ground!
                if (FindCemeterySpot(rt, out var flatSpot) && CemeterySlopeDiff82(flatSpot, CemeteryView.FenceRadius) <= 1.25f)
                {
                    s.Cemetery = flatSpot;
                    s.HasCemeteryToward = false;
                    int key0 = s.Id * 64;
                    if (_cemeteryViews.TryGetValue(key0, out var oldV) && oldV != null) { Destroy(oldV.gameObject); _cemeteryViews.Remove(key0); }
                }
            }
            GrowYard26(rt);   // Stage 26: one plot always free
            var parent = YardParent(s);
            if (parent == null) return;
            int yards = YardCount(s);
            for (int k = 0; k < yards; k++)
            {
                int key = s.Id * 64 + k;
                float r = YardRadius(s, k);
                if (!_cemeteryViews.TryGetValue(key, out var view) || view == null || Mathf.Abs(view.Radius - r) > 0.01f)
                {
                    if (view != null) Destroy(view.gameObject);   // Stage 26: a grown fence is built anew
                    var go = new GameObject("Cemetery_" + k);
                    go.transform.SetParent(parent, false);
                    view = go.AddComponent<CemeteryView>();
                    view.Init(_planet, YardCenter(s, k), YardToward(s, k), r);   // Stage 13: the gate faces the village
                    view.SettlementId = s.Id;
                    view.Yard = k;
                    _cemeteryViews[key] = view;
                    if (!s.Erased) ClearCemeteryGround(rt, YardCenter(s, k), r);
                }
                else if (view.transform.parent != parent) view.transform.SetParent(parent, true);
                view.Refresh(s.Graves, _clock.State.Day, k);
            }
        }

        /// <summary>A land point between minR and maxR from the campfire, clear of buildings, trees, water, cemetery and pasture.</summary>
        bool FindFreeSpot(SettlementRuntime rt, float minR, float maxR, float clearance, out Vector3 spot, System.Func<Vector3, bool> accept = null)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            SphericalMath.TangentBasis(s.Center, out var t1, out var t2);
            float bestScore = float.MinValue;
            spot = s.Center;
            for (int ring = 0; ring < 4; ring++)
            {
                float dist = Mathf.Lerp(minR, maxR, ring / 3f);
                for (int k = 0; k < 20; k++)
                {
                    float a = (k + ring * 0.37f) * Mathf.PI * 2f / 20f;
                    Vector3 d = SphericalMath.Rotate(s.Center, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), dist / R);
                    if (_planet.Data.IsWater(d)) continue;
                    float clear = float.MaxValue;
                    bool bad = false;
                    float e0 = _planet.Data.ElevationAt(d);
                    float maxSlopeDiff = 0f;
                    SphericalMath.TangentBasis(d, out var u1, out var u2);
                    for (int i = 0; i < 8 && !bad; i++)
                    {
                        float aa = i * Mathf.PI * 0.25f;
                        Vector3 qp = SphericalMath.Rotate(d, u1 * Mathf.Cos(aa) + u2 * Mathf.Sin(aa), clearance / R);
                        if (_planet.Data.IsWater(qp)) bad = true;
                        else maxSlopeDiff = Mathf.Max(maxSlopeDiff, Mathf.Abs(_planet.Data.ElevationAt(qp) - e0));
                    }
                    // Stage 82 (reports 092507, 112536): strictly require flat ground for cemeteries (max slope <= 1.20u)
                    if (bad || maxSlopeDiff > 1.20f) continue;
                    foreach (var b in s.Buildings)
                        if (b != null) clear = Mathf.Min(clear, SphericalMath.ArcDistance(b.Position, d, R) - BuildingCatalog_Footprint(b));
                    foreach (var n in rt.Nodes)
                        if (n != null && n.Type != ResourceType.Wood) clear = Mathf.Min(clear, SphericalMath.ArcDistance(n.Position, d, R) - 1.5f);
                    for (int y = 0; y < YardCount(s); y++) clear = Mathf.Min(clear, SphericalMath.ArcDistance(YardCenter(s, y), d, R) - YardRadius(s, y));
                    if (s.HasPasture) clear = Mathf.Min(clear, SphericalMath.ArcDistance(s.Pasture, d, R) - PastureRadiusOf(s));
                    if (s.Statues != null) foreach (var st in s.Statues) if (st != null) clear = Mathf.Min(clear, SphericalMath.ArcDistance(st.Position, d, R) - 1.2f);   // Stage 27
                    if (s.FountainPos81.sqrMagnitude > 0.5f) clear = Mathf.Min(clear, SphericalMath.ArcDistance(s.FountainPos81, d, R) - 4.5f);
                    if (clear < clearance) continue;
                    if (accept != null && !accept(d)) continue;   // Fix pack 5
                    float score = Mathf.Min(clear, clearance * 2f) - ring * 0.5f - maxSlopeDiff * 4.5f;
                    if (score > bestScore) { bestScore = score; spot = d; }
                }
                if (bestScore > float.MinValue) return true;
            }
            return false;
        }

        float CemeterySlopeDiff82(Vector3 center, float radius)
        {
            if (_planet == null) return 0f;
            float R = _planet.Data.Radius;
            float e0 = _planet.Data.ElevationAt(center);
            float maxDiff = 0f;
            SphericalMath.TangentBasis(center, out var u1, out var u2);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Vector3 q = SphericalMath.Rotate(center, u1 * Mathf.Cos(a) + u2 * Mathf.Sin(a), radius / R);
                maxDiff = Mathf.Max(maxDiff, Mathf.Abs(_planet.Data.ElevationAt(q) - e0));
            }
            return maxDiff;
        }

        static float BuildingCatalog_Footprint(BuildingData b) => BuildingCatalog.Footprint(b.Type);

        /// <summary>
        /// Fix pack 5: a cemetery at d (its gate faces the village) can be walked into and out of: the ground 2.2 units in
        /// front of the gate is dry and clear of houses and fields, and a lane of FenceLane stays between its fence and
        /// the fences of the other cemeteries and the pasture.
        /// </summary>
        bool YardSpotOpen(SettlementRuntime rt, Vector3 d)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius, fr = CemeteryView.FenceRadius + 1.5f;   // Stage 26: a new yard keeps room to grow
            Vector3 gate = SphericalMath.MoveTowards(d, s.Center, (fr + 2.2f) / R);
            if (_planet.Data.IsWater(gate)) return false;
            foreach (var b in s.Buildings)
            {
                if (b == null) continue;
                float reach = b.Type == BuildingType.Farm ? FieldHalf * 1.42f : BuildingCatalog.Footprint(b.Type);
                if (SphericalMath.ArcDistance(gate, b.Position, R) < reach + 1.2f) return false;
            }
            for (int y = 0; y < YardCount(s); y++)
            {
                Vector3 yc = YardCenter(s, y);
                float yr = YardRadius(s, y);
                if (SphericalMath.ArcDistance(d, yc, R) < yr + fr + FenceLane || SphericalMath.ArcDistance(gate, yc, R) < yr + 1.5f) return false;
            }
            if (s.HasPasture)
            {
                float pr = PastureRadiusOf(s);
                if (SphericalMath.ArcDistance(d, s.Pasture, R) < pr + fr + FenceLane || SphericalMath.ArcDistance(gate, s.Pasture, R) < pr + 1.5f) return false;
            }
            return true;
        }

        /// <summary>Fix pack 5: places of the funeral inside a cemetery stay this far from its centre (0.9 inside the rails;
        /// walkers are kept 0.65 off them, the path grid 0.75). Stage 26: per yard, the fence grows.</summary>
        static float YardInner(SettlementData s, int yard) => YardRadius(s, yard) - 0.9f;

        /// <summary>
        /// Fix pack 5: a place at a grave pulled inside the fence. The gravedigger's and the helpers' places at the front graves
        /// (5.55-5.7 from the centre) and many mourners' places (2.4-4.2 round the grave in any direction) lay on the rails or
        /// outside: nobody could reach them, people pressed against the fence. Graves of old overfull yards that lie outside
        /// the fence keep their places.
        /// </summary>
        Vector3 InsideYard(SettlementData s, int yard, Vector3 grave, Vector3 p)
        {
            float R = _planet.Data.Radius;
            Vector3 c = YardCenter(s, yard).normalized;
            float inner = YardInner(s, yard);
            if (SphericalMath.ArcDistance(grave, c, R) > YardRadius(s, yard) - 0.5f) return p;
            if (SphericalMath.ArcDistance(p, c, R) <= inner) return p;
            SphericalMath.TangentBasis(c, out var t1, out _);
            Vector3 t = SphericalMath.ProjectTangent(p - c, c, t1);
            return SphericalMath.Rotate(c, t, inner / R);
        }

        /// <summary>Fix pack 5: a helper's place round the grave, inside the fence.</summary>
        Vector3 YardRingSpot(SettlementData s, CorpseRecord c, Vector3 grave, float ang, float dist) =>
            InsideYard(s, c.Yard, grave, GraveRingSpot(grave, ang, dist));

        /// <summary>Fix pack 5: the place of mourner i at the grave: inside the fence and at most 4.6 from the grave.</summary>
        Vector3 MournerSpot(SettlementData s, CorpseRecord c, Vector3 grave, int i)
        {
            Vector3 p = YardRingSpot(s, c, grave, i * 2.39996f, 2.4f + (i % 3) * 0.9f);
            if (SphericalMath.ArcDistance(p, grave, _planet.Data.Radius) > 4.6f)
                p = InsideYard(s, c.Yard, grave, SphericalMath.MoveTowards(grave, p, 2.4f / _planet.Data.Radius));
            return p;
        }

        // ---------------------------------------------------------------- the funeral

        // ---------------------------------------------------------------- Stage 16: pallbearers and the procession

        static int BearerCount(CorpseRecord c) => c.Helpers != null ? c.Helpers.Count : 0;
        VillagerData Bearer(CorpseRecord c, int i) => c.Helpers != null && i < c.Helpers.Count ? GetVillager(c.Helpers[i]) : null;
        static bool IsBearer(CorpseRecord c, int id) => c.CarrierId == id || c.HelperId == id || (c.Helpers != null && c.Helpers.Contains(id));

        void DropLostBearers(CorpseRecord c)
        {
            if (c.Helpers == null) return;
            for (int i = c.Helpers.Count - 1; i >= 0; i--)
            {
                var h = GetVillager(c.Helpers[i]);
                if (h != null && h.Alive && !h.Possessed && !h.Carried && !h.Brawling && h.CampaignId == 0 && h.BurnMinutes <= 0f &&
                    !VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(h)) continue;   // Fix pack 3: a hungry / thirsty bearer goes to eat
                FreeFuneralWalker(h);
                c.Helpers.RemoveAt(i);
            }
        }

        /// <summary>A point offset from dir by a tangent vector (world units).</summary>
        Vector3 Offset(Vector3 dir, Vector3 tangent)
        {
            float m = tangent.magnitude;
            return m < 1e-5f ? dir.normalized : SphericalMath.Rotate(dir.normalized, tangent / m, m / _planet.Data.Radius);
        }

        static Vector3 Tangent(Vector3 up, Vector3 v, Vector3 fallback)
        {
            Vector3 t = v - up * Vector3.Dot(v, up);
            if (t.sqrMagnitude < 1e-12f) t = fallback - up * Vector3.Dot(fallback, up);
            if (t.sqrMagnitude < 1e-12f) SphericalMath.TangentBasis(up, out t, out _);
            return t.normalized;
        }

        /// <summary>Two by two behind the coffin.</summary>
        Vector3 ProcessionSlot(CorpseRecord c, int i)
        {
            Vector3 up = c.Position.normalized;
            Vector3 fwd = Tangent(up, c.Fwd, Vector3.forward);
            Vector3 right = Vector3.Cross(up, fwd).normalized;
            int row = i / 2, col = i % 2;
            return Offset(c.Position, -fwd * (2.9f + row * 1.3f) + right * ((col - 0.5f) * 1.2f));
        }

        /// <summary>
        /// Every simulation tick. Stage 16: four pallbearers (the leader and up to three helpers) fetch the body, lay it
        /// into a coffin and carry it on their shoulders, one at each corner, the whole village walking two by two behind
        /// them; at the grave they dig, lower the coffin and close the grave while everybody stands around it.
        /// </summary>
        void TickFunerals(float minutes)
        {
            for (int r = 0; r < _runtimes.Count; r++)
            {
                var rt = _runtimes[r];
                var s = rt.Data;
                if (s.Corpses == null || s.Corpses.Count == 0) continue;
                for (int i = s.Corpses.Count - 1; i >= 0; i--)
                {
                    var c = s.Corpses[i];
                    if (!EnsureCorpseView(s, c)) continue;   // Fix pack 3: a lost body view is rebuilt (or the body removed consistently)
                    TickGraveDigger(rt, c, minutes);   // Stage 17: the grave is dug before the coffin comes
                    if (c.CarrierId < 0) continue;
                    var u = GetVillager(c.CarrierId);
                    _corpseViews.TryGetValue(c.VillagerId, out var cv);
                    // Fix pack 3: a hungry / thirsty leading bearer hands the coffin to a helper (or puts it down) and goes to eat
                    if (!c.ByGod && u != null && u.Alive && VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(u))
                    {
                        VillagerData heir = null;
                        if (c.Helpers != null)
                            for (int h = 0; h < c.Helpers.Count && heir == null; h++)
                            {
                                var hb = GetVillager(c.Helpers[h]);
                                if (hb == null || !hb.Alive || VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(hb)) continue;
                                heir = hb;
                                c.Helpers.RemoveAt(h);
                            }
                        if (heir == null) { if (cv != null) cv.PutDown(); ReleaseUndertaker(c); continue; }
                        c.CarrierId = heir.Id;
                        FreeFuneralWalker(u);
                        u = heir;
                        if (cv != null && c.Phase == 1) { var hv = GetView(heir.Id); cv.SetCarriers(hv != null ? hv.transform : null, null); }
                    }
                    if (u == null || !u.Alive || u.Possessed != c.ByGod || u.Carried || u.Brawling || u.CampaignId != 0)
                    {
                        if (cv != null) cv.PutDown();
                        ReleaseUndertaker(c);
                        continue;
                    }
                    if (c.ByGod) { if (c.Phase < 2) c.Position = u.Position; continue; }   // the god's body carries it
                    DropLostBearers(c);
                    switch (c.Phase)
                    {
                        case 0:
                        {
                            c.PhaseMinutes += minutes;
                            for (int h = 0; h < BearerCount(c); h++)
                            {
                                var b = Bearer(c, h);
                                if (b != null) StepToward(b, GraveRingSpot(c.Position, 0.8f + h * 1.7f, 1.4f), 1.8f * minutes, 0.4f);
                            }
                            if (StepToward(u, c.Position, 1.8f * minutes, 0.8f) || c.PhaseMinutes > 60f)
                            {
                                if (!c.HasPlot && !ReservePlot(rt, c)) { ReleaseUndertaker(c); break; }   // no room anywhere yet (Stage 17: keep the plot being dug)
                                c.Phase = 1;
                                c.PhaseMinutes = 0f;
                                c.Fwd = Tangent(u.Position.normalized, PlotDirection(s, c) - u.Position, Vector3.forward);
                                var uv = GetView(u.Id);
                                if (cv != null) { cv.MakeCoffin(); cv.SetCarriers(uv != null ? uv.transform : null, null); }
                                VillagerView.Play(u.Id, Gesture.Bow, 1f);
                                CallMourners(rt, c, PlotDirection(s, c));   // the village gathers behind the coffin
                                FuneralGloat(rt, c);
                            }
                            break;
                        }
                        case 1:
                        {
                            if (!c.HasPlot && !ReservePlot(rt, c)) { if (cv != null) cv.PutDown(); ReleaseUndertaker(c); break; }
                            if (cv != null && !cv.HasCarrier30) { var cuv = GetView(u.Id); if (cuv != null) { cv.MakeCoffin(); cv.SetCarriers(cuv.transform, null); } }   // Stage 30: after a reload
                            c.PhaseMinutes += minutes;
                            Vector3 grave = PlotDirection(s, c);
                            bool ready = true;   // the procession starts when every bearer holds his corner
                            for (int h = BearerCount(c) - 1; h >= 0; h--)
                            {
                                var b = Bearer(c, h);
                                if (b != null && SphericalMath.ArcDistance(b.Position, u.Position, _planet.Data.Radius) > 3.2f)
                                {
                                    // Never deadlock forever waiting for a bearer stuck behind a fence: after 12 min, release that helper and proceed
                                    if (c.PhaseMinutes > 12f)
                                    {
                                        FreeFuneralWalker(b);
                                        if (c.Helpers != null && h < c.Helpers.Count) c.Helpers.RemoveAt(h);
                                        else if (c.HelperId == b.Id) c.HelperId = -1;
                                    }
                                    else { ready = false; }
                                }
                            }
                            bool there = false;
                            if (ready) there = StepToward(u, grave, 1.1f * minutes, 1.8f);
                            else { u.Action = ActionType.Idle; u.Phase = ActionPhase.Performing; u.Destination = u.Position; }
                            // Stage 46 safety valve: if the leader is trapped by fences/buildings for > 45 game minutes, arrive smoothly at the grave edge
                            if (c.PhaseMinutes > 45f)
                            {
                                there = true;
                                u.Position = LeaderPitSpot(s, c, grave);
                                u.PreviousPosition = u.Position;
                                for (int h = 0; h < BearerCount(c); h++)
                                {
                                    var b = Bearer(c, h);
                                    if (b != null)
                                    {
                                        b.Position = h == 0 ? FootPitSpot(s, c, grave) : YardRingSpot(s, c, grave, 1.2f + h * 2.1f, 2.4f);
                                        b.PreviousPosition = b.Position;
                                    }
                                }
                            }
                            Vector3 up = u.Position.normalized;
                            Vector3 fwd = Tangent(up, grave - u.Position, c.Fwd);
                            Vector3 right = Vector3.Cross(up, fwd).normalized;
                            c.Fwd = fwd;
                            c.Position = Offset(u.Position, -fwd * 0.95f + right * 0.6f);   // the coffin's centre
                            KeepShoulder(u);
                            for (int h = 0; h < BearerCount(c); h++)
                            {
                                var b = Bearer(c, h);
                                if (b == null) continue;
                                Vector3 corner = h == 0 ? fwd * 0.95f + right * 0.6f : h == 1 ? -fwd * 0.95f - right * 0.6f : -fwd * 0.95f + right * 0.6f;
                                // Direct corner follow (no GateWaypoint detours around nearby pen fences while holding the coffin!)
                                Vector3 targetCorner = Offset(c.Position, corner);
                                float distC = SphericalMath.ArcDistance(b.Position, targetCorner, _planet.Data.Radius);
                                if (distC > 0.12f)
                                {
                                    Vector3 nextB = SphericalMath.MoveTowards(b.Position, targetCorner, Mathf.Min(1.7f * minutes, distC) / _planet.Data.Radius);
                                    if (!_planet.Data.IsWater(nextB)) { b.PreviousPosition = b.Position; b.Position = nextB; }
                                    b.Destination = targetCorner;
                                    b.Action = ActionType.Wander;
                                    b.Phase = ActionPhase.Moving;
                                }
                                KeepShoulder(b);
                            }
                            GrieveAtGrave(rt, c, grave, minutes);
                            if (there)
                            {
                                c.Phase = 2;
                                c.PhaseMinutes = 0f;
                                c.Position = SphericalMath.MoveTowards(grave, u.Position, -1.2f / _planet.Data.Radius);
                                AlignWithGrave(s, c, grave);
                                if (cv != null) cv.PutDown();
                                if (c.Mourners == null) CallMourners(rt, c, grave);
                            }
                            break;
                        }
                        default:
                        {
                            if (!c.HasPlot && !ReservePlot(rt, c)) { ReleaseUndertaker(c); break; }
                            Vector3 grave = PlotDirection(s, c);
                            var pit = PitFor(s, c, grave);
                            GrieveAtGrave(rt, c, grave, minutes);
                            if (c.DugMinutes < GraveDigMinutes)
                            {
                                // Stage 17: the grave is not ready yet: the coffin rests beside it, two bearers help the digger
                                int diggers = c.DiggerId >= 0 ? 1 : 0;
                                if (StepToward(u, LeaderPitSpot(s, c, grave), 1.5f * minutes, 0.35f)) { DigAt(u, grave); diggers++; }   // Stage 25: beside the digger, not in the pit
                                for (int h = 0; h < BearerCount(c); h++)
                                {
                                    var b = Bearer(c, h);
                                    if (b == null || !StepToward(b, h == 0 ? FootPitSpot(s, c, grave) : YardRingSpot(s, c, grave, 1.2f + h * 2.1f, 2.4f), 1.5f * minutes, 0.4f)) continue;   // Fix pack 5: inside the fence
                                    if (h == 0) { DigAt(b, grave); diggers++; continue; }
                                    b.LookAt = grave;
                                    b.HasLookAt = true;
                                }
                                if (c.DiggerId < 0 || diggers > 1) c.DugMinutes += minutes * Mathf.Max(0, diggers - (c.DiggerId >= 0 ? 1 : 0));
                                if (pit != null) pit.SetDug(c.DugMinutes / GraveDigMinutes, true);
                                break;
                            }
                            // The grave is open: lower the coffin into it, then fill it with the earth from the heap.
                            // Stage 25: the gravedigger keeps his own spot (TickGraveDigger); he was also sent to a second spot
                            // here every tick, so he jerked back and forth between the two
                            c.PhaseMinutes += minutes;
                            float k = c.PhaseMinutes / BurialWorkMinutes;
                            const float lower = 0.4f;
                            for (int h = -1; h < BearerCount(c); h++)
                            {
                                var b = h < 0 ? u : Bearer(c, h);
                                if (b == null) continue;
                                Vector3 spot = h < 0 ? LeaderPitSpot(s, c, grave) : h == 0 ? FootPitSpot(s, c, grave) : YardRingSpot(s, c, grave, 1.2f + h * 2.1f, 2.4f);   // Stage 25 (Fix pack 5: inside the fence)
                                if (!StepToward(b, spot, 1.5f * minutes, 0.4f)) continue;
                                if (k >= lower && h <= 0) { DigAt(b, grave); continue; }   // filling the grave
                                b.LookAt = grave;
                                b.HasLookAt = true;
                                var bv = GetView(b.Id);
                                if (bv != null && bv.CurrentGesture == Gesture.None && _rng.NextDouble() < 0.25)
                                    bv.PlayGesture(k < lower ? Gesture.Shoulder : Gesture.Bow, k < lower ? 1.5f : 0f, 0f, -1);
                            }
                            if (k < lower)
                            {
                                c.Position = grave;
                                AlignWithGrave(s, c, grave);   // Stage 20: lowered straight into the pit, along it
                                if (cv != null) cv.SetSink(k / lower);   // lowered on ropes into the pit
                            }
                            else
                            {
                                if (cv != null) cv.SetSink(1f);
                                if (pit != null) pit.SetFilled((k - lower) / (1f - lower));
                            }
                            if (c.PhaseMinutes >= BurialWorkMinutes) Bury(rt, c);
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>Stage 20: the coffin lies along the grave (its long side towards the gate), level.</summary>
        void AlignWithGrave(SettlementData s, CorpseRecord c, Vector3 grave)
        {
            Vector3 up = grave.normalized;
            Vector3 f = CemeteryView.Forward(YardCenter(s, c.Yard), YardToward(s, c.Yard));
            f = SphericalMath.ProjectTangent(f, up, f);
            SphericalMath.TangentBasis(up, out var t1, out var t2);
            c.HeadingDeg = Mathf.Atan2(Vector3.Dot(f, t2), Vector3.Dot(f, t1)) * Mathf.Rad2Deg;
        }

        /// <summary>Stage 20: no rocks, pebbles, grass or trees inside a cemetery's fence (they covered the graves).</summary>
        void ClearCemeteryGround(SettlementRuntime rt, Vector3 center, float radius = CemeteryView.FenceRadius)
        {
            float R = _planet.Data.Radius;
            for (int i = rt.Nodes.Count - 1; i >= 0; i--)
            {
                var n = rt.Nodes[i];
                if (n == null || n.Type == ResourceType.Water || n.Type == ResourceType.Fish) continue;
                if (SphericalMath.ArcDistance(n.Position, center, R) < radius + 1.2f) rt.RemoveNode(n);
            }
            ClearSceneryAt(center, radius + 0.8f);
        }

        /// <summary>
        /// Fix pack 3: the view of a body that waits for burial must exist. ClearSceneryAt (paving, square, a new cemetery,
        /// clearing built ground: it skipped only objects named "Corpse", but the view is named "Corpse_id_name") destroyed
        /// it and TerrainFollower could hide it, while the record stayed: the bearers then carried nothing. The view is
        /// rebuilt from the saved data (with the coffin and its carrier); if the data cannot be read the body is removed
        /// for good, bearers and mourners released. False when the body was removed.
        /// </summary>
        bool EnsureCorpseView(SettlementData s, CorpseRecord c)
        {
            if (_corpseViews.TryGetValue(c.VillagerId, out var cv) && cv != null)
            {
                if (!cv.gameObject.activeSelf) cv.gameObject.SetActive(true);
                return true;
            }
            if (!_roots.TryGetValue(s.Id, out var root) || root == null) return true;   // not rendered: the data is enough
            VillagerData data = null;
            if (!string.IsNullOrEmpty(c.Json)) { try { data = JsonUtility.FromJson<VillagerData>(c.Json); } catch { data = null; } }
            if (data == null) { RemoveCorpse(s, c); return false; }
            SpawnCorpseView(c, data, false);
            if (!_corpseViews.TryGetValue(c.VillagerId, out cv) || cv == null) return true;
            if (c.CarrierId >= 0 && c.Phase >= 1)
            {
                cv.MakeCoffin();
                if (c.Phase == 1) { var uv = GetView(c.CarrierId); cv.SetCarriers(uv != null ? uv.transform : null, null); }
            }
            return true;
        }

        /// <summary>Fix pack 3: this villager carries a newborn in a sling (it may not carry a coffin).</summary>
        static bool CarriesInfant(SettlementRuntime rt, VillagerData o)
        {
            foreach (var b in rt.Residents)
                if (b != null && b != o && b.Alive && b.CarrierId == o.Id && SpeciesRegistry.Get(b.SpeciesId).IsInfant(b.AgeYears)) return true;
            return false;
        }

        /// <summary>Fix pack 3: a mourner who first has to eat or drink (urgent need, or already eating / drinking).</summary>
        static bool MournerBusy(VillagerData o) =>
            VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(o) || VillageLife.Villagers.AI.VillagerBrain.IsTendingNeeds(o);

        void KeepShoulder(VillagerData u)
        {
            var view = GetView(u.Id);
            if (view != null && view.CurrentGesture != Gesture.Shoulder) view.PlayGesture(Gesture.Shoulder, 2f);
        }

        void DigAt(VillagerData u, Vector3 grave)
        {
            u.Action = ActionType.Build;
            u.Phase = ActionPhase.Performing;
            u.LookAt = grave;
            u.HasLookAt = true;
            u.Destination = u.Position;
            u.PreviousPosition = u.Position;   // Stage 25: called only when standing at the spot: no snapping back
            var uv = GetView(u.Id);
            if (uv == null) return;
            // Stage 25: a running dig is only extended (VillagerView keeps the rhythm); it used to end every 3 s,
            // fade out to the Build pose (hammer, kneeling / standing) and start again from the beginning
            bool fresh = uv.CurrentGesture == Gesture.None;
            if (fresh || uv.CurrentGesture == Gesture.Dig)
            {
                uv.PlayGesture(Gesture.Dig, 3f);
                if (_rng.NextDouble() < (fresh ? 0.5 : 0.06)) { try { AudioManager.PlayAt(AudioManager.Sfx.Dig, uv.transform.position, 0.7f); } catch {} }   // Stage 19
            }
        }

        /// <summary>Moves a funeral walker; true when it is within reach of the target.</summary>
        bool StepToward(VillagerData u, Vector3 target, float units, float reach)
        {
            float R = _planet.Data.Radius;
            float d = SphericalMath.ArcDistance(u.Position, target, R);
            u.HasLookAt = false;
            if (d <= reach) { u.Phase = ActionPhase.Performing; u.Action = ActionType.Idle; return true; }
            // Fix pack 5: round the fence to its gate and through it, not across the rails
            Vector3 aim = GateWaypoint(u, target);
            float da = SphericalMath.ArcDistance(u.Position, aim, R);
            Vector3 next = SphericalMath.MoveTowards(u.Position, aim, Mathf.Min(units, da) / R);
            next = OffFields30(u, next, target);   // Stage 30: round the fields, not across them
            if (_planet.Data.IsWater(next)) return true;   // cannot get closer
            u.PreviousPosition = u.Position;
            u.Position = next;
            u.Destination = target;
            u.Action = ActionType.Wander;
            u.Phase = ActionPhase.Moving;
            return false;
        }

        /// <summary>Stage 14: family +100, else the opinion of the dead person (enemies below -30).</summary>
        static float FuneralRelation(VillagerData o, int deadId)
        {
            bool family = o.SpouseId == deadId || o.MotherId == deadId || o.FatherId == deadId ||
                          (o.ChildrenIds != null && o.ChildrenIds.Contains(deadId)) || o.ExSpouseId == deadId;
            return family ? 100f : SocialUtil.ValueOf(o, deadId);
        }

        Vector3 GraveRingSpot(Vector3 grave, float ang, float dist)
        {
            SphericalMath.TangentBasis(grave.normalized, out var t1, out var t2);
            return SphericalMath.Rotate(grave.normalized, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), dist / _planet.Data.Radius);
        }

        /// <summary>Stage 14: the whole village comes to the funeral, family and friends first; enemies stay away.</summary>
        void CallMourners(SettlementRuntime rt, CorpseRecord c, Vector3 grave)
        {
            c.Mourners = new List<int>();
            float R = _planet.Data.Radius;
            var order = new List<KeyValuePair<float, VillagerData>>();
            foreach (var o in rt.Residents)
            {
                if (!o.Alive || o.Possessed || o.Brawling || o.Undertaker || o.CampaignId != 0 || o.Carried) continue;
                if (IsBearer(c, o.Id) || o.BurnMinutes > 0f) continue;
                if (o.Action == ActionType.Sleep && o.Phase == ActionPhase.Performing) continue;
                if (SphericalMath.ArcDistance(o.Position, grave, R) > rt.Radius * 6f) continue;
                float rel = FuneralRelation(o, c.VillagerId);
                if (rel <= -30f) continue;
                order.Add(new KeyValuePair<float, VillagerData>(-rel, o));
            }
            order.Sort((a, b) => a.Key.CompareTo(b.Key));
            // Fix pack 3: not the whole village: the family and close friends (opinion 45+) plus a few neighbours; the
            // others go on with their lives. The hungry and thirsty are listed but first eat / drink (GrieveAtGrave).
            int n = 0, others = 0, maxOthers = Mathf.Clamp(1 + rt.Population / 6, 1, 5);
            foreach (var kv in order)
            {
                var o = kv.Value;
                bool close = -kv.Key >= 45f;
                var msp = SpeciesRegistry.Get(o.SpeciesId);
                if (msp.IsInfant(o.AgeYears)) continue;   // rides with its mother
                if (!close && (others >= maxOthers || o.Sick || msp.StageOf(o.AgeYears) == LifeStage.Child || IsBusyElsewhere(rt, o))) continue;
                bool busy = MournerBusy(o);
                Vector3 spot = MournerSpot(rt.Data, c, grave, n);   // Fix pack 5: inside the fence, never on the rails
                if (c.Phase >= 2 && !busy && (_planet.Data.IsWater(spot) || !_brain.OrderMove(o, rt, spot))) continue;   // Stage 16: in procession first
                c.Mourners.Add(o.Id);
                o.MourningFor = c.VillagerId;
                if (!close) others++;
                if (++n >= 16) break;
            }
            if (n > 0) Notifications.Post("«" + rt.Data.Name + "»: село збирається на похорон " + c.Name + " (" + n + " люд.)", grave);
        }

        /// <summary>Stage 14: enemies of the dead person rejoice where they are.</summary>
        void FuneralGloat(SettlementRuntime rt, CorpseRecord c)
        {
            float R = _planet.Data.Radius;
            foreach (var o in rt.Residents)
            {
                if (!o.Alive || o.Possessed || o.Undertaker || o.Carried) continue;
                if (FuneralRelation(o, c.VillagerId) > -30f) continue;
                if (SphericalMath.ArcDistance(o.Position, c.Position, R) > rt.Radius * 3f) continue;
                o.Happiness = Mathf.Min(100f, o.Happiness + 4f);
                VillagerView.Play(o.Id, _rng.NextDouble() < 0.5 ? Gesture.Laugh : Gesture.Cheer, 0f, Random.value * 0.6f, -1);
                var view = GetView(o.Id);
                if (view != null) FloatingText.Spawn(view.transform.position + view.transform.up * 2.3f, view.transform.up, "Нарешті!", new Color(1f, 0.55f, 0.35f), 16, Random.value * 0.6f, 1.6f);
            }
        }

        /// <summary>Stage 14: mourners who reached the grave stand still and grieve; the ones still on the way are hurried on.</summary>
        void GrieveAtGrave(SettlementRuntime rt, CorpseRecord c, Vector3 grave, float minutes)
        {
            if (c.Mourners == null) return;
            float R = _planet.Data.Radius;
            int idx = 0;
            foreach (int id in c.Mourners)
            {
                idx++;
                var o = GetVillager(id);
                if (o == null || !o.Alive || o.Possessed || o.Carried || o.Brawling || o.CampaignId != 0) continue;
                if (MournerBusy(o)) { if (VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(o)) o.HoldUntil = 0; continue; }   // Fix pack 3: eats / drinks first, joins later
                if (c.Phase <= 1)   // Stage 16: the procession walks two by two behind the coffin
                {
                    o.MourningFor = c.VillagerId;
                    o.HoldUntil = 0;
                    Vector3 slot = ProcessionSlot(c, idx - 1);
                    if (SphericalMath.ArcDistance(o.Position, slot, R) > 1.2f &&
                        (o.Action != ActionType.MoveOrder || SphericalMath.ArcDistance(o.Destination, slot, R) > 2.5f))
                        _brain.OrderMove(o, rt, slot);
                    continue;
                }
                float d = SphericalMath.ArcDistance(o.Position, grave, R);
                if (d > 5.2f)
                {
                    Vector3 ring = MournerSpot(rt.Data, c, grave, idx);   // Fix pack 5
                    if (o.Action != ActionType.MoveOrder || SphericalMath.ArcDistance(o.Destination, ring, R) > 2f)
                    {
                        o.HoldUntil = 0;
                        _brain.OrderMove(o, rt, ring);
                    }
                    continue;
                }
                HoldVillager(o, 10f, grave);
                o.MourningFor = c.VillagerId;
                float rel = FuneralRelation(o, c.VillagerId);
                o.Happiness = Mathf.Max(0f, o.Happiness - (rel >= 45f ? 0.05f : 0.01f) * minutes);
                var view = GetView(id);
                if (view == null || view.CurrentGesture != Gesture.None || _rng.NextDouble() > 0.3) continue;
                // Stage 15: everybody grieves: relatives and friends weep, the others weep or pray, some bow their heads
                double roll = _rng.NextDouble();
                Gesture g = rel >= 45f ? (roll < 0.75 ? Gesture.Mourn : Gesture.PrayKneel) :
                            roll < 0.45 ? Gesture.Mourn : roll < 0.7 ? Gesture.PrayKneel : Gesture.Bow;
                view.PlayGesture(g, g == Gesture.Mourn ? 5f : 0f, 0f, -1);
                if (g == Gesture.Mourn)   // tears
                    GestureFx.Sparkles(view.transform.position + view.transform.up * 1.5f, view.transform.up, new Color(0.55f, 0.75f, 1f), 5, 1.4f, 0.3f);
            }
        }

        void Bury(SettlementRuntime rt, CorpseRecord c)
        {
            var s = rt.Data;
            if (!c.HasPlot) ReservePlot(rt, c);
            AddGrave26(s, c);   // Stage 26: on its own plot (an emptied grave there gives its place up)
            Vector3 yardAt = YardCenter(s, c.HasPlot ? c.Yard : 0);
            if (c.Mourners != null)
                foreach (int id in c.Mourners)
                {
                    var o = GetVillager(id);
                    if (o == null || !o.Alive) continue;
                    o.Happiness = Mathf.Min(100f, o.Happiness + 6f);   // farewell brings some peace
                    o.MourningFor = -1;
                    o.HoldUntil = 0;
                    if (FuneralRelation(o, c.VillagerId) >= 45f) VillagerView.Play(o.Id, Gesture.Mourn, 3f, Random.value * 0.5f, -1);
                    else VillagerView.Play(o.Id, Gesture.Bow, 0f, Random.value * 0.5f, -1);
                }
            FuneralGloat(rt, c);
            RemoveCorpse(s, c);
            ReleaseUndertaker(c);   // Stage 16: all four bearers go back to their lives
            EnsureCemetery(rt);
            Notifications.Post("«" + s.Name + "»: поховали " + c.Name + " (" + Mathf.FloorToInt(c.AgeYears) + "). Рідні прощаються біля могили.", yardAt);
        }

        /// <summary>Hourly: an adult of the village takes care of every body that has lain long enough.</summary>
        void HourlyFunerals(SettlementRuntime rt)
        {
            var s = rt.Data;
            EnsureFuneralLists(s);
            if (s.HasCemetery) EnsureCemetery(rt);   // Stage 13: every cemetery (flowers fade day by day)
            if (s.Corpses.Count == 0 || rt.Population == 0) return;
            double now = _clock.State.TotalMinutes;
            float R = _planet.Data.Radius;
            QuietBacklog26(rt, now);   // Stage 26: bodies are never left for ever, newcomers are not buried in work
            int running = 0;
            foreach (var c in s.Corpses) if (c.CarrierId >= 0) running++;
            foreach (var c in s.Corpses)
            {
                if (running >= MaxFunerals26(rt.Population)) break;   // Stage 26: one funeral at a time in a small village
                if (c.CarrierId >= 0 || now - c.DiedAt < BurialDelayMinutes || !c.Found) continue;   // Stage 27: nobody knows of a body far away
                EnsureCemetery(rt);
                if (!s.HasCemetery) return;
                var best = PickBearer(rt, c, null, now);
                if (best == null) continue;
                running++;
                _brain.StopCurrent(best, rt);
                best.Undertaker = true;
                // Fix pack 6: carrying the coffin is karma-neutral now (was Karma.Good +1 "ніс(ла) домовину на похороні")
                best.Task.Active = false;
                c.CarrierId = best.Id;
                c.Phase = 0;
                c.PhaseMinutes = 0f;
                c.HelperId = -1;
                c.Helpers = new List<int>();
                int helpers = rt.Population >= 12 ? 3 : rt.Population >= 7 ? 2 : rt.Population >= 4 ? 1 : 0;   // Fix pack 3: as many as the village can spare
                for (int h = 0; h < helpers; h++)   // Stage 16: up to three more pallbearers, one for each corner
                {
                    var more = PickBearer(rt, c, best, now);
                    if (more == null) break;
                    _brain.StopCurrent(more, rt);
                    more.Undertaker = true;
                    // Fix pack 6: a pallbearer earns no good deed any more (karma-neutral)
                    more.Task.Active = false;
                    c.Helpers.Add(more.Id);
                }
                // Stage 17: a gravedigger goes ahead to the cemetery and digs the grave before the coffin arrives
                if (c.DiggerId < 0 && rt.Population >= 5 && ReservePlot(rt, c))   // Fix pack 3: a small village digs with the bearers
                {
                    var digger = PickBearer(rt, c, best, now);
                    if (digger == null && c.Helpers.Count >= 2) { digger = GetVillager(c.Helpers[c.Helpers.Count - 1]); c.Helpers.RemoveAt(c.Helpers.Count - 1); }
                    if (digger != null)
                    {
                        _brain.StopCurrent(digger, rt);
                        digger.Undertaker = true;
                        Karma.Good(digger, 1, "викопав(ла) могилу для померлого");
                        digger.Task.Active = false;
                        c.DiggerId = digger.Id;
                    }
                }
            }
        }

        /// <summary>Stage 14: the best villager to carry the coffin (relatives first, then the nearest able adult).</summary>
        VillagerData PickBearer(SettlementRuntime rt, CorpseRecord c, VillagerData except, double now)
        {
            float R = _planet.Data.Radius;
            VillagerData best = null;
            float bestScore = float.MaxValue;
            foreach (var o in rt.Residents)
            {
                if (o == except) continue;
                bool urgent = now - c.DiedAt > UrgentBurialMinutes;   // a body never lies for ever
                if (!o.Alive || o.IsBound || o.Possessed || o.Carried || o.Brawling || o.Undertaker || o.CampaignId != 0 || o.BurnMinutes > 0f || o.Health < (urgent ? 15f : 30f)) continue;
                var bsp = SpeciesRegistry.Get(o.SpeciesId);
                var stage = bsp.StageOf(o.AgeYears);
                // Fix pack 3: only the strong carry the coffin: adults, and healthy teens when adults are lacking; never
                // elders or children, the sick, a pregnant woman or a mother with her newborn in the sling. Whoever is
                // hungry or thirsty (or eating, drinking) first takes care of himself and may be chosen in a later hour.
                if (stage == LifeStage.Child || stage == LifeStage.Elder || bsp.IsInfant(o.AgeYears)) continue;
                if (stage == LifeStage.Teen && o.Health < 60f) continue;
                if (o.Sick || o.Pregnant || CarriesInfant(rt, o)) continue;
                if (VillageLife.Villagers.AI.VillagerBrain.HasUrgentNeed(o) || VillageLife.Villagers.AI.VillagerBrain.IsTendingNeeds(o)) continue;
                if (!urgent && (o.Need(NeedType.Safety) < 25f || VillageLife.Villagers.AI.VillagerBrain.HasCriticalNeed(o))) continue;
                float score = SphericalMath.ArcDistance(o.Position, c.Position, R);
                if (stage == LifeStage.Teen) score += urgent ? 15f : 40f;   // adults first
                float rel = FuneralRelation(o, c.VillagerId);
                if (rel >= 100f) score -= 25f; else if (rel >= 45f) score -= 10f;
                if (rel <= -30f) score += 60f;   // an enemy carries the coffin only if nobody else can
                if (score < bestScore) { bestScore = score; best = o; }
            }
            return best;
        }

        // ---------------------------------------------------------------- resurrection

        public bool ResurrectNear(Vector3 dir, float radius, out string message)
        {
            var c = NearestCorpse(dir, radius, out var s);
            if (c != null) return Resurrect(c, s, out message);
            if (ResurrectFromGrave(dir, radius, out message)) return true;   // Stage 15: or someone already buried
            // Stage 48: God can also resurrect dead animal carcasses!
            if (Animals.AnimalManager.Instance != null && Animals.AnimalManager.Instance.ResurrectAnimal48(dir, radius, out var aMsg))
            {
                message = aMsg;
                return true;
            }
            return false;
        }

        /// <summary>Stage 15: the nearest closed grave within radius opens and its dead rises (old graves without data cannot).</summary>
        public bool ResurrectFromGrave(Vector3 dir, float radius, out string message)
        {
            message = null;
            float R = _planet.Data.Radius;
            GraveData best = null;
            SettlementData owner = null;
            Vector3 at = dir;
            float bestD = radius;
            bool oldGrave = false;
            foreach (var s in _settlements)
            {
                if (s.Graves == null || s.Erased) continue;
                foreach (var g in s.Graves)
                {
                    if (g == null || g.Raised || !g.HasSlot || g.Slot < 0) continue;
                    Vector3 gd = GravePlace(s, g);   // Stage 26: every grave at its own slot
                    float d = SphericalMath.ArcDistance(gd, dir, R);
                    if (d >= bestD) continue;
                    if (string.IsNullOrEmpty(g.Json)) { oldGrave = true; continue; }
                    bestD = d; best = g; owner = s; at = gd;
                }
            }
            if (best == null)
            {
                message = oldGrave ? "Ця могила надто стара: душа вже далеко" : "Поруч немає тіл чи могил померлих";
                return false;
            }
            return ResurrectGraveAt(owner, best, at, out message);
        }

        /// <summary>Stage 16: raises a chosen grave (the cemetery window).</summary>
        public bool ResurrectGrave(SettlementData s, GraveData g, out string message)
        {
            message = null;
            if (s == null || g == null || g.Raised) { message = "Ця могила вже порожня"; return false; }
            if (string.IsNullOrEmpty(g.Json)) { message = "Ця могила надто стара: душа вже далеко"; return false; }
            Vector3 at = GravePlace(s, g);   // Stage 26
            return ResurrectGraveAt(s, g, at, out message);
        }

        bool ResurrectGraveAt(SettlementData s, GraveData g, Vector3 at, out string message)
        {
            float R = _planet.Data.Radius;
            var rec = new CorpseRecord
            {
                VillagerId = g.VillagerId, SettlementId = s.Id, Name = g.Name, Cause = g.Cause, AgeYears = g.AgeYears,
                Female = g.Female, Position = SphericalMath.MoveTowards(at, s.Center, 1.2f / R), DiedDay = g.BuriedDay,
                DiedAt = _clock.State.TotalMinutes, Json = g.Json, CarrierId = -1, HelperId = -1
            };
            EnsureFuneralLists(s);
            s.Corpses.Add(rec);
            g.Raised = true;
            string json = g.Json;
            g.Json = null;
            _planet.TryGetGround(at, out var ground, out _);
            GestureFx.Dust(ground, at.normalized);
            if (!Resurrect(rec, s, out message))
            {
                g.Raised = false;
                g.Json = json;
                s.Corpses.Remove(rec);
                return false;
            }
            // Stage 48: remove resurrected person from cemetery completely (no leftover grave, pit, or menu entry)
            s.Graves.Remove(g);
            var rt = GetRuntime(s.Id);
            if (rt != null) EnsureCemetery(rt);
            message = "Воскресіння! " + message;
            return true;
        }


        public bool Resurrect(CorpseRecord c, SettlementData s, out string message)
        {
            message = null;
            if (c == null || s == null) { message = "Тіла немає"; return false; }
            if (_villagers.ContainsKey(c.VillagerId)) { message = c.Name + " уже живе"; return false; }
            var rt = GetRuntime(s.Id);
            if (rt == null || !_roots.ContainsKey(s.Id)) { message = "Поселення цієї людини вже немає"; return false; }
            VillagerData v;
            try { v = JsonUtility.FromJson<VillagerData>(c.Json); }
            catch (System.Exception e) { Debug.LogWarning("[VillageLife] Resurrection failed: " + e.Message); v = null; }
            if (v == null) { message = "Душа " + c.Name + " вже надто далеко"; return false; }
            v.SettlementId = s.Id;   // Stage 27: a missing person may come back to another village
            Vector3 pos = c.Position;
            RemoveCorpse(s, c);

            v.Alive = true;
            v.Health = 70f;
            v.Sick = false;
            v.SickHours = 0f;
            if (v.Needs != null) for (int i = 0; i < v.Needs.Length; i++) v.Needs[i] = Mathf.Max(v.Needs[i], 60f);
            v.Happiness = Mathf.Max(v.Happiness, 70f);
            v.Position = v.PreviousPosition = v.Destination = pos.normalized;
            v.Action = ActionType.Idle;
            v.Phase = ActionPhase.Performing;
            v.HasLookAt = false;
            v.Carried = v.Possessed = v.Brawling = v.Undertaker = false;
            v.CampaignId = 0;
            v.HomeBuildingId = -1;
            v.TargetNodeId = -1;
            v.TargetBuildingId = -1;
            v.PartnerId = -1;
            v.BuildStep = 0;
            v.Delivering = false;
            v.OrderUntil = 0;
            if (v.Task != null) v.Task.Active = false;
            var spouse = GetVillager(v.SpouseId);
            if (spouse == null || spouse.SpouseId != v.Id) v.SpouseId = -1;
            var lover = GetVillager(v.LoverId);
            if (lover == null || lover.LoverId != v.Id) v.LoverId = -1;
            AddVillager(v, rt);
            // Stage 60: remove soul from Heaven/Hell/Queue immediately on cemetery/corpse resurrection (no duplicates!)
            VillageLife.Afterlife.AfterlifeManager55.Instance?.OnVillagerResurrected(v.Id, v.FullName);
            if (s.Deaths > 0) s.Deaths--;

            _planet.TryGetGround(v.Position, out var ground, out _);
            Vector3 up = v.Position.normalized;
            DivineEffect.Beam(ground, up, new Color(1f, 0.9f, 0.6f, 0.9f), 1.8f, 50f, 2.4f);
            GestureFx.Sparkles(ground, up, new Color(1f, 0.92f, 0.6f), 22, 2.4f);
            AudioManager.PlayAt(AudioManager.Sfx.Thunder, ground, 0.25f);
            VillagerView.Play(v.Id, Gesture.Awe, 1.6f);
            VillagerView.Queue(v.Id, Gesture.Cheer, 2f);
            foreach (var o in rt.Residents)
            {
                if (o == v || !o.Alive) continue;
                bool family = o.SpouseId == v.Id || o.MotherId == v.Id || o.FatherId == v.Id || (o.ChildrenIds != null && o.ChildrenIds.Contains(v.Id));
                if (family) o.Happiness = Mathf.Min(100f, o.Happiness + 30f);
            }
            int seen = MiracleWitnesses(null, v.Position, MiracleKind.Resurrect, v);
            message = v.FullName + (v.Gender == Gender.Female ? " воскресла!" : " воскрес!") + (seen > 0 ? " Свідків дива: " + seen : "");
            Notifications.Post("«" + s.Name + "»: " + message, v.Position);
            return true;
        }

        // ---------------------------------------------------------------- where an event happened (Stage 12)

        /// <summary>Notifications.Locator: a living person named in the text, a body, else a settlement «name».</summary>
        bool LocateText(string text, out Vector3 where, out int villagerId)
        {
            where = Vector3.zero;
            villagerId = -1;
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (v.Alive && !string.IsNullOrEmpty(v.FirstName) && text.Contains(v.FullName)) { where = v.Position; villagerId = v.Id; return true; }
            }
            foreach (var s in _settlements)
            {
                if (s.Corpses == null) continue;
                foreach (var c in s.Corpses)
                    if (!string.IsNullOrEmpty(c.Name) && text.Contains(c.Name)) { where = c.Position; return true; }
            }
            SettlementData best = null;
            int bestAt = int.MaxValue;
            foreach (var s in _settlements)
            {
                if (string.IsNullOrEmpty(s.Name)) continue;
                int at = text.IndexOf("«" + s.Name + "»", System.StringComparison.Ordinal);
                if (at >= 0 && at < bestAt) { bestAt = at; best = s; }
            }
            if (best != null) { where = best.Center; return true; }
            return false;
        }

        // ---------------------------------------------------------------- save / clear

        // ---------------------------------------------------------------- Stage 30: funerals across a reload

        bool AbleForFuneral30(SettlementRuntime rt, int id, out VillagerData v)
        {
            v = id > 0 ? GetVillager(id) : null;
            return v != null && v.Alive && v.SettlementId == rt.Data.Id && v.CampaignId == 0 && v.CaravanId30 == 0 && !v.IsCaptive;
        }

        /// <summary>Gives the saved bearers, helpers, gravedigger and mourners of this body their roles back; false = start anew.</summary>
        bool ResumeFuneral30(SettlementRuntime rt, CorpseRecord c)
        {
            if (c.DiggerId >= 0) { if (AbleForFuneral30(rt, c.DiggerId, out var d)) d.Undertaker = true; else c.DiggerId = -1; }
            if (c.DiggerId < 0 && c.DugMinutes < 0f) c.DugMinutes = 0f;
            if (c.CarrierId < 0)   // nobody carried it yet: the body waits (a grave may already be dug)
            {
                c.Phase = 0;
                c.HelperId = -1;
                c.Helpers = null;
                c.Mourners = null;
                return true;
            }
            if (!AbleForFuneral30(rt, c.CarrierId, out var u)) { c.CarrierId = -1; return false; }
            u.Undertaker = true;
            if (c.HelperId >= 0) { if (AbleForFuneral30(rt, c.HelperId, out var h)) h.Undertaker = true; else c.HelperId = -1; }
            if (c.Helpers != null)
                for (int k = c.Helpers.Count - 1; k >= 0; k--)
                {
                    if (AbleForFuneral30(rt, c.Helpers[k], out var h) && h.Id != u.Id) h.Undertaker = true;
                    else c.Helpers.RemoveAt(k);
                }
            if (c.Mourners != null)
                for (int k = c.Mourners.Count - 1; k >= 0; k--)
                {
                    var o = GetVillager(c.Mourners[k]);
                    if (o != null && o.Alive && o.SettlementId == rt.Data.Id && !o.Undertaker) { o.MourningFor = c.VillagerId; o.HoldUntil = 0; }
                    else c.Mourners.RemoveAt(k);
                }
            if (c.Phase < 0 || c.Phase > 2) c.Phase = 0;
            if (c.Phase >= 1 && !c.HasPlot && !ReservePlot(rt, c)) return false;
            return true;
        }

        /// <summary>The coffin as it was: on the bearer's shoulders (phase 1) or set down by the grave (phase 2).</summary>
        void CoffinAfterLoad30(CorpseRecord c)
        {
            if (!_corpseViews.TryGetValue(c.VillagerId, out var cv) || cv == null || c.Phase < 1) return;
            cv.MakeCoffin();
            if (c.Phase == 1) { var uv = GetView(c.CarrierId); cv.SetCarriers(uv != null ? uv.transform : null, null); }
            else cv.PutDown();
        }

        void ClearFunerals()
        {
            _corpseViews.Clear();
            _cemeteryViews.Clear();
            ClearOrphanYards26();   // Stage 26
            ClearSelfCare();        // Stage 26: treatments in progress (not saved: the sick start again)
        }

        /// <summary>After a load: bodies lie where they were, cemeteries are rebuilt.</summary>
        void RestoreFunerals()
        {
            foreach (var rt in _runtimes)
            {
                var s = rt.Data;
                EnsureFuneralLists(s);
                for (int i = s.Corpses.Count - 1; i >= 0; i--)
                {
                    var c = s.Corpses[i];
                    if (c == null || string.IsNullOrEmpty(c.Json) || _villagers.ContainsKey(c.VillagerId)) { s.Corpses.RemoveAt(i); continue; }
                    c.ByGod = false;
                    // Stage 30: a funeral under way goes on (bearers, digger, mourners, the dug grave); when its people are
                    // gone (or the save is older) it starts again from the waiting body, as before
                    bool resumed = ResumeFuneral30(rt, c);
                    if (!resumed)
                    {
                        c.CarrierId = -1;
                        c.HelperId = -1;
                        c.Helpers = null;
                        c.Phase = 0;
                        c.PhaseMinutes = 0f;
                        c.Mourners = null;
                    }
                    VillagerData data = null;
                    try { data = JsonUtility.FromJson<VillagerData>(c.Json); } catch { data = null; }
                    if (data == null) { s.Corpses.RemoveAt(i); continue; }
                    SpawnCorpseView(c, data, false);
                    if (resumed) CoffinAfterLoad30(c);
                }
                if (s.HasCemetery) EnsureCemetery(rt);   // Stage 26: also the cemetery of a village that is gone
            }
        }
    }
}
