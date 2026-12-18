using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Jobs;
using VillageLife.Saving;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Save / load support: Capture() takes a snapshot of the whole simulation, ClearAll() empties the planet,
    /// Restore() rebuilds settlements, nature, buildings, dens and villagers from a snapshot. Data objects are
    /// kept WHOLE (JsonUtility), so new fields on SettlementData / VillagerData survive save and load untouched.
    /// </summary>
    public sealed partial class SettlementManager
    {
        // Squared distance (unit directions) under which a scenery spawn point is the same saved resource node.
        const float NodeMatchToleranceSqr = 1e-8f;

        /// <summary>
        /// Snapshot of the current world. The lists hold the LIVE data objects: serialize the result right away
        /// (SaveSystem.Save does) and do not keep it around.
        /// </summary>
        public SaveGame Capture(SimulationTime time, float faith)
        {
            var save = new SaveGame
            {
                Version = SaveGame.CurrentVersion,
                SavedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                Seed = _planet != null && _planet.Settings != null ? _planet.Settings.Seed : _seed,   // Stage 30: the seed of this world
                TotalMinutes = time.TotalMinutes,
                TickCount = time.TickCount,
                SpeedIndex = time.SpeedIndex,
                Faith = faith,
                NextSettlementId = _nextSettlementId,
                NextNodeId = _nextNodeId,
                NextBuildingId = _nextBuildingId,
                NextDangerId = _nextDangerId,
                NextVillagerId = _factory != null ? _factory.NextId : 1,
                Day = time.Day,
                Year = time.Year,
                SettlementCount = _settlements.Count,
                TerrainFormat = TerrainTileStore.SaveFormat,   // Stage 29: the relief per area (TerrainTileStore)
                Races = RaceBook.CaptureRaces(),               // Stage 27
                RaceRelations = RaceBook.CaptureRelations(),
                Genealogy = GenealogyBook.Capture()            // Stage 28: the family trees
            };
            if (_planet != null && _planet.Data != null) _planet.Data.ExportEdits(save.TerrainEdits, save.TerrainTiles);
            for (int i = 0; i < _settlements.Count; i++) save.Settlements.Add(_settlements[i]);
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (v != null && v.Alive) save.Villagers.Add(v); // dying this tick: not saved
            }
            save.Population = save.Villagers.Count;
            save.Caravans30 = new List<Caravan>(_caravans);
            save.Warbands30 = CaptureWarbands30();   // Stage 30: war parties on the road / in battle
            save.Star30 = Universe30.Star;     // Stage 30: the star and the moons of this world
            save.Moons30 = Universe30.Moons;   // Stage 30: the caravans on the road (with their people)
            save.SystemSeed86 = Universe30.SystemSeed;
            save.PlanetIndex86 = Universe30.SelectedPlanetIndex;
            save.CustomPlanet86 = Universe30.HasCustomProfile;
            if (Universe30.HasCustomProfile)
            {
                var p = Universe30.ActiveProfile;
                save.SeaLevelBias86 = p.SeaLevelBias;
                save.ContinentFreq86 = p.ContinentFrequency;
                save.LandHeight86 = p.LandHeight;
                save.TempOffset86 = p.TempOffset;
                save.MoistureBias86 = p.MoistureBias;
                save.SeasonalAmp86 = p.SeasonalAmplitude;
            }
            for (int r = 0; r < _runtimes.Count; r++)
            {
                var nodes = _runtimes[r].Nodes;
                for (int i = 0; i < nodes.Count; i++) save.Nodes.Add(nodes[i]);
            }
            return save;
        }

        /// <summary>Removes every settlement, villager, building and resource from the planet and resets all ids.</summary>
        public void ClearAll()
        {
            ClearCampaigns();
            ClearCaptives();   // prisoners: walkers far from home, stakes
            foreach (var pair in _roots)
            {
                var go = pair.Value;
                if (go == null) continue;
                go.SetActive(false);
                Destroy(go);
            }
            _roots.Clear();
            Walkways.Clear();   // Stage 24
            _deckViews.Clear();
            _settlements.Clear();
            _runtimes.Clear();
            _runtimeById.Clear();
            _villagers.Clear();
            _villagerList.Clear();
            _views.Clear();
            _natureRoots.Clear();
            _dangerObjects.Clear();
            _pendingDeaths.Clear();
            _scratch.Clear();
            _buildingViews.Clear();
            ClearDiplomacy();
            ClearFunerals();      // Stage 12
            ClearStage27();       // Stage 27: statues, gardeners
            RaceBook.Clear();     // Stage 27: a new world has only humans (Restore brings the saved races back)
            GenealogyBook.Clear();   // Stage 28
            ClearVillageWorks();  // Stage 12

            _nextSettlementId = 1;
            _nextNodeId = 1;
            _nextBuildingId = 1;
            _nextDangerId = 1;
            _hourTimer = 0f;
            _lastDay = _clock != null ? _clock.State.Day : 1;
            _rng = new System.Random(_seed);
            _names = new NameGenerator(_seed + 1);
            _factory = new VillagerFactory(_names, _seed + 2);
            _factory.NextId = 1;
        }

        /// <summary>
        /// Rebuilds the world from a snapshot. Set the clock time BEFORE calling this (villager views and
        /// day bookkeeping read it). Does not fire SettlementFounded and posts no notifications.
        /// </summary>
        public void Restore(SaveGame save)
        {
            if (save == null) throw new ArgumentNullException("save");
            // Stage 30 & 86: restore the star, solar system, moons, and optional custom planet settings BEFORE reseed
            int st = save.Star30 >= 0 ? save.Star30 : 0;
            int mn = save.Moons30 >= 0 ? save.Moons30 : 1;
            bool climate = Universe30.Set(_planet != null ? _planet.Settings : null, st, mn);
            if (save.SystemSeed86 != 0)
            {
                Universe30.GenerateSystem(st, save.SystemSeed86);
                if (save.PlanetIndex86 >= 0 && save.PlanetIndex86 < Universe30.SystemPlanets.Count)
                    Universe30.SelectedPlanetIndex = save.PlanetIndex86;
            }
            bool customChanged = false;
            if (save.CustomPlanet86)
            {
                var prof = new Universe30.PlanetProfile86
                {
                    SeaLevelBias = save.SeaLevelBias86,
                    ContinentFrequency = save.ContinentFreq86,
                    LandHeight = save.LandHeight86,
                    TempOffset = save.TempOffset86,
                    MoistureBias = save.MoistureBias86,
                    SeasonalAmplitude = save.SeasonalAmp86
                };
                Universe30.ApplyCustomProfile(_planet != null ? _planet.Settings : null, prof, true);
                customChanged = true;
            }
            else if (Universe30.HasCustomProfile)
            {
                Universe30.ResetCustomProfile(_planet != null ? _planet.Settings : null);
                customChanged = true;
            }
            if (save.Seed != 0 && _planet != null && _planet.Settings != null && (save.Seed != _planet.Settings.Seed || customChanged)) { _planet.Reseed30(save.Seed); climate = false; }
            else if (climate && _planet != null) _planet.Recolor30();
            if (save.Seed != 0) _seed = save.Seed;

            ClearAll();
            RaceBook.Restore(save.Races, save.RaceRelations);   // Stage 27: before any villager is built
            GenealogyBook.Restore(save.Genealogy);              // Stage 28: before the villagers are registered again
            // Terrain first (null in older saves = unedited planet): nature, buildings and dens are placed on it.
            // Stage 29: format 0 (older saves) replays the plain list of edits once into the per-area store
            if (_planet != null) _planet.ReplaceTerrain(save.TerrainEdits, save.TerrainTiles, save.TerrainFormat);
            _rng = new System.Random(unchecked(_seed * 31 + (int)save.TickCount));
            _lastDay = (int)(save.TotalMinutes / SimulationTime.MinutesPerDay) + 1;
            _hourTimer = 0f;

            int maxSettlement = 0, maxNode = 0, maxBuilding = 0, maxDanger = 0, maxVillager = 0;

            // Resource nodes grouped by settlement, in their saved order.
            var nodesBySettlement = new Dictionary<int, List<ResourceNode>>();
            var seenNodes = new HashSet<int>();
            if (save.Nodes != null)
            {
                foreach (var n in save.Nodes)
                {
                    if (n == null) continue;
                    if (n.Id > maxNode) maxNode = n.Id;
                    if (!seenNodes.Add(n.Id)) continue;
                    List<ResourceNode> list;
                    if (!nodesBySettlement.TryGetValue(n.SettlementId, out list))
                    {
                        list = new List<ResourceNode>();
                        nodesBySettlement[n.SettlementId] = list;
                    }
                    list.Add(n);
                }
            }

            // Settlements, their nature, buildings and dens.
            if (save.Settlements != null)
            {
                foreach (var s in save.Settlements)
                {
                    if (s == null || _runtimeById.ContainsKey(s.Id)) continue;
                    List<ResourceNode> nodes;
                    if (!nodesBySettlement.TryGetValue(s.Id, out nodes)) nodes = new List<ResourceNode>();
                    RestoreSettlement(s, nodes);
                    if (s.Id > maxSettlement) maxSettlement = s.Id;
                    foreach (var b in s.Buildings) if (b != null && b.Id > maxBuilding) maxBuilding = b.Id;
                    foreach (var z in s.Dangers) if (z != null && z.Id > maxDanger) maxDanger = z.Id;
                }
            }

            // Villagers: add all first, then fix cross references.
            var template = new VillagerData();
            if (save.Villagers != null)
            {
                foreach (var v in save.Villagers)
                {
                    if (v == null) continue;
                    maxVillager = Mathf.Max(maxVillager, MaxReferencedVillagerId(v));
                    if (!v.Alive || _villagers.ContainsKey(v.Id)) continue;
                    var rt = GetRuntime(v.SettlementId);
                    if (rt == null)
                    {
                        Debug.LogWarning("[VillageLife] Villager " + v.FullName + " belongs to a missing settlement " + v.SettlementId + ", skipped");
                        continue;
                    }
                    PrepareLoadedVillager(v, template, rt);
                    _names.Reserve(v.FullName);
                    AddVillager(v, rt);
                }
            }
            foreach (var rt in _runtimes) SanitizeSettlement(rt);
            RestoreFunerals();       // Stage 12: bodies and cemeteries
            RestoreStage27();        // Stage 27: memorial statues
            RestoreVillageWorks();   // Stage 12: pastures and roads
            ReapplyErased30();       // Stage 30: the meteor scar of erased settlements (trees of the blast stay gone)
            // Stage 42-43: immediately initialize monarchy/rulers & clean trees/bushes from farms/apiaries on load
            int loadDay43 = _clock != null ? _clock.State.Day : 1;
            foreach (var rt in _runtimes)
            {
                if (rt == null || rt.Data == null || rt.Data.Erased) continue;
                if (rt.Population > 0) DailyMonarchy42(rt, loadDay43);
                ClearBuiltGround(rt);
                GrowTerritory6B(rt);
            }

            _nextSettlementId = Mathf.Max(save.NextSettlementId, maxSettlement + 1);
            _nextNodeId = Mathf.Max(save.NextNodeId, maxNode + 1);
            _nextBuildingId = Mathf.Max(save.NextBuildingId, maxBuilding + 1);
            _nextDangerId = Mathf.Max(save.NextDangerId, maxDanger + 1);
            _factory.NextId = Mathf.Max(save.NextVillagerId, maxVillager + 1);

            Debug.Log("[VillageLife] Restored " + _settlements.Count + " settlements, " + _villagerList.Count + " villagers, " +
                      seenNodes.Count + " resource nodes");
        }

        void RestoreSettlement(SettlementData s, List<ResourceNode> nodes)
        {
            if (s.Residents == null) s.Residents = new List<int>();
            if (s.Buildings == null) s.Buildings = new List<BuildingData>();
            if (s.Dangers == null) s.Dangers = new List<DangerZone>();
            if (s.Stock == null) s.Stock = new Stockpile();
            s.Buildings.RemoveAll(b => b == null);
            s.Dangers.RemoveAll(z => z == null);
            s.Residents.Clear();                       // rebuilt from the loaded villagers (AddResident)
            foreach (var b in s.Buildings)
            {
                b.Builders = 0;                        // [NonSerialized] runtime counter, recounted later
                b.SettlementId = s.Id;
                if (b.Residents == null) b.Residents = new List<int>();
            }
            if (string.IsNullOrEmpty(s.Name)) s.Name = _names.NextPlace();
            _names.ReservePlace(s.Name);
            if (s.Center.sqrMagnitude < 1e-6f) s.Center = Vector3.forward;
            s.Center = s.Center.normalized;
            s.SurfacePoint = _planet.ApproxSurfacePoint(s.Center);

            var rt = new SettlementRuntime(s, _planet.Data); rt.Explored = OnExplored; // indexes s.Buildings
            _settlements.Add(s);
            _runtimes.Add(rt);
            _runtimeById[s.Id] = rt;

            var root = new GameObject("Settlement_" + s.Id + "_" + s.Name);
            root.transform.SetParent(transform, false);
            _roots[s.Id] = root;

            foreach (var n in nodes)
            {
                n.Workers = 0;                         // [NonSerialized] runtime counter, recounted later
                n.SettlementId = s.Id;
                rt.AddNode(n);
            }

            // Scenery is regenerated from the settlement seed. Saved nodes that sit exactly where the generator
            // places a tree / bush are handed back to it, so the generator's random stream (and therefore the
            // scenery) stays identical to the original; anything else returns null = scenery only.
            var unspawned = new List<ResourceNode>(nodes);
            var rng = new System.Random(_seed + s.Id * 7919);
            WorldDecorator.Decorate(root.transform, _planet, s.Center, s.Radius, rng,
                (type, at, amount, regen) => TakeSavedNode(unspawned, type, at));
            var nature = root.transform.Find("Nature");
            if (nature == null)
            {
                nature = new GameObject("Nature").transform;
                nature.SetParent(root.transform, false);
            }
            _natureRoots[s.Id] = nature;
            DecorateFlora27(rt, nature, false);   // Stage 27: the fly agarics (the saved plants come back as nodes)
            if (!s.Erased)   // Stage 30: an erased settlement has no campfire, decks or piers any more (they came back after loading)
            {
                BuildWalkways(s);   // Stage 24: decks and piers of a village on the water
                var camp = WorldDecorator.CreateCampfire(root.transform, _planet, s.Center);
                camp.gameObject.AddComponent<StockpileView>().Init(s);
            }

            // Nodes the generator did not place: shore water / fishing spots, god-planted trees and bushes.
            foreach (var n in unspawned)
                if (!s.Erased || (n.Type != ResourceType.Water && n.Type != ResourceType.Fish))   // Stage 30: no springs / piers of an erased village
                    SpawnNodeView(root.transform, nature, n);

            foreach (var z in s.Dangers)
                _dangerObjects[z.Id] = WorldDecorator.CreateDen(root.transform, _planet, z.Center, rng);

            foreach (var b in s.Buildings)
            {
                var go = new GameObject("Building_" + b.Id);
                go.transform.SetParent(root.transform, false);
                var view = go.AddComponent<BuildingView>();
                view.Init(b, _planet, rt.Camp);
                _buildingViews[b.Id] = view;
            }
        }

        static ResourceNode TakeSavedNode(List<ResourceNode> unspawned, ResourceType type, Vector3 dir)
        {
            Vector3 d = dir.normalized;
            for (int i = 0; i < unspawned.Count; i++)
            {
                var n = unspawned[i];
                if (n.Type != type) continue;
                if ((n.Position - d).sqrMagnitude > NodeMatchToleranceSqr) continue;
                unspawned.RemoveAt(i);
                return n;
            }
            return null;
        }

        void SpawnNodeView(Transform root, Transform nature, ResourceNode n)
        {
            var owner = GetRuntime(n.SettlementId);
            if (owner != null)
                foreach (var b in owner.Data.Buildings)
                    if (b.NodeId == n.Id) return; // farm field / well: drawn by its building
            var rng = new System.Random(n.Id * 9973 + 17);
            switch (n.Type)
            {
                case ResourceType.Wood:
                {
                    // Stage 74 (report 145904): never restore legacy trees sitting in water!
                    if (_planet.Data.IsWaterRaw(n.Position) || _planet.Data.ElevationAt(n.Position) < 0.18f) return;
                    var biome = _planet.Data.Sample(n.Position).Biome;
                    if (biome == Biome.Desert || biome == Biome.Beach || biome == Biome.Seabed) biome = Biome.Grassland;
                    WorldDecorator.SpawnTree(nature, _planet, n.Position, rng, n, biome);
                    break;
                }
                case ResourceType.Berries:
                    if (_planet.Data.IsWaterRaw(n.Position) || _planet.Data.ElevationAt(n.Position) < 0.18f) return;
                    WorldDecorator.SpawnBerryBush(nature, _planet, n.Position, rng, n);
                    break;
                case ResourceType.Stone:   // Stage 14
                    WorldDecorator.SpawnStone(nature, _planet, n.Position, rng, n);
                    break;
                case ResourceType.Water:
                    WorldDecorator.CreateWaterPoint(root, _planet, n);
                    break;
                case ResourceType.Fish:
                    WorldDecorator.CreateFishingSpot(root, _planet, n);
                    break;
            }
        }

        /// <summary>Highest villager id this villager knows about (itself, family, relationships).</summary>
        static int MaxReferencedVillagerId(VillagerData v)
        {
            int max = Mathf.Max(v.Id, Mathf.Max(v.SpouseId, Mathf.Max(v.MotherId, Mathf.Max(v.FatherId, v.PregnancyFatherId))));
            if (v.ChildrenIds != null) foreach (int c in v.ChildrenIds) if (c > max) max = c;
            if (v.Relationships != null) foreach (var r in v.Relationships) if (r != null && r.OtherId > max) max = r.OtherId;
            return max;
        }

        /// <summary>Repairs arrays/lists of a loaded villager (e.g. a need added after the save was made).</summary>
        static void PrepareLoadedVillager(VillagerData v, VillagerData template, SettlementRuntime rt)
        {
            v.Carried = false;
            v.Needs = PadArray(v.Needs, template.Needs);
            v.SkillXp = PadArray(v.SkillXp, template.SkillXp);
            if (v.ChildrenIds == null) v.ChildrenIds = new List<int>();
            if (v.Relationships == null) v.Relationships = new List<Relationship>();
            v.Relationships.RemoveAll(r => r == null);
            if (v.Task == null) v.Task = new PlayerTask();
            if (v.Appearance == null) v.Appearance = template.Appearance ?? new Appearance();
            if (v.Traits == null) v.Traits = template.Traits ?? new PersonalityTraits();
            if (string.IsNullOrEmpty(v.SpeciesId)) v.SpeciesId = rt.Data.SpeciesId;
            if (v.Position.sqrMagnitude < 1e-6f) v.Position = rt.Camp;
            v.Position = v.Position.normalized;
            if (v.PreviousPosition.sqrMagnitude < 1e-6f) v.PreviousPosition = v.Position;
            if (v.Destination.sqrMagnitude < 1e-6f) v.Destination = v.Position;
        }

        static float[] PadArray(float[] saved, float[] defaults)
        {
            if (saved == null) return (float[])defaults.Clone();
            if (saved.Length >= defaults.Length) return saved;
            var result = (float[])defaults.Clone();
            Array.Copy(saved, result, saved.Length);
            return result;
        }

        /// <summary>
        /// Keeps the saved action of each villager (work, building, talking...) when everything it points to still
        /// exists, otherwise puts it to idle. Recounts the [NonSerialized] Workers / Builders counters exactly the
        /// way VillagerBrain increments and releases them, and repairs family / home references.
        /// </summary>
        void SanitizeSettlement(SettlementRuntime rt)
        {
            var residents = rt.Residents;
            for (int i = 0; i < residents.Count; i++)
            {
                var v = residents[i];

                if (v.SpouseId >= 0)
                {
                    var spouse = rt.GetVillager(v.SpouseId);
                    if (spouse == null || spouse.SpouseId != v.Id) v.SpouseId = -1; // widowed while saving
                }

                if (v.HomeBuildingId >= 0)
                {
                    var home = rt.GetBuilding(v.HomeBuildingId);
                    if (home == null) v.HomeBuildingId = -1;
                    else if (!home.Residents.Contains(v.Id)) home.Residents.Add(v.Id);
                }

                if (v.Task.Active)
                {
                    if (v.Task.NodeId >= 0 && rt.GetNode(v.Task.NodeId) == null) v.Task.Active = false;
                    if (v.Task.BuildingId >= 0)
                    {
                        var site = rt.GetBuilding(v.Task.BuildingId);
                        if (site == null || !site.UnderConstruction) v.Task.Active = false;
                    }
                }

                bool valid = true;
                switch (v.Action)
                {
                    case ActionType.Work:
                        if (!v.Delivering && rt.GetNode(v.TargetNodeId) == null) valid = false;
                        break;
                    case ActionType.Build:
                    {
                        var site = rt.GetBuilding(v.TargetBuildingId);
                        if (site == null || !site.UnderConstruction) valid = false;
                        break;
                    }
                    case ActionType.Socialize:
                    {
                        var partner = rt.GetVillager(v.PartnerId);
                        if (partner == null || partner.PartnerId != v.Id) valid = false;
                        break;
                    }
                }
                if (!valid) LoadedToIdle(v, rt);
            }

            // Homes: drop residents that no longer live here, remove duplicates.
            foreach (var b in rt.Data.Buildings)
            {
                for (int k = b.Residents.Count - 1; k >= 0; k--)
                {
                    int id = b.Residents[k];
                    var v = rt.GetVillager(id);
                    if (v == null || v.HomeBuildingId != b.Id || b.Residents.IndexOf(id) != k) b.Residents.RemoveAt(k);
                }
            }

            // Runtime counters, mirroring VillagerBrain.Start / Release / StartDelivery.
            foreach (var n in rt.Nodes) n.Workers = 0;
            foreach (var b in rt.Data.Buildings) b.Builders = 0;
            for (int i = 0; i < residents.Count; i++)
            {
                var v = residents[i];
                if (v.Action == ActionType.Work && v.TargetNodeId >= 0 && !v.Delivering)
                {
                    var n = rt.GetNode(v.TargetNodeId);
                    if (n != null) n.Workers++;
                }
                else if (v.Action == ActionType.Build && v.TargetBuildingId >= 0)
                {
                    var b = rt.GetBuilding(v.TargetBuildingId);
                    if (b != null) b.Builders++;
                }
            }
        }

        /// <summary>Same fields as VillagerBrain.ToIdle; goods in hand go to the common stock (as Release does).</summary>
        static void LoadedToIdle(VillagerData v, SettlementRuntime rt)
        {
            if (v.CarryAmount > 0f) { rt.Stock.Add(v.CarryType, v.CarryAmount); v.CarryAmount = 0f; }
            v.Action = ActionType.Idle;
            v.Phase = ActionPhase.Performing;
            v.ActionMinutes = 0f;
            v.ActionDuration = 3f;
            v.Destination = v.Position;
            v.PreviousPosition = v.Position;
            v.TargetNodeId = -1;
            v.TargetBuildingId = -1;
            v.PartnerId = -1;
            v.BuildStep = 0;
            v.Delivering = false;
            v.HasLookAt = false;
        }
    }
}
