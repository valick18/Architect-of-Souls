using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

/// <summary>Editor menu: project preparation, Windows build and automated logic self-checks.</summary>
public static class VillageLifeEditorTools
{
    const string Root = "Assets/VillageLife";
    const string ScenePath = Root + "/Scenes/VillageLife.unity";
    const string ResourcesPath = Root + "/Resources/";

    [MenuItem("Village Life/1. Prepare Project (scene + materials)")]
    public static void Prepare()
    {
        EnsureMaterial("VL_Lit", "Universal Render Pipeline/Lit", "Standard");
        EnsureMaterial("VL_Water", "VillageLife/Water", null);
        EnsureMaterial("VL_Glow", "VillageLife/Glow", null);
        EnsureMaterial("VL_Atmosphere", "VillageLife/Atmosphere", null);
        if (!File.Exists(ScenePath))
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Root + "/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        if (EditorSceneManager.GetActiveScene().path != ScenePath && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(ScenePath);
        Debug.Log("[VillageLife] Project prepared. Scene: " + ScenePath + ". Press Play.");
    }

    /// <summary>Materials in Resources keep the shaders in player builds (Shader.Find alone strips them).</summary>
    static void EnsureMaterial(string name, string shaderName, string fallback)
    {
        string path = ResourcesPath + name + ".mat";
        Directory.CreateDirectory(Root + "/Resources");
        Shader shader = Shader.Find(shaderName);
        if (shader == null && fallback != null) shader = Shader.Find(fallback);
        if (shader == null) { Debug.LogError("[VillageLife] Shader not found: " + shaderName + " (is URP installed? are the .shader files imported?)"); return; }
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            if (existing.shader != shader) { existing.shader = shader; EditorUtility.SetDirty(existing); }
            return;
        }
        AssetDatabase.CreateAsset(new Material(shader), path);
        Debug.Log("[VillageLife] Created " + path + " with shader " + shader.name + (shader.isSupported ? "" : " (NOT SUPPORTED on this GPU)"));
    }

    [MenuItem("Village Life/2. Build Windows x64")]
    public static void BuildWindows()
    {
        Prepare();
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/Windows/VillageLife.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        var s = report.summary;
        Debug.Log("[VillageLife] Build " + s.result + ": errors=" + s.totalErrors + ", warnings=" + s.totalWarnings +
                  ", size=" + (s.totalSize / (1024 * 1024)) + " MB, output=" + s.outputPath);
    }

    [MenuItem("Village Life/3. Run Self-Checks")]
    public static void RunSelfChecks()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            string line = (ok ? "PASS " : "FAIL ") + name + (string.IsNullOrEmpty(detail) ? "" : "  [" + detail + "]");
            if (ok) Debug.Log(line); else Debug.LogError(line);
        }

        // Shaders
        foreach (var sh in new[] { "VillageLife/Water", "VillageLife/Glow", "VillageLife/Atmosphere" })
        {
            var shader = Shader.Find(sh);
            Check("Shader compiles: " + sh, shader != null && shader.isSupported);
        }

        // Time
        var t = new SimulationTime();
        int ticks = t.Advance(0.25f);
        Check("Time: 0.25 s at 1x -> 1 tick", ticks == 1, ticks.ToString());
        t.SetSpeedIndex(4);
        ticks = t.Advance(0.25f);
        Check("Time: 0.25 s at 8x -> 8 ticks", ticks == 8, ticks.ToString());
        t.SetSpeedIndex(0);
        Check("Time: paused -> 0 ticks", t.Advance(0.25f) == 0);
        t.TogglePause();
        Check("Time: unpause restores 8x", t.SpeedIndex == 4, t.SpeedIndex.ToString());
        var ta0 = new SimulationTime(); var tb0 = new SimulationTime();
        int ta = 0, tb = 0;
        for (int i = 0; i < 240; i++) ta += ta0.Advance(1f / 60f);
        for (int i = 0; i < 16; i++) tb += tb0.Advance(0.25f);
        Check("Time: independent of frame rate (60 fps vs 4 fps)", Mathf.Abs(ta - tb) <= 1, ta + " vs " + tb);

        SphericalMath.ToLatLon(SphericalMath.FromLatLon(37f, -122f), out float lat, out float lon);
        Check("Sphere: lat/lon round trip", Mathf.Abs(lat - 37f) < 0.01f && Mathf.Abs(lon + 122f) < 0.01f, lat + ", " + lon);

        var settings = ScriptableObject.CreateInstance<PlanetSettings>();
        var planet = new PlanetData(settings);
        var rng = new System.Random(1);
        int water = 0;
        var biomes = new HashSet<Biome>();
        for (int i = 0; i < 4000; i++)
        {
            var s = planet.Sample(SphericalMath.RandomDirection(rng));
            if (s.IsWater) water++;
            biomes.Add(s.Biome);
        }
        float wf = water / 4000f;
        Check("Planet: ocean fraction 30-80%", wf > 0.3f && wf < 0.8f, wf.ToString("0.00"));
        Check("Planet: at least 5 biomes", biomes.Count >= 5, string.Join(",", biomes));

        var names = new NameGenerator(3);
        var seen = new HashSet<string>();
        bool unique = true;
        for (int i = 0; i < 300; i++)
        {
            names.NextPerson(i % 2 == 0 ? Gender.Male : Gender.Female, out string f, out string fam);
            if (!seen.Add(f + " " + fam)) unique = false;
        }
        Check("Names: 300 unique villagers", unique);

        var human = SpeciesDefinition.CreateHuman();
        Vector3 site = SiteEvaluator.FindGoodSite(planet, human, rng, 300, out var report);
        Check("Site: good land site found", report.Valid && report.Score >= 40f && !planet.IsWater(site), report.Score.ToString("0"));

        // ---- A whole village simulated without the scene ----
        var data = new SettlementData { Id = 1, Name = "Тест", Center = site, Stock = new Stockpile { Berries = 10f, Wood = 14f } };
        var rt = new SettlementRuntime(data, planet);
        int nodeId = 1;
        void Node(ResourceType type, Vector3 d, float amount, float regen) =>
            rt.AddNode(new ResourceNode { Id = nodeId++, SettlementId = 1, Type = type, Position = d, Amount = amount, MaxAmount = amount, RegenPerDay = regen });
        for (int i = 0; i < 60; i++)
        {
            Vector3 d = SphericalMath.RandomNearby(site, 80f / planet.Radius, rng);
            if (planet.IsWater(d) || SphericalMath.ArcDistance(d, site, planet.Radius) < 20f) continue;
            Node(i % 3 == 0 ? ResourceType.Berries : ResourceType.Wood, d, i % 3 == 0 ? 8f : 20f, i % 3 == 0 ? 5f : 1f);
        }
        var shore = SiteSurvey.FindShorePoints(planet, site, 140f, 4);
        if (shore.Count == 0) Node(ResourceType.Water, site, 0f, 0f);
        foreach (var sp in shore) Node(ResourceType.Water, sp, 0f, 0f);
        var hut = new BuildingData { Id = 1, SettlementId = 1, Type = BuildingType.Hut, Level = 0, TargetLevel = 1 };
        var scorer = new UtilityScorer(planet, new System.Random(5));
        hut.Position = scorer.AroundPoint(site, 12f, 3);
        hut.DoorPosition = SphericalMath.MoveTowards(hut.Position, site, 3.7f / planet.Radius);
        rt.AddBuilding(hut);

        var brain = new VillagerBrain(planet, 9);
        var factory = new VillagerFactory(names, 4);
        var villagers = new List<VillagerData>();
        for (int i = 0; i < 8; i++)
        {
            var v = factory.Create(1, "human", i % 2 == 0 ? Gender.Male : Gender.Female, 22f, scorer.AroundPoint(site, 3f, i));
            villagers.Add(v);
            rt.AddResident(v);
        }
        brain.Died += (v, c) => Debug.LogWarning("[SelfCheck] died: " + v.FullName + " of " + c);
        bool dry = true, near = true, moved = false;
        double now = 8 * 60;
        for (int tick = 0; tick < 6000; tick++)
        {
            now += SimulationTime.TickMinutes;
            rt.Now = now;
            rt.UtcHour = (float)(now / 60.0 % 24.0);
            foreach (var v in villagers)
            {
                brain.Tick(v, rt, human, SimulationTime.TickMinutes);
                if (planet.IsWater(v.Position)) dry = false;
                float d = SphericalMath.ArcDistance(v.Position, site, planet.Radius);
                if (d > data.Radius * 4.6f) near = false;
                if (d > 3f) moved = true;
            }
        }
        Check("AI: villagers never enter water", dry);
        Check("AI: villagers stay around their settlement", near);
        Check("AI: villagers move without player input", moved);
        float pair = 0f; int pairs = 0;
        for (int i = 0; i < villagers.Count; i++)
            for (int j = i + 1; j < villagers.Count; j++) { pair += SphericalMath.ArcDistance(villagers[i].Position, villagers[j].Position, planet.Radius); pairs++; }
        Check("AI: villagers do not pile up on one point", pair / pairs > 2.5f, (pair / pairs).ToString("0.0") + " u average distance");
        int units = 0; foreach (var v in villagers) units += v.WorkUnitsDone;
        Check("AI: villagers gather resources on their own", units > 10, units + " units");
        Check("AI: villagers build a hut on their own", hut.Level >= 1, "progress " + Mathf.RoundToInt(hut.Progress01 * 100f) + "%");
        int alive = 0; foreach (var v in villagers) if (v.Alive) alive++;
        Check("AI: the village survives two days", alive == villagers.Count, alive + "/" + villagers.Count);
        Vector3 sea = site;
        for (int i = 0; i < 5000 && !planet.IsWater(sea); i++) sea = SphericalMath.RandomDirection(rng);
        Check("AI: move order into water is rejected", planet.IsWater(sea) && !brain.OrderMove(villagers[0], rt, sea));

        // Technologies
        var techTest = new SettlementData { Id = 99, Name = "Tech" };
        var first = VillageLife.Technologies.TechTree.Cheapest(techTest);
        Check("Tech: first research is a root technology", first != null && first.Requires.Length == 0, first != null ? first.Name : "none");
        Check("Tech: locked technology is not available", !VillageLife.Technologies.TechTree.Available(techTest, VillageLife.Technologies.TechId.Farming));
        techTest.Techs.Add((int)VillageLife.Technologies.TechId.Gathering);
        Check("Tech: bonus applies after research", VillageLife.Technologies.TechTree.WorkBonus(techTest, VillageLife.Jobs.SkillType.Gathering) > 1.2f);

        // Families
        var child = factory.CreateChild(villagers[1], villagers[0], site, 3);
        Check("Family: child inherits family name and parents", child.FamilyName == villagers[0].FamilyName && child.MotherId == villagers[1].Id &&
              child.FatherId == villagers[0].Id && child.Generation == 2);
        Check("Family: siblings cannot court", !SocialUtil.CanCourt(child, factory.CreateChild(villagers[1], villagers[0], site, 3)) );

        string json = JsonUtility.ToJson(villagers[0]);
        var back = JsonUtility.FromJson<VillagerData>(json);
        Check("Save: villager JSON round trip", back.Id == villagers[0].Id && back.FullName == villagers[0].FullName &&
              Mathf.Approximately(back.Traits.Curiosity, villagers[0].Traits.Curiosity) && back.Position == villagers[0].Position);
        var sback = JsonUtility.FromJson<SettlementData>(JsonUtility.ToJson(data));
        Check("Save: settlement + buildings JSON round trip", sback.Buildings.Count == 1 && sback.Buildings[0].Level == hut.Level);

        Object.DestroyImmediate(settings);
        Object.DestroyImmediate(human);
        string summary = "[VillageLife] Self-checks finished: " + pass + " passed, " + fail + " failed";
        if (fail == 0) Debug.Log(summary); else Debug.LogError(summary);
    }
}
