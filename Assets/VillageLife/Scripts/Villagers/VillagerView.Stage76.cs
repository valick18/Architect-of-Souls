using UnityEngine;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Villagers.AI;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Stage 76A:
    /// - Distinct 3D crop carry props (wheat/rice sheaf, root veggie burlap sack, cabbage head, grape crate)
    ///   so harvested crops are visibly carried by farmers from fields to the storehouse.
    /// - Crop-specific harvest work animations (scythe swing, digging/pulling stoop, cabbage cutting, vine picking).
    /// - Smoking animation (cigarette with glowing ember + rising lightweight smoke puffs) and Alcohol drinking
    ///   animation (beer mug / bottle raise + gentle tipsy sway).
    /// </summary>
    public sealed partial class VillagerView
    {
        static AssetMesh _sheafMesh76, _sackMesh76, _cabbageMesh76, _grapeCrateMesh76;
        static AssetMesh _cigaretteMesh76, _mugMesh76, _smokePuffMesh76;
        static AssetMesh _revolverMesh76, _pistolMesh76, _rifleMesh76, _riotBannerMesh79;
        static AssetMesh _tacticalHelmetMesh79, _tacticalVestMesh79, _tacticalSleeveMesh81, _tacticalLegMesh81, _tacticalBootMesh81;
        static AssetMesh _spaceHelmetMesh90, _spacePackMesh90;

        GameObject _carrySheaf76, _carrySack76, _carryCabbage76, _carryGrapes76;
        GameObject _cigarette76, _mug76;
        GameObject _revolver76, _pistol76, _rifle76, _riotBanner79;
        GameObject _tacticalHelmet79, _tacticalVest79;
        GameObject _spaceHelmet90, _spacePack90;
        bool _spaceSuitBuilt90;
        GameObject _tacticalSleeveL81, _tacticalSleeveR81, _tacticalLegL81, _tacticalLegR81, _tacticalBootL81, _tacticalBootR81;
        int _cropCarryShown76 = -1;
        int _firearmShown76 = 0;
        bool _modernUniformShown81, _combatUniformBuilt82;
        float _combatUniformHold82;
        bool _riotBannerShown79;

        // Habit animation timers (lightweight, zero ParticleSystem overhead for WebGL)
        float _habitTimer76;
        float _smokePhase76;   // > 0 while taking a puff
        float _drinkPhase76;   // > 0 while drinking
        float _tipsyTimer76;   // > 0 gentle sway after drinking
        float _smokePuffCooldown76;
        float _snowballTimer81;
        float _snowballPhase81; // > 0 during winter child snowball scoop & throw
        bool _snowballThrown81;
        GameObject _handSnowball81;

        static AssetMesh BuildSheaf76()
        {
            if (_sheafMesh76 != null && _sheafMesh76.Mesh != null) return _sheafMesh76;
            var b = new MeshBuilder();
            int gold = b.Col(new Color(0.88f, 0.72f, 0.24f), 0.14f);
            int tie = b.Col(new Color(0.55f, 0.34f, 0.14f), 0.10f);
            b.Cylinder(Vector3.zero, 0.13f, 0.17f, 0.62f, 7, gold);
            b.Cylinder(new Vector3(0f, 0.28f, 0f), 0.16f, 0.08f, 0.18f, 7, gold);
            b.Cylinder(Vector3.zero, 0.15f, 0.15f, 0.07f, 7, tie);
            _sheafMesh76 = b.Build("CarryWheatSheaf76");
            return _sheafMesh76;
        }

        static AssetMesh BuildSack76()
        {
            if (_sackMesh76 != null && _sackMesh76.Mesh != null) return _sackMesh76;
            var b = new MeshBuilder();
            int burlap = b.Col(new Color(0.62f, 0.48f, 0.30f), 0.10f);
            int tie = b.Col(new Color(0.42f, 0.28f, 0.15f), 0.10f);
            int veg1 = b.Col(new Color(0.92f, 0.45f, 0.12f), 0.15f);
            int veg2 = b.Col(new Color(0.72f, 0.22f, 0.32f), 0.15f);
            b.Ellipsoid(new Vector3(0f, 0f, 0f), new Vector3(0.20f, 0.24f, 0.16f), 6, 8, burlap);
            b.Cylinder(new Vector3(0f, 0.20f, 0f), 0.11f, 0.13f, 0.08f, 7, tie);
            b.Ellipsoid(new Vector3(-0.05f, 0.24f, 0.02f), new Vector3(0.06f, 0.05f, 0.06f), 4, 6, veg1);
            b.Ellipsoid(new Vector3(0.05f, 0.24f, -0.02f), new Vector3(0.06f, 0.05f, 0.06f), 4, 6, veg2);
            _sackMesh76 = b.Build("CarryVeggieSack76");
            return _sackMesh76;
        }

        static AssetMesh BuildCabbage76()
        {
            if (_cabbageMesh76 != null && _cabbageMesh76.Mesh != null) return _cabbageMesh76;
            var b = new MeshBuilder();
            int leaf = b.Col(new Color(0.36f, 0.68f, 0.26f), 0.16f);
            int outer = b.Col(new Color(0.24f, 0.54f, 0.19f), 0.14f);
            b.Ellipsoid(Vector3.zero, new Vector3(0.18f, 0.16f, 0.18f), 6, 8, leaf);
            b.Ellipsoid(new Vector3(0.09f, -0.02f, 0.04f), new Vector3(0.11f, 0.12f, 0.11f), 5, 6, outer);
            b.Ellipsoid(new Vector3(-0.09f, -0.02f, -0.04f), new Vector3(0.11f, 0.12f, 0.11f), 5, 6, outer);
            _cabbageMesh76 = b.Build("CarryCabbage76");
            return _cabbageMesh76;
        }

        static AssetMesh BuildGrapeCrate76()
        {
            if (_grapeCrateMesh76 != null && _grapeCrateMesh76.Mesh != null) return _grapeCrateMesh76;
            var b = new MeshBuilder();
            int wood = b.Col(new Color(0.50f, 0.34f, 0.18f), 0.10f);
            int grape = b.Col(new Color(0.44f, 0.14f, 0.56f), 0.22f);
            b.Box(Vector3.zero, new Vector3(0.32f, 0.18f, 0.24f), wood);
            for (int i = -1; i <= 1; i++)
                b.Ellipsoid(new Vector3(i * 0.08f, 0.11f, (i & 1) * 0.03f), new Vector3(0.07f, 0.06f, 0.07f), 5, 6, grape);
            _grapeCrateMesh76 = b.Build("CarryGrapeCrate76");
            return _grapeCrateMesh76;
        }

        static AssetMesh BuildCigarette76()
        {
            if (_cigaretteMesh76 != null && _cigaretteMesh76.Mesh != null) return _cigaretteMesh76;
            var b = new MeshBuilder();
            int paper = b.Col(new Color(0.95f, 0.94f, 0.90f), 0.10f);
            int filter = b.Col(new Color(0.82f, 0.54f, 0.24f), 0.10f);
            int ember = b.Col(new Color(1f, 0.36f, 0.06f), 0.2f, 2.2f);
            b.Cylinder(new Vector3(0f, 0f, 0.015f), 0.012f, 0.012f, 0.035f, 5, filter);
            b.Cylinder(new Vector3(0f, 0.055f, 0.015f), 0.011f, 0.011f, 0.085f, 5, paper);
            b.Ellipsoid(new Vector3(0f, 0.102f, 0.015f), new Vector3(0.013f, 0.015f, 0.013f), 4, 5, ember);
            _cigaretteMesh76 = b.Build("CigaretteProp76");
            return _cigaretteMesh76;
        }

        static AssetMesh BuildMug76()
        {
            if (_mugMesh76 != null && _mugMesh76.Mesh != null) return _mugMesh76;
            var b = new MeshBuilder();
            int wood = b.Col(new Color(0.46f, 0.28f, 0.14f), 0.18f);
            int band = b.Col(new Color(0.65f, 0.65f, 0.68f), 0.5f);
            int foam = b.Col(new Color(0.96f, 0.92f, 0.78f), 0.12f);
            b.Cylinder(Vector3.zero, 0.062f, 0.056f, 0.14f, 7, wood);
            b.Cylinder(new Vector3(0f, -0.035f, 0f), 0.065f, 0.065f, 0.018f, 7, band);
            b.Cylinder(new Vector3(0f, 0.072f, 0f), 0.058f, 0.048f, 0.025f, 7, foam);
            _mugMesh76 = b.Build("BeerMugProp76");
            return _mugMesh76;
        }

        static AssetMesh BuildSmokePuff76()
        {
            if (_smokePuffMesh76 != null && _smokePuffMesh76.Mesh != null) return _smokePuffMesh76;
            var b = new MeshBuilder();
            int smoke = b.Col(new Color(0.84f, 0.86f, 0.90f), 0.05f);
            b.Ellipsoid(Vector3.zero, new Vector3(0.06f, 0.05f, 0.06f), 4, 6, smoke);
            _smokePuffMesh76 = b.Build("SmokePuff76");
            return _smokePuffMesh76;
        }

        static AssetMesh BuildRevolver76()
        {
            if (_revolverMesh76 != null && _revolverMesh76.Mesh != null) return _revolverMesh76;
            var b = new MeshBuilder();
            int steel = b.Col(new Color(0.45f, 0.47f, 0.50f), 0.55f);
            int wood = b.Col(new Color(0.42f, 0.24f, 0.12f), 0.16f);
            b.Box(new Vector3(0f, -0.05f, 0.01f), new Vector3(0.045f, 0.11f, 0.055f), wood);
            b.Cylinder(new Vector3(0f, 0.02f, 0.07f), 0.036f, 0.036f, 0.07f, 6, steel);
            b.Box(new Vector3(0f, 0.035f, 0.17f), new Vector3(0.032f, 0.036f, 0.19f), steel);
            _revolverMesh76 = b.Build("Revolver76");
            return _revolverMesh76;
        }

        static AssetMesh BuildPistol76()
        {
            if (_pistolMesh76 != null && _pistolMesh76.Mesh != null) return _pistolMesh76;
            var b = new MeshBuilder();
            int dark = b.Col(new Color(0.18f, 0.19f, 0.22f), 0.45f);
            b.Box(new Vector3(0f, -0.05f, 0.01f), new Vector3(0.042f, 0.11f, 0.055f), dark);
            b.Box(new Vector3(0f, 0.025f, 0.11f), new Vector3(0.044f, 0.052f, 0.20f), dark);
            _pistolMesh76 = b.Build("Pistol76");
            return _pistolMesh76;
        }

        static AssetMesh BuildAssaultRifle76()
        {
            if (_rifleMesh76 != null && _rifleMesh76.Mesh != null) return _rifleMesh76;
            var b = new MeshBuilder();
            int gunmetal = b.Col(new Color(0.16f, 0.17f, 0.19f), 0.45f);
            int stock = b.Col(new Color(0.36f, 0.22f, 0.12f), 0.16f);
            b.Box(new Vector3(0f, 0.02f, -0.14f), new Vector3(0.05f, 0.09f, 0.22f), stock);
            b.Box(new Vector3(0f, 0.03f, 0.10f), new Vector3(0.055f, 0.08f, 0.30f), gunmetal);
            b.Box(new Vector3(0f, -0.06f, 0.14f), new Vector3(0.042f, 0.14f, 0.065f), gunmetal);
            b.Box(new Vector3(0f, 0.04f, 0.36f), new Vector3(0.032f, 0.032f, 0.26f), gunmetal);
            _rifleMesh76 = b.Build("AssaultRifle76");
            return _rifleMesh76;
        }

        static AssetMesh BuildRiotBanner79()
        {
            if (_riotBannerMesh79 != null && _riotBannerMesh79.Mesh != null) return _riotBannerMesh79;
            var b = new MeshBuilder();
            int pole = b.Col(new Color(0.46f, 0.30f, 0.14f), 0.12f);
            int flag = b.Col(new Color(0.90f, 0.16f, 0.14f), 0.14f);
            int stripe = b.Col(new Color(0.96f, 0.86f, 0.24f), 0.14f);
            b.Cylinder(new Vector3(0f, 0.42f, 0f), 0.024f, 0.022f, 0.95f, 5, pole);
            b.Box(new Vector3(0f, 0.78f, 0.02f), new Vector3(0.44f, 0.28f, 0.03f), flag);
            b.Box(new Vector3(0f, 0.78f, 0.04f), new Vector3(0.32f, 0.06f, 0.015f), stripe);
            _riotBannerMesh79 = b.Build("RiotBanner79");
            return _riotBannerMesh79;
        }

        static AssetMesh BuildTacticalHelmet79()
        {
            if (_tacticalHelmetMesh79 != null && _tacticalHelmetMesh79.Mesh != null) return _tacticalHelmetMesh79;
            var b = new MeshBuilder();
            int olive = b.Col(new Color(0.24f, 0.31f, 0.21f), 0.22f);
            int camo = b.Col(new Color(0.18f, 0.23f, 0.15f), 0.20f);
            int visor = b.Col(new Color(0.12f, 0.15f, 0.18f), 0.55f);
            int strap = b.Col(new Color(0.12f, 0.13f, 0.11f), 0.18f);
            b.Ellipsoid(new Vector3(0f, 0.048f, -0.005f), new Vector3(0.155f, 0.125f, 0.165f), 7, 8, olive);
            b.Box(new Vector3(0f, 0.035f, 0.145f), new Vector3(0.20f, 0.055f, 0.045f), visor);   // ballistic goggles
            b.Box(new Vector3(0.14f, 0.04f, 0.02f), new Vector3(0.03f, 0.045f, 0.10f), camo);    // side rail R
            b.Box(new Vector3(-0.14f, 0.04f, 0.02f), new Vector3(0.03f, 0.045f, 0.10f), camo);   // side rail L
            b.Box(new Vector3(0f, -0.04f, 0.06f), new Vector3(0.22f, 0.022f, 0.03f), strap);     // chin strap
            _tacticalHelmetMesh79 = b.Build("TacticalHelmet79");
            return _tacticalHelmetMesh79;
        }

        public static AssetMesh BuildSpaceHelmet90()
        {
            if (_spaceHelmetMesh90 != null && _spaceHelmetMesh90.Mesh != null) return _spaceHelmetMesh90;
            var b = new MeshBuilder();
            int white = b.Col(new Color(0.94f, 0.96f, 0.99f), 0.30f);
            int rim = b.Col(new Color(0.42f, 0.46f, 0.54f), 0.40f);
            int dark = b.Col(new Color(0.18f, 0.21f, 0.26f), 0.24f);
            int light = b.Col(new Color(0.95f, 0.98f, 1.0f), 0.72f);

            // Sleek open-face neck locking ring + rear/top white helmet hood (leaves the front open so the colonist's REAL face shows clearly!)
            b.Cylinder(new Vector3(0f, -0.045f, 0f), 0.165f, 0.165f, 0.042f, 14, rim);
            b.Ellipsoid(new Vector3(0f, 0.105f, -0.055f), new Vector3(0.175f, 0.185f, 0.145f), 8, 12, white);
            b.Ellipsoid(new Vector3(0f, 0.185f, 0.015f), new Vector3(0.160f, 0.085f, 0.155f), 6, 10, white);
            // Side helmet floodlight pods
            b.Box(new Vector3(-0.182f, 0.105f, 0.01f), new Vector3(0.036f, 0.052f, 0.072f), dark);
            b.Box(new Vector3(0.182f, 0.105f, 0.01f), new Vector3(0.036f, 0.052f, 0.072f), dark);
            b.Box(new Vector3(-0.182f, 0.105f, 0.050f), new Vector3(0.024f, 0.024f, 0.014f), light);
            b.Box(new Vector3(0.182f, 0.105f, 0.050f), new Vector3(0.024f, 0.024f, 0.014f), light);
            _spaceHelmetMesh90 = b.Build("SpaceHelmet90");
            return _spaceHelmetMesh90;
        }

        /// <summary>Spawns the open-face spacesuit helmet + crystal-clear glass visor bubble so the colonist's real face is visible inside!</summary>
        public static GameObject SpawnClearSpaceHelmet91(Transform headJoint, float scale = 1f)
        {
            var helm = BuildSpaceHelmet90().Spawn("SpaceHelmet90", headJoint, Vector3.zero, Quaternion.identity, Vector3.one * scale, false);
            var bubble = PrimitiveFactory.Create("ClearVisor91", PrimitiveType.Sphere, helm.transform,
                new Vector3(0f, 0.095f, 0.018f), new Vector3(0.36f, 0.36f, 0.36f),
                VillageLife.Rocketry.ColonyStructures90.GetGlassDomeMat90());
            var mr = bubble.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return helm;
        }

        public static AssetMesh BuildSpacePack90()
        {
            if (_spacePackMesh90 != null && _spacePackMesh90.Mesh != null) return _spacePackMesh90;
            var b = new MeshBuilder();
            int white = b.Col(new Color(0.92f, 0.94f, 0.97f), 0.24f);
            int dark = b.Col(new Color(0.24f, 0.28f, 0.34f), 0.30f);
            int blue = b.Col(new Color(0.18f, 0.48f, 0.84f), 0.35f);
            int cyan = b.Col(new Color(0.30f, 0.88f, 1.0f), 0.62f);
            // PLSS Life-Support Backpack + twin pressurized O2 tanks + comm whip antenna
            b.Box(new Vector3(0f, 0.02f, -0.05f), new Vector3(0.28f, 0.38f, 0.16f), white);
            b.Box(new Vector3(0f, 0.14f, -0.05f), new Vector3(0.30f, 0.06f, 0.17f), blue);
            b.Cylinder(new Vector3(-0.075f, -0.14f, -0.11f), 0.052f, 0.052f, 0.30f, 8, dark);
            b.Cylinder(new Vector3(0.075f, -0.14f, -0.11f), 0.052f, 0.052f, 0.30f, 8, dark);
            b.Box(new Vector3(0f, 0.04f, -0.135f), new Vector3(0.12f, 0.04f, 0.02f), cyan);
            b.Cylinder(new Vector3(0.11f, 0.20f, -0.06f), 0.012f, 0.008f, 0.24f, 6, dark);
            _spacePackMesh90 = b.Build("SpacePack90");
            return _spacePackMesh90;
        }

        static AssetMesh BuildTacticalVest79()
        {
            if (_tacticalVestMesh79 != null && _tacticalVestMesh79.Mesh != null) return _tacticalVestMesh79;
            var b = new MeshBuilder();
            int jacket = b.Col(new Color(0.26f, 0.33f, 0.22f), 0.18f);   // olive military BDU jacket
            int plate = b.Col(new Color(0.18f, 0.22f, 0.16f), 0.24f);    // ballistic plate carrier
            int pouch = b.Col(new Color(0.15f, 0.17f, 0.13f), 0.18f);    // ammo pouches & belt
            int patch = b.Col(new Color(0.84f, 0.68f, 0.22f), 0.20f);    // rank insignia
            b.Box(new Vector3(0f, -0.02f, 0f), new Vector3(0.42f, 0.50f, 0.28f), jacket);        // full torso cover
            b.Box(new Vector3(0f, 0.03f, 0f), new Vector3(0.37f, 0.36f, 0.31f), plate);          // plate carrier
            b.Box(new Vector3(0f, -0.20f, 0f), new Vector3(0.43f, 0.07f, 0.30f), pouch);         // tactical belt
            b.Box(new Vector3(0.22f, 0.17f, 0f), new Vector3(0.10f, 0.09f, 0.20f), plate);       // shoulder pad R
            b.Box(new Vector3(-0.22f, 0.17f, 0f), new Vector3(0.10f, 0.09f, 0.20f), plate);      // shoulder pad L
            b.Box(new Vector3(0f, 0.14f, 0.16f), new Vector3(0.09f, 0.04f, 0.02f), patch);       // chest insignia
            for (int i = -1; i <= 1; i++)
                b.Box(new Vector3(i * 0.11f, -0.06f, 0.165f), new Vector3(0.08f, 0.12f, 0.05f), pouch);
            _tacticalVestMesh79 = b.Build("TacticalVest79");
            return _tacticalVestMesh79;
        }

        static AssetMesh BuildTacticalSleeve81()
        {
            if (_tacticalSleeveMesh81 != null && _tacticalSleeveMesh81.Mesh != null) return _tacticalSleeveMesh81;
            var b = new MeshBuilder();
            int olive = b.Col(new Color(0.25f, 0.32f, 0.21f), 0.18f);
            int pad = b.Col(new Color(0.16f, 0.18f, 0.15f), 0.22f);
            b.Cylinder(new Vector3(0f, -0.14f, 0f), 0.078f, 0.068f, 0.28f, 7, olive);
            b.Box(new Vector3(0f, -0.24f, 0.03f), new Vector3(0.09f, 0.07f, 0.08f), pad);
            _tacticalSleeveMesh81 = b.Build("TacticalSleeve81");
            return _tacticalSleeveMesh81;
        }

        static AssetMesh BuildTacticalLeg81()
        {
            if (_tacticalLegMesh81 != null && _tacticalLegMesh81.Mesh != null) return _tacticalLegMesh81;
            var b = new MeshBuilder();
            int camo = b.Col(new Color(0.24f, 0.30f, 0.20f), 0.16f);
            int knee = b.Col(new Color(0.14f, 0.15f, 0.14f), 0.25f);
            b.Cylinder(new Vector3(0f, -0.18f, 0f), 0.095f, 0.082f, 0.36f, 7, camo);
            b.Box(new Vector3(0f, -0.32f, 0.065f), new Vector3(0.10f, 0.10f, 0.05f), knee); // kneepad
            _tacticalLegMesh81 = b.Build("TacticalLeg81");
            return _tacticalLegMesh81;
        }

        static AssetMesh BuildTacticalBoot81()
        {
            if (_tacticalBootMesh81 != null && _tacticalBootMesh81.Mesh != null) return _tacticalBootMesh81;
            var b = new MeshBuilder();
            int boot = b.Col(new Color(0.11f, 0.11f, 0.12f), 0.30f);
            b.Cylinder(new Vector3(0f, -0.18f, 0f), 0.078f, 0.072f, 0.26f, 7, boot);
            b.Box(new Vector3(0f, -0.32f, 0.05f), new Vector3(0.12f, 0.09f, 0.20f), boot);
            _tacticalBootMesh81 = b.Build("TacticalBoot81");
            return _tacticalBootMesh81;
        }

        void InitPropsStage76(CharacterRig r, float small)
        {
            var chest = r.Joints[JChest];
            var handR = r.Joints[CharacterRig.JHandR];
            _carrySheaf76 = BuildSheaf76().Spawn("CarrySheaf76", chest,
                new Vector3(0.18f * small, 0.10f * small, 0.22f * small), Quaternion.Euler(18f, 15f, -32f), Vector3.one * small, false);
            _carrySack76 = BuildSack76().Spawn("CarrySack76", chest,
                new Vector3(0f, -0.02f * small, 0.28f * small), Quaternion.identity, Vector3.one * small, false);
            _carryCabbage76 = BuildCabbage76().Spawn("CarryCabbage76", chest,
                new Vector3(0f, 0.01f * small, 0.27f * small), Quaternion.identity, Vector3.one * small, false);
            _carryGrapes76 = BuildGrapeCrate76().Spawn("CarryGrapes76", chest,
                new Vector3(0f, 0.02f * small, 0.28f * small), Quaternion.identity, Vector3.one * small, false);

            _cigarette76 = BuildCigarette76().Spawn("Cigarette76", handR,
                new Vector3(0.01f, -0.05f, 0.03f), Quaternion.Euler(75f, 0f, 0f), Vector3.one * small, false);
            _mug76 = BuildMug76().Spawn("Mug76", handR,
                new Vector3(0f, -0.08f, 0.05f), Quaternion.Euler(15f, 0f, 0f), Vector3.one * small, false);
            // Stage 82 (report 095918): align firearm barrel straight forward along the aimed forearm (handR local -Y points forward when arm is raised!)
            _revolver76 = BuildRevolver76().Spawn("Revolver76", handR,
                new Vector3(0f, -0.05f, 0.02f), Quaternion.Euler(86f, 0f, 0f), Vector3.one * small, false);
            _pistol76 = BuildPistol76().Spawn("Pistol76", handR,
                new Vector3(0f, -0.05f, 0.02f), Quaternion.Euler(86f, 0f, 0f), Vector3.one * small, false);
            _rifle76 = BuildAssaultRifle76().Spawn("AssaultRifle76", handR,
                new Vector3(-0.02f, -0.06f, 0.03f), Quaternion.Euler(84f, -6f, 0f), Vector3.one * small, false);
            _riotBanner79 = BuildRiotBanner79().Spawn("RiotBanner79", r.Joints[CharacterRig.JHandL],
                new Vector3(0f, -0.02f, 0.04f), Quaternion.Euler(90f, 0f, 0f), Vector3.one * small, false);
            _tacticalHelmet79 = BuildTacticalHelmet79().Spawn("TacticalHelmet79", r.Joints[CharacterRig.JHead],
                new Vector3(0f, 0.09f * small, 0f), Quaternion.identity, Vector3.one * small, false);
            _tacticalHelmet79.SetActive(_combatUniformBuilt82);
            // Stage 91: Open-face helmet + crystal-clear glass visor bubble so the colonist's real face is clearly visible inside!
            _spaceHelmet90 = SpawnClearSpaceHelmet91(r.Joints[CharacterRig.JHead], small);
            _spacePack90 = BuildSpacePack90().Spawn("SpacePack90", r.Joints[CharacterRig.JChest],
                new Vector3(0f, 0.02f * small, -0.13f * small), Quaternion.identity, Vector3.one * (0.85f * small), false);
            _spaceHelmet90.SetActive(_spaceSuitBuilt90);
            _spacePack90.SetActive(_spaceSuitBuilt90);
            _tacticalVest79 = null;
            _tacticalSleeveL81 = _tacticalSleeveR81 = null;
            _tacticalLegL81 = _tacticalLegR81 = null;
            _tacticalBootL81 = _tacticalBootR81 = null;

            _carrySheaf76.SetActive(false);
            _carrySack76.SetActive(false);
            _carryCabbage76.SetActive(false);
            _carryGrapes76.SetActive(false);
            _cigarette76.SetActive(false);
            _mug76.SetActive(false);
            _revolver76.SetActive(false);
            _pistol76.SetActive(false);
            _rifle76.SetActive(false);
            _riotBanner79.SetActive(false);
            _cropCarryShown76 = -1;
            _firearmShown76 = 0;
            _modernUniformShown81 = _combatUniformBuilt82;
            _riotBannerShown79 = false;
            _habitTimer76 = 3f + (Data.Id % 11) * 0.7f;
        }

        /// <summary>Returns true if a dedicated crop bundle prop is active (so generic berry basket should hide).</summary>
        bool UpdateCropCarry76(bool performing)
        {
            int cropProp = -1;
            bool inCombat = Data.CampaignId != 0 || Data.Action == ActionType.Fight || Data.Action == ActionType.Hunt || Data.Brawling || ArmedForFight;
            if (!inCombat && !performing && Data.CarryAmount > 0f && Data.CarryCrop >= 0)
            {
                var fk = (FoodKind)Mathf.Clamp(Data.CarryCrop, 0, FoodInfo.Count - 1);
                if (fk == FoodKind.Wheat || fk == FoodKind.Rice) cropProp = 0;
                else if (fk == FoodKind.Cabbage) cropProp = 2;
                else if (fk == FoodKind.Grapes) cropProp = 3;
                else cropProp = 1; // Potato, Carrot, Beet, Onion
            }

            if (cropProp != _cropCarryShown76)
            {
                _cropCarryShown76 = cropProp;
                if (_carrySheaf76 != null) _carrySheaf76.SetActive(cropProp == 0);
                if (_carrySack76 != null) _carrySack76.SetActive(cropProp == 1);
                if (_carryCabbage76 != null) _carryCabbage76.SetActive(cropProp == 2);
                if (_carryGrapes76 != null) _carryGrapes76.SetActive(cropProp == 3);
            }
            return cropProp >= 0;
        }

        void ApplyStage76Animations(float t, float dt, bool performing, bool moving, ActionType action)
        {
            if (Data == null || _rig == null) return;
            var d = Data;

            // 1) Carrying a harvested crop bundle with both arms!
            if (_cropCarryShown76 >= 0)
            {
                float bob = moving ? Mathf.Sin(_phase * 2f) * 3f : 0f;
                Arm(_pose, 0, -48f + bob, 14f, -64f, 18f, 0f);
                Arm(_pose, 1, -48f + bob, 14f, -64f, 18f, 0f);
                Torso(_pose, 6f, 3f, 0f, 0f);
                return;
            }

            // 2) Crop-specific field harvest animations when working on a farm crop!
            if (performing && action == ActionType.Work && d.CarryCrop >= 0)
            {
                var fk = (FoodKind)Mathf.Clamp(d.CarryCrop, 0, FoodInfo.Count - 1);
                if (fk == FoodKind.Wheat || fk == FoodKind.Rice)
                {
                    // Wide horizontal reaping / scythe swing
                    float sw = Mathf.Sin(t * 5.2f);
                    Torso(_pose, 18f, 8f, sw * 22f, 0f);
                    Arm(_pose, 1, -38f + sw * 28f, 18f + sw * 16f, -44f, sw * 18f, 0f);
                    Arm(_pose, 0, -28f - sw * 14f, 10f, -35f, 0f, 0f);
                }
                else if (fk == FoodKind.Grapes)
                {
                    // Reaching chest/head height to snip grape clusters
                    float pick = Mathf.Sin(t * 4.6f);
                    Torso(_pose, -4f, -3f, pick * 5f, 0f);
                    Arm(_pose, 1, -78f + pick * 18f, 10f, -45f + pick * 12f, 0f, 0f);
                    Arm(_pose, 0, -56f, 12f, -62f, 0f, 0f);
                }
                else if (fk == FoodKind.Cabbage)
                {
                    // Low two-handed bend & cut
                    float bend = 0.5f + 0.5f * Mathf.Sin(t * 3.8f);
                    Torso(_pose, 36f + bend * 14f, 12f, 0f, 0f);
                    Arm(_pose, 0, -45f - bend * 18f, 12f, -35f, 0f, 0f);
                    Arm(_pose, 1, -45f - bend * 18f, 12f, -35f, 0f, 0f);
                }
                else
                {
                    // Potato, Carrot, Beet, Onion: digging & pulling roots from earth
                    float dig = Mathf.Sin(t * 5.0f);
                    Torso(_pose, 28f + dig * 12f, 10f, 0f, 0f);
                    Arm(_pose, 0, -42f + dig * 22f, 8f, -46f, 0f, 0f);
                    Arm(_pose, 1, -48f - dig * 20f, 8f, -52f, 0f, 0f);
                }
                return;
            }

            // 3) Smoking & Alcohol drinking habit animations (only when adult, not in combat/carrying/working)
            bool freeForHabit = _stage != LifeStage.Child && !performing && d.CampaignId == 0 && !d.Mounted67 &&
                                d.CarryAmount <= 0f && !ArmedForFight &&
                                (IdleLike(action) || action == ActionType.Socialize || action == ActionType.Rest || action == ActionType.Celebrate || action == ActionType.Wander);

            if (!freeForHabit)
            {
                _smokePhase76 = 0f;
                _drinkPhase76 = 0f;
            }
            else if (d.Smokes74 || d.Drinks74)
            {
                _habitTimer76 -= dt;
                if (_habitTimer76 <= 0f && _smokePhase76 <= 0f && _drinkPhase76 <= 0f)
                {
                    _habitTimer76 = 3.5f + (CharacterBuilder.Hash(d.Id, Mathf.FloorToInt(t)) % 5);
                    if (d.Smokes74 && (!d.Drinks74 || Random.value < 0.55f))
                        _smokePhase76 = 4.2f;
                    else if (d.Drinks74)
                        _drinkPhase76 = 3.6f;
                }
            }

            if (_smokePhase76 > 0f)
            {
                _smokePhase76 -= dt;
                float u = 1f - Mathf.Clamp01(_smokePhase76 / 4.2f);
                float lift = Mathf.Sin(Mathf.Clamp01(u * 1.35f) * Mathf.PI);
                Arm(_pose, 1, Mathf.Lerp(-16f, -86f, lift), Mathf.Lerp(4f, 18f, lift), Mathf.Lerp(-20f, -92f, lift), -12f * lift, 0f);
                if (u > 0.35f && u < 0.90f)
                {
                    _smokePuffCooldown76 -= dt;
                    if (_smokePuffCooldown76 <= 0f)
                    {
                        _smokePuffCooldown76 = 0.24f;
                        SpawnSmokePuff76();
                    }
                }
            }

            if (_drinkPhase76 > 0f)
            {
                _drinkPhase76 -= dt;
                float u = 1f - Mathf.Clamp01(_drinkPhase76 / 3.6f);
                float lift = Mathf.Sin(u * Mathf.PI);
                Arm(_pose, 1, Mathf.Lerp(-18f, -94f, lift), 12f * lift, Mathf.Lerp(-22f, -96f, lift), -16f * lift, 0f);
                Torso(_pose, -6f * lift, -10f * lift, 0f, 0f);
                if (_drinkPhase76 <= 0f) _tipsyTimer76 = 9f;
            }

            if (_tipsyTimer76 > 0f)
            {
                _tipsyTimer76 -= dt;
                float sway = Mathf.Sin(t * 2.4f) * Mathf.Clamp01(_tipsyTimer76 / 3f) * 9f;
                Torso(_pose, 4f, 2f, 0f, sway);
            }

            if (_cigarette76 != null) _cigarette76.SetActive(_smokePhase76 > 0f);
            if (_mug76 != null) _mug76.SetActive(_drinkPhase76 > 0f);

            // 4) Modern Firearm props, full tactical military uniform & aiming stance
            // Stage 82 (reports 095918, 105239): 12s grace timer (_combatUniformHold82) for AI villagers so their uniform & gun
            // NEVER flicker between hits during a fight! (Possessed villager toggles instantly via ArmedForFight / X key.)
            int gun = 0;
            bool rawCombat = d.CampaignId != 0 || action == ActionType.Fight || d.Brawling || ArmedForFight;
            if (!d.Possessed)
            {
                if (rawCombat) _combatUniformHold82 = 12f;
                else if (_combatUniformHold82 > 0f) _combatUniformHold82 = Mathf.Max(0f, _combatUniformHold82 - dt);
            }
            else _combatUniformHold82 = 0f;
            bool inCombat = rawCombat || _combatUniformHold82 > 0f;
            bool modernSoldier = false;
            if (GameRoot.Instance != null && GameRoot.Instance.SettlementSystem != null)
            {
                var home = GameRoot.Instance.SettlementSystem.GetSettlement(d.SettlementId);
                int bestGun = (int)VillageLife.Combat.ModernWeapons76.BestFirearm(home);
                if (bestGun >= 1 && (inCombat || action == ActionType.Hunt)) gun = bestGun;
                // Stage 81 + 82: consistent modern military uniform for all soldiers/warriors/hunters/brawlers in firearm era
                modernSoldier = bestGun >= 1 && _stage != LifeStage.Child
                    && (inCombat || action == ActionType.Hunt || d.Profession == VillageLife.Jobs.Profession.Hunter);
            }
            if (gun != _firearmShown76)
            {
                _firearmShown76 = gun;
                if (_revolver76 != null) _revolver76.SetActive(gun == 1);
                if (_pistol76 != null) _pistol76.SetActive(gun == 2);
                if (_rifle76 != null) _rifle76.SetActive(gun == 3);
            }
            if (modernSoldier != _modernUniformShown81)
            {
                _modernUniformShown81 = modernSoldier;
                if (modernSoldier != _combatUniformBuilt82)
                {
                    // Stage 82: swap the villager's ENTIRE outfit via CharacterBuilder (zero boxy overlays!)
                    _combatUniformBuilt82 = modernSoldier;
                    BuildModel();
                    if (_revolver76 != null) _revolver76.SetActive(gun == 1);
                    if (_pistol76 != null) _pistol76.SetActive(gun == 2);
                    if (_rifle76 != null) _rifle76.SetActive(gun == 3);
                    _firearmShown76 = gun;
                }
                if (_tacticalHelmet79 != null) _tacticalHelmet79.SetActive(modernSoldier);
                // Strictly hide any medieval knight plate or shield when modern uniform is active
                if (modernSoldier && _rig != null)
                {
                    if (_rig.ArmorHelmet41 != null) _rig.ArmorHelmet41.SetActive(false);
                    if (_rig.ArmorChest41 != null) _rig.ArmorChest41.SetActive(false);
                    if (_rig.ArmorCape41 != null) _rig.ArmorCape41.SetActive(false);
                    if (_rig.Shield != null) _rig.Shield.SetActive(false);
                    _armorShown41 = false;
                }
            }
            // Stage 90: Live spacesuit toggle — OFF inside pressurized Colony Bio-Dome, ON when stepping outside onto un-terraformed world!
            bool needPlanetSuit90 = VillageLife.Rocketry.MultiPlanetManager90.Instance != null && VillageLife.Rocketry.MultiPlanetManager90.Instance.NeedsSpacesuitOnCurrentPlanet90;
            bool insideDome90 = needPlanetSuit90 && VillageLife.Rocketry.ColonyStructures90.Instance != null && VillageLife.Rocketry.ColonyStructures90.Instance.IsInsideAnyDome90(Data.Position);
            bool needSuit90 = needPlanetSuit90 && !insideDome90;
            if (needSuit90 != _spaceSuitBuilt90)
            {
                _spaceSuitBuilt90 = needSuit90;
                BuildModel();
                if (_revolver76 != null) _revolver76.SetActive(gun == 1);
                if (_pistol76 != null) _pistol76.SetActive(gun == 2);
                if (_rifle76 != null) _rifle76.SetActive(gun == 3);
                _firearmShown76 = gun;
            }
            if (_spaceHelmet90 != null) _spaceHelmet90.SetActive(needSuit90);
            if (_spacePack90 != null) _spacePack90.SetActive(needSuit90);
            if (needSuit90 && _rig != null)
            {
                if (_rig.StrawHat68 != null) _rig.StrawHat68.SetActive(false);
                if (_rig.HardHat46 != null) _rig.HardHat46.SetActive(false);
                if (_rig.ArmorHelmet41 != null) _rig.ArmorHelmet41.SetActive(false);
            }
            // Stage 82: write combat aiming/ready stance directly to _ang (AFTER BlendPose!) so walking arm-swing
            // NEVER waves the rifle/pistol/sword around, the barrel points level straight forward,
            // and the empty left arm stays relaxed down at the side (unless holding a shield).
            if (gun == 3)
            {
                // Assault Rifle steady level aiming stance (right hand aims; empty left arm relaxed down)
                Arm(_ang, 1, -74f, 6f, -14f, -10f, 0f);
                Arm(_ang, 0, 4f, 6f, -10f, 0f, 0f);
                Shoulder(_ang, 0, 0f);
            }
            else if (gun == 1 || gun == 2)
            {
                // One-handed Revolver / Pistol steady level aiming stance (empty left arm relaxed down)
                Arm(_ang, 1, -76f, 4f, -12f, 0f, 0f);
                Arm(_ang, 0, 4f, 6f, -10f, 0f, 0f);
                Shoulder(_ang, 0, 0f);
            }
            else if (ArmedForFight && _stage != LifeStage.Child)
            {
                // Steady melee combat guard stance (weapon in right hand; left arm raised ONLY when carrying a shield)
                Arm(_ang, 1, -34f, 10f, -42f, -6f, 0f);
                bool hasShield82 = _rig != null && _rig.Shield != null && _rig.Shield.activeSelf;
                if (hasShield82)
                {
                    Arm(_ang, 0, -28f, 12f, -48f, 14f, 0f);
                }
                else
                {
                    Arm(_ang, 0, 4f, 6f, -10f, 0f, 0f);
                    Shoulder(_ang, 0, 0f);
                }
            }

            // 5) Stage 77 + Stage 80 (report 111239): smooth, gentle animations for daily interactions (skip when moving to prevent jitter!)
            if (performing && !moving && _moveBlend < 0.25f && gun == 0 && _cropCarryShown76 < 0)
            {
                float phase77 = t + (d.Id % 17) * 0.43f;
                switch (action)
                {
                    case ActionType.Socialize:
                    {
                        float talk = Mathf.Sin(phase77 * 2.4f);
                        float nod = Mathf.Sin(phase77 * 1.5f);
                        Torso(_pose, 2f + nod * 2f, nod * 3f, talk * 3f, 0f);
                        Arm(_pose, 1, -38f + talk * 10f, 12f + talk * 6f, -48f + talk * 8f, 0f, 0f);
                        Arm(_pose, 0, -28f - talk * 6f, 10f, -36f - talk * 5f, 0f, 0f);
                        break;
                    }
                    case ActionType.Celebrate:
                    {
                        float beat = Mathf.Sin(phase77 * 4.8f);
                        float alt = Mathf.Cos(phase77 * 2.4f);
                        Torso(_pose, -3f, -2f, alt * 8f, beat * 4f);
                        Arm(_pose, 0, -118f + beat * 12f, 20f, -22f - beat * 8f, 0f, 0f);
                        Arm(_pose, 1, -118f - beat * 12f, 20f, -22f + beat * 8f, 0f, 0f);
                        break;
                    }
                    case ActionType.Heal:
                    {
                        // Gentle doctor/healer leaning forward tending & bandaging with both hands
                        float tend = Mathf.Sin(phase77 * 3.4f);
                        Torso(_pose, 24f, 10f, tend * 4f, 0f);
                        Arm(_pose, 0, -56f + tend * 10f, 14f, -42f + tend * 12f, 0f, 0f);
                        Arm(_pose, 1, -56f - tend * 10f, 14f, -42f - tend * 12f, 0f, 0f);
                        break;
                    }
                    case ActionType.Study:
                    {
                        // Scholar lecturing with gestures vs Student reading thoughtfully
                        if (d.Profession == VillageLife.Jobs.Profession.Scholar)
                        {
                            float lect = Mathf.Sin(phase77 * 3.2f);
                            Torso(_pose, 4f, 2f, lect * 7f, 0f);
                            Arm(_pose, 1, -64f + lect * 22f, 18f, -36f + lect * 16f, 0f, 0f);
                            Arm(_pose, 0, -48f, 10f, -66f, 0f, 0f);
                        }
                        else
                        {
                            float read = Mathf.Sin(phase77 * 1.9f);
                            Torso(_pose, 10f, 12f + read * 4f, 0f, 0f);
                            Arm(_pose, 0, -50f, 14f, -68f, 0f, 0f);
                            Arm(_pose, 1, -50f, 14f, -68f, 0f, 0f);
                        }
                        break;
                    }
                    case ActionType.Tame:
                    case ActionType.Herd:
                    {
                        // Gentle crouching & extended petting/offering hand
                        float pet = Mathf.Sin(phase77 * 3.0f);
                        Torso(_pose, 22f, 6f, 0f, 0f);
                        Arm(_pose, 1, -68f + pet * 12f, 8f, -22f + pet * 10f, 0f, 0f);
                        break;
                    }
                    case ActionType.Eat:
                    case ActionType.Drink:
                    {
                        // Clear bring-hand-to-mouth eating / sipping rhythm
                        float bite = 0.5f + 0.5f * Mathf.Sin(phase77 * 4.4f);
                        Torso(_pose, 4f - bite * 4f, 4f - bite * 8f, 0f, 0f);
                        Arm(_pose, 1, Mathf.Lerp(-28f, -88f, bite), 12f * bite, Mathf.Lerp(-36f, -92f, bite), -10f * bite, 0f);
                        break;
                    }
                    case ActionType.Pray:
                    {
                        if (!d.Possessed)
                        {
                            float bow = 0.5f + 0.5f * Mathf.Sin(phase77 * 1.8f);
                            Torso(_pose, 14f + bow * 16f, 10f + bow * 8f, 0f, 0f);
                            Arm(_pose, 0, -68f - bow * 14f, 18f, -72f, 14f, 0f);
                            Arm(_pose, 1, -68f - bow * 14f, 18f, -72f, -14f, 0f);
                        }
                        break;
                    }
                    case ActionType.Build:
                    {
                        // Rhythmic masonry / steelwork / hammering with upper-body lean
                        float ham = Mathf.Sin(phase77 * 6.8f);
                        Torso(_pose, 14f + ham * 6f, 6f, ham * 5f, 0f);
                        Arm(_pose, 1, -52f + ham * 34f, 12f, -48f - ham * 24f, 0f, 0f);
                        Arm(_pose, 0, -40f, 10f, -44f, 0f, 0f);
                        break;
                    }
                }
            }

            // 6) Stage 79 + 90 (report_20261209_203900): Only hold protest banner when actively idling/protesting (NEVER while chopping/gathering/working!)
            bool protesting = !moving && (action == ActionType.Idle || action == ActionType.Socialize)
                              && gun == 0 && _cropCarryShown76 < 0
                              && VillageLife.Settlements.GovernmentEvolution79.IsProtestingVillager(d);
            if (protesting != _riotBannerShown79)
            {
                _riotBannerShown79 = protesting;
                if (_riotBanner79 != null) _riotBanner79.SetActive(protesting);
            }
            if (protesting)
            {
                float chant = Mathf.Sin((t + d.Id * 0.31f) * 7.5f);
                Torso(_pose, 8f + chant * 4f, 4f, chant * 6f, 0f);
                // Stage 82 (report 123629): Left forearm held horizontally forward (-90 deg) so the rotated placard pole stands strictly UPRIGHT!
                Arm(_pose, 0, -52f + chant * 6f, 10f, -38f, 0f, 0f);
                Arm(_pose, 1, -124f - chant * 24f, 18f, -34f + chant * 14f, 0f, 0f);
            }

            // 7) Stage 81: Winter-ONLY children snowball fights — strictly crouch to scoop snow from ground -> visible snowball in hand -> wind up -> throw!
            bool isWinter = GameRoot.Instance != null && GameRoot.Instance.Clock != null && GameRoot.Instance.Clock.State.Season == Season.Winter;
            bool snowOnGround = isWinter && _planet != null && _planet.Data != null && _planet.Data.Sample(d.Position).Biome != VillageLife.World.Biome.Desert;
            if (snowOnGround && _stage == LifeStage.Child && !moving && !d.Carried && d.CampaignId == 0 && gun == 0 && _cropCarryShown76 < 0
                && action == ActionType.Play)
            {
                if (_snowballPhase81 <= 0f)
                {
                    if (_handSnowball81 != null && _handSnowball81.activeSelf) _handSnowball81.SetActive(false);
                    _snowballTimer81 -= dt;
                    if (_snowballTimer81 <= 0f)
                    {
                        _snowballTimer81 = Random.Range(5.0f, 10.0f);
                        _snowballPhase81 = 1.85f;
                        _snowballThrown81 = false;
                    }
                }
                else
                {
                    _snowballPhase81 -= dt;
                    float u = 1f - Mathf.Clamp01(_snowballPhase81 / 1.85f);
                    if (u < 0.52f)
                    {
                        // Phase 1: crouch down to the ground & scoop snow with both hands
                        float k = Mathf.Sin((u / 0.52f) * Mathf.PI);
                        LegFlat(_pose, 0, -58f * k, 8f, 92f * k);
                        LegFlat(_pose, 1, -64f * k, 8f, 98f * k);
                        Torso(_pose, 56f * k, 14f * k, 0f, 0f);
                        Arm(_pose, 0, -68f * k, 14f, -45f * k, 0f, 0f);
                        Arm(_pose, 1, -68f * k, 14f, -45f * k, 0f, 0f);
                        SetHandSnowball81(u >= 0.34f); // snowball appears in hand ONLY after scooping from the ground!
                    }
                    else if (u < 0.72f)
                    {
                        // Phase 2: stand up with snowball in hand & wind up for throw
                        float k = (u - 0.52f) / 0.20f;
                        Torso(_pose, Mathf.Lerp(10f, -12f, k), 4f, Mathf.Lerp(0f, 22f, k), 0f);
                        Arm(_pose, 1, Mathf.Lerp(-60f, -150f, k), 16f, -35f, 0f, 0f);
                        Arm(_pose, 0, -36f, 10f, -26f, 0f, 0f);
                        SetHandSnowball81(true);
                    }
                    else
                    {
                        // Phase 3: throw forward & release snowball
                        float k = (u - 0.72f) / 0.28f;
                        float swing = Mathf.Lerp(-150f, -20f, Mathf.SmoothStep(0f, 1f, k));
                        Torso(_pose, Mathf.Lerp(-12f, 18f, k), 4f, Mathf.Lerp(22f, -22f, k), 0f);
                        Arm(_pose, 1, swing, 14f, -20f, 0f, 0f);
                        Arm(_pose, 0, -40f, 10f, -30f, 0f, 0f);
                        if (!_snowballThrown81 && k >= 0.35f)
                        {
                            _snowballThrown81 = true;
                            SetHandSnowball81(false);
                            SpawnSnowball81();
                        }
                    }
                }
            }
            else
            {
                _snowballPhase81 = 0f;
                if (_handSnowball81 != null && _handSnowball81.activeSelf) _handSnowball81.SetActive(false);
            }

            // 8) Stage 92 (reports 125726 + physical production chains): Visible 3D carried cargo props & firefighting water bucket!
            UpdateCargoProp92(d);
        }

        GameObject _cargoProp92;
        int _shownCargoKind92;
        static readonly AssetMesh[] _cargoMeshes92 = new AssetMesh[8];

        void UpdateCargoProp92(VillagerData d)
        {
            if (d == null || _rig == null) return;
            int want = Time.time < d.FireBucketUntil92 ? 7 : d.VisualCargo92;
            if (d.Carried || d.InAirVehicle91 || !d.Alive || d.Action == ActionType.Sleep) want = 0;

            if (want != _shownCargoKind92)
            {
                _shownCargoKind92 = want;
                if (_cargoProp92 != null) { Destroy(_cargoProp92); _cargoProp92 = null; }
                if (want > 0 && want < _cargoMeshes92.Length)
                {
                    // Stage 92: attach at waist/hands height in front of hips so hands naturally cradle the item (never floating at neck/chest!)
                    Transform hips = _rig.Joints[CharacterRig.JHips];
                    if (hips != null)
                    {
                        var mesh = GetCargoMesh92(want);
                        if (mesh != null)
                            _cargoProp92 = mesh.Spawn("CargoProp92_" + want, hips, new Vector3(0f, 0.16f, 0.27f), Quaternion.identity, Vector3.one * 0.85f);
                    }
                }
            }
            if (want > 0)
            {
                // Hide any held tool while carrying a 2-handed crate/sack/barrel/bucket so tools NEVER clip through cargo!
                SetTool(-1);
                Arm(_pose, 0, -42f, 16f, -58f, 0f, 0f);
                Arm(_pose, 1, -42f, -16f, -58f, 0f, 0f);
            }
        }

        static AssetMesh GetCargoMesh92(int kind)
        {
            if (kind <= 0 || kind >= _cargoMeshes92.Length) return null;
            if (_cargoMeshes92[kind] != null && _cargoMeshes92[kind].Mesh != null) return _cargoMeshes92[kind];
            var b = new MeshBuilder();
            if (kind == 1) // Grain / Flour Sack
            {
                int burlap = b.Col(new Color(0.76f, 0.65f, 0.44f), 0.06f);
                int tie = b.Col(new Color(0.48f, 0.34f, 0.18f), 0.08f);
                b.Ellipsoid(new Vector3(0f, 0f, 0f), new Vector3(0.16f, 0.21f, 0.13f), 6, 8, burlap);
                b.Cylinder(new Vector3(0f, 0.18f, 0f), 0.07f, 0.04f, 0.06f, 7, tie);
            }
            else if (kind == 2) // Woven Bread / Food Basket
            {
                int wicker = b.Col(new Color(0.66f, 0.48f, 0.24f), 0.08f);
                int bread = b.Col(new Color(0.84f, 0.62f, 0.28f), 0.12f);
                b.Cylinder(new Vector3(0f, -0.04f, 0f), 0.16f, 0.19f, 0.18f, 9, wicker);
                b.Ellipsoid(new Vector3(-0.05f, 0.09f, 0f), new Vector3(0.08f, 0.06f, 0.09f), 5, 6, bread);
                b.Ellipsoid(new Vector3(0.06f, 0.08f, 0.03f), new Vector3(0.07f, 0.05f, 0.08f), 5, 6, bread);
            }
            else if (kind == 3) // Timber Logs Bundle
            {
                int bark = b.Col(new Color(0.46f, 0.30f, 0.16f), 0.08f);
                int cut = b.Col(new Color(0.80f, 0.66f, 0.44f), 0.10f);
                b.SetTRS(new Vector3(0f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                b.Cylinder(new Vector3(-0.05f, 0f, -0.04f), 0.055f, 0.055f, 0.46f, 7, bark, cut, cut);
                b.Cylinder(new Vector3(0.05f, 0f, -0.04f), 0.055f, 0.055f, 0.46f, 7, bark, cut, cut);
                b.Cylinder(new Vector3(0f, 0f, 0.05f), 0.055f, 0.055f, 0.46f, 7, bark, cut, cut);
                b.ResetTransform();
            }
            else if (kind == 4) // Ore / Brick / Tools Wooden Crate
            {
                int crate = b.Col(new Color(0.56f, 0.40f, 0.22f), 0.10f);
                int ore = b.Col(new Color(0.44f, 0.48f, 0.54f), 0.45f);
                b.Box(Vector3.zero, new Vector3(0.32f, 0.22f, 0.24f), crate);
                b.Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.24f, 0.06f, 0.18f), ore);
            }
            else if (kind == 5) // Hooped Wooden Wine / Ale Barrel
            {
                int oak = b.Col(new Color(0.52f, 0.32f, 0.16f), 0.14f);
                int hoop = b.Col(new Color(0.24f, 0.25f, 0.28f), 0.55f);
                b.Cylinder(Vector3.zero, 0.15f, 0.15f, 0.34f, 10, oak);
                b.Cylinder(new Vector3(0f, 0.10f, 0f), 0.16f, 0.16f, 0.03f, 10, hoop);
                b.Cylinder(new Vector3(0f, -0.10f, 0f), 0.16f, 0.16f, 0.03f, 10, hoop);
            }
            else if (kind == 6) // Metallic Fuel / Battery Canister
            {
                int metal = b.Col(new Color(0.84f, 0.87f, 0.91f), 0.65f);
                int cyan = b.Col(new Color(0.20f, 0.86f, 1.0f), 0.4f, 1.8f);
                b.Cylinder(Vector3.zero, 0.13f, 0.13f, 0.34f, 10, metal);
                b.Cylinder(new Vector3(0f, 0.04f, 0f), 0.136f, 0.136f, 0.07f, 10, cyan);
            }
            else if (kind == 7) // Wooden Firefighting Water Bucket with Blue Water!
            {
                int oak = b.Col(new Color(0.54f, 0.35f, 0.18f), 0.10f);
                int hoop = b.Col(new Color(0.26f, 0.28f, 0.32f), 0.55f);
                int water = b.Col(new Color(0.22f, 0.66f, 0.96f), 0.85f);
                b.Cylinder(Vector3.zero, 0.12f, 0.16f, 0.26f, 10, oak);
                b.Cylinder(new Vector3(0f, 0.06f, 0f), 0.158f, 0.158f, 0.028f, 10, hoop);
                b.Cylinder(new Vector3(0f, 0.11f, 0f), 0.145f, 0.145f, 0.02f, 10, water);
            }
            _cargoMeshes92[kind] = b.Build("CargoMesh92_" + kind);
            return _cargoMeshes92[kind];
        }

        void SetHandSnowball81(bool show)
        {
            if (!show)
            {
                if (_handSnowball81 != null && _handSnowball81.activeSelf) _handSnowball81.SetActive(false);
                return;
            }
            if (_handSnowball81 == null && _rig != null)
            {
                Transform hand = _rig.Joints[CharacterRig.JHandR];
                if (hand != null)
                {
                    _handSnowball81 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    _handSnowball81.name = "HandSnowball81";
                    Destroy(_handSnowball81.GetComponent<Collider>());
                    _handSnowball81.transform.SetParent(hand, false);
                    _handSnowball81.transform.localPosition = new Vector3(0f, -0.08f, 0.06f);
                    _handSnowball81.transform.localScale = Vector3.one * 0.16f;
                    var mr = _handSnowball81.GetComponent<MeshRenderer>();
                    if (mr != null) mr.sharedMaterial = MaterialFactory.GetLit(new Color(0.95f, 0.98f, 1f), 0.15f, 0.1f);
                }
            }
            if (_handSnowball81 != null && !_handSnowball81.activeSelf) _handSnowball81.SetActive(true);
        }

        void SpawnSnowball81()
        {
            if (!_renderersOn) return;
            Vector3 up = transform.up;
            Vector3 start = HeadPoint() + transform.forward * 0.25f - up * 0.12f;
            Vector3 target = start + transform.forward * Random.Range(3.2f, 5.5f) - up * 0.45f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Snowball81";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = start;
            go.transform.localScale = Vector3.one * 0.16f;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = MaterialFactory.GetLit(new Color(0.95f, 0.98f, 1f), 0.15f, 0.1f);
            var sb = go.AddComponent<SnowballProj81>();
            sb.StartPos = start;
            sb.EndPos = target;
            sb.Up = up;
        }

        void SpawnSmokePuff76()
        {
            if (!_renderersOn) return;
            Vector3 up = transform.up;
            Vector3 pos = HeadPoint() + transform.forward * 0.14f + up * 0.04f;
            var go = BuildSmokePuff76().Spawn("SmokePuff", null, pos, Quaternion.identity, Vector3.one * 0.7f, false);
            var puff = go.AddComponent<SmokePuffFade76>();
            puff.Up = up;
        }
    }

    sealed class SmokePuffFade76 : MonoBehaviour
    {
        public Vector3 Up = Vector3.up;
        float _age;
        void Update()
        {
            _age += Time.deltaTime;
            if (_age >= 1.4f) { Destroy(gameObject); return; }
            transform.position += Up * (0.45f * Time.deltaTime);
            float s = Mathf.Lerp(0.6f, 2.2f, _age / 1.4f) * (1f - Mathf.Clamp01((_age - 0.9f) / 0.5f));
            transform.localScale = Vector3.one * Mathf.Max(0.01f, s);
        }
    }

    sealed class SnowballProj81 : MonoBehaviour
    {
        public Vector3 StartPos, EndPos, Up = Vector3.up;
        float _age;
        const float Dur = 0.55f;
        void Update()
        {
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / Dur);
            transform.position = Vector3.Lerp(StartPos, EndPos, t) + Up * (Mathf.Sin(t * Mathf.PI) * 1.15f);
            if (_age >= Dur)
            {
                VillageLife.Graphics.GestureFx.Sparkles(transform.position, Up, new Color(0.94f, 0.97f, 1f), 6, 0.45f, 0f);
                Destroy(gameObject);
            }
        }
    }
}
