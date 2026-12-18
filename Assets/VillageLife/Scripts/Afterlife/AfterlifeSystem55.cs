using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using VillageLife.Audio;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Settlements;
using VillageLife.Villagers;

namespace VillageLife.Afterlife
{
    public enum AfterlifeRealm55
    {
        Queue = 0,
        Heaven = 1,
        Hell = 2
    }

    [Serializable]
    public sealed class AfterlifeSoul55
    {
        public int SoulId;
        public int OriginalVillagerId;
        public string FullName;
        public string FirstName;
        public string LastName;
        public bool Female;
        public string SpeciesId;
        public int SettlementId;
        public string SettlementName;
        public float AgeAtDeath;
        public string CauseOfDeath;
        public int DiedDay;
        public int GoodDeeds;
        public int BadDeeds;
        public int KarmaScore;
        public int Realm;          // AfterlifeRealm55
        public int LivesLived = 1;
        public float QueueTimer;
        public Appearance Appearance;
        // Stage 60: Reincarnation through pregnancy + full past-lives lineage
        public bool PendingReincarnation;
        public int AssignedMotherId = -1;
        public string AssignedMotherName;
        public List<PastLifeRecord60> PastLives = new List<PastLifeRecord60>();
        // Stage 61 + 67: Detailed biography, exact sins log & repentance snapshot for Golden Gate & Soul Dossier
        public string LastGoodDeed;
        public string LastMisdeed;
        public string InjuriesSummary;
        public string ProstheticsSummary;
        public bool Repented67;
        public int Murders68;
        public int SelfDefenseKills68;
        public List<string> SinLog67 = new List<string>();
        public List<string> GoodLog67 = new List<string>();
        public List<string> LifeHistory = new List<string>();
    }

    [Serializable]
    sealed class AfterlifeSaveBlob55
    {
        public bool ManualJudgment;
        public int NextSoulId = 1;
        public int UnitedWithSpiritCount;
        public int AbsorbedByDarkLordCount;
        public bool Rebalanced68;
        public List<AfterlifeSoul55> Souls = new List<AfterlifeSoul55>();
        public List<AfterlifeDecorItem69> CustomDecor69 = new List<AfterlifeDecorItem69>();
    }

    /// <summary>
    /// Stage 60: Richer Heaven &amp; Hell + Reincarnation via Pregnancy + Past-Lives Lineage.
    /// - Reincarnation bonds a soul with a pregnant woman (or queues it for the next pregnancy on the planet).
    /// - When the baby is born, all previous incarnations transfer to VillagerData.PastLives60 and stay viewable forever.
    /// </summary>
    public sealed partial class AfterlifeManager55 : MonoBehaviour
    {
        public static AfterlifeManager55 Instance { get; private set; }
        public static bool IsInAfterlife => Instance != null && Instance.ViewingRealm != 0;

        static readonly Vector3 HeavenOrigin = new Vector3(0f, 1850f, 0f);
        static readonly Vector3 HellOrigin = new Vector3(0f, -1850f, 0f);
        const string PrefsKey = "VL_Afterlife55_State";

        SettlementManager _settlements;
        PlanetCamera _camera;
        SimulationClock _clock;

        public bool ManualJudgment;
        /// <summary>0 = Earth (Planet), 1 = Heaven (Celestial Sanctuary), 2 = Hell (Volcanic Underworld).</summary>
        public int ViewingRealm { get; private set; }
        /// <summary>Currently clicked/selected 3D soul in Heaven or Hell (null = front of queue in Heaven).</summary>
        public AfterlifeSoul55 SelectedSoul { get; set; }

        readonly List<AfterlifeSoul55> _souls = new List<AfterlifeSoul55>();

        sealed class SoulRig58
        {
            public Transform Root;
            public CharacterRig Rig;
            public Transform Halo;
            public Vector3 Target;
            public bool WalkingThroughGate;
            public int GatePhase;       // Stage 63: 1 = walking straight through Golden Gate onto Heaven island
            public Vector3 FinalTarget; // Stage 63: destination on Heaven island after crossing the Golden Gate
            public float WalkPhase;
            public float BlinkTimer;
            public float BlinkT;
            public float PauseTimer;
            public int WanderStep;
        }
        readonly Dictionary<int, SoulRig58> _rigs = new Dictionary<int, SoulRig58>();
        readonly List<CharacterRig> _realmCharacterRigs = new List<CharacterRig>();
        readonly List<Transform> _angelWingsL = new List<Transform>();
        readonly List<Transform> _angelWingsR = new List<Transform>();
        readonly List<Transform> _demonWingsL = new List<Transform>();
        readonly List<Transform> _demonWingsR = new List<Transform>();
        readonly List<Transform> _driftingClouds = new List<Transform>();
        readonly List<Light> _hellFlickerLights = new List<Light>();
        readonly List<Transform> _hellDemons = new List<Transform>();
        readonly List<CharacterRig> _hellDemonRigs = new List<CharacterRig>();

        int _nextSoulId = 1;
        Transform _heavenRoot, _hellRoot;
        GameObject _selectionRing;

        // Saved Earth atmosphere, clip planes & sun state so returning to Earth is 100% lossless
        bool _savedAtmosphere;
        CameraClearFlags _savedClearFlags;
        Color _savedBgColor;
        float _savedNear, _savedFar;
        UnityEngine.Rendering.AmbientMode _savedAmbientMode;
        Color _savedAmbSky, _savedAmbEq, _savedAmbGround, _savedAmbLight;
        bool _savedFog;
        FogMode _savedFogMode;
        Color _savedFogColor;
        float _savedFogDensity;
        Quaternion _savedSunRot;
        Color _savedSunColor;
        float _savedSunIntensity;
        LightShadows _savedSunShadows;

        // Smooth VillageLife-style realm camera (WASD pan + RMB/Q/E orbit + wide scroll zoom 7..320u)
        Vector3 _camFocus, _targetFocus;
        float _camYaw = 18f, _targetYaw = 18f;
        float _camPitch = 26f, _targetPitch = 26f;
        float _camDist = 48f, _targetDist = 48f;
        bool _orbiting;
        Vector2 _lastPointer;
        float _syncTimer;
        float _reincSyncTimer;

        public IReadOnlyList<AfterlifeSoul55> Souls => _souls;

        public int CountIn(AfterlifeRealm55 r)
        {
            int c = 0;
            for (int i = 0; i < _souls.Count; i++) if (_souls[i].Realm == (int)r) c++;
            return c;
        }

        public int CountPendingReincarnations()
        {
            int c = 0;
            for (int i = 0; i < _souls.Count; i++) if (_souls[i].PendingReincarnation) c++;
            return c;
        }

        public AfterlifeSoul55 GetReincarnatingSoulForMother(int motherId)
        {
            if (motherId < 0) return null;
            for (int i = 0; i < _souls.Count; i++)
                if (_souls[i].PendingReincarnation && _souls[i].AssignedMotherId == motherId) return _souls[i];
            return null;
        }

        public AfterlifeSoul55 FrontOfQueue()
        {
            for (int i = 0; i < _souls.Count; i++)
                if (_souls[i].Realm == (int)AfterlifeRealm55.Queue) return _souls[i];
            return null;
        }

        public static Appearance EnsureAppearance(AfterlifeSoul55 soul)
        {
            if (soul == null) return null;
            if (soul.Appearance != null && soul.Appearance.Skin.a > 0.05f) return soul.Appearance;
            var rng = new System.Random(soul.OriginalVillagerId * 197 + soul.SoulId * 31 + 17);
            soul.Appearance = Appearance.Random(rng, soul.Female ? Gender.Female : Gender.Male);
            return soul.Appearance;
        }

        public void Init(SettlementManager settlements, PlanetCamera cam, SimulationClock clock)
        {
            Instance = this;
            _settlements = settlements;
            _camera = cam;
            _clock = clock;
            if (_settlements != null) _settlements.VillagerRemoved += OnVillagerRemoved;
            LoadState();
            BuildRealms3D();
            SeedFromExistingGravesIfEmpty();
            RebuildSoulViews();
        }

        void OnDestroy()
        {
            RestoreEarthAtmosphere();
            ClearSoulRigs();
            for (int i = 0; i < _realmCharacterRigs.Count; i++) _realmCharacterRigs[i]?.DestroyMeshes();
            _realmCharacterRigs.Clear();
            if (_settlements != null) _settlements.VillagerRemoved -= OnVillagerRemoved;
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ Realm Switching & Atmosphere

        public void EnterRealm(int realm)
        {
            if (_camera == null || _camera.Cam == null) return;
            int next = Mathf.Clamp(realm, 0, 2);
            // Stage 68: gracefully exit villager/animal possession before entering Heaven or Hell so switching always works!
            if (next != 0)
            {
                if (VillageLife.Possession.PossessionController.Instance != null && VillageLife.Possession.PossessionController.Instance.IsActive)
                    VillageLife.Possession.PossessionController.Instance.Exit();
                if (VillageLife.Animals.AnimalManager.Instance != null)
                    VillageLife.Animals.AnimalManager.Instance.PossessedAnimalId48 = -1;
            }
            if (ViewingRealm == 0 && next != 0) SaveEarthAtmosphere();
            ViewingRealm = next;
            SelectedSoul = null;

            if (ViewingRealm == 0)
            {
                _camera.ExternalControl = false;
                if (_heavenRoot != null) _heavenRoot.gameObject.SetActive(false);
                if (_hellRoot != null) _hellRoot.gameObject.SetActive(false);
                if (_selectionRing != null) _selectionRing.SetActive(false);
                RestoreEarthAtmosphere();
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
                return;
            }

            if (_heavenRoot == null || _hellRoot == null) BuildRealms3D();
            _heavenRoot.gameObject.SetActive(ViewingRealm == 1);
            _hellRoot.gameObject.SetActive(ViewingRealm == 2);
            _camera.ExternalControl = true;
            _camera.Cam.clearFlags = CameraClearFlags.SolidColor;
            _camera.Cam.nearClipPlane = 0.45f;
            _camera.Cam.farClipPlane = 2600f;

            ApplyRealmAtmosphere(ViewingRealm == 1);

            if (ViewingRealm == 1)
            {
                _camFocus = _targetFocus = new Vector3(0f, 2.0f, -2f);
                _camYaw = _targetYaw = 20f;
                _camPitch = _targetPitch = 25f;
                _camDist = _targetDist = 52f;
            }
            else
            {
                _camFocus = _targetFocus = new Vector3(0f, 2.0f, 4f);
                _camYaw = _targetYaw = -18f;
                _camPitch = _targetPitch = 25f;
                _camDist = _targetDist = 58f;
            }

            RebuildSoulViews();
            ApplyCameraImmediate();
            AudioManager.Play2D(ViewingRealm == 1 ? AudioManager.Sfx.Chime : AudioManager.Sfx.Thunder, 0.45f);
        }

        public void FocusCameraOnSoul(AfterlifeSoul55 soul)
        {
            if (soul == null || ViewingRealm == 0) return;
            if (_rigs.TryGetValue(soul.SoulId, out var rig) && rig.Root != null)
            {
                Vector3 lp = rig.Root.localPosition;
                _targetFocus = new Vector3(lp.x, lp.y + 1.1f, lp.z);
                _targetDist = Mathf.Min(_targetDist, 16f);
            }
        }

        void SaveEarthAtmosphere()
        {
            if (_savedAtmosphere || _camera == null || _camera.Cam == null) return;
            _savedAtmosphere = true;
            _savedClearFlags = _camera.Cam.clearFlags;
            _savedBgColor = _camera.Cam.backgroundColor;
            _savedNear = _camera.Cam.nearClipPlane;
            _savedFar = _camera.Cam.farClipPlane;
            _savedAmbientMode = RenderSettings.ambientMode;
            _savedAmbSky = RenderSettings.ambientSkyColor;
            _savedAmbEq = RenderSettings.ambientEquatorColor;
            _savedAmbGround = RenderSettings.ambientGroundColor;
            _savedAmbLight = RenderSettings.ambientLight;
            _savedFog = RenderSettings.fog;
            _savedFogMode = RenderSettings.fogMode;
            _savedFogColor = RenderSettings.fogColor;
            _savedFogDensity = RenderSettings.fogDensity;
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                _savedSunRot = sun.transform.rotation;
                _savedSunColor = sun.color;
                _savedSunIntensity = sun.intensity;
                _savedSunShadows = sun.shadows;
            }
        }

        void ApplyRealmAtmosphere(bool heaven)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            var sun = RenderSettings.sun;
            bool shadowsOn = EnvironmentFx.Instance == null || EnvironmentFx.Instance.Shadows;

            if (heaven)
            {
                _camera.Cam.backgroundColor = new Color(0.54f, 0.78f, 0.96f, 1f);
                RenderSettings.ambientSkyColor = new Color(0.60f, 0.71f, 0.85f);
                RenderSettings.ambientEquatorColor = new Color(0.56f, 0.54f, 0.46f);
                RenderSettings.ambientGroundColor = new Color(0.36f, 0.39f, 0.30f);
                RenderSettings.ambientLight = RenderSettings.ambientSkyColor;
                RenderSettings.fog = EnvironmentFx.Instance == null || EnvironmentFx.Instance.Fog;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.75f, 0.87f, 0.97f);
                RenderSettings.fogDensity = 0.00105f;
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.Euler(46f, -34f, 0f);
                    sun.color = new Color(1.0f, 0.95f, 0.86f);
                    sun.intensity = 1.40f;
                    sun.shadows = shadowsOn ? LightShadows.Soft : LightShadows.None;
                }
            }
            else
            {
                _camera.Cam.backgroundColor = new Color(0.11f, 0.028f, 0.020f, 1f);
                RenderSettings.ambientSkyColor = new Color(0.33f, 0.15f, 0.13f);
                RenderSettings.ambientEquatorColor = new Color(0.40f, 0.19f, 0.12f);
                RenderSettings.ambientGroundColor = new Color(0.48f, 0.17f, 0.06f);
                RenderSettings.ambientLight = RenderSettings.ambientSkyColor;
                RenderSettings.fog = true; // Stage 90 (report_20261210_112435): always dissolve Hell lava horizon smoothly into volcanic fog
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.11f, 0.028f, 0.020f);
                RenderSettings.fogDensity = 0.0024f;
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.Euler(32f, 146f, 0f);
                    sun.color = new Color(1.0f, 0.58f, 0.35f);
                    sun.intensity = 1.06f;
                    sun.shadows = shadowsOn ? LightShadows.Soft : LightShadows.None;
                }
            }
        }

        void RestoreEarthAtmosphere()
        {
            if (!_savedAtmosphere) return;
            _savedAtmosphere = false;
            if (_camera != null && _camera.Cam != null)
            {
                _camera.Cam.clearFlags = _savedClearFlags;
                _camera.Cam.backgroundColor = _savedBgColor;
                if (_savedNear > 0f) _camera.Cam.nearClipPlane = _savedNear;
                if (_savedFar > 0f) _camera.Cam.farClipPlane = _savedFar;
            }
            RenderSettings.ambientMode = _savedAmbientMode;
            RenderSettings.ambientSkyColor = _savedAmbSky;
            RenderSettings.ambientEquatorColor = _savedAmbEq;
            RenderSettings.ambientGroundColor = _savedAmbGround;
            RenderSettings.ambientLight = _savedAmbLight;
            RenderSettings.fog = _savedFog;
            RenderSettings.fogMode = _savedFogMode;
            RenderSettings.fogColor = _savedFogColor;
            RenderSettings.fogDensity = _savedFogDensity;
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                sun.transform.rotation = _savedSunRot;
                sun.color = _savedSunColor;
                sun.intensity = _savedSunIntensity;
                sun.shadows = _savedSunShadows;
            }
        }

        void Update()
        {
            if (ViewingRealm != 0)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    if (EditorOpen69 && EditTool69 != -1) { EditTool69 = -1; return; }
                    if (EditorOpen69) { EditorOpen69 = false; return; }
                    EnterRealm(0);
                    return;
                }
                UpdateRealmCamera(Time.unscaledDeltaTime);
                if (EditorOpen69 && EditTool69 != -1) TickEditor69();
                else HandleSoulClick3D();
                AnimateWorld3D(Time.unscaledDeltaTime);
                UpdateSelectionRing();
            }

            // Stage 63: Smooth single-soul Automatic Judgment (works even when simulation is paused in Afterlife!)
            float jdt = ViewingRealm != 0 ? Time.unscaledDeltaTime : Time.deltaTime;
            if (!ManualJudgment && jdt > 0f)
            {
                _autoJudgeCooldown63 -= jdt;
                if (_autoJudgeCooldown63 <= 0f)
                {
                    var front = FrontOfQueue();
                    if (front != null)
                    {
                        bool ready = true;
                        if (ViewingRealm == 1 && _rigs.TryGetValue(front.SoulId, out var sr) && sr.Root != null)
                        {
                            // Wait briefly until the front soul walks near the Golden Gate (z >= GateZ - 6.5)
                            if (sr.Root.localPosition.z < GateZ - 6.5f && front.QueueTimer < 3.0f)
                            {
                                front.QueueTimer += jdt;
                                ready = false;
                            }
                        }
                        if (ready)
                        {
                            JudgeSoul(front, ShouldGoToHeaven68(front), false);
                            _autoJudgeCooldown63 = ViewingRealm == 1 ? 1.15f : 2.5f;
                        }
                    }
                    else _autoJudgeCooldown63 = 0.5f;
                }
            }

            // Stage 60: bond waiting reincarnations whenever any woman becomes pregnant on Earth!
            _reincSyncTimer -= Time.unscaledDeltaTime;
            if (_reincSyncTimer <= 0f)
            {
                _reincSyncTimer = 1.5f;
                SyncPendingReincarnations();
            }

            _syncTimer -= Time.unscaledDeltaTime;
            if (_syncTimer <= 0f)
            {
                _syncTimer = 4f;
                SeedFromExistingGravesIfEmpty();
            }
        }

        // ------------------------------------------------------------------ Smooth VillageLife-Style Camera

        void UpdateRealmCamera(float dt)
        {
            if (_camera == null || _camera.Cam == null) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null)
            {
                Vector2 move = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                if (move.sqrMagnitude > 0.001f)
                {
                    move.Normalize();
                    float rad = _targetYaw * Mathf.Deg2Rad;
                    Vector3 fwd = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                    Vector3 right = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
                    float boost = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed ? 2.2f : 1f;
                    float panSpeed = Mathf.Lerp(14f, 150f, Mathf.InverseLerp(8f, 250f, _targetDist)) * boost;
                    _targetFocus += (fwd * move.y + right * move.x) * (panSpeed * dt);
                    _targetFocus.x = Mathf.Clamp(_targetFocus.x, -210f, 210f);
                    _targetFocus.z = Mathf.Clamp(_targetFocus.z, -185f, 365f);
                    float gy = ViewingRealm == 1 ? SampleHeavenHeight(_targetFocus.x, _targetFocus.z) : SampleHellHeight(_targetFocus.x, _targetFocus.z);
                    _targetFocus.y = Mathf.Max(0f, gy) + 1.4f;
                }
                if (kb.qKey.isPressed) _targetYaw -= 75f * dt;
                if (kb.eKey.isPressed) _targetYaw += 75f * dt;
            }

            if (mouse != null && !UiBlocker.IsPointerOverUi)
            {
                if (mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)
                {
                    _orbiting = true;
                    _lastPointer = mouse.position.ReadValue();
                }
                if (mouse.rightButton.wasReleasedThisFrame || mouse.middleButton.wasReleasedThisFrame) _orbiting = false;
                if (_orbiting)
                {
                    Vector2 cur = mouse.position.ReadValue();
                    Vector2 d = cur - _lastPointer;
                    _lastPointer = cur;
                    _targetYaw += d.x * 0.30f;
                    _targetPitch = Mathf.Clamp(_targetPitch - d.y * 0.24f, 10f, 78f);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    _targetDist = Mathf.Clamp(_targetDist - Mathf.Sign(scroll) * Mathf.Max(2.2f, _targetDist * 0.16f), 7f, 320f);
            }
            else _orbiting = false;

            float k = MathUtil.Damp(8f, dt);
            _camFocus = Vector3.Lerp(_camFocus, _targetFocus, k);
            _camYaw = Mathf.Lerp(_camYaw, _targetYaw, k);
            _camPitch = Mathf.Lerp(_camPitch, _targetPitch, k);
            _camDist = Mathf.Lerp(_camDist, _targetDist, k);
            ApplyCameraImmediate();
        }

        void ApplyCameraImmediate()
        {
            Vector3 origin = ViewingRealm == 1 ? HeavenOrigin : HellOrigin;
            Vector3 center = origin + _camFocus;
            Quaternion rot = Quaternion.Euler(_camPitch, _camYaw, 0f);
            Vector3 localPos = _camFocus + rot * new Vector3(0f, 0f, -_camDist);

            float groundY = ViewingRealm == 1
                ? SampleHeavenHeight(localPos.x, localPos.z)
                : SampleHellHeight(localPos.x, localPos.z);
            float minCamY = Mathf.Max(0f, groundY) + 2.6f;
            if (localPos.y < minCamY) localPos.y = minCamY;

            Vector3 worldPos = origin + localPos;
            _camera.Cam.transform.SetPositionAndRotation(worldPos, Quaternion.LookRotation((center - worldPos).normalized, Vector3.up));
            _camera.Cam.nearClipPlane = Mathf.Clamp(_camDist * 0.015f, 0.65f, 3.0f);
            _camera.Cam.farClipPlane = 1800f;
        }

        void HandleSoulClick3D()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || UiBlocker.IsPointerOverUi || _camera == null || _camera.Cam == null) return;
            Vector2 click = mouse.position.ReadValue();
            AfterlifeSoul55 best = null;
            float bestD2 = 38f * 38f;
            for (int i = 0; i < _souls.Count; i++)
            {
                var s = _souls[i];
                if (ViewingRealm == 1 && s.Realm == (int)AfterlifeRealm55.Hell) continue;
                if (ViewingRealm == 2 && s.Realm != (int)AfterlifeRealm55.Hell) continue;
                if (!_rigs.TryGetValue(s.SoulId, out var rig) || rig.Root == null) continue;
                Vector3 sp = _camera.Cam.WorldToScreenPoint(rig.Root.position + Vector3.up * 0.95f);
                if (sp.z <= 0f) continue;
                float dx = sp.x - click.x, dy = sp.y - click.y;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestD2) { bestD2 = d2; best = s; }
            }
            if (best != null)
            {
                SelectedSoul = best;
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
            }
        }

        void UpdateSelectionRing()
        {
            if (_selectionRing == null) return;
            var focus = SelectedSoul ?? (ViewingRealm == 1 ? FrontOfQueue() : null);
            if (focus != null && _rigs.TryGetValue(focus.SoulId, out var rig) && rig.Root != null && rig.Root.gameObject.activeInHierarchy)
            {
                _selectionRing.SetActive(true);
                _selectionRing.transform.position = rig.Root.position + Vector3.up * 0.04f;
                _selectionRing.transform.Rotate(0f, Time.unscaledDeltaTime * 28f, 0f, Space.World);
            }
            else _selectionRing.SetActive(false);
        }

        // ------------------------------------------------------------------ Soul Lifecycle, Judgment & Pregnancy Reincarnation

        /// <summary>
        /// Stage 68: Determines whether a soul deserves Heaven in automatic judgment:
        /// - Unprovoked murder (Murders68 > 0) requires at least 10 good deeds per murder (plus 2 per other sin) to atone; self-defense kills (SelfDefenseKills68) are forgiven!
        /// - Innocent children (AgeAtDeath &lt; 14 and BadDeeds == 0) enter Heaven.
        /// - Adults must have strictly positive net karma (GoodDeeds &gt; BadDeeds * 2, i.e. KarmaScore &gt; 0) to enter Heaven automatically!
        ///   Adults who lived a passive/selfish life with 0 good deeds or whose sins outweigh their good deeds go to Hell.
        /// </summary>
        public static bool ShouldGoToHeaven68(AfterlifeSoul55 soul)
        {
            if (soul == null) return false;
            if (soul.Murders68 > 0)
            {
                int nonMurderBad = Mathf.Max(0, soul.BadDeeds - soul.Murders68 * 5);
                int requiredGood = soul.Murders68 * 10 + nonMurderBad * 2;
                if (soul.GoodDeeds < requiredGood) return false;
            }
            if (soul.KarmaScore < 0) return false;
            if (soul.AgeAtDeath < 14f && soul.BadDeeds == 0) return true;
            return soul.GoodDeeds > 0 && soul.KarmaScore > 0;
        }

        void OnVillagerRemoved(VillagerData v)
        {
            if (v == null || v.Alive) return;
            for (int i = 0; i < _souls.Count; i++)
                if (_souls[i].OriginalVillagerId == v.Id) return;

            var s = _settlements != null ? _settlements.GetSettlement(v.SettlementId) : null;
            int good = v.GoodDeeds;
            int bad = v.Misdeeds;
            var sinLog = v.SinLog67 != null && v.SinLog67.Count > 0 ? new List<string>(v.SinLog67) : new List<string>();
            string lastMisdeed = v.LastMisdeed;

            // Stage 68: evaluate lifetime character flaws & lack of good deeds for adults so passive/lazy/selfish adults don't automatically flood Heaven!
            if (v.AgeYears >= 14f)
            {
                if (good == 0 && bad == 0)
                {
                    bad += 1;
                    string sin = "байдужість і відсутність добрих справ за все життя";
                    sinLog.Add(sin);
                    if (string.IsNullOrEmpty(lastMisdeed)) lastMisdeed = sin;
                }
                if (v.Traits != null)
                {
                    if (v.Traits.Diligence < 0.36f && good <= 2)
                    {
                        bad += 1;
                        string sin = "лінощі та ухиляння від праці громади";
                        sinLog.Add(sin);
                        if (string.IsNullOrEmpty(lastMisdeed)) lastMisdeed = sin;
                    }
                    if ((v.Traits.Friendliness < 0.35f || v.Traits.Aggression > 0.64f) && good <= 3)
                    {
                        bad += 1;
                        string sin = "черствість, гординя та ворожість до ближніх";
                        sinLog.Add(sin);
                        if (string.IsNullOrEmpty(lastMisdeed)) lastMisdeed = sin;
                    }
                }
            }

            var pastList = new List<PastLifeRecord60>();
            if (v.PastLives60 != null)
            {
                for (int k = 0; k < v.PastLives60.Count; k++)
                    if (v.PastLives60[k] != null) pastList.Add(v.PastLives60[k]);
            }

            var goodLogList = v.GoodLog67 != null && v.GoodLog67.Count > 0 ? new List<string>(v.GoodLog67) : new List<string>();
            int finalKarma = Mathf.RoundToInt(VillageLife.God.CommandmentsSystem90.Instance != null
                ? VillageLife.God.CommandmentsSystem90.Instance.AdjustAfterlifeKarma90(v, good - bad * 2, goodLogList, sinLog)
                : (good - bad * 2));
            var soul = new AfterlifeSoul55
            {
                SoulId = _nextSoulId++,
                OriginalVillagerId = v.Id,
                FullName = v.FullName,
                FirstName = v.FirstName,
                LastName = v.FamilyName,
                Female = v.Gender == Gender.Female,
                SpeciesId = v.SpeciesId,
                SettlementId = v.SettlementId,
                SettlementName = s != null ? s.Name : "Поселення",
                AgeAtDeath = v.AgeYears,
                CauseOfDeath = !string.IsNullOrEmpty(lastMisdeed) && bad * 2 >= good ? "неправедне життя" : "земний шлях завершено",
                DiedDay = _clock != null ? _clock.State.Day : 1,
                GoodDeeds = good,
                BadDeeds = bad,
                KarmaScore = finalKarma,
                Realm = (int)AfterlifeRealm55.Queue,
                LivesLived = pastList.Count + 1,
                QueueTimer = 0f,
                Appearance = v.Appearance != null ? v.Appearance.Clone() : null,
                PastLives = pastList,
                LastGoodDeed = v.LastGoodDeed,
                LastMisdeed = lastMisdeed,
                InjuriesSummary = v.InjuriesText61(),
                ProstheticsSummary = v.ProstheticsText61(),
                Repented67 = v.Repented67,
                Murders68 = v.Murders68,
                SelfDefenseKills68 = v.SelfDefenseKills68,
                SinLog67 = sinLog,
                GoodLog67 = goodLogList,
                LifeHistory = v.History != null && v.History.Count > 0 ? new List<string>(v.History.GetRange(Mathf.Max(0, v.History.Count - 12), Mathf.Min(12, v.History.Count))) : new List<string>()
            };
            EnsureAppearance(soul);
            _souls.Add(soul);
            SaveState();
            if (ViewingRealm == 1) SyncVisibleQueueOnBridge63();
        }

        void SeedFromExistingGravesIfEmpty()
        {
            if (_souls.Count > 0 || _settlements == null) return;
            int added = 0;
            foreach (var st in _settlements.Settlements)
            {
                if (st == null || st.Graves == null) continue;
                for (int i = 0; i < st.Graves.Count && added < 36; i++)
                {
                    var g = st.Graves[i];
                    if (g == null || g.Raised) continue;
                    int score = (g.VillagerId % 4 == 0) ? -2 : 4;
                    var soul = new AfterlifeSoul55
                    {
                        SoulId = _nextSoulId++,
                        OriginalVillagerId = g.VillagerId,
                        FullName = g.Name,
                        FirstName = g.Name != null && g.Name.Contains(" ") ? g.Name.Split(' ')[0] : g.Name,
                        LastName = g.Name != null && g.Name.Contains(" ") ? g.Name.Substring(g.Name.IndexOf(' ') + 1) : "",
                        Female = g.Female,
                        SpeciesId = "human",
                        SettlementId = st.Id,
                        SettlementName = st.Name,
                        AgeAtDeath = g.AgeYears,
                        CauseOfDeath = string.IsNullOrEmpty(g.Cause) ? "старість" : g.Cause,
                        DiedDay = g.BuriedDay,
                        GoodDeeds = score > 0 ? 5 : 1,
                        BadDeeds = score < 0 ? 3 : 0,
                        KarmaScore = score,
                        Realm = added < 5 ? (int)AfterlifeRealm55.Queue : (score >= 0 ? (int)AfterlifeRealm55.Heaven : (int)AfterlifeRealm55.Hell),
                        LivesLived = 1
                    };
                    EnsureAppearance(soul);
                    _souls.Add(soul);
                    added++;
                }
            }
            if (added > 0) SaveState();
        }

        public void JudgeSoul(AfterlifeSoul55 soul, bool toHeaven, bool byGod)
        {
            if (soul == null) return;
            soul.Realm = (int)(toHeaven ? AfterlifeRealm55.Heaven : AfterlifeRealm55.Hell);
            soul.QueueTimer = 0f;
            if (SelectedSoul == soul) SelectedSoul = null;
            SaveState();
            if (byGod)
            {
                AudioManager.Play2D(toHeaven ? AudioManager.Sfx.Chime : AudioManager.Sfx.Thunder, 0.55f);
                Notifications.Post(toHeaven
                    ? "Суд Творця: " + soul.FullName + " пройшов(ла) крізь Золоту Арку в Рай!"
                    : "Суд Творця: " + soul.FullName + " скинуто у Пекло на спокуту.");
            }
            if (ViewingRealm != 0)
            {
                if (toHeaven && ViewingRealm == 1)
                {
                    if (!_rigs.TryGetValue(soul.SoulId, out var rig) || rig.Root == null)
                        rig = CreateSingleSoulRig63(soul, QueueSlot(0));
                    if (rig != null)
                    {
                        // Stage 63 + 74 (report 163802): pass through Golden Gate and immediately fan out across Heaven instead of marching single-file!
                        rig.WalkingThroughGate = true;
                        rig.GatePhase = 1;
                        float laneX = (((soul.SoulId * 37) % 7) - 3) * 1.15f;
                        rig.Target = new Vector3(laneX, 0.08f, GateZ + 5.5f);
                        rig.FinalTarget = HeavenCourtyardSlot(Mathf.Abs(soul.SoulId * 17 + _souls.Count * 7));
                        if (rig.Halo == null && rig.Rig != null && rig.Rig.Joints[CharacterRig.JHead] != null)
                        {
                            var h = AssetLibrary.Halo34().Spawn("Halo", rig.Rig.Joints[CharacterRig.JHead],
                                new Vector3(0f, 0.29f, -0.02f), Quaternion.Euler(-8f, 0f, 0f), Vector3.one, false);
                            rig.Halo = h.transform;
                            _haloSpinners.Add(rig.Halo);
                        }
                        if (rig.Rig != null && rig.Rig.MouthFilter != null && rig.Rig.MouthMeshes[2] != null)
                            rig.Rig.MouthFilter.sharedMesh = rig.Rig.MouthMeshes[2];
                    }
                    SyncVisibleQueueOnBridge63();
                }
                else if (!toHeaven)
                {
                    // Incremental transfer to Hell — ZERO full rebuild lag!
                    RemoveSingleSoulRig63(soul.SoulId);
                    if (ViewingRealm == 2)
                        CreateSingleSoulRig63(soul, HellCourtyardSlot(Mathf.Abs(soul.SoulId * 7 + _souls.Count)));
                    else if (ViewingRealm == 1)
                        SyncVisibleQueueOnBridge63();
                }
                else
                {
                    RemoveSingleSoulRig63(soul.SoulId);
                }
            }
        }

        public void ForgiveToHeaven(AfterlifeSoul55 soul)
        {
            if (soul == null || soul.Realm != (int)AfterlifeRealm55.Hell) return;
            soul.Realm = (int)AfterlifeRealm55.Heaven;
            if (SelectedSoul == soul) SelectedSoul = null;
            SaveState();
            AudioManager.Play2D(AudioManager.Sfx.Chime, 0.6f);
            Notifications.Post("Милість Творця: " + soul.FullName + " прощено і вознесено з Пекла до Раю!");
            RemoveSingleSoulRig63(soul.SoulId);
            if (ViewingRealm == 1) CreateSingleSoulRig63(soul, HeavenCourtyardSlot(soul.SoulId));
        }

        /// <summary>Stage 60: God can also banish a soul from Heaven down to Hell.</summary>
        public void BanishToHell(AfterlifeSoul55 soul)
        {
            if (soul == null || soul.Realm != (int)AfterlifeRealm55.Heaven) return;
            soul.Realm = (int)AfterlifeRealm55.Hell;
            if (SelectedSoul == soul) SelectedSoul = null;
            SaveState();
            AudioManager.Play2D(AudioManager.Sfx.Thunder, 0.55f);
            Notifications.Post("Гнів Творця: " + soul.FullName + " вигнано з Раю до Пекла!");
            RemoveSingleSoulRig63(soul.SoulId);
            if (ViewingRealm == 2) CreateSingleSoulRig63(soul, HellCourtyardSlot(soul.SoulId));
        }

        /// <summary>Stage 60: Called whenever a dead villager is resurrected on Earth (cemetery, corpse, missing) — removes any matching soul so zero duplicates exist.</summary>
        public void OnVillagerResurrected(int villagerId, string fullName)
        {
            bool removed = false;
            for (int i = _souls.Count - 1; i >= 0; i--)
            {
                var s = _souls[i];
                if (s.OriginalVillagerId == villagerId || (!string.IsNullOrEmpty(fullName) && s.FullName == fullName && villagerId > 0 && s.OriginalVillagerId <= 0))
                {
                    if (SelectedSoul == s) SelectedSoul = null;
                    _souls.RemoveAt(i);
                    removed = true;
                }
            }
            if (removed)
            {
                SaveState();
                if (ViewingRealm != 0) RebuildSoulViews();
            }
        }

        /// <summary>
        /// Stage 60: Reincarnation ONLY happens through a pregnant woman on Earth (existing pregnancy or the next woman
        /// who conceives soon). Never spawns a baby out of thin air!
        /// </summary>
        public bool RequestReincarnation(AfterlifeSoul55 soul)
        {
            if (soul == null || _settlements == null) return false;
            if (soul.PendingReincarnation)
            {
                Notifications.Post("Душа " + soul.FullName + " вже очікує переродження.");
                return true;
            }

            // 1. Prefer an already pregnant woman without an assigned soul (home settlement first, then anywhere)
            VillagerData pregnantMother = FindAvailablePregnantMother(soul.SettlementId);
            if (pregnantMother != null)
            {
                soul.PendingReincarnation = true;
                soul.AssignedMotherId = pregnantMother.Id;
                soul.AssignedMotherName = pregnantMother.FullName;
                SaveState();
                AudioManager.Play2D(AudioManager.Sfx.Chime, 0.65f);
                var st = _settlements.GetSettlement(pregnantMother.SettlementId);
                Notifications.Post("Переродження! Душа " + soul.FullName + " увійшла в лоно вагітної " + pregnantMother.FullName +
                                   " («" + (st != null ? st.Name : "Поселення") + "») і народиться під час пологів!", st != null ? st.Center : Vector3.zero);
                return true;
            }

            // 2. Otherwise check if there is at least one fertile adult woman who can conceive soon
            VillagerData fertileWoman = FindFertileWoman(soul.SettlementId);
            if (fertileWoman == null)
            {
                Notifications.Post("Переродження неможливе: на планеті зараз немає жінок, які можуть завагітніти.");
                return false;
            }

            // Gentle divine fertility nudge so a pregnancy naturally occurs soon
            fertileWoman.BirthCooldownYears = 0f;
            soul.PendingReincarnation = true;
            soul.AssignedMotherId = -1;
            soul.AssignedMotherName = "";
            SaveState();
            AudioManager.Play2D(AudioManager.Sfx.Chime, 0.6f);
            Notifications.Post("Душа " + soul.FullName + " готова до переродження! Щойно на планеті завагітніє жінка, душа вселиться в майбутнє немовля.");
            return true;
        }

        public void CancelReincarnation(AfterlifeSoul55 soul)
        {
            if (soul == null || !soul.PendingReincarnation) return;
            soul.PendingReincarnation = false;
            soul.AssignedMotherId = -1;
            soul.AssignedMotherName = "";
            SaveState();
            Notifications.Post("Переродження душі " + soul.FullName + " скасовано.");
        }

        VillagerData FindAvailablePregnantMother(int preferredSettlementId)
        {
            if (_settlements == null) return null;
            VillagerData fallback = null;
            foreach (var v in _settlements.Villagers)
            {
                if (v == null || !v.Alive || v.Gender != Gender.Female || !v.Pregnant) continue;
                if (GetReincarnatingSoulForMother(v.Id) != null) continue;
                if (v.SettlementId == preferredSettlementId) return v;
                if (fallback == null) fallback = v;
            }
            return fallback;
        }

        VillagerData FindFertileWoman(int preferredSettlementId)
        {
            if (_settlements == null) return null;
            VillagerData fallback = null;
            foreach (var v in _settlements.Villagers)
            {
                if (v == null || !v.Alive || v.Gender != Gender.Female || v.IsCaptive) continue;
                var sp = SpeciesRegistry.Get(v.SpeciesId);
                if (v.AgeYears < sp.AdultAge || v.AgeYears > sp.FertileMaxAge) continue;
                if (v.SettlementId == preferredSettlementId) return v;
                if (fallback == null) fallback = v;
            }
            return fallback;
        }

        void SyncPendingReincarnations()
        {
            if (_settlements == null) return;
            bool changed = false;
            // Stage 60: prune any soul whose original villager is already alive on Earth (prevents duplicates across saves/miracles)
            for (int i = _souls.Count - 1; i >= 0; i--)
            {
                var s = _souls[i];
                if (s.OriginalVillagerId > 0)
                {
                    var live = _settlements.GetVillager(s.OriginalVillagerId);
                    if (live != null && live.Alive)
                    {
                        if (SelectedSoul == s) SelectedSoul = null;
                        _souls.RemoveAt(i);
                        changed = true;
                        continue;
                    }
                }
                if (!s.PendingReincarnation) continue;
                // Release if assigned mother died or is no longer pregnant
                if (s.AssignedMotherId >= 0)
                {
                    var m = _settlements.GetVillager(s.AssignedMotherId);
                    if (m == null || !m.Alive || !m.Pregnant)
                    {
                        s.AssignedMotherId = -1;
                        s.AssignedMotherName = "";
                        changed = true;
                    }
                }
                // Bond to a newly pregnant woman if waiting
                if (s.AssignedMotherId < 0)
                {
                    var m = FindAvailablePregnantMother(s.SettlementId);
                    if (m != null)
                    {
                        s.AssignedMotherId = m.Id;
                        s.AssignedMotherName = m.FullName;
                        changed = true;
                        var st = _settlements.GetSettlement(m.SettlementId);
                        Notifications.Post("Переродження! Душа " + s.FullName + " вселилася в майбутню дитину вагітної " + m.FullName +
                                           " («" + (st != null ? st.Name : "Поселення") + "»)!", st != null ? st.Center : Vector3.zero);
                    }
                }
            }
            if (changed)
            {
                SaveState();
                if (ViewingRealm != 0) RebuildSoulViews();
            }
        }

        /// <summary>Called by SettlementManager.CheckBirths when any child is born on Earth.</summary>
        public void OnChildBorn(VillagerData mother, VillagerData child, string settlementName, int currentDay)
        {
            if (mother == null || child == null) return;
            AfterlifeSoul55 soul = GetReincarnatingSoulForMother(mother.Id);
            if (soul == null)
            {
                // Also catch a soul waiting for the very next birth if mother conceived & delivered between sync ticks
                for (int i = 0; i < _souls.Count; i++)
                    if (_souls[i].PendingReincarnation && _souls[i].AssignedMotherId < 0) { soul = _souls[i]; break; }
            }
            if (soul == null) return;

            var history = BuildTransferredPastLives(soul);
            child.PastLives60 = history;
            int lifeNum = history.Count + 1;
            // Stage 90: Past-life echo — reincarnated souls inherit heightened learning aptitude & skill XP!
            if (child.Traits != null)
                child.Traits.LearningAptitude = Mathf.Clamp01(child.Traits.LearningAptitude + 0.14f);
            var echoSkill = (VillageLife.Jobs.SkillType)(Mathf.Abs(child.Id) % System.Enum.GetValues(typeof(VillageLife.Jobs.SkillType)).Length);
            child.AddXp(echoSkill, 22f);
            string fromName = soul.Realm == (int)AfterlifeRealm55.Heaven ? "Раю" : "Пекла";
            child.History.Add("День " + currentDay + ": переродження (життя #" + lifeNum + ") — душа " + soul.FullName + " із " + fromName + " народилася у " + mother.FirstName);

            if (SelectedSoul == soul) SelectedSoul = null;
            _souls.Remove(soul);
            SaveState();
            if (ViewingRealm != 0) RebuildSoulViews();
            AudioManager.Play2D(AudioManager.Sfx.Chime, 0.7f);
            Notifications.Post("Переродження здійснилось! У " + mother.FirstName + " («" + settlementName + "») народилася дитина " + child.FullName +
                               " — це нове життя #" + lifeNum + " душі " + soul.FullName + "!");
        }

        static List<PastLifeRecord60> BuildTransferredPastLives(AfterlifeSoul55 soul)
        {
            var list = new List<PastLifeRecord60>();
            if (soul.PastLives != null)
            {
                for (int i = 0; i < soul.PastLives.Count; i++)
                    if (soul.PastLives[i] != null) list.Add(soul.PastLives[i]);
            }
            list.Add(new PastLifeRecord60
            {
                LifeNumber = list.Count + 1,
                FullName = soul.FullName,
                SettlementName = string.IsNullOrEmpty(soul.SettlementName) ? "Поселення" : soul.SettlementName,
                AgeAtDeath = soul.AgeAtDeath,
                DiedDay = soul.DiedDay,
                GoodDeeds = soul.GoodDeeds,
                BadDeeds = soul.BadDeeds,
                AfterlifeRealm = soul.Realm == (int)AfterlifeRealm55.Hell ? "Пекло" : "Рай",
                CauseOfDeath = string.IsNullOrEmpty(soul.CauseOfDeath) ? "земний шлях завершено" : soul.CauseOfDeath
            });
            return list;
        }

        /// <summary>Direct return in own body (reincarnate=true now delegates to RequestReincarnation via pregnancy!).</summary>
        public bool ReturnToEarth(AfterlifeSoul55 soul, bool reincarnate)
        {
            if (soul == null || _settlements == null) return false;
            if (reincarnate) return RequestReincarnation(soul);

            SettlementData target = _settlements.GetSettlement(soul.SettlementId);
            if (target == null || target.Erased || target.Population <= 0)
            {
                foreach (var st in _settlements.Settlements)
                    if (st != null && !st.Erased && st.Population > 0) { target = st; break; }
            }
            if (target == null) return false;

            var sp = SpeciesRegistry.Get(string.IsNullOrEmpty(soul.SpeciesId) ? "human" : soul.SpeciesId);
            var v = _settlements.CreateHuman(target.Center, soul.Female ? Gender.Female : Gender.Male, sp, out _);
            if (v == null) return false;

            v.FirstName = string.IsNullOrEmpty(soul.FirstName) ? v.FirstName : soul.FirstName;
            v.FamilyName = string.IsNullOrEmpty(soul.LastName) ? v.FamilyName : soul.LastName;
            v.AgeYears = Mathf.Clamp(soul.AgeAtDeath * 0.45f, 18f, 30f);
            if (soul.Appearance != null && soul.Appearance.Skin.a > 0.05f) v.Appearance = soul.Appearance.Clone();
            v.GoodDeeds = 0;
            v.Misdeeds = 0;
            v.PastLives60 = BuildTransferredPastLives(soul);
            int day = _clock != null ? _clock.State.Day : 1;
            string fromName = soul.Realm == (int)AfterlifeRealm55.Heaven ? "Раю" : "Пекла";
            v.History.Add("День " + day + ": повернення на Землю із " + fromName + " (життя #" + (v.PastLives60.Count + 1) + ")");

            if (SelectedSoul == soul) SelectedSoul = null;
            // Mark any matching grave/corpse on Earth as raised so the same person cannot be resurrected a second time from the cemetery
            MarkEarthRemainsRaised(soul.OriginalVillagerId, soul.FullName);
            _souls.Remove(soul);
            SaveState();
            AudioManager.Play2D(AudioManager.Sfx.Chime, 0.7f);
            Notifications.Post("Повернення на Землю! " + soul.FullName + " із " + fromName + " знову живе в «" + target.Name + "»!", target.Center);
            if (ViewingRealm != 0) RebuildSoulViews();
            return true;
        }

        void MarkEarthRemainsRaised(int villagerId, string fullName)
        {
            if (_settlements == null) return;
            foreach (var st in _settlements.Settlements)
            {
                if (st == null) continue;
                if (st.Graves != null)
                {
                    for (int i = 0; i < st.Graves.Count; i++)
                    {
                        var g = st.Graves[i];
                        if (g != null && !g.Raised && (g.VillagerId == villagerId || (!string.IsNullOrEmpty(fullName) && g.Name == fullName)))
                            g.Raised = true;
                    }
                }
                if (st.Missing != null)
                {
                    for (int i = 0; i < st.Missing.Count; i++)
                    {
                        var m = st.Missing[i];
                        if (m != null && !m.Raised && (m.VillagerId == villagerId || (!string.IsNullOrEmpty(fullName) && m.Name == fullName)))
                            m.Raised = true;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ World Root Setup

        void BuildRealms3D()
        {
            if (_heavenRoot == null)
            {
                _heavenRoot = new GameObject("HeavenRealm60").transform;
                _heavenRoot.position = HeavenOrigin;
                BuildHeavenWorld(_heavenRoot);
                _heavenRoot.gameObject.SetActive(false);
            }
            if (_hellRoot == null)
            {
                _hellRoot = new GameObject("HellRealm60").transform;
                _hellRoot.position = HellOrigin;
                BuildHellWorld(_hellRoot);
                _hellRoot.gameObject.SetActive(false);
            }
            if (_selectionRing == null)
            {
                var b = new MeshBuilder();
                int c = b.Col(new Color(1f, 0.86f, 0.34f), 0.3f, 2.0f);
                for (int i = 0; i < 16; i++)
                {
                    float ang = i * Mathf.PI * 2f / 16f;
                    b.SetTRS(new Vector3(Mathf.Cos(ang), 0.02f, Mathf.Sin(ang)) * 0.62f, Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f), Vector3.one);
                    b.Box(Vector3.zero, new Vector3(0.06f, 0.03f, 0.24f), c);
                }
                _selectionRing = b.Build("AfterlifeSelectionRing").Spawn("AfterlifeSelectionRing", transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
                _selectionRing.SetActive(false);
            }
        }

        void ClearSoulRigs()
        {
            foreach (var kv in _rigs)
            {
                kv.Value.Rig?.DestroyMeshes();
                if (kv.Value.Root != null) Destroy(kv.Value.Root.gameObject);
            }
            _rigs.Clear();
        }

        // ------------------------------------------------------------------ Persistence

        public void SaveState()
        {
            if (_activeSlot69 >= 0) SaveToSlot69(_activeSlot69);
            try
            {
                var blob = BuildBlob69();
                PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(blob));
                PlayerPrefs.Save();
            }
            catch { }
        }

        static readonly string[] s_retroSins68 =
        {
            "байдужість і відсутність добрих справ за все життя",
            "лінощі та ухиляння від спільної праці громади",
            "черствість, жадібність та відмова допомогти ближнім",
            "часті сварки, плітки та підбурювання сусідів",
            "дрібні крадіжки з комори та обман односельців"
        };

        void LoadState()
        {
            try
            {
                string json = PlayerPrefs.GetString(PrefsKey, "");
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
                        if (!blob.Rebalanced68 && s.AgeAtDeath >= 14f)
                        {
                            // Stage 68: Rebalance existing saves where 0-deed or low-deed adults were all sent to Heaven because 0 >= 0
                            int h = Mathf.Abs(s.OriginalVillagerId * 37 + s.SoulId * 13);
                            if (s.GoodDeeds == 0 && s.BadDeeds == 0)
                            {
                                s.BadDeeds = 1 + (h % 2);
                                string sin = s_retroSins68[h % s_retroSins68.Length];
                                s.SinLog67.Add(sin);
                                s.LastMisdeed = sin;
                            }
                            else if (s.BadDeeds == 0 && s.GoodDeeds <= 2 && (h % 10) < 4)
                            {
                                s.BadDeeds = 2;
                                string sin = s_retroSins68[(h / 3) % s_retroSins68.Length];
                                s.SinLog67.Add(sin);
                                s.LastMisdeed = sin;
                            }
                            s.KarmaScore = s.GoodDeeds - s.BadDeeds * 2;
                            if (s.Realm != (int)AfterlifeRealm55.Queue)
                                s.Realm = (int)(ShouldGoToHeaven68(s) ? AfterlifeRealm55.Heaven : AfterlifeRealm55.Hell);
                        }
                    }
                    if (!blob.Rebalanced68) SaveState();
                }
            }
            catch { }
        }
    }
}
