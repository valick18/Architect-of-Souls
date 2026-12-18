using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.Buildings;
using VillageLife.Graphics;

namespace VillageLife.EditorTools
{
    /// <summary>
    /// Renders all 46 building types + key upgrade tiers from 4 angles (0°, 90°, 180°, 270° at 24° elevation)
    /// into individual PNG tiles + manifest.json so a clean labeled multi-sheet contact atlas can be composed.
    /// Run via Unity -batchmode -quit -executeMethod VillageLife.EditorTools.BuildingAtlasRenderer88.RenderAll
    /// </summary>
    public static class BuildingAtlasRenderer88
    {
        struct Entry
        {
            public string Id;
            public string Label;
            public Func<Transform, GameObject> Spawn;
        }

        static GameObject TryFbxOr(string resPath, Func<AssetMesh> fallback, Transform parent, float yaw = 0f)
        {
            var go = BlenderModelLoader72.TrySpawn(resPath, "Model", parent);
            if (go == null && fallback != null)
            {
                var am = fallback();
                if (am != null) go = am.Spawn("Model", parent);
            }
            if (go != null && Mathf.Abs(yaw) > 0.01f)
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        static GameObject SpawnAsset(Func<AssetMesh> fn, Transform parent)
        {
            var am = fn();
            return am != null ? am.Spawn("Model", parent) : null;
        }

        public static void RenderAll()
        {
            string outDir = @"C:\Users\Valik\.gemini\antigravity\brain\7fd03685-942a-4ac7-b4fa-3758b1f934b4\scratch\building_renders";
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            // Clean studio scene
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.44f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.25f, 0.28f);

            var keyGo = new GameObject("KeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1.0f, 0.96f, 0.88f);
            key.intensity = 1.35f;
            key.shadows = LightShadows.None;
            keyGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.65f, 0.78f, 1.0f);
            fill.intensity = 0.55f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(25f, 145f, 0f);

            // Subtle dark studio ground disc so grounding / floating is immediately visible
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ground.name = "StudioGround";
            ground.transform.position = new Vector3(0f, -0.06f, 0f);
            ground.transform.localScale = new Vector3(36f, 0.05f, 36f);
            var gMr = ground.GetComponent<MeshRenderer>();
            gMr.sharedMaterial = VillageLife.Core.MaterialFactory.Get(new Color(0.20f, 0.25f, 0.30f), 0.05f);

            var camGo = new GameObject("StudioCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.13f, 0.16f, 0.22f, 1f);
            cam.fieldOfView = 32f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;

            const int Tile = 240;
            var rt = new RenderTexture(Tile, Tile, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            var tex = new Texture2D(Tile, Tile, TextureFormat.RGB24, false);

            var entries = new List<Entry>
            {
                // Residential progression (key era tiers)
                new Entry { Id = "01_Hut_Lv1", Label = "#01 Хатина (Рів.1)", Spawn = p => SpawnAsset(() => AssetLibrary.Hut(1, 0), p) },
                new Entry { Id = "02_Hut_Lv2", Label = "#02 Дерев'яний дім (Рів.2)", Spawn = p => SpawnAsset(() => AssetLibrary.Hut(2, 0), p) },
                new Entry { Id = "03_Hut_Lv3", Label = "#03 Кам'яний дім (Рів.3)", Spawn = p => SpawnAsset(() => AssetLibrary.StoneHouse(0), p) },
                new Entry { Id = "04_Hut_Lv4", Label = "#04 Садиба (Рів.4)", Spawn = p => SpawnAsset(() => AssetLibrary.Manor41(0), p) },
                new Entry { Id = "05_Hut_Lv8", Label = "#05 Дім Ренесанс (Рів.8)", Spawn = p => SpawnAsset(() => AssetLibrary.HouseTier45(8, 0), p) },
                new Entry { Id = "06_Hut_Lv12", Label = "#06 Дім Класицизм (Рів.12)", Spawn = p => SpawnAsset(() => AssetLibrary.HouseTier45(12, 0), p) },
                new Entry { Id = "07_Hut_Lv16", Label = "#07 Дім Модерн (Рів.16)", Spawn = p => SpawnAsset(() => AssetLibrary.HouseTier45(16, 0), p) },
                new Entry { Id = "08_Hut_Lv20", Label = "#08 Хмарочос (Рів.20)", Spawn = p => SpawnAsset(() => AssetLibrary.HouseTier45(20, 0), p) },

                // Core village & food
                new Entry { Id = "09_Storehouse", Label = "#09 Склад (Storehouse)", Spawn = p => SpawnAsset(() => AssetLibrary.Storehouse(), p) },
                new Entry { Id = "10_Granary", Label = "#10 Комора (Granary)", Spawn = p => SpawnAsset(() => AssetLibrary.Granary(), p) },
                new Entry { Id = "11_Farm", Label = "#11 Поле (Farm)", Spawn = p => SpawnAsset(() => AssetLibrary.Farm(), p) },
                new Entry { Id = "12_Garden", Label = "#12 Сад (Garden)", Spawn = p => SpawnAsset(() => AssetLibrary.Garden(), p) },
                new Entry { Id = "13_Greenhouse", Label = "#13 Теплиця (Greenhouse)", Spawn = p => SpawnAsset(() => AssetLibrary.Greenhouse68(), p) },
                new Entry { Id = "14_Well", Label = "#14 Колодязь (Well)", Spawn = p => SpawnAsset(() => AssetLibrary.Well(), p) },
                new Entry { Id = "15_Pen", Label = "#15 Загін (Pen)", Spawn = p => SpawnAsset(() => AssetLibrary.Pen(), p) },
                new Entry { Id = "16_Barn", Label = "#16 Хлів (Barn)", Spawn = p => SpawnAsset(() => AssetLibrary.Barn(), p) },
                new Entry { Id = "17_Coop", Label = "#17 Курник (Coop)", Spawn = p => SpawnAsset(() => AssetLibrary.Coop41(), p) },
                new Entry { Id = "18_Windmill", Label = "#18 Вітряк (Windmill)", Spawn = p => SpawnAsset(() => AssetLibrary.Windmill(), p) },
                new Entry { Id = "19_Watermill", Label = "#19 Водяний млин (Watermill)", Spawn = p => SpawnAsset(() => AssetLibrary.Watermill(), p) },
                new Entry { Id = "20_Bakery", Label = "#20 Пекарня (Bakery)", Spawn = p => SpawnAsset(() => AssetLibrary.Bakery(), p) },
                new Entry { Id = "21_Dairy", Label = "#21 Сироварня (Dairy)", Spawn = p => SpawnAsset(() => AssetLibrary.Dairy(), p) },
                new Entry { Id = "22_Smokehouse", Label = "#22 Коптильня (Smokehouse)", Spawn = p => SpawnAsset(() => AssetLibrary.Smokehouse(), p) },
                new Entry { Id = "23_Apiary", Label = "#23 Пасіка (Apiary)", Spawn = p => SpawnAsset(() => AssetLibrary.Apiary(), p) },
                new Entry { Id = "24_Pantry", Label = "#24 Сушарня (Pantry)", Spawn = p => SpawnAsset(() => AssetLibrary.Pantry(), p) },
                new Entry { Id = "25_Winery", Label = "#25 Виноробня (Winery)", Spawn = p => SpawnAsset(() => AssetLibrary.Winery(), p) },

                // Social, culture, defense, education, health
                new Entry { Id = "26_Shrine_Wood", Label = "#26 Дерев'яна церква (Shrine Lv1)", Spawn = p => SpawnAsset(() => AssetLibrary.ShrineWooden51(), p) },
                new Entry { Id = "27_Shrine_Stone", Label = "#27 Кам'яна церква (Shrine Lv2)", Spawn = p => SpawnAsset(() => AssetLibrary.Shrine(), p) },
                new Entry { Id = "28_Tavern_Prim", Label = "#28 Корчма рання (Tavern Lv1)", Spawn = p => SpawnAsset(() => AssetLibrary.TavernPrimitive73(), p) },
                new Entry { Id = "29_Tavern_Full", Label = "#29 Корчма повна (Tavern Lv2)", Spawn = p => SpawnAsset(() => AssetLibrary.Tavern(), p) },
                new Entry { Id = "30_Watchtower_Lv1", Label = "#30 Вартова вежа (Lv1)", Spawn = p => SpawnAsset(() => AssetLibrary.Watchtower(), p) },
                new Entry { Id = "31_Watchtower_Lv2", Label = "#31 Кам'яна вежа (Lv2)", Spawn = p => TryFbxOr("Models/StoneWatchtower82", () => AssetLibrary.StoneWatchtower81(), p) },
                new Entry { Id = "32_Castle", Label = "#32 Замок (Castle)", Spawn = p => SpawnAsset(() => AssetLibrary.Castle41(), p) },
                new Entry { Id = "33_Parliament", Label = "#33 Парламент (Modern Castle)", Spawn = p => TryFbxOr("Models/Parliament74", () => AssetLibrary.Castle41(), p) },
                new Entry { Id = "34_School_Lv1", Label = "#34 Школа (School Lv1)", Spawn = p => SpawnAsset(() => AssetLibrary.School(), p) },
                new Entry { Id = "35_School_Lv2", Label = "#35 Академія / Універ (School Lv2+)", Spawn = p => TryFbxOr("Models/Academy74", () => AssetLibrary.SchoolLevel70(2), p, 180f) },
                new Entry { Id = "36_Library_Lv1", Label = "#36 Бібліотека класична (Lv1)", Spawn = p => TryFbxOr("Models/LibraryClassic", () => AssetLibrary.LibraryLevel70(1), p) },
                new Entry { Id = "37_Library_Lv2", Label = "#37 Бібліотека сучасна (Lv2)", Spawn = p => SpawnAsset(() => AssetLibrary.LibraryLevel70(2), p) },
                new Entry { Id = "38_Hospital_Lv1", Label = "#38 Хатина лікаря (Hosp Lv1)", Spawn = p => SpawnAsset(() => AssetLibrary.HospitalLevel70(1), p) },
                new Entry { Id = "39_Hospital_Lv2", Label = "#39 Лазарет (Hosp Lv2)", Spawn = p => SpawnAsset(() => AssetLibrary.HospitalLevel70(2), p) },
                new Entry { Id = "40_Hospital_Lv3", Label = "#40 Міська лікарня (Hosp Lv3)", Spawn = p => SpawnAsset(() => AssetLibrary.HospitalLevel70(3), p) },
                new Entry { Id = "41_Hospital_Lv4", Label = "#41 Сучасний медцентр (Hosp Lv4)", Spawn = p => TryFbxOr("Models/ModernHospital74", () => AssetLibrary.HospitalLevel70(4), p) },

                // Craft, industry, mines, maritime, modern & space
                new Entry { Id = "42_Smithy", Label = "#42 Кузня (Smithy)", Spawn = p => SpawnAsset(() => AssetLibrary.Smithy(), p) },
                new Entry { Id = "43_Workshop_Lv1", Label = "#43 Майстерня дерев. (Lv1)", Spawn = p => SpawnAsset(() => AssetLibrary.Workshop(), p) },
                new Entry { Id = "44_Workshop_Lv2", Label = "#44 Майстерня кам'яна (Lv2)", Spawn = p => SpawnAsset(() => AssetLibrary.WorkshopEra53(2), p) },
                new Entry { Id = "45_Workshop_Lv3", Label = "#45 Мануфактура (Lv3)", Spawn = p => SpawnAsset(() => AssetLibrary.WorkshopEra53(3), p) },
                new Entry { Id = "46_Workshop_Lv4", Label = "#46 Сучасний центр (Lv4)", Spawn = p => TryFbxOr("Models/ModernWorkshop74", () => AssetLibrary.WorkshopEra53(4), p) },
                new Entry { Id = "47_WoodYard", Label = "#47 Дровітня (WoodYard)", Spawn = p => SpawnAsset(() => AssetLibrary.WoodYard48(), p) },
                new Entry { Id = "48_MaterialYard", Label = "#48 Склад матеріалів (MatYard)", Spawn = p => SpawnAsset(() => AssetLibrary.MaterialYard48(), p) },
                new Entry { Id = "49_ClayPit", Label = "#49 Глиняний кар'єр (ClayPit)", Spawn = p => SpawnAsset(() => AssetLibrary.ClayPit46(), p) },
                new Entry { Id = "50_Brickworks", Label = "#50 Цегельня (Brickworks)", Spawn = p => SpawnAsset(() => AssetLibrary.Brickworks46(), p) },
                new Entry { Id = "51_SandQuarry", Label = "#51 Піщаний кар'єр (SandQuarry)", Spawn = p => SpawnAsset(() => AssetLibrary.SandQuarry46(), p) },
                new Entry { Id = "52_Glassworks", Label = "#52 Склозавод (Glassworks)", Spawn = p => TryFbxOr("Models/Glassworks74", () => AssetLibrary.Glassworks46(), p) },
                new Entry { Id = "53_SteelMill", Label = "#53 Сталеливарня (SteelMill)", Spawn = p => SpawnAsset(() => AssetLibrary.SteelMill46(), p) },
                new Entry { Id = "54_ConcretePlant", Label = "#54 Бетонний завод (Concrete)", Spawn = p => SpawnAsset(() => AssetLibrary.ConcretePlant46(), p) },
                new Entry { Id = "55_CopperMine", Label = "#55 Мідна шахта (CopperMine)", Spawn = p => TryFbxOr("Models/MineCopper74", () => AssetLibrary.CopperMine69(), p) },
                new Entry { Id = "56_IronMine", Label = "#56 Залізна шахта (IronMine)", Spawn = p => TryFbxOr("Models/MineIron74", () => AssetLibrary.IronMine69(), p) },
                new Entry { Id = "57_GoldSilverMine", Label = "#57 Золото-срібна шахта", Spawn = p => TryFbxOr("Models/MineGold74", () => AssetLibrary.GoldSilverMine69(), p) },
                new Entry { Id = "58_Mint", Label = "#58 Монетний двір (Mint)", Spawn = p => SpawnAsset(() => AssetLibrary.Mint69(), p) },
                new Entry { Id = "59_Shipyard", Label = "#59 Верф (Shipyard)", Spawn = p => TryFbxOr("Models/ShipyardDock74", () => AssetLibrary.Shipyard48(), p) },
                new Entry { Id = "60_OilRig", Label = "#60 Нафтова вишка (OilRig)", Spawn = p => TryFbxOr("Models/OilRig74", () => AssetLibrary.SteelMill46(), p) },
                new Entry { Id = "61_Refinery", Label = "#61 Нафтозавод (Refinery)", Spawn = p => TryFbxOr("Models/Refinery74", () => AssetLibrary.SteelMill46(), p) },
                new Entry { Id = "62_BatteryFactory", Label = "#62 Завод акумуляторів", Spawn = p => TryFbxOr("Models/BatteryFactory74", () => AssetLibrary.ConcretePlant46(), p) },
                new Entry { Id = "63_LandingPad", Label = "#63 Вертолітний майданчик", Spawn = p => TryFbxOr("Models/LandingPad74", () => AssetLibrary.MaterialYard48(), p) },
                new Entry { Id = "64_CarPad", Label = "#64 Парковка літаючих авто", Spawn = p => TryFbxOr("Models/CarPad74", () => AssetLibrary.MaterialYard48(), p) },
                new Entry { Id = "65_Spaceport", Label = "#65 Космодром (Spaceport)", Spawn = p => TryFbxOr("Models/Spaceport74", () => AssetLibrary.Castle41(), p) },
            };

            float[] yaws = { 0f, 90f, 180f, 270f };
            var manifest = new StringBuilder();
            manifest.AppendLine("[");

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var holder = new GameObject("Holder_" + e.Id);
                GameObject model = null;
                try { model = e.Spawn(holder.transform); }
                catch (Exception ex) { Debug.LogWarning("[Atlas88] Spawn failed for " + e.Id + ": " + ex.Message); }

                Bounds b = new Bounds(Vector3.up * 1.2f, Vector3.one * 3f);
                if (model != null)
                {
                    var rends = model.GetComponentsInChildren<Renderer>();
                    bool hasB = false;
                    for (int r = 0; r < rends.Length; r++)
                    {
                        if (!hasB) { b = rends[r].bounds; hasB = true; }
                        else b.Encapsulate(rends[r].bounds);
                    }
                }

                float radius = Mathf.Max(1.2f, b.extents.magnitude);
                float dist = (radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * 1.05f;
                float elevRad = 24f * Mathf.Deg2Rad;

                for (int a = 0; a < 4; a++)
                {
                    float yawRad = yaws[a] * Mathf.Deg2Rad;
                    Vector3 offset = new Vector3(
                        Mathf.Sin(yawRad) * Mathf.Cos(elevRad),
                        Mathf.Sin(elevRad),
                        Mathf.Cos(yawRad) * Mathf.Cos(elevRad)
                    ) * dist;
                    cam.transform.position = b.center + offset;
                    cam.transform.LookAt(b.center, Vector3.up);

                    RenderTexture.active = rt;
                    cam.Render();
                    tex.ReadPixels(new Rect(0, 0, Tile, Tile), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;

                    string pngPath = Path.Combine(outDir, e.Id + "_" + a + ".png");
                    File.WriteAllBytes(pngPath, tex.EncodeToPNG());
                }

                UnityEngine.Object.DestroyImmediate(holder);

                string safeLabel = e.Label.Replace("\\", "\\\\").Replace("\"", "\\\"");
                manifest.Append("  {\"id\":\"").Append(e.Id).Append("\",\"label\":\"").Append(safeLabel).Append("\"}");
                manifest.AppendLine(i + 1 < entries.Count ? "," : "");
            }

            manifest.AppendLine("]");
            File.WriteAllText(Path.Combine(outDir, "manifest.json"), manifest.ToString(), new UTF8Encoding(false));

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[Atlas88] Rendered " + entries.Count + " buildings x 4 angles to " + outDir);
        }

        public static void RenderUpgradedCloseup()
        {
            string outDir = @"C:\Users\Valik\.gemini\antigravity\brain\7fd03685-942a-4ac7-b4fa-3758b1f934b4\scratch\building_upgraded";
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.63f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.44f, 0.46f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.25f, 0.28f);

            var keyGo = new GameObject("KeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1.0f, 0.96f, 0.88f);
            key.intensity = 1.38f;
            key.shadows = LightShadows.None;
            keyGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.65f, 0.78f, 1.0f);
            fill.intensity = 0.58f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(25f, 145f, 0f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ground.name = "StudioGround";
            ground.transform.position = new Vector3(0f, -0.72f, 0f);
            ground.transform.localScale = new Vector3(40f, 0.05f, 40f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = VillageLife.Core.MaterialFactory.Get(new Color(0.20f, 0.25f, 0.30f), 0.05f);

            var camGo = new GameObject("StudioCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.13f, 0.16f, 0.22f, 1f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;

            const int Tile = 360;
            var rt = new RenderTexture(Tile, Tile, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(Tile, Tile, TextureFormat.RGB24, false);

            var entries = new List<Entry>
            {
                new Entry { Id = "01_Watermill", Label = "#01 Водяний млин (з колесом)", Spawn = p => {
                    var m = SpawnAsset(() => AssetLibrary.Watermill(), p);
                    var w = SpawnAsset(() => AssetLibrary.WaterWheel(), p);
                    if (w != null) { w.transform.localPosition = new Vector3(2.80f, 1.30f, 0f); w.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); }
                    return m;
                }},
                new Entry { Id = "02_Greenhouse", Label = "#02 Теплиця (Greenhouse)", Spawn = p => SpawnAsset(() => AssetLibrary.Greenhouse68(), p) },
                new Entry { Id = "03_ModernHouse16", Label = "#03 Дім Модерн / Арт-Деко (Рів.16)", Spawn = p => SpawnAsset(() => AssetLibrary.HouseTier45(16, 0), p) },
                new Entry { Id = "04_Apiary", Label = "#04 Пасіка / Вулики (Apiary)", Spawn = p => SpawnAsset(() => AssetLibrary.Apiary(), p) },
                new Entry { Id = "05_Pantry", Label = "#05 Сушарня (Pantry)", Spawn = p => SpawnAsset(() => AssetLibrary.Pantry(), p) },
                new Entry { Id = "06_Winery", Label = "#06 Виноробня (Winery)", Spawn = p => SpawnAsset(() => AssetLibrary.Winery(), p) },
                new Entry { Id = "07_Castle", Label = "#07 Замок (Castle)", Spawn = p => SpawnAsset(() => AssetLibrary.Castle41(), p) },
                new Entry { Id = "08_Library2", Label = "#08 Сучасна бібліотека (Lv2)", Spawn = p => SpawnAsset(() => AssetLibrary.LibraryLevel70(2), p) },
                new Entry { Id = "09_Hospital1", Label = "#09 Хатина лікаря (Lv1)", Spawn = p => SpawnAsset(() => AssetLibrary.HospitalLevel70(1), p) },
                new Entry { Id = "10_Hospital2", Label = "#10 Лазарет (Lv2)", Spawn = p => SpawnAsset(() => AssetLibrary.HospitalLevel70(2), p) },
                new Entry { Id = "11_Workshop3", Label = "#11 Мануфактура (Workshop Lv3)", Spawn = p => SpawnAsset(() => AssetLibrary.WorkshopEra53(3), p) },
                new Entry { Id = "12_Workshop4", Label = "#12 Сучасний центр (Workshop Lv4)", Spawn = p => SpawnAsset(() => AssetLibrary.WorkshopEra53(4), p) },
                new Entry { Id = "13_ClayPit", Label = "#13 Глиняний кар'єр (яма в землі)", Spawn = p => SpawnAsset(() => AssetLibrary.ClayPit46(), p) },
                new Entry { Id = "14_SandQuarry", Label = "#14 Піщаний кар'єр (яма в землі)", Spawn = p => SpawnAsset(() => AssetLibrary.SandQuarry46(), p) },
                new Entry { Id = "15_CopperMine", Label = "#15 Мідна шахта (врізана в землю)", Spawn = p => {
                    var m = TryFbxOr("Models/MineCopper74", () => AssetLibrary.CopperMine69(), p, 180f);
                    if (m != null) { m.transform.localScale = new Vector3(1.26f, 0.86f, 1.24f); m.transform.localPosition = new Vector3(0f, -0.26f, 0f); }
                    return m;
                }},
                new Entry { Id = "16_IronGoldMine", Label = "#16 Золото-срібна шахта", Spawn = p => SpawnAsset(() => AssetLibrary.GoldSilverMine69(), p) },
                new Entry { Id = "17_Spaceport", Label = "#17 Космодром і Ракета (Spaceport)", Spawn = p => SpawnAsset(() => AssetLibrary.Spaceport88(), p) },
            };

            float[] yaws = { 0f, 90f, 180f, 270f };
            var manifest = new StringBuilder();
            manifest.AppendLine("[");

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var holder = new GameObject("Holder_" + e.Id);
                try { e.Spawn(holder.transform); }
                catch (Exception ex) { Debug.LogWarning("[Atlas88] Spawn failed for " + e.Id + ": " + ex.Message); }

                Bounds b = new Bounds(Vector3.up * 1.2f, Vector3.one * 3f);
                var rends = holder.GetComponentsInChildren<Renderer>();
                bool hasB = false;
                for (int r = 0; r < rends.Length; r++)
                {
                    if (!hasB) { b = rends[r].bounds; hasB = true; }
                    else b.Encapsulate(rends[r].bounds);
                }

                float radius = Mathf.Max(1.2f, b.extents.magnitude);
                float dist = (radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * 0.98f;
                float elevRad = (e.Id.Contains("Pit") || e.Id.Contains("Quarry")) ? 36f * Mathf.Deg2Rad : 24f * Mathf.Deg2Rad;

                for (int a = 0; a < 4; a++)
                {
                    float yawRad = yaws[a] * Mathf.Deg2Rad;
                    Vector3 offset = new Vector3(
                        Mathf.Sin(yawRad) * Mathf.Cos(elevRad),
                        Mathf.Sin(elevRad),
                        Mathf.Cos(yawRad) * Mathf.Cos(elevRad)
                    ) * dist;
                    cam.transform.position = b.center + offset;
                    cam.transform.LookAt(b.center, Vector3.up);

                    RenderTexture.active = rt;
                    cam.Render();
                    tex.ReadPixels(new Rect(0, 0, Tile, Tile), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;

                    File.WriteAllBytes(Path.Combine(outDir, e.Id + "_" + a + ".png"), tex.EncodeToPNG());
                }

                UnityEngine.Object.DestroyImmediate(holder);
                string safeLabel = e.Label.Replace("\\", "\\\\").Replace("\"", "\\\"");
                manifest.Append("  {\"id\":\"").Append(e.Id).Append("\",\"label\":\"").Append(safeLabel).Append("\"}");
                manifest.AppendLine(i + 1 < entries.Count ? "," : "");
            }

            manifest.AppendLine("]");
            File.WriteAllText(Path.Combine(outDir, "manifest.json"), manifest.ToString(), new UTF8Encoding(false));

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[Atlas88] Rendered " + entries.Count + " upgraded closeup buildings to " + outDir);
        }

        public static void RenderColonyModels90()
        {
            string outDir = @"C:\Users\Valik\.gemini\antigravity\brain\7fd03685-942a-4ac7-b4fa-3758b1f934b4\scratch\colony_models_90";
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.63f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.44f, 0.46f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.25f, 0.28f);

            var keyGo = new GameObject("KeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1.0f, 0.96f, 0.88f);
            key.intensity = 1.35f;
            key.shadows = LightShadows.None;
            keyGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

            var fillGo = new GameObject("FillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.65f, 0.78f, 1.0f);
            fill.intensity = 0.55f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(25f, 145f, 0f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ground.name = "StudioGround";
            ground.transform.position = new Vector3(0f, -0.06f, 0f);
            ground.transform.localScale = new Vector3(48f, 0.05f, 48f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = VillageLife.Core.MaterialFactory.Get(new Color(0.20f, 0.24f, 0.29f), 0.05f);

            var camGo = new GameObject("StudioCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.14f, 0.20f, 1f);
            cam.fieldOfView = 32f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 300f;

            const int Tile = 320;
            var rt = new RenderTexture(Tile, Tile, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(Tile, Tile, TextureFormat.RGB24, false);

            // Ensure VL_PlanetTerrain.mat exists in Resources/ so Unity NEVER strips our new terrain shader from builds!
            const string terrainMatPath = "Assets/VillageLife/Resources/VL_PlanetTerrain.mat";
            var terrainSh = Shader.Find("VillageLife/PlanetTerrain");
            if (terrainSh != null)
            {
                var existing = AssetDatabase.LoadAssetAtPath<Material>(terrainMatPath);
                if (existing == null)
                {
                    var m = new Material(terrainSh) { name = "VL_PlanetTerrain" };
                    AssetDatabase.CreateAsset(m, terrainMatPath);
                    AssetDatabase.SaveAssets();
                    Debug.Log("[ColonyAtlas90] Created " + terrainMatPath);
                }
                else if (existing.shader != terrainSh)
                {
                    existing.shader = terrainSh;
                    EditorUtility.SetDirty(existing);
                    AssetDatabase.SaveAssets();
                }
            }

            var entries = new List<Entry>
            {
                new Entry { Id = "01_AtmosphereGenerator", Label = "#01 Генератор атмосфери (Blender FBX)", Spawn = p => TryFbxOr("Models/AtmosphereGenerator91", () => AssetLibrary.AtmosphereGenerator90(), p) },
                new Entry { Id = "02_OxygenGenerator",     Label = "#02 Генератор кисню (Blender FBX)",     Spawn = p => TryFbxOr("Models/OxygenGenerator91", () => AssetLibrary.OxygenGenerator90(), p) },
                new Entry { Id = "03_WaterGenerator",      Label = "#03 Генератор води (Blender FBX)",      Spawn = p => TryFbxOr("Models/WaterGenerator91", () => AssetLibrary.WaterGenerator90(), p) },
                new Entry { Id = "04_SolarStation",        Label = "#04 Сонячна станція (Blender FBX)",     Spawn = p => TryFbxOr("Models/SolarStation91", () => AssetLibrary.SolarStation90(), p) },
                new Entry { Id = "05_ExoticMine",          Label = "#05 Екзотична шахта (Blender FBX)",     Spawn = p => TryFbxOr("Models/ExoticMine91", () => AssetLibrary.ExoticMine90(), p) },
                new Entry { Id = "06_LanderModule",        Label = "#06 Посадковий модуль (Blender FBX)",   Spawn = p => TryFbxOr("Models/LanderModule91", () => VillageLife.Rocketry.ColonyStructures90.BuildLanderMesh90(), p) },
                new Entry { Id = "07_ColonyDome",          Label = "#07 Геодезичний біо-купол + дерева (Blender FBX)", Spawn = p => {
                    var dome = TryFbxOr("Models/ColonyDome91", () => VillageLife.Rocketry.ColonyStructures90.BuildDomeRimMesh90(), p);
                    VillageLife.Rocketry.ColonyStructures90.BuildDomeEcosystemMesh90().Spawn("DomeEco90", dome.transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
                    var glass = VillageLife.Core.PrimitiveFactory.Create("GlassShell", PrimitiveType.Sphere, dome.transform, Vector3.zero, new Vector3(28.0f, 19.6f, 28.0f), VillageLife.Rocketry.ColonyStructures90.GetGlassDomeMat90());
                    var mr = glass.GetComponent<MeshRenderer>();
                    if (mr != null) mr.shadowCastingMode = ShadowCastingMode.Off;
                    return dome;
                }},
                new Entry { Id = "08_LiftoffRocket",       Label = "#08 Космічна ракета (Blender FBX)",     Spawn = p => TryFbxOr("Models/ColonyRocket91", () => VillageLife.Rocketry.ColonyStructures90.BuildRocketMesh90(false), p) },
                new Entry { Id = "09_UnmannedProbe",       Label = "#09 Безпілотний ровер (Blender FBX)",   Spawn = p => TryFbxOr("Models/UnmannedProbe91", () => AssetLibrary.UnmannedProbe90(), p) },
                new Entry { Id = "10_SpaceSuitColonist",   Label = "#10 Колоніст у скафандрі (SpaceSuit90)", Spawn = p => {
                    var go = new GameObject("ColonistPreview90");
                    go.transform.SetParent(p, false);
                    var v = new VillageLife.Villagers.VillagerData
                    {
                        Id = 42, FirstName = "Олексій", FamilyName = "Космонавт",
                        Gender = VillageLife.Villagers.Gender.Male, AgeYears = 28f, SpeciesId = "human",
                        Appearance = VillageLife.Villagers.Appearance.Random(new System.Random(42), VillageLife.Villagers.Gender.Male)
                    };
                    var rig = CharacterBuilder.Build(go.transform, v, VillageLife.Villagers.LifeStage.Adult, VillageLife.Villagers.SpeciesRegistry.Get("human"), false, true);
                    if (rig != null && rig.Joints != null)
                    {
                        if (rig.Joints[CharacterRig.JHead] != null)
                            VillageLife.Villagers.VillagerView.SpawnClearSpaceHelmet91(rig.Joints[CharacterRig.JHead], 1f);
                        if (rig.Joints[CharacterRig.JChest] != null)
                            VillageLife.Villagers.VillagerView.BuildSpacePack90().Spawn("SpacePack90", rig.Joints[CharacterRig.JChest], new Vector3(0f, 0.02f, -0.13f), Quaternion.identity, Vector3.one * 0.85f, false);
                    }
                    return go;
                }},
            };

            float[] yaws = { 0f, 90f, 180f, 270f };
            var manifest = new StringBuilder();
            manifest.AppendLine("[");

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var holder = new GameObject("Holder_" + e.Id);
                GameObject model = null;
                try { model = e.Spawn(holder.transform); }
                catch (Exception ex) { Debug.LogWarning("[ColonyAtlas90] Spawn failed for " + e.Id + ": " + ex.Message); }

                Bounds b = new Bounds(Vector3.up * 1.0f, Vector3.one * 2f);
                if (model != null)
                {
                    var rends = model.GetComponentsInChildren<Renderer>();
                    bool hasB = false;
                    for (int r = 0; r < rends.Length; r++)
                    {
                        if (!hasB) { b = rends[r].bounds; hasB = true; }
                        else b.Encapsulate(rends[r].bounds);
                    }
                }

                float radius = Mathf.Max(0.45f, b.extents.magnitude);
                float dist = (radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * 1.02f;
                float elevRad = e.Id.Contains("Dome") ? 28f * Mathf.Deg2Rad : (e.Id.Contains("SpaceSuit") ? 14f * Mathf.Deg2Rad : 24f * Mathf.Deg2Rad);

                for (int a = 0; a < 4; a++)
                {
                    float yawRad = yaws[a] * Mathf.Deg2Rad;
                    Vector3 offset = new Vector3(
                        Mathf.Sin(yawRad) * Mathf.Cos(elevRad),
                        Mathf.Sin(elevRad),
                        Mathf.Cos(yawRad) * Mathf.Cos(elevRad)
                    ) * dist;
                    cam.transform.position = b.center + offset;
                    cam.transform.LookAt(b.center, Vector3.up);

                    RenderTexture.active = rt;
                    cam.Render();
                    tex.ReadPixels(new Rect(0, 0, Tile, Tile), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;

                    File.WriteAllBytes(Path.Combine(outDir, e.Id + "_" + a + ".png"), tex.EncodeToPNG());
                }

                UnityEngine.Object.DestroyImmediate(holder);
                string safeLabel = e.Label.Replace("\\", "\\\\").Replace("\"", "\\\"");
                manifest.Append("  {\"id\":\"").Append(e.Id).Append("\",\"label\":\"").Append(safeLabel).Append("\"}");
                manifest.AppendLine(i + 1 < entries.Count ? "," : "");
            }

            manifest.AppendLine("]");
            File.WriteAllText(Path.Combine(outDir, "manifest.json"), manifest.ToString(), new UTF8Encoding(false));

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[ColonyAtlas90] Rendered " + entries.Count + " colony models x 4 angles to " + outDir);
        }
    }
}
