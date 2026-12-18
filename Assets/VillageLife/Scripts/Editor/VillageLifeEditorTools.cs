using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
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

    const string IconPath = ResourcesPath + "ArchitectOfSouls_Icon.png";

    [MenuItem("Architect of Souls/1. Prepare Project (scene + materials)")]
    public static void Prepare()
    {
        EnsureBranding62();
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
        Debug.Log("[ArchitectOfSouls] Project prepared. Scene: " + ScenePath + ". Press Play.");
    }

    static void EnsureBranding62()
    {
        PlayerSettings.productName = "Architect of Souls";
        if (!File.Exists(IconPath)) return;
        AssetDatabase.ImportAsset(IconPath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
        if (importer != null)
        {
            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (!importer.isReadable) { importer.isReadable = true; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (changed) importer.SaveAndReimport();
        }
        var iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        if (iconTex != null)
        {
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Any);
            int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
            if (sizes != null && sizes.Length > 0)
            {
                var icons = new Texture2D[sizes.Length];
                for (int i = 0; i < sizes.Length; i++) icons[i] = iconTex;
                PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Application);
            }
            Debug.Log("[ArchitectOfSouls] Applied custom game icon: " + IconPath);
        }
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
            bool dirty = false;
            if (existing.shader != shader) { existing.shader = shader; dirty = true; }
            if (name == "VL_Lit" && !existing.enableInstancing) { existing.enableInstancing = true; dirty = true; }
            if (dirty) EditorUtility.SetDirty(existing);
            return;
        }
        var created = new Material(shader);
        if (name == "VL_Lit") created.enableInstancing = true;
        AssetDatabase.CreateAsset(created, path);
        Debug.Log("[VillageLife] Created " + path + " with shader " + shader.name + (shader.isSupported ? "" : " (NOT SUPPORTED on this GPU)"));
    }

    [MenuItem("Architect of Souls/2. Build Windows x64")]
    public static void BuildWindows()
    {
        Prepare();
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/Windows/ArchitectOfSouls.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        var s = report.summary;
        Debug.Log("[ArchitectOfSouls] Build " + s.result + ": errors=" + s.totalErrors + ", warnings=" + s.totalWarnings +
                  ", size=" + (s.totalSize / (1024 * 1024)) + " MB, output=" + s.outputPath);
    }

    [MenuItem("Architect of Souls/2b. Build WebGL (itch.io)")]
    public static void BuildWebGL()
    {
        Prepare();
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.nameFilesAsHashes = true;
        PlayerSettings.defaultWebScreenWidth = 1280;
        PlayerSettings.defaultWebScreenHeight = 720;
        PlayerSettings.runInBackground = true;

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/WebGL",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        var s = report.summary;
        Debug.Log("[ArchitectOfSouls] WebGL Build " + s.result + ": errors=" + s.totalErrors + ", warnings=" + s.totalWarnings +
                  ", size=" + (s.totalSize / (1024 * 1024)) + " MB, output=" + s.outputPath);
        if (s.result != BuildResult.Succeeded)
            throw new System.Exception("WebGL build failed: " + s.result + " (errors=" + s.totalErrors + ")");
    }

    [MenuItem("Architect of Souls/2c. Build WebGL (CrazyGames Brotli)")]
    public static void BuildWebGLCrazyGames()
    {
        Prepare();
        var prevComp = PlayerSettings.WebGL.compressionFormat;
        bool prevFallback = PlayerSettings.WebGL.decompressionFallback;
        bool prevHash = PlayerSettings.WebGL.nameFilesAsHashes;
        string prevDefines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.WebGL);
        try
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = true;
            string cgDefines = string.IsNullOrEmpty(prevDefines)
                ? "CRAZYGAMES_BUILD"
                : (prevDefines.Contains("CRAZYGAMES_BUILD") ? prevDefines : prevDefines + ";CRAZYGAMES_BUILD");
            PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.WebGL, cgDefines);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/WebGL_CrazyGames",
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log("[ArchitectOfSouls] CrazyGames WebGL Build " + s.result + ": errors=" + s.totalErrors + ", warnings=" + s.totalWarnings +
                      ", size=" + (s.totalSize / (1024 * 1024)) + " MB, output=" + s.outputPath);
            if (s.result != BuildResult.Succeeded)
                throw new System.Exception("CrazyGames WebGL build failed: " + s.result + " (errors=" + s.totalErrors + ")");
        }
        finally
        {
            PlayerSettings.WebGL.compressionFormat = prevComp;
            PlayerSettings.WebGL.decompressionFallback = prevFallback;
            PlayerSettings.WebGL.nameFilesAsHashes = prevHash;
            PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.WebGL, prevDefines);
        }
    }

    [MenuItem("Architect of Souls/3. Run Self-Checks")]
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
        var sibling = factory.CreateChild(villagers[1], villagers[0], site, 3, child.Gender == Gender.Male ? Gender.Female : Gender.Male);
        child.AgeYears = 20f; sibling.AgeYears = 19f;   // grown-up brother and sister
        Check("Family: grown-up siblings may court (stage 28: kinship is no ban, only a preference)", SocialUtil.CanCourt(child, sibling));
        Check("Family: the god may pair grown-up siblings", SocialUtil.GodMayPair(child, sibling));
        child.AgeYears = 0f; sibling.AgeYears = 0f;

        string json = JsonUtility.ToJson(villagers[0]);
        var back = JsonUtility.FromJson<VillagerData>(json);
        Check("Save: villager JSON round trip", back.Id == villagers[0].Id && back.FullName == villagers[0].FullName &&
              Mathf.Approximately(back.Traits.Curiosity, villagers[0].Traits.Curiosity) && back.Position == villagers[0].Position);
        var sback = JsonUtility.FromJson<SettlementData>(JsonUtility.ToJson(data));
        Check("Save: settlement + buildings JSON round trip", sback.Buildings.Count == 1 && sback.Buildings[0].Level == hut.Level);

        // ---- Stage 28: families without a kinship ban, the genealogy, the plateau profile
        var bro = new VillagerData { Id = 9001, FirstName = "Брат", Gender = Gender.Male, AgeYears = 20f, MotherId = 9100, FatherId = 9101 };
        var sis = new VillagerData { Id = 9002, FirstName = "Сестра", Gender = Gender.Female, AgeYears = 19f, MotherId = 9100, FatherId = 9101 };
        Check("Family: brother and sister may court (kinship is no ban)", SocialUtil.CanCourt(bro, sis));
        Check("Family: the god may always pair a brother and a sister", SocialUtil.GodMayPair(bro, sis) && SocialUtil.GodMayPair(sis, bro));
        Check("Family: still no courtship of the same sex / a child", !SocialUtil.CanCourt(bro, new VillagerData { Id = 9003, Gender = Gender.Male, AgeYears = 20f }) &&
              !SocialUtil.CanCourt(bro, new VillagerData { Id = 9004, Gender = Gender.Female, AgeYears = 12f }));
        GenealogyBook.Clear();
        var mum = new VillagerData { Id = 9100, FirstName = "Мати", Gender = Gender.Female, AgeYears = 40f };
        var dad = new VillagerData { Id = 9101, FirstName = "Батько", Gender = Gender.Male, AgeYears = 42f };
        GenealogyBook.Register(mum, 1, "Тест");
        GenealogyBook.Register(dad, 1, "Тест");
        GenealogyBook.BeginUnion(9100, 9101, 1, true);
        GenealogyBook.Register(bro, 20, "Тест");
        GenealogyBook.Register(sis, 21, "Тест");
        GenealogyBook.BeginUnion(9001, 9002, 40, true);
        var grand = new VillagerData { Id = 9005, FirstName = "Онук", Gender = Gender.Male, AgeYears = 1f, MotherId = 9002, FatherId = 9001, Generation = 3 };
        GenealogyBook.Register(grand, 45, "Тест");
        Check("Genealogy: brother and sister found from the parents", GenealogyBook.Siblings(9001).Contains(9002) && GenealogyBook.Siblings(9001).Count == 1);
        Check("Genealogy: grandparents two generations up", GenealogyBook.Ancestors(9005, 2).Contains(9100) && GenealogyBook.Ancestors(9005, 2).Contains(9101));
        Check("Genealogy: relation names", GenealogyBook.RelationName(9005, 9100) == "бабуся" && GenealogyBook.RelationName(9001, 9002).Contains("дружина"),
              GenealogyBook.RelationName(9005, 9100) + " / " + GenealogyBook.RelationName(9001, 9002));
        Check("Genealogy: children of a union", GenealogyBook.ChildrenWith(9001, 9002).Contains(9005));
        GenealogyBook.Register(bro, 50, "Тест");   // registering again must not duplicate
        Check("Genealogy: no duplicate unions or children", GenealogyBook.Unions(9001).Count == 1 && GenealogyBook.Children(9100).Count == 2);
        GenealogyBook.Died(mum, 60, "старості");
        Check("Genealogy: death ends the union of both", GenealogyBook.Get(9101).Partners[0].ToDay == 60 && !GenealogyBook.Get(9100).Alive);
        var gsave = new VillageLife.Saving.SaveGame { Genealogy = GenealogyBook.Capture() };
        var gback = JsonUtility.FromJson<VillageLife.Saving.SaveGame>(JsonUtility.ToJson(gsave));
        GenealogyBook.Restore(gback.Genealogy);
        Check("Genealogy: survives save and load", GenealogyBook.Count == 5 && GenealogyBook.Ancestors(9005, 2).Count == 2 && GenealogyBook.Get(9100).DiedDay == 60);
        GenealogyBook.Clear();
        var plat = TerrainShaper.Plateau(Vector3.up, 10f, 10f, 5f);
        float pr = 1000f;
        System.Func<float, float> wAt = d => plat.PlateauWeight(Quaternion.AngleAxis(d / pr * Mathf.Rad2Deg, Vector3.right) * Vector3.up, pr);
        bool mono = true;
        float prev = 1f, maxStep = 0f;
        for (float d = 0f; d <= 21f; d += 0.5f) { float w = wAt(d); if (w > prev + 1e-4f) mono = false; maxStep = Mathf.Max(maxStep, prev - w); prev = w; }
        Check("Plateau: flat inside, smooth slope, natural ground outside", Mathf.Approximately(wAt(0f), 1f) && wAt(9.5f) > 0.99f && wAt(20.5f) < 0.001f && mono && maxStep < 0.1f,
              "w(9.5)=" + wAt(9.5f).ToString("0.000") + " w(15)=" + wAt(15f).ToString("0.000") + " step " + maxStep.ToString("0.000"));
        var old = new TerrainEdit(TerrainEdit.KindFlatten, Vector3.up, 20f, 0f);
        Check("Plateau: old flatten edits keep their 55% flat top", old.PlateauWeight(Quaternion.AngleAxis(10.5f / pr * Mathf.Rad2Deg, Vector3.right) * Vector3.up, pr) > 0.99f);

        // Stage 29: terrain edits merged per area (TerrainTileStore)
        {
            var rng29 = new System.Random(29);
            Vector3 Near29(Vector3 c, float dist)
            {
                SphericalMath.TangentBasis(c, out var a1, out var a2);
                float ang = (float)rng29.NextDouble() * Mathf.PI * 2f, r = dist * Mathf.Sqrt((float)rng29.NextDouble());
                return SphericalMath.Rotate(c, a1 * Mathf.Cos(ang) + a2 * Mathf.Sin(ang), r / settings.Radius).normalized;
            }
            // the old way: one ordered list evaluated for every query
            float Old29(PlanetData pd, List<TerrainEdit> list, Vector3 d)
            {
                float e = pd.BaseElevationAt(d), h = e;
                if (!PlanetEdits.ApplyHeight(list, d, settings.Radius, ref h)) return e;
                float r = Mathf.Clamp(h, Mathf.Min(e, pd.MinEditedElevation), Mathf.Max(e, pd.MaxEditedElevation));
                if (r > -0.2f && r < settings.LandBase) r = r < (settings.LandBase - 0.2f) * 0.5f ? -0.2f : settings.LandBase;
                return r;
            }
            Vector3 spot = new Vector3(0.7f, 0.7f, 0.15f).normalized, corner = new Vector3(1f, 1f, 1f).normalized;
            var light = new List<TerrainEdit> { TerrainShaper.Plateau(spot, 24f, 20f, 6f), new TerrainEdit(TerrainEdit.KindHeight, Near29(spot, 30f), 16f, 5f),
                                                new TerrainEdit(TerrainEdit.KindFlatten, corner, 20f, 4f), new TerrainEdit(TerrainEdit.KindHeight, corner, 12f, 3f) };
            for (int i = 0; i < 12; i++) light.Add(TerrainShaper.Plateau(Near29(spot, 20f), 8f, 6f, 4f + i * 0.3f));
            var pdA = new PlanetData(settings);
            foreach (var e in light) pdA.Edits.Add(e.Clone());
            pdA.CommitEdits();
            float worst = 0f;
            for (int i = 0; i < 600; i++) { var d = Near29(i % 2 == 0 ? spot : corner, 50f); worst = Mathf.Max(worst, Mathf.Abs(pdA.ElevationAt(d) - Old29(pdA, light, d))); }
            Check("Terrain store: few edits give the same ground as the old list (also on a cube corner)", worst < 5e-3f, "max " + worst.ToString("0.00000"));

            // 6000 brush strokes on one hill: the store keeps a bounded number of edits per area, new strokes still work
            var pdB = new PlanetData(settings);
            var heavy = new List<TerrainEdit>();
            Vector3 p = spot;
            for (int i = 0; i < 6000; i++)
            {
                p = Near29(p, 3.5f);
                if (SphericalMath.ArcDistance(p, spot, settings.Radius) > 40f) p = spot;
                var e = TerrainShaper.Plateau(p, 10f, 8f, i < 3000 ? 5f : 7.5f);
                heavy.Add(e);
                pdB.Edits.Add(e.Clone());
                if (i % 50 == 49) pdB.CommitEdits();
            }
            pdB.CommitEdits();
            float heavyWorst = 0f, sum = 0f;
            for (int i = 0; i < 400; i++)
            {
                var d = Near29(spot, 45f);
                float dh = Mathf.Abs(pdB.ElevationAt(d) - Old29(pdB, heavy, d));
                heavyWorst = Mathf.Max(heavyWorst, dh); sum += dh;
            }
            Check("Terrain store: 6000 strokes accepted, edits per area bounded", heavy.Count == 6000 && pdB.Store.MaxOpsInATile <= TerrainTileStore.MaxOpsPerTile,
                  "per tile " + pdB.Store.MaxOpsInATile + ", tiles " + pdB.Store.TileCount);
            Check("Terrain store: merged areas match the old result (< 0.1 units)", heavyWorst < 0.1f, "max " + heavyWorst.ToString("0.0000") + " mean " + (sum / 400f).ToString("0.00000"));
            Check("Terrain store: the last plateau is flat at its height", Mathf.Abs(pdB.ElevationAt(p) - 7.5f) < 1e-3f, pdB.ElevationAt(p).ToString("0.000"));

            // an old save (one plain list, format 0) and a new save (tiles, format 2) give the same ground
            var oldSave = new VillageLife.Saving.SaveGame { TerrainEdits = new List<TerrainEdit>(heavy) };
            oldSave.TerrainEdits.Add(new TerrainEdit(TerrainEdit.KindLake, Near29(spot, 60f), 10f, 2f));
            oldSave.TerrainEdits.Add(new TerrainEdit(TerrainEdit.KindTemperature, spot, 60f, 6f));
            var oldBack = JsonUtility.FromJson<VillageLife.Saving.SaveGame>(JsonUtility.ToJson(oldSave));
            var pdC = new PlanetData(settings);
            pdC.LoadEdits(oldBack.TerrainEdits, oldBack.TerrainTiles, oldBack.TerrainFormat);
            var newSave = new VillageLife.Saving.SaveGame { TerrainFormat = TerrainTileStore.SaveFormat };
            pdC.ExportEdits(newSave.TerrainEdits, newSave.TerrainTiles);
            var newBack = JsonUtility.FromJson<VillageLife.Saving.SaveGame>(JsonUtility.ToJson(newSave));
            var pdD = new PlanetData(settings);
            pdD.LoadEdits(newBack.TerrainEdits, newBack.TerrainTiles, newBack.TerrainFormat);
            float diff = 0f;
            for (int i = 0; i < 400; i++)
            {
                var d = Near29(spot, 70f);
                diff = Mathf.Max(diff, Mathf.Abs(pdC.ElevationAt(d) - pdD.ElevationAt(d)));
                diff = Mathf.Max(diff, Mathf.Abs(pdC.TemperatureAt(d, 0f) - pdD.TemperatureAt(d, 0f)));
                if (pdC.IsWaterRaw(d) != pdD.IsWaterRaw(d)) diff = 99f;
            }
            Check("Terrain store: old save migrates, new save survives save and load", diff < 1e-4f && pdD.Store.HasLakes, "max " + diff.ToString("0.000000"));

            // a lake inside a higher lake adds nothing (exact compaction)
            var pdE = new PlanetData(settings);
            pdE.Edits.Add(new TerrainEdit(TerrainEdit.KindLake, spot, 20f, 3f));
            pdE.Edits.Add(new TerrainEdit(TerrainEdit.KindLake, spot, 5f, 2f));
            pdE.CommitEdits();
            Check("Terrain store: a lower lake inside a lake is merged", pdE.Store.Lakes.Count == 1);
        }

        // Stage 29: a baby in arms is never a target of its own
        {
            var baby = new VillagerData { Id = 9200 };
            baby.CarrierId = 9201;
            var walker = new VillagerData { Id = 9202 };
            Check("Combat: a baby in arms is not a separate target, a baby on the ground is", baby.InArms && !walker.InArms);
        }

        Object.DestroyImmediate(settings);
        Object.DestroyImmediate(human);
        string summary = "[VillageLife] Self-checks finished: " + pass + " passed, " + fail + " failed";
        if (fail == 0) Debug.Log(summary); else Debug.LogError(summary);
    }
}
