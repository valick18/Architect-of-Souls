using System;
using UnityEngine;
using VillageLife.Animals;
using VillageLife.Buildings;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.God;
using VillageLife.Graphics;
using VillageLife.Jobs;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Interaction
{
    public enum InteractionMode { Normal, CreateLife, GodPower, Relocate }

    /// <summary>What a right click opened a context menu on.</summary>
    public enum ContextTargetKind { Villager, Building, Ground }

    /// <summary>Right click request for the context menu (UI.ContextMenuPanel).</summary>
    public struct ContextRequest
    {
        public ContextTargetKind Kind;
        public VillagerView Villager;
        public BuildingView Building;
        /// <summary>Surface direction under the pointer (Ground; also set for the others when the ground was hit).</summary>
        public Vector3 Direction;
        /// <summary>Pointer position in screen pixels (bottom-left origin).</summary>
        public Vector2 ScreenPosition;
    }

    /// <summary>
    /// All pointer/keyboard interaction with the world: selection, hover info, the god's hand (drag a villager
    /// and drop it on a tree, bush, fishing spot or building site to give it that job, or on the ground to move
    /// it), drag-to-rotate the globe, right-click move orders, god powers, time hotkeys and life creation.
    /// </summary>
    public sealed class InteractionController : MonoBehaviour
    {
        const float DragThreshold = 6f;

        PlanetCamera _camera;
        SettlementManager _settlements;
        Planet _planet;
        SimulationClock _clock;
        GodPowers _god;
        Vector2 _pressPos;
        bool _pressing, _dragging;
        float _plateauDragAt51;
        VillagerView _pressVillager;
        readonly RaycastHit[] _hits = new RaycastHit[32];

        public InteractionMode Mode { get; private set; }
        public GodPower ActivePower { get; private set; }
        public VillagerView Selected { get; private set; }
        public VillagerView Carried { get; private set; }
        public BuildingView SelectedBuilding { get; private set; }
        /// <summary>Stage 25: the animal (wild or tame) the god clicked; AnimalPanel shows its info.</summary>
        public AnimalView SelectedAnimal { get; private set; }
        public string HoverText { get; private set; }
        public bool HasSite { get; private set; }
        public Vector3 SiteDirection { get; private set; }
        public SiteReport Site { get; private set; }
        public SpeciesDefinition SelectedSpecies { get; set; }
        /// <summary>Stage 23: the person the god is moving (Relocate mode) and whether a new settlement is founded.</summary>
        public VillagerData RelocateTarget { get; private set; }
        public bool RelocateFound { get; private set; }
        public GodPowers God => _god;
        public PlanetCamera CameraRig => _camera;
        public event Action<VillagerView> SelectionChanged;
        /// <summary>Right click on a villager, a building, or the ground with nobody selected. Without a subscriber
        /// right click keeps the old behaviour (move order for the selected villager).</summary>
        public event Action<ContextRequest> ContextMenuRequested;

        public void Init(PlanetCamera camera, SettlementManager settlements, Planet planet, SimulationClock clock, SpeciesDefinition defaultSpecies, GodPowers god)
        {
            _camera = camera;
            _settlements = settlements;
            _planet = planet;
            _clock = clock;
            _god = god;
            SelectedSpecies = defaultSpecies;
            _settlements.VillagerRemoved += v =>
            {
                if (Selected != null && Selected.Data == v) Select(null);
                if (Carried != null && Carried.Data == v) Carried = null;
            };
        }

        void Update()
        {
            if (_camera == null) return;
            if (VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife)
            {
                HoverText = null;
                _pressing = false;
                _dragging = false;
                return;
            }
            if (SelectedAnimal != null && (SelectedAnimal.Data == null || !SelectedAnimal.Data.Alive || SelectedAnimal.Data.State == AnimalState.Dead)) SelectedAnimal = null;   // Stage 25
            if (Possession.PossessionController.Instance != null && Possession.PossessionController.Instance.IsActive)
            {
                // The god is inside a villager's body: PossessionController owns all input (incl. the Possess hotkey).
                HoverText = null;
                if (Carried != null) { var c = Carried; Carried = null; if (c.Data != null) { c.Data.Carried = false; _settlements.PlaceVillager(c.Data, c.Data.Position, out _); } }
                _pressing = false;
                _dragging = false;
                _pressVillager = null;
                return;
            }
            HandleHotkeys();
            Vector2 pos = InputService.PointerPosition;
            bool overUi = UiBlocker.IsPointerOverUi;
            UpdateHover(pos, overUi);

            // Stage 28 + 67: continuous hold-LMB brush painting for Plateau AND all landscape/climate tools!
            if (Mode == InteractionMode.GodPower && ActivePower == GodPower.Plateau && _god != null)
            {
                if (InputService.LeftPressed && !overUi && GroundUnder(pos, out var g0)) _god.PlateauBegin(_planet.DirectionOf(g0));
                else if (_god.PlateauStroking && InputService.LeftHeld && Time.unscaledTime >= _plateauDragAt51 && GroundUnder(pos, out var g1))
                {
                    _plateauDragAt51 = Time.unscaledTime + 0.11f;   // Stage 51: smooth throttled brush drag without lag
                    _god.PlateauDrag(_planet.DirectionOf(g1));
                }
                if (_god.PlateauStroking && !InputService.LeftHeld) _god.PlateauEnd();
                _pressing = false;
                _dragging = false;
                if (InputService.RightPressed && !overUi) RightClick(pos);
                return;
            }
            if (Mode == InteractionMode.GodPower && _god != null && GodPowers.IsLandscapeBrush67(ActivePower))
            {
                if (InputService.LeftPressed && !overUi && GroundUnder(pos, out var b0)) _god.LandscapeBrushBegin67(ActivePower, _planet.DirectionOf(b0));
                else if (_god.BrushStroking67 && InputService.LeftHeld && GroundUnder(pos, out var b1)) _god.LandscapeBrushDrag67(ActivePower, _planet.DirectionOf(b1));
                if (_god.BrushStroking67 && !InputService.LeftHeld) _god.LandscapeBrushEnd67();
                _pressing = false;
                _dragging = false;
                if (InputService.RightPressed && !overUi) RightClick(pos);
                return;
            }
            if (_god != null && _god.BrushStroking67) _god.LandscapeBrushEnd67();

            if (InputService.LeftPressed && !overUi)
            {
                _pressing = true;
                _dragging = false;
                _pressPos = pos;
                _pressVillager = Mode == InteractionMode.Normal ? VillagerUnder(pos) : null;
                if (_pressVillager != null && _pressVillager.Data != null && _pressVillager.Data.Possessed) _pressVillager = null;
            }
            if (_pressing && InputService.LeftHeld)
            {
                if (!_dragging && (pos - _pressPos).magnitude > DragThreshold)
                {
                    _dragging = true;
                    if (_pressVillager != null) PickUp(_pressVillager);
                }
                if (_dragging)
                {
                    if (Carried != null) MoveCarried(pos);
                    else _camera.PanPixels(InputService.PointerDelta);
                }
            }
            if (_pressing && InputService.LeftReleased)
            {
                if (Carried != null) Drop(pos);
                else if (!_dragging) Click(pos);
                _pressing = false;
                _dragging = false;
                _pressVillager = null;
            }
            if (InputService.RightPressed && !overUi) RightClick(pos);
        }

        void HandleHotkeys()
        {
            var t = _clock.State;
            if (InputService.Pressed(GameAction.Pause)) t.TogglePause();
            if (InputService.Pressed(GameAction.Speed1)) t.SetSpeedIndex(1);
            if (InputService.Pressed(GameAction.Speed2)) t.SetSpeedIndex(2);
            if (InputService.Pressed(GameAction.Speed4)) t.SetSpeedIndex(3);
            if (InputService.Pressed(GameAction.Speed8)) t.SetSpeedIndex(4);
            if (InputService.Pressed(GameAction.FocusSelected)) FocusOnSelected();
            if (InputService.Pressed(GameAction.CreateMan)) TogglePower(GodPower.CreateMan);
            if (InputService.Pressed(GameAction.CreateWoman)) TogglePower(GodPower.CreateWoman);
            if (InputService.Pressed(GameAction.CreateLife))
            {
                if (Mode == InteractionMode.CreateLife) CancelCreateLife(); else BeginCreateLife();
            }
            // Stage 67: press G while an animal is selected (or currently possessed) to possess / exit the animal just like villagers!
            if (Mode == InteractionMode.Normal && InputService.Pressed(GameAction.Possess) && Selected == null)
            {
                var am = VillageLife.Animals.AnimalManager.Instance;
                if (am != null)
                {
                    if (am.PossessedAnimalId48 >= 0)
                    {
                        am.PossessedAnimalId48 = -1;
                        Notifications.Post("Ви залишили тіло тварини");
                    }
                    else if (SelectedAnimal != null && SelectedAnimal.Data != null && SelectedAnimal.Data.Alive)
                    {
                        am.TogglePossessAnimal48(SelectedAnimal.Data);
                        if (am.PossessedAnimalId48 == SelectedAnimal.Data.Id)
                        {
                            FocusOnSelectedAnimal();
                            Notifications.Post("Ви вселилися у тварину: " + SelectedAnimal.Data.Name + " (WASD — рух, G або Esc — вийти)");
                        }
                    }
                }
            }
            if (InputService.Pressed(GameAction.Cancel))
            {
                GUIUtility.keyboardControl = 0;
                if (Mode != InteractionMode.Normal) CancelMode(); else { Select(null); SelectBuilding(null); SelectAnimal(null); }   // Stage 25
            }
        }

        // ---------- raycasts ----------

        bool GroundUnder(Vector2 screenPos, out Vector3 point) => GroundUnder(_camera.Cam.ScreenPointToRay(screenPos), out point, out _);

        /// <summary>
        /// Stage 30 (task part 4): the visible surface under the pointer. The nearest hit of the planet's own ground counts
        /// (any other solid collider only when no ground is hit), and over water or a deck the point is moved up from the
        /// sea or lake bed to the water surface / planks the player sees (the bed under the water was hit before, so at an
        /// angle the point slid away from the cursor).
        /// </summary>
        bool GroundUnder(Ray ray, out Vector3 point, out float distance)
        {
            int n = Physics.RaycastNonAlloc(ray, _hits, 100000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int best = -1, any = -1;
            for (int i = 0; i < n; i++)
            {
                if (any < 0 || _hits[i].distance < _hits[any].distance) any = i;
                if (_planet.IsTerrain(_hits[i].collider) && (best < 0 || _hits[i].distance < _hits[best].distance)) best = i;
            }
            if (best < 0) best = any;
            if (best < 0) { point = Vector3.zero; distance = 0f; return false; }
            point = _hits[best].point;
            distance = _hits[best].distance;
            SurfaceOverWater30(ray, ref point, ref distance);
            return true;
        }

        void SurfaceOverWater30(Ray ray, ref Vector3 point, ref float distance)
        {
            var data = _planet.Data;
            Vector3 c = _planet.Center;
            Vector3 dir = (point - c).normalized;
            float surface;
            if (Walkways.TryHeight(dir, data.Radius, out float deck)) surface = data.Radius + deck;
            else if (data.IsWaterRaw(dir)) surface = data.Radius + Mathf.Max(0f, data.WaterLevelAt(dir));
            else return;
            if ((point - c).magnitude >= surface - 0.01f) return;
            Vector3 oc = ray.origin - c;
            float b = Vector3.Dot(oc, ray.direction);
            float disc = b * b - (oc.sqrMagnitude - surface * surface);
            if (disc < 0f) return;
            float t = -b - Mathf.Sqrt(disc);
            if (t <= 0f || t >= distance) return;
            point = ray.GetPoint(t);
            distance = t;
        }

        /// <summary>
        /// Stage 30 (task part 4): where a god power lands. Cause of the misses: the old ray ignored trigger colliders, so
        /// with the cursor on a person, a tree crown or a roof it went on and hit the ground behind the object (at a 45 deg
        /// camera a crown 6 units high put the point 6 units behind the tree, out of the 1.3-1.5 unit reach of the bolt).
        /// Now a person / animal (first), a tree or rock, or a house under the pointer and in front of the ground is the
        /// aim: the power lands at its foot and AimTarget names it, so the lightning strikes exactly that object.
        /// </summary>
        bool AimUnder30(Vector2 screenPos, out Vector3 dir)
        {
            AimTarget.Clear();
            Ray ray = _camera.Cam.ScreenPointToRay(screenPos);
            if (!GroundUnder(ray, out var ground, out float groundDist)) { dir = Vector3.zero; return false; }
            dir = _planet.DirectionOf(ground);
            int n = Physics.RaycastNonAlloc(ray, _hits, groundDist + 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            int bestTier = 99;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var col = _hits[i].collider;
                if (col == null) continue;
                int tier = 99, id = -1;
                AimKind kind = AimKind.None;
                Vector3 at = Vector3.zero;
                var vv = col.GetComponentInParent<VillagerView>();
                var av = vv == null ? col.GetComponentInParent<AnimalView>() : null;
                var rv = vv == null && av == null ? col.GetComponentInParent<ResourceNodeView>() : null;
                var bv = vv == null && av == null && rv == null ? col.GetComponentInParent<BuildingView>() : null;
                if (vv != null && vv.Data != null && vv.Data.Alive && !vv.Data.Possessed && !vv.Data.Carried && !vv.Data.InArms)
                { tier = 0; kind = AimKind.Villager; id = vv.Data.Id; at = _planet.DirectionOf(vv.transform.position); }
                else if (av != null && av.Data != null && av.Data.Alive)
                { tier = 0; kind = AimKind.Animal; id = av.Data.Id; at = _planet.DirectionOf(av.transform.position); }
                else if (rv != null && rv.Node != null && (rv.Node.Type == ResourceType.Wood || rv.Node.Type == ResourceType.Stone))
                { tier = 1; kind = AimKind.Node; id = rv.Node.Id; at = rv.Node.Position.normalized; }
                else if (bv != null && bv.Data != null)
                { tier = 2; kind = AimKind.Building; id = bv.Data.Id; at = bv.Data.Position.normalized; }
                if (kind == AimKind.None) continue;
                if (tier > bestTier || (tier == bestTier && _hits[i].distance >= bestDist)) continue;
                bestTier = tier;
                bestDist = _hits[i].distance;
                dir = at;
                AimTarget.Set(kind, id, at);
            }
            return true;
        }

        /// <summary>Nearest pickable thing under the pointer (villager, building, resource), ignoring 'skip'.</summary>
        T PickUnder<T>(Vector2 screenPos, Component skip) where T : Component
        {
            Ray ray = _camera.Cam.ScreenPointToRay(screenPos);
            int n = Physics.RaycastNonAlloc(ray, _hits, 100000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            T best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider.GetComponentInParent<T>();
                if (c == null || (skip != null && c.gameObject == skip.gameObject)) continue;
                if (_hits[i].distance < bestDist) { bestDist = _hits[i].distance; best = c; }
            }
            return best;
        }

        VillagerView VillagerUnder(Vector2 screenPos) => PickUnder<VillagerView>(screenPos, null);

        /// <summary>Stage 52 + 67: raycast + generous 44px screen-space fallback so ANY visible animal selects cleanly on click.</summary>
        AnimalView AnimalUnder52(Vector2 screenPos)
        {
            var hit = PickUnder<AnimalView>(screenPos, null);
            if (hit != null && hit.Data != null && hit.Data.Alive) return hit;
            var am = VillageLife.Animals.AnimalManager.Instance;
            if (am == null || _camera == null || _camera.Cam == null) return null;
            AnimalView best = null;
            float bestSqr = 44f * 44f;
            foreach (var av in am.ActiveViews52)
            {
                if (av == null || av.Data == null || !av.Data.Alive || !av.gameObject.activeInHierarchy) continue;
                Vector3 sp = _camera.Cam.WorldToScreenPoint(av.transform.position + av.transform.up * 0.45f);
                if (sp.z <= 0f || sp.z > AnimalView.HideDistance) continue;
                float dx = sp.x - screenPos.x, dy = sp.y - screenPos.y;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestSqr) { bestSqr = d2; best = av; }
            }
            return best;
        }

        float _hoverTimer68;
        Vector2 _lastHoverPos68;

        void UpdateHover(Vector2 pos, bool overUi)
        {
            if (overUi || _camera.Level == ZoomLevel.Planet) { HoverText = null; return; }
            _hoverTimer68 -= Time.unscaledDeltaTime;
            if (_hoverTimer68 > 0f && (pos - _lastHoverPos68).sqrMagnitude < 36f) return;
            _hoverTimer68 = 0.09f;
            _lastHoverPos68 = pos;
            HoverText = null;
            var skip = Carried;

            // Stage 68: Single raycast pass for Villager, Animal, Building, Cemetery, and ResourceNode (replaces 5 separate 100,000m raycasts per frame!)
            Ray ray = _camera.Cam.ScreenPointToRay(pos);
            int n = Physics.RaycastNonAlloc(ray, _hits, 100000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            VillagerView bestV = null; float distV = float.MaxValue;
            AnimalView bestA = null; float distA = float.MaxValue;
            BuildingView bestB = null; float distB = float.MaxValue;
            CemeteryView bestC = null; float distC = float.MaxValue;
            ResourceNodeView bestR = null; float distR = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var col = _hits[i].collider;
                if (col == null) continue;
                float d = _hits[i].distance;
                if (d < distV)
                {
                    var vv = col.GetComponentInParent<VillagerView>();
                    if (vv != null && (skip == null || vv.gameObject != skip.gameObject)) { bestV = vv; distV = d; continue; }
                }
                if (d < distA)
                {
                    var av = col.GetComponentInParent<AnimalView>();
                    if (av != null && av.Data != null && av.Data.Alive) { bestA = av; distA = d; continue; }
                }
                if (d < distB)
                {
                    var bv = col.GetComponentInParent<BuildingView>();
                    if (bv != null && (skip == null || bv.gameObject != skip.gameObject)) { bestB = bv; distB = d; continue; }
                }
                if (d < distC)
                {
                    var cv = col.GetComponentInParent<CemeteryView>();
                    if (cv != null && (skip == null || cv.gameObject != skip.gameObject)) { bestC = cv; distC = d; continue; }
                }
                if (d < distR)
                {
                    var rv = col.GetComponentInParent<ResourceNodeView>();
                    if (rv != null && (skip == null || rv.gameObject != skip.gameObject)) { bestR = rv; distR = d; }
                }
            }

            if (bestV != null && Carried == null)
            {
                HoverText = bestV.Data.FullName + " · " + ActionInfo.Describe(bestV.Data) + (bestV.Data.Pregnant ? " · вагітна" : "") +   // Fix pack 6
                            (ContextMenuRequested != null ? "  (перетягніть, щоб дати роботу; ПКМ: накази)" : "  (перетягніть, щоб дати роботу)");
                return;
            }
            if (bestA != null)
            {
                var ad = bestA.Data;
                HoverText = ad.Name + (ad.Tame ? " (свійська)" : " (дика)") + " · здоров'я " + Mathf.RoundToInt(ad.Health) + "/" + Mathf.RoundToInt(ad.MaxHealth) + " · ЛКМ: обрати · G: вселитися";
                return;
            }
            if (bestB != null) { HoverText = bestB.Describe(); return; }
            if (bestC != null) { HoverText = "Кладовище: клацніть, щоб побачити похованих"; return; }
            if (bestR != null) HoverText = bestR.Describe();
        }

        // ---------- god's hand ----------

        void PickUp(VillagerView v)
        {
            if (v == null || v.Data == null || v.Data.Possessed) return;   // the god's own body cannot be picked up
            Carried = v;
            Select(v);
            _settlements.SetCarried(v.Data, true);
            v.CarryWorldPosition = v.transform.position + _planet.DirectionOf(v.transform.position) * 2.5f;
        }

        void MoveCarried(Vector2 pos)
        {
            if (!GroundUnder(pos, out var p)) return;
            Vector3 up = _planet.DirectionOf(p);
            Carried.CarryWorldPosition = p + up * 2.5f;
        }

        void Drop(Vector2 pos)
        {
            var v = Carried;
            Carried = null;
            var data = v.Data;
            var node = PickUnder<ResourceNodeView>(pos, v);
            var site = PickUnder<BuildingView>(pos, v);
            string reason = null;
            bool ok = false;
            if (site != null && site.Data.UnderConstruction)
            {
                PlaceNear(data, site.Data.Position);
                ok = _settlements.AssignBuild(data, site.Data, out reason);
                if (ok) Notifications.Post(data.FirstName + " будує: " + site.Data.Name);
            }
            else if (node != null && node.Node != null)
            {
                PlaceNear(data, node.Node.Position);
                ok = _settlements.AssignTask(data, node.Node, TaskPriority.High, out reason);
                if (ok) Notifications.Post(data.FirstName + ": нове завдання (" + ResourceInfo.GetName(node.Node.Type) + ")");
            }
            else if (GroundUnder(pos, out var p))
            {
                ok = _settlements.PlaceVillager(data, _planet.DirectionOf(p), out reason);
            }
            if (data.Carried) _settlements.PlaceVillager(data, data.Position, out _);
            data.Carried = false;
            if (!ok && reason != null) Notifications.Post(reason);
        }

        void PlaceNear(VillagerData v, Vector3 target)
        {
            Vector3 d = SphericalMath.MoveTowards(target, v.Position, 2.2f / _planet.Data.Radius);
            if (!_settlements.PlaceVillager(v, d, out _)) v.Carried = false;
        }

        // ---------- clicks ----------

        void Click(Vector2 screenPos)
        {
            if (Mode == InteractionMode.CreateLife)
            {
                if (GroundUnder(screenPos, out var ground)) SetSite(_planet.DirectionOf(ground));
                return;
            }
            if (Mode == InteractionMode.Relocate)
            {
                // Stage 23: the god points where the person (and the family) should live
                if (!GroundUnder(screenPos, out var spot)) return;
                var who = RelocateTarget;
                if (who == null || !who.Alive) { CancelMode(); return; }
                bool ok = _settlements.GodRelocate(who, _planet.DirectionOf(spot), RelocateFound, out string msg);
                if (msg != null) Notifications.Post(msg);
                if (ok)
                {
                    CancelMode();
                    var view = _settlements.GetView(who.Id);
                    if (view != null) Follow(view);
                }
                return;
            }
            if (Mode == InteractionMode.GodPower)
            {
                // Stage 30: the power lands exactly on what is under the pointer (see AimUnder30)
                if (!AimUnder30(screenPos, out var aim)) return;
                _god.Apply(ActivePower, aim, SelectedSpecies, out string message);
                AimTarget.Clear();
                if (message != null) Notifications.Post(message);
                return;
            }
            var v = VillagerUnder(screenPos);
            var animal = v == null ? AnimalUnder52(screenPos) : null;   // Stage 25 + 52: reliable animal selection for possession
            if (animal != null && (animal.Data == null || !animal.Data.Alive)) animal = null;
            SelectBuilding(v == null && animal == null ? PickUnder<BuildingView>(screenPos, null) : null);
            Select(v);
            SelectAnimal(animal);   // Stage 25 (clears villager and building when set; null = empty ground)
            if (v == null && animal == null && SelectedBuilding == null)   // Stage 16: the cemetery window
            {
                var statue = PickUnder<VillageLife.Graphics.StatueView>(screenPos, null);   // Stage 27: whose memorial and for what
                if (statue != null && statue.Record != null) { VillageLife.UI.StatuePanel.Open(statue.Record); return; }
                var cemetery = PickUnder<CemeteryView>(screenPos, null);
                if (cemetery != null && cemetery.SettlementId >= 0) VillageLife.UI.CemeteryPanel.Open(cemetery.SettlementId, cemetery.Yard);
            }
        }

        public void SelectBuilding(BuildingView b)
        {
            SelectedBuilding = b;
            if (b != null) SelectedAnimal = null;   // Stage 25
        }

        /// <summary>Stage 25 + 67: selects an animal (null clears) and toggles its 3D selection ring.</summary>
        public void SelectAnimal(AnimalView a)
        {
            if (SelectedAnimal != null && SelectedAnimal != a) SelectedAnimal.SetSelected67(false);
            if (a != null)
            {
                Select(null);
                SelectedBuilding = null;
            }
            SelectedAnimal = a;
            if (SelectedAnimal != null) SelectedAnimal.SetSelected67(true);
        }

        /// <summary>Stage 25: the camera follows the selected animal.</summary>
        public void FocusOnSelectedAnimal()
        {
            if (SelectedAnimal == null || SelectedAnimal.Data == null) return;
            _camera.FocusOn(SelectedAnimal.Data.Position, Mathf.Min(_camera.Altitude, _camera.SettlementAltitude * 0.6f), SelectedAnimal.transform);
        }

        void RightClick(Vector2 screenPos)
        {
            if (Mode == InteractionMode.GodPower || Mode == InteractionMode.Relocate) { CancelMode(); return; }
            if (Mode != InteractionMode.Normal) return;
            if (ContextMenuRequested != null && TryContextMenu(screenPos)) return;
            if (Selected == null) return;
            if (!GroundUnder(screenPos, out var p)) return;
            Vector3 dir = _planet.DirectionOf(p);
            var home = _settlements.GetSettlement(Selected.Data.SettlementId);
            if (home != null && SphericalMath.ArcDistance(dir, home.Center, _planet.Data.Radius) > home.Radius * 3f)
            {
                Notifications.Post(Selected.Data.FirstName + ": занадто далеко від поселення");
                return;
            }
            if (!_settlements.GodOrderMove(Selected.Data, dir))
                Notifications.Post(Selected.Data.FirstName + ": туди неможливо пройти (вода)");
        }

        /// <summary>Opens the context menu for what is under the pointer. False = do the plain move order instead.</summary>
        bool TryContextMenu(Vector2 screenPos)
        {
            if (_camera.Level == ZoomLevel.Planet) return false;
            var req = new ContextRequest { ScreenPosition = screenPos };
            if (GroundUnder(screenPos, out var ground)) req.Direction = _planet.DirectionOf(ground);
            var v = VillagerUnder(screenPos);
            if (v != null && v.Data != null && v.Data.Alive)
            {
                req.Kind = ContextTargetKind.Villager;
                req.Villager = v;
                Select(v);
                ContextMenuRequested(req);
                return true;
            }
            var b = PickUnder<BuildingView>(screenPos, null);
            if (b != null && b.Data != null)
            {
                req.Kind = ContextTargetKind.Building;
                req.Building = b;
                ContextMenuRequested(req);
                return true;
            }
            if (Selected != null || req.Direction == Vector3.zero) return false;   // keep the move order
            req.Kind = ContextTargetKind.Ground;
            ContextMenuRequested(req);
            return true;
        }

        /// <summary>Selects the villager and lets the camera follow it.</summary>
        public void Follow(VillagerView view)
        {
            if (view == null) return;
            Select(view);
            FocusOnSelected();
        }

        public void Select(VillagerView view)
        {
            if (Selected == view) return;
            if (Selected != null) Selected.SetSelected(false);
            Selected = view;
            if (view != null) { SelectedBuilding = null; SelectedAnimal = null; }   // Stage 25
            if (view != null) view.SetSelected(true);
            SelectionChanged?.Invoke(view);
        }

        public void FocusOnSelected()
        {
            if (Selected == null) return;
            _camera.FocusOn(Selected.Data.Position, Mathf.Min(_camera.Altitude, _camera.SettlementAltitude * 0.6f), Selected.transform);
        }

        // ---------- modes ----------

        public void TogglePower(GodPower p)
        {
            if (Mode == InteractionMode.GodPower && ActivePower == p) { CancelMode(); return; }
            if (_god != null) _god.CancelPending();   // Fix pack 6: a new power forgets the first click of a two-click power
            Select(null);
            HasSite = false;
            Mode = InteractionMode.GodPower;
            ActivePower = p;
        }

        /// <summary>Stage 23: the next left click on the ground chooses where the person moves (or founds a village).</summary>
        public void BeginRelocate(VillagerData v, bool foundNew)
        {
            if (v == null || !v.Alive) return;
            Mode = InteractionMode.Relocate;
            ActivePower = GodPower.None;
            HasSite = false;
            RelocateTarget = v;
            RelocateFound = foundNew;
            Notifications.Post(foundNew ? "Клацніть на землі, де " + v.FirstName + " заснує нове поселення (ПКМ або Esc — скасувати)"
                                        : "Клацніть у поселенні, куди переселити " + v.FirstName + " (ПКМ або Esc — скасувати)");
        }

        public void CancelMode()
        {
            if (_god != null) _god.CancelPending();   // Fix pack 6
            RelocateTarget = null;
            Mode = InteractionMode.Normal;
            ActivePower = GodPower.None;
            HasSite = false;
        }

        public void BeginCreateLife()
        {
            Select(null);
            Mode = InteractionMode.CreateLife;
            ActivePower = GodPower.None;
            HasSite = false;
        }

        public void CancelCreateLife() => CancelMode();

        public void SetSite(Vector3 dir)
        {
            SiteDirection = dir.normalized;
            Site = SiteEvaluator.Evaluate(_planet.Data, SiteDirection, SelectedSpecies, _clock.State.YearProgress);
            HasSite = true;
        }

        public SettlementData ConfirmCreateLife(int founders, string name)
        {
            if (!HasSite) return null;
            if (!_settlements.CanFoundAt(SiteDirection, out string reason))
            {
                Notifications.Post(reason);
                return null;
            }
            var s = _settlements.Found(SiteDirection, founders, name, SelectedSpecies);
            _planet.TryGetGround(SiteDirection, out var ground, out _);
            DivineEffect.Beam(ground, SiteDirection, new Color(1f, 0.9f, 0.6f, 0.8f), 3f);
            CancelMode();
            _camera.FocusOn(s.Center, _camera.SettlementAltitude);
            return s;
        }
    }
}
