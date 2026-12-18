using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 27: a person whose body lay unburied so long that it turned into a skeleton and then was gone. Kept in the
    /// settlement's list of the missing (window «Зниклі люди») with everything known about them: the god can raise them.
    /// </summary>
    [Serializable]
    public sealed class MissingRecord
    {
        public int VillagerId = -1;
        public int SettlementId = -1;
        public string SettlementName;
        public string SpeciesId = "human";
        public string Name;
        public bool Female;
        public float AgeYears;
        public string Cause;
        public int DiedDay, SkeletonDay, VanishedDay;
        public Vector3 Position;
        public string Json;
        public bool Raised;
        public int RaisedDay;
        public string RaisedInto;
    }

    /// <summary>
    /// Stage 27: a memorial statue: a full-height stone figure of the villager who earned it (a great discovery, the
    /// defence of the village), on a pedestal near the village square. The person's data at the moment of the deed is
    /// kept, so the statue keeps their look for ever, even after their death.
    /// </summary>
    [Serializable]
    public sealed class StatueRecord
    {
        public int VillagerId = -1;
        public int SettlementId = -1;
        public string Name;
        public bool Female;
        public float AgeYears;
        /// <summary>0 a discovery, 1 the defence of the village, 2 valour in many fights.</summary>
        public int Kind;
        public string Deed;
        public List<string> MoreDeeds = new List<string>();
        public int Day, Year;
        public Vector3 Position;
        public float HeadingDeg;
        public string Json;
    }

    public sealed partial class SettlementManager
    {
        /// <summary>Game minutes an unburied body lies before only the bones are left (one and a half days).</summary>
        public const float SkeletonAfterMinutes = 36f * 60f;
        /// <summary>Game minutes a skeleton lies before it is gone (two and a half days).</summary>
        public const float VanishAfterMinutes = 60f * 60f;
        /// <summary>A body lying this close to the village centre (or a villager passing this close) is known to the village.</summary>
        const float NoticeDistance27 = 9f;

        public event Action<MissingRecord> PersonVanished;

        readonly Dictionary<StatueRecord, StatueView> _statueViews = new Dictionary<StatueRecord, StatueView>();
        Transform _statueRoot;

        sealed class PlantJob { public int VillagerId, NodeId, SettlementId; public double Started; public double LastOrder; }
        readonly List<PlantJob> _planting27 = new List<PlantJob>();

        static void EnsureStage27(SettlementData s)
        {
            if (s.Missing == null) s.Missing = new List<MissingRecord>();
            if (s.Statues == null) s.Statues = new List<StatueRecord>();
        }

        // ================================================================ bodies: skeletons and the missing

        /// <summary>The village knows about a body lying in it or that somebody of the village came across.</summary>
        bool BodyNoticed27(SettlementRuntime rt, CorpseRecord c)
        {
            if (rt == null || c == null) return false;
            float R = _planet.Data.Radius;
            if (SphericalMath.ArcDistance(c.Position, rt.Data.Center, R) <= Mathf.Max(rt.Radius * 1.3f, 30f)) return true;
            if (rt.Data.HasCemetery && SphericalMath.ArcDistance(c.Position, rt.Data.Cemetery, R) <= 14f) return true;
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var o = rt.Residents[i];
                if (o != null && o.Alive && o.Id != c.VillagerId && SphericalMath.ArcDistance(o.Position, c.Position, R) <= NoticeDistance27) return true;
            }
            return false;
        }

        void DecayBodies27(SettlementRuntime rt, double now)
        {
            var s = rt.Data;
            if (s.Corpses == null) return;
            for (int i = s.Corpses.Count - 1; i >= 0; i--)
            {
                if (i >= s.Corpses.Count) continue;
                var c = s.Corpses[i];
                if (c == null) continue;
                if (c.CarrierId >= 0 || c.ByGod) continue;   // a funeral is going on
                if (!c.Found && rt.Population > 0) c.Found = BodyNoticed27(rt, c);
                double lying = now - c.DiedAt;
                if (c.Decay == 0 && lying >= SkeletonAfterMinutes)
                {
                    c.Decay = 1;
                    c.SkeletonAt = now;
                    if (_corpseViews.TryGetValue(c.VillagerId, out var cv) && cv != null) cv.Skeletonize(true);
                    Notifications.Post("Тіло " + c.Name + " (" + s.Name + ") довго лежало непохованим: від нього лишився скелет. Його ще можна воскресити.", c.Position);
                }
                else if (c.Decay >= 1 && now - c.SkeletonAt >= VanishAfterMinutes) Vanish27(rt, c);
            }
        }

        void Vanish27(SettlementRuntime rt, CorpseRecord c)
        {
            var s = rt.Data;
            EnsureStage27(s);
            string species = s.SpeciesId;
            if (!string.IsNullOrEmpty(c.Json))
            {
                try { var d = JsonUtility.FromJson<VillagerData>(c.Json); if (d != null && !string.IsNullOrEmpty(d.SpeciesId)) species = d.SpeciesId; }
                catch { }
            }
            var m = new MissingRecord
            {
                VillagerId = c.VillagerId, SettlementId = s.Id, SettlementName = s.Name, SpeciesId = species, Name = c.Name, Female = c.Female,
                AgeYears = c.AgeYears, Cause = c.Cause, DiedDay = c.DiedDay, SkeletonDay = c.SkeletonAt > 0 ? (int)(c.SkeletonAt / SimulationTime.MinutesPerDay) + 1 : c.DiedDay,
                VanishedDay = _clock.State.Day, Position = c.Position, Json = c.Json
            };
            s.Missing.Add(m);
            GenealogyBook.MarkVanished(c.VillagerId);   // Stage 28
            if (_planet.TryGetGround(c.Position, out var g, out _)) GestureFx.Dust(g, c.Position.normalized);
            RemoveCorpse(s, c);
            Notifications.Post("Останки " + c.Name + " зникли без сліду. " + (c.Female ? "Її" : "Його") + " внесено до списку зниклих (Вікна → «Зниклі люди»)", c.Position);
            PersonVanished?.Invoke(m);
        }

        /// <summary>Every missing person of every settlement (the window «Зниклі люди»).</summary>
        public void CollectMissing(List<MissingRecord> into, bool includeRaised)
        {
            into.Clear();
            foreach (var s in _settlements)
            {
                if (s == null || s.Missing == null) continue;
                foreach (var m in s.Missing) if (m != null && (includeRaised || !m.Raised)) into.Add(m);
            }
        }

        /// <summary>A skeleton or body lies near (thoughts of the villagers).</summary>
        public bool SkeletonNear(Vector3 at, float distance)
        {
            float R = _planet.Data.Radius;
            foreach (var s in _settlements)
            {
                if (s == null || s.Corpses == null) continue;
                foreach (var c in s.Corpses)
                    if (c != null && c.Decay >= 1 && SphericalMath.ArcDistance(c.Position, at, R) <= distance) return true;
            }
            return false;
        }

        /// <summary>Raises a missing person: home if the village lives, else to the nearest living village (own race first).</summary>
        public bool ResurrectMissing(MissingRecord m, out string message)
        {
            message = null;
            if (m == null) { message = "Нікого не вибрано"; return false; }
            if (m.Raised) { message = m.Name + " вже " + (m.Female ? "повернулася" : "повернувся") + " до живих"; return false; }
            if (string.IsNullOrEmpty(m.Json)) { message = "Душа " + m.Name + " вже надто далеко"; return false; }
            if (_villagers.ContainsKey(m.VillagerId)) { message = m.Name + " уже живе"; return false; }
            float R = _planet.Data.Radius;
            var home = GetRuntime(m.SettlementId);
            SettlementRuntime target = home != null && !home.Data.Erased && home.Population > 0 && _roots.ContainsKey(home.Data.Id) ? home : null;
            if (target == null)
            {
                float best = float.MaxValue;
                foreach (var o in _runtimes)
                {
                    if (o == null || o.Population == 0 || o.Data.Erased || !_roots.ContainsKey(o.Data.Id)) continue;
                    float d = SphericalMath.ArcDistance(o.Data.Center, m.Position, R) + (o.Data.SpeciesId == m.SpeciesId ? 0f : 100000f);
                    if (d < best) { best = d; target = o; }
                }
            }
            if (target == null && home != null && !home.Data.Erased && _roots.ContainsKey(home.Data.Id)) target = home;   // an empty village of their own
            if (target == null) { message = "Немає поселення, куди " + m.Name + " " + (m.Female ? "могла б" : "міг би") + " повернутися"; return false; }
            var s = target.Data;
            Vector3 pos = target == home && SphericalMath.ArcDistance(m.Position, s.Center, R) < s.Radius * 2f && !_planet.Data.IsWater(m.Position)
                ? m.Position : FindLandNear(s.Center, 6f);
            var rec = new CorpseRecord
            {
                VillagerId = m.VillagerId, SettlementId = s.Id, Name = m.Name, Cause = m.Cause, AgeYears = m.AgeYears, Female = m.Female,
                Position = pos, DiedDay = m.DiedDay, DiedAt = _clock.State.TotalMinutes, Json = m.Json, CarrierId = -1, HelperId = -1, Found = true
            };
            EnsureFuneralLists(s);
            s.Corpses.Add(rec);
            if (!Resurrect(rec, s, out message))
            {
                s.Corpses.Remove(rec);
                return false;
            }
            m.Raised = true;
            m.RaisedDay = _clock.State.Day;
            m.RaisedInto = s.Name;
            if (target != home) message += " Тепер " + (m.Female ? "вона живе" : "він живе") + " у «" + s.Name + "».";
            var v = GetVillager(m.VillagerId);
            if (v != null) AddHistory(v, _clock.State.Day, "повернул" + (m.Female ? "ася" : "ся") + " з небуття з волі Творця");
            return true;
        }

        /// <summary>A short description of a settlement for the cards (status, people, race, chief).</summary>
        public string SettlementSummary27(int settlementId, string fallbackName)
        {
            var s = GetSettlement(settlementId);
            if (s == null) return "«" + (fallbackName ?? "?") + "» — поселення більше немає";
            var rt = GetRuntime(settlementId);
            string state = s.Erased ? "стерте з лиця планети" : s.AbsorbedBy >= 0 ? "приєдналося до «" + NameOfSettlement(s.AbsorbedBy) + "»" :
                           (rt != null && rt.Population > 0) ? rt.Population + " мешк." : "спорожніле";
            var chief = GetVillager(s.LeaderId);
            return "«" + s.Name + "» · " + RaceBook.NameOf(s.SpeciesId) + " · " + state + " · засноване в день " + s.FoundedDay +
                   (chief != null && chief.Alive ? " · вождь " + chief.FullName : "");
        }

        string NameOfSettlement(int id) { var s = GetSettlement(id); return s != null ? s.Name : "?"; }

        // ================================================================ memorial statues

        Transform StatueRoot()
        {
            if (_statueRoot == null)
            {
                _statueRoot = new GameObject("MemorialStatues").transform;
                _statueRoot.SetParent(transform, false);
            }
            return _statueRoot;
        }

        /// <summary>
        /// Puts up (or adds a deed to) the statue of a villager. kind: 0 discovery, 1 defence, 2 valour. Returns the
        /// statue, or null when the village has no room for more (a few statues per village, more as it grows).
        /// </summary>
        public StatueRecord ErectStatue(SettlementRuntime rt, VillagerData v, int kind, string deed)
        {
            if (rt == null || v == null || !v.Alive || v.IsCaptive || string.IsNullOrEmpty(deed)) return null;
            // Stage 92 (report 125254): never erect self-statues in tiny 1-11 person hamlets!
            if (rt.Population < 12) return null;
            var s = rt.Data;
            EnsureStage27(s);
            foreach (var old in s.Statues)
                if (old != null && old.VillagerId == v.Id)
                {
                    if (old.Deed == deed || (old.MoreDeeds != null && old.MoreDeeds.Contains(deed))) return old;
                    if (old.MoreDeeds == null) old.MoreDeeds = new List<string>();
                    if (old.MoreDeeds.Count < 8) old.MoreDeeds.Add(deed + " (день " + _clock.State.Day + ")");
                    Notifications.Post("«" + s.Name + "»: на постаменті статуї " + v.FullName + " вибили новий подвиг: " + deed, old.Position);
                    return old;
                }
            int cap = 3 + rt.Population / 12;
            if (s.Statues.Count >= cap) return null;
            float R = _planet.Data.Radius;
            float inner = Mathf.Max(7f, (s.PlazaLevel > 0 ? PlazaRadius(rt, s.PlazaLevel) : 0f) + 2.5f);
            if (!FindFreeSpot(rt, inner, Mathf.Max(inner + 4f, rt.Radius * 0.55f), 2.4f, out var spot) &&
                !FindFreeSpot(rt, 6f, Mathf.Max(12f, rt.Radius * 1.2f), 1.6f, out spot)) return null;
            SphericalMath.TangentBasis(spot, out var t1, out var t2);
            Vector3 toCamp = SphericalMath.ProjectTangent(s.Center - spot, spot, t1);
            float heading = Mathf.Atan2(Vector3.Dot(toCamp, t2), Vector3.Dot(toCamp, t1)) * Mathf.Rad2Deg;
            bool wasCarried = v.Carried, wasPossessed = v.Possessed;
            v.Carried = false; v.Possessed = false;
            string json = JsonUtility.ToJson(v);
            v.Carried = wasCarried; v.Possessed = wasPossessed;
            var rec = new StatueRecord
            {
                VillagerId = v.Id, SettlementId = s.Id, Name = v.FullName, Female = v.Gender == Gender.Female, AgeYears = v.AgeYears,
                Kind = kind, Deed = deed, Day = _clock.State.Day, Year = _clock.State.Year, Position = spot, HeadingDeg = heading, Json = json
            };
            s.Statues.Add(rec);
            SpawnStatueView(rec);
            v.Happiness = Mathf.Min(100f, v.Happiness + 15f);
            AddHistory(v, _clock.State.Day, "на " + (v.Gender == Gender.Female ? "її" : "його") + " честь поставили статую: " + deed);
            foreach (var o in rt.Residents)
                if (o != null && o != v && o.Alive) o.Happiness = Mathf.Min(100f, o.Happiness + (o.SpouseId == v.Id || o.MotherId == v.Id || o.FatherId == v.Id ? 8f : 2f));
            Notifications.Post("«" + s.Name + "» поставило статую пам'яті на честь " + v.FullName + ": " + deed, spot);
            return rec;
        }

        void SpawnStatueView(StatueRecord rec)
        {
            if (rec == null || string.IsNullOrEmpty(rec.Json)) return;
            if (_statueViews.TryGetValue(rec, out var old) && old != null) return;
            VillagerData data = null;
            try { data = JsonUtility.FromJson<VillagerData>(rec.Json); } catch { data = null; }
            if (data == null) return;
            var go = new GameObject("Statue_" + rec.Name);
            go.transform.SetParent(StatueRoot(), false);
            var view = go.AddComponent<StatueView>();
            view.Init(rec, data, _planet);
            _statueViews[rec] = view;
        }

        /// <summary>The statues of all settlements (also of gone villages: their statues stay where they stood).</summary>
        public void CollectStatues(List<StatueRecord> into)
        {
            into.Clear();
            foreach (var s in _settlements) if (s != null && s.Statues != null) foreach (var st in s.Statues) if (st != null) into.Add(st);
        }

        /// <summary>Stage 68 (report 224703): updates every memorial statue of a villager when their name or surname changes.</summary>
        public void SyncStatueNames68(VillagerData v)
        {
            if (v == null || string.IsNullOrEmpty(v.FullName)) return;
            foreach (var s in _settlements)
            {
                if (s == null || s.Statues == null) continue;
                foreach (var st in s.Statues)
                    if (st != null && st.VillagerId == v.Id) st.Name = v.FullName;
            }
        }

        public bool StatueNear(Vector3 at, float distance, out StatueRecord statue)
        {
            statue = null;
            float R = _planet.Data.Radius, best = distance;
            foreach (var s in _settlements)
            {
                if (s == null || s.Statues == null) continue;
                foreach (var st in s.Statues)
                {
                    if (st == null) continue;
                    float d = SphericalMath.ArcDistance(st.Position, at, R);
                    if (d <= best) { best = d; statue = st; }
                }
            }
            return statue != null;
        }

        /// <summary>No building, cemetery or statue is put on a statue.</summary>
        bool StatueBlocks27(SettlementRuntime rt, Vector3 d, float foot)
        {
            var s = rt.Data;
            if (s.Statues == null || s.Statues.Count == 0) return false;
            float R = _planet.Data.Radius;
            foreach (var st in s.Statues)
                if (st != null && SphericalMath.ArcDistance(st.Position, d, R) < foot + 1.4f) return true;
            return false;
        }

        /// <summary>A great discovery (ancient ruins, a hard technology) is honoured with a statue of the discoverer.</summary>
        void OnTechDiscovered27(SettlementRuntime rt, TechDef tech)
        {
            if (rt == null || tech == null || tech.Cost < 70f || rt.Population < 3) return;
            VillagerData best = null;
            float bestScore = -1f;
            foreach (var v in rt.Residents)
            {
                if (v == null || !v.Alive || v.IsCaptive || v.Traits == null) continue;
                var stage = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
                if (stage != LifeStage.Adult && stage != LifeStage.Elder) continue;
                float score = v.Traits.Intelligence + v.Traits.Curiosity * 0.5f + (v.Profession == VillageLife.Jobs.Profession.Scholar ? 0.6f : 0f);
                if (score > bestScore) { bestScore = score; best = v; }
            }
            if (best == null || _rng.NextDouble() > 0.7) return;
            ErectStatue(rt, best, 0, (best.Gender == Gender.Female ? "відкрила" : "відкрив") + " громаді «" + tech.Name + "»");
        }

        /// <summary>The defenders beat off an attack: the bravest of them gets a statue.</summary>
        void OnVillageDefended27(SettlementRuntime defender, VillagerData hero, SettlementData attacker, int enemyFallen)
        {
            if (defender == null || hero == null || attacker == null) return;
            ErectStatue(defender, hero, 1, (hero.Gender == Gender.Female ? "захистила" : "захистив") + " «" + defender.Data.Name + "» від нападу «" + attacker.Name + "»" +
                                           (enemyFallen > 0 ? " (ворогів полягло: " + enemyFallen + ")" : ""));
        }

        void DailyValour27(SettlementRuntime rt)
        {
            if (rt.Population < 4) return;
            foreach (var v in rt.Residents)
            {
                if (v == null || !v.Alive || v.Victories < 6) continue;
                bool has = false;
                if (rt.Data.Statues != null) foreach (var st in rt.Data.Statues) if (st != null && st.VillagerId == v.Id) { has = true; break; }
                if (has) continue;
                ErectStatue(rt, v, 2, (v.Gender == Gender.Female ? "здобула" : "здобув") + " " + v.Victories + " перемог, боронячи односельців");
                return;   // one a day
            }
        }

        // ================================================================ flora and gardens

        /// <summary>The node factory of a NEW settlement: some trees become birches, oaks, spruces... and some bushes wild plants.</summary>
        ResourceNode CreateNode27(SettlementRuntime rt, ResourceType type, Vector3 at, float amount, float regen)
        {
            var n = CreateNode(rt, type, at, amount, regen);
            int hash = CharacterBuilder.Hash(n.Id, 2727);
            if (type == ResourceType.Wood)
            {
                var smp = _planet.Data.Sample(at);
                n.Flora = FloraInfo.WildTreeFor(smp.Biome, smp.TemperatureC, smp.Moisture, hash);
            }
            else if (type == ResourceType.Berries && hash % 100 < 38)
            {
                var smp = _planet.Data.Sample(at);
                int f = FloraInfo.WildPlantFor(smp.Biome, smp.TemperatureC, hash / 100);
                if (f != 0 && f != (int)FloraKind.WildApple) MakeWild27(n, f);
            }
            return n;
        }

        static void MakeWild27(ResourceNode n, int flora)
        {
            n.Flora = flora;
            n.Crop = FloraInfo.Product(flora);
            if (n.Crop == (int)FoodKind.Berries) n.Crop = -1;   // raspberries, blueberries, strawberries are berries
            FloraInfo.Yield(flora, out float amount, out float regen);
            n.Amount = n.MaxAmount = amount;
            n.RegenPerDay = regen;
        }

        /// <summary>
        /// The undergrowth of a settlement: mushrooms in the woods, herbs and strawberries in the meadows, wild apple
        /// trees, fly agarics. createNodes false (a loaded game) only puts back the decorations: the plants are saved.
        /// The random stream is the same both times, so the fly agarics stand where they stood.
        /// </summary>
        void DecorateFlora27(SettlementRuntime rt, Transform nature, bool createNodes)
        {
            if (nature == null) return;
            var s = rt.Data;
            var data = _planet.Data;
            var rng = new System.Random(_seed * 3 + s.Id * 4271 + 27);
            float area = s.Radius * 3f;
            for (int i = 0; i < 260; i++)
            {
                Vector3 d = SphericalMath.RandomNearby(s.Center, area / data.Radius, rng);
                double roll = rng.NextDouble();
                int hash = rng.Next(1 << 30);
                var smp = data.Sample(d);
                if (smp.IsWater) continue;
                float dist = SphericalMath.ArcDistance(d, s.Center, data.Radius);
                if (dist < 22f) continue;   // the village ring stays free
                bool lush = smp.Biome == Biome.Forest || smp.Biome == Biome.Grassland || smp.Biome == Biome.Tundra || smp.Biome == Biome.Mountain;
                if (!lush) continue;
                if (roll < 0.06 && smp.Biome == Biome.Forest)
                {
                    FloraDecorator.SpawnFlyAgaric(nature, _planet, d, new System.Random(hash));
                    continue;
                }
                if (roll > 0.3 || !createNodes) continue;
                if (rt.NearestNode(d, 2.2f) != null) continue;
                int f = FloraInfo.WildPlantFor(smp.Biome, smp.TemperatureC, hash % 1000);
                if (f == 0) continue;
                var n = CreateNode(rt, ResourceType.Berries, d, 6f, 3f);
                MakeWild27(n, f);
                FloraDecorator.SpawnWildPlant(nature, _planet, d, new System.Random(hash), n);
            }
        }

        /// <summary>A finished garden gets six plots (empty: the villagers plant the saplings one by one).</summary>
        void CreateGardenPlots27(SettlementRuntime rt, BuildingData b)
        {
            if (b == null || b.CropStage == 1) return;
            b.CropStage = 1;
            float R = _planet.Data.Radius;
            Vector3 up = b.Position.normalized;
            SphericalMath.TangentBasis(up, out var t1, out var t2);
            Vector3 fwd = SphericalMath.ProjectTangent(rt.Data.Center - up, up, t1);
            if (fwd.sqrMagnitude < 1e-8f) fwd = t1;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(up, fwd).normalized;
            int first = CharacterBuilder.Hash(b.Id, 41) % FloraInfo.GardenKinds.Length;
            Transform nature = _natureRoots.TryGetValue(rt.Data.Id, out var nr) ? nr : null;
            int k = 0;
            for (int iz = -1; iz <= 1; iz += 2)
                for (int ix = -1; ix <= 1; ix++)
                {
                    Vector3 off = right * (ix * 1.6f) + fwd * (iz * 1.0f);
                    Vector3 d = SphericalMath.Rotate(up, off.normalized, off.magnitude / R);
                    // Stage 74 (report 145904): NEVER plant garden tree plots on water or underwater shoreline!
                    if (_planet.Data.IsWaterRaw(d) || _planet.Data.ElevationAt(d) < 0.22f) continue;
                    var n = CreateNode(rt, ResourceType.Berries, d, 0f, 0f);
                    n.Flora = (int)FloraInfo.GardenKinds[(first + k) % FloraInfo.GardenKinds.Length];
                    n.Crop = FloraInfo.Product(n.Flora);
                    n.Growth = -1f;   // an empty plot
                    k++;
                    if (nature != null) FloraDecorator.SpawnGardenTree(nature, _planet, d, new System.Random(n.Id * 31 + 7), n);
                }
            Notifications.Post("«" + rt.Data.Name + "»: сад огороджено! Люди висаджуватимуть яблуні, груші, вишні, сливи й горіхи", b.Position);
        }

        int GardenCount27(SettlementData s)
        {
            int n = 0;
            foreach (var b in s.Buildings) if (b != null && b.Type == BuildingType.Garden) n++;
            return n;
        }

        bool GardenWanted27(SettlementRuntime rt, int pop) =>
            pop >= 6 && BuildingCatalog.Unlocked(BuildingType.Garden, rt.Data) && GardenCount27(rt.Data) < 1 + pop / 25;

        bool CanPlant27(SettlementRuntime rt, VillagerData v, double now)
        {
            if (v == null || !v.Alive || v.Possessed || v.Undertaker || v.Carried || v.Brawling || v.CampaignId != 0 || v.IsCaptive) return false;
            if (v.Task != null && v.Task.Active) return false;
            if (v.HoldUntil > now || VillagerBrain.HasUrgentNeed(v)) return false;
            var stage = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
            if (stage != LifeStage.Adult && stage != LifeStage.Teen) return false;
            return v.Action == ActionType.Idle || v.Action == ActionType.Wander || v.Action == ActionType.Rest || v.Action == ActionType.Socialize;
        }

        void HourlyGardens27(SettlementRuntime rt, double now)
        {
            // Stage 68 (report 221703): ensure every garden ResourceNode has a live 3D GardenTreeView in _natureRoots (recovers saves where ClearScenery wiped garden trees)
            if (_natureRoots.TryGetValue(rt.Data.Id, out var nature) && nature != null)
            {
                var existing = new HashSet<int>();
                for (int i = 0; i < nature.childCount; i++)
                {
                    var gtv = nature.GetChild(i).GetComponent<GardenTreeView>();
                    if (gtv != null && gtv.Node != null) existing.Add(gtv.Node.Id);
                }
                foreach (var n in rt.Nodes)
                {
                    if (n == null || !FloraInfo.IsGarden(n.Flora) || existing.Contains(n.Id)) continue;
                    FloraDecorator.SpawnGardenTree(nature, _planet, n.Position, new System.Random(n.Id * 31 + 7), n);
                }
            }
            if (rt.Population == 0 || rt.IsNightAt(rt.Data.Center) || _clock.State.Season == Season.Winter) return;
            int busy = 0;
            foreach (var j in _planting27) if (j.SettlementId == rt.Data.Id) busy++;
            if (busy >= 2) return;
            ResourceNode plot = null;
            // Stage 53: if an unplanted Garden plot has waited without a gardener, let saplings sprout naturally so trees always grow in Gardens!
            int sprouted = 0;
            foreach (var n in rt.Nodes)
            {
                if (n == null || !FloraInfo.IsGarden(n.Flora) || n.Growth >= 0f) continue;
                bool taken = false;
                foreach (var j in _planting27) if (j.NodeId == n.Id) { taken = true; break; }
                if (!taken)
                {
                    if (plot == null) plot = n;
                    else if (sprouted < 1) { n.Growth = 0.08f; n.Amount = 2f; sprouted++; }
                }
            }
            if (plot == null) return;
            float R = _planet.Data.Radius;
            VillagerData best = null;
            float bestScore = float.MaxValue;
            foreach (var v in rt.Residents)
            {
                if (!CanPlant27(rt, v, now)) continue;
                bool already = false;
                foreach (var j in _planting27) if (j.VillagerId == v.Id) { already = true; break; }
                if (already) continue;
                float score = SphericalMath.ArcDistance(v.Position, plot.Position, R) - (v.Profession == VillageLife.Jobs.Profession.Gatherer ? 20f : 0f) - v.Traits.Diligence * 10f;
                if (score < bestScore) { bestScore = score; best = v; }
            }
            if (best == null) return;
            if (!_brain.OrderMove(best, rt, plot.Position)) return;
            _planting27.Add(new PlantJob { VillagerId = best.Id, NodeId = plot.Id, SettlementId = rt.Data.Id, Started = now, LastOrder = now });
        }

        /// <summary>Every tick: a gardener who reached the plot kneels, digs and plants the sapling.</summary>
        void TickPlanting27()
        {
            if (_planting27.Count == 0) return;
            double now = _clock.State.TotalMinutes;
            float R = _planet.Data.Radius;
            for (int i = _planting27.Count - 1; i >= 0; i--)
            {
                var j = _planting27[i];
                var rt = GetRuntime(j.SettlementId);
                var v = GetVillager(j.VillagerId);
                var n = rt != null ? rt.GetNode(j.NodeId) : null;
                if (rt == null || n == null || v == null || !v.Alive || n.Growth >= 0f || now - j.Started > 300.0 || v.Possessed || v.Undertaker || VillagerBrain.HasUrgentNeed(v))
                {
                    _planting27.RemoveAt(i);
                    continue;
                }
                if (SphericalMath.ArcDistance(v.Position, n.Position, R) <= 2.9f)
                {
                    n.Growth = 0.02f;
                    HoldVillager(v, 40f, n.Position);
                    VillagerView.Play(v.Id, Gesture.Dig, 3.5f);
                    VillagerView.Queue(v.Id, Gesture.HerbPick, 3f);
                    Karma.Good(v, 1, "посадив(ла) дерево в саду");
                    AddHistory(v, _clock.State.Day, "посадил" + (v.Gender == Gender.Female ? "а" : "") + " в саду: " + FloraInfo.Name(n.Flora).Replace(" в саду", "").Replace(" у саду", "").ToLowerInvariant());
                    if (_planet.TryGetGround(n.Position, out var g, out _)) GestureFx.Dust(g, n.Position.normalized);
                    _planting27.RemoveAt(i);
                    continue;
                }
                if (v.Action != ActionType.MoveOrder && now - j.LastOrder > 30.0)
                {
                    if (!CanPlant27(rt, v, now)) { _planting27.RemoveAt(i); continue; }
                    j.LastOrder = now;
                    _brain.OrderMove(v, rt, n.Position);
                }
            }
        }

        void DailyGardens27(SettlementRuntime rt)
        {
            bool winter = _clock.State.Season == Season.Winter;
            foreach (var n in rt.Nodes)
            {
                if (n == null || !FloraInfo.IsGarden(n.Flora) || n.Growth < 0f || n.Growth >= 1f) continue;
                n.Growth = Mathf.Min(1f, n.Growth + (winter ? 0.3f : 1f) / FloraInfo.GrowDays(n.Flora));
                if (n.Growth < 1f) continue;
                FloraInfo.Yield(n.Flora, out float amount, out float regen);
                n.MaxAmount = amount;
                n.RegenPerDay = regen;
                n.Amount = Mathf.Max(n.Amount, amount * 0.3f);
                Notifications.Post("«" + rt.Data.Name + "»: у саду вперше вродило — " + FloraInfo.Name(n.Flora).ToLowerInvariant() + "!", n.Position);
            }
        }

        // ================================================================ the warning before skipping time

        /// <summary>
        /// Stage 27: would every inhabited settlement be in mortal danger during the next 'minutes' if the god does not
        /// step in (hunger without stores, thirst, a plague, a stronger enemy, no couple to continue the line)? The reasons
        /// go into 'reasons' (one line per settlement); worst is the settlement in the worst state (camera focus).
        /// </summary>
        public bool ExtinctionRisk27(float minutes, List<string> reasons, out Vector3 worst)
        {
            reasons.Clear();
            worst = Vector3.zero;
            int inhabited = 0, endangered = 0;
            float worstScore = -1f;
            float days = Mathf.Max(0.05f, minutes / SimulationTime.MinutesPerDay);
            var season = _clock.State.Season;
            foreach (var rt in _runtimes)
            {
                if (rt == null || rt.Population == 0 || rt.Data.Erased) continue;
                inhabited++;
                var s = rt.Data;
                int pop = rt.Population, hungry = 0, thirsty = 0, sick = 0, men = 0, women = 0, young = 0;
                foreach (var v in rt.Residents)
                {
                    if (v == null || !v.Alive) continue;
                    if (v.Need(NeedType.Food) < 25f) hungry++;
                    if (v.Need(NeedType.Water) < 25f) thirsty++;
                    if (v.Sick) sick++;
                    var sp = SpeciesRegistry.Get(v.SpeciesId);
                    var stage = sp.StageOf(v.AgeYears);
                    if (stage == LifeStage.Child || stage == LifeStage.Teen) young++;
                    else if (!v.IsCaptive && v.AgeYears <= sp.FertileMaxAge) { if (v.Gender == Gender.Female) women++; else men++; }
                }
                float food = rt.Stock.Food;
                float foodDays = food / Mathf.Max(1f, pop * 2.5f);
                var why = new List<string>();
                float score = 0f;
                if (hungry >= Mathf.Max(1, pop * 0.4f) && foodDays < Mathf.Min(days, 3f)) { why.Add("голод (голодних " + hungry + ", їжі на " + foodDays.ToString("0.0") + " дн.)"); score += 3f; }
                else if (season == Season.Winter && foodDays < Mathf.Min(days, 6f) * 0.6f) { why.Add("зима, а їжі лише на " + foodDays.ToString("0.0") + " дн."); score += 2f; }
                if (thirsty >= Mathf.Max(1, pop * 0.4f)) { why.Add("спрага (" + thirsty + " без води)" + (s.HasWater ? "" : ", поруч немає води")); score += 3f; }
                if (sick >= Mathf.Max(1, pop * 0.5f)) { why.Add("пошесть (хворих " + sick + " з " + pop + ")"); score += 2.5f; }
                if (pop <= 4 && (men == 0 || women == 0) && young == 0) { why.Add("лише " + pop + " " + (pop == 1 ? "людина" : "людей") + " і немає пари, щоб продовжити рід"); score += 2f; }
                if (rt.UnderAttack && pop <= 6) { why.Add("на нечисленне село напали"); score += 2f; }
                if (AtWarAny(s))
                {
                    foreach (var w in s.Wars)
                    {
                        var e = w != null ? GetRuntime(w.EnemyId) : null;
                        if (e != null && e.Population > pop * 1.6f && s.Morale < 45f) { why.Add("війна з сильнішим «" + e.Data.Name + "» (" + e.Population + " проти " + pop + ")"); score += 2f; break; }
                    }
                }
                if (score >= 2f)
                {
                    endangered++;
                    reasons.Add("«" + s.Name + "» (" + pop + " мешк.): " + string.Join("; ", why));
                    if (score > worstScore) { worstScore = score; worst = s.Center; }
                }
            }
            return inhabited > 0 && endangered == inhabited;
        }

        // ================================================================ hooks (called from the main loop, save and clear)

        void TickStage27(float minutes) => TickPlanting27();

        void HourlyStage27()
        {
            double now = _clock.State.TotalMinutes;
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var rt = _runtimes[i];
                EnsureStage27(rt.Data);
                if (rt.Data.Corpses != null && rt.Data.Corpses.Count > 0) DecayBodies27(rt, now);
                RepairGardens30(rt);   // Stage 30: a garden that lost its plots gets them back
                HourlyGardens27(rt, now);
            }
            foreach (var s in _settlements)
                if (s != null && s.Statues != null)
                    foreach (var st in s.Statues)
                        if (st != null && (!_statueViews.TryGetValue(st, out var view) || view == null)) SpawnStatueView(st);
        }

        void DailyStage27(int day)
        {
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var rt = _runtimes[i];
                if (rt.Population == 0) continue;
                DailyGardens27(rt);
                DailyValour27(rt);
            }
        }

        void RestoreStage27()
        {
            BootstrapGenealogy28();   // Stage 28: the dead of old saves enter the family tree
            foreach (var s in _settlements)
            {
                if (s == null) continue;
                EnsureStage27(s);
                foreach (var st in s.Statues) if (st != null) SpawnStatueView(st);
            }
        }

        void ClearStage27()
        {
            _planting27.Clear();
            _statueViews.Clear();
            if (_statueRoot != null) { _statueRoot.gameObject.SetActive(false); Destroy(_statueRoot.gameObject); }
            _statueRoot = null;
        }
    }
}
