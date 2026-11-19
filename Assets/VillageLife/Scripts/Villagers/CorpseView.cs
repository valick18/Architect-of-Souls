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
        [NonSerialized] public int CarrierId = -1;
        [NonSerialized] public int Phase;          // 0 waiting / undertaker walking, 1 carried, 2 being buried
        [NonSerialized] public float PhaseMinutes;
        [NonSerialized] public List<int> Mourners;
        /// <summary>Stage 13: the grave plot reserved for this body (cemetery index and slot inside it).</summary>
        [NonSerialized] public int Yard, Slot;
        [NonSerialized] public bool HasPlot;
        /// <summary>Stage 14: the second pallbearer (-1 = none), the god's body carries it, the village was called.</summary>
        [NonSerialized] public int HelperId = -1;
        [NonSerialized] public bool ByGod;
        /// <summary>Stage 16: the other pallbearers (front right, back left, back right) and the way the coffin faces.</summary>
        [NonSerialized] public List<int> Helpers;
        [NonSerialized] public Vector3 Fwd;
        /// <summary>Stage 17: the gravedigger who digs the grave before the procession comes (-1 = none) and how long he has dug.</summary>
        [NonSerialized] public int DiggerId = -1;
        [NonSerialized] public float DugMinutes;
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
    }

    /// <summary>
    /// Stage 12-13: a cemetery of the settlement: stone posts and a picket fence, a roofed gate facing the village,
    /// a gravel path, a tree, a memorial cross, a bench and lanterns. Up to 12 graves in three rows of four (Stage 25: with clear gaps): mounds (with a
    /// stone border for stone graves), wooden crosses or roofed crosses, headstones, stone crosses or obelisks with
    /// masonry, flowers and candles on fresh graves. Every piece stands on the real ground. When it is full the
    /// villagers lay out a new cemetery.
    /// </summary>
    public sealed class CemeteryView : MonoBehaviour
    {
        public const float FenceRadius = 6.2f;
        public const int Capacity = 12;   // Stage 25: three rows of four with clear gaps (was 16 touching graves)
        /// <summary>Stage 16: whose cemetery (the cemetery window opens on a click).</summary>
        public int SettlementId = -1, Yard;
        Planet _planet;
        Vector3 _center, _toward;
        Transform _graves;
        int _shown = -1, _shownDay = -1;

        public void Init(Planet planet, Vector3 center) => Init(planet, center, Vector3.zero);

        /// <summary>toward: a point the gate should face (the village centre), or zero for any direction.</summary>
        public void Init(Planet planet, Vector3 center, Vector3 toward)
        {
            _planet = planet;
            _center = center.normalized;
            _toward = toward;
            name = "Cemetery";
            _planet.TryGetGround(_center, out var g, out _);
            transform.SetPositionAndRotation(g, Quaternion.LookRotation(Forward(_center, toward), _center));
            const int segs = 24;
            float step = Mathf.PI * 2f / segs;
            float seg = 2f * FenceRadius * Mathf.Sin(step * 0.5f);
            var post = AssetLibrary.CemeteryPost();
            var pick = AssetLibrary.CemeteryPickets(seg - 0.32f);
            for (int i = 1; i < segs; i++)
            {
                float a = i * step;
                Place(post, new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * FenceRadius, 0f);
                if (i == segs - 1) continue;   // the gate fills the gap around angle 0
                float b = (i + 0.5f) * step;
                Place(pick, new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b)) * FenceRadius * Mathf.Cos(step * 0.5f), b * Mathf.Rad2Deg + 90f);
            }
            Place(AssetLibrary.CemeteryGate(), new Vector3(0f, 0f, FenceRadius), 0f);
            // Stage 20: one smooth gravel path that follows the ground from the gate to the memorial cross,
            // graves in four rows on both sides of it, the tree and the bench in corners clear of the graves
            BuildPath(MaterialFactory.Get(new Color(0.62f, 0.58f, 0.50f)));
            Place(AssetLibrary.TreeTrunk(2), new Vector3(-4.9f, 0f, 3.5f), 30f);
            Place(AssetLibrary.TreeCrown(2), new Vector3(-4.9f, 0f, 3.5f), 30f);
            Place(AssetLibrary.MemorialCross(), new Vector3(0f, 0f, -5.0f), 0f);
            Place(AssetLibrary.CemeteryBench(), new Vector3(4.9f, 0f, 3.3f), -90f);
            var lamp = AssetLibrary.CemeteryLantern();
            Place(lamp, new Vector3(-2.1f, 0f, FenceRadius - 0.6f), 0f);
            Place(lamp, new Vector3(2.1f, 0f, FenceRadius - 0.6f), 0f);
            _graves = new GameObject("Graves").transform;
            _graves.SetParent(transform, false);
            var col = gameObject.AddComponent<SphereCollider>();   // Stage 16: click to see who lies here
            col.isTrigger = true;
            col.radius = FenceRadius;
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

        void Place(AssetMesh m, Vector3 local, float yaw)
        {
            Vector3 wp = transform.TransformPoint(local);
            _planet.TryGetGround(_planet.DirectionOf(wp), out var gp, out _);
            float dy = transform.InverseTransformPoint(gp).y;
            m.Spawn(m.Mesh != null ? m.Mesh.name : "Prop", transform, new Vector3(local.x, dy, local.z), Quaternion.Euler(0f, yaw, 0f), Vector3.one);
        }

        void PlaceBox(Vector3 local, Vector3 size, Material mat)
        {
            Vector3 wp = transform.TransformPoint(new Vector3(local.x, 0f, local.z));
            _planet.TryGetGround(_planet.DirectionOf(wp), out var gp, out _);
            float dy = transform.InverseTransformPoint(gp).y;
            PrimitiveFactory.Create("Path", PrimitiveType.Cube, transform, new Vector3(local.x, dy + local.y, local.z), size, mat);
        }

        /// <summary>
        /// Local offset of grave i. Stage 25: three rows of four, two graves on each side of the path
        /// (x = ±1.5, ±3.4; a grave is 1.0 x 2.05, so 0.9 between neighbours and 0.55 to the path),
        /// rows 3.0 apart (0.95 between rows), from the gate inwards, all inside the fence. Old saves may hold
        /// more graves in one yard: they go to further fields behind the fence, laid out the same way.
        /// </summary>
        public static Vector2 GraveOffset(int i)
        {
            if (i < 0) i = 0;
            int ring = i / Capacity, k = i % Capacity;
            int row = k / 4, col = k % 4;
            float x = col == 0 ? -GraveOuterX : col == 1 ? -GraveInnerX : col == 2 ? GraveInnerX : GraveOuterX;
            return new Vector2(x, GraveFirstRowZ - row * GraveRowStep - ring * 11f);
        }

        /// <summary>Stage 25: the grave grid (local units; see GraveOffset).</summary>
        public const float GraveInnerX = 1.5f, GraveOuterX = 3.4f, GraveFirstRowZ = 3.0f, GraveRowStep = 3.0f;

        /// <summary>Stage 20: a continuous strip of gravel lying on the ground (no steps, no gaps).</summary>
        void BuildPath(Material mat)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const float half = 0.45f;
            int n = 0;
            for (float z = FenceRadius - 0.1f; z >= -4.4f; z -= 0.4f, n++)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 wp = transform.TransformPoint(new Vector3(side * half, 0f, z));
                    _planet.TryGetGround(_planet.DirectionOf(wp), out var gp, out _);
                    Vector3 lp = transform.InverseTransformPoint(gp);
                    verts.Add(new Vector3(side * half, lp.y + 0.035f, z));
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

        public void Refresh(List<GraveData> graves, int today, int yard)
        {
            if (graves == null) return;
            int count = 0;
            foreach (var gd in graves) if (gd != null && gd.Yard == yard) count += gd.Raised ? 1000 : 1;   // Stage 15: an opened grave changes the look
            if (count == _shown && today == _shownDay) return;
            _shown = count;
            _shownDay = today;
            for (int i = _graves.childCount - 1; i >= 0; i--) Destroy(_graves.GetChild(i).gameObject);
            float R = _planet.Data.Radius;
            int j = 0;
            foreach (var gd in graves)
            {
                if (gd == null || gd.Yard != yard) continue;
                int idx = j++;
                Vector3 dir = GraveDirection(_center, _toward, idx, R);
                _planet.TryGetGround(dir, out var gp, out _);
                var g = new GameObject("Grave_" + gd.Name).transform;
                g.SetParent(_graves, false);
                // level (planet up, not the slope) and turned towards the gate
                g.SetPositionAndRotation(gp, Quaternion.LookRotation(SphericalMath.ProjectTangent(transform.forward, dir, transform.forward), dir));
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
