using System.Collections.Generic;
using UnityEngine;
using VillageLife.Graphics;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 21: the villager card shows the person's real face. The same 3D model the game builds for the person
    /// (CharacterBuilder: face, eyes, brows, hair, beard, wrinkles of old age, clothes) is built once more in a
    /// small hidden studio far below the planet, lit by its own lamp, and photographed into a texture by a
    /// camera that sees only the studio layer. One portrait per frame; it is taken again when the person grows
    /// into another age or the look changes. Until it is ready the painted portrait is shown.
    /// </summary>
    public sealed class PortraitStudio : MonoBehaviour
    {
        const int Layer = 31;
        const int Size = 192;
        static PortraitStudio _instance;

        sealed class Shot { public RenderTexture Tex; public string Key; public float Used; }

        readonly Dictionary<int, Shot> _shots = new Dictionary<int, Shot>();
        Camera _cam;
        Transform _stage;
        GameObject _model;
        CharacterRig _rig;
        int _jobId = -1, _jobFrames;
        string _jobKey;

        static readonly Vector3 StudioPos = new Vector3(0f, -9000f, 0f);

        /// <summary>The photograph of this villager's face (null until the first one is taken).</summary>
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
                   (a != null ? "_" + a.Ears + a.Horns + a.Tail + a.EyeColor + "_" + a.HairCut + a.Beard + "_" + Mathf.RoundToInt(a.HeadScale * 100f) + "_" + Mathf.RoundToInt(a.Height * 100f) : "") + "_b" + Mathf.RoundToInt(sp.BodyScale * 100f);   // Stage 27 + Stage 42: refresh portrait on royal title change
        }

        Texture Request(VillagerData v)
        {
            string key = KeyOf(v);
            _shots.TryGetValue(v.Id, out var shot);
            if (shot != null) shot.Used = Time.unscaledTime;
            if ((shot == null || shot.Key != key) && _jobId < 0) StartShot(v, key);
            return shot != null ? shot.Tex : null;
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

        void StartShot(VillagerData v, string key)
        {
            EnsureStudio();
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            _model = new GameObject("Sitter");
            _model.transform.SetParent(_stage, false);
            _model.transform.localPosition = Vector3.zero;
            _model.transform.localRotation = Quaternion.identity;
            try { _rig = CharacterBuilder.Build(_model.transform, v, stage, sp); }
            catch (System.Exception e) { Debug.LogException(e); Destroy(_model); _model = null; return; }
            SetLayer(_model.transform);
            Vector3 head = _rig != null && _rig.Joints[CharacterRig.JHead] != null ? _rig.Joints[CharacterRig.JHead].position : _model.transform.position + Vector3.up * 1.6f;
            head += Vector3.up * 0.06f;
            // Stage 30: the races of the god are 0.6x .. 1.5x tall with heads up to 1.3x and horns; the camera stood at a
            // fixed 0.95 from the head, so their faces were cut off (big races) or lost in the frame (small ones).
            // Now the distance follows the real size of the figure and its head, and tall horns / hair stay inside.
            bool any = false;
            Bounds all = default;
            foreach (var rd in _model.GetComponentsInChildren<Renderer>(true)) { if (!any) { all = rd.bounds; any = true; } else all.Encapsulate(rd.bounds); }
            float k = any ? Mathf.Lerp(1f, Mathf.Clamp(all.size.y / 1.75f, 0.35f, 2.2f), 0.75f) : 1f;
            float headScale = v.Appearance != null ? Mathf.Clamp(v.Appearance.HeadScale, 0.6f, 1.6f) : 1f;
            float above = any ? all.max.y - head.y : 0f;   // hair, horns
            Vector3 aim = head;
            if (above > 0.32f * k) aim += Vector3.up * Mathf.Min(above - 0.25f * k, 0.6f * k) * 0.45f;
            float dist = 0.95f * k * Mathf.Lerp(1f, headScale, 0.8f) * (above > 0.4f * k ? 1.2f : 1f);
            // Stage 42: keep the royal crown cleanly visible above the head without overlapping the face
            if (_rig != null && _rig.Crown41 != null)
            {
                aim += Vector3.up * (0.022f * k);
                dist *= 1.07f;
            }
            _cam.farClipPlane = Mathf.Max(6f, dist * 4f);
            _cam.transform.position = aim + _model.transform.forward * dist + Vector3.up * 0.02f * k;
            _cam.transform.LookAt(aim - Vector3.up * 0.05f * k, Vector3.up);
            if (!_shots.TryGetValue(v.Id, out var shot)) { shot = new Shot(); _shots[v.Id] = shot; Trim(); }
            if (shot.Tex == null) { shot.Tex = new RenderTexture(Size, Size, 16) { name = "Portrait_" + v.Id, antiAliasing = 2 }; shot.Tex.Create(); }
            _cam.targetTexture = shot.Tex;
            _cam.enabled = true;
            _jobId = v.Id;
            _jobKey = key;
            _jobFrames = 0;
        }

        void LateUpdate()
        {
            if (_jobId < 0) return;
            if (++_jobFrames < 3) return;   // the camera has drawn the sitter into the texture
            _cam.enabled = false;
            _cam.targetTexture = null;
            if (_shots.TryGetValue(_jobId, out var shot)) shot.Key = _jobKey;
            if (_rig != null) _rig.DestroyMeshes();
            if (_model != null) Destroy(_model);
            _model = null;
            _rig = null;
            _jobId = -1;
        }

        static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i));
        }

        /// <summary>Keeps at most 48 portraits (the least recently looked at go first).</summary>
        void Trim()
        {
            if (_shots.Count <= 48) return;
            int oldest = -1;
            float t = float.MaxValue;
            foreach (var kv in _shots) if (kv.Key != _jobId && kv.Value.Used < t) { t = kv.Value.Used; oldest = kv.Key; }
            if (oldest < 0) return;
            if (_shots[oldest].Tex != null) _shots[oldest].Tex.Release();
            _shots.Remove(oldest);
        }
    }
}
