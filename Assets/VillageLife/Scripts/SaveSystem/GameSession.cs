using System;
using UnityEngine;
using VillageLife.Animals;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Settlements;

namespace VillageLife.Saving
{
    /// <summary>
    /// Game-level save / load / new game, working on GameRoot.Instance (GameRoot itself stays untouched).
    /// UI code calls these; they never throw.
    /// </summary>
    public static class GameSession
    {
        public const float NewGameFaith = 80f;

        /// <summary>Raised after a game was loaded or a new game was started.</summary>
        public static event Action SessionChanged;

        public static bool IsReady
        {
            get
            {
                var root = GameRoot.Instance;
                return root != null && root.Clock != null && root.SettlementSystem != null && root.Powers != null;
            }
        }

        /// <summary>Snapshot of the running game (null if the game is not booted).</summary>
        public static SaveGame Capture()
        {
            if (!IsReady) return null;
            var root = GameRoot.Instance;
            var save = root.SettlementSystem.Capture(root.Clock.State, root.Powers.Faith);
            if (save != null) save.FaithCap = root.Powers.FaithCapacity;   // Stage 30
            if (save != null && VillageLife.World.WildNature.Instance != null) save.WildClearings = VillageLife.World.WildNature.Instance.CaptureClearings();
            if (save != null && AnimalManager.Instance != null)
            {
                try { save.Animals = AnimalManager.Instance.Capture(); }
                catch (Exception e) { Debug.LogError("[VillageLife] Capturing animals failed: " + e); }
            }
            return save;
        }

        public static bool SaveTo(int slot) => SaveTo(slot, -1);

        /// <summary>Saves into a slot. speedIndexOverride &gt;= 0 replaces the clock speed in the file
        /// (the menu pauses the clock while open and passes the speed the player had before).</summary>
        public static bool SaveTo(int slot, int speedIndexOverride)
        {
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();   // Stage 30: profiling
                var save = Capture();
                if (save == null) return false;
                if (speedIndexOverride >= 0) save.SpeedIndex = Mathf.Clamp(speedIndexOverride, 0, SimulationTime.SpeedSteps.Length - 1);
                bool ok = SaveSystem.Save(slot, save);
                if (ok)
                {
                    VillageLife.Afterlife.AfterlifeManager55.Instance?.SaveToSlot69(slot);
                    VillageLife.Rocketry.SpaceProgram74.Instance?.SaveToSlot74(slot);
                    VillageLife.Rocketry.LunarProgram82.Instance?.SaveToSlot82(slot);
                    VillageLife.World.RoadAndCars76.Instance?.SaveToSlot76(slot);
                    VillageLife.World.Bridges80.Instance?.SaveToSlot80(slot);
                    VillageLife.Rocketry.MultiPlanetManager90.Instance?.SaveToSlot90(slot);
                    VillageLife.God.CommandmentsSystem90.Instance?.SaveToSlot90(slot);
                }
                PerfProbe.LastSaveMs = sw.Elapsed.TotalMilliseconds;
                VillageLife.UI.DiagnosticsRecorder.Event("ЗБЕРЕЖЕННЯ", "слот " + slot + (ok ? " записано" : " НЕ записано") + " за " + Mathf.RoundToInt((float)PerfProbe.LastSaveMs) + " мс, людей " + save.Villagers.Count + ", поселень " + save.Settlements.Count);
                return ok;
            }
            catch (Exception e)
            {
                Debug.LogError("[VillageLife] Save failed: " + e);
                return false;
            }
        }

        public static bool LoadFrom(int slot)
        {
            if (!IsReady) return false;
            var sw = System.Diagnostics.Stopwatch.StartNew();   // Stage 30: profiling
            var save = SaveSystem.Load(slot);
            if (save == null)
            {
                Notifications.Post("Не вдалося завантажити збереження (слот " + slot + ")");
                return false;
            }
            bool applied = Apply(save);
            if (applied)
            {
                Live30 = true;
                VillageLife.Afterlife.AfterlifeManager55.Instance?.LoadFromSlot69(slot);
                VillageLife.Rocketry.SpaceProgram74.Instance?.LoadFromSlot74(slot);
                VillageLife.Rocketry.LunarProgram82.Instance?.LoadFromSlot82(slot);
                VillageLife.World.RoadAndCars76.Instance?.LoadFromSlot76(slot);
                VillageLife.World.Bridges80.Instance?.LoadFromSlot80(slot);
                VillageLife.Rocketry.MultiPlanetManager90.Instance?.LoadFromSlot90(slot);
                VillageLife.God.CommandmentsSystem90.Instance?.LoadFromSlot90(slot);
                VillageLife.Combat.ModernWeapons76.Instance?.ResetForNewWorld76();
                VillageLife.God.GuardianAndDemon80.Instance?.ResetForNewWorld80();
                VillageLife.World.PowerGrid78.Instance?.ResetForNewWorld78();
                VillageLife.World.NaturalEvents78.Instance?.ResetForNewWorld78();
            }
            PerfProbe.LastLoadMs = sw.Elapsed.TotalMilliseconds;
            VillageLife.UI.DiagnosticsRecorder.Event("ЗАВАНТАЖЕННЯ", "слот " + slot + (applied ? " відкрито" : " НЕ відкрито") + " за " + Mathf.RoundToInt((float)PerfProbe.LastLoadMs) + " мс, людей " + save.Villagers.Count + ", день " + save.Day);
            return applied;
        }

        /// <summary>Replaces the running world with a snapshot.</summary>
        public static bool Apply(SaveGame save)
        {
            if (!IsReady || save == null) return false;
            var root = GameRoot.Instance;
            var time = root.Clock.State;
            ResetInteraction(root);

            // Time first: villager views and the manager's day bookkeeping read it during Restore.
            time.TotalMinutes = Math.Max(0.0, save.TotalMinutes);
            time.TickCount = Math.Max(0L, save.TickCount);
            ForgetPreviousWorld31();   // Stage 31: nothing of the previous world is shown in the loaded one
            try
            {
                root.SettlementSystem.Restore(save);
            }
            catch (Exception e)
            {
                Debug.LogError("[VillageLife] Restoring the world failed: " + e);
                try { root.SettlementSystem.ClearAll(); } catch (Exception e2) { Debug.LogError("[VillageLife] ClearAll failed: " + e2); }
                ClearAnimals(); VillageLife.Core.GameRoot.Instance?.SettlementSystem?.WrathClear(); VillageLife.God.Trials.Instance?.ClearAll();
                ResetTerrain(root);
                Notifications.Post("Помилка під час завантаження: збереження пошкоджене. Почато порожній світ.");
                RaiseChanged();
                return false;
            }
            RestoreAnimals(save);
            VillageLife.World.WildNature.Instance?.RestoreClearings(save.WildClearings);   // Stage 30
            root.SettlementSystem.ApplySavedClearings81(save.WildClearings);              // Stage 81: keep cleared land & GroundDetails clear after reload!
            root.SettlementSystem.RestoreCaravans30(save.Caravans30);                     // Stage 30: caravans and their people
            root.SettlementSystem.RestoreWarbands30(save.Warbands30);                     // Stage 30: war campaigns
            time.SetSpeedIndex(save.SpeedIndex);
            root.Powers.SetFaithCap(save.FaithCap);   // Stage 30: before the faith (after the world: it is recomputed from it)
            root.Powers.SetFaith(save.Faith);
            FocusCamera(root);
            VillageLife.World.SeasonSystem.Instance?.SyncImmediately68();   // Stage 68: apply saved season immediately without post-load flash!
            Notifications.Post("Гру завантажено: день " + time.Day + ", рік " + time.Year + ", " +
                               root.SettlementSystem.TotalPopulation + " мешк.");
            RaiseChanged();
            return true;
        }

        /// <summary>Stage 30: a game was started or loaded in this session (only then is it saved when the game is closed).</summary>
        public static bool Live30;

        public static void NewGame()
        {
            if (!IsReady) return;
            Live30 = true;
            var root = GameRoot.Instance;
            var time = root.Clock.State;
            ResetInteraction(root);
            var defaults = new SimulationTime();
            time.TotalMinutes = defaults.TotalMinutes;   // day 1, 08:00
            time.TickCount = 0;
            time.SetSpeedIndex(defaults.SpeedIndex);
            try { root.SettlementSystem.ClearAll(); }
            catch (Exception e) { Debug.LogError("[VillageLife] ClearAll failed: " + e); }
            ForgetPreviousWorld31();   // Stage 31: the chronicle, the toasts and the god's journal of the old world
            VillageLife.Afterlife.AfterlifeManager55.Instance?.ResetForNewWorld69();   // Stage 69: never leak souls from previous saves!
            VillageLife.Rocketry.SpaceProgram74.Instance?.ResetForNewWorld74();        // Stage 74: never leak lunar colonies from previous saves!
            VillageLife.Rocketry.LunarProgram82.Instance?.ResetForNewWorld82();        // Stage 82: clean lunar training, He-3/Ti & terraforming
            VillageLife.World.RoadAndCars76.Instance?.ResetForNewWorld76();            // Stage 76: clean roads & cars on new world
            VillageLife.World.Bridges80.Instance?.ResetForNewWorld80();                // Stage 80: clean bridges on new world
            VillageLife.Rocketry.MultiPlanetManager90.Instance?.ResetForNewWorld90();     // Stage 90: clean multi-planet state on new world
            VillageLife.God.CommandmentsSystem90.Instance?.ResetForNewWorld90();         // Stage 90: clean divine commandments on new world
            VillageLife.God.GuardianAndDemon80.Instance?.ResetForNewWorld80();         // Stage 80: clean angels & demons on new world
            VillageLife.Combat.ModernWeapons76.Instance?.ResetForNewWorld76();         // Stage 76: clean nuclear silos & radiation on new world
            VillageLife.World.PowerGrid78.Instance?.ResetForNewWorld78();              // Stage 78: clean power plants & night lights
            VillageLife.World.NaturalEvents78.Instance?.ResetForNewWorld78();          // Stage 78: reset natural disaster timer
            ClearAnimals(); VillageLife.Core.GameRoot.Instance?.SettlementSystem?.WrathClear(); VillageLife.God.Trials.Instance?.ClearAll();
            try { AnimalManager.Instance?.SpawnAroundAll(); }
            catch (Exception e) { Debug.LogError("[VillageLife] Spawning animals failed: " + e); }
            ResetTerrain(root);
            root.Powers.ResetFaithCap();   // Stage 30
            VillageLife.World.WildNature.Instance?.RestoreClearings(null);
            root.Powers.SetFaith(NewGameFaith);
            if (root.CameraRig != null)
            {
                // Stage 83: Focus New Game on a bright, sunlit, lush green land spot at comfortable Region altitude!
                Vector3 sunnyLand = FindSunnyGreenSpot83(root);
                if (sunnyLand.sqrMagnitude > 0.5f)
                    root.CameraRig.FocusOn(sunnyLand, root.CameraRig.RegionAltitude * 0.72f);
                else
                    root.CameraRig.SetLevel(ZoomLevel.Planet);
            }
            VillageLife.UI.WorldMapOverlay.ShowLinks48 = false;
            Notifications.Post(Loc.T(
                "Нова гра! Натисніть «Людина → Авто (пари)» внизу й клікніть двічі по зеленій землі, щоб створити першу пару.",
                "New World! Click «Person → Auto (pairs)» below and click twice on green land to create your first couple."));
            RaiseChanged();
        }

        static Vector3 FindSunnyGreenSpot83(GameRoot root)
        {
            if (root == null || root.World == null || root.World.Data == null) return Vector3.zero;
            var pd = root.World.Data;
            float sunLon = (12f - root.Clock.State.HourOfDay) * 15f;
            Vector3 sunDir = VillageLife.World.SphericalMath.FromLatLon(8f, sunLon);
            Vector3 best = Vector3.zero;
            float bestScore = -999f;
            var rng = new System.Random(pd.Settings != null ? pd.Settings.Seed ^ 8383 : 8383);
            for (int i = 0; i < 180; i++)
            {
                float lat = (float)(rng.NextDouble() * 80.0 - 40.0);
                float lon = sunLon + (float)(rng.NextDouble() * 90.0 - 45.0);
                Vector3 d = VillageLife.World.SphericalMath.FromLatLon(lat, lon);
                if (pd.IsWater(d)) continue;
                float sunDot = Vector3.Dot(d, sunDir);
                if (sunDot < 0.28f) continue;
                var sp = pd.Sample(d);
                float score = sunDot * 2f;
                if (sp.Biome == VillageLife.World.Biome.Grassland || sp.Biome == VillageLife.World.Biome.Forest) score += 3.0f;
                else if (sp.Biome == VillageLife.World.Biome.Beach) score += 1.2f;
                else continue;
                if (sp.Elevation > 0.4f && sp.Elevation < 6f) score += 1.0f;
                if (score > bestScore) { bestScore = score; best = d; }
            }
            return best;
        }

        /// <summary>Stage 31 (bug report «при створенні нової гри переноситься інформація за попередні ігри»): state that
        /// lived for the whole run of the program and not in the world: the notifications (toasts at the bottom, the
        /// chronicle «Літопис», the places a click flies to), the god's journal, the personal prayer cooldowns (keyed by
        /// ids that a new world reuses) and the cached routes of the walkers (keyed by villager id as well).</summary>
        static void ForgetPreviousWorld31()
        {
            try
            {
                Notifications.Clear31();
                VillageLife.Settlements.SettlementManager.ClearGodDeeds31();
                VillageLife.God.PrayerSystem.Instance?.ClearPersonal31();
                VillageLife.Villagers.AI.Pathfinder.ForgetAll();
            }
            catch (Exception e) { Debug.LogError("[VillageLife] Forgetting the previous world failed: " + e); }
        }

        static void RestoreAnimals(SaveGame save)
        {
            var am = AnimalManager.Instance;
            if (am == null) return;
            try { am.Restore(save.Animals); }
            catch (Exception e)
            {
                Debug.LogError("[VillageLife] Restoring animals failed: " + e);
                try { am.ClearAll(); am.SpawnAroundAll(); } catch (Exception e2) { Debug.LogError("[VillageLife] Animal reset failed: " + e2); }
            }
        }

        static void ClearAnimals()
        {
            var am = AnimalManager.Instance;
            if (am == null) return;
            try { am.ClearAll(); }
            catch (Exception e) { Debug.LogError("[VillageLife] Clearing animals failed: " + e); }
        }

        /// <summary>Removes every divine terrain edit and rebuilds the planet (only if it was edited).</summary>
        static void ResetTerrain(GameRoot root)
        {
            if (root.World == null) return;
            try { root.World.ReplaceTerrainEdits(null); }
            catch (Exception e) { Debug.LogError("[VillageLife] Resetting the terrain failed: " + e); }
        }

        static void ResetInteraction(GameRoot root)
        {
            if (root.Interaction == null) return;
            root.Interaction.Select(null);
            root.Interaction.CancelMode();
        }

        static void FocusCamera(GameRoot root)
        {
            var cam = root.CameraRig;
            if (cam == null) return;
            SettlementData target = null;
            var list = root.SettlementSystem.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                if (target == null) target = list[i];
                if (list[i].Population > 0) { target = list[i]; break; }
            }
            if (target == null) { cam.SetLevel(ZoomLevel.Planet); return; }
            // Stage 67: calm regional framing on load (no abrupt jarring zoom-in to settlement)
            cam.Teleport(target.Center, cam.RegionAltitude);
        }

        static void RaiseChanged()
        {
            var handler = SessionChanged;
            if (handler == null) return;
            try { handler(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
