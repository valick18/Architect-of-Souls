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
        static AssetMesh _revolverMesh76, _pistolMesh76, _rifleMesh76;

        GameObject _carrySheaf76, _carrySack76, _carryCabbage76, _carryGrapes76;
        GameObject _cigarette76, _mug76;
        GameObject _revolver76, _pistol76, _rifle76;
        int _cropCarryShown76 = -1;
        int _firearmShown76 = 0;

        // Habit animation timers (lightweight, zero ParticleSystem overhead for WebGL)
        float _habitTimer76;
        float _smokePhase76;   // > 0 while taking a puff
        float _drinkPhase76;   // > 0 while drinking
        float _tipsyTimer76;   // > 0 gentle sway after drinking
        float _smokePuffCooldown76;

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
            _revolver76 = BuildRevolver76().Spawn("Revolver76", handR,
                new Vector3(0f, -0.06f, 0.06f), Quaternion.identity, Vector3.one * small, false);
            _pistol76 = BuildPistol76().Spawn("Pistol76", handR,
                new Vector3(0f, -0.06f, 0.06f), Quaternion.identity, Vector3.one * small, false);
            _rifle76 = BuildAssaultRifle76().Spawn("AssaultRifle76", handR,
                new Vector3(-0.02f, -0.04f, 0.08f), Quaternion.identity, Vector3.one * small, false);

            _carrySheaf76.SetActive(false);
            _carrySack76.SetActive(false);
            _carryCabbage76.SetActive(false);
            _carryGrapes76.SetActive(false);
            _cigarette76.SetActive(false);
            _mug76.SetActive(false);
            _revolver76.SetActive(false);
            _pistol76.SetActive(false);
            _rifle76.SetActive(false);
            _cropCarryShown76 = -1;
            _firearmShown76 = 0;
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
                                (IdleLike(action) || action == ActionType.Socialize || action == ActionType.Rest);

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
                    _habitTimer76 = 8f + (CharacterBuilder.Hash(d.Id, Mathf.FloorToInt(t)) % 9);
                    if (d.Smokes74 && (!d.Drinks74 || Random.value < 0.55f))
                        _smokePhase76 = 3.2f;
                    else if (d.Drinks74)
                        _drinkPhase76 = 2.8f;
                }
            }

            if (_smokePhase76 > 0f)
            {
                _smokePhase76 -= dt;
                float u = 1f - Mathf.Clamp01(_smokePhase76 / 3.2f);
                float lift = Mathf.Sin(Mathf.Clamp01(u * 1.4f) * Mathf.PI);
                Arm(_pose, 1, Mathf.Lerp(-16f, -86f, lift), Mathf.Lerp(4f, 18f, lift), Mathf.Lerp(-20f, -92f, lift), -12f * lift, 0f);
                if (u > 0.45f && u < 0.85f)
                {
                    _smokePuffCooldown76 -= dt;
                    if (_smokePuffCooldown76 <= 0f)
                    {
                        _smokePuffCooldown76 = 0.35f;
                        SpawnSmokePuff76();
                    }
                }
            }

            if (_drinkPhase76 > 0f)
            {
                _drinkPhase76 -= dt;
                float u = 1f - Mathf.Clamp01(_drinkPhase76 / 2.8f);
                float lift = Mathf.Sin(u * Mathf.PI);
                Arm(_pose, 1, Mathf.Lerp(-18f, -94f, lift), 12f * lift, Mathf.Lerp(-22f, -96f, lift), -16f * lift, 0f);
                Torso(_pose, -6f * lift, -10f * lift, 0f, 0f);
                if (_drinkPhase76 <= 0f) _tipsyTimer76 = 7f;
            }

            if (_tipsyTimer76 > 0f)
            {
                _tipsyTimer76 -= dt;
                float sway = Mathf.Sin(t * 2.4f) * Mathf.Clamp01(_tipsyTimer76 / 3f) * 9f;
                Torso(_pose, 4f, 2f, 0f, sway);
            }

            if (_cigarette76 != null) _cigarette76.SetActive(_smokePhase76 > 0f);
            if (_mug76 != null) _mug76.SetActive(_drinkPhase76 > 0f);

            // 4) Modern Firearm props & aiming stance in combat/campaigns
            int gun = 0;
            bool inCombat = d.CampaignId != 0 || action == ActionType.Fight || ArmedForFight;
            if (inCombat && GameRoot.Instance != null && GameRoot.Instance.SettlementSystem != null)
            {
                var home = GameRoot.Instance.SettlementSystem.GetSettlement(d.SettlementId);
                gun = (int)VillageLife.Combat.ModernWeapons76.BestFirearm(home);
            }
            if (gun != _firearmShown76)
            {
                _firearmShown76 = gun;
                if (_revolver76 != null) _revolver76.SetActive(gun == 1);
                if (_pistol76 != null) _pistol76.SetActive(gun == 2);
                if (_rifle76 != null) _rifle76.SetActive(gun == 3);
            }
            if (gun == 3)
            {
                // Two-handed Assault Rifle aiming stance
                Arm(_pose, 1, -68f, 8f, -38f, -14f, 0f);
                Arm(_pose, 0, -64f, 18f, -54f, 22f, 0f);
            }
            else if (gun == 1 || gun == 2)
            {
                // One-handed Revolver / Pistol aiming stance
                Arm(_pose, 1, -76f, 6f, -16f, 0f, 0f);
            }

            // 5) Stage 77: Richer expressive animations for existing daily interactions!
            if (performing && gun == 0 && _cropCarryShown76 < 0)
            {
                float phase77 = t + (d.Id % 17) * 0.43f;
                switch (action)
                {
                    case ActionType.Socialize:
                    {
                        // Expressive conversational hand gesturing & warm nodding
                        float talk = Mathf.Sin(phase77 * 3.8f);
                        float nod = Mathf.Sin(phase77 * 2.2f);
                        Torso(_pose, 3f + nod * 3f, nod * 4f, talk * 5f, 0f);
                        Arm(_pose, 1, -46f + talk * 16f, 16f + talk * 10f, -58f + talk * 14f, 0f, 0f);
                        Arm(_pose, 0, -34f - talk * 10f, 12f, -44f - talk * 8f, 0f, 0f);
                        break;
                    }
                    case ActionType.Celebrate:
                    {
                        // Joyful raised-arms dance & rhythmic clap/hop
                        float beat = Mathf.Sin(phase77 * 7.2f);
                        float alt = Mathf.Cos(phase77 * 3.6f);
                        Torso(_pose, -4f, -3f, alt * 12f, beat * 6f);
                        Arm(_pose, 0, -125f + beat * 18f, 24f, -24f - beat * 14f, 0f, 0f);
                        Arm(_pose, 1, -125f - beat * 18f, 24f, -24f + beat * 14f, 0f, 0f);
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
}
