using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.World;

namespace VillageLife.Villagers
{
    /// <summary>Stage 12: a body lying where the villager died, until it is buried (or the god resurrects it).</summary>
    [Serializable]
    public sealed class CorpseRecord
    {
        public int VillagerId;
        public int SettlementId;
        public string Name;
        public string Cause;
        public float AgeYears;
        public bool Female;
        public Vector3 Position;
        public float HeadingDeg;
        public int DiedDay;
        public double DiedAt;
        public string Json;           // the full VillagerData at the moment of death (for resurrection)
        /// <summary>Stage 27: 0 a body, 1 the body lay unburied so long that only the bones are left (a skeleton).</summary>
        public int Decay;
        /// <summary>Stage 27: when it became a skeleton (game minutes); a couple of days later it is gone for good.</summary>
        public double SkeletonAt;
        /// <summary>Stage 27: the village knows about this body (it lies in the village or somebody came across it).</summary>
        public bool Found;
        // Stage 30: the state of a funeral under way is saved (it started again from nothing after a reload)
        public int CarrierId = -1;
        public int Phase;          // 0 waiting / undertaker walking, 1 carried, 2 being buried
        public float PhaseMinutes;
        public List<int> Mourners;
        /// <summary>Stage 13: the grave plot reserved for this body (cemetery index and slot inside it).</summary>
        public int Yard, Slot;
        public bool HasPlot;
        /// <summary>Stage 14: the second pallbearer (-1 = none), the god's body carries it, the village was called.</summary>
        public int HelperId = -1;
        [NonSerialized] public bool ByGod;
        /// <summary>Stage 16: the other pallbearers (front right, back left, back right) and the way the coffin faces.</summary>
        public List<int> Helpers;
        public Vector3 Fwd;
        /// <summary>Stage 17: the gravedigger who digs the grave before the procession comes (-1 = none) and how long he has dug.</summary>
        public int DiggerId = -1;
        public float DugMinutes;
    }

    /// <summary>Stage 12: a grave in the settlement's cemetery.</summary>
    [Serializable]
    public sealed class GraveData
    {
        public string Name;
        public float AgeYears;
        public int BuriedDay;
        public string Cause;
        public bool Stone;
        /// <summary>Stage 13: which cemetery of the settlement (0 = the first one).</summary>
        public int Yard;
        /// <summary>Stage 15: the buried person (id and full data) so the god can raise them from the grave.</summary>
        public int VillagerId = -1;
        public string Json;
        public bool Female;
        /// <summary>Stage 15: the god raised this person: the grave stands open and empty.</summary>
        public bool Raised;
        /// <summary>Stage 26: the fixed place of the grave in its cemetery (CemeteryView.SlotOffset); HasSlot false in old
        /// saves until the cemetery is converted. Slot -1: an emptied grave whose place was given to a new burial.</summary>
        public int Slot = -1;
        public bool HasSlot;
    }

    /// <summary>
    /// Stage 26: a cemetery a settlement inherited from a village that joined it (union, conquest, an emptied neighbour).
    /// It stays where it was, with its graves, gate direction and size, for ever.
    /// </summary>
    [Serializable]
    public sealed class CemeteryYard
    {
        public Vector3 Center;
        public Vector3 Toward;
        public float Radius = 6.2f;
        public string Origin;
    }

    /// <summary>
    /// Visual of a dead body: the villager's own model (built by CharacterBuilder) falling backward and lying on
    /// its back with closed eyes; carried across the shoulders of the undertaker on the way to the cemetery.
    /// </summary>
    public sealed class CorpseView : MonoBehaviour
    {
        public CorpseRecord Record { get; private set; }
        Planet _planet;
        Transform _visual;
        CharacterRig _rig;
        float _fall;
        float _scale = 1f;
        Transform _carrier, _carrier2;
        GameObject _coffin;
        float _sink;

        public void Init(CorpseRecord rec, VillagerData data, Planet planet, bool fresh)
        {
            Record = rec;
            _planet = planet;
            name = "Corpse_" + rec.VillagerId + "_" + rec.Name;
            var sp = SpeciesRegistry.Get(data.SpeciesId);
            var stage = sp.StageOf(data.AgeYears);
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            float k = stage == LifeStage.Child ? 0.75f : stage == LifeStage.Teen ? 0.92f : 1f;
            _scale = sp.BodyScale * (data.Appearance != null ? data.Appearance.Height : 1f) * k;
            _visual.localScale = Vector3.one * _scale;
            if (rec.Decay >= 1)   // Stage 27: only the bones are left
            {
                SkeletonMesh().Spawn("Skeleton", _visual);
                IsSkeleton = true;
                var c0 = gameObject.AddComponent<SphereCollider>();
                c0.isTrigger = true;
                c0.radius = 0.9f;
                _fall = 1f;
                Place();
                return;
            }
            _rig = CharacterBuilder.Build(_visual, data, stage, sp);
            var J = _rig.Joints;
            J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(4f, 0f, -16f);
            J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(4f, 0f, 16f);
            J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-12f, 0f, 0f);
            J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-12f, 0f, 0f);
            J[CharacterRig.JUpperLegL].localRotation = Quaternion.Euler(0f, 0f, -5f);
            J[CharacterRig.JUpperLegR].localRotation = Quaternion.Euler(0f, 0f, 5f);
            J[CharacterRig.JHead].localRotation = Quaternion.Euler(-6f, 12f, 0f);
            if (_rig.Eyelids != null) _rig.Eyelids.localRotation = Quaternion.Euler(CharacterRig.LidClosed, 0f, 0f);
            if (_rig.Belly != null) _rig.Belly.SetActive(false);
            var col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.9f;
            _fall = fresh ? 0f : 1f;
            Place();
        }

        public void SetCarrier(Transform carrier) => SetCarriers(carrier, null);

        /// <summary>Stage 14: front and back pallbearers (back may be null: one person carries the coffin on a shoulder).</summary>
        public void SetCarriers(Transform front, Transform back) { _carrier = front; _carrier2 = back; }
        /// <summary>Stage 30: the coffin rides on somebody's shoulder (after a reload the bearer's view may come later).</summary>
        public bool HasCarrier30 => _carrier != null;

        public bool HasCoffin => _coffin != null;

        /// <summary>Stage 14: the body is laid into a closed coffin (it is carried and buried in it).</summary>
        public void MakeCoffin()
        {
            if (_coffin != null) return;
            float len = Mathf.Clamp(1.9f * _scale, 1.1f, 2.2f);
            _coffin = AssetLibrary.Coffin().Spawn("Coffin", transform, Vector3.zero, Quaternion.identity, new Vector3(Mathf.Clamp(_scale, 0.7f, 1.1f), 1f, len / 2f));
            if (_visual != null) _visual.gameObject.SetActive(false);
            GestureFx.Dust(transform.position, transform.up);
        }

        /// <summary>Stage 14: lowering into the grave (0 on the ground .. 1 in the pit).</summary>
        public void SetSink(float k) => _sink = Mathf.Clamp01(k);

        void Place()
        {
            Vector3 up = Record.Position.normalized;
            _planet.TryGetGround(up, out var g, out _);
            SphericalMath.TangentBasis(up, out var t1, out var t2);
            float a = Record.HeadingDeg * Mathf.Deg2Rad;
            Vector3 fwd = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
            transform.SetPositionAndRotation(g, Quaternion.LookRotation(fwd, up));
        }

        void Update()
        {
            if (Record == null || _visual == null) return;
            if (_coffin != null)
            {
                if (_carrier != null)
                {
                    // Stage 16: the leader walks at the front left corner; the coffin lies beside his head on the
                    // shoulders (front right, back left and back right are the other bearers), never over a head
                    Vector3 up = _carrier.up;
                    Vector3 c = _carrier.position - _carrier.forward * 0.95f + _carrier.right * 0.6f + up * (1.33f * _carrier.lossyScale.y);
                    transform.SetPositionAndRotation(c, Quaternion.LookRotation(_carrier.forward, up));
                    return;
                }
                Place();
                if (_sink > 0f) transform.position -= transform.up * (_sink * 0.95f);
                return;
            }
            if (_carrier != null)
            {
                // across the carrier's shoulders, body axis sideways
                Vector3 up = _carrier.up;
                transform.SetPositionAndRotation(_carrier.position + up * (1.45f * _carrier.lossyScale.y) + _carrier.forward * 0.05f,
                                                 _carrier.rotation * Quaternion.Euler(0f, 0f, 90f));
                _visual.localPosition = new Vector3(0f, -0.85f * _scale, 0f);
                _visual.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                return;
            }
            if (_fall < 1f) _fall = Mathf.Min(1f, _fall + Time.deltaTime / 0.8f);
            float e = _fall * _fall;
            Place();
            _visual.localRotation = Quaternion.Euler(-90f * e, 0f, 0f);
            _visual.localPosition = new Vector3(0f, 0.13f * _scale * e, 0f);
        }

        /// <summary>Drops the body on the ground at the record's position (after carrying).</summary>
        public void PutDown()
        {
            _carrier = null;
            _fall = 1f;
            Place();
        }

        void OnDestroy()
        {
            if (_rig != null) _rig.DestroyMeshes();
            _rig = null;
        }

        // ---------------------------------------------------------------- Stage 27: skeletons

        public bool IsSkeleton { get; private set; }

        /// <summary>Stage 27: the body that lay unburied too long turns into a skeleton (dust rises from it).</summary>
        public void Skeletonize(bool fx)
        {
            if (IsSkeleton || _visual == null) return;
            IsSkeleton = true;
            if (_rig != null) _rig.DestroyMeshes();
            _rig = null;
            for (int i = _visual.childCount - 1; i >= 0; i--) Destroy(_visual.GetChild(i).gameObject);
            SkeletonMesh().Spawn("Skeleton", _visual);
            if (_coffin != null) _visual.gameObject.SetActive(false);
            if (fx) GestureFx.Dust(transform.position, transform.up);
        }

        static AssetMesh _skeleton;

        /// <summary>A standing skeleton in model space (feet at y = 0, +Z forward); it is laid down like the body.</summary>
        public static AssetMesh SkeletonMesh()
        {
            if (_skeleton != null && _skeleton.Mesh != null) return _skeleton;
            var b = new MeshBuilder();
            int bone = b.Col(new Color(0.88f, 0.85f, 0.76f), 0.25f), dark = b.Col(new Color(0.68f, 0.64f, 0.55f), 0.2f), hole = b.Col(new Color(0.12f, 0.1f, 0.09f));
            // skull, jaw, eye sockets, the nose
            b.Ellipsoid(new Vector3(0f, 1.62f, 0.01f), new Vector3(0.095f, 0.11f, 0.105f), 8, 12, bone);
            b.Ellipsoid(new Vector3(0f, 1.53f, 0.045f), new Vector3(0.06f, 0.032f, 0.05f), 5, 8, dark);
            for (int s = -1; s <= 1; s += 2) b.Octa(new Vector3(s * 0.036f, 1.635f, 0.098f), 0.024f, hole);
            b.Octa(new Vector3(0f, 1.595f, 0.106f), 0.013f, hole);
            // neck and spine
            b.Capsule(new Vector3(0f, 1.42f, -0.01f), new Vector3(0f, 1.52f, 0f), 0.02f, 0.018f, 6, 1, dark);
            b.Capsule(new Vector3(0f, 0.98f, -0.02f), new Vector3(0f, 1.42f, -0.03f), 0.026f, 0.022f, 6, 2, bone);
            for (int i = 0; i < 6; i++) b.Octa(new Vector3(0f, 1.0f + i * 0.075f, -0.045f), 0.022f, dark);
            // ribs and the breastbone
            for (int i = 0; i < 5; i++)
            {
                float y = 1.36f - i * 0.065f;
                float w = 0.145f - Mathf.Abs(i - 1.5f) * 0.012f;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 a0 = new Vector3(0f, y, -0.03f), a1 = new Vector3(s * w, y - 0.02f, 0.0f), a2 = new Vector3(s * w * 0.62f, y - 0.045f, 0.09f);
                    b.Beam(a0, a1, 0.011f, 4, bone);
                    b.Beam(a1, a2, 0.01f, 4, bone);
                }
            }
            b.Capsule(new Vector3(0f, 1.37f, 0.1f), new Vector3(0f, 1.12f, 0.09f), 0.016f, 0.013f, 5, 1, bone);
            for (int s = -1; s <= 1; s += 2) b.Beam(new Vector3(0f, 1.43f, 0.05f), new Vector3(s * 0.17f, 1.44f, 0f), 0.013f, 4, bone);
            // pelvis
            b.Ellipsoid(new Vector3(0f, 0.96f, 0f), new Vector3(0.135f, 0.06f, 0.07f), 5, 10, dark);
            for (int s = -1; s <= 1; s += 2)
            {
                // arms
                b.Capsule(new Vector3(s * 0.19f, 1.42f, 0f), new Vector3(s * 0.22f, 1.12f, -0.01f), 0.022f, 0.018f, 6, 1, bone);
                b.Capsule(new Vector3(s * 0.22f, 1.12f, -0.01f), new Vector3(s * 0.24f, 0.86f, 0.02f), 0.016f, 0.013f, 6, 1, bone);
                b.Ellipsoid(new Vector3(s * 0.245f, 0.8f, 0.03f), new Vector3(0.026f, 0.045f, 0.015f), 4, 6, dark);
                // legs
                b.Capsule(new Vector3(s * 0.09f, 0.93f, 0f), new Vector3(s * 0.1f, 0.5f, 0.01f), 0.03f, 0.024f, 6, 1, bone);
                b.Ellipsoid(new Vector3(s * 0.1f, 0.5f, 0.02f), new Vector3(0.03f, 0.03f, 0.03f), 4, 6, dark);
                b.Capsule(new Vector3(s * 0.1f, 0.5f, 0.01f), new Vector3(s * 0.105f, 0.08f, 0f), 0.022f, 0.018f, 6, 1, bone);
                b.Box(new Vector3(s * 0.105f, 0.03f, 0.06f), new Vector3(0.06f, 0.04f, 0.17f), bone);
            }
            _skeleton = b.Build("Skeleton");
            return _skeleton;
        }
    }

    /// <summary>
    /// Stage 12-13: a cemetery of the settlement: stone posts and a picket fence, a roofed gate facing the village,
    /// a gravel path, a tree, a memorial cross, a bench and lanterns. Graves in rows of two on each side of the path
    /// (Stage 25: with clear gaps): stone graves like the memorial, flowers and candles on fresh graves.
    /// Stage 26: ONE cemetery per settlement that grows: the fence is rebuilt wider whenever the graves need it, so one
    /// plot is always free for the next funeral (no second cemetery any more). Every grave keeps its fixed slot: the
    /// first 12 slots are the old three rows of four, the further slots are added ring by ring as the fence widens.
    /// </summary>
    public sealed class CemeteryView : MonoBehaviour
    {
        /// <summary>The smallest (and the old fixed) radius of the fence.</summary>
        public const float FenceRadius = 6.2f;
        /// <summary>Graves of the smallest cemetery (three rows of four).</summary>
        public const int Capacity = 12;
        /// <summary>Stage 16: whose cemetery (the cemetery window opens on a click).</summary>
        public int SettlementId = -1, Yard;
        public float Radius { get; private set; } = FenceRadius;
        Planet _planet;
        Vector3 _center, _toward;
        Transform _graves;
        int _shown = -1, _shownDay = -1;
        bool _hasTerrace82;
        float _terraceY82;

        public void Init(Planet planet, Vector3 center) => Init(planet, center, Vector3.zero, FenceRadius);

        public void Init(Planet planet, Vector3 center, Vector3 toward) => Init(planet, center, toward, FenceRadius);

        /// <summary>toward: a point the gate should face (the village centre), or zero for any direction; radius of the fence.</summary>
        public void Init(Planet planet, Vector3 center, Vector3 toward, float radius)
        {
            _planet = planet;
            _center = center.normalized;
            _toward = toward;
            Radius = Mathf.Max(FenceRadius, radius);
            float r = Radius;
            name = "Cemetery";
            _planet.TryGetGround(_center, out var g, out _);
            transform.SetPositionAndRotation(g, Quaternion.LookRotation(Forward(_center, toward), _center));

            // Stage 82 (report 112536): never raise cemeteries onto tall drum/cylinder plinths — always sit cleanly on flat natural ground!
            _hasTerrace82 = false;
            _terraceY82 = 0f;
            int segs = Mathf.Max(24, Mathf.RoundToInt(24f * r / FenceRadius));
            float step = Mathf.PI * 2f / segs;
            float seg = 2f * r * Mathf.Sin(step * 0.5f);
            // the gate (pillars at ±1.5) fills the gap round angle 0: the posts start just beside it (one step at 6.2)
            int gap = Mathf.Max(1, Mathf.CeilToInt(Mathf.Asin(Mathf.Clamp01(1.6f / r)) / step - 0.02f));
            var post = AssetLibrary.CemeteryPost();
            var pick = AssetLibrary.CemeteryPickets(seg - 0.32f);
            for (int i = gap; i <= segs - gap; i++)
            {
                float a = i * step;
                Place(post, new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r, 0f);
                if (i == segs - gap) continue;
                float b = (i + 0.5f) * step;
                PlaceLow32(pick, new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b)) * r * Mathf.Cos(step * 0.5f), b * Mathf.Rad2Deg + 90f, seg * 0.5f);   // Stage 32
            }
            PlaceLow32(AssetLibrary.CemeteryGate(), new Vector3(0f, 0f, r), 0f, 1.6f);   // Stage 32: both pillars reach the ground
            BuildPath(MaterialFactory.Get(new Color(0.62f, 0.58f, 0.50f)));
            // Stage 32 (reports «лавочка у заборі, лавочку можна прибрати» and «дерево росте на кладбиші»): the old tree and
            // the bench of the cemetery are gone; they stood in the fence or over the graves. Wild trees and saplings are
            // kept off the whole cemetery as well (SettlementManager.Stage27 / WildNature).
            Place(AssetLibrary.MemorialCross(), new Vector3(0f, 0f, -(r - 1.2f)), 0f);
            // Stage 72 (report 165802): cemetery lanterns removed per player feedback
            _graves = new GameObject("Graves").transform;
            _graves.SetParent(transform, false);
            var col = gameObject.AddComponent<SphereCollider>();   // Stage 16: click to see who lies here
            col.isTrigger = true;
            col.radius = r;
            col.center = Vector3.up * 0.5f;
        }

        /// <summary>Tangent direction the gate faces (toward the village), the same frame as the grave layout.</summary>
        public static Vector3 Forward(Vector3 center, Vector3 toward)
        {
            center.Normalize();
            SphericalMath.TangentBasis(center, out var t1, out _);
            if (toward.sqrMagnitude < 1e-8f) return t1;
            Vector3 f = toward.normalized - center;
            f -= center * Vector3.Dot(f, center);
            return f.sqrMagnitude > 1e-10f ? f.normalized : t1;
        }

        /// <summary>Stage 32 (report «елементи літають в повітрі» at the cemetery): a wide piece (a span of pickets, the
        /// gate) was put on the ground under its middle, so on a slope one end hung in the air. Now it is put on the
        /// LOWEST ground of its middle and both ends (halfWidth along its own x axis); the higher end goes a little into
        /// the ground instead of floating.</summary>
        void BuildTerrace82(float r, float topY, float bottomY)
        {
            float h = Mathf.Max(0.5f, topY - bottomY);
            var b = new MeshBuilder();
            int wall = b.Col(new Color(0.50f, 0.49f, 0.47f), 0.12f);
            int rim = b.Col(new Color(0.58f, 0.57f, 0.54f), 0.14f);
            int turf = b.Col(new Color(0.32f, 0.42f, 0.25f), 0.08f);
            // Tapered stone retaining plinth + crisp stone coping + flat grassy cemetery lawn on top
            b.Cylinder(new Vector3(0f, bottomY, 0f), r + 0.85f, r + 0.55f, h, 20, wall, turf);
            b.Cylinder(new Vector3(0f, topY - 0.14f, 0f), r + 0.62f, r + 0.60f, 0.16f, 20, rim, turf);
            b.Build("CemeteryTerrace82").Spawn("Terrace82", transform, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        void PlaceLow32(AssetMesh m, Vector3 local, float yaw, float halfWidth)
        {
            if (_hasTerrace82)
            {
                m.Spawn(m.Mesh != null ? m.Mesh.name : "Prop", transform, new Vector3(local.x, _terraceY82 - 0.04f, local.z), Quaternion.Euler(0f, yaw, 0f), Vector3.one);
                return;
            }
            Vector3 side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * halfWidth;
            float dy = float.MaxValue;
            for (int i = -1; i <= 1; i++)
            {
                Vector3 wp = transform.TransformPoint(local + side * i);
                _planet.TryGetGround(_planet.DirectionOf(wp), out var gp, out _);
                dy = Mathf.Min(dy, transform.InverseTransformPoint(gp).y);
            }
            // Stage 72 (reports 165739, 165802): embed -0.14u into sloped ground so cemetery fences & gates NEVER float!
            m.Spawn(m.Mesh != null ? m.Mesh.name : "Prop", transform, new Vector3(local.x, dy - 0.14f, local.z), Quaternion.Euler(0f, yaw, 0f), Vector3.one);
        }

        void Place(AssetMesh m, Vector3 local, float yaw)
        {
            if (_hasTerrace82)
            {
                m.Spawn(m.Mesh != null ? m.Mesh.name : "Prop", transform, new Vector3(local.x, _terraceY82 - 0.04f, local.z), Quaternion.Euler(0f, yaw, 0f), Vector3.one);
                return;
            }
            Vector3 wp = transform.TransformPoint(local);
            _planet.TryGetGround(_planet.DirectionOf(wp), out var gp, out _);
            float dy = transform.InverseTransformPoint(gp).y;
            // Stage 72 (reports 165739, 165802): embed -0.14u into sloped ground so cemetery fences & gates NEVER float!
            m.Spawn(m.Mesh != null ? m.Mesh.name : "Prop", transform, new Vector3(local.x, dy - 0.14f, local.z), Quaternion.Euler(0f, yaw, 0f), Vector3.one);
        }

        // ---------------------------------------------------------------- Stage 26: the grave slots

        /// <summary>The grave grid (local units): columns at ±1.5, ±3.4, ±5.3 ... (a grave is 1.0 x 2.05, 0.9 between
        /// neighbours, 0.55 to the path), rows 3.0 apart.</summary>
        public const float GraveInnerX = 1.5f, GraveOuterX = 3.4f, GraveFirstRowZ = 3.0f, GraveRowStep = 3.0f, GraveColStep = 1.9f;

        static Vector2[] s_slots;
        static float[] s_need;

        /// <summary>
        /// Every possible grave place in a fixed order: the 12 old places first (three rows of four from the gate), then
        /// the others by the fence radius they need. Growing the fence only appends places, so a grave never moves.
        /// </summary>
        static void EnsureSlots()
        {
            if (s_slots != null) return;
            var list = new List<KeyValuePair<float, Vector2>>();
            var first = new List<Vector2>();
            for (int row = 0; row < 3; row++)
                for (int c = 0; c < 4; c++)
                    first.Add(new Vector2(c == 0 ? -GraveOuterX : c == 1 ? -GraveInnerX : c == 2 ? GraveInnerX : GraveOuterX, GraveFirstRowZ - row * GraveRowStep));
            for (int cx = 0; cx < 14; cx++)
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int rz = -9; rz <= 9; rz++)
                    {
                        var p = new Vector2(sx * (GraveInnerX + cx * GraveColStep), rz * GraveRowStep);
                        bool old = false;
                        foreach (var f in first) if ((f - p).sqrMagnitude < 1e-3f) { old = true; break; }
                        if (old) continue;
                        list.Add(new KeyValuePair<float, Vector2>(Need(p), p));
                    }
            list.Sort((a, b) =>
            {
                int k = a.Key.CompareTo(b.Key);
                if (k != 0) return k;
                k = b.Value.y.CompareTo(a.Value.y);   // nearer the gate first
                return k != 0 ? k : a.Value.x.CompareTo(b.Value.x);
            });
            s_slots = new Vector2[first.Count + list.Count];
            s_need = new float[s_slots.Length];
            for (int i = 0; i < first.Count; i++) { s_slots[i] = first[i]; s_need[i] = FenceRadius; }
            for (int i = 0; i < list.Count; i++)
            {
                s_slots[first.Count + i] = list[i].Value;
                s_need[first.Count + i] = Mathf.Max(FenceRadius, Mathf.Ceil(list[i].Key * 2f) * 0.5f);   // whole half units
            }
        }

        /// <summary>The fence radius a grave at local p needs: all four corners 0.4 inside the rails, the front graves
        /// 2.0 clear of the gate, the back ones clear of the memorial cross.</summary>
        static float Need(Vector2 p)
        {
            float ax = Mathf.Abs(p.x) + 0.5f, az = Mathf.Abs(p.y) + 1.03f;
            float need = Mathf.Sqrt(ax * ax + az * az) + 0.4f;
            if (Mathf.Abs(p.x) - 0.5f < 2.6f && p.y > 0f) need = Mathf.Max(need, p.y + 1.03f + 2.0f);   // the gate and its lanterns
            return need;
        }

        /// <summary>Local offset of grave slot i (the old GraveOffset).</summary>
        public static Vector2 GraveOffset(int i)
        {
            EnsureSlots();
            if (i < 0) i = 0;
            if (i < s_slots.Length) return s_slots[i];
            // far beyond any real village: further fields behind the last place
            int over = i - s_slots.Length;
            var last = s_slots[s_slots.Length - 1];
            return new Vector2(last.x, last.y - 3f * (1 + over / 4));
        }

        /// <summary>How many graves a cemetery of this fence radius holds.</summary>
        public static int CapacityFor(float radius)
        {
            EnsureSlots();
            int n = 0;
            while (n < s_need.Length && s_need[n] <= radius + 1e-3f) n++;
            return n;
        }

        /// <summary>The fence radius that holds the slots 0..count-1.</summary>
        public static float RadiusFor(int count)
        {
            EnsureSlots();
            if (count <= Capacity) return FenceRadius;
            return s_need[Mathf.Min(count, s_need.Length) - 1];
        }

        /// <summary>Stage 30: where a grave is drawn. A cemetery no longer grows without end: when every place of its fence is
        /// taken, a new grave takes the place of the oldest one (slot modulo the capacity). Every burial stays in the list.</summary>
        public static int VisualSlot(int slot, int capacity) => capacity <= 0 || slot < capacity ? slot : slot % capacity;

        /// <summary>The column of a grave counted from the path (0 = next to the path, 1 = the next one ...).</summary>
        public static int ColumnOf(int slot) => Mathf.RoundToInt((Mathf.Abs(GraveOffset(slot).x) - GraveInnerX) / GraveColStep);

        /// <summary>Stage 20: a continuous strip of gravel lying on the ground (no steps, no gaps), gate to memorial.</summary>
        void BuildPath(Material mat)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const float half = 0.45f;
            int n = 0;
            float end = -(Radius - 1.8f);
            for (float z = Radius - 0.1f; z >= end; z -= 0.4f, n++)
                for (int side = -1; side <= 1; side += 2)
                {
                    if (_hasTerrace82)
                    {
                        verts.Add(new Vector3(side * half, _terraceY82 + 0.045f, z));
                    }
                    else
                    {
                        Vector3 wp = transform.TransformPoint(new Vector3(side * half, 0f, z));
                        _planet.TryGetGround(_planet.DirectionOf(wp), out var gp, out _);
                        Vector3 lp = transform.InverseTransformPoint(gp);
                        verts.Add(new Vector3(side * half, lp.y + 0.035f, z));
                    }
                }
            for (int i = 0; i + 1 < n; i++)
            {
                int a = i * 2, c = a + 2;
                tris.Add(a); tris.Add(c); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(c); tris.Add(c + 1);
            }
            var mesh = new Mesh { name = "CemeteryPath" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            if (Vector3.Dot(mesh.normals.Length > 0 ? mesh.normals[0] : Vector3.up, Vector3.up) < 0f) { tris.Reverse(); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); }
            mesh.RecalculateBounds();
            var go = new GameObject("Path");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public static Vector3 GraveDirection(Vector3 center, int i, float R) => GraveDirection(center, Vector3.zero, i, R);

        public static Vector3 GraveDirection(Vector3 center, Vector3 toward, int i, float R)
        {
            center.Normalize();
            Vector3 fwd = Forward(center, toward);
            Vector2 o = GraveOffset(i);
            Vector3 right = Vector3.Cross(center, fwd);   // the view's frame: forward = fwd, right = cross(up, fwd)
            Vector3 off = right * o.x + fwd * o.y;
            float len = off.magnitude;
            return len < 1e-5f ? center : SphericalMath.Rotate(center, off / len, len / R);
        }

        public void Refresh(List<GraveData> graves, int today) => Refresh(graves, today, 0);

        /// <summary>Draws the graves of this yard, each at its own slot (Stage 26; an emptied grave given away is not drawn).</summary>
        public void Refresh(List<GraveData> graves, int today, int yard)
        {
            if (graves == null) return;
            int count = 0;
            foreach (var gd in graves) if (gd != null && gd.Yard == yard) count += (gd.Raised ? 1000 : 1) + (gd.Slot + 1) * 7;
            if (count == _shown && today == _shownDay) return;
            _shown = count;
            _shownDay = today;
            for (int i = _graves.childCount - 1; i >= 0; i--) Destroy(_graves.GetChild(i).gameObject);
            float R = _planet.Data.Radius;
            // Stage 30: one grave per place: the newest burial of a place is drawn (the older ones lie beneath, still listed)
            int cap = Mathf.Max(1, CapacityFor(Radius));
            var top = new Dictionary<int, GraveData>();
            foreach (var gd in graves)
            {
                if (gd == null || gd.Yard != yard || !gd.HasSlot || gd.Slot < 0) continue;
                int place = VisualSlot(gd.Slot, cap);
                if (!top.TryGetValue(place, out var o) || gd.BuriedDay > o.BuriedDay || (gd.BuriedDay == o.BuriedDay && gd.Slot > o.Slot)) top[place] = gd;
            }
            foreach (var kv in top)
            {
                var gd = kv.Value;
                Vector3 dir = GraveDirection(_center, _toward, kv.Key, R);
                var g = new GameObject("Grave_" + gd.Name).transform;
                g.SetParent(_graves, false);
                if (_hasTerrace82)
                {
                    Vector2 off = GraveOffset(kv.Key);
                    g.localPosition = new Vector3(off.x, _terraceY82 + 0.04f, off.y);
                    g.localRotation = Quaternion.identity;
                }
                else
                {
                    _planet.TryGetGround(dir, out var gp, out _);
                    // Stage 43: lift grave slightly along planet normal so slopes never bury the kerb/slab
                    g.SetPositionAndRotation(gp + dir * 0.08f, Quaternion.LookRotation(SphericalMath.ProjectTangent(transform.forward, dir, transform.forward), dir));
                }
                int h = Hash(gd);
                if (gd.Raised)   // Stage 15: an empty, opened grave with the earth thrown aside
                {
                    AssetLibrary.OpenGrave().Spawn("OpenGrave", g, Vector3.zero, Quaternion.identity, Vector3.one);
                    continue;
                }
                // Stage 20: every grave is stone, like the memorial, head away from the gate, facing it
                AssetLibrary.StoneGrave(h % 3).Spawn("Grave", g, Vector3.zero, Quaternion.identity, Vector3.one);
                int age = today - gd.BuriedDay;
                if (age <= 4 || h % 5 == 0)
                    AssetLibrary.FlowerBunch(h % 3).Spawn("Flowers", g, new Vector3(((h >> 3) % 3 - 1) * 0.15f, 0.13f, 0.1f), Quaternion.Euler(0f, h % 360, 0f), Vector3.one);
                if (age <= 2)
                    AssetLibrary.GraveCandle().Spawn("Candle", g, new Vector3(0.3f, 0.38f, -0.88f), Quaternion.identity, Vector3.one, false);
            }
        }

        static int Hash(GraveData gd)
        {
            int h = 17 + gd.BuriedDay * 31;
            if (gd.Name != null) foreach (char ch in gd.Name) h = h * 31 + ch;
            return h & 0x7fffffff;
        }
    }
}
