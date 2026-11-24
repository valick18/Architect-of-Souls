using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Villagers;

namespace VillageLife.Afterlife
{
    /// <summary>
    /// Stage 61: Dark Lord of Hell + Richer Hell Torment Props + Richer Heaven Garden Architecture.
    /// - HELL: The Dark Lord («Темний Владика») on a colossal spiked Obsidian Throne atop the Northern Citadel,
    ///   10 additional boiling torment cauldrons (14 total — sulfur &amp; magma), 8 torture wheels &amp; chained pillars,
    ///   6 burning sacrificial bone altars, 4 erupting magma geysers, and heavy iron chains.
    /// - HEAVEN: 4 ornate marble garden gazebos, arched marble footbridge over the eastern stream, 6 sunlit
    ///   rose-garden beds with trimmed cypress hedges, 4 celestial golden bell-towers, and 6 cascading fountains.
    /// </summary>
    public sealed partial class AfterlifeManager55
    {
        Transform _darkLordRoot, _darkLordWingL, _darkLordWingR, _darkLordSword;
        CharacterRig _darkLordRig;
        readonly List<Transform> _tortureWheels61 = new List<Transform>();
        readonly List<Transform> _bellClappers61 = new List<Transform>();

        // ================================================================== HELL STAGE 61: DARK LORD + EXTRA TORMENT

        void BuildHellDecor61(Transform root)
        {
            // 1. THE DARK LORD («Темний Владика») atop the Grand Obsidian Citadel at (0, TempleZ)!
            // Throne mesh is built facing South (-Z, backrest at +Z), so use Quaternion.identity (Stage 63 fix!)
            float citadelY = SampleTerrainSurfaceY(false, 0f, TempleZ);
            Vector3 thronePos = new Vector3(0f, citadelY + 1.45f, TempleZ + 2.5f);
            BuildDarkLordThrone61().Spawn("DarkLordThrone61", root, thronePos, Quaternion.identity, Vector3.one);
            BuildDarkLordCharacter61(root, thronePos + new Vector3(0f, 0.85f, -0.35f));
            // Two dramatic flaming braziers flanking the Dark Lord's throne dais
            SpawnBrazier(root, thronePos + new Vector3(-5.8f, 0.1f, -4.2f), true);
            SpawnBrazier(root, thronePos + new Vector3(5.8f, 0.1f, -4.2f), true);

            // 2. Ten ADDITIONAL Boiling Torment Cauldrons (14 total!) — alternating crimson magma & toxic green sulfur!
            AssetMesh magmaCauldron = BuildMagmaCauldron61();
            AssetMesh sulfurCauldron = BuildTormentCauldron60();
            Vector3[] extraCauldrons =
            {
                new Vector3(-28f, 0f, 22f),   new Vector3(28f, 0f, 22f),
                new Vector3(-36f, 0f, 64f),   new Vector3(36f, 0f, 64f),
                new Vector3(-22f, 0f, 106f),  new Vector3(22f, 0f, 106f),
                new Vector3(-106f, 0f, 152f), new Vector3(106f, 0f, 152f),
                new Vector3(-124f, 0f, 168f), new Vector3(124f, 0f, 168f)
            };
            for (int i = 0; i < extraCauldrons.Length; i++)
            {
                Vector3 cp = extraCauldrons[i];
                cp.y = SampleHellHeight(cp.x, cp.z);
                if (cp.y < -0.1f) cp.y = 0f;
                bool isMagma = (i & 1) == 0;
                (isMagma ? magmaCauldron : sulfurCauldron).Spawn("ExtraCauldron61_" + i, root, cp, Quaternion.Euler(0f, i * 53f, 0f), Vector3.one * (1.05f + (i % 3) * 0.14f));
                SpawnAmbientParticles("ExtraCauldronMist61_" + i, root, cp + Vector3.up * 2.2f, new Vector3(1.8f, 0.4f, 1.8f),
                    isMagma ? new Color(1.0f, 0.36f, 0.08f, 0.62f) : new Color(0.68f, 0.94f, 0.22f, 0.48f),
                    0.26f, 0.68f, 3.6f, 11f, 1.45f);
            }

            // 3. Eight Eerie Torture Wheels & Chained Iron Pillars along the volcanic terraces!
            Vector3[] wheelSpots =
            {
                new Vector3(-16f, 0f, -2f),  new Vector3(16f, 0f, -2f),
                new Vector3(-30f, 0f, 44f),  new Vector3(30f, 0f, 44f),
                new Vector3(-44f, 0f, 118f), new Vector3(44f, 0f, 118f),
                new Vector3(-30f, 0f, 172f), new Vector3(30f, 0f, 172f)
            };
            for (int i = 0; i < wheelSpots.Length; i++)
            {
                Vector3 wp = wheelSpots[i];
                wp.y = SampleHellHeight(wp.x, wp.z);
                if (wp.y < 0f) wp.y = 0f;
                SpawnTortureWheel61(root, wp, i * 41f);
            }

            // 4. Six Burning Sacrificial Bone Altars flanking the cross-avenues & outposts!
            AssetMesh boneAltar = BuildBoneAltar61();
            Vector3[] altarSpots =
            {
                new Vector3(-46f, 0f, CrossRoadZ - 11f), new Vector3(46f, 0f, CrossRoadZ - 11f),
                new Vector3(-92f, 0f, CrossRoadZ + 11f), new Vector3(92f, 0f, CrossRoadZ + 11f),
                new Vector3(-16f, 0f, 152f),             new Vector3(16f, 0f, 152f)
            };
            for (int i = 0; i < altarSpots.Length; i++)
            {
                Vector3 ap = altarSpots[i];
                ap.y = SampleHellHeight(ap.x, ap.z);
                if (ap.y < 0f) ap.y = 0f;
                boneAltar.Spawn("BoneAltar61_" + i, root, ap, Quaternion.Euler(0f, i * 60f, 0f), Vector3.one);
            }

            // 5. Four Erupting Magma Geysers shooting upward sparks along the East & West Magma Rivers!
            float[] geyserZ = { 48f, 138f };
            for (int i = 0; i < geyserZ.Length; i++)
            {
                float gz = geyserZ[i];
                float ex = 68f + Mathf.Sin(gz * 0.032f) * 18f;
                float wx = -70f + Mathf.Cos(gz * 0.029f + 0.5f) * 17f;
                SpawnAmbientParticles("MagmaGeyserE" + i, root, new Vector3(ex, -1.5f, gz), new Vector3(2.4f, 0.5f, 2.4f),
                    new Color(1.0f, 0.48f, 0.08f, 0.85f), 0.35f, 0.95f, 2.8f, 22f, 9.5f);
                SpawnAmbientParticles("MagmaGeyserW" + i, root, new Vector3(wx, -1.5f, gz), new Vector3(2.4f, 0.5f, 2.4f),
                    new Color(1.0f, 0.48f, 0.08f, 0.85f), 0.35f, 0.95f, 2.8f, 22f, 9.5f);
            }

            // 6. Heavy Draped Iron Chains spanning between the Gates of Hell and outer guard monoliths!
            BuildDrapedChains61().Spawn("HellDrapedChains61", root);
        }

        static AssetMesh BuildDarkLordThrone61()
        {
            var b = new MeshBuilder { TwoSided = true };
            int obs = b.Col(new Color(0.11f, 0.09f, 0.11f), 0.42f);
            int obsHi = b.Col(new Color(0.20f, 0.16f, 0.19f), 0.32f);
            int iron = b.Col(new Color(0.26f, 0.21f, 0.23f), 0.60f);
            int lava = b.Col(new Color(1.0f, 0.34f, 0.06f), 0.28f, 2.8f);
            int crimson = b.Col(new Color(0.55f, 0.08f, 0.08f), 0.22f);

            // Stepped obsidian throne plinth
            b.Box(new Vector3(0f, 0.35f, 0f), new Vector3(8.8f, 0.7f, 7.6f), obs, obsHi);
            b.Box(new Vector3(0f, 0.95f, 0.4f), new Vector3(6.8f, 0.6f, 5.8f), obsHi, crimson);
            // Seat & massive spiked armrests
            b.Box(new Vector3(0f, 2.0f, 0.6f), new Vector3(5.2f, 1.6f, 4.2f), obs, crimson);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(new Vector3(side * 2.8f, 2.9f, 0.6f), new Vector3(1.1f, 2.6f, 4.4f), obs, iron);
                b.Cylinder(new Vector3(side * 2.8f, 4.2f, -1.2f), 0.35f, 0f, 1.8f, 4, iron);
                b.Octa(new Vector3(side * 2.8f, 4.4f, -1.2f), 0.32f, lava);
            }
            // Towering jagged obsidian backrest with molten crown crest!
            b.Box(new Vector3(0f, 6.8f, 2.3f), new Vector3(5.8f, 9.6f, 1.3f), obs, obsHi);
            for (int k = -3; k <= 3; k++)
            {
                float h = 5.4f - Mathf.Abs(k) * 0.9f;
                b.SetTRS(new Vector3(k * 0.95f, 11.2f, 2.3f), Quaternion.Euler(0f, 0f, -k * 7f), Vector3.one);
                b.Cylinder(Vector3.zero, 0.42f, 0f, h, 4, k == 0 ? lava : iron);
            }
            b.ResetTransform();
            // Glowing magma sigil behind the Dark Lord's head
            b.Octa(new Vector3(0f, 9.2f, 1.55f), 0.95f, lava);
            return b.Build("DarkLordThrone61");
        }

        void BuildDarkLordCharacter61(Transform parent, Vector3 pos)
        {
            var root = new GameObject("DarkLordOfHell61").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, 180f, 0f); // faces south toward the plaza & gate!
            root.localScale = Vector3.one * 3.55f;
            _darkLordRoot = root;

            var vd = new VillagerData
            {
                Id = 99999,
                Gender = Gender.Male,
                AgeYears = 42f,
                Appearance = new Appearance
                {
                    Skin = new Color(0.24f, 0.08f, 0.09f),
                    Hair = new Color(0.08f, 0.06f, 0.08f),
                    Clothes = new Color(0.14f, 0.11f, 0.14f),
                    Pants = new Color(0.10f, 0.08f, 0.10f),
                    Height = 1.12f,
                    Build = 1.24f,
                    Horns = 2,
                    HornColor = new Color(0.14f, 0.10f, 0.10f, 1f),
                    Tail = 1,
                    Ears = 1,
                    HairCut = 1,
                    Beard = 1,
                    EyeColor = 7 // blazing crimson eyes
                }
            };
            var rig = CharacterBuilder.Create(root, vd, LifeStage.Adult);
            _realmCharacterRigs.Add(rig);
            _darkLordRig = rig;
            HideAllProps(rig);

            var J = rig.Joints;
            if (rig.MouthFilter != null && rig.MouthMeshes[0] != null) rig.MouthFilter.sharedMesh = rig.MouthMeshes[0];
            if (rig.ArmorChest41 != null) rig.ArmorChest41.SetActive(true);
            if (rig.ArmorCape41 != null) rig.ArmorCape41.SetActive(true);

            // Imposing seated sovereign pose atop the Obsidian Throne facing South (-Z) toward the Hell Gate!
            J[CharacterRig.JHips].localPosition = rig.HipsRest + new Vector3(0f, -0.24f, 0.08f);
            J[CharacterRig.JSpine].localRotation = Quaternion.Euler(-4f, 0f, 0f);
            J[CharacterRig.JUpperLegL].localRotation = Quaternion.Euler(-82f, -8f, -5f);
            J[CharacterRig.JUpperLegR].localRotation = Quaternion.Euler(-82f, 8f, 5f);
            J[CharacterRig.JLowerLegL].localRotation = Quaternion.Euler(82f, 0f, 0f);
            J[CharacterRig.JLowerLegR].localRotation = Quaternion.Euler(82f, 0f, 0f);
            J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-48f, -8f, 16f);
            J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-42f, 0f, 0f);
            J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-34f, 6f, -14f);
            J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-44f, 0f, 0f);

            // Stage 67: Terrifying Gothic Obsidian Demon-Sovereign (completely replacing the plastic human look!)
            // 1. Darken & petrify underlying rig limbs into charred demon obsidian/ash so nothing looks plastic
            var obsidianMat = MaterialFactory.GetLit(new Color(0.09f, 0.08f, 0.10f), 0.35f, 0f);
            var crimsonClothMat = MaterialFactory.GetLit(new Color(0.32f, 0.04f, 0.05f), 0.10f, 0f);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int mi = 0; mi < mats.Length; mi++)
                    mats[mi] = r.gameObject.name.Contains("Cape") ? crimsonClothMat : obsidianMat;
                r.sharedMaterials = mats;
            }
            // Hide soft hair / beard so the horrific horned iron skull helm dominates!
            if (rig.Joints[CharacterRig.JHead] != null)
            {
                foreach (Transform child in rig.Joints[CharacterRig.JHead])
                    if (child.name.Contains("Hair") || child.name.Contains("Beard")) child.gameObject.SetActive(false);
            }

            // 2. Sculpted Organic Obsidian Ribcage Cuirass, Swept Spiked Pauldrons & Tattered Cape on JChest (ZERO boxy cubes!)
            var chest = J[CharacterRig.JChest];
            if (chest != null)
            {
                var ab = new MeshBuilder { TwoSided = true };
                int obs = ab.Col(new Color(0.08f, 0.06f, 0.08f), 0.38f);
                int steel = ab.Col(new Color(0.22f, 0.17f, 0.21f), 0.58f);
                int lava = ab.Col(new Color(1.0f, 0.28f, 0.04f), 0.22f, 3.8f);
                int goldHot = ab.Col(new Color(1.0f, 0.70f, 0.14f), 0.22f, 4.2f);
                int cape = ab.Col(new Color(0.28f, 0.03f, 0.04f), 0.08f);

                // Tapered anatomical demon torso cuirass (smooth Ellipsoid + sculpted ribcage ridges, NO cube!)
                ab.Ellipsoid(new Vector3(0f, 0.14f, 0.02f), new Vector3(0.29f, 0.30f, 0.20f), 10, 7, obs);
                ab.Ellipsoid(new Vector3(0f, -0.05f, 0.01f), new Vector3(0.22f, 0.18f, 0.17f), 9, 6, obs);
                // Glowing molten demon heart & sternum fissure
                ab.Ellipsoid(new Vector3(0f, 0.18f, 0.205f), new Vector3(0.055f, 0.11f, 0.03f), 8, 5, lava);
                ab.Octa(new Vector3(0f, 0.20f, 0.225f), 0.058f, goldHot);
                // Curved anatomical demonic ribs wrapping around torso
                for (int rib = 0; rib < 4; rib++)
                {
                    float ry = -0.04f + rib * 0.085f;
                    float rx = 0.21f + rib * 0.025f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 r0 = new Vector3(side * 0.05f, ry, 0.185f);
                        Vector3 r1 = new Vector3(side * rx, ry + 0.03f, 0.11f);
                        Vector3 r2 = new Vector3(side * (rx * 0.92f), ry + 0.05f, -0.08f);
                        ab.Capsule(r0, r1, 0.020f, 0.017f, 6, 1, steel);
                        ab.Capsule(r1, r2, 0.017f, 0.014f, 6, 1, steel);
                        ab.Capsule(r0 + new Vector3(0f, -0.018f, 0.004f), r1 + new Vector3(0f, -0.018f, 0.004f), 0.008f, 0.007f, 5, 1, lava);
                    }
                }
                // Swept organic curved demon pauldrons with curved dorsal spines
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 sh = new Vector3(side * 0.36f, 0.30f, 0.01f);
                    ab.Ellipsoid(sh, new Vector3(0.18f, 0.13f, 0.18f), 9, 6, obs);
                    ab.Ellipsoid(sh + new Vector3(side * 0.05f, -0.05f, 0f), new Vector3(0.16f, 0.10f, 0.16f), 8, 5, steel);
                    // Swept curved shoulder horn-spikes
                    ab.Capsule(sh + new Vector3(0f, 0.06f, 0f), sh + new Vector3(side * 0.18f, 0.28f, -0.04f), 0.045f, 0.022f, 6, 1, steel);
                    ab.Capsule(sh + new Vector3(side * 0.18f, 0.28f, -0.04f), sh + new Vector3(side * 0.26f, 0.44f, -0.10f), 0.022f, 0.005f, 6, 1, lava);
                    ab.Capsule(sh + new Vector3(side * 0.10f, 0.02f, 0.06f), sh + new Vector3(side * 0.26f, 0.16f, 0.08f), 0.032f, 0.006f, 5, 1, obs);
                }
                // Curved obsidian neck mantle spikes
                for (int k = -2; k <= 2; k++)
                {
                    float a = k * 0.40f;
                    Vector3 b0 = new Vector3(Mathf.Sin(a) * 0.22f, 0.32f, -0.12f - Mathf.Cos(a) * 0.07f);
                    Vector3 b1 = b0 + new Vector3(Mathf.Sin(a) * 0.08f, 0.28f - Mathf.Abs(k) * 0.035f, -0.06f);
                    ab.Capsule(b0, b1, 0.028f, 0.005f, 5, 1, steel);
                }
                // Tattered dark-crimson war cape cascading behind throne
                ab.Quad(new Vector3(-0.44f, 0.30f, -0.20f), new Vector3(0.44f, 0.30f, -0.20f),
                        new Vector3(0.68f, -0.96f, -0.34f), new Vector3(-0.68f, -0.96f, -0.34f), cape, Vector3.zero);
                ab.BuildSmooth("AzazelArmor68", 0.004f, 68f).Spawn("AzazelArmor68", chest);
            }

            // 3. Organic Sculpted Demon-Lord Skull Face of Azazel (NO cubes! Smooth gaunt skull, brow ridge, fangs, curved ram horns, fiery slit eyes!)
            if (J[CharacterRig.JHead] != null)
            {
                var hb = new MeshBuilder();
                int demonSkin = hb.Col(new Color(0.16f, 0.05f, 0.06f), 0.24f);
                int darkHorn = hb.Col(new Color(0.10f, 0.08f, 0.10f), 0.45f);
                int bone = hb.Col(new Color(0.46f, 0.40f, 0.36f), 0.18f);
                int socket = hb.Col(new Color(0.02f, 0.01f, 0.02f), 0.04f);
                int ember = hb.Col(new Color(1.0f, 0.24f, 0.02f), 0.25f, 4.4f);
                int core = hb.Col(new Color(1.0f, 0.85f, 0.25f), 0.2f, 4.8f);

                // Smooth gaunt demonic cranium & sculpted cheekbones
                hb.Ellipsoid(new Vector3(0f, 0.15f, 0.0f), new Vector3(0.145f, 0.165f, 0.165f), 12, 8, demonSkin);
                // Prominent angry demonic brow ridge & gaunt cheekbones
                hb.Capsule(new Vector3(-0.11f, 0.20f, 0.135f), new Vector3(0f, 0.175f, 0.158f), 0.024f, 0.028f, 6, 1, darkHorn);
                hb.Capsule(new Vector3(0.11f, 0.20f, 0.135f), new Vector3(0f, 0.175f, 0.158f), 0.024f, 0.028f, 6, 1, darkHorn);
                hb.Ellipsoid(new Vector3(-0.088f, 0.095f, 0.115f), new Vector3(0.052f, 0.042f, 0.055f), 8, 5, demonSkin);
                hb.Ellipsoid(new Vector3(0.088f, 0.095f, 0.115f), new Vector3(0.052f, 0.042f, 0.055f), 8, 5, demonSkin);
                // Tapered predatory demon jaw & chin
                hb.Ellipsoid(new Vector3(0f, 0.015f, 0.065f), new Vector3(0.092f, 0.072f, 0.112f), 10, 6, demonSkin);
                hb.Ellipsoid(new Vector3(0f, -0.025f, 0.125f), new Vector3(0.045f, 0.035f, 0.055f), 7, 5, darkHorn);
                // Sharp curved bone fangs in snarling mouth
                hb.Ellipsoid(new Vector3(0f, 0.032f, 0.155f), new Vector3(0.068f, 0.024f, 0.025f), 7, 4, socket);
                for (int f = -2; f <= 2; f++)
                {
                    float fx = f * 0.026f;
                    float flen = Mathf.Abs(f) == 1 ? 0.046f : 0.028f;
                    hb.Capsule(new Vector3(fx, 0.046f, 0.168f), new Vector3(fx * 0.9f, 0.046f - flen, 0.174f), 0.008f, 0.002f, 4, 1, bone);
                }
                // Deep sunken eye sockets with narrow blazing fiery slit eyes!
                for (int side = -1; side <= 1; side += 2)
                {
                    hb.Ellipsoid(new Vector3(side * 0.062f, 0.145f, 0.142f), new Vector3(0.042f, 0.026f, 0.024f), 7, 5, socket);
                    hb.Ellipsoid(new Vector3(side * 0.062f, 0.146f, 0.158f), new Vector3(0.032f, 0.012f, 0.012f), 7, 4, ember);
                    hb.Ellipsoid(new Vector3(side * 0.062f, 0.146f, 0.165f), new Vector3(0.016f, 0.006f, 0.008f), 6, 4, core);
                    // Pointed swept demon ears
                    hb.Capsule(new Vector3(side * 0.135f, 0.13f, -0.01f), new Vector3(side * 0.25f, 0.20f, -0.09f), 0.026f, 0.004f, 5, 1, demonSkin);
                }
                // Massive sweeping curved obsidian demon horns (4-segment smooth curve!)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 p0 = new Vector3(side * 0.10f, 0.24f, 0.03f);
                    Vector3 p1 = new Vector3(side * 0.26f, 0.36f, -0.06f);
                    Vector3 p2 = new Vector3(side * 0.44f, 0.56f, -0.04f);
                    Vector3 p3 = new Vector3(side * 0.46f, 0.80f, 0.12f);
                    Vector3 p4 = new Vector3(side * 0.36f, 0.98f, 0.22f);
                    hb.Capsule(p0, p1, 0.056f, 0.046f, 7, 1, darkHorn);
                    hb.Capsule(p1, p2, 0.046f, 0.035f, 7, 1, darkHorn);
                    hb.Capsule(p2, p3, 0.035f, 0.020f, 7, 1, darkHorn);
                    hb.Capsule(p3, p4, 0.020f, 0.004f, 6, 1, ember);
                    // Secondary swept cheek-horn
                    hb.Capsule(new Vector3(side * 0.13f, 0.11f, -0.01f), new Vector3(side * 0.25f, 0.06f, 0.09f), 0.022f, 0.004f, 5, 1, darkHorn);
                }
                // Central fiery obsidian brow-crest
                hb.Capsule(new Vector3(0f, 0.26f, 0.08f), new Vector3(0f, 0.44f, 0.04f), 0.024f, 0.004f, 5, 1, ember);
                hb.BuildSmooth("AzazelHead68", 0.003f, 68f).Spawn("AzazelHead68", J[CharacterRig.JHead]);
            }

            // 4. Clawed Demonic Gauntlets & Serrated Runic Flaming Greatsword in JHandR
            if (J[CharacterRig.JHandL] != null)
            {
                var cl = new MeshBuilder();
                int iron = cl.Col(new Color(0.14f, 0.12f, 0.16f), 0.6f);
                cl.Box(Vector3.zero, new Vector3(0.14f, 0.14f, 0.16f), iron);
                for (int c = -1; c <= 1; c++)
                    cl.Cylinder(new Vector3(c * 0.04f, -0.04f, 0.09f), 0.016f, 0f, 0.15f, 4, iron);
                cl.Build("DarkLordClawL67").Spawn("ClawL", J[CharacterRig.JHandL]);
            }
            if (J[CharacterRig.JHandR] != null)
            {
                var sb = new MeshBuilder();
                int hilt = sb.Col(new Color(0.15f, 0.12f, 0.16f), 0.65f);
                int blade = sb.Col(new Color(0.08f, 0.07f, 0.09f), 0.55f);
                int fire = sb.Col(new Color(1.0f, 0.32f, 0.04f), 0.25f, 3.8f);
                int hot = sb.Col(new Color(1.0f, 0.72f, 0.14f), 0.25f, 4.2f);
                sb.Cylinder(new Vector3(0f, -0.32f, 0f), 0.042f, 0.042f, 0.56f, 6, hilt);
                sb.Octa(new Vector3(0f, -0.34f, 0f), 0.085f, fire); // glowing pommel
                // Forked horned crossguard
                sb.Box(new Vector3(0f, 0.22f, 0f), new Vector3(0.62f, 0.08f, 0.10f), hilt);
                sb.Beam(new Vector3(-0.28f, 0.22f, 0f), new Vector3(-0.42f, 0.42f, 0f), 0.036f, 4, hilt);
                sb.Beam(new Vector3(0.28f, 0.22f, 0f), new Vector3(0.42f, 0.42f, 0f), 0.036f, 4, hilt);
                // Colossal serrated volcanic obsidian greatsword blade
                sb.Box(new Vector3(0f, 1.25f, 0f), new Vector3(0.20f, 2.05f, 0.055f), blade);
                sb.Box(new Vector3(0f, 1.25f, 0f), new Vector3(0.075f, 1.92f, 0.072f), fire);
                sb.Box(new Vector3(0f, 1.25f, 0f), new Vector3(0.030f, 1.75f, 0.082f), hot);
                for (int t = 0; t < 5; t++)
                {
                    float ty = 0.50f + t * 0.34f;
                    sb.Cylinder(new Vector3(-0.10f, ty, 0f), 0.042f, 0f, 0.12f, 4, blade);
                    sb.Cylinder(new Vector3(0.10f, ty, 0f), 0.042f, 0f, 0.12f, 4, blade);
                }
                sb.Cylinder(new Vector3(0f, 2.28f, 0f), 0.12f, 0f, 0.46f, 4, fire);
                var sw = sb.Build("DarkLordSword67").Spawn("FlamingSword", J[CharacterRig.JHandR],
                    new Vector3(0f, -0.06f, 0.06f), Quaternion.Euler(78f, 0f, 0f), Vector3.one);
                _darkLordSword = sw.transform;
            }

            // 5. Colossal sweeping skeletal bat demon wings (1.85x scale!)
            if (_demonWingL == null) _demonWingL = BuildDemonWingMesh(true);
            if (_demonWingR == null) _demonWingR = BuildDemonWingMesh(false);
            _darkLordWingL = _demonWingL.Spawn("DarkLordWingL", chest, new Vector3(-0.16f, 0.28f, -0.18f), Quaternion.identity, Vector3.one * 1.85f).transform;
            _darkLordWingR = _demonWingR.Spawn("DarkLordWingR", chest, new Vector3(0.16f, 0.28f, -0.18f), Quaternion.identity, Vector3.one * 1.85f).transform;

            // Dramatic warm ember aura point lights illuminating the Dark Lord & Throne from the front!
            var dl = new GameObject("DarkLordLight").AddComponent<Light>();
            dl.transform.SetParent(parent, false);
            dl.transform.localPosition = pos + new Vector3(0f, 8.2f, -7.2f);
            dl.type = LightType.Point;
            dl.color = new Color(1.0f, 0.44f, 0.14f);
            dl.range = 48f;
            dl.intensity = 4.6f;
            _hellFlickerLights.Add(dl);
        }

        static AssetMesh BuildMagmaCauldron61()
        {
            var b = new MeshBuilder { TwoSided = true };
            int iron = b.Col(new Color(0.18f, 0.16f, 0.18f), 0.55f);
            int rim = b.Col(new Color(0.28f, 0.22f, 0.22f), 0.58f);
            int lava = b.Col(new Color(1.0f, 0.36f, 0.06f), 0.35f, 2.8f);
            int hot = b.Col(new Color(1.0f, 0.72f, 0.18f), 0.35f, 3.2f);
            b.Cylinder(new Vector3(0f, -0.05f, 0f), 2.35f, 2.15f, 0.36f, 8, iron, lava);
            for (int k = 0; k < 3; k++)
            {
                float a = k * Mathf.PI * 2f / 3f;
                b.Beam(new Vector3(Mathf.Cos(a) * 1.7f, 0f, Mathf.Sin(a) * 1.7f),
                       new Vector3(Mathf.Cos(a) * 1.25f, 1.0f, Mathf.Sin(a) * 1.25f), 0.24f, 5, iron);
            }
            Vector2[] prof =
            {
                new Vector2(0.05f, 0.55f), new Vector2(1.48f, 0.75f), new Vector2(2.05f, 1.45f),
                new Vector2(1.92f, 2.25f), new Vector2(1.62f, 2.62f), new Vector2(1.85f, 2.82f)
            };
            b.Lathe(prof, 10, iron, Vector3.zero);
            b.Cylinder(new Vector3(0f, 2.60f, 0f), 1.72f, 1.82f, 0.22f, 10, rim, lava);
            b.Octa(new Vector3(0.50f, 2.88f, 0.28f), 0.26f, hot);
            b.Octa(new Vector3(-0.62f, 2.86f, -0.35f), 0.22f, hot);
            return b.Build("MagmaCauldron61");
        }

        void SpawnTortureWheel61(Transform parent, Vector3 pos, float yaw)
        {
            var g = new GameObject("TortureWheel61").transform;
            g.SetParent(parent, false);
            g.localPosition = pos;
            g.localRotation = Quaternion.Euler(0f, yaw, 0f);

            var pb = new MeshBuilder();
            int wood = pb.Col(new Color(0.24f, 0.18f, 0.16f), 0.12f);
            int iron = pb.Col(new Color(0.22f, 0.19f, 0.21f), 0.55f);
            int bone = pb.Col(new Color(0.76f, 0.72f, 0.62f), 0.12f);
            pb.Box(new Vector3(0f, 0.22f, 0f), new Vector3(1.5f, 0.44f, 1.5f), iron);
            pb.Cylinder(new Vector3(0f, 0.44f, 0f), 0.24f, 0.18f, 5.2f, 6, wood);
            pb.Blob(new Vector3(0.45f, 0.58f, 0.35f), new Vector3(0.24f, 0.22f, 0.26f), 0, 0.16f, 6401, bone);
            pb.Build("WheelPost61").Spawn("Post", g);

            var wheel = new GameObject("Wheel").transform;
            wheel.SetParent(g, false);
            wheel.localPosition = new Vector3(0f, 5.65f, 0f);
            var wb = new MeshBuilder();
            int wWood = wb.Col(new Color(0.26f, 0.19f, 0.16f), 0.14f);
            int wIron = wb.Col(new Color(0.24f, 0.20f, 0.22f), 0.58f);
            for (int k = 0; k < 8; k++)
            {
                float a0 = k * Mathf.PI * 0.25f, a1 = (k + 1) * Mathf.PI * 0.25f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * 1.45f, 0f, Mathf.Sin(a0) * 1.45f);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * 1.45f, 0f, Mathf.Sin(a1) * 1.45f);
                wb.Beam(Vector3.zero, p0, 0.08f, 4, wWood);
                wb.Beam(p0, p1, 0.11f, 5, wIron);
                wb.Cylinder(p0, 0.09f, 0f, 0.42f, 4, wIron);
            }
            wb.Build("SpikedWheel61").Spawn("Spokes", wheel);
            _tortureWheels61.Add(wheel);
        }

        static AssetMesh BuildBoneAltar61()
        {
            var b = new MeshBuilder();
            int basalt = b.Col(new Color(0.18f, 0.14f, 0.15f), 0.16f);
            int stone = b.Col(new Color(0.26f, 0.21f, 0.21f), 0.14f);
            int bone = b.Col(new Color(0.78f, 0.74f, 0.64f), 0.12f);
            int fire = b.Col(new Color(1.0f, 0.36f, 0.06f), 0.25f, 2.8f);
            b.Box(new Vector3(0f, 0.22f, 0f), new Vector3(4.2f, 0.44f, 3.0f), basalt, stone);
            b.Box(new Vector3(0f, 0.95f, 0f), new Vector3(3.0f, 1.05f, 1.8f), stone, basalt);
            b.Box(new Vector3(0f, 1.55f, 0f), new Vector3(3.4f, 0.22f, 2.2f), basalt, stone);
            // Glowing ember skull centerpiece + corner bone spikes
            b.Blob(new Vector3(0f, 1.98f, 0f), new Vector3(0.45f, 0.42f, 0.48f), 0, 0.14f, 6415, bone);
            b.Octa(new Vector3(-0.15f, 2.02f, -0.44f), 0.09f, fire);
            b.Octa(new Vector3(0.15f, 2.02f, -0.44f), 0.09f, fire);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Cylinder(new Vector3(sx * 1.45f, 1.65f, sz * 0.88f), 0.14f, 0f, 0.95f, 5, bone);
            return b.Build("BoneAltar61");
        }

        static AssetMesh BuildDrapedChains61()
        {
            var b = new MeshBuilder();
            int iron = b.Col(new Color(0.22f, 0.19f, 0.21f), 0.58f);
            void HangChain(Vector3 from, Vector3 to, float sag)
            {
                const int Segs = 10;
                Vector3 prev = from;
                for (int i = 1; i <= Segs; i++)
                {
                    float t = i / (float)Segs;
                    Vector3 cur = Vector3.Lerp(from, to, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * sag);
                    b.Beam(prev, cur, 0.11f, 5, iron);
                    prev = cur;
                }
            }
            HangChain(new Vector3(-5.0f, 9.6f, GateZ), new Vector3(-24f, SampleHellHeight(-24f, PlazaZ) + 7.5f, PlazaZ), 5.5f);
            HangChain(new Vector3(5.0f, 9.6f, GateZ), new Vector3(24f, SampleHellHeight(24f, PlazaZ) + 7.5f, PlazaZ), 5.5f);
            HangChain(new Vector3(-22f, SampleHellHeight(-22f, TempleZ - 14f) + 7.5f, TempleZ - 14f), new Vector3(-6f, SampleHellHeight(0f, TempleZ) + 9f, TempleZ), 3.8f);
            HangChain(new Vector3(22f, SampleHellHeight(22f, TempleZ - 14f) + 7.5f, TempleZ - 14f), new Vector3(6f, SampleHellHeight(0f, TempleZ) + 9f, TempleZ), 3.8f);
            return b.Build("HellDrapedChains61");
        }

        // ================================================================== HEAVEN STAGE 61: RICHER BEAUTY DETAILS

        void BuildHeavenDecor61(Transform root)
        {
            // 1. Four Ornate Marble Garden Gazebos nestled along scenic hills & lakeshores!
            AssetMesh gazebo = BuildMarbleGazebo61();
            Vector3[] gazeboSpots =
            {
                new Vector3(-42f, 0f, 34f), new Vector3(42f, 0f, 34f),
                new Vector3(-52f, 0f, 138f), new Vector3(52f, 0f, 138f)
            };
            for (int i = 0; i < gazeboSpots.Length; i++)
            {
                Vector3 gp = gazeboSpots[i];
                gp.y = SampleHeavenHeight(gp.x, gp.z);
                if (gp.y < 0.05f) gp.y = 0.05f;
                gazebo.Spawn("HeavenGazebo61_" + i, root, gp, Quaternion.Euler(0f, i * 35f, 0f), Vector3.one);
            }

            // 2. Arched White-Marble Footbridge spanning the Eastern Stream strictly INSIDE the island at (124, 62)!
            BuildHeavenStreamBridge61().Spawn("HeavenStreamBridge61", root, new Vector3(124f, -0.15f, 62f), Quaternion.identity, Vector3.one);

            // 3. Six Sunlit Rose-Garden Beds & Trimmed Hedges framing the Courtyard & Northern Acropolis!
            AssetMesh roseBed = BuildHeavenRoseGarden61();
            Vector3[] roseSpots =
            {
                new Vector3(-16f, 0f, 22f), new Vector3(16f, 0f, 22f),
                new Vector3(-16f, 0f, 58f), new Vector3(16f, 0f, 58f),
                new Vector3(-22f, 0f, 178f), new Vector3(22f, 0f, 178f)
            };
            for (int i = 0; i < roseSpots.Length; i++)
            {
                Vector3 rp = roseSpots[i];
                rp.y = SampleHeavenHeight(rp.x, rp.z);
                roseBed.Spawn("HeavenRoseBed61_" + i, root, rp, Quaternion.Euler(0f, i % 2 == 0 ? 0f : 180f, 0f), Vector3.one);
            }

            // 4. Four Golden Celestial Bell-Towers along the grand cross-avenues!
            Vector3[] bellSpots =
            {
                new Vector3(-26f, 0f, CrossRoadZ - 11f), new Vector3(26f, 0f, CrossRoadZ - 11f),
                new Vector3(-68f, 0f, CrossRoadZ + 11f), new Vector3(68f, 0f, CrossRoadZ + 11f)
            };
            for (int i = 0; i < bellSpots.Length; i++)
            {
                Vector3 bp = bellSpots[i];
                bp.y = SampleHeavenHeight(bp.x, bp.z);
                if (bp.y < 0.05f) bp.y = 0.05f;
                SpawnCelestialBellTower61(root, bp, i * 45f);
            }

            // 5. Six Crystal-Water Cascading Pedestal Fountains lining the grand acropolis ascent!
            AssetMesh smallFountain = BuildSmallCrystalFountain61();
            for (int k = 0; k < 3; k++)
            {
                float z = 128f + k * 14f;
                float yl = SampleHeavenHeight(-10.5f, z);
                float yr = SampleHeavenHeight(10.5f, z);
                smallFountain.Spawn("AscentFountainL" + k, root, new Vector3(-10.5f, yl, z), Quaternion.identity, Vector3.one);
                smallFountain.Spawn("AscentFountainR" + k, root, new Vector3(10.5f, yr, z), Quaternion.identity, Vector3.one);
            }
        }

        static AssetMesh BuildMarbleGazebo61()
        {
            var b = new MeshBuilder { TwoSided = true };
            int marble = b.Col(new Color(0.96f, 0.94f, 0.90f), 0.22f);
            int shade = b.Col(new Color(0.84f, 0.82f, 0.78f), 0.18f);
            int gold = b.Col(new Color(0.95f, 0.80f, 0.30f), 0.65f, 0.16f);
            int rose = b.Col(new Color(0.99f, 0.66f, 0.78f), 0.16f);
            int leaf = b.Col(new Color(0.36f, 0.68f, 0.28f));

            b.Cylinder(new Vector3(0f, -0.35f, 0f), 4.4f, 4.2f, 0.65f, 6, shade, marble);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 3.55f, 0.30f, Mathf.Sin(a) * 3.55f);
                b.Cylinder(p, 0.24f, 0.20f, 3.8f, 8, marble, shade);
                b.Box(p + Vector3.up * 3.85f, new Vector3(0.58f, 0.20f, 0.58f), gold);
            }
            b.Cylinder(new Vector3(0f, 4.15f, 0f), 4.35f, 0.1f, 2.3f, 6, gold, marble);
            b.Octa(new Vector3(0f, 6.65f, 0f), 0.34f, gold);
            // Decorative blossom clusters around the eaves
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f + Mathf.PI / 6f;
                b.Blob(new Vector3(Mathf.Cos(a) * 3.9f, 4.1f, Mathf.Sin(a) * 3.9f), new Vector3(0.65f, 0.42f, 0.65f), 0, 0.24f, 6500 + k, rose, leaf, 0.4f);
            }
            return b.Build("HeavenGazebo61");
        }

        static AssetMesh BuildHeavenStreamBridge61()
        {
            var b = new MeshBuilder { TwoSided = true };
            int marble = b.Col(new Color(0.96f, 0.94f, 0.90f), 0.22f);
            int shade = b.Col(new Color(0.83f, 0.80f, 0.75f), 0.18f);
            int gold = b.Col(new Color(0.94f, 0.78f, 0.28f), 0.62f, 0.15f);

            const int Segs = 10;
            for (int i = 0; i < Segs; i++)
            {
                float t = (i + 0.5f) / Segs;
                float z = Mathf.Lerp(-12f, 12f, t);
                float y = Mathf.Sin(t * Mathf.PI) * 2.4f;
                float slope = Mathf.Cos(t * Mathf.PI) * 14f;
                b.SetTRS(new Vector3(0f, y, z), Quaternion.Euler(-slope, 0f, 0f), Vector3.one);
                b.Box(Vector3.zero, new Vector3(4.8f, 0.45f, 2.6f), shade, marble);
                b.Box(new Vector3(-2.25f, 0.65f, 0f), new Vector3(0.28f, 0.9f, 2.55f), marble, gold);
                b.Box(new Vector3(2.25f, 0.65f, 0f), new Vector3(0.28f, 0.9f, 2.55f), marble, gold);
            }
            b.ResetTransform();
            // Solid marble bridge abutments planted cleanly into both grassy stream banks (Stage 68: after ResetTransform!)
            b.Box(new Vector3(0f, -1.2f, -12.6f), new Vector3(5.6f, 2.6f, 2.4f), shade, marble);
            b.Box(new Vector3(0f, -1.2f, 12.6f), new Vector3(5.6f, 2.6f, 2.4f), shade, marble);
            return b.Build("HeavenStreamBridge61");
        }

        static AssetMesh BuildHeavenRoseGarden61()
        {
            var b = new MeshBuilder();
            int marble = b.Col(new Color(0.95f, 0.93f, 0.88f), 0.20f);
            int hedge = b.Col(new Color(0.26f, 0.56f, 0.24f));
            int hedgeHi = b.Col(new Color(0.36f, 0.66f, 0.28f));
            int roseRed = b.Col(new Color(0.94f, 0.30f, 0.44f), 0.16f);
            int rosePink = b.Col(new Color(0.99f, 0.70f, 0.82f), 0.16f);
            int roseGold = b.Col(new Color(0.99f, 0.86f, 0.34f), 0.18f);

            b.Box(new Vector3(0f, 0.18f, 0f), new Vector3(5.6f, 0.40f, 2.6f), marble);
            b.Box(new Vector3(0f, 0.55f, 0f), new Vector3(5.0f, 0.46f, 2.0f), hedge, hedgeHi);
            for (int k = 0; k < 12; k++)
            {
                float x = -2.1f + (k % 6) * 0.84f;
                float z = (k / 6 == 0 ? -0.45f : 0.45f);
                int rc = k % 3 == 0 ? roseRed : (k % 3 == 1 ? rosePink : roseGold);
                b.Octa(new Vector3(x, 0.88f, z), 0.18f, rc);
            }
            return b.Build("HeavenRoseBed61");
        }

        void SpawnCelestialBellTower61(Transform parent, Vector3 pos, float yaw)
        {
            var g = new GameObject("CelestialBellTower61").transform;
            g.SetParent(parent, false);
            g.localPosition = pos;
            g.localRotation = Quaternion.Euler(0f, yaw, 0f);

            var b = new MeshBuilder { TwoSided = true };
            int marble = b.Col(new Color(0.96f, 0.94f, 0.90f), 0.22f);
            int shade = b.Col(new Color(0.84f, 0.82f, 0.77f), 0.18f);
            int gold = b.Col(new Color(0.96f, 0.80f, 0.28f), 0.72f, 0.22f);
            b.Box(new Vector3(0f, 0.25f, 0f), new Vector3(3.0f, 0.5f, 3.0f), shade, marble);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Cylinder(new Vector3(sx * 1.05f, 0.5f, sz * 1.05f), 0.20f, 0.18f, 4.8f, 6, marble, shade);
            b.Box(new Vector3(0f, 5.45f, 0f), new Vector3(2.9f, 0.35f, 2.9f), marble, gold);
            b.Cylinder(new Vector3(0f, 5.62f, 0f), 2.1f, 0f, 2.2f, 4, gold);
            b.Build("BellTowerFrame61").Spawn("Frame", g);

            var bellPivot = new GameObject("GoldenBellPivot").transform;
            bellPivot.SetParent(g, false);
            bellPivot.localPosition = new Vector3(0f, 5.25f, 0f);
            var bb = new MeshBuilder();
            int bGold = bb.Col(new Color(0.98f, 0.84f, 0.30f), 0.78f, 0.28f);
            bb.Cylinder(new Vector3(0f, -1.25f, 0f), 0.62f, 0.24f, 1.15f, 10, bGold);
            bb.Octa(new Vector3(0f, -1.42f, 0f), 0.16f, bGold);
            bb.Build("GoldenBell61").Spawn("Bell", bellPivot);
            _bellClappers61.Add(bellPivot);
        }

        static AssetMesh BuildSmallCrystalFountain61()
        {
            var b = new MeshBuilder { TwoSided = true };
            int marble = b.Col(new Color(0.96f, 0.94f, 0.90f), 0.24f);
            int gold = b.Col(new Color(0.94f, 0.78f, 0.28f), 0.70f, 0.18f);
            int water = b.Col(new Color(0.42f, 0.82f, 0.98f), 0.88f, 0.30f);
            b.Cylinder(new Vector3(0f, -0.05f, 0f), 1.65f, 1.55f, 0.45f, 8, marble, water);
            b.Cylinder(new Vector3(0f, 0.38f, 0f), 0.38f, 0.26f, 1.45f, 8, marble);
            b.Cylinder(new Vector3(0f, 1.75f, 0f), 0.75f, 0.95f, 0.24f, 8, gold, water);
            b.Octa(new Vector3(0f, 2.45f, 0f), 0.24f, water);
            return b.Build("SmallCrystalFountain61");
        }

        // ================================================================== STAGE 61 ANIMATION

        void AnimateDecor61(float dt)
        {
            float t = Time.unscaledTime;
            if (ViewingRealm == 1)
            {
                for (int i = 0; i < _bellClappers61.Count; i++)
                    if (_bellClappers61[i] != null)
                        _bellClappers61[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.1f + i * 1.7f) * 8f);
            }
            else if (ViewingRealm == 2)
            {
                // Dark Lord imposing breathing, sweeping colossal wings & pulsing flaming blade
                if (_darkLordWingL != null)
                {
                    float f = Mathf.Sin(t * 1.2f) * 11f;
                    _darkLordWingL.localRotation = Quaternion.Euler(0f, 22f + f, f * 0.45f);
                    if (_darkLordWingR != null) _darkLordWingR.localRotation = Quaternion.Euler(0f, -(22f + f), -f * 0.45f);
                }
                if (_darkLordRig != null && _darkLordRig.Joints[CharacterRig.JHead] != null)
                    _darkLordRig.Joints[CharacterRig.JHead].localRotation = Quaternion.Euler(4f, Mathf.Sin(t * 0.45f) * 14f, 0f);
                for (int i = 0; i < _tortureWheels61.Count; i++)
                    if (_tortureWheels61[i] != null) _tortureWheels61[i].Rotate(0f, dt * (i % 2 == 0 ? 18f : -14f), 0f, Space.Self);
            }
        }
    }
}
