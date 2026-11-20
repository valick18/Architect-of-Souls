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

            // Stage 28: «Розширити плато» paints with the left button held (no camera drag while the brush is active)
            if (Mode == InteractionMode.GodPower && ActivePower == GodPower.Plateau && _god != null)
            {
                if (InputService.LeftPressed && !overUi && GroundUnder(pos, out var g0)) _god.PlateauBegin(_planet.DirectionOf(g0));
                else if (_god.PlateauStroking && InputService.LeftHeld && GroundUnder(pos, out var g1)) _god.PlateauDrag(_planet.DirectionOf(g1));
                if (_god.PlateauStroking && !InputService.LeftHeld) _god.PlateauEnd();
                _pressing = false;
                _dragging = false;
                if (InputService.RightPressed && !overUi) RightClick(pos);
                return;
            }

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
            if (InputService.Pressed(GameAction.Cancel))
            {
                GUIUtility.keyboardControl = 0;
                if (Mode != InteractionMode.Normal) CancelMode(); else { Select(null); SelectBuilding(null); SelectAnimal(null); }   // Stage 25
            }
        }

        // ---------- raycasts ----------

        bool GroundUnder(Vector2 screenPos, out Vector3 point)
        {
            Ray ray = _camera.Cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 100000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                point = hit.point;
                return true;
            }
            point = Vector3.zero;
            return false;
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

        void UpdateHover(Vector2 pos, bool overUi)
        {
            HoverText = null;
            if (overUi || _camera.Level == ZoomLevel.Planet) return;
            var skip = Carried;
            var v = PickUnder<VillagerView>(pos, skip);
            if (v != null && Carried == null)
            {
                HoverText = v.Data.FullName + " · " + ActionInfo.Describe(v.Data) + (v.Data.Pregnant ? " · вагітна" : "") +   // Fix pack 6
                            (ContextMenuRequested != null ? "  (перетягніть, щоб дати роботу; ПКМ: накази)" : "  (перетягніть, щоб дати роботу)");
                return;
            }
            var an = PickUnder<AnimalView>(pos, skip);   // Stage 25: animal hover text
            if (an != null && an.Data != null && an.Data.Alive)
            {
                var ad = an.Data;
                HoverText = ad.Name + (ad.Tame ? " (свійська)" : " (дика)") + " · здоров'я " + Mathf.RoundToInt(ad.Health) + "/" + Mathf.RoundToInt(ad.MaxHealth) + " · клацніть, щоб дізнатися більше";
                return;
            }
            var b = PickUnder<BuildingView>(pos, skip);
            if (b != null) { HoverText = b.Describe(); return; }
            var cem = PickUnder<CemeteryView>(pos, skip);   // Stage 16
            if (cem != null) { HoverText = "Кладовище: клацніть, щоб побачити похованих"; return; }
            var r = PickUnder<ResourceNodeView>(pos, skip);
            if (r != null) HoverText = r.Describe();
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
                if (!GroundUnder(screenPos, out var ground)) return;
                _god.Apply(ActivePower, _planet.DirectionOf(ground), SelectedSpecies, out string message);
                if (message != null) Notifications.Post(message);
                return;
            }
            var v = VillagerUnder(screenPos);
            var animal = v == null ? PickUnder<AnimalView>(screenPos, null) : null;   // Stage 25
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

        /// <summary>Stage 25: selects an animal (null clears). Selecting one deselects the villager and the building.</summary>
        public void SelectAnimal(AnimalView a)
        {
            if (a != null)
            {
                Select(null);
                SelectedBuilding = null;
            }
            SelectedAnimal = a;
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
