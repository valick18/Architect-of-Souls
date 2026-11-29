using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Saving;
using VillageLife.UI;
using VillageLife.Villagers;

namespace VillageLife.Afterlife
{
    [Serializable]
    public sealed class AfterlifeDecorItem69
    {
        public int Realm;   // 1 = Heaven, 2 = Hell
        public int Kind;    // 0..5 Heaven, 10..15 Hell
        public float X, Z, Yaw;
    }

    public sealed partial class AfterlifeManager55
    {
        // ------------------------------------------------------------------ Stage 69: Per-Save Afterlife Persistence (No Cross-Save Leaks!)

        int _activeSlot69 = -1;
        readonly List<AfterlifeDecorItem69> _customDecor69 = new List<AfterlifeDecorItem69>();
        readonly List<GameObject> _customDecorViews69 = new List<GameObject>();
        Transform _customDecorRoot69;

        public bool EditorOpen69;
        /// <summary>-1 = none, -2 = delete, 0..5 = Heaven decor, 10..15 = Hell decor.</summary>
        public int EditTool69 = -1;
        public float EditYaw69;

        public static readonly string[] HeavenDecorNames69 =
        {
            "Альтанка", "Арка троянд", "Золота арфа", "Квітник", "Райське дерево", "Колона світла"
        };
        public static readonly string[] HellDecorNames69 =
        {
            "Казан магми", "Казан мук", "Кістяний вівтар", "Обеліск", "Жаровня лави", "Арка з кісток"
        };

        static string SlotFilePath69(int slot) => Path.Combine(SaveSystem.SaveFolder, "afterlife_slot" + slot + ".json");

        public void ResetForNewWorld69()
        {
            _activeSlot69 = -1;
            EditorOpen69 = false;
            EditTool69 = -1;
            if (ViewingRealm != 0) EnterRealm(0);
            _souls.Clear();
            _customDecor69.Clear();
            UnitedWithSpiritCount = 0;
            AbsorbedByDarkLordCount = 0;
            _nextSoulId = 1;
            SelectedSoul = null;
            ClearSoulRigs();
            RebuildCustomDecor69();
        }

        public void SaveToSlot69(int slot)
        {
            _activeSlot69 = slot;
            try
            {
                var blob = BuildBlob69();
                Directory.CreateDirectory(SaveSystem.SaveFolder);
                string json = JsonUtility.ToJson(blob);
                File.WriteAllText(SlotFilePath69(slot), json, new UTF8Encoding(false));
                SaveSystem.FlushWebGLPersistence75("afterlife_slot" + slot, json);
            }
            catch (Exception e) { Debug.LogWarning("[Afterlife] SaveToSlot69 failed: " + e.Message); }
        }

        public void LoadFromSlot69(int slot)
        {
            ResetForNewWorld69();
            _activeSlot69 = slot;
            try
            {
                string path = SlotFilePath69(slot);
                string json = File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : SaveSystem.TryReadMirror75("afterlife_slot" + slot);
                if (!string.IsNullOrEmpty(json))
                {
                    ApplyBlob69(json);
                }
                else
                {
                    // Existing save without a dedicated afterlife file yet: seed ONLY from this save's own graves!
                    SeedFromExistingGravesIfEmpty();
                }
                RebuildSoulViews();
                RebuildCustomDecor69();
            }
            catch (Exception e) { Debug.LogWarning("[Afterlife] LoadFromSlot69 failed: " + e.Message); }
        }

        AfterlifeSaveBlob55 BuildBlob69()
        {
            var blob = new AfterlifeSaveBlob55
            {
                ManualJudgment = ManualJudgment,
                NextSoulId = _nextSoulId,
                UnitedWithSpiritCount = UnitedWithSpiritCount,
                AbsorbedByDarkLordCount = AbsorbedByDarkLordCount,
                Rebalanced68 = true
            };
            blob.Souls.AddRange(_souls);
            blob.CustomDecor69.AddRange(_customDecor69);
            return blob;
        }

        void ApplyBlob69(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            var blob = JsonUtility.FromJson<AfterlifeSaveBlob55>(json);
            if (blob == null) return;
            ManualJudgment = blob.ManualJudgment;
            _nextSoulId = Mathf.Max(1, blob.NextSoulId);
            UnitedWithSpiritCount = Mathf.Max(0, blob.UnitedWithSpiritCount);
            AbsorbedByDarkLordCount = Mathf.Max(0, blob.AbsorbedByDarkLordCount);
            _souls.Clear();
            if (blob.Souls != null)
            {
                _souls.AddRange(blob.Souls);
                for (int i = 0; i < _souls.Count; i++)
                {
                    var s = _souls[i];
                    EnsureAppearance(s);
                    if (s.PastLives == null) s.PastLives = new List<PastLifeRecord60>();
                    if (s.SinLog67 == null) s.SinLog67 = new List<string>();
                    if (s.GoodLog67 == null) s.GoodLog67 = new List<string>();
                }
            }
            _customDecor69.Clear();
            if (blob.CustomDecor69 != null) _customDecor69.AddRange(blob.CustomDecor69);
        }

        // ------------------------------------------------------------------ Stage 69 + 70: Heaven & Hell Interactive Editor + Terrain Sculpting

        float _sculptCooldown70;

        void TickEditor69()
        {
            if (ViewingRealm == 0 || !EditorOpen69 || EditTool69 == -1) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.rKey.wasPressedThisFrame)
                EditYaw69 = (EditYaw69 + 45f) % 360f;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            {
                EditTool69 = -1;
                return;
            }
            if (mouse == null) return;
            bool isTerrainTool = EditTool69 <= -3 && EditTool69 >= -5;
            bool fire = isTerrainTool ? mouse.leftButton.isPressed : mouse.leftButton.wasPressedThisFrame;
            if (!fire) return;
            if (isTerrainTool)
            {
                _sculptCooldown70 -= Time.unscaledDeltaTime;
                if (_sculptCooldown70 > 0f) return;
                _sculptCooldown70 = 0.08f;
            }
            Vector2 pos = mouse.position.ReadValue();
            if (UiBlocker.IsPointerOverUi) return;

            var cam = _camera != null && _camera.Cam != null ? _camera.Cam : Camera.main;
            if (cam == null) return;
            Ray ray = cam.ScreenPointToRay(pos);
            Vector3 origin = ViewingRealm == 1 ? HeavenOrigin : HellOrigin;
            Vector3 hit;
            if (Physics.Raycast(ray, out RaycastHit rh, 1200f))
            {
                hit = rh.point;
            }
            else
            {
                Plane plane = new Plane(Vector3.up, new Vector3(0f, origin.y + 0.5f, 0f));
                if (!plane.Raycast(ray, out float enter) || enter <= 0f || enter > 1200f) return;
                hit = ray.GetPoint(enter);
            }
            float lx = hit.x - origin.x;
            float lz = hit.z - origin.z;
            // Stage 70: Island is centered at (0, IslandCZ = 175f) with radius ~220f — check against IslandCZ, NOT (0,0)!
            float dxC = lx;
            float dzC = lz - IslandCZ;
            if (dxC * dxC + dzC * dzC > 245f * 245f) return;

            if (isTerrainTool)
            {
                SculptRealmTerrain70(ViewingRealm, lx, lz, EditTool69);
            }
            else if (EditTool69 == -2)
            {
                RemoveNearestDecor69(ViewingRealm, lx, lz);
            }
            else
            {
                PlaceDecor69(ViewingRealm, EditTool69, lx, lz, EditYaw69);
            }
        }

        /// <summary>Stage 70: Live terrain sculpting on the Heaven or Hell island mesh (-3 Raise, -4 Lower, -5 Flatten).</summary>
        void SculptRealmTerrain70(int realm, float lx, float lz, int tool)
        {
            Transform realmRoot = realm == 1 ? _heavenRoot : _hellRoot;
            if (realmRoot == null) return;
            Transform terrTr = realmRoot.Find(realm == 1 ? "HeavenTerrain" : "HellTerrain");
            if (terrTr == null) return;
            var mf = terrTr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            Mesh mesh = mf.mesh; // ensures writable instance mesh
            var verts = mesh.vertices;
            const float radius = 20f;
            float r2 = radius * radius;
            float targetY = 0f;
            if (tool == -5)
            {
                float sum = 0f; int cnt = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    if (verts[i].y < -5.5f) continue;
                    float dx = verts[i].x - lx, dz = verts[i].z - lz;
                    if (dx * dx + dz * dz <= r2) { sum += verts[i].y; cnt++; }
                }
                if (cnt == 0) return;
                targetY = sum / cnt;
            }
            bool changed = false;
            for (int i = 0; i < verts.Length; i++)
            {
                // Keep underside keel/cliffs below -5.5f untouched
                if (verts[i].y < -5.5f) continue;
                float dx = verts[i].x - lx, dz = verts[i].z - lz;
                float d2 = dx * dx + dz * dz;
                if (d2 > r2) continue;
                float falloff = 1f - Mathf.Sqrt(d2) / radius;
                falloff = falloff * falloff * (3f - 2f * falloff);
                Vector3 v = verts[i];
                if (tool == -3) v.y = Mathf.Clamp(v.y + 1.35f * falloff, -4.5f, 38f);
                else if (tool == -4) v.y = Mathf.Clamp(v.y - 1.35f * falloff, -4.5f, 38f);
                else if (tool == -5) v.y = Mathf.Lerp(v.y, targetY, 0.35f * falloff);
                verts[i] = v;
                changed = true;
            }
            if (!changed) return;
            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var mc = terrTr.GetComponent<MeshCollider>();
            if (mc != null) { mc.sharedMesh = null; mc.sharedMesh = mesh; }

            // Stage 70 (report 122847): move batched plants/trees/rocks WITH the sculpted terrain so nothing floats in mid-air!
            string[] batchedNames = realm == 1
                ? new[] { "HeavenForest59", "HeavenMeadowFlora59" }
                : new[] { "HellBatchedLandscape59" };
            for (int bi = 0; bi < batchedNames.Length; bi++)
            {
                var bt = realmRoot.Find(batchedNames[bi]);
                if (bt == null || !bt.gameObject.activeSelf) continue;
                var bmf = bt.GetComponent<MeshFilter>();
                if (bmf == null || bmf.sharedMesh == null) continue;
                Mesh bm = bmf.mesh;
                var bverts = bm.vertices;
                bool bchg = false;
                for (int i = 0; i < bverts.Length; i++)
                {
                    float dx = bverts[i].x - lx, dz = bverts[i].z - lz;
                    float d2 = dx * dx + dz * dz;
                    if (d2 > r2) continue;
                    float falloff = 1f - Mathf.Sqrt(d2) / radius;
                    falloff = falloff * falloff * (3f - 2f * falloff);
                    Vector3 bv = bverts[i];
                    if (tool == -3) bv.y += 1.35f * falloff;
                    else if (tool == -4) bv.y -= 1.35f * falloff;
                    else if (tool == -5)
                    {
                        float surf = SampleSculptedSurfaceY70(realm, bv.x, bv.z);
                        bv.y = Mathf.Lerp(bv.y, surf, 0.35f * falloff);
                    }
                    bverts[i] = bv;
                    bchg = true;
                }
                if (bchg) { bm.vertices = bverts; bm.RecalculateBounds(); }
            }

            // Also snap individual island props & custom decor within brush radius to the updated ground height!
            Vector3 origin = realm == 1 ? HeavenOrigin : HellOrigin;
            for (int i = 0; i < realmRoot.childCount; i++)
            {
                var ch = realmRoot.GetChild(i);
                if (ch == null || !ch.gameObject.activeSelf || IsStructuralRealmChild70(ch.name)) continue;
                Vector3 lp = ch.localPosition;
                float dx = lp.x - lx, dz = lp.z - lz;
                if (dx * dx + dz * dz > r2) continue;
                lp.y = SampleSculptedSurfaceY70(realm, lp.x, lp.z);
                ch.localPosition = lp;
            }
            for (int i = 0; i < _customDecorViews69.Count; i++)
            {
                var go = _customDecorViews69[i];
                if (go == null) continue;
                Vector3 wp = go.transform.position;
                float dx = (wp.x - origin.x) - lx, dz = (wp.z - origin.z) - lz;
                if (dx * dx + dz * dz > r2) continue;
                float ny = SampleSculptedSurfaceY70(realm, wp.x - origin.x, wp.z - origin.z);
                go.transform.position = new Vector3(wp.x, origin.y + ny + 0.05f, wp.z);
            }

            VillageLife.Audio.AudioManager.Play2D(VillageLife.Audio.AudioManager.Sfx.Dig, 0.28f);
        }

        float SampleSculptedSurfaceY70(int realm, float lx, float lz)
        {
            Vector3 origin = realm == 1 ? HeavenOrigin : HellOrigin;
            Vector3 probe = new Vector3(origin.x + lx, origin.y + 80f, origin.z + lz);
            if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 160f))
                return hit.point.y - origin.y;
            return SampleTerrainSurfaceY(realm == 1, lx, lz);
        }

        static bool IsStructuralRealmChild70(string n)
        {
            if (string.IsNullOrEmpty(n)) return true;
            return n == "HeavenTerrain" || n == "HellTerrain" ||
                   n == "HeavenBridge" || n == "HellBridge" ||
                   n == "GoldenGate" || n == "HellGate" ||
                   n == "MagmaCalderaSea" || n == "HeavenWaterfall63" ||
                   n == "HeavenForest59" || n == "HeavenMeadowFlora59" || n == "HellBatchedLandscape59" ||
                   n.StartsWith("RimCloud") || n.StartsWith("DriftCloud") ||
                   n.StartsWith("BridgeLantern") || n.StartsWith("HellMainVolcano") ||
                   n.StartsWith("HellWestVolcano") || n.StartsWith("HellEastVolcano") ||
                   n.StartsWith("Sun") || n.StartsWith("Light") || n.Contains("Camera");
        }

        /// <summary>Stage 70 (report 122847): Clears ALL scenery, trees, rocks, default & custom structures on the island in 1 click.</summary>
        public void ClearEntireIsland70(int realm)
        {
            _customDecor69.RemoveAll(it => it.Realm == realm);
            RebuildCustomDecor69();
            Transform realmRoot = realm == 1 ? _heavenRoot : _hellRoot;
            if (realmRoot != null)
            {
                for (int i = 0; i < realmRoot.childCount; i++)
                {
                    var ch = realmRoot.GetChild(i);
                    if (ch == null) continue;
                    string n = ch.name;
                    bool keep = n == "HeavenTerrain" || n == "HellTerrain" ||
                                n == "HeavenBridge" || n == "HellBridge" ||
                                n == "GoldenGate" || n == "HellGate" ||
                                n == "MagmaCalderaSea" || n.StartsWith("RimCloud") || n.StartsWith("DriftCloud") ||
                                n.StartsWith("BridgeLantern") || n.StartsWith("Sun") || n.StartsWith("Light") || n.Contains("Camera");
                    if (!keep) ch.gameObject.SetActive(false);
                }
            }
            if (_activeSlot69 >= 0) SaveToSlot69(_activeSlot69);
            VillageLife.Audio.AudioManager.Play2D(VillageLife.Audio.AudioManager.Sfx.Dig, 0.55f);
        }

        /// <summary>Stage 70 (report 122957): Resets the Heaven or Hell island back to its pristine default terrain and scenery.</summary>
        public void ResetIslandToDefault70(int realm)
        {
            _customDecor69.RemoveAll(it => it.Realm == realm);
            RebuildCustomDecor69();
            Transform realmRoot = realm == 1 ? _heavenRoot : _hellRoot;
            if (realmRoot != null)
            {
                for (int i = realmRoot.childCount - 1; i >= 0; i--)
                    Destroy(realmRoot.GetChild(i).gameObject);
                if (realm == 1) BuildHeavenWorld(realmRoot);
                else BuildHellWorld(realmRoot);
            }
            if (_activeSlot69 >= 0) SaveToSlot69(_activeSlot69);
            VillageLife.Audio.AudioManager.Play2D(VillageLife.Audio.AudioManager.Sfx.Stone, 0.55f);
        }

        public void PlaceDecor69(int realm, int kind, float lx, float lz, float yaw)
        {
            var item = new AfterlifeDecorItem69 { Realm = realm, Kind = kind, X = lx, Z = lz, Yaw = yaw };
            _customDecor69.Add(item);
            SpawnDecorView69(item);
            if (_activeSlot69 >= 0) SaveToSlot69(_activeSlot69);
            VillageLife.Audio.AudioManager.Play2D(VillageLife.Audio.AudioManager.Sfx.Stone, 0.55f);
        }

        public void RemoveNearestDecor69(int realm, float lx, float lz)
        {
            bool removedAny = false;
            int best = -1;
            float bestD2 = 10f * 10f;
            for (int i = 0; i < _customDecor69.Count; i++)
            {
                var it = _customDecor69[i];
                if (it.Realm != realm) continue;
                float dx = it.X - lx, dz = it.Z - lz;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestD2) { bestD2 = d2; best = i; }
            }
            if (best >= 0)
            {
                _customDecor69.RemoveAt(best);
                RebuildCustomDecor69();
                removedAny = true;
            }
            // Stage 70 (report 122847): also allow deleting initial/default island elements (structures, props, batched trees/rocks)!
            Transform realmRoot = realm == 1 ? _heavenRoot : _hellRoot;
            if (realmRoot != null)
            {
                if (!removedAny)
                {
                    Transform bestDef = null;
                    float defD2 = 12f * 12f;
                    for (int i = 0; i < realmRoot.childCount; i++)
                    {
                        var ch = realmRoot.GetChild(i);
                        if (ch == null || !ch.gameObject.activeSelf || IsStructuralRealmChild70(ch.name)) continue;
                        float dx = ch.localPosition.x - lx, dz = ch.localPosition.z - lz;
                        float d2 = dx * dx + dz * dz;
                        if (d2 < defD2) { defD2 = d2; bestDef = ch; }
                    }
                    if (bestDef != null) { bestDef.gameObject.SetActive(false); removedAny = true; }
                }
                // Erase batched trees/plants/rocks within an 8.5u brush radius
                string[] batchedNames = realm == 1
                    ? new[] { "HeavenForest59", "HeavenMeadowFlora59" }
                    : new[] { "HellBatchedLandscape59" };
                float delR2 = 8.5f * 8.5f;
                for (int bi = 0; bi < batchedNames.Length; bi++)
                {
                    var bt = realmRoot.Find(batchedNames[bi]);
                    if (bt == null || !bt.gameObject.activeSelf) continue;
                    var bmf = bt.GetComponent<MeshFilter>();
                    if (bmf == null || bmf.sharedMesh == null) continue;
                    Mesh bm = bmf.mesh;
                    var bverts = bm.vertices;
                    bool bchg = false;
                    for (int i = 0; i < bverts.Length; i++)
                    {
                        float dx = bverts[i].x - lx, dz = bverts[i].z - lz;
                        if (dx * dx + dz * dz <= delR2 && bverts[i].y > -90f)
                        {
                            bverts[i] = new Vector3(lx, -120f, lz); // hide below island cleanly
                            bchg = true;
                        }
                    }
                    if (bchg) { bm.vertices = bverts; bm.RecalculateBounds(); removedAny = true; }
                }
            }
            if (!removedAny) return;
            if (_activeSlot69 >= 0) SaveToSlot69(_activeSlot69);
            VillageLife.Audio.AudioManager.Play2D(VillageLife.Audio.AudioManager.Sfx.Dig, 0.55f);
        }

        public void ClearRealmDecor69(int realm)
        {
            _customDecor69.RemoveAll(it => it.Realm == realm);
            RebuildCustomDecor69();
            if (_activeSlot69 >= 0) SaveToSlot69(_activeSlot69);
        }

        void RebuildCustomDecor69()
        {
            for (int i = 0; i < _customDecorViews69.Count; i++)
                if (_customDecorViews69[i] != null) Destroy(_customDecorViews69[i]);
            _customDecorViews69.Clear();
            if (_customDecorRoot69 == null)
            {
                _customDecorRoot69 = new GameObject("AfterlifeCustomDecor69").transform;
                _customDecorRoot69.SetParent(transform, false);
            }
            for (int i = 0; i < _customDecor69.Count; i++)
                SpawnDecorView69(_customDecor69[i]);
        }

        void SpawnDecorView69(AfterlifeDecorItem69 it)
        {
            if (_customDecorRoot69 == null)
            {
                _customDecorRoot69 = new GameObject("AfterlifeCustomDecor69").transform;
                _customDecorRoot69.SetParent(transform, false);
            }
            Vector3 origin = it.Realm == 1 ? HeavenOrigin : HellOrigin;
            float surfY = SampleTerrainSurfaceY(it.Realm == 1, it.X, it.Z);
            // Also raycast straight down onto sculpted terrain if active
            Vector3 probe = new Vector3(origin.x + it.X, origin.y + 60f, origin.z + it.Z);
            if (Physics.Raycast(probe, Vector3.down, out RaycastHit downHit, 120f))
                surfY = downHit.point.y - origin.y;
            Vector3 pos = new Vector3(origin.x + it.X, origin.y + surfY + 0.05f, origin.z + it.Z);
            Quaternion rot = Quaternion.Euler(0f, it.Yaw, 0f);
            AssetMesh mesh = MeshForDecor69(it.Kind);
            if (mesh == null) return;
            var go = mesh.Spawn("CustomDecor69_" + it.Kind, _customDecorRoot69, pos, rot, Vector3.one * 1.35f, false);
            _customDecorViews69.Add(go);
        }

        static AssetMesh _heavenTree69, _heavenPillar69, _hellObelisk69, _hellBrazier69;

        static AssetMesh MeshForDecor69(int kind)
        {
            switch (kind)
            {
                case 0: return BuildMarbleGazebo61();
                case 1: return BuildFloralPergola60();
                case 2: return BuildGoldenHarpMonument60();
                case 3: return BuildHeavenRoseGarden61();
                case 4: return HeavenTree69();
                case 5: return HeavenPillar69();
                case 10: return BuildMagmaCauldron61();
                case 11: return BuildTormentCauldron60();
                case 12: return BuildBoneAltar61();
                case 13: return HellObelisk69();
                case 14: return HellBrazier69();
                case 15: return BuildBoneRibArch60();
                default: return HeavenPillar69();
            }
        }

        static AssetMesh HeavenTree69()
        {
            if (_heavenTree69 != null && _heavenTree69.Mesh != null) return _heavenTree69;
            var b = new MeshBuilder { TwoSided = true };
            int trunk = b.Col(new Color(0.86f, 0.78f, 0.64f));
            int blossom = b.Col(new Color(1f, 0.74f, 0.84f));
            int gold = b.Col(new Color(1f, 0.90f, 0.45f), 0.3f, 1.4f);
            b.Cylinder(Vector3.zero, 0.42f, 0.24f, 3.6f, 8, trunk);
            b.Blob(new Vector3(0f, 4.3f, 0f), new Vector3(2.2f, 1.6f, 2.2f), 1, 0.22f, 691, blossom);
            b.Blob(new Vector3(1.1f, 3.8f, 0.6f), new Vector3(1.2f, 0.95f, 1.2f), 1, 0.20f, 692, gold);
            _heavenTree69 = b.Build("HeavenTree69");
            return _heavenTree69;
        }

        static AssetMesh HeavenPillar69()
        {
            if (_heavenPillar69 != null && _heavenPillar69.Mesh != null) return _heavenPillar69;
            var b = new MeshBuilder { TwoSided = true };
            int marble = b.Col(new Color(0.96f, 0.95f, 0.92f));
            int gold = b.Col(new Color(0.98f, 0.82f, 0.28f), 0.75f);
            int glow = b.Col(new Color(1f, 0.96f, 0.75f), 0.2f, 3.2f);
            b.Box(new Vector3(0f, 0.25f, 0f), new Vector3(1.6f, 0.5f, 1.6f), marble);
            b.Cylinder(new Vector3(0f, 0.5f, 0f), 0.48f, 0.42f, 5.2f, 10, marble);
            b.Box(new Vector3(0f, 5.8f, 0f), new Vector3(1.4f, 0.32f, 1.4f), gold);
            b.Octa(new Vector3(0f, 6.9f, 0f), 0.65f, glow);
            _heavenPillar69 = b.Build("HeavenPillar69");
            return _heavenPillar69;
        }

        static AssetMesh HellObelisk69()
        {
            if (_hellObelisk69 != null && _hellObelisk69.Mesh != null) return _hellObelisk69;
            var b = new MeshBuilder { TwoSided = true };
            int obs = b.Col(new Color(0.14f, 0.12f, 0.15f), 0.45f);
            int lava = b.Col(new Color(1f, 0.32f, 0.06f), 0.1f, 3.5f);
            b.Box(new Vector3(0f, 0.35f, 0f), new Vector3(2.0f, 0.7f, 2.0f), obs);
            b.Cylinder(new Vector3(0f, 0.7f, 0f), 0.85f, 0.28f, 6.2f, 4, obs);
            b.Octa(new Vector3(0f, 7.6f, 0f), 0.65f, lava);
            b.Box(new Vector3(0f, 3.4f, 0f), new Vector3(1.15f, 0.18f, 1.15f), lava);
            _hellObelisk69 = b.Build("HellObelisk69");
            return _hellObelisk69;
        }

        static AssetMesh HellBrazier69()
        {
            if (_hellBrazier69 != null && _hellBrazier69.Mesh != null) return _hellBrazier69;
            var b = new MeshBuilder { TwoSided = true };
            int iron = b.Col(new Color(0.20f, 0.18f, 0.20f), 0.6f);
            int fire = b.Col(new Color(1f, 0.45f, 0.08f), 0f, 4.2f);
            b.Cylinder(Vector3.zero, 0.9f, 0.55f, 2.2f, 8, iron);
            b.Cylinder(new Vector3(0f, 2.2f, 0f), 0.55f, 1.25f, 0.85f, 8, iron);
            b.Blob(new Vector3(0f, 3.4f, 0f), new Vector3(0.95f, 1.15f, 0.95f), 0, 0.28f, 699, fire);
            _hellBrazier69 = b.Build("HellBrazier69");
            return _hellBrazier69;
        }
    }
}
