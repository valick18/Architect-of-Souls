using System.Collections.Generic;
using UnityEngine;
using VillageLife.Graphics;
using VillageLife.Jobs;
using VillageLife.Villagers;

namespace VillageLife.Buildings
{
    /// <summary>
    /// Stage 33/34: what villagers do at and in some buildings, as the building view shows it.
    /// - Well: the water place of a well is known (IsWellNode33), so a drinker there draws water with the windlass
    ///   (VillagerView.WellDrawPose33). Stage 34: the rope and the bucket are real moving parts: while somebody turns the
    ///   crank the bucket goes down into the shaft and comes up again (WellBusy34 carries the phase of the drawer).
    /// - Watchtower: the sentry (the tower's worker) stands on the platform at the top, not at the foot of the tower.
    /// - School: the pupils sit on the benches inside, facing the blackboard, the teacher stands at the blackboard.
    /// </summary>
    public sealed partial class BuildingView
    {
        public static readonly HashSet<int> WellNodes33 = new HashSet<int>();
        /// <summary>Stage 34: water place id -> (Time.time of the last frame somebody drew water there, phase 0..1).</summary>
        public static readonly Dictionary<int, Vector2> WellBusy34 = new Dictionary<int, Vector2>();
        static readonly Dictionary<int, Vector3> TowerDecks34 = new Dictionary<int, Vector3>();
        static readonly Dictionary<int, Vector3> TowerFeet34 = new Dictionary<int, Vector3>();
        Transform _rope34, _bucket34;
        int _guard34 = -1;
        const float RestRope34 = 0.22f, DeepRope34 = 1.3f, Axle34 = 1.38f;

        public static bool IsWellNode33(int nodeId) => nodeId >= 0 && WellNodes33.Contains(nodeId);

        void NoteWell33()
        {
            if (Data == null) return;
            if (Data.Type == BuildingType.Watchtower) { UpdateTower34(); return; }
            if (Data.Type != BuildingType.Well || Data.Burned) return;
            if (Data.NodeId >= 0) WellNodes33.Add(Data.NodeId);
            if (_model == null || Data.UnderConstruction) return;
            if (_rope34 == null || _bucket34 == null || _rope34.parent != _model.transform)
            {
                if (_rope34 != null) Destroy(_rope34.gameObject);
                if (_bucket34 != null) Destroy(_bucket34.gameObject);
                _rope34 = AssetLibrary.WellRope34().Spawn("Rope34", _model.transform, new Vector3(0f, Axle34, 0f), Quaternion.identity, Vector3.one, false).transform;
                _bucket34 = AssetLibrary.WellBucket34().Spawn("Bucket34", _model.transform, new Vector3(0f, Axle34 - RestRope34, 0f), Quaternion.identity, Vector3.one).transform;
            }
            float len = RestRope34;
            if (Data.NodeId >= 0 && WellBusy34.TryGetValue(Data.NodeId, out var busy) && Time.time - busy.x < 0.5f)
            {
                float f = busy.y;
                if (f < 0.36f) len = Mathf.Lerp(RestRope34, DeepRope34, Mathf.SmoothStep(0f, 1f, f / 0.36f));                  // down into the shaft
                else if (f < 0.72f) len = Mathf.Lerp(DeepRope34, RestRope34, Mathf.SmoothStep(0f, 1f, (f - 0.36f) / 0.36f));   // up, full
            }
            _rope34.localScale = new Vector3(1f, len, 1f);
            _bucket34.localPosition = new Vector3(0f, Axle34 - len, 0f);
        }

        void UpdateTower34()
        {
            int w = Data.Usable && !Data.Burned && !Data.UnderConstruction ? Data.WorkerId : -1;
            if (_guard34 >= 0 && _guard34 != w) { TowerDecks34.Remove(_guard34); TowerFeet34.Remove(_guard34); }
            _guard34 = w;
            if (w < 0 || _model == null) return;
            TowerDecks34[w] = _model.transform.TransformPoint(new Vector3(0.3f, 5.27f, 0.3f));
            TowerFeet34[w] = transform.position;
        }

        /// <summary>Stage 34: the sentry of a watchtower (its worker, held at the tower) stands on the platform.</summary>
        public static bool TryGuardSpot34(VillagerData d, Vector3 ground, out Vector3 deck)
        {
            deck = ground;
            if (d == null || d.Phase != ActionPhase.Performing || d.Action != ActionType.Idle) return false;
            if (!TowerDecks34.TryGetValue(d.Id, out var top) || !TowerFeet34.TryGetValue(d.Id, out var foot)) return false;
            if ((foot - ground).sqrMagnitude > 25f) return false;
            deck = top;
            return true;
        }

        /// <summary>Stage 34 (report «діти повинні сидіти прямо в школі на уроках, а не біля школи»): a pupil at a lesson
        /// sits on a bench inside the school, facing the blackboard on the back wall; the teacher stands at the blackboard.</summary>
        public static bool TrySchoolSeat34(VillagerData d, out Vector3 position, out Vector3 forward)
        {
            position = Vector3.zero;
            forward = Vector3.forward;
            if (d == null || d.Action != ActionType.Study || d.Phase != ActionPhase.Performing || d.TargetBuildingId < 0) return false;
            var view = HousePeek.ViewOf(d.TargetBuildingId);
            if (view == null || view.Data == null || view.Data.Type != BuildingType.School || view._model == null || view.Data.Burned) return false;
            var t = view._model.transform;
            const float hz = 1.8f;
            Vector3 local;
            if (d.Profession == Profession.Scholar)
            {
                local = new Vector3(0.75f, 0.05f, -hz + 0.8f);
                forward = t.TransformDirection(Vector3.forward);
            }
            else
            {
                int slot = Mathf.Abs(d.Id * 7) % 12;
                float row = slot / 4 == 0 ? -0.3f : slot / 4 == 1 ? 0.35f : 1.0f;   // the three benches of AssetLibrary.School
                local = new Vector3(-0.35f + ((slot % 4) - 1.5f) * 0.55f, 0.3f, row + 0.1f);
                forward = t.TransformDirection(Vector3.back);
            }
            position = t.TransformPoint(local);
            return true;
        }
    }
}
