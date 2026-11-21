using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 30 (task part 13): the full-body 3D preview of the race editor. The same model the game builds for a person
    /// (CharacterBuilder) stands in its own studio far below the planet, on its own layer, lit by its own lamps, and its
    /// own camera draws it into a texture every frame while the editor is open (never while it is closed). The camera
    /// frames the whole figure from its real bounds (head, horns, feet and tail always inside), orbits with the mouse,
    /// shows the front, the side and the back, zooms towards the face and resets; it never touches the planet camera.
    /// The model is rebuilt whenever the race or the first man / woman changes.
    /// Stage 31 (bug report «потрібно щоб вони стояли на постаменті і його щоб можна було крутити»): the figure stands on
    /// a round stone pedestal. Dragging with the mouse turns the pedestal with the figure (the camera stays in front),
    /// up / down tilts the view, «Спереду / Збоку / Ззаду» and «← 45° / 45° →» turn the pedestal, «Обертати» spins it slowly.
    /// The frame is computed from the figure only (a flat shadow or a far helper no longer shrinks it) plus the pedestal.
    /// </summary>
    public sealed class RaceStudio3D : MonoBehaviour
    {
        const int Layer = 30;
        const int TexW = 500, TexH = 680;
        static readonly Vector3 StudioPos = new Vector3(0f, -9500f, 40f);
        static RaceStudio3D _instance;

        Camera _cam;
        Transform _stage, _turn;   // Stage 31: _turn = the pedestal and the figure, turned by _yaw
        GameObject _pedestal;
        bool _spin;
        GameObject _model;
        CharacterRig _rig;
        RenderTexture _tex;
        string _key;
        float _lastShown = -10f;
        Bounds _bounds;
        float _yaw, _pitch = 6f, _zoom = 1f;

        static RaceStudio3D Ensure()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("RaceStudio3D");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<RaceStudio3D>();
            return _instance;
        }

        /// <summary>The live picture of this person (call every frame the preview is visible).</summary>
        public static Texture Show(VillagerData v, int version)
        {
            if (v == null) return null;
            var s = Ensure();
            s.Present(v, version);
            return s._tex;
        }

        public static void Orbit(float dYaw, float dPitch)
        {
            var s = _instance;
            if (s == null) return;
            s._yaw = Mathf.Repeat(s._yaw + dYaw, 360f);
            s._pitch = Mathf.Clamp(s._pitch + dPitch, -20f, 60f);
            s._spin = false;   // Stage 31: a hand on the pedestal stops the slow spin
        }

        /// <summary>Stage 31: turns the pedestal by this many degrees (positive = to the right).</summary>
        public static void Turn(float degrees)
        {
            var s = _instance;
            if (s == null) return;
            s._yaw = Mathf.Repeat(s._yaw + degrees, 360f);
        }

        /// <summary>Stage 31: the slow spin of the pedestal on / off.</summary>
        public static bool Spinning => _instance != null && _instance._spin;
        public static void ToggleSpin()
        {
            var s = Ensure();
            s._spin = !s._spin;
        }

        public static void Zoom(float k)
        {
            var s = _instance;
            if (s != null) s._zoom = Mathf.Clamp(s._zoom * k, 0.6f, 3.5f);
        }

        /// <summary>0 = from the front, 90 = from the side, 180 = from the back.</summary>
        public static void SetView(float yaw)
        {
            var s = _instance;
            if (s == null) return;
            s._yaw = yaw;
            s._pitch = 6f;
            s._spin = false;
        }

        public static void ResetView()
        {
            var s = _instance;
            if (s == null) return;
            s._yaw = 0f;
            s._pitch = 6f;
            s._zoom = 1f;
            s._spin = false;
        }

        void Present(VillagerData v, int version)
        {
            _lastShown = Time.unscaledTime;
            EnsureStudio();
            string key = PortraitStudio.KeyOf(v) + "#" + version;
            if (key != _key || _model == null) Rebuild(v, key);
        }

        void EnsureStudio()
        {
            if (_cam != null) return;
            _stage = new GameObject("Stage").transform;
            _stage.SetParent(transform, false);
            _stage.position = StudioPos;
            _turn = new GameObject("Turntable").transform;   // Stage 31
            _turn.SetParent(_stage, false);
            BuildPedestal(1f);
            _tex = new RenderTexture(TexW, TexH, 16) { name = "RacePreview", antiAliasing = 2 };
            _tex.Create();
            var camGo = new GameObject("RaceStudioCamera");
            camGo.transform.SetParent(transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.enabled = false;
            _cam.cullingMask = 1 << Layer;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.16f, 0.2f, 0.27f, 1f);
            _cam.fieldOfView = 30f;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 40f;
            _cam.allowHDR = false;
            _cam.allowMSAA = true;
            _cam.depth = -49f;
            _cam.targetTexture = _tex;
            var main = Camera.main;
            if (main != null) main.cullingMask &= ~(1 << Layer);   // the studio never shows in the game view
            Lamp("Key", new Vector3(1.6f, 2.8f, 2.4f), 2.4f, new Color(1f, 0.96f, 0.9f));
            Lamp("Fill", new Vector3(-2.0f, 1.6f, 2.0f), 1.1f, new Color(0.8f, 0.86f, 1f));
            Lamp("Rim", new Vector3(0f, 2.4f, -2.4f), 0.9f, new Color(1f, 0.9f, 0.8f));
        }

        void Lamp(string name, Vector3 at, float intensity, Color c)
        {
            var l = new GameObject("RaceStudio" + name).AddComponent<Light>();
            l.transform.SetParent(_stage, false);
            l.transform.localPosition = at;
            l.type = LightType.Point;
            l.range = 9f;
            l.intensity = intensity;
            l.color = c;
        }

        /// <summary>Stage 31: a round stone pedestal with a darker plinth and a thin golden rim; its top is at y = 0.</summary>
        void BuildPedestal(float radius)
        {
            if (_pedestal != null) Destroy(_pedestal);
            _pedestal = new GameObject("Pedestal");
            _pedestal.transform.SetParent(_turn, false);
            float d = radius * 2f;
            PrimitiveFactory.Create("Top", PrimitiveType.Cylinder, _pedestal.transform, new Vector3(0f, -0.06f, 0f), new Vector3(d, 0.06f, d), MaterialFactory.Get(new Color(0.62f, 0.58f, 0.52f), 0.25f));
            PrimitiveFactory.Create("Rim", PrimitiveType.Cylinder, _pedestal.transform, new Vector3(0f, -0.125f, 0f), new Vector3(d * 1.04f, 0.012f, d * 1.04f), MaterialFactory.Get(new Color(0.86f, 0.66f, 0.3f), 0.5f));
            PrimitiveFactory.Create("Plinth", PrimitiveType.Cylinder, _pedestal.transform, new Vector3(0f, -0.24f, 0f), new Vector3(d * 1.12f, 0.1f, d * 1.12f), MaterialFactory.Get(new Color(0.36f, 0.33f, 0.3f), 0.15f));
            SetLayer(_pedestal.transform);
        }

        void Rebuild(VillagerData v, string key)
        {
            if (_rig != null) _rig.DestroyMeshes();
            if (_model != null) Destroy(_model);
            _rig = null;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            _model = new GameObject("RaceModel");
            _model.transform.SetParent(_turn != null ? _turn : _stage, false);
            _model.transform.localPosition = Vector3.zero;
            _model.transform.localRotation = Quaternion.identity;
            try { _rig = CharacterBuilder.Build(_model.transform, v, stage, sp); }
            catch (System.Exception e) { Debug.LogException(e); Destroy(_model); _model = null; return; }
            SetLayer(_model.transform);
            // the whole figure: head to feet, horns and tail included (Stage 31: flat or huge helpers such as a shadow disc
            // are left out, they made the figure tiny in the frame)
            bool any = false;
            _bounds = new Bounds(_model.transform.position + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f));
            foreach (var r in _model.GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds;
                if (b.size.y < 0.02f || b.size.magnitude > 6f) continue;
                if (!any) { _bounds = b; any = true; }
                else _bounds.Encapsulate(b);
            }
            // Stage 31: the pedestal is a little wider than the figure, and it is part of the frame
            float foot = Mathf.Max(_bounds.extents.x, _bounds.extents.z);
            if (_turn != null)
            {
                BuildPedestal(Mathf.Clamp(foot * 1.25f, 0.45f, 1.6f));
                float pr = Mathf.Clamp(foot * 1.25f, 0.45f, 1.6f) * 1.12f;
                _bounds.Encapsulate(new Bounds(_stage.position + Vector3.down * 0.15f, new Vector3(pr * 2f, 0.3f, pr * 2f)));
            }
            _key = key;
        }

        void LateUpdate()
        {
            if (_cam == null) return;
            bool on = _model != null && Time.unscaledTime - _lastShown < 0.5f;
            if (_cam.enabled != on) _cam.enabled = on;
            if (!on) return;
            if (_spin) _yaw = Mathf.Repeat(_yaw + 30f * Time.unscaledDeltaTime, 360f);   // Stage 31: a slow turn
            if (_turn != null) _turn.localRotation = Quaternion.Euler(0f, -_yaw, 0f);    // Stage 31: the pedestal turns, not the camera
            float half = _cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float aspect = (float)TexW / TexH;
            // Stage 31: the figure turns on the pedestal, so the frame is wide enough for any turn
            float h = Mathf.Max(0.3f, _bounds.size.y), w = Mathf.Max(0.3f, Mathf.Sqrt(_bounds.size.x * _bounds.size.x + _bounds.size.z * _bounds.size.z));
            float dist = Mathf.Max(h * 0.5f / Mathf.Tan(half), w * 0.5f / (Mathf.Tan(half) * aspect)) * 1.15f + w * 0.5f;
            dist /= _zoom;
            Vector3 target = _turn != null ? new Vector3(_stage.position.x, _bounds.center.y, _stage.position.z) : _bounds.center;
            if (_zoom > 1.01f)   // zooming in goes towards the face
                target = Vector3.Lerp(target, new Vector3(target.x, _bounds.max.y - h * 0.12f, target.z), Mathf.InverseLerp(1f, 3.5f, _zoom));
            Vector3 dir = _turn != null ? _stage.rotation * (Quaternion.Euler(-_pitch, 0f, 0f) * Vector3.forward)
                                        : _model.transform.rotation * (Quaternion.Euler(-_pitch, _yaw, 0f) * Vector3.forward);
            _cam.transform.position = target + dir * dist;
            _cam.transform.LookAt(target, Vector3.up);
        }

        static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i));
        }

        void OnDestroy()
        {
            if (_rig != null) _rig.DestroyMeshes();
            if (_tex != null) _tex.Release();
            if (_instance == this) _instance = null;
        }
    }
}
