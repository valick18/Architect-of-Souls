using System.Collections.Generic;
using UnityEngine;
using VillageLife.Graphics;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 21 + Stage 65: real 3D face portraits rendered in a hidden studio below the planet.
    /// Stage 65 upgrade:
    /// - Proper request queue (up to 4 portraits rendered per LateUpdate via Camera.Render), so opening
    ///   FamilyTreePanel or AfterlifePanel55 with many people renders ALL 3D faces in a few frames instead of
    ///   dropping requests or showing 2D icons!
    /// - Automatic recovery if a RenderTexture is ever lost (!IsCreated()).
    /// - Generous 160-slot cache so portraits never disappear while browsing.
    /// </summary>
    public sealed class PortraitStudio : MonoBehaviour
    {
        const int Layer = 31;
        const int Size = 192;
        const int MaxCache = 160;
        const int RendersPerFrame = 4;
        static PortraitStudio _instance;

        sealed class Shot { public RenderTexture Tex; public string Key; public float Used; public bool Ready; }
        struct Job { public VillagerData Data; public string Key; }

        readonly Dictionary<int, Shot> _shots = new Dictionary<int, Shot>();
        readonly Queue<Job> _queue = new Queue<Job>();
        readonly HashSet<int> _queuedIds = new HashSet<int>();
        Camera _cam;
        Transform _stage;

        static readonly Vector3 StudioPos = new Vector3(0f, -9000f, 0f);

        /// <summary>The photograph of this villager's face (null until captured, usually ready on the very next frame).</summary>
        public static Texture Get(VillagerData v)
        {
            if (v == null) return null;
            if (_instance == null)
            {
                var go = new GameObject("PortraitStudio");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<PortraitStudio>();
            }
            return _instance.Request(v);
        }

        internal static string KeyOf(VillagerData v)   // Stage 30: shared with RaceStudio3D
        {
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            var a = v.Appearance;
            Color32 sk = a != null ? a.Skin : new Color32(), hr = a != null ? a.Hair : new Color32(), cl = a != null ? a.Clothes : new Color32();
            return (int)stage + "_" + v.Profession + "_" + v.RoyalTitle42 + "_" + (v.Sick ? 1 : 0) + "_" + sk.r + sk.g + "_" + hr.r + hr.g + hr.b + "_" + cl.r + cl.g + "_" + (a != null ? a.HairStyle : 0) +
                   (a != null ? "_" + a.Ears + a.Horns + a.Tail + a.EyeColor + "_" + a.HairCut + a.Beard + "_" + Mathf.RoundToInt(a.HeadScale * 100f) + "_" + Mathf.RoundToInt(a.Height * 100f) : "") + "_b" + Mathf.RoundToInt(sp.BodyScale * 100f);
        }

        Texture Request(VillagerData v)
        {
            string key = KeyOf(v);
            _shots.TryGetValue(v.Id, out var shot);
            if (shot != null) shot.Used = Time.unscaledTime;
            bool texValid = shot != null && shot.Ready && shot.Tex != null && shot.Tex.IsCreated();
            if ((!texValid || shot.Key != key) && !_queuedIds.Contains(v.Id))
            {
                _queuedIds.Add(v.Id);
                _queue.Enqueue(new Job { Data = v, Key = key });
            }
            return texValid ? shot.Tex : null;
        }

        void EnsureStudio()
        {
            if (_cam != null) return;
            _stage = new GameObject("Stage").transform;
            _stage.SetParent(transform, false);
            _stage.position = StudioPos;
            var camGo = new GameObject("PortraitCamera");
            camGo.transform.SetParent(transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.enabled = false;
            _cam.cullingMask = 1 << Layer;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.16f, 0.2f, 0.27f, 1f);
            _cam.fieldOfView = 22f;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 6f;
            _cam.allowHDR = false;
            _cam.allowMSAA = true;
            _cam.depth = -50f;
            var key = new GameObject("PortraitKeyLight").AddComponent<Light>();
            key.transform.SetParent(_stage, false);
            key.transform.localPosition = new Vector3(0.6f, 2.0f, 1.2f);
            key.type = LightType.Point;
            key.range = 4f;
            key.intensity = 2.2f;
            key.color = new Color(1f, 0.96f, 0.9f);
            var fill = new GameObject("PortraitFillLight").AddComponent<Light>();
            fill.transform.SetParent(_stage, false);
            fill.transform.localPosition = new Vector3(-0.8f, 1.4f, 1.0f);
            fill.type = LightType.Point;
            fill.range = 4f;
            fill.intensity = 1.0f;
            fill.color = new Color(0.8f, 0.86f, 1f);
        }

        void LateUpdate()
        {
            int done = 0;
            while (_queue.Count > 0 && done < RendersPerFrame)
            {
                var job = _queue.Dequeue();
                if (job.Data == null) continue;
                _queuedIds.Remove(job.Data.Id);
                RenderOne(job.Data, job.Key);
                done++;
            }
        }

        void RenderOne(VillagerData v, string key)
        {
            EnsureStudio();
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            var model = new GameObject("Sitter");
            model.transform.SetParent(_stage, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            CharacterRig rig = null;
            try { rig = CharacterBuilder.Build(model.transform, v, stage, sp); }
            catch (System.Exception e) { Debug.LogException(e); Destroy(model); return; }

            SetLayer(model.transform);
            // Stage 69 (report 114401): Measure strictly HeadMesh local mesh bounds transformed to world space
            // so long HairTail, hats, or uninitialized Renderer.bounds on newborns NEVER pull the camera off the face!
            Transform headJoint = rig != null ? rig.Joints[CharacterRig.JHead] : null;
            Transform headMeshTr = headJoint != null ? headJoint.Find("HeadMesh") : null;
            var headMf = headMeshTr != null ? headMeshTr.GetComponent<MeshFilter>() : null;
            bool hasHeadBounds = false;
            Vector3 headCenter = Vector3.zero;
            float headH = 0.24f;
            if (headMf != null && headMf.sharedMesh != null)
            {
                Bounds lb = headMf.sharedMesh.bounds;
                headCenter = headMeshTr.TransformPoint(lb.center);
                headH = Mathf.Clamp(lb.size.y * Mathf.Abs(headMeshTr.lossyScale.y), 0.14f, 0.55f);
                hasHeadBounds = true;
            }
            bool any = false;
            Bounds all = default;
            foreach (var rd in model.GetComponentsInChildren<Renderer>(false))
            {
                if (!rd.enabled || !rd.gameObject.activeInHierarchy) continue;
                if (!any) { all = rd.bounds; any = true; }
                else all.Encapsulate(rd.bounds);
            }
            Vector3 aim;
            float dist;
            if (hasHeadBounds)
            {
                aim = headCenter + Vector3.down * (headH * 0.05f);
                dist = Mathf.Clamp(headH * 3.1f, 0.52f, 2.0f);
            }
            else
            {
                Vector3 head = headJoint != null ? headJoint.position : model.transform.position + Vector3.up * (any ? all.size.y * 0.82f : 1.55f);
                float k = any ? Mathf.Clamp(all.size.y / 1.75f, 0.35f, 2.0f) : 1f;
                aim = head + Vector3.up * (0.06f * k);
                dist = 0.95f * k;
            }
            if (rig != null && rig.Crown41 != null && rig.Crown41.activeInHierarchy)
            {
                aim += Vector3.up * 0.02f;
                dist *= 1.08f;
            }
            _cam.farClipPlane = Mathf.Max(6f, dist * 4f);
            _cam.transform.position = aim + model.transform.forward * dist + Vector3.up * (dist * 0.025f);
            _cam.transform.LookAt(aim, Vector3.up);

            if (!_shots.TryGetValue(v.Id, out var shot)) { shot = new Shot(); _shots[v.Id] = shot; Trim(v.Id); }
            if (shot.Tex == null || !shot.Tex.IsCreated())
            {
                if (shot.Tex != null) shot.Tex.Release();
                shot.Tex = new RenderTexture(Size, Size, 16) { name = "Portrait_" + v.Id, antiAliasing = 2 };
                shot.Tex.Create();
            }

            _cam.targetTexture = shot.Tex;
            _cam.Render();
            _cam.targetTexture = null;

            shot.Key = key;
            shot.Ready = true;
            shot.Used = Time.unscaledTime;

            if (rig != null) rig.DestroyMeshes();
            model.SetActive(false);
            Destroy(model);
        }

        static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i));
        }

        /// <summary>Keeps at most MaxCache portraits (never evicts portraits used recently).</summary>
        void Trim(int keepId)
        {
            if (_shots.Count <= MaxCache) return;
            int oldest = int.MinValue;
            float t = float.MaxValue;
            float now = Time.unscaledTime;
            foreach (var kv in _shots)
            {
                if (kv.Key == keepId || _queuedIds.Contains(kv.Key)) continue;
                if (now - kv.Value.Used < 20f) continue;
                if (kv.Value.Used < t) { t = kv.Value.Used; oldest = kv.Key; }
            }
            if (oldest == int.MinValue) return;
            if (_shots[oldest].Tex != null) _shots[oldest].Tex.Release();
            _shots.Remove(oldest);
        }
    }
}
