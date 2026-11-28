using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 26: one cemetery per settlement, kept for ever.
    /// - The settlement's cemetery (yard 0) never fills up: its fence is rebuilt wider whenever the next grave would take
    ///   the last free plot, so one plot always stays free for the next funeral. No second cemetery is laid out any more;
    ///   the extra cemeteries of old saves are merged into the first one (graves keep their slots, new slots are added).
    /// - A cemetery never disappears: when two communities unite, one conquers the other or an emptied village is wiped
    ///   off the map, its cemetery (with every grave, its gate and its size) is inherited by the surviving settlement and
    ///   stays where it is (yards 1.. = inherited). Only the god's resurrection opens a grave.
    /// - Bodies never vanish: the bodies of an absorbed village go with its people, the bodies left in an empty village are
    ///   buried by the neighbours, and a body nobody could bury for two days is laid in its grave by the community without
    ///   the full rite (so newcomers in a village that died out do not spend their days only burying).
    /// </summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Stage 74 (report 165121): a body waiting 8 game hours without a funeral is buried quietly so corpses never pile up on the ground.</summary>
        public const float QuietBurialMinutes = 8f * 60f;
        /// <summary>With 4+ bodies waiting, older ones (3 game hours) are buried quietly.</summary>
        public const float BacklogBurialMinutes = 3f * 60f;

        Transform _orphanYards;

        /// <summary>Funerals the village holds at the same time: at least 2, plus 1 per 8 people.</summary>
        static int MaxFunerals26(int pop) => Mathf.Max(2, 1 + Mathf.Max(0, pop) / 8);

        // ---------------------------------------------------------------- yards

        static int YardCount(SettlementData s) => s.HasCemetery ? 1 + (s.InheritedYards != null ? s.InheritedYards.Count : 0) : 0;

        static CemeteryYard InheritedYard(SettlementData s, int k) =>
            k >= 1 && s.InheritedYards != null && k - 1 < s.InheritedYards.Count ? s.InheritedYards[k - 1] : null;

        static Vector3 YardCenter(SettlementData s, int k)
        {
            var y = InheritedYard(s, k);
            return y != null ? y.Center : s.Cemetery;
        }

        /// <summary>The point the gate of yard k faces (the village it was laid out for).</summary>
        static Vector3 YardToward(SettlementData s, int k)
        {
            var y = InheritedYard(s, k);
            if (y != null) return y.Toward;
            return s.HasCemeteryToward ? s.CemeteryToward : s.Center;
        }

        static float YardRadius(SettlementData s, int k)
        {
            var y = InheritedYard(s, k);
            return Mathf.Max(CemeteryView.FenceRadius, y != null ? y.Radius : s.CemeteryRadius);
        }

        /// <summary>Half the angle of the gate opening in the fence (13 degrees at the smallest radius).</summary>
        static float GateHalfDeg(float radius) => Mathf.Asin(Mathf.Clamp01(1.4f / Mathf.Max(1.5f, radius))) * Mathf.Rad2Deg;

        /// <summary>For the UI: how many cemeteries the settlement looks after (its own and the inherited ones).</summary>
        public int CemeteryCount(SettlementData s) => s != null ? YardCount(s) : 0;

        /// <summary>For the UI: the name of yard k ("own" or the village it came from).</summary>
        public string CemeteryName(SettlementData s, int k)
        {
            if (s == null) return "";
            var y = InheritedYard(s, k);
            if (y == null) return "Кладовище «" + s.Name + "»";
            return "Старе кладовище «" + (string.IsNullOrEmpty(y.Origin) ? "?" : y.Origin) + "»";
        }

        Vector3 PlotDirection(SettlementData s, CorpseRecord c) =>
            CemeteryView.GraveDirection(YardCenter(s, c.Yard), YardToward(s, c.Yard), PlaceOf30(s, c.Yard, c.Slot), _planet.Data.Radius);   // Stage 30

        /// <summary>Stage 30: the place inside the fence where logical slot 'slot' of yard k is dug and drawn.</summary>
        static int PlaceOf30(SettlementData s, int k, int slot) => CemeteryView.VisualSlot(slot, CemeteryView.CapacityFor(YardRadius(s, k)));

        /// <summary>Where grave g lies (the yard's centre for a grave without a place).</summary>
        Vector3 GravePlace(SettlementData s, GraveData g) =>
            g != null && g.HasSlot && g.Slot >= 0
                ? CemeteryView.GraveDirection(YardCenter(s, g.Yard), YardToward(s, g.Yard), PlaceOf30(s, g.Yard, g.Slot), _planet.Data.Radius)
                : YardCenter(s, g != null ? g.Yard : 0);

        // ---------------------------------------------------------------- slots

        static bool SlotBusy(SettlementData s, int yard, int slot, CorpseRecord except)
        {
            foreach (var g in s.Graves)
                if (g != null && g.Yard == yard && g.HasSlot && g.Slot == slot && !g.Raised) return true;
            foreach (var c in s.Corpses)
                if (c != null && c != except && c.HasPlot && c.Yard == yard && c.Slot == slot) return true;
            return false;
        }

        /// <summary>The first free plot of a yard (an emptied grave of a resurrected person counts as free).</summary>
        static int FreeSlot(SettlementData s, int yard, CorpseRecord except)
        {
            int limit = s.Graves.Count + s.Corpses.Count + 2;
            for (int i = 0; i < limit; i++) if (!SlotBusy(s, yard, i, except)) return i;
            return limit;
        }

        /// <summary>
        /// Stage 26: graves of old saves get their fixed slots (yard 0 keeps its old order, so nobody's grave moves) and the
        /// extra cemeteries of the old rule are merged into the first one. Runs once per settlement (idempotent).
        /// </summary>
        void ConvertYards26(SettlementRuntime rt)
        {
            var s = rt.Data;
            EnsureFuneralLists(s);
            bool legacy = s.MoreCemeteries.Count > 0;
            for (int i = s.Graves.Count - 1; i >= 0; i--)
            {
                if (s.Graves[i] == null) { s.Graves.RemoveAt(i); continue; }
                if (!s.Graves[i].HasSlot) legacy = true;
            }
            if (!legacy) return;
            int oldYards = 1 + s.MoreCemeteries.Count;
            int next = 0;
            foreach (var g in s.Graves)   // the first cemetery: the old index is the slot
                if (!g.HasSlot && g.Yard <= 0) { g.Yard = 0; g.Slot = next++; g.HasSlot = true; }
            foreach (var g in s.Graves) if (g.HasSlot && g.Yard == 0 && g.Slot >= next) next = g.Slot + 1;
            int moved = 0;
            foreach (var g in s.Graves)   // the graves of the old extra cemeteries move into the grown first one
            {
                if (g.HasSlot) continue;
                g.Yard = 0;
                g.Slot = next++;
                g.HasSlot = true;
                moved++;
            }
            foreach (var c in s.Corpses)
                if (c != null && c.HasPlot && c.Yard != 0) { ReleaseDigger(c, false); c.HasPlot = false; }
            for (int k = 1; k < Mathf.Max(oldYards, 2); k++)
                if (k > s.InheritedYards.Count) DropYardView(s, k);
            s.MoreCemeteries.Clear();
            if (s.HasCemetery) s.CemeteryRadius = Mathf.Min(Mathf.Max(YardRadius(s, 0), CemeteryView.RadiusFor(FreeSlot(s, 0, null) + 1)), MaxYardRadius30(rt));   // Stage 30: capped
            _roadsDirty = true;
            if (moved > 0) Notifications.Post("«" + s.Name + "»: могили з інших кладовищ перенесли на одне спільне кладовище (" + moved + ")", s.Cemetery);
        }

        void DropYardView(SettlementData s, int k)
        {
            int key = s.Id * 64 + k;
            if (_cemeteryViews.TryGetValue(key, out var view) && view != null) Destroy(view.gameObject);
            _cemeteryViews.Remove(key);
        }

        /// <summary>The fence of the own cemetery is moved out so that one plot stays free after every grave and plot taken.</summary>
        bool GrowYard26(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (!s.HasCemetery) return false;
            // Stage 30: the fence grows only up to MaxYardRadius30 (a fixed size, never onto houses, fields or the pasture);
            // an oversized cemetery of an older save is brought back to it. When full, new graves take the oldest places
            float max = MaxYardRadius30(rt);
            float have = YardRadius(s, 0);
            if (have > max + 1e-3f)
            {
                s.CemeteryRadius = max;
                DropYardView(s, 0);
                _roadsDirty = true;
                return true;
            }
            float need = Mathf.Min(CemeteryView.RadiusFor(FreeSlot(s, 0, null) + 1), max);
            if (need > have + 1e-3f)
            {
                s.CemeteryRadius = need;
                DropYardView(s, 0);
                _roadsDirty = true;
                if (!s.Erased) Notifications.Post("«" + s.Name + "»: кладовище розширили — для наступного поховання завжди є вільне місце", s.Cemetery);
                return true;
            }
            // Stage 43: when the cemetery reaches max capacity, demolish the old cemetery and create a new one
            // (all buried records stay in s.Graves with Yard = 0 so anyone from the old cemetery can still be resurrected!)
            int cap = Mathf.Max(8, CemeteryView.CapacityFor(have));
            int activeGraves = 0;
            for (int i = 0; i < s.Graves.Count; i++)
                if (s.Graves[i] != null && s.Graves[i].Yard == 0 && s.Graves[i].HasSlot && s.Graves[i].Slot >= 0 && !s.Graves[i].Raised)
                    activeGraves++;
            if (activeGraves >= cap && !s.Erased)
            {
                RotateFullCemetery43(rt);
                return true;
            }
            return false;
        }

        /// <summary>Stage 43-44: demolishes a full old cemetery and builds a fresh new one without overlapping any buildings, keeping all buried souls accessible for resurrection.</summary>
        void RotateFullCemetery43(SettlementRuntime rt)
        {
            var s = rt.Data;
            Vector3 oldPos = s.Cemetery;
            float R = _planet.Data.Radius;
            // Stage 44: keep HasSlot = true with Slot = -2 so ConvertYards26 NEVER mistakes archived graves for legacy saves!
            for (int i = 0; i < s.Graves.Count; i++)
            {
                var g = s.Graves[i];
                if (g != null && g.Yard == 0) { g.HasSlot = true; g.Slot = -2; }
            }
            foreach (var c in s.Corpses)
            {
                if (c != null && c.Yard == 0 && c.HasPlot)
                {
                    ReleaseDigger(c, false);
                    c.HasPlot = false;
                }
            }
            DropYardView(s, 0);

            // Pick a strictly clear site away from all buildings, pens, pastures & plaza
            Vector3 newSpot = oldPos;
            float clearR = CemeteryView.FenceRadius + 2.5f;
            bool IsClearSite(Vector3 d)
            {
                if (SphericalMath.ArcDistance(d, s.Center, R) < (s.PlazaLevel > 0 ? PlazaRadius(rt, s.PlazaLevel) : 4f) + clearR) return false;
                if (s.HasPasture && SphericalMath.ArcDistance(d, s.Pasture, R) < PastureRadiusOf(s) + clearR) return false;
                foreach (var b in s.Buildings)
                {
                    if (b == null || b.Burned) continue;
                    float br = b.Type == Buildings.BuildingType.Farm ? FieldHalf * 1.5f : Buildings.BuildingCatalog.Footprint(b.Type);
                    if (SphericalMath.ArcDistance(d, b.Position, R) < br + clearR) return false;
                }
                return true;
            }
            if (FindFreeSpot(rt, rt.Radius * 0.75f, rt.Radius * 2.1f, clearR, out var spot,
                    d => IsClearSite(d) && SphericalMath.ArcDistance(d, oldPos, R) > CemeteryView.FenceRadius * 2.4f) ||
                FindFreeSpot(rt, rt.Radius * 0.65f, rt.Radius * 2.4f, clearR, out spot, IsClearSite))
            {
                newSpot = spot;
            }
            s.Cemetery = newSpot;
            s.CemeteryRadius = CemeteryView.FenceRadius;
            s.HasCemeteryToward = false;
            _roadsDirty = true;
            Notifications.Post("«" + s.Name + "»: старе кладовище було знесене, люди зробили нове кладовище", s.Cemetery);
        }

        /// <summary>The parent of the cemetery views: the village root, or a lasting root for a cemetery whose village is gone.</summary>
        Transform YardParent(SettlementData s)
        {
            if (_roots.TryGetValue(s.Id, out var root) && root != null) return root.transform;
            if (s.Graves == null || s.Graves.Count == 0) return null;
            return OrphanRoot26();
        }

        /// <summary>A lasting root for cemeteries whose village is gone (cleared with the world).</summary>
        Transform OrphanRoot26()
        {
            if (_orphanYards == null)
            {
                var go = new GameObject("OldCemeteries");
                go.transform.SetParent(transform, false);
                _orphanYards = go.transform;
            }
            return _orphanYards;
        }

        void ClearOrphanYards26()
        {
            if (_orphanYards != null) Destroy(_orphanYards.gameObject);
            _orphanYards = null;
        }

        // ---------------------------------------------------------------- graves

        /// <summary>Writes the grave of a body into its reserved plot (an emptied grave on that plot gives its place up).</summary>
        GraveData AddGrave26(SettlementData s, CorpseRecord c)
        {
            int yard = c.HasPlot ? c.Yard : 0;
            int slot = c.HasPlot ? c.Slot : FreeSlot(s, 0, c);
            foreach (var old in s.Graves)
                if (old != null && old.Yard == yard && old.HasSlot && old.Slot == slot && old.Raised) old.Slot = -1;
            var g = new GraveData
            {
                Name = c.Name, AgeYears = c.AgeYears, BuriedDay = _clock.State.Day, Cause = c.Cause,
                Stone = TechTree.Has(s, TechId.Masonry), Yard = yard, Slot = slot, HasSlot = true,
                VillagerId = c.VillagerId, Json = c.Json, Female = c.Female   // Stage 15: can be raised again
            };
            s.Graves.Add(g);
            return g;
        }

        /// <summary>The community lays the body in its grave without the procession (an empty village, a long backlog).</summary>
        bool QuietBurial26(SettlementRuntime rt, CorpseRecord c)
        {
            var s = rt.Data;
            if (c == null) return false;
            EnsureCemetery(rt);
            if (!s.HasCemetery) return false;
            ReleaseUndertaker(c);
            ReleaseDigger(c, false);
            c.Yard = 0;
            c.Slot = FreeSlot(s, 0, c);
            c.HasPlot = true;
            AddGrave26(s, c);
            RemoveCorpse(s, c);
            if (_planet.TryGetGround(PlotDirection(s, c), out var g, out _)) GestureFx.Dust(g, PlotDirection(s, c).normalized);
            EnsureCemetery(rt);
            return true;
        }

        /// <summary>Buries every body still lying in the settlement; returns how many.</summary>
        int QuietBurials26(SettlementRuntime rt)
        {
            var s = rt.Data;
            EnsureFuneralLists(s);
            int n = 0;
            for (int i = s.Corpses.Count - 1; i >= 0; i--)
                if (i < s.Corpses.Count && QuietBurial26(rt, s.Corpses[i])) n++;
            return n;
        }

        /// <summary>Hourly: old bodies nobody could take care of are buried quietly (never left on the ground).</summary>
        void QuietBacklog26(SettlementRuntime rt, double now)
        {
            var s = rt.Data;
            int pop = rt.Population;
            int buried = 0;
            for (int i = s.Corpses.Count - 1; i >= 0; i--)
            {
                if (i >= s.Corpses.Count) continue;
                var c = s.Corpses[i];
                if (c == null || c.CarrierId >= 0 || c.ByGod) continue;
                double waited = now - c.DiedAt;
                // Stage 74 (report 165121): even unfound/distant corpses are cleared after 16h; local backlog clears after 3h (4+ bodies) or 8h normally!
                if (!c.Found && waited < 16f * 60f) continue;
                bool backlog = (s.Corpses.Count >= 4 || s.Corpses.Count > Mathf.Max(1, pop)) && waited > BacklogBurialMinutes;
                if (waited < QuietBurialMinutes && !backlog) continue;
                if (QuietBurial26(rt, c)) buried++;
            }
            if (buried > 0)
                Notifications.Post("«" + s.Name + "»: громада поховала " + buried + " давно померлих без довгої процесії — живим треба жити далі", s.HasCemetery ? s.Cemetery : s.Center);
        }

        // ---------------------------------------------------------------- inheritance

        /// <summary>
        /// The surviving settlement takes over everything of the other one that concerns the dead: the bodies (they go with
        /// the people) and every cemetery, which stays where it is with all its graves.
        /// </summary>
        void InheritCemeteries26(SettlementRuntime irt, SettlementRuntime frt)
        {
            if (irt == null || frt == null || irt == frt) return;
            var into = irt.Data;
            var from = frt.Data;
            EnsureFuneralLists(into);
            EnsureFuneralLists(from);
            // Stage 27: the statues stay where they stand and are kept by the surviving village; the missing are remembered there
            EnsureStage27(into);
            EnsureStage27(from);
            into.Statues.AddRange(from.Statues);
            from.Statues.Clear();
            into.Missing.AddRange(from.Missing);
            from.Missing.Clear();
            ConvertYards26(irt);
            ConvertYards26(frt);
            Transform root = _roots.TryGetValue(into.Id, out var rgo) && rgo != null ? rgo.transform : null;
            // the bodies: their funerals start again in the united village
            var bodies = new List<CorpseRecord>(from.Corpses);
            from.Corpses.Clear();
            foreach (var c in bodies)
            {
                if (c == null) continue;
                ReleaseUndertaker(c);
                ReleaseDigger(c, false);
                c.HasPlot = false;
                c.SettlementId = into.Id;
                into.Corpses.Add(c);
                if (root != null && _corpseViews.TryGetValue(c.VillagerId, out var cv) && cv != null) cv.transform.SetParent(root, true);
            }
            if (!from.HasCemetery) return;
            int yards = YardCount(from);
            var map = new int[yards];
            for (int k = 0; k < yards; k++)
            {
                var old = InheritedYard(from, k);
                var y = new CemeteryYard
                {
                    Center = YardCenter(from, k), Toward = YardToward(from, k), Radius = YardRadius(from, k),
                    Origin = old != null && !string.IsNullOrEmpty(old.Origin) ? old.Origin : from.Name
                };
                if (!into.HasCemetery)   // the survivor had none: this one becomes its own (and grows from now on)
                {
                    into.HasCemetery = true;
                    into.Cemetery = y.Center;
                    into.CemeteryRadius = y.Radius;
                    into.CemeteryToward = y.Toward;
                    into.HasCemeteryToward = true;
                    map[k] = 0;
                }
                else
                {
                    into.InheritedYards.Add(y);
                    map[k] = YardCount(into) - 1;
                }
                DropYardView(from, k);
            }
            foreach (var g in from.Graves)
            {
                if (g == null) continue;
                g.Yard = map[Mathf.Clamp(g.Yard, 0, yards - 1)];
                into.Graves.Add(g);
            }
            from.Graves.Clear();
            from.InheritedYards.Clear();
            from.MoreCemeteries.Clear();
            from.HasCemetery = false;
            _roadsDirty = true;
            EnsureCemetery(irt);
        }

        /// <summary>
        /// Before an empty settlement is wiped off the map: its bodies are buried and its cemetery passes to the nearest
        /// living settlement (at any distance). With nobody left on the planet the cemetery simply stays.
        /// </summary>
        void HandOverDead26(SettlementRuntime rt, bool quiet = false)
        {
            var s = rt.Data;
            EnsureFuneralLists(s);
            float R = _planet.Data.Radius;
            SettlementRuntime heir = null;
            float best = float.MaxValue;
            foreach (var o in _runtimes)
            {
                if (o == rt || o.Population == 0 || o.Data.Erased) continue;
                float d = SphericalMath.ArcDistance(o.Data.Center, s.Center, R);
                if (d < best) { best = d; heir = o; }
            }
            int buried = QuietBurials26(rt);
            if (buried > 0) Notifications.Post("Останніх померлих «" + s.Name + "» поховали" + (heir != null ? " люди з «" + heir.Data.Name + "»" : "") + " (" + buried + ")", s.HasCemetery ? s.Cemetery : s.Center);
            for (int i = s.Corpses.Count - 1; i >= 0; i--)   // no place for a grave at all: the bodies go to the heir
            {
                var c = s.Corpses[i];
                if (heir == null || c == null) continue;
                s.Corpses.RemoveAt(i);
                ReleaseUndertaker(c);
                c.HasPlot = false;
                c.SettlementId = heir.Data.Id;
                heir.Data.Corpses.Add(c);
                if (_roots.TryGetValue(heir.Data.Id, out var hr) && hr != null && _corpseViews.TryGetValue(c.VillagerId, out var cv) && cv != null) cv.transform.SetParent(hr.transform, true);
            }
            if (!s.HasCemetery) return;
            if (heir != null)
            {
                int graves = s.Graves.Count;
                InheritCemeteries26(heir, rt);
                if (graves > 0 && !quiet) Notifications.Post("Кладовище покинутого «" + s.Name + "» (" + graves + " могил) лишається на місці: тепер його доглядає «" + heir.Data.Name + "»", heir.Data.Center);
                return;
            }
            var keep = OrphanRoot26();   // nobody left anywhere: the cemetery outlives its village
            for (int k = 0; k < YardCount(s); k++)
                if (_cemeteryViews.TryGetValue(s.Id * 64 + k, out var view) && view != null) view.transform.SetParent(keep, true);
        }
    }
}
