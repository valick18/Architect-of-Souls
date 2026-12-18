using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Jobs;
using VillageLife.World;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Visual representation of a villager: a stylized-realistic articulated character made by
    /// <see cref="CharacterBuilder"/> from its Appearance, gender, life stage and Id (smooth-shaded body, sculpted face
    /// with blinking eyelids and an expressive mouth, hair styles, beards, period clothing, tool props). Reads
    /// VillagerData, never writes it. Interpolates between simulation ticks, snaps to the ground, plays blended
    /// procedural animations per action (walk/run gait with foot contact, idle breathing, sitting, kneeling, chopping,
    /// hammering, fishing, dancing ...), hides while sleeping at home, follows the god's hand when carried, and applies
    /// distance LOD. Work rhythms match <c>VillagerSounds</c>: chop Mathf.Sin(t * 5), build
    /// Mathf.Sin(t * 6), t = Time.time + Data.Id * 0.37, arms slerped with Damp(12).
    /// </summary>
    public sealed partial class VillagerView : MonoBehaviour
    {
        public static Transform CameraTransform;
        public const float HideDistance = 420f;
        public const float AnimationDistance = 260f;

        public VillagerData Data { get; private set; }
        public Vector3 CarryWorldPosition;

        const int JC = CharacterRig.JointCount;
        const int JHips = CharacterRig.JHips, JSpine = CharacterRig.JSpine, JChest = CharacterRig.JChest,
                  JNeck = CharacterRig.JNeck, JHead = CharacterRig.JHead;
        const float ArmSharpness = 12f;     // VillagerSounds.ArmLag assumes the arms follow with Damp(12)
        const float BodySharpness = 14f;
        const float BlinkTime = 0.16f;

        static AssetMesh _ringMesh, _mountHorseMesh67;
        GameObject _horseMount67;
        bool _horseShown67;
        // registry of live views (neighbour waving, talking-partner look-at); no per-frame allocation
        static readonly List<VillagerView> s_all = new List<VillagerView>(256);
        static readonly Dictionary<int, VillagerView> s_byId = new Dictionary<int, VillagerView>(256);
        const float NeighbourRadius = 11f;
        const float CrossfadeTime = 0.5f;

        Planet _planet;
        SimulationClock _clock;
        SpeciesDefinition _species;
        Transform _visual;
        CharacterRig _rig;
        GameObject _ring, _carryLogs, _carryBasket, _carryFish;
        Renderer[] _renderers;
        bool _renderersOn = true;
        Vector3 _lastPos;
        LifeStage _stage;
        float _stageTimer;
        int _carryShown = -2, _toolShown = -2, _mouthShown = -1;
        // Stage 41-42: era fashion rebuild, royal crown sync & warrior battle armor state
        int _shownEra41 = -1;
        int _shownRoyalTitle42 = -1;
        Profession _shownProf92 = Profession.None;
        bool _armorShown41;

        // animation state
        readonly Vector3[] _pose = new Vector3[JC];   // action / idle target (Euler degrees per joint)
        readonly Vector3[] _gait = new Vector3[JC];   // locomotion target
        readonly Vector3[] _ang = new Vector3[JC];    // blended target
        float _poseTwistL, _poseTwistR, _twistL, _twistR;   // thigh roll about its own axis (cross-legged sitting)
        float _phase, _moveBlend, _run, _lie, _sit, _hop, _spin, _mouthOpen, _sway;
        float _blinkTimer = 2f, _blinkT;
        // per-frame pose outputs
        float _tLie, _tSit, _tHop, _tMouth, _tLid, _tSway;
        bool _tSpin, _tNoLook;
        float _tSpinAngle;
        // variety / emotion / look-at state
        int _idleVariant, _key = -1, _poseKey = -1, _wavedId = -1;
        float _idleTimer = 3f, _scanTimer, _waveTimer, _moveHold, _blendSlow;
        float _headYaw, _headPitch, _lookW;
        VillagerView _near;

        public void Init(VillagerData data, Planet planet, SimulationClock clock, SpeciesDefinition species)
        {
            Data = data;
            _planet = planet;
            _clock = clock;
            _species = species;
            name = "Villager_" + data.Id + "_" + data.FirstName;

            var body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.9f;
            col.radius = 0.55f;

            _blinkTimer = 1f + (CharacterBuilder.Hash(data.Id, 77) % 400) / 100f;
            _idleTimer = 2f + (CharacterBuilder.Hash(data.Id, 78) % 600) / 100f;
            _scanTimer = (data.Id % 10) * 0.13f;
            _stageTimer = (data.Id % 20) * 0.05f;   // Stage 68: stagger 1s checks across frames so 170+ villagers never spike together!
            _idleVariant = CharacterBuilder.Hash(data.Id, 79) % 7;
            if (!s_all.Contains(this)) s_all.Add(this);
            s_byId[data.Id] = this;
            BuildModel();
            Vector3 p = Ground(data.Position);
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(SphericalMath.ProjectTangent(Vector3.forward, data.Position, Vector3.up), data.Position));
            _lastPos = p;
        }

        // ---------- model ----------

        void BuildModel()
        {
            if (_rig != null) { _rig.DestroyMeshes(); _rig = null; }
            if (_visual != null)
            {
                _visual.SetParent(null, false);   // detach so GetComponentsInChildren below skips the dying model
                Destroy(_visual.gameObject);
            }
            _stage = _species.StageOf(Data.AgeYears);
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            ApplyStageScale();

            bool needPlanetSuit90 = VillageLife.Rocketry.MultiPlanetManager90.Instance != null && VillageLife.Rocketry.MultiPlanetManager90.Instance.NeedsSpacesuitOnCurrentPlanet90;
            bool insideDome90 = needPlanetSuit90 && VillageLife.Rocketry.ColonyStructures90.Instance != null && VillageLife.Rocketry.ColonyStructures90.Instance.IsInsideAnyDome90(Data.Position);
            _spaceSuitBuilt90 = needPlanetSuit90 && !insideDome90;
            _rig = CharacterBuilder.Build(_visual, Data, _stage, _species, _combatUniformBuilt82, _spaceSuitBuilt90);
            for (int j = 0; j < JC; j++) { _pose[j] = Vector3.zero; _gait[j] = Vector3.zero; _ang[j] = Vector3.zero; }
            _twistL = _twistR = 0f;
            _lie = _sit = _hop = _spin = _mouthOpen = _sway = 0f;
            if (_rig.Belly != null) _rig.Belly.SetActive(Data.Pregnant);

            // carry props ride on the joints, so they follow the arms and torso
            var r = _rig;
            float U = r.UpperArmLength, L = r.LowerArmLength, HL = r.HandLength;
            float small = _stage == LifeStage.Child ? 0.72f : _stage == LifeStage.Teen ? 0.88f : 1f;
            float shY = r.Joints[CharacterRig.JShoulderL].localPosition.y;
            // logs ride on the right shoulder, running fore-aft, steadied by both hands
            Vector3 shR = r.Joints[CharacterRig.JShoulderR].localPosition;
            float armX = r.Joints[CharacterRig.JUpperArmR].localPosition.x;
            _carryLogs = AssetLibrary.CarryLogs().Spawn("CarryLogs", r.Joints[JChest],
                new Vector3(shR.x + armX * 0.55f, Mathf.Max(shY, shR.y) + r.ArmRadius + 0.055f * small, -0.02f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * (0.85f * small));
            _carryBasket = AssetLibrary.CarryBasket().Spawn("CarryBasket", r.Joints[CharacterRig.JHandL],
                new Vector3(0f, -0.75f * HL - 0.2f * small, 0f), Quaternion.identity, Vector3.one * small);
            float fs = 0.6f * small;   // fish hangs by its tail (mesh tail at x = -0.46, y = 0.1)
            _carryFish = AssetLibrary.FishProp().Spawn("CarryFish", r.Joints[CharacterRig.JHandR],
                new Vector3(-0.1f * fs, -0.6f * HL - 0.46f * fs, 0f), Quaternion.Euler(0f, 0f, -90f), Vector3.one * fs);
            _carryLogs.SetActive(false);
            _carryBasket.SetActive(false);
            _carryFish.SetActive(false);
            InitPropsStage76(r, small);
            _carryShown = -2;
            _toolShown = -2;
            _mouthShown = -1;
            _shownEra41 = CurrentEra41();
            _shownRoyalTitle42 = Data.RoyalTitle42;
            _armorShown41 = false;
            _nightLightShown68 = 0;

            if (_ring == null)
            {
                if (_ringMesh == null || _ringMesh.Mesh == null)
                {
                    var b = new MeshBuilder();
                    int c = b.Col(new Color(1f, 0.85f, 0.3f), 0.3f, 2.2f);
                    for (int i = 0; i < 16; i++)
                    {
                        float ang = i * Mathf.PI * 2f / 16f;
                        b.SetTRS(new Vector3(Mathf.Cos(ang), 0.04f, Mathf.Sin(ang)) * 0.62f, Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f), Vector3.one);
                        b.Box(Vector3.zero, new Vector3(0.06f, 0.03f, 0.25f), c);
                    }
                    _ringMesh = b.Build("SelectionRing");
                }
                _ring = _ringMesh.Spawn("SelectionRing", transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
                _ring.SetActive(false);
            }
            _renderers = GetComponentsInChildren<Renderer>(true);
            _renderersOn = true;
            ResetInjuriesVisual62();
        }

        /// <summary>Overall size: species, personal height and growth (stage proportions are built into the model).</summary>
        void ApplyStageScale()
        {
            float s = _species.BodyScale * Data.Appearance.Height;
            float k;
            switch (_stage)
            {
                case LifeStage.Child: k = _species.IsInfant(Data.AgeYears) ? 0.5f : Mathf.Lerp(0.75f, 1.3f, Mathf.Clamp01(Data.AgeYears / Mathf.Max(1f, _species.TeenAge))); break;   // Stage 23: a tiny baby
                case LifeStage.Teen: k = Mathf.Lerp(0.92f, 1.2f, Mathf.InverseLerp(_species.TeenAge, _species.AdultAge, Data.AgeYears)); break;
                default: k = 1f; break;
            }
            _visual.localScale = Vector3.one * (s * k);
        }

        void OnDestroy()
        {
            int idx = s_all.IndexOf(this);
            if (idx >= 0) { s_all[idx] = s_all[s_all.Count - 1]; s_all.RemoveAt(s_all.Count - 1); }
            if (Data != null && s_byId.TryGetValue(Data.Id, out var me) && me == this) s_byId.Remove(Data.Id);
            if (_rig != null) _rig.DestroyMeshes();
            _rig = null;
        }

        Vector3 _cachedGroundDir68, _cachedGroundPos68;
        float _cachedGroundOffset68;
        float _groundRayTimer68;
        bool _hasCachedGround68;
        Vector3 _visualDir68;

        Vector3 Ground(Vector3 dir, float dt = 0f, float camDist = 0f)
        {
            // Stage 68 (report 225716): cache terrain collider offset above ApproxSurfacePoint so moving horses/villagers always follow smooth terrain relief without 0.14s flat-sphere steps!
            if (_hasCachedGround68 && !Planet.CollidersDirty)
            {
                if ((dir - _cachedGroundDir68).sqrMagnitude < 1e-9f)
                    return _cachedGroundPos68;
                if (dt > 0f)
                {
                    _groundRayTimer68 -= dt;
                    if (_groundRayTimer68 > 0f)
                        return _planet.ApproxSurfacePoint(dir) + dir * _cachedGroundOffset68;
                }
            }
            _planet.TryGetGround(dir, out var p, out _);
            _cachedGroundDir68 = dir;
            _cachedGroundPos68 = p;
            _cachedGroundOffset68 = (p - _planet.Center).magnitude - (_planet.ApproxSurfacePoint(dir) - _planet.Center).magnitude;
            _groundRayTimer68 = 0.14f;
            _hasCachedGround68 = true;
            return p;
        }

        public void SetSelected(bool selected) { if (_ring != null) _ring.SetActive(selected); }

        void SetRenderers(bool on)
        {
            if (_renderersOn == on) return;
            _renderersOn = on;
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null && _renderers[i].gameObject != _ring) _renderers[i].enabled = on;
        }

        /// <summary>Carry prop by Data.CarryType while CarryAmount &gt; 0 (logs and fish are put away while the tools are in use, or while in battle/campaign).</summary>
        void UpdateCarry(bool performing)
        {
            int carry = Data.CarryAmount > 0f ? (int)Data.CarryType : -1;
            if (carry < 0 && Data.VisualCarry34 >= 0) carry = Data.VisualCarry34;   // Stage 34: a porter's basket
            // Stage 68 (report 225656): warriors in a campaign or fighting NEVER carry berry baskets ("ковшики")!
            if (Data.CampaignId != 0 || Data.Action == ActionType.Fight || Data.Action == ActionType.Hunt || Data.Brawling || ArmedForFight)
                carry = -1;
            else if (carry < 0 && Data.Profession == Profession.Gatherer && _stage == LifeStage.Adult && IdleLike(Data.Action))
                carry = (int)ResourceType.Berries;   // Stage 34: the gatherer goes about with an empty basket
            if (performing && (Data.Action == ActionType.Build || (Data.Action == ActionType.Work && carry != (int)ResourceType.Berries))) carry = -1;
            bool cropPropActive = UpdateCropCarry76(performing);
            if (cropPropActive) carry = -1;
            if (carry == _carryShown) return;
            _carryShown = carry;
            _carryLogs.SetActive(carry == (int)ResourceType.Wood);
            _carryBasket.SetActive(!HasUnreplacedMissingArm62() && (carry == (int)ResourceType.Berries || carry == (int)ResourceType.Stone));   // Stage 14: stones in the basket
            _carryFish.SetActive(carry == (int)ResourceType.Fish);
        }

        const int ToolAxe = 0, ToolHammer = 1, ToolRod = 2, ToolSpear = 3, ToolClub = 4, ToolStaff = 5, ToolStick = 6, ToolScroll = 7, ToolShovel = 8, ToolPick = 9;
        // Stage 25: metal weapons chosen by the settlement's techs (ArmWeapon)
        const int ToolBronzeSpear = 10, ToolIronSpear = 11, ToolShortSword = 12, ToolIronSword = 13;
        // Stage 41: fishing net (ToolHerbs34 = 14, ToolRodCarry34 = 15)
        const int ToolFishingNet41 = 16;
        // Stage 46: era construction tools (masonry trowel, steel wrench, modern power tool)
        const int ToolTrowel46 = 17, ToolWrench46 = 18, ToolModernTool46 = 19;
        bool UsesFishingNet41() => (Data.Id & 1) == 1;

        int BuildToolForEra46()
        {
            int era = CurrentEra41();
            if (era >= 7) return ToolModernTool46;
            if (era >= 6) return ToolWrench46;
            if (era >= 3) return ToolTrowel46;
            return ToolHammer;
        }

        int CurrentEra41()
        {
            var root = GameRoot.Instance;
            var s = root != null && root.SettlementSystem != null ? root.SettlementSystem.GetSettlement(Data.SettlementId) : null;
            return VillageLife.Technologies.TechTree.EraOf(s);
        }

        void UpdateArmor41()
        {
            if (_rig == null || _rig.ArmorChest41 == null) return;
            bool inBattle = Data.CampaignId != 0 || Data.Action == ActionType.Fight || ArmedForFight;
            bool armored = false;
            if (inBattle && _stage != LifeStage.Child)
            {
                var root = GameRoot.Instance;
                var s = root != null && root.SettlementSystem != null ? root.SettlementSystem.GetSettlement(Data.SettlementId) : null;
                // Stage 79 (report 225228): never put medieval knight plate armor on soldiers in the modern firearm era!
                if (s != null && !VillageLife.Combat.ModernWeapons76.HasFirearm(s) &&
                    (s.Armor41 >= 1f || VillageLife.Technologies.TechTree.Has(s, VillageLife.Technologies.TechId.Armorsmithing)))
                    armored = true;
            }
            if (armored == _armorShown41) return;
            _armorShown41 = armored;
            if (_rig.ArmorHelmet41 != null) _rig.ArmorHelmet41.SetActive(armored);
            if (_rig.ArmorChest41 != null) _rig.ArmorChest41.SetActive(armored);
            if (_rig.ArmorCape41 != null) _rig.ArmorCape41.SetActive(armored);
            if (_rig.StrawHat68 != null) _rig.StrawHat68.SetActive(!armored && (_rig.HardHat46 == null || !_rig.HardHat46.activeSelf));
        }

        /// <summary>Stage 44: when sitting/resting near the campfire, lift neatly onto the log bench facing the fire.</summary>
        bool TryCampLogSeat44(Vector3 dir, ref Vector3 p, ref Vector3 face)
        {
            var root = GameRoot.Instance;
            var s = root != null && root.SettlementSystem != null ? root.SettlementSystem.GetSettlement(Data.SettlementId) : null;
            if (s == null || s.HearthState == VillageLife.Settlements.SettlementManager.HearthCleared) return false;
            float dist = SphericalMath.ArcDistance(dir, s.Center, _planet.Data.Radius);
            if (dist < 1.3f || dist > 3.6f) return false;
            p += dir * 0.24f;
            Vector3 toFire = SphericalMath.ProjectTangent(_planet.ApproxSurfacePoint(s.Center) - p, dir, face);
            if (toFire.sqrMagnitude > 1e-6f) face = toFire.normalized;
            return true;
        }

        /// <summary>0 axe, 1 hammer, 2 fishing rod, 3 spear, 4 club, 5 shepherd's staff, 6 walking stick, 7 scroll, -1 none.</summary>
        void SetTool(int tool)
        {
            if (tool == _toolShown) return;
            _toolShown = tool;
            var r = _rig;
            if (r.Axe != null) r.Axe.SetActive(tool == ToolAxe);
            if (r.Hammer != null) r.Hammer.SetActive(tool == ToolHammer);
            if (r.Rod != null) r.Rod.SetActive(tool == ToolRod);
            if (r.Spear != null) r.Spear.SetActive(tool == ToolSpear);
            if (r.Club != null) r.Club.SetActive(tool == ToolClub);
            if (r.Staff != null) r.Staff.SetActive(tool == ToolStaff);
            if (r.Stick != null) r.Stick.SetActive(tool == ToolStick);
            if (r.Scroll != null) r.Scroll.SetActive(tool == ToolScroll);
            if (r.Shovel != null) r.Shovel.SetActive(tool == ToolShovel);   // Stage 17
            if (r.Pick != null) r.Pick.SetActive(tool == ToolPick);
            if (r.Herbs34 != null) r.Herbs34.SetActive(tool == ToolHerbs34);         // Stage 34
            if (r.RodCarry34 != null) r.RodCarry34.SetActive(tool == ToolRodCarry34);
            if (r.FishingNet41 != null) r.FishingNet41.SetActive(tool == ToolFishingNet41);   // Stage 41
            if (r.Trowel46 != null) r.Trowel46.SetActive(tool == ToolTrowel46);               // Stage 46
            if (r.Wrench46 != null) r.Wrench46.SetActive(tool == ToolWrench46);
            if (r.ModernTool46 != null) r.ModernTool46.SetActive(tool == ToolModernTool46);
            if (r.HardHat46 != null) r.HardHat46.SetActive((tool == ToolModernTool46 || Data.Profession == Profession.ConcreteWorker) && _stage != LifeStage.Child && (r.Crown41 == null || !r.Crown41.activeSelf) && !_armorShown41);
            if (r.BronzeSpear != null) r.BronzeSpear.SetActive(tool == ToolBronzeSpear);   // Stage 25
            if (r.IronSpear != null) r.IronSpear.SetActive(tool == ToolIronSpear);
            if (r.ShortSword != null) r.ShortSword.SetActive(tool == ToolShortSword);
            if (r.IronSword != null) r.IronSword.SetActive(tool == ToolIronSword);
            if (r.Shield != null) r.Shield.SetActive(tool == ToolIronSword && !HasUnreplacedMissingArm62());
        }

        /// <summary>Fighters with the hunter profession (and every third villager) use a spear, the rest a club.</summary>
        bool UsesSpear() => Data.Profession == Profession.Hunter || CharacterBuilder.Hash(Data.Id, 83) % 3 == 0;

        // ---------- Stage 25: weapons by the village's technology ----------

        /// <summary>Stage 25: set by PossessionController while the god's body is in a fight, so the weapon stays in hand between blows.</summary>
        public bool ArmedForFight;
        int _weaponTier = -1;
        float _weaponCheckAt;
        int _nightLightTier68 = -1, _nightLightShown68;
        float _nightLightCheckAt68;
        Light _nightLight68;

        int NightLightTier68()
        {
            if (_nightLightTier68 < 0 || Time.time >= _nightLightCheckAt68)
            {
                _nightLightCheckAt68 = Time.time + 5.5f + (Data.Id % 13) * 0.25f;
                var root = GameRoot.Instance;
                var s = root != null && root.SettlementSystem != null ? root.SettlementSystem.GetSettlement(Data.SettlementId) : null;
                _nightLightTier68 = VillageLife.Technologies.TechTree.NightLightTier68(s);
            }
            return _nightLightTier68;
        }

        /// <summary>Stage 68 (report 230204): villagers walking/working outdoors at night carry era lighting (Torch -> Oil Lamp -> Flashlight) unlocked via Tech Tree.</summary>
        void UpdateNightLight68(Vector3 dir, float camDist, bool visible)
        {
            if (_rig == null || _clock == null || Data == null) return;
            int want = 0;
            if (visible && Data.Alive && !Data.Carried && !Data.IsBound && Data.Action != ActionType.Sleep && _stage != LifeStage.Child)
            {
                float lh = SphericalMath.LocalSolarHour(_clock.State.HourOfDay, dir);
                bool isNight = lh < 5.7f || lh > 18.5f;
                if (isNight)
                {
                    bool leftFree = !HasUnreplacedMissingArm62() &&
                                    (_rig.Shield == null || !_rig.Shield.activeSelf) &&
                                    (_carryBasket == null || !_carryBasket.activeSelf) &&
                                    (_carryLogs == null || !_carryLogs.activeSelf);
                    if (leftFree)
                    {
                        int tier = NightLightTier68();
                        // Stage 70: not everyone carries a flashlight/light in crowds (~33% for flashlights, ~50% for torches/lamps)
                        if (tier == 3) want = (Data.Id % 3 == 0) ? 3 : 0;
                        else if (tier > 0) want = (Data.Id % 2 == 0) ? tier : 0;
                    }
                }
            }
            if (want != _nightLightShown68)
            {
                _nightLightShown68 = want;
                if (_rig.NightTorch68 != null) _rig.NightTorch68.SetActive(want == 1);
                if (_rig.NightLamp68 != null) _rig.NightLamp68.SetActive(want == 2);
                if (_rig.NightFlashlight68 != null) _rig.NightFlashlight68.SetActive(want == 3);
            }
            // Stage 69: hold the left arm raised forward (-38 + -52 = -90 deg X) so torches stand upright,
            // oil lanterns hang vertically by gravity, and flashlights point straight ahead!
            if (want > 0 && visible)
            {
                float sway = Mathf.Sin(Time.time * 2.2f + Data.Id) * 2.5f;
                var ua = _rig.Joints[CharacterRig.JUpperArmL];
                var la = _rig.Joints[CharacterRig.JLowerArmL];
                var ha = _rig.Joints[CharacterRig.JHandL];
                if (ua != null) ua.localRotation = Quaternion.Euler(-38f + sway, 0f, -6f);
                if (la != null) la.localRotation = Quaternion.Euler(-52f - sway * 0.6f, 0f, 0f);
                if (ha != null) ha.localRotation = Quaternion.identity;
            }
            bool wantLight = want > 0 && visible && camDist < 42f;
            if (wantLight)
            {
                if (_nightLight68 == null)
                {
                    var lgo = new GameObject("NightLight68");
                    lgo.transform.SetParent(transform, false);
                    _nightLight68 = lgo.AddComponent<Light>();
                    _nightLight68.type = LightType.Point;
                    _nightLight68.shadows = LightShadows.None;
                    _nightLight68.renderMode = LightRenderMode.Auto;
                }
                if (!_nightLight68.enabled) _nightLight68.enabled = true;
                if (want == 1)
                {
                    float flick = 0.88f + 0.16f * Mathf.Sin(Time.time * 13f + Data.Id * 1.7f) + 0.08f * Mathf.Sin(Time.time * 29f + Data.Id);
                    _nightLight68.color = new Color(1f, 0.58f, 0.22f);
                    _nightLight68.range = 5.5f;
                    _nightLight68.intensity = 1.35f * flick;
                    _nightLight68.transform.localPosition = new Vector3(-0.28f, 1.35f, 0.45f);
                }
                else if (want == 2)
                {
                    _nightLight68.color = new Color(1f, 0.80f, 0.42f);
                    _nightLight68.range = 7.0f;
                    _nightLight68.intensity = 1.65f;
                    _nightLight68.transform.localPosition = new Vector3(-0.28f, 1.15f, 0.55f);
                }
                else
                {
                    _nightLight68.color = new Color(0.86f, 0.94f, 1f);
                    _nightLight68.range = 8.5f;
                    _nightLight68.intensity = 1.85f;
                    _nightLight68.transform.localPosition = new Vector3(-0.18f, 1.18f, 1.15f);
                }
            }
            else if (_nightLight68 != null && _nightLight68.enabled)
            {
                _nightLight68.enabled = false;
            }
        }

        /// <summary>Stage 25: 0 = no metal (club / wooden spear), 1 = Bronze, 2 = Iron.</summary>
        public static int WeaponTierOf(VillageLife.Settlements.SettlementData s) =>
            VillageLife.Technologies.TechTree.Has(s, VillageLife.Technologies.TechId.Iron) ? 2 :
            VillageLife.Technologies.TechTree.Has(s, VillageLife.Technologies.TechId.Bronze) ? 1 : 0;

        /// <summary>Stage 25: the settlement's metal, cached and re-read every ~6 s (techs change rarely).</summary>
        int WeaponTier()
        {
            if (_weaponTier < 0 || Time.time >= _weaponCheckAt)
            {
                _weaponCheckAt = Time.time + 6f + (Data.Id % 13) * 0.25f;
                var root = GameRoot.Instance;
                var s = root != null && root.SettlementSystem != null ? root.SettlementSystem.GetSettlement(Data.SettlementId) : null;
                _weaponTier = WeaponTierOf(s);
            }
            return _weaponTier;
        }

        static bool IsSword(int tool) => tool == ToolShortSword || tool == ToolIronSword;

        /// <summary>Stage 25: the stone-age spear / club replaced by the village's metal weapon. Hunters (and every hunt) keep
        /// a spear with a bronze or iron head; with Bronze the other spear fighters get a bronze spear and the club fighters a
        /// short sword; with Iron everyone else fights with an iron sword and a shield. The god's body always gets the sword,
        /// matching its Slash / Smash strikes.</summary>
        int ArmWeapon(int tool, ActionType action)
        {
            if (tool != ToolSpear && tool != ToolClub) return tool;
            // Stage 82 (report 095918): once a settlement has unlocked firearms, NO villager equips medieval swords, spears, clubs, or shields!
            var root = GameRoot.Instance;
            var home = root != null && root.SettlementSystem != null ? root.SettlementSystem.GetSettlement(Data.SettlementId) : null;
            if (VillageLife.Combat.ModernWeapons76.HasFirearm(home)) return -1;
            int tier = WeaponTier();
            if (tier == 0) return tool;
            bool keepSpear = tool == ToolSpear && (action == ActionType.Hunt || !Data.Possessed && (Data.Profession == Profession.Hunter || tier == 1));
            if (keepSpear) return tier >= 2 ? ToolIronSpear : ToolBronzeSpear;
            return tier >= 2 ? ToolIronSword : ToolShortSword;
        }

        /// <summary>Plain standing / walking actions where the hands are free.</summary>
        static bool IdleLike(ActionType a) =>
            a == ActionType.Idle || a == ActionType.Wander || a == ActionType.MoveOrder || a == ActionType.Explore || a == ActionType.Flee;

        int ChooseTool(bool performing, bool moving, ActionType action)
        {
            var d = Data;
            if (action == ActionType.Hunt) return ToolSpear;
            // Stage 68 (report 225656): warriors on a warband campaign ALWAYS carry their weapon & shield even while marching!
            if (action == ActionType.Fight || d.CampaignId != 0 || d.Brawling || ArmedForFight) return UsesSpear() ? ToolSpear : ToolClub;
            if (action == ActionType.Herd) return ToolStaff;
            // Stage 33 (report «кожен поселенець має носити в руках свої інструменти»): the tool is carried on the way to the work too
            if (!performing && d.CarryAmount <= 0f && (action == ActionType.Work || action == ActionType.Build)) { int wt = WorkTool33(action); if (wt >= 0) return wt; }
            if (performing)
            {
                if (action == ActionType.Build) return BuildToolForEra46();
                if (action == ActionType.Work) return d.WorkType == ResourceType.Wood ? ToolAxe : d.WorkType == ResourceType.Stone ? ToolPick : d.WorkType == ResourceType.Fish ? (UsesFishingNet41() ? ToolFishingNet41 : ToolRod) : -1;
                if (action == ActionType.Study) return ToolScroll;
                if (!IdleLike(action)) return -1;
            }
            if (IdleLike(action) && d.CarryAmount <= 0f && !d.Possessed)
            {
                if (d.Profession == Profession.ClayDigger) return ToolShovel;
                if (d.Profession == Profession.Brickmaker) return ToolTrowel46;
                if (d.Profession == Profession.Glassmaker || d.Profession == Profession.Steelworker) return ToolWrench46;
                if (d.Profession == Profession.ConcreteWorker) return ToolModernTool46;
                if (d.Profession == Profession.Builder) return BuildToolForEra46();
                int pt = ProfessionTool33();
                if (pt >= 0) return pt;
            }
            if (_stage == LifeStage.Elder && _tLie < 0.5f && _tSit < 0.5f && _waveTimer <= 0f &&
                _carryShown != (int)ResourceType.Wood && _carryShown != (int)ResourceType.Fish) return ToolStick;
            return -1;
        }

        Vector3 HeadPoint() => transform.position + transform.up * HeadHeight();
        float HeadHeight() => _rig != null && _visual != null ? _rig.Height * _visual.localScale.y * 0.92f : 1.6f;

        // ---------- per frame ----------

        void Update()
        {
            if (Data == null || _rig == null) return;
            // Stage 68: clear stale Mounted67 flag on non-possessed villagers who are no longer moving or in an active warband campaign
            if (Data.Mounted67 && !Data.Possessed && Data.CampaignId == 0 && Data.Phase != ActionPhase.Moving)
                Data.Mounted67 = false;
            _stageTimer -= Time.deltaTime;
            if (_stageTimer <= 0f)
            {
                _stageTimer = 1f;
                UpdateInjuriesVisual62();
                var stage = _species.StageOf(Data.AgeYears);
                int era41 = CurrentEra41();
                if (stage != _stage || (era41 != _shownEra41 && _shownEra41 >= 0) || Data.RoyalTitle42 != _shownRoyalTitle42 || Data.Profession != _shownProf92)
                {
                    _shownProf92 = Data.Profession;
                    BuildModel();   // proportions, clothes, profession uniform, status attire, crown & hair
                }
                else if (_stage == LifeStage.Child || _stage == LifeStage.Teen) ApplyStageScale();
                if (_rig.Belly != null && _rig.Belly.activeSelf != Data.Pregnant) _rig.Belly.SetActive(Data.Pregnant);
                UpdateArmor41();
            }

            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (Data.InAirVehicle91)
            {
                SetRenderers(false);
                return;
            }
            if (Data.Carried)
            {
                if (_horseShown67) UpdateHorseMount67(false, false, dt);
                SetRenderers(true);
                Vector3 up = _planet.DirectionOf(CarryWorldPosition);
                Vector3 pos = Vector3.Lerp(transform.position, CarryWorldPosition, MathUtil.Damp(14f, dt));
                Vector3 fwd = SphericalMath.ProjectTangent(transform.forward, up, Vector3.forward);
                transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, up));
                _lastPos = pos;
                UpdateCarry(false);
                SetTool(-1);
                AnimateCarried(dt);
                return;
            }
            if (UpdateInfant(dt)) return;   // Stage 23: a baby on the shoulder of its mother

            Vector3 targetDir = Vector3.Slerp(Data.PreviousPosition, Data.Position, _clock.State.TickAlpha).normalized;
            if (_visualDir68.sqrMagnitude < 0.5f || SphericalMath.ArcDistance(_visualDir68, targetDir, _planet.Data.Radius) > 6f)
                _visualDir68 = targetDir;
            else
                _visualDir68 = Vector3.Slerp(_visualDir68, targetDir, MathUtil.Damp(20f, dt)).normalized;
            Vector3 dir = _visualDir68;
            float camDist = CameraTransform != null ? (CameraTransform.position - transform.position).magnitude : 0f;
            bool sleepingInside = Data.Action == ActionType.Sleep && Data.Phase == ActionPhase.Performing && Data.HomeBuildingId >= 0 &&
                                  !VillageLife.Buildings.HousePeek.ShowsSleeperInside(Data);   // look inside: shown on the bed
            bool visible = camDist < HideDistance && !sleepingInside;
            SetRenderers(visible);
            UpdateCaptiveProps(visible);   // prisoners of war: ropes (VillagerView.Captive)
            if (!visible)
            {
                if (_horseShown67) UpdateHorseMount67(false, false, dt);
                if (_nightLightShown68 != 0 || (_nightLight68 != null && _nightLight68.enabled)) UpdateNightLight68(dir, camDist, false);
                transform.position = _planet.ApproxSurfacePoint(dir);
                _lastPos = transform.position;
                return;
            }

            Vector3 p = Ground(dir, dt, camDist);
            Vector3 planar = Vector3.ProjectOnPlane(p - _lastPos, dir);
            _lastPos = p;
            bool moved = Data.Phase == ActionPhase.Moving && planar.sqrMagnitude > 1e-7f;
            // short hold so a frame without displacement does not restart the gait (feet stay planted only when really stopped)
            if (moved) _moveHold = 0.15f; else _moveHold -= dt;
            bool moving = Data.Phase == ActionPhase.Moving && _moveHold > 0f;
            Vector3 face;
            if (moved) face = planar.normalized;
            else if (moving) face = SphericalMath.ProjectTangent(transform.forward, dir, Vector3.forward);
            else if (Data.HasLookAt) face = SphericalMath.ProjectTangent(_planet.ApproxSurfacePoint(Data.LookAt) - p, dir, transform.forward);
            else face = SphericalMath.ProjectTangent(transform.forward, dir, Vector3.forward);
            if (TryGestureFace(p, dir, out var gface)) face = gface;   // Stage 12: a gesture turns to its target
            else if (TryFishingFace(p, dir, out var fface)) face = fface;   // anglers face the water
            if (VillageLife.Buildings.HousePeek.TryGetInsideSpot(Data, out var peekPos, out var peekFwd))
            {
                p = peekPos;                                              // lying on the sleeping place inside the opened house
                face = SphericalMath.ProjectTangent(peekFwd, dir, face);
            }
            else if (VillageLife.Buildings.BuildingView.TrySchoolSeat34(Data, out var seatPos, out var seatFwd))
            {
                p = seatPos;                                              // Stage 34: on a bench inside the school
                face = SphericalMath.ProjectTangent(seatFwd, dir, face);
            }
            else if (VillageLife.Buildings.BuildingView.TryGuardSpot34(Data, p, out var deckPos))
                p = deckPos;                                              // Stage 34: the sentry on the platform of the tower
            else if (_sit > 0.35f && TryCampLogSeat44(dir, ref p, ref face)) { }   // Stage 44: sit neatly ON the campfire log bench
            if (InDeepWater(dir, p)) { SwimFrame(dir, face, moving, dt, camDist); return; }   // Stage 24: swims at the surface
            transform.SetPositionAndRotation(p, Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face, dir), MathUtil.Damp(10f, dt)));

            bool performing = Data.Phase == ActionPhase.Performing;
            UpdateCarry(performing);
            UpdateMusicProp88(performing && Data.Action == ActionType.PlayMusic && visible, Time.time + Data.Id * 0.37f);
            UpdateLivingAnims89(performing, visible, Time.time + Data.Id * 0.41f);
            UpdateHorseMount67(visible && Data.Mounted67 && !InDeepWater(dir, p), moving, dt);
            if (camDist < AnimationDistance) Animate(moving, planar.magnitude, dt);
            UpdateNightLight68(dir, camDist, visible && !InDeepWater(dir, p));
        }

        Transform[] _horseLegs68;
        Transform _horseHead68;
        float _horsePhase68;
        float _horseGallop68;
        float _horsePitch68;

        Vector3 RiderLocalPosition68()
        {
            float sc = _visual != null ? _visual.localScale.y : 1f;
            float seatLocalY = (_rig != null ? (_rig.HipsRest.y - _rig.HipJointOffset - 0.05f) : 0.84f) * sc;
            return new Vector3(0f, 1.52f - seatLocalY + _horseGallop68, -0.04f);
        }

        /// <summary>Stage 68: spawns the REAL sculpted AnimalModels Horse (with animated legs!) beneath mounted villagers.</summary>
        void UpdateHorseMount67(bool show, bool moving, float dt)
        {
            if (show && _horseMount67 == null)
            {
                var root = new GameObject("RideHorse68");
                root.transform.SetParent(transform, false);
                int coat = Mathf.Abs(Data.Id) % 4;
                var parts = VillageLife.Animals.AnimalModels.Get(VillageLife.Animals.AnimalKind.Horse, coat, true);
                parts.Body.Spawn("Body", root.transform);
                if (parts.Head != null) _horseHead68 = parts.Head.Spawn("Head", root.transform, parts.HeadPivot, Quaternion.identity, Vector3.one).transform;
                if (parts.Tail != null) parts.Tail.Spawn("Tail", root.transform, parts.TailPivot, Quaternion.identity, Vector3.one);
                _horseLegs68 = new Transform[parts.LegPivots.Length];
                for (int i = 0; i < parts.LegPivots.Length; i++)
                {
                    var lm = (i >= 2 && parts.BackLeg != null) ? parts.BackLeg : parts.Leg;
                    _horseLegs68[i] = lm.Spawn("Leg" + i, root.transform, parts.LegPivots[i], Quaternion.identity, Vector3.one).transform;
                }
                // Compact sculpted leather saddle with front pommel, rear cantle, and stirrup straps on the horse's back
                var sb = new MeshBuilder();
                int leather = sb.Col(new Color(0.32f, 0.16f, 0.08f), 0.22f);
                int brass = sb.Col(new Color(0.84f, 0.66f, 0.24f), 0.55f);
                sb.Ellipsoid(new Vector3(0f, parts.BodyHeight + 0.26f, -0.04f), new Vector3(0.25f, 0.065f, 0.28f), 8, 5, leather);
                sb.Ellipsoid(new Vector3(0f, parts.BodyHeight + 0.31f, 0.16f), new Vector3(0.15f, 0.06f, 0.07f), 6, 4, brass);
                sb.Ellipsoid(new Vector3(0f, parts.BodyHeight + 0.32f, -0.24f), new Vector3(0.21f, 0.065f, 0.08f), 6, 4, leather);
                for (int s = -1; s <= 1; s += 2)
                {
                    sb.Box(new Vector3(s * 0.245f, parts.BodyHeight + 0.04f, 0.02f), new Vector3(0.025f, 0.38f, 0.05f), leather);
                    sb.Box(new Vector3(s * 0.255f, parts.BodyHeight - 0.15f, 0.02f), new Vector3(0.05f, 0.04f, 0.08f), brass);
                }
                sb.BuildSmooth("HorseSaddle68", 0.004f, 65f).Spawn("Saddle", root.transform);
                _horseMount67 = root;
            }
            if (_horseMount67 != null && _horseShown67 != show)
            {
                _horseShown67 = show;
                _horseMount67.SetActive(show);
            }
            if (show && _horseMount67 != null && _visual != null)
            {
                if (moving) _horsePhase68 += dt * 11f;
                _horseGallop68 = moving ? Mathf.Abs(Mathf.Sin(_horsePhase68)) * 0.06f : 0f;
                _horsePitch68 = moving ? Mathf.Sin(_horsePhase68) * 3.5f : 0f;
                _horseMount67.transform.localPosition = new Vector3(0f, _horseGallop68, 0f);
                _horseMount67.transform.localRotation = Quaternion.Euler(_horsePitch68, 0f, 0f);
                if (_horseLegs68 != null)
                {
                    for (int i = 0; i < _horseLegs68.Length; i++)
                    {
                        if (_horseLegs68[i] == null) continue;
                        float off = i < 2 ? 0f : Mathf.PI * 0.65f;
                        float swing = moving ? Mathf.Sin(_horsePhase68 + off + (i % 2) * 0.4f) * 36f : 0f;
                        _horseLegs68[i].localRotation = Quaternion.Euler(swing, 0f, 0f);
                    }
                }
                if (_horseHead68 != null)
                    _horseHead68.localRotation = Quaternion.Euler(moving ? Mathf.Sin(_horsePhase68) * 6f : Mathf.Sin(Time.time * 1.4f + Data.Id) * 2.5f, 0f, 0f);
                // Stage 68: Rider's pelvis rests squarely on top of the 1.52m saddle (also enforced inside ApplyPose!)
                _visual.localPosition = RiderLocalPosition68();
            }
            else if (!show && _visual != null && _visual.localPosition.y > 0.35f)
            {
                _horseGallop68 = 0f;
                _horsePitch68 = 0f;
                _visual.localPosition = Vector3.zero;
            }
        }

        void Animate(bool moving, float distance, float dt)
        {
            var d = Data;
            var r = _rig;
            float t = Time.time + d.Id * 0.37f;   // shared with VillagerSounds (chop/hammer impacts)
            bool performing = d.Phase == ActionPhase.Performing;
            var action = d.Action;
            bool elder = _stage == LifeStage.Elder;

            _moveBlend = Mathf.MoveTowards(_moveBlend, moving ? 1f : 0f, dt * 4f);
            bool runAction = action == ActionType.Flee || action == ActionType.Play || action == ActionType.Hunt || action == ActionType.Fight;
            _run = Mathf.MoveTowards(_run, moving && runAction ? 1f : 0f, dt * 3f);

            // stride: one gait cycle (two steps) per stride length; the cadence is capped at high time scales
            float scale = Mathf.Max(0.05f, _visual.lossyScale.y);
            float legLen = (r.UpperLegLength + r.LowerLegLength + r.AnkleHeight) * scale;
            float stride = legLen * Mathf.Lerp(elder ? 1.05f : 1.3f, 2.1f, _run);
            float maxRate = Mathf.Lerp(elder ? 6.5f : 8.5f, 13f, _run) * (d.Sick ? 0.8f : 1f);
            if (moving) _phase = Mathf.Repeat(_phase + Mathf.Min(distance / stride * Mathf.PI * 2f, maxRate * dt), Mathf.PI * 2f);
            else if (_moveBlend > 0f)
            {
                // stopping: the cycle no longer advances with time; the swing leg finishes its step into double
                // support (s = +-1) while the gait fades out, so the planted foot does not slide
                float target = _phase < Mathf.PI ? Mathf.PI * 0.5f : Mathf.PI * 1.5f;
                _phase = Mathf.MoveTowards(_phase, target, maxRate * dt * 0.5f);
            }

            ScanNeighbours(dt);
            BeginPose();
            if (performing) ActionPose(action, d.WorkType, t, dt);
            else StandPose(t, dt);
            if (_horseShown67)
            {
                // Stage 68: Proper seated riding posture! Thighs spread straddling the saddle, knees bent down outside the horse's barrel!
                _tSit = 0f;
                _tLie = 0f;
                _tHop = 0f;
                _tSpin = false;
                _poseTwistL = _poseTwistR = 0f;
                float rideBob = moving ? Mathf.Sin(_horsePhase68) * 3.5f : Mathf.Sin(t * 1.5f) * 1f;
                _pose[JHips] = new Vector3(4f + rideBob * 0.4f, 0f, 0f);
                Torso(_pose, 6f + rideBob * 0.5f, 3f, -3f, -4f);
                Leg(_pose, 0, -46f, 34f, 58f, -8f, -10f);
                Leg(_pose, 1, -46f, 34f, 58f, -8f, -10f);
                if (!performing || action != ActionType.Fight)
                {
                    Arm(_pose, 0, -38f + rideBob * 0.8f, 8f, -54f, -14f, 0f);
                    Arm(_pose, 1, -38f + rideBob * 0.8f, 8f, -54f, -14f, 0f);
                }
                BlendPose(0f);
            }
            else
            {
                if (_moveBlend > 0.001f)
                    GaitPose(_phase, _run, elder, action == ActionType.Play, _stage == LifeStage.Child && _run < 0.5f && d.Happiness > 40f && action != ActionType.Tame);
                BlendPose(_moveBlend);
            }
            // a new pose (action, idle variant, emotion, dance move) cross-fades slower than the per-frame follow
            if (_key != _poseKey) { if (_poseKey >= 0 && _moveBlend < 0.05f) _blendSlow = CrossfadeTime; _poseKey = _key; }

            int tool = ArmWeapon(ChooseTool(performing, moving, action), action);   // Stage 25: metal weapons by the village's techs
            if (tool < 0 && ArmedForFight && WeaponTier() > 0 && (IdleLike(action) || action == ActionType.Fight))
                tool = ArmWeapon(ToolClub, ActionType.Fight);   // Stage 25: the possessed body keeps its sword drawn in a fight
            UpdateLook(dt, moving, performing, action);
            Modifiers(t, performing, moving, tool);
            ApplyStage76Animations(t, dt, performing, moving, action);
            tool = CaptivePose(moving, t, tool);   // a bound prisoner sits with the hands tied behind the back
            tool = ApplyGesture(t, dt, tool);   // Stage 12: strikes, reactions, pranks, romance, miracles
            tool = ArmWeapon(tool, action);     // Stage 25: strike gestures ask for the club / spear
            // Stage 80: NEVER show medieval sword/shield/spear/club when a modern firearm is equipped!
            if (_firearmShown76 > 0) tool = -1;
            SetTool(tool);

            ApplyPose(dt, true, t);
            ApplyGestureOffset(dt);
            if (tool == ToolRod && r.RodLine != null) AimFishingLine(r);
        }

        /// <summary>Every ~1 s: nearest visible villager within NeighbourRadius; a newly met neighbour may get a wave.</summary>
        void ScanNeighbours(float dt)
        {
            if (_waveTimer > 0f) _waveTimer -= dt;
            _scanTimer -= dt;
            if (_scanTimer > 0f) return;
            // Stage 68: scale neighbour scan interval with population so 110+ villagers never cause frame drops!
            _scanTimer = (s_all.Count > 80 ? 2.8f : 1.1f) + (CharacterBuilder.Hash(Data.Id, 84) % 10) * 0.08f;
            VillagerView best = null;
            float bestSq = NeighbourRadius * NeighbourRadius;
            Vector3 p = transform.position;
            for (int i = 0; i < s_all.Count; i++)
            {
                var v = s_all[i];
                if (v == null || v == this || v.Data == null || !v.Data.Alive || v.Data.Carried || !v._renderersOn) continue;
                float sq = (v.transform.position - p).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = v; }
            }
            _near = best;
            if (best != null && best.Data.Id != _wavedId && bestSq > 2.5f)
            {
                _wavedId = best.Data.Id;
                bool free = Data.Phase != ActionPhase.Performing || IdleLike(Data.Action);
                if (free && !Data.Carried && Data.Need(NeedType.Safety) >= 25f && Data.Happiness >= 25f && Random.value < 0.55f) _waveTimer = 2.4f;
            }
        }

        /// <summary>Head target: the talking partner, else LookAt while standing, else a neighbour now and then.</summary>
        void UpdateLook(float dt, bool moving, bool performing, ActionType action)
        {
            var d = Data;
            bool allowed = !_tNoLook && !_tSpin && _tLie < 0.5f &&
                           (!performing || IdleLike(action) || action == ActionType.Socialize || action == ActionType.Heal ||
                            action == ActionType.Tame || action == ActionType.Hunt || action == ActionType.Herd ||
                            action == ActionType.Fight || action == ActionType.Play);
            bool has = false;
            Vector3 target = Vector3.zero;
            if (allowed)
            {
                if (d.PartnerId >= 0 && s_byId.TryGetValue(d.PartnerId, out var pv) && pv != null && pv != this &&
                    (pv.transform.position - transform.position).sqrMagnitude < 400f)
                {
                    target = pv.HeadPoint();
                    has = true;
                }
                else if (d.HasLookAt && !moving)
                {
                    target = _planet.ApproxSurfacePoint(d.LookAt) + transform.up * (HeadHeight() * 0.35f);
                    has = true;
                }
                else if (_near != null && (_waveTimer > 0f || Mathf.Sin(Time.time * 0.23f + d.Id) > 0.55f))
                {
                    target = _near.HeadPoint();
                    has = true;
                }
            }
            float yaw = 0f, pitch = 0f;
            if (has)
            {
                Vector3 l = transform.InverseTransformPoint(target);
                l.y -= HeadHeight();
                float h = Mathf.Sqrt(l.x * l.x + l.z * l.z);
                yaw = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg;
                if (h < 0.05f || Mathf.Abs(yaw) > 110f) has = false;
                else
                {
                    yaw = Mathf.Clamp(yaw, -70f, 70f);
                    pitch = Mathf.Clamp(-Mathf.Atan2(l.y, h) * Mathf.Rad2Deg, -25f, 35f);
                }
            }
            float k = MathUtil.Damp(5f, dt);
            _lookW = Mathf.Lerp(_lookW, has ? 1f : 0f, k);
            if (has)
            {
                _headYaw = Mathf.Lerp(_headYaw, yaw, k);
                _headPitch = Mathf.Lerp(_headPitch, pitch, k);
            }
        }

        /// <summary>Held up by the god: legs kick and dangle, arms flail, the body swings like a pendulum.</summary>
        void AnimateCarried(float dt)
        {
            float t = Time.time * 3f + Data.Id;
            BeginPose();
            for (int side = 0; side < 2; side++)
            {
                float ph = side == 0 ? 0f : Mathf.PI;
                Leg(_pose, side, -12f + Mathf.Sin(t + ph) * 28f, 4f, 28f + Mathf.Sin(t + ph + 1f) * 22f, 22f);
                Arm(_pose, side, -25f + Mathf.Sin(t * 1.3f + ph) * 25f, 72f + Mathf.Sin(t * 1.7f + ph) * 18f, -35f + Mathf.Sin(t * 2.1f) * 15f);
            }
            _pose[JSpine] = new Vector3(Mathf.Sin(t * 0.7f) * 6f, 0f, 0f);
            _pose[JHead] = new Vector3(-12f, Mathf.Sin(t * 0.9f) * 25f, 0f);
            _tMouth = 0.55f;
            BlendPose(0f);
            _moveBlend = 0f;
            ApplyPose(dt, false, t);
            _visual.localPosition = Vector3.zero;
            _visual.localRotation = Quaternion.Slerp(_visual.localRotation, Quaternion.Euler(Mathf.Sin(t * 0.7f) * 8f, 0f, Mathf.Cos(t * 0.5f) * 5f), MathUtil.Damp(10f, dt));
        }

        // ---------- poses (Euler degrees per joint; limbs: -X swings forward, knees +X, arm/leg roll + is outward) ----------

        void BeginPose()
        {
            for (int j = 0; j < JC; j++) { _pose[j] = Vector3.zero; _gait[j] = Vector3.zero; }
            _poseTwistL = _poseTwistR = 0f;
            _tLie = _tSit = _tHop = _tMouth = _tLid = _tSway = _tSpinAngle = 0f;
            _tSpin = _tNoLook = false;
            _key = 0;
        }

        /// <summary>side 0 = left, 1 = right. roll + raises the arm sideways, yaw + turns a raised arm outward.</summary>
        static void Arm(Vector3[] a, int side, float pitch, float roll, float elbow, float yaw = 0f, float wrist = 0f)
        {
            int o = side == 0 ? 0 : 4;
            float s = side == 0 ? -1f : 1f;
            a[CharacterRig.JUpperArmL + o] = new Vector3(pitch, yaw * s, roll * s);
            a[CharacterRig.JLowerArmL + o] = new Vector3(elbow, 0f, 0f);
            a[CharacterRig.JHandL + o] = new Vector3(wrist, 0f, 0f);
        }

        static void Shoulder(Vector3[] a, int side, float raise)
        {
            a[side == 0 ? CharacterRig.JShoulderL : CharacterRig.JShoulderR] = new Vector3(0f, 0f, (side == 0 ? -1f : 1f) * raise);
        }

        /// <summary>Thigh pitch (- forward), roll (+ outward), knee bend (+), ankle (+ toes down), yaw (+ toes outward).</summary>
        static void Leg(Vector3[] a, int side, float pitch, float roll, float knee, float ankle, float yaw = 0f)
        {
            int o = side == 0 ? 0 : 3;
            float s = side == 0 ? -1f : 1f;
            a[CharacterRig.JUpperLegL + o] = new Vector3(pitch, yaw * s, roll * s);
            a[CharacterRig.JLowerLegL + o] = new Vector3(knee, 0f, 0f);
            a[CharacterRig.JFootL + o] = new Vector3(ankle, 0f, 0f);
        }

        /// <summary>Leg with the sole kept level with the ground (ankle compensates thigh + knee).</summary>
        static void LegFlat(Vector3[] a, int side, float pitch, float roll, float knee, float yaw = 0f) =>
            Leg(a, side, pitch, roll, knee, -(pitch + knee), yaw);

        static void Torso(Vector3[] a, float spine, float chest, float neck, float head, float headYaw = 0f, float headRoll = 0f)
        {
            a[JSpine] = new Vector3(spine, 0f, 0f);
            a[JChest] = new Vector3(chest, 0f, 0f);
            a[JNeck] = new Vector3(neck, headYaw * 0.35f, 0f);
            a[JHead] = new Vector3(head, headYaw * 0.65f, headRoll);
        }

        /// <summary>Standing: breathing, slow weight shift between the legs, looking around.</summary>
        void IdlePose(float t, bool lookAround)
        {
            var a = _pose;
            float breath = Mathf.Sin(t * 1.7f);
            float shift = Mathf.Sin(t * 0.37f);
            float look = lookAround ? (Mathf.Sin(t * 0.31f) + 0.5f * Mathf.Sin(t * 0.83f + 1f)) * 24f : Mathf.Sin(t * 0.4f) * 6f;
            _tSway = shift * 0.016f;
            a[JHips] = new Vector3(0f, 0f, -shift * 2.5f);
            Torso(a, 1f + breath * 0.8f, -breath * 1.2f, 0f, Mathf.Sin(t * 0.53f) * 3f, look, -shift * 2f);
            a[JSpine].z = shift * 1.5f;
            for (int side = 0; side < 2; side++)
            {
                float sd = side == 0 ? 1f : -1f;
                Shoulder(a, side, 1f + breath * 1.2f);
                Arm(a, side, Mathf.Sin(t * 1.1f + side) * 2.5f, 6f, -9f - Mathf.Max(0f, breath) * 2f, 0f, 6f);
                LegFlat(a, side, -1f, 2f, 3f + Mathf.Max(0f, sd * shift) * 9f, 4f);
            }
        }

        /// <summary>Standing without a performing action: emotions first (fear, grief, waving, cheering), else the idle variant.</summary>
        void StandPose(float t, float dt)
        {
            var d = Data;
            _idleTimer -= dt;
            if (_idleTimer <= 0f)
            {
                _idleTimer = Random.Range(6f, 12f);
                int n = _stage == LifeStage.Child ? 9 : 7;
                int fav = 1 + CharacterBuilder.Hash(d.Id, 80) % 6;   // each villager has a favourite habit
                int v = Random.value < 0.35f ? fav : Random.Range(0, n);
                if (v == _idleVariant) v = (v + 1 + CharacterBuilder.Hash(d.Id, 81) % (n - 1)) % n;
                if (_stage == LifeStage.Elder && v == 3) v = 0;   // no big stretch for the old
                _idleVariant = v;
            }
            if (d.Need(NeedType.Safety) < 25f && d.Action != ActionType.Flee) { Cower(t); _key = 500; return; }
            if (d.Happiness < 25f) { Sad(t); _key = 501; return; }
            if (_waveTimer > 0f) { IdlePose(t, false); WaveArm(_pose, t); _key = 502; return; }
            if (d.Happiness > 85f && !d.Sick && Mathf.Repeat(t * 0.055f, 1f) < 0.15f) { Cheer(t); _key = 503; return; }
            _key = 510 + _idleVariant;
            IdleVariant(t, _idleVariant);
        }

        void IdleVariant(float t, int v)
        {
            var a = _pose;
            switch (v)
            {
                case 1:   // hands on hips
                    IdlePose(t, true);
                    for (int side = 0; side < 2; side++) Arm(a, side, 14f, 38f, -92f, -62f, 22f);
                    break;
                case 2:   // scratching the head, puzzled
                {
                    IdlePose(t, false);
                    float sc = Mathf.Sin(t * 14f);
                    Arm(a, 1, -148f, 38f, -118f + sc * 6f, -22f, -10f + sc * 10f);
                    a[JHead].z += 8f;
                    a[JHead].x -= 4f;
                    _tNoLook = true;
                    break;
                }
                case 3:   // stretching up on the toes with a yawn
                {
                    IdlePose(t, false);
                    float s = 0.5f - 0.5f * Mathf.Cos(t * 0.9f);
                    s *= s;
                    for (int side = 0; side < 2; side++)
                    {
                        Arm(a, side, Mathf.Lerp(-6f, -172f, s), Mathf.Lerp(6f, 14f, s), Mathf.Lerp(-10f, -6f, s), Mathf.Lerp(0f, -20f, s), 0f);
                        a[side == 0 ? CharacterRig.JFootL : CharacterRig.JFootR].x += 14f * s;   // heels rise
                    }
                    Torso(a, Mathf.Lerp(1f, -7f, s), Mathf.Lerp(0f, -6f, s), 0f, Mathf.Lerp(0f, -14f, s));
                    _tMouth = 0.6f * s * s;
                    _tLid = 0.5f * s;
                    _tNoLook = true;
                    break;
                }
                case 4:   // looking around, shading the eyes now and then
                {
                    IdlePose(t, true);
                    float look = Mathf.Sin(t * 0.55f) * 55f;
                    a[JNeck].y = look * 0.35f;
                    a[JHead].y = look * 0.65f;
                    a[JHead].x = -6f;
                    if (Mathf.Sin(t * 0.21f) > 0f) Arm(a, 1, -112f, 30f, -128f, -32f, 0f);
                    _tNoLook = true;
                    break;
                }
                case 5:   // arms crossed
                    IdlePose(t, true);
                    Arm(a, 0, -22f, 4f, -112f, -62f, 0f);
                    Arm(a, 1, -26f, 4f, -106f, -66f, 0f);
                    a[JHead].x -= 3f;
                    break;
                case 6:   // inspecting the hands
                    IdlePose(t, false);
                    for (int side = 0; side < 2; side++) Arm(a, side, -42f, 2f, -88f, -28f, Mathf.Sin(t * 1.4f + side) * 25f);
                    a[JHead].x = 26f;
                    a[JSpine].x += 5f;
                    _tNoLook = true;
                    break;
                case 7:   // child: spinning around with the arms out
                    IdlePose(t, false);
                    for (int side = 0; side < 2; side++) Arm(a, side, -8f, 82f, -8f);
                    _tSpin = true;
                    _tSpinAngle = SpinAngle(t * 1.6f);
                    _tMouth = 0.35f;
                    break;
                case 8:   // child: hopping from foot to foot
                {
                    float sn = Mathf.Sin(t * 5f);
                    _tHop = Mathf.Abs(sn) * 0.1f;
                    float alt = sn > 0f ? 1f : 0f;
                    LegFlat(a, 0, -10f - 30f * alt, 4f, 15f + 55f * alt);
                    LegFlat(a, 1, -10f - 30f * (1f - alt), 4f, 15f + 55f * (1f - alt));
                    for (int side = 0; side < 2; side++) Arm(a, side, -20f + Mathf.Sin(t * 5f + side * Mathf.PI) * 25f, 20f, -40f);
                    Torso(a, 2f, 0f, 0f, -4f);
                    _tMouth = 0.3f;
                    break;
                }
                default:
                    IdlePose(t, true);
                    break;
            }
        }

        /// <summary>Fear: crouched, arms over the head, trembling.</summary>
        void Cower(float t)
        {
            var a = _pose;
            float tr = Mathf.Sin(t * 38f) * 1.6f + Mathf.Sin(t * 23f);
            for (int side = 0; side < 2; side++)
            {
                LegFlat(a, side, -78f, 12f, 118f);
                Arm(a, side, -150f + tr, 22f, -115f - tr, -30f, 0f);
            }
            Torso(a, 30f + tr * 0.5f, 14f, 10f, 20f, Mathf.Sin(t * 0.9f) * 12f);
            a[JSpine].z = tr * 0.6f;
            _tMouth = 0.2f;
            _tLid = 0.4f;
            _tNoLook = true;
        }

        /// <summary>Grief: hunched, head bowed, sobbing with a hand over the eyes (pauses to stare at the ground).</summary>
        void Sad(float t)
        {
            var a = _pose;
            IdlePose(t, false);
            bool weep = Mathf.Repeat(t * 0.08f, 1f) < 0.65f;
            float sob = weep ? Mathf.Max(0f, Mathf.Sin(t * 7f)) * Mathf.Max(0f, Mathf.Sin(t * 0.9f)) : 0f;
            Torso(a, 14f + sob * 3f, 10f, 8f, 22f, Mathf.Sin(t * 0.3f) * 6f, 4f);
            for (int side = 0; side < 2; side++) Shoulder(a, side, 6f + sob * 5f);
            if (weep) Arm(a, 1, -58f, 10f, -132f, -40f, -18f);
            else Arm(a, 1, 2f, 4f, -6f);
            Arm(a, 0, 2f, 4f, -6f);
            _tMouth = sob * 0.25f;
            _tLid = 0.35f;
            _tNoLook = true;
        }

        /// <summary>Joy: fists pumping overhead with little hops.</summary>
        void Cheer(float t)
        {
            var a = _pose;
            IdlePose(t, false);
            float b = Mathf.Sin(t * 7f);
            _tHop = Mathf.Abs(b) * 0.08f;
            for (int side = 0; side < 2; side++)
            {
                float ph = Mathf.Sin(t * 7f + side * 0.6f);
                Arm(a, side, -165f + ph * 12f, 25f, -30f + ph * 20f, 0f, 0f);
                LegFlat(a, side, -6f - 8f * (1f - Mathf.Abs(b)), 4f, 10f + 16f * (1f - Mathf.Abs(b)));
            }
            Torso(a, -3f, -4f, 0f, -10f);
            _tMouth = 0.6f;
        }

        /// <summary>Right arm raised, hand waving side to side.</summary>
        static void WaveArm(Vector3[] a, float t)
        {
            float w = Mathf.Sin(t * 9f);
            Arm(a, 1, -150f, 30f + w * 14f, -40f + w * 12f, 0f, 0f);
        }

        /// <summary>Walk / run cycle: heel strike, knee flexion in swing, push-off, pelvis and shoulder counter-rotation, arm swing.</summary>
        void GaitPose(float p, float run, bool elder, bool play, bool skip)
        {
            var a = _gait;
            float A = Mathf.Lerp(elder ? 19f : 26f, 42f, run);
            float kneeSwing = Mathf.Lerp(elder ? 42f : 55f, 98f, run);
            float B = Mathf.Lerp(elder ? 14f : 22f, 46f, run);
            for (int side = 0; side < 2; side++)
            {
                float ph = p + (side == 0 ? 0f : Mathf.PI);
                float s = Mathf.Sin(ph), c = Mathf.Cos(ph);
                float thigh = -A * s;                                    // forward when s > 0 (heel strike at s = 1)
                float sw = Mathf.Max(0f, c);                             // swing phase: thigh travels forward
                float knee = 4f + kneeSwing * sw * sw * (3f - 2f * sw) + 10f * Mathf.Max(0f, -c) * Mathf.Max(0f, s);
                float foot = Mathf.Lerp(20f, 32f, run) * Mathf.Max(0f, -s) - 14f * (1f - 0.5f * run) * Mathf.Max(0f, s);
                if (skip) { knee += 22f * sw; thigh -= 10f * sw; }   // children skip with high knees
                Leg(a, side, thigh, 1.5f, knee, foot - (thigh + knee));
                // the arm swings with the opposite leg; the elbow bends more on the forward swing
                float armPitch = B * s;                                 // back while this side's leg is forward
                float fwd = Mathf.Max(0f, -s);
                Arm(a, side, armPitch, 7f, -(12f + Mathf.Lerp(6f, 72f, run) + 18f * fwd), 0f, 8f);
            }
            float s0 = Mathf.Sin(p);
            a[JHips] = new Vector3(Mathf.Lerp(2f, 8f, run), 6f * s0, 0f);
            float lean = Mathf.Lerp(3f, 12f, run) + (elder ? 6f : 0f);
            Torso(a, lean, 1f, -lean * 0.3f, -lean * 0.45f, 4f * s0);
            a[JChest].y = -9f * s0;
            if (play) { a[CharacterRig.JUpperArmL].x -= 50f * (1f - run * 0.3f); a[CharacterRig.JUpperArmR].x -= 50f * (1f - run * 0.3f); }
            float bounce = run * 0.035f * Mathf.Abs(Mathf.Sin(p * 2f)) + (play ? 0.06f * Mathf.Abs(Mathf.Sin(p)) : 0f) +
                           (skip ? 0.05f * Mathf.Abs(Mathf.Sin(p)) : 0f);
            _tHop = Mathf.Lerp(_tHop, bounce, _moveBlend);
        }

        void BlendPose(float m)
        {
            for (int j = 0; j < JC; j++) _ang[j] = m <= 0f ? _pose[j] : Vector3.Lerp(_pose[j], _gait[j], m);
            _poseTwistL *= 1f - m;
            _poseTwistR *= 1f - m;
            _tSit *= 1f - m;
            _tLie *= 1f - m;
            _tSway *= 1f - m;
        }

        /// <summary>Both knees on the ground, insteps down.</summary>
        static void Kneel(Vector3[] a, float roll)
        {
            for (int side = 0; side < 2; side++) Leg(a, side, -6f, roll, 102f, 70f);
        }

        /// <summary>Cross-legged: thighs forward and splayed, rolled outward so the shins fold in front of the body.</summary>
        void SitCrossLegged(Vector3[] a)
        {
            _tSit = 1f;
            for (int side = 0; side < 2; side++) Leg(a, side, -82f, 0f, 128f, 25f, 38f);
            _poseTwistL = -90f;
            _poseTwistR = 90f;
            a[JHips] = new Vector3(-4f, 0f, 0f);
        }

        void ActionPose(ActionType action, ResourceType work, float t, float dt)
        {
            var a = _pose;
            var d = Data;
            _key = 1000 + (int)action * 20;
            switch (action)
            {
                case ActionType.Sleep:   // on the side, knees drawn up, eyes closed, slow breathing
                {
                    _tLie = 1f;
                    _tLid = 1f;
                    float br = Mathf.Sin(t * 0.9f);
                    for (int side = 0; side < 2; side++)
                    {
                        Leg(a, side, -48f - side * 10f, 2f, 72f + side * 8f, 18f);
                        Arm(a, side, -50f + side * 12f, 4f, -75f, 0f, 15f);
                        Shoulder(a, side, 1.5f + br * 1.5f);
                    }
                    Torso(a, 14f + br * 1.5f, 6f + br * 1.5f, 6f, 8f, 0f, -12f);
                    _tMouth = 0.05f + 0.04f * br;
                    break;
                }
                case ActionType.Rest:
                {
                    int v = (int)((t / 25f + CharacterBuilder.Hash(d.Id, 82) % 3) % 3f);
                    _key += v;
                    RestPose(a, v, t);
                    break;
                }
                case ActionType.Study:   // cross-legged, reading an open scroll, glancing up to think
                {
                    SitCrossLegged(a);
                    bool think = Mathf.Repeat(t * 0.09f, 1f) < 0.2f;
                    if (think)
                    {
                        Torso(a, 8f, 4f, 2f, -8f, Mathf.Sin(t * 0.5f) * 12f, 6f);
                        Arm(a, 1, -30f, 4f, -70f, -18f, -10f);
                        Arm(a, 0, -50f, 10f, -128f, -40f, -10f);   // hand to the chin
                    }
                    else
                    {
                        Torso(a, 12f, 6f, 8f, 18f + Mathf.Sin(t * 0.7f) * 2f, Mathf.Sin(t * 1.6f) * 5f, Mathf.Sin(t * 0.25f) * 4f);
                        for (int side = 0; side < 2; side++) Arm(a, side, -38f, 4f, -78f + Mathf.Sin(t * 0.9f + side) * 3f, -18f, -10f);
                    }
                    _key += think ? 1 : 0;
                    _tNoLook = true;
                    break;
                }
                case ActionType.Eat:   // bite - chew rhythm, standing or sitting cross-legged
                {
                    bool sit = (d.Id & 1) == 1;
                    if (sit) { SitCrossLegged(a); Torso(a, 10f, 4f, 2f, 6f); _key += 1; }
                    else IdlePose(t, false);
                    float f = Mathf.Repeat(t / 3f, 1f);
                    float c = f < 0.3f ? Mathf.SmoothStep(0f, 1f, f / 0.3f) : f < 0.45f ? 1f : f < 0.62f ? 1f - Mathf.SmoothStep(0f, 1f, (f - 0.45f) / 0.17f) : 0f;
                    Arm(a, 1, Mathf.Lerp(-30f, -50f, c), 10f, Mathf.Lerp(-80f, -124f, c), Mathf.Lerp(-26f, -38f, c), -10f);
                    Arm(a, 0, sit ? -34f : -26f, 6f, -78f, -12f, 8f);
                    float bite = f > 0.3f && f < 0.45f ? Mathf.Sin((f - 0.3f) / 0.15f * Mathf.PI) : 0f;
                    a[JHead].x = Mathf.Lerp(8f, -2f, c) + bite * 6f;
                    _tMouth = bite > 0f ? 0.2f + 0.5f * bite : f >= 0.45f ? 0.12f + 0.22f * Mathf.Abs(Mathf.Sin(t * 9f)) : 0.02f;
                    _tNoLook = true;
                    break;
                }
                case ActionType.Drink:   // kneeling: scoop water, raise the cupped hands, sip
                {
                    if (VillageLife.Buildings.BuildingView.IsWellNode33(d.TargetNodeId)) { WellDrawPose33(a, t); break; }   // Stage 33: at a well
                    Kneel(a, 4f);
                    float f = Mathf.Repeat(t / 4f, 1f);
                    float c = f < 0.3f ? 0f : f < 0.5f ? Mathf.SmoothStep(0f, 1f, (f - 0.3f) / 0.2f) : f < 0.8f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (f - 0.8f) / 0.2f);
                    float scoop = c < 0.05f ? Mathf.Sin(t * 5f) * 8f : 0f;
                    Torso(a, Mathf.Lerp(55f, 28f, c), Mathf.Lerp(20f, 8f, c), Mathf.Lerp(6f, 8f, c), Mathf.Lerp(-6f, -12f, c));
                    for (int side = 0; side < 2; side++) Arm(a, side, Mathf.Lerp(-100f, -40f, c), -4f, Mathf.Lerp(-15f, -140f, c), -22f, 22f + scoop);
                    _tMouth = c > 0.9f ? 0.15f + 0.1f * Mathf.Abs(Mathf.Sin(t * 6f)) : 0f;
                    _tNoLook = true;
                    break;
                }
                case ActionType.Socialize:
                    SocializePose(a, t);
                    break;
                case ActionType.Play:   // bouncing and jumping with the arms up; children twirl now and then
                {
                    float h = Mathf.Abs(Mathf.Sin(t * 6f));
                    _tHop = h * 0.22f;
                    for (int side = 0; side < 2; side++)
                    {
                        LegFlat(a, side, -10f - 25f * h, 4f, 20f + 45f * h);
                        Arm(a, side, -150f + Mathf.Sin(t * 6f + side * Mathf.PI) * 30f, 25f, -20f);
                    }
                    Torso(a, 4f, 0f, 0f, -8f);
                    if (_stage == LifeStage.Child && (d.Id & 1) == 0) { _tSpin = true; _tSpinAngle = SpinAngle(t); }
                    _tMouth = 0.5f;
                    break;
                }
                case ActionType.Celebrate:
                    CelebratePose(a, t);
                    break;
                case ActionType.PlayMusic:
                    PlayMusicPose88(a, t);
                    break;
                default:
                    ActionPose2(action, work, t, dt);
                    break;
            }
        }

        /// <summary>Rest variants: 0 cross-legged, hands on the knees; 1 hugging the knees, rocking; 2 leaning back on the hands.</summary>
        void RestPose(Vector3[] a, int v, float t)
        {
            float breath = Mathf.Sin(t * 1.2f);
            _tSit = 1f;
            switch (v)
            {
                case 1:
                    for (int side = 0; side < 2; side++)
                    {
                        LegFlat(a, side, -105f, 7f, 140f);
                        Arm(a, side, -55f, -6f, -45f, -30f, 10f);
                    }
                    a[JHips] = new Vector3(-4f, 0f, 0f);
                    Torso(a, 22f + Mathf.Sin(t * 0.8f) * 3f + breath, 10f, 4f, 6f, Mathf.Sin(t * 0.2f) * 14f);
                    break;
                case 2:
                    for (int side = 0; side < 2; side++)
                    {
                        Leg(a, side, -70f + side * 4f, 5f, 8f + side * 30f, -20f);
                        Arm(a, side, 52f, 14f, -4f, 0f, -55f);
                    }
                    a[JHips] = new Vector3(-16f, 0f, 0f);
                    Torso(a, -8f + breath, -4f - breath, -4f, -12f + Mathf.Sin(t * 0.3f) * 4f, Mathf.Sin(t * 0.17f) * 20f);
                    _tLid = 0.25f;
                    break;
                default:
                    SitCrossLegged(a);
                    Torso(a, 8f + breath, 4f - breath, 2f, 8f + Mathf.Sin(t * 0.3f) * 4f, Mathf.Sin(t * 0.21f) * 18f);
                    for (int side = 0; side < 2; side++) Arm(a, side, -26f, 18f, -16f, 0f, 12f);
                    break;
            }
        }

        /// <summary>
        /// Conversation: partners share one turn clock (seeded by the lower Id) so one speaks while the other listens
        /// and nods; gesture and listening styles vary by Id; both laugh together now and then.
        /// </summary>
        void SocializePose(Vector3[] a, float t)
        {
            var d = Data;
            IdlePose(t, false);
            int partner = d.PartnerId;
            int lo = partner >= 0 ? Mathf.Min(d.Id, partner) : d.Id;
            float conv = Time.time * 0.55f + (CharacterBuilder.Hash(lo, 85) % 100) * 0.13f;
            bool first = partner < 0 || d.Id == lo;
            bool speaking = (Mathf.Sin(conv) + 0.3f * Mathf.Sin(conv * 2.3f) > 0f) == first;
            bool laugh = Mathf.Repeat(conv * 0.37f, 1f) < 0.09f;
            // Stage 88: Richer, immediately readable social interactions (Clap for nearby musician, Warm Hug for spouses/lovers, Animated Debate when stressed!)
            if (IsMusicianNearby88())
            {
                float cl = 0.5f + 0.5f * Mathf.Sin(t * 9.5f);
                float bob = Mathf.Abs(Mathf.Sin(t * 4.75f));
                _tHop = bob * 0.05f;
                for (int side = 0; side < 2; side++)
                {
                    LegFlat(a, side, -6f - 8f * (1f - bob), 5f, 10f + 16f * (1f - bob));
                    Arm(a, side, -74f, Mathf.Lerp(26f, -14f, cl), -44f, Mathf.Lerp(8f, -42f, cl), 0f);
                }
                Torso(a, 2f, 0f, 0f, -4f + Mathf.Sin(t * 2.4f) * 5f, 0f, Mathf.Sin(t * 2.4f) * 6f);
                _tMouth = 0.42f;
                _key += 12;
                return;
            }
            bool closeBond = partner >= 0 && (partner == d.SpouseId || partner == d.LoverId);
            if (closeBond && Mathf.Repeat(conv * 0.28f, 1f) < 0.18f)
            {
                // Warm embrace / hug lean
                float hug = Mathf.Sin(Mathf.Repeat(conv * 0.28f, 1f) / 0.18f * Mathf.PI);
                Torso(a, 14f * hug, 6f * hug, 0f, 4f * hug, 0f, 6f * hug);
                for (int side = 0; side < 2; side++)
                    Arm(a, side, Mathf.Lerp(-20f, -78f, hug), Mathf.Lerp(12f, 36f, hug), Mathf.Lerp(-20f, -68f, hug), Mathf.Lerp(0f, -38f, hug), 0f);
                _tMouth = 0.32f;
                _key += 11;
                return;
            }
            if (d.Happiness < 38f || d.ConflictTension64 > 40f)
            {
                // Animated debate / argument: emphatic double-hand gestures & head shakes
                float jab = Mathf.Sin(t * 5.8f);
                Torso(a, 10f, 4f, 0f, -4f, Mathf.Sin(t * 7.2f) * 16f, jab * 5f);
                Arm(a, 1, -72f + jab * 28f, 20f, -36f + jab * 22f, -10f, 0f);
                Arm(a, 0, -64f - jab * 24f, 22f, -42f - jab * 18f, -10f, 0f);
                _tMouth = 0.55f * Mathf.Abs(jab);
                _key += 10;
                return;
            }
            int style = CharacterBuilder.Hash(d.Id, 31) % 3;
            if (laugh)
            {
                float l = Mathf.Abs(Mathf.Sin(t * 14f));
                Torso(a, 4f + l * 3f, -6f, -4f, -14f + l * 6f, 0f, Mathf.Sin(t * 1.7f) * 6f);
                for (int side = 0; side < 2; side++) Shoulder(a, side, 3f + l * 4f);
                if (style == 1) Arm(a, 0, -20f, -6f, -85f, -45f, 10f);   // hand on the belly
                _tMouth = 0.45f + 0.25f * l;
                _key += 9;
                return;
            }
            if (speaking)
            {
                switch (style)
                {
                    case 0:   // one expressive hand
                        Arm(a, 1, -26f + Mathf.Sin(t * 3f) * 22f, 10f, -48f + Mathf.Sin(t * 2.6f) * 20f, -10f, -8f);
                        Arm(a, 0, -10f + Mathf.Sin(t * 2.3f) * 8f, 6f, -20f - Mathf.Max(0f, Mathf.Sin(t * 1.9f)) * 25f);
                        break;
                    case 1:   // both palms open
                        for (int side = 0; side < 2; side++)
                            Arm(a, side, -30f + Mathf.Sin(t * 2.4f + side * 1.7f) * 14f, 14f, -62f + Mathf.Sin(t * 3.1f + side) * 16f, 18f, -20f);
                        break;
                    default:   // pointing, other hand on the hip
                        Arm(a, 1, -60f + Mathf.Sin(t * 1.5f) * 12f, 8f, -20f + Mathf.Sin(t * 3.7f) * 8f, -8f, -10f);
                        Arm(a, 0, 14f, 38f, -92f, -62f, 22f);
                        break;
                }
                a[JHead].x = Mathf.Sin(t * 2f) * 5f;
                a[JHead].z = Mathf.Sin(t * 0.7f) * 6f;
                _tMouth = Mathf.Abs(Mathf.Sin(t * 12f)) * (0.5f + 0.4f * Mathf.Sin(t * 3.3f));
                _key += 1 + style;
            }
            else
            {
                switch (style)
                {
                    case 0: Arm(a, 0, -22f, 4f, -112f, -62f, 0f); Arm(a, 1, -26f, 4f, -106f, -66f, 0f); break;   // arms crossed
                    case 1: for (int side = 0; side < 2; side++) Arm(a, side, 22f, 6f, -30f, 0f, 0f); break;      // hands behind the back
                }
                float nod = Mathf.Max(0f, Mathf.Sin(t * 2.6f)) * (Mathf.Sin(t * 0.7f) > 0f ? 1f : 0.2f);
                a[JHead].x = 4f + nod * 8f;
                a[JHead].z = 6f;
                _tMouth = 0f;
                _key += 5 + style;
            }
        }

        /// <summary>Dance: clap, spin, jump and overhead arm waves, cycling every 4 s (order offset per villager).</summary>
        void CelebratePose(Vector3[] a, float t)
        {
            int move = ((int)(t * 0.25f) + CharacterBuilder.Hash(Data.Id, 86)) % 4;
            _key += move;
            float beat = Mathf.Sin(t * 5f), h = Mathf.Abs(beat);
            _tMouth = 0.45f;
            switch (move)
            {
                case 0:   // clapping to the beat with knee bounces
                {
                    float cl = 0.5f + 0.5f * Mathf.Sin(t * 10f);   // 1 = hands together
                    _tHop = h * 0.05f;
                    for (int side = 0; side < 2; side++)
                    {
                        LegFlat(a, side, -6f - 10f * (1f - h), 5f, 10f + 22f * (1f - h));
                        Arm(a, side, -72f, Mathf.Lerp(28f, -12f, cl), -42f, Mathf.Lerp(10f, -40f, cl), 0f);
                    }
                    Torso(a, 2f + h * 3f, 0f, 0f, -4f + Mathf.Sin(t * 2.5f) * 5f, 0f, Mathf.Sin(t * 2.5f) * 6f);
                    break;
                }
                case 1:   // spin with the arms out
                {
                    float wf = Mathf.Repeat(t * 0.25f, 1f);
                    _tSpin = true;
                    _tSpinAngle = wf < 0.6f ? Mathf.SmoothStep(0f, 720f, wf / 0.6f) : 0f;
                    for (int side = 0; side < 2; side++)
                    {
                        LegFlat(a, side, -8f, 6f, 14f + 10f * h);
                        Arm(a, side, -20f, 85f + beat * 6f, -10f, 0f, 0f);
                    }
                    Torso(a, -2f, -2f, 0f, -8f);
                    break;
                }
                case 2:   // jumps, arms flung up at the top
                {
                    float jh = Mathf.Max(0f, Mathf.Sin(t * 4f));
                    _tHop = jh * 0.3f;
                    for (int side = 0; side < 2; side++)
                    {
                        LegFlat(a, side, -10f - 30f * jh, 4f, 20f + 50f * jh);
                        Arm(a, side, Mathf.Lerp(-40f, -165f, jh), 30f, -20f);
                    }
                    Torso(a, 6f - jh * 10f, 0f, 0f, -6f - jh * 6f);
                    _tMouth = 0.4f + 0.3f * jh;
                    break;
                }
                default:   // swaying hips, arms waving overhead
                {
                    float sw = Mathf.Sin(t * 2.5f);
                    _tHop = h * 0.12f;
                    _tSway = sw * 0.04f;
                    a[JHips] = new Vector3(0f, sw * 10f, sw * 5f);
                    for (int side = 0; side < 2; side++)
                    {
                        float sd = side == 0 ? 1f : -1f;
                        LegFlat(a, side, -8f - 12f * (1f - h), 5f, 12f + 22f * (1f - h));
                        Arm(a, side, -158f + sd * beat * 25f, 30f, -22f + Mathf.Sin(t * 10f + side) * 12f, 0f, 10f);
                    }
                    Torso(a, -4f, -4f, 0f, sw * 6f - 6f, 0f, sw * 8f);
                    break;
                }
            }
        }

        void ActionPose2(ActionType action, ResourceType work, float t, float dt)
        {
            var a = _pose;
            var d = Data;
            switch (action)
            {
                case ActionType.Heal:   // kneeling, hands circling over the patient, now and then a palm on the forehead
                {
                    Kneel(a, 6f);
                    float w = Mathf.Sin(t * 2f);
                    bool touch = Mathf.Repeat(t * 0.12f, 1f) < 0.25f;
                    Torso(a, 18f + w * 2f, 8f, 8f, 22f, Mathf.Sin(t * 0.4f) * 8f);
                    if (touch)
                    {
                        Arm(a, 1, -70f, 6f, -12f, -14f, -30f);
                        Arm(a, 0, -40f, 8f, -60f, -20f, 0f);
                        _key += 1;
                    }
                    else
                        for (int side = 0; side < 2; side++)
                        {
                            float ph = t * 1.6f + side * Mathf.PI;
                            Arm(a, side, -66f + Mathf.Sin(ph) * 10f, 8f + Mathf.Cos(ph) * 8f, -18f + Mathf.Cos(ph) * 8f, -12f, -16f + Mathf.Sin(ph * 2f) * 6f);
                        }
                    _tMouth = 0.08f * Mathf.Abs(Mathf.Sin(t * 5f));
                    break;
                }
                case ActionType.Build:   // hammering (VillagerSounds: impact at the peak of Sin(t * 6)), kneeling or standing at a wall
                {
                    float u = Mathf.Max(0f, Mathf.Sin(t * 6f));
                    bool standing = (((int)(t * 0.125f) + CharacterBuilder.Hash(d.Id, 87)) & 1) == 1;
                    if (standing)
                    {
                        for (int side = 0; side < 2; side++) LegFlat(a, side, -4f, 8f, 8f + u * 4f);
                        Torso(a, 6f + u * 4f, 2f, 0f, 4f);
                        Arm(a, 1, Mathf.Lerp(-150f, -82f, u), 14f, Mathf.Lerp(-90f, -30f, u), -10f, Mathf.Lerp(-25f, 10f, u));
                        Arm(a, 0, -80f, 4f, -30f, -20f, 0f);   // holds the plank against the frame
                        _key += 1;
                    }
                    else
                    {
                        LegFlat(a, 0, -82f, 6f, 104f);
                        Leg(a, 1, -4f, 6f, 100f, 70f);
                        Torso(a, 24f, 10f, 4f, 14f);
                        Arm(a, 1, Mathf.Lerp(-108f, -48f, u), 8f, Mathf.Lerp(-82f, -24f, u), -10f, Mathf.Lerp(-28f, 12f, u));
                        Arm(a, 0, -46f, 4f, -38f, -26f, 0f);
                    }
                    _tNoLook = true;
                    break;
                }
                case ActionType.Work:
                    WorkPose(a, work, t);
                    _key += 1 + (int)work;
                    _tNoLook = true;
                    break;
                case ActionType.Tame:   // crouched low, one hand reaching out very slowly, calm
                {
                    float reach = 0.5f + 0.5f * Mathf.Sin(t * 0.45f);
                    float br = Mathf.Sin(t * 1.1f);
                    LegFlat(a, 0, -72f, 9f, 108f);
                    LegFlat(a, 1, -82f, 9f, 118f);
                    Torso(a, 28f + br, 10f, -6f, -8f + Mathf.Sin(t * 0.3f) * 3f, 0f, 6f);
                    Arm(a, 1, Mathf.Lerp(-55f, -80f, reach), 6f, Mathf.Lerp(-35f, -8f, reach), -6f, Mathf.Lerp(10f, -20f, reach));
                    Arm(a, 0, -40f, 10f, -40f, -10f, 10f);   // resting on the knee
                    _tMouth = 0.04f;
                    _tLid = 0.15f;
                    break;
                }
                case ActionType.Hunt:   // stalk and aim, then a lunging spear thrust / throw
                {
                    float f = Mathf.Repeat(t / 3.2f, 1f);
                    float u = f < 0.55f ? 0f : f < 0.66f ? Mathf.SmoothStep(0f, 1f, (f - 0.55f) / 0.11f) : 1f - Mathf.SmoothStep(0f, 1f, (f - 0.66f) / 0.34f);
                    float stalk = Mathf.Sin(t * 1.3f);
                    LegFlat(a, 0, -35f - u * 15f, 8f, 45f + u * 25f);
                    LegFlat(a, 1, 12f + u * 10f, 8f, 30f - u * 10f);
                    a[JHips] = new Vector3(u * 6f, -14f + u * 16f, 0f);
                    Torso(a, 18f + u * 14f + stalk, 8f, -6f, -10f - u * 4f, 0f);
                    a[JChest].y = 12f - u * 22f;
                    Arm(a, 1, Mathf.Lerp(25f, -75f, u), Mathf.Lerp(12f, 8f, u), Mathf.Lerp(-55f, -5f, u), -8f, Mathf.Lerp(30f, 70f, u));
                    Arm(a, 0, Mathf.Lerp(-80f, -30f, u), 6f, Mathf.Lerp(-10f, -40f, u), -6f, 0f);   // the free hand aims, then swings back
                    _tMouth = u * 0.5f;
                    break;
                }
                case ActionType.Herd:   // leaning on the crook, now and then raising it to steer the flock
                {
                    IdlePose(t, true);
                    float g = Mathf.Repeat(t / 9f, 1f);
                    float raise = g < 0.66f ? 0f : Mathf.Sin((g - 0.66f) / 0.34f * Mathf.PI);
                    Arm(a, 1, Mathf.Lerp(-32f, -115f, raise), Mathf.Lerp(10f, 30f, raise) + Mathf.Sin(t * 4f) * 10f * raise, Mathf.Lerp(-24f, -20f, raise), -6f, 0f);
                    Arm(a, 0, -20f - raise * 30f + Mathf.Sin(t * 1.3f) * 20f * raise, 12f + raise * 25f, -30f, 0f, 0f);
                    _tMouth = raise * 0.3f;   // calls / whistles to the animals
                    break;
                }
                case ActionType.Fight:
                    FightPose(a, t);
                    break;
                case ActionType.Pray:   // kneeling, hands together, head bowed, rocking; arms raised to the sky now and then
                {
                    Kneel(a, 4f);
                    float g = Mathf.Repeat(t / 12f + (CharacterBuilder.Hash(d.Id, 88) % 100) * 0.01f, 1f);
                    float up = g < 0.72f ? 0f : Mathf.Sin((g - 0.72f) / 0.28f * Mathf.PI);
                    float rock = Mathf.Sin(t * 1.1f) * 4f * (1f - up);
                    Torso(a, Mathf.Lerp(10f + rock, -6f, up), Mathf.Lerp(6f, -8f, up), Mathf.Lerp(10f, -10f, up), Mathf.Lerp(22f, -22f, up));
                    for (int side = 0; side < 2; side++)
                        Arm(a, side, Mathf.Lerp(-28f, -165f, up), Mathf.Lerp(-10f, 28f, up), Mathf.Lerp(-108f, -18f, up), Mathf.Lerp(-42f, 0f, up), Mathf.Lerp(22f, 10f, up));
                    _tLid = Mathf.Lerp(0.85f, 0.3f, up);
                    _tMouth = up > 0.3f ? 0.3f : Mathf.Sin(t * 0.5f) > 0f ? 0.12f * Mathf.Abs(Mathf.Sin(t * 7f)) : 0f;   // murmured prayer
                    _tNoLook = true;
                    break;
                }
                default:   // Idle, Wander, MoveOrder, Explore, Flee while standing
                    StandPose(t, dt);
                    break;
            }
        }

        /// <summary>Combat stance with guard; strikes every 2.4 s (spear thrust or overhead club blow, Stage 25: sword slashes) and side dodges.</summary>
        /// <summary>Stage 12: a boxer's stance with clear jab / cross / hook / duck cycles (or spear thrusts and club blows).</summary>
        void FightPose(Vector3[] a, float t)
        {
            const float cycle = 1.5f;
            float f = Mathf.Repeat(t / cycle, 1f);
            int move = ((int)(t / cycle) + Data.Id) % 4;
            float cock = f < 0.2f ? Mathf.SmoothStep(0f, 1f, f / 0.2f) : f < 0.32f ? 1f - (f - 0.2f) / 0.12f : 0f;
            float s = f < 0.2f ? 0f : f < 0.32f ? Mathf.SmoothStep(0f, 1f, (f - 0.2f) / 0.12f) : f < 0.62f ? 1f - Mathf.SmoothStep(0f, 1f, (f - 0.32f) / 0.3f) : 0f;
            float bob = Mathf.Sin(t * 7f);
            LegFlat(a, 0, -20f - (move == 3 ? 0f : 12f * s), 12f, 28f + bob * 5f + (move == 3 ? 40f * s : 10f * s));
            LegFlat(a, 1, 10f + 6f * s, 12f, 22f + bob * 5f + (move == 3 ? 40f * s : 0f));
            a[JHips] = new Vector3(2f, -12f, 0f);
            Torso(a, 10f + bob * 1.5f, 4f, -6f, -6f);
            Arm(a, 0, -64f + bob * 3f, 12f, -104f, -26f, 0f);
            Arm(a, 1, -52f + bob * 3f, 14f, -116f, -22f, 0f);
            _tHop = Mathf.Max(0f, bob) * 0.025f;
            // Stage 25: the weapon actually held (metal by the village's techs); a sword slashes instead of punching
            int weapon = ArmWeapon(UsesSpear() ? ToolSpear : ToolClub, ActionType.Fight);
            bool sword = IsSword(weapon);
            bool spear = !sword && UsesSpear();
            switch (move)
            {
                case 0:   // jab (left) or spear thrust
                    if (spear) Arm(a, 1, Mathf.Lerp(Mathf.Lerp(10f, 28f, cock), -80f, s), 10f, Mathf.Lerp(-60f, -4f, s), -8f, Mathf.Lerp(34f, 70f, s));
                    else if (sword)   // Stage 25: forehand diagonal slash
                        Arm(a, 1, Mathf.Lerp(Mathf.Lerp(-52f, -142f, cock), -52f, s), Mathf.Lerp(Mathf.Lerp(14f, 76f, cock), -16f, s),
                            Mathf.Lerp(-116f, -12f, Mathf.Max(cock, s)), Mathf.Lerp(30f, -20f, s));
                    else Arm(a, 0, Mathf.Lerp(-64f, -92f, s), Mathf.Lerp(12f, 4f, s), Mathf.Lerp(-104f, -6f, s), -6f);
                    a[JChest].y = sword ? 26f * cock - 32f * s : -18f * s;
                    break;
                case 1:   // cross (right) or club blow (Stage 25: an overhead cut with a sword)
                    if (spear || sword) Arm(a, 1, Mathf.Lerp(Mathf.Lerp(-52f, -168f, cock), -36f, s), 14f, Mathf.Lerp(-80f, -10f, s), -10f);
                    else Arm(a, 1, Mathf.Lerp(Mathf.Lerp(-52f, -28f, cock), -94f, s), Mathf.Lerp(14f, 4f, s), Mathf.Lerp(Mathf.Lerp(-116f, -138f, cock), -4f, s), -6f);
                    a[JChest].y = 12f * cock - 28f * s;
                    a[JSpine].x += 12f * s;
                    break;
                case 2:   // hook
                    if (sword)   // Stage 25: backhand slash with the sword
                    {
                        Arm(a, 1, Mathf.Lerp(Mathf.Lerp(-52f, -120f, cock), -60f, s), Mathf.Lerp(Mathf.Lerp(14f, -40f, cock), 50f, s),
                            Mathf.Lerp(-116f, -24f, Mathf.Max(cock, s)), Mathf.Lerp(-20f, 30f, s));
                        a[JChest].y = -22f * cock + 30f * s;
                        break;
                    }
                    Arm(a, 0, Mathf.Lerp(-64f, -86f, Mathf.Max(cock, s)), Mathf.Lerp(Mathf.Lerp(12f, 60f, cock), -4f, s), -94f, Mathf.Lerp(-26f, 10f, s));
                    a[JChest].y = -14f * cock + 32f * s;
                    break;
                default:  // duck under a blow
                    a[JSpine].x += 26f * s;
                    a[JSpine].z = ((Data.Id & 1) == 0 ? 1f : -1f) * 14f * s;
                    _tSway = ((Data.Id & 1) == 0 ? 1f : -1f) * 0.25f * s;
                    break;
            }
            _tMouth = s * 0.6f;
        }

        void WorkPose(Vector3[] a, ResourceType work, float t)
        {
            switch (work)
            {
                case ResourceType.Stone:  // Stage 14: breaking stone with the hammer, the same swing
                case ResourceType.Wood:   // two-handed axe chop
                {
                    float u = Mathf.Max(0f, Mathf.Sin(t * 5f));   // VillagerSounds: chop impact at the sin peak
                    for (int side = 0; side < 2; side++)
                    {
                        Arm(a, side, Mathf.Lerp(-168f, -72f, u), -12f, Mathf.Lerp(-45f, -6f, u), -8f, Mathf.Lerp(-20f, 10f, u));
                        LegFlat(a, side, -Mathf.Lerp(6f, 18f, u) * 0.4f, 8f, Mathf.Lerp(6f, 18f, u));
                    }
                    Torso(a, Mathf.Lerp(-6f, 22f, u), Mathf.Lerp(-6f, 10f, u), 0f, Mathf.Lerp(-8f, 12f, u));
                    break;
                }
                case ResourceType.Berries:   // crouched, picking with one hand, basket in the other
                {
                    float s6 = Mathf.Sin(t * 6f);
                    for (int side = 0; side < 2; side++) LegFlat(a, side, -80f, 10f, 115f);
                    Torso(a, 30f, 10f, 6f, 18f, Mathf.Sin(t * 0.8f) * 10f);
                    Arm(a, 1, -62f + s6 * 15f, 8f, -25f - Mathf.Max(0f, s6) * 30f, -10f, -10f);
                    Arm(a, 0, -30f, 12f, -40f, -6f);
                    break;
                }
                case ResourceType.Fish:   // Stage 41 + 71 (report 151028): full 4-phase rod casting & fish reeling animation + wading group net haul!
                {
                    if (UsesFishingNet41())
                    {
                        // Wading net-haul cycle: stride knee-deep, sweep wide net through water, heave catch up!
                        float cyc = (t * 0.32f) % 1f;
                        float haul = cyc < 0.65f ? Mathf.Sin(cyc / 0.65f * Mathf.PI) : 0f;
                        float lift = cyc >= 0.65f ? Mathf.Sin((cyc - 0.65f) / 0.35f * Mathf.PI) : 0f;
                        float sweep = Mathf.Sin(t * 2.4f);
                        for (int side = 0; side < 2; side++) LegFlat(a, side, side == 0 ? -16f : 12f, 10f, 18f + haul * 10f);
                        Torso(a, 18f + haul * 16f - lift * 14f, 6f + haul * 8f, 2f, 8f, sweep * 16f);
                        Arm(a, 1, -58f - haul * 28f - lift * 36f, 10f + sweep * 14f, -24f + haul * 14f - lift * 22f, -12f + sweep * 14f, 10f);
                        Arm(a, 0, -52f - haul * 24f - lift * 32f, -6f, -34f + haul * 12f - lift * 18f, -20f + sweep * 12f, 0f);
                        if (_carryFish != null && lift > 0.45f) _carryFish.SetActive(true);
                    }
                    else
                    {
                        // 4-phase rod fishing: 0..0.16 cast back & whip forward -> 0.16..0.64 wait -> 0.64..0.84 bite & tug -> 0.84..1.00 reel fish out!
                        float cyc = (t * 0.22f) % 1f;
                        IdlePose(t, false);
                        if (cyc < 0.08f) // wind up rod overhead
                        {
                            float k = cyc / 0.08f;
                            Arm(a, 1, Mathf.Lerp(-44f, -132f, k), 8f, Mathf.Lerp(-46f, -18f, k), -10f, 8f);
                            Arm(a, 0, Mathf.Lerp(-34f, -68f, k), -6f, -52f, -24f, 0f);
                            Torso(a, -8f * k, -4f * k, 2f, 8f);
                        }
                        else if (cyc < 0.16f) // whip forward to cast line into water
                        {
                            float k = (cyc - 0.08f) / 0.08f;
                            Arm(a, 1, Mathf.Lerp(-132f, -34f, k), 6f, Mathf.Lerp(-18f, -28f, k), -12f, 6f);
                            Arm(a, 0, Mathf.Lerp(-68f, -32f, k), -6f, -56f, -26f, 0f);
                            Torso(a, Mathf.Lerp(-8f, 12f, k), 4f * k, 4f, 12f);
                        }
                        else if (cyc < 0.64f) // steady waiting with subtle water bob
                        {
                            float bob = Mathf.Sin(t * 1.8f);
                            Arm(a, 1, -44f + bob * 4f, 4f, -44f + bob * 3f, -12f, 6f);
                            Arm(a, 0, -34f, -6f, -58f, -28f, 0f);
                            Torso(a, 5f + bob * 1.5f, 2f, 3f, 10f);
                        }
                        else if (cyc < 0.84f) // bite! rhythmic tugging & leaning back
                        {
                            float tug = Mathf.Sin((cyc - 0.64f) * 40f);
                            Arm(a, 1, -78f + tug * 22f, 8f, -36f + tug * 12f, -14f, 10f);
                            Arm(a, 0, -56f + tug * 14f, -8f, -54f, -26f, 0f);
                            Torso(a, -10f + tug * 5f, -4f, 2f, 6f);
                        }
                        else // landing the caught fish!
                        {
                            float k = (cyc - 0.84f) / 0.16f;
                            float arch = Mathf.Sin(k * Mathf.PI);
                            Arm(a, 1, -48f - arch * 58f, 10f, -40f - arch * 20f, -10f, 8f);
                            Arm(a, 0, -40f - arch * 22f, -6f, -62f, -24f, 0f);
                            Torso(a, -6f * arch, -2f * arch, 2f, 8f);
                            if (_carryFish != null && arch > 0.35f) _carryFish.SetActive(true);
                        }
                    }
                    break;
                }
                default:
                    IdlePose(t, false);
                    for (int side = 0; side < 2; side++) Arm(a, side, -55f + Mathf.Sin(t * 1.5f + side) * 5f, 6f, -30f, -10f);
                    break;
            }
        }

        /// <summary>Age, sickness, grief, fear, carried loads, hand props, pregnancy, coughing and head look-at layered over the blended pose.</summary>
        void Modifiers(float t, bool performing, bool moving, int tool)
        {
            var d = Data;
            var a = _ang;
            var action = d.Action;
            bool lying = _tLie > 0.5f;
            bool handsFree = !performing || IdleLike(action);
            if (_stage == LifeStage.Elder && !lying)
            {
                // Stage 21: a clearly bent back, the head pushed forward, bent knees and rounded shoulders
                a[JSpine].x += 17f; a[JChest].x += 10f; a[JNeck].x -= 12f; a[JHead].x -= 8f;
                a[CharacterRig.JShoulderL].z += 4f; a[CharacterRig.JShoulderR].z -= 4f;
                a[CharacterRig.JLowerLegL].x += 10f; a[CharacterRig.JLowerLegR].x += 10f;
                a[CharacterRig.JFootL].x -= 8f; a[CharacterRig.JFootR].x -= 8f;
                _tLid = Mathf.Max(_tLid, 0.12f);
            }
            if (d.Sick && !lying)
            {
                a[JSpine].x += 12f; a[JChest].x += 6f; a[JHead].x += 14f;
                a[CharacterRig.JShoulderL].z += 3f; a[CharacterRig.JShoulderR].z -= 3f;
                _tLid = Mathf.Max(_tLid, 0.35f);
            }
            if (d.Happiness < 25f && !lying)   // grief weighs on the walk too
            {
                a[JSpine].x += 6f * _moveBlend; a[JNeck].x += 4f * _moveBlend; a[JHead].x += 10f * _moveBlend;
            }
            if (d.Need(NeedType.Safety) < 25f && !lying)   // fear: trembling
            {
                float tr = Mathf.Sin(t * 41f) * 1.2f;
                a[JChest].z += tr; a[JHead].z += tr;
                a[CharacterRig.JUpperArmL].x += tr; a[CharacterRig.JUpperArmR].x -= tr;
            }

            float swing = Mathf.Sin(_phase) * _moveBlend;   // left arm swings with +swing, right with -swing
            switch (_carryShown)
            {
                case (int)ResourceType.Wood:   // logs on the right shoulder: right hand on top, left hand steadying the front end
                    Arm(a, 1, -150f, 25f, -125f, -10f, 0f);
                    Arm(a, 0, -95f + swing * 4f, -25f, -40f, -20f, 0f);
                    a[JHead].z -= 6f;
                    break;
                case (int)ResourceType.Berries:   // basket in the left hand, swinging a little; the right arm keeps its swing
                    if (!(performing && action == ActionType.Work)) Arm(a, 0, -6f + swing * 7f, 14f, -14f);
                    break;
                case (int)ResourceType.Fish:
                    Arm(a, 1, -4f - swing * 6f, 12f, -10f);
                    break;
            }

            // hand-held props while walking or standing around (the performing poses place them themselves)
            if (handsFree)
            {
                switch (tool)
                {
                    case ToolSpear: Arm(a, 1, 4f - swing * 8f, 10f, -16f, -4f, 2f); break;    // trailed low, tip forward
                    case ToolClub: Arm(a, 1, -8f - swing * 14f, 9f, -28f, -6f, 4f); break;
                    case ToolBronzeSpear: case ToolIronSpear: Arm(a, 1, 4f - swing * 8f, 10f, -16f, -4f, 2f); break;   // Stage 25
                    case ToolShortSword: case ToolIronSword: Arm(a, 1, -8f - swing * 14f, 9f, -28f, -6f, 4f); break;
                    case ToolStaff: Arm(a, 1, -32f - swing * 10f, 10f, -24f, -6f, 0f); break;  // crook planted with each step
                    case ToolStick: Arm(a, 1, -14f - swing * 9f, 9f, -16f, -4f, 0f); break;    // stick upright beside the elder
                }
            }

            // pregnant: a hand resting on the belly
            if (d.Pregnant && !lying && handsFree && _key != 500 && _key != 501 &&
                _carryShown != (int)ResourceType.Berries && _carryShown != (int)ResourceType.Wood && _nightLightShown68 == 0)
                Arm(a, 0, -20f, -6f, -92f, -48f, 14f);

            // Stage 68 (report 230204): hold torch / oil lamp / flashlight forward in the left hand at night
            if (_nightLightShown68 > 0 && !lying && handsFree)
            {
                if (_nightLightShown68 == 2) Arm(a, 0, -34f + swing * 4f, 10f, -38f, -6f, 0f);
                else Arm(a, 0, -52f + swing * 4f, 10f, -56f, -8f, 0f);
            }

            // waving at a neighbour while walking past
            if (_waveTimer > 0f && moving && tool < 0 && _carryShown != (int)ResourceType.Wood && _carryShown != (int)ResourceType.Fish)
                WaveArm(a, t);

            // sick: a coughing fit every few seconds, hand to the mouth
            if (d.Sick && !lying)
            {
                float f = Mathf.Repeat(t * 0.2f + (d.Id % 8) * 0.13f, 1f);
                if (f < 0.18f)
                {
                    float jerk = Mathf.Abs(Mathf.Sin(f / 0.18f * Mathf.PI * 3f));
                    a[JSpine].x += 10f * jerk; a[JChest].x += 8f * jerk; a[JHead].x += 6f * jerk;
                    bool leftBusy = _carryShown == (int)ResourceType.Berries || _carryShown == (int)ResourceType.Wood ||
                                    (performing && !handsFree && action != ActionType.Socialize && action != ActionType.Rest);
                    if (!leftBusy) Arm(a, 0, -52f, 10f, -126f, -40f, -12f);
                    _tMouth = Mathf.Max(_tMouth, 0.25f + 0.45f * jerk);
                    _tLid = Mathf.Max(_tLid, 0.5f * jerk);
                }
            }

            // head turns toward the talking partner / look-at target
            if (_lookW > 0.01f && !lying)
            {
                float w = _lookW;
                a[JNeck].y = Mathf.Lerp(a[JNeck].y, _headYaw * 0.35f, w);
                a[JHead].y = Mathf.Lerp(a[JHead].y, _headYaw * 0.65f, w);
                a[JHead].x = Mathf.Lerp(a[JHead].x, a[JHead].x * 0.5f + _headPitch, w * 0.7f);
            }
        }

        // ---------- applying the pose ----------

        void ApplyPose(float dt, bool contact, float t)
        {
            var r = _rig;
            var J = r.Joints;
            float slow = 1f;
            if (_blendSlow > 0f) { slow = Mathf.Lerp(1f, 0.3f, _blendSlow / CrossfadeTime); _blendSlow -= dt; }
            float kA = MathUtil.Damp(ArmSharpness * slow * _sharp, dt), kB = MathUtil.Damp(BodySharpness * slow * _sharp, dt);
            _twistL = Mathf.Lerp(_twistL, _poseTwistL, kB);
            _twistR = Mathf.Lerp(_twistR, _poseTwistR, kB);
            for (int j = 0; j < JC; j++)
            {
                var q = Quaternion.Euler(_ang[j]);
                if (j == CharacterRig.JUpperLegL) q *= Quaternion.AngleAxis(_twistL, Vector3.up);
                else if (j == CharacterRig.JUpperLegR) q *= Quaternion.AngleAxis(_twistR, Vector3.up);
                bool arm = j >= CharacterRig.JShoulderL && j <= CharacterRig.JHandR;
                J[j].localRotation = Quaternion.Slerp(J[j].localRotation, q, arm ? kA : kB);
            }

            // hips height from foot / knee / seat contact, so feet stay planted in every pose
            if (_horseShown67)
            {
                _lie = 0f;
                _sit = 0f;
                _hop = 0f;
            }
            else
            {
                _lie = Mathf.MoveTowards(_lie, _tLie, dt * 1.5f);
                _sit = Mathf.MoveTowards(_sit, _tSit, dt * 3f);
                _hop = Mathf.Lerp(_hop, _tHop, MathUtil.Damp(18f, dt));
            }
            _sway = Mathf.Lerp(_sway, _tSway, kB);
            var hips = J[JHips];
            Vector3 hp = r.HipsRest + new Vector3(_sway, 0f, 0f);
            hips.localPosition = hp;
            if (contact && !_horseShown67) hp.y += Mathf.Lerp(-LowestPoint(), 0f, _lie);
            hp.y += _hop;
            hips.localPosition = hp;

            if (contact)
            {
                _spin = Mathf.MoveTowardsAngle(_spin, _tSpin ? _tSpinAngle : 0f, dt * 720f);
                float sc = _visual.localScale.y;
                if (_horseShown67)
                {
                    _visual.localRotation = Quaternion.Euler(_horsePitch68 * 0.45f, _spin, 0f);
                    _visual.localPosition = RiderLocalPosition68();
                }
                else
                {
                    _visual.localRotation = Quaternion.Euler(0f, _spin, 0f) * Quaternion.Euler(0f, 0f, 90f * _lie);
                    _visual.localPosition = new Vector3(0f, _lie * (r.ShoulderHalfWidth + 2f * r.ArmRadius) * sc, 0f);
                }
            }

            // dress / tunic skirt follows the thighs; hair tail hangs with gravity
            if (r.Skirt != null)
            {
                float lx = _ang[CharacterRig.JUpperLegL].x, rx = _ang[CharacterRig.JUpperLegR].x;
                float fwd = Mathf.Min(0f, (lx + rx) * 0.5f);
                float spread = Mathf.Abs(lx - rx);
                r.Skirt.localRotation = Quaternion.Slerp(r.Skirt.localRotation, Quaternion.Euler(fwd * (r.LongSkirt ? 0.5f : 0.6f), 0f, 0f), kB);
                r.Skirt.localScale = new Vector3(1f + _sit * 0.3f, 1f - _sit * 0.1f, 1f + spread * 0.003f);
            }
            if (r.HairTail != null)
            {
                float bend = _ang[JSpine].x + _ang[JChest].x + _ang[JNeck].x + _ang[JHead].x;
                var tail = Quaternion.Euler(-bend * 0.8f * (1f - _lie) + Mathf.Sin(_phase * 2f) * 6f * _moveBlend, 0f,
                                            Mathf.Sin(t * 1.3f) * 3f + Mathf.Sin(_phase) * 5f * _moveBlend);
                r.HairTail.localRotation = Quaternion.Slerp(r.HairTail.localRotation, tail, MathUtil.Damp(6f, dt));
            }

            // eyes: blink every 2-6 s, closed while sleeping, heavy when sick or old
            _blinkTimer -= dt;
            if (_blinkTimer <= 0f) { _blinkT = BlinkTime; _blinkTimer = Random.Range(2f, 6f); }
            float blink = 0f;
            if (_blinkT > 0f)
            {
                _blinkT -= dt;
                blink = Mathf.Sin(Mathf.Clamp01(1f - _blinkT / BlinkTime) * Mathf.PI);
            }
            if (r.Eyelids != null)
                r.Eyelids.localRotation = Quaternion.Euler(Mathf.Lerp(CharacterRig.LidOpen, CharacterRig.LidClosed, Mathf.Max(blink, _tLid)), 0f, 0f);
            UpdateMouth(dt);
        }

        /// <summary>Dance spin: one full turn during the first quarter of every ~4.5 s.</summary>
        static float SpinAngle(float t)
        {
            float f = Mathf.Repeat(t * 0.22f, 1f);
            return f < 0.25f ? Mathf.SmoothStep(0f, 360f, f * 4f) : 0f;
        }

        /// <summary>Lowest point of soles, knees and (when sitting) the seat, in character space.</summary>
        float LowestPoint()
        {
            var r = _rig;
            var J = r.Joints;
            var root = r.Root;
            float low = float.MaxValue;
            float sole = -r.AnkleHeight * 0.95f;
            for (int side = 0; side < 2; side++)
            {
                var foot = J[side == 0 ? CharacterRig.JFootL : CharacterRig.JFootR];
                var knee = J[side == 0 ? CharacterRig.JLowerLegL : CharacterRig.JLowerLegR];
                low = Mathf.Min(low, root.InverseTransformPoint(foot.TransformPoint(new Vector3(0f, sole, -0.2f * r.FootLength))).y);
                low = Mathf.Min(low, root.InverseTransformPoint(foot.TransformPoint(new Vector3(0f, sole, 0.7f * r.FootLength))).y);
                low = Mathf.Min(low, root.InverseTransformPoint(knee.position).y - r.LegRadius * 0.8f);
            }
            if (_sit > 0.01f)
                low = Mathf.Min(low, root.InverseTransformPoint(J[JHips].TransformPoint(new Vector3(0f, -r.HipJointOffset - 0.05f, -0.03f))).y);
            return low;
        }

        /// <summary>Expression from happiness / mood / sickness (smile, neutral, frown) plus an open amount (talking, chewing).</summary>
        void UpdateMouth(float dt)
        {
            var d = Data;
            var r = _rig;
            if (r.Mouth == null) return;
            bool performing = d.Phase == ActionPhase.Performing;
            int expr = d.Sick || d.Happiness < 35f || d.Mood < 30f ? 0 : d.Happiness > 62f && d.Mood > 45f ? 2 : 1;
            if (performing && (d.Action == ActionType.Celebrate || d.Action == ActionType.Play) && !d.Sick) expr = 2;
            if (performing && d.Action == ActionType.Fight) expr = 0;   // grim
            if ((performing && d.Action == ActionType.Sleep) || d.Carried) expr = 1;
            if (expr != _mouthShown && r.MouthFilter != null && r.MouthMeshes[expr] != null)
            {
                r.MouthFilter.sharedMesh = r.MouthMeshes[expr];
                _mouthShown = expr;
            }
            _mouthOpen = Mathf.Lerp(_mouthOpen, _tMouth, MathUtil.Damp(20f, dt));
            r.Mouth.localScale = new Vector3(1f - 0.15f * _mouthOpen, 1f + 1.8f * _mouthOpen, 1f);
        }
    }
}
