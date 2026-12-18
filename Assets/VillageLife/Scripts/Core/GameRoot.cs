using System.Collections;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.CameraSystem;
using VillageLife.God;
using VillageLife.Graphics;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Core
{
    /// <summary>
    /// Composition root: creates and wires the independent systems. Contains no game logic itself.
    /// Boots automatically in any scene (put an object named VillageLife_NoAutoBoot in a scene to opt out).
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public const string DisableBootName = "VillageLife_NoAutoBoot";
        public static GameRoot Instance { get; private set; }

        public SimulationClock Clock { get; private set; }
        public Planet World { get; private set; }
        public PlanetCamera CameraRig { get; private set; }
        public SettlementManager SettlementSystem { get; private set; }
        public InteractionController Interaction { get; private set; }
        public DayNightCycle DayNight { get; private set; }
        public GodPowers Powers { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (FindFirstObjectByType<GameRoot>() != null) return;
            if (GameObject.Find(DisableBootName) != null) return;
            new GameObject("VillageLife").AddComponent<GameRoot>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Application.runInBackground = true;
        }

        void Start()
        {
            if (Instance != this) return;

            gameObject.AddComponent<DiagnosticsRecorder>();   // Stage 30: the black box first, so the start is logged too

            var settings = ScriptableObject.CreateInstance<PlanetSettings>();
            var human = SpeciesDefinition.CreateHuman();
            SpeciesRegistry.Register(human);

            gameObject.AddComponent<InputUpdater>();
            Clock = gameObject.AddComponent<SimulationClock>();
            Notifications.Time = Clock.State;

            float t0 = Time.realtimeSinceStartup;
            World = PlanetBuilder.Build(settings);
            Debug.Log("[VillageLife] Planet generated in " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0") + " ms");

            var cam = SetupCamera();
            CameraRig = cam.gameObject.AddComponent<PlanetCamera>();
            CameraRig.Init(World);
            VillagerView.CameraTransform = cam.transform;

            DayNight = gameObject.AddComponent<DayNightCycle>();
            DayNight.Init(Clock, SetupSun(), CameraRig);
            gameObject.AddComponent<CelestialBodies>().Init(DayNight, CameraRig);   // Stage 11: sun star and moon

            SettlementSystem = gameObject.AddComponent<SettlementManager>();
            SettlementSystem.Init(World, Clock, CameraRig, settings.Seed);
            Powers = gameObject.AddComponent<GodPowers>();
            Powers.Init(SettlementSystem, World, Clock);
            Interaction = gameObject.AddComponent<InteractionController>();
            Interaction.Init(CameraRig, SettlementSystem, World, Clock, human, Powers);
            gameObject.AddComponent<EnvironmentFx>().Init(World, CameraRig, DayNight, SettlementSystem);
            gameObject.AddComponent<SeasonSystem>().Init(Clock, World, SettlementSystem);   // Stage 12: visible seasons
            gameObject.AddComponent<WildNature>().Init(World, CameraRig, SettlementSystem);   // Stage 30: nature over the whole planet
            new GameObject("Moons").AddComponent<MoonBodies30>().Init(World, Clock);           // Stage 30: the moons as real bodies
            gameObject.AddComponent<PerfOverlay>();   // Stage 30: F3 performance overlay, F4 CSV log

            gameObject.AddComponent<AudioManager>().Init(CameraRig, DayNight, SettlementSystem);

            gameObject.AddComponent<HudPanel>().Init(Clock, SettlementSystem, CameraRig, Interaction);
            gameObject.AddComponent<GodPanel>().Init(Interaction);
            gameObject.AddComponent<VillagerPanel>().Init(Interaction, SettlementSystem, CameraRig);
            gameObject.AddComponent<LifeCreationPanel>().Init(Interaction, SettlementSystem);
            gameObject.AddComponent<BuildingPanel>().Init(Interaction, SettlementSystem);
            gameObject.AddComponent<TechPanel>().Init(SettlementSystem, CameraRig);
            gameObject.AddComponent<JournalPanel>().Init();
            gameObject.AddComponent<MainMenuPanel>().Init(this);   // Stage 12: the main menu at startup
            gameObject.AddComponent<UniversePanel>().Init(this);   // Stage 30: the creation of the universe («Новий світ»)
            gameObject.AddComponent<SaveMenuPanel>().Init(this);
            gameObject.AddComponent<SettingsPanel>().Init();
            gameObject.AddComponent<WorldMapOverlay>().Init(SettlementSystem, CameraRig);
            gameObject.AddComponent<TimeControlPanel>().Init(Clock);
            var prayers = gameObject.AddComponent<PrayerSystem>();
            prayers.Init(SettlementSystem, Powers, Clock);
            var goals = gameObject.AddComponent<GoalSystem>();
            goals.Init(SettlementSystem, Powers);
            gameObject.AddComponent<ContextMenuPanel>().Init(Interaction, SettlementSystem, Powers);
            gameObject.AddComponent<StorePanel>().Init(Interaction, SettlementSystem);   // Stage 18: the food storehouse window
            gameObject.AddComponent<GodJournalPanel>();                                    // Stage 18: the god's interventions
            gameObject.AddComponent<KarmaPanel>().Init(Interaction, SettlementSystem);     // Stage 23: good and evil people
            gameObject.AddComponent<VillageLife.Graphics.BirdSystem>();                    // Stage 18: flocks of wild birds
            gameObject.AddComponent<ThoughtBubbles>().Init(SettlementSystem, CameraRig, Clock, Interaction);
            gameObject.AddComponent<GoalsPanel>().Init(Interaction, SettlementSystem, prayers, goals, CameraRig);
            gameObject.AddComponent<VillageLife.Animals.AnimalManager>().Init(SettlementSystem, World, Clock, CameraRig);
            gameObject.AddComponent<Trials>().Init(SettlementSystem, Powers, Clock);
            gameObject.AddComponent<PrayersPanel>().Init(Interaction, SettlementSystem, prayers, CameraRig);
            var afterlife = gameObject.AddComponent<VillageLife.Afterlife.AfterlifeManager55>();   // Stage 55: Heaven & Hell
            afterlife.Init(SettlementSystem, CameraRig, Clock);
            gameObject.AddComponent<AfterlifePanel55>().Init(afterlife);
            gameObject.AddComponent<VillageLife.Possession.PossessionController>().Init(SettlementSystem, World, CameraRig, Interaction, Clock);
            // Stage 8: diplomacy, wars, council and society
            SettlementSystem.FaithSink = Powers.AddFaith;
            gameObject.AddComponent<DiplomacyPanel>().Init(SettlementSystem, Powers, CameraRig);
            gameObject.AddComponent<MonarchyPanel>().Init(SettlementSystem, CameraRig, Clock);
            gameObject.AddComponent<VillageLife.Rocketry.SpaceProgram74>().Init(World, SettlementSystem, CameraRig, Clock);   // Stage 42: Monarchy & Kingdom panel (K)
            gameObject.AddComponent<PlateauPanel>();   // Stage 28: the window and the brush rings of «Розширити плато»

            var rng = new System.Random(settings.Seed);
            Vector3 site = SiteEvaluator.FindGoodSite(World.Data, human, rng, 300, out var report);
            CameraRig.Teleport(site, CameraRig.MaxAltitude * 0.78f);
            Notifications.Post("Планета чекає на життя. Створіть чоловіка й жінку (панель внизу, клавіші M і N).");
            Debug.Log("[VillageLife] Suggested first site score " + report.Score.ToString("0") + " (" + BiomeInfo.GetName(report.Center.Biome) + ")");
        }

        static UnityEngine.Camera SetupCamera()
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<UnityEngine.Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.transform.SetParent(null);
            cam.fieldOfView = 50f;
            return cam;
        }

        static Light SetupSun()
        {
            Light sun = null;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null)
            {
                sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.SetParent(null);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            return sun;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
