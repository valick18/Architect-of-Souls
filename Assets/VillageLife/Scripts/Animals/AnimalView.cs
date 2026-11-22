using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.World;

namespace VillageLife.Animals
{
    /// <summary>
    /// Scene view of one animal: procedural low-poly model (cached per kind + variant), ground snapping, smooth
    /// heading, walk / run cycle of the separate legs, grazing head-down, lying down to sleep, attack lunges,
    /// a dead animal on its side. Distance LOD: hidden beyond ~300 units, not animated beyond ~110.
    /// A trigger SphereCollider lets the interaction code pick it (GetComponent&lt;AnimalView&gt;().Data).
    /// </summary>
    public sealed class AnimalView : MonoBehaviour
    {
        public const float HideDistance = 300f;
        public const float AnimationDistance = 110f;
        const float HideDistanceSqr = HideDistance * HideDistance;
        const float AnimationDistanceSqr = AnimationDistance * AnimationDistance;
        const float SnapDistanceSqr = 160f * 160f;

        public AnimalData Data;

        Planet _planet;
        SimulationClock _clock;
        UnityEngine.Camera _cam;
        Transform _model, _head, _tail;
        Transform[] _legs;
        Transform[] _wings;
        Renderer[] _renderers;
        SphereCollider _collider;
        AnimalParts _parts;
        AnimalKind _builtKind;
        bool _visible = true;
        float _phase;
        float _lie;          // 0 standing .. 1 lying
        float _graze;        // head down 0..1
        float _gait;         // 0 still .. 1 walk .. 2 run
        float _groundTimer;
        Vector3 _ground, _normal;
        Vector3 _lastDir;

        public void Init(AnimalData data, Planet planet, SimulationClock clock, UnityEngine.Camera cam)
        {
            Data = data;
            _planet = planet;
            _clock = clock;
            _cam = cam;
            Build();
            _lastDir = data.Position;
            Vector3 dir = data.Position.normalized;
            _planet.TryGetGround(dir, out _ground, out _normal);
            Vector3 fwd = SphericalMath.ProjectTangent(Vector3.forward, dir, Vector3.right);
            transform.SetPositionAndRotation(_ground, Quaternion.LookRotation(fwd, dir));
        }

        void Build()
        {
            if (_model != null) Destroy(_model.gameObject);
            _builtKind = Data.Kind;
            _parts = AnimalModels.Get(Data.Kind, Data.Variant, Data.Male);
            var info = Data.Info;
            _model = new GameObject("Model").transform;
            _model.SetParent(transform, false);
            float scale = Mathf.Lerp(0.85f, 1.1f, (Data.Id * 0.618f) % 1f) * (Data.AgeDays < 10f ? 0.75f : 1f);
            _model.localScale = Vector3.one * scale;
            _parts.Body.Spawn("Body", _model);
            _head = Pivot("HeadPivot", _parts.HeadPivot, _parts.Head);
            _tail = Pivot("TailPivot", _parts.TailPivot, _parts.Tail);
            _legs = new Transform[_parts.LegPivots.Length];
            for (int i = 0; i < _legs.Length; i++)
                _legs[i] = Pivot("Leg" + i, _parts.LegPivots[i], (!_parts.Bird && i >= 2 && _parts.BackLeg != null) ? _parts.BackLeg : _parts.Leg);
            if (_parts.WingPivots != null)
            {
                _wings = new Transform[_parts.WingPivots.Length];
                for (int i = 0; i < _wings.Length; i++) _wings[i] = Pivot("Wing" + i, _parts.WingPivots[i], _parts.Wing);
            }
            else _wings = null;
            _renderers = GetComponentsInChildren<Renderer>(true);
            if (_collider == null)
            {
                _collider = gameObject.AddComponent<SphereCollider>();
                _collider.isTrigger = true;
            }
            _collider.radius = Mathf.Max(0.85f, info.Size * 1.15f);   // Stage 49: generous click radius so animals select reliably
            _collider.center = new Vector3(0f, _parts.BodyHeight, 0f);
            _visible = true;
        }

        Transform Pivot(string name, Vector3 pos, AssetMesh mesh)
        {
            var p = new GameObject(name).transform;
            p.SetParent(_model, false);
            p.localPosition = pos;
            mesh.Spawn(name + "Mesh", p, Vector3.zero, Quaternion.identity, Vector3.one, Data.Info.Size > 0.6f);
            return p;
        }

        void SetVisible(bool v)
        {
            if (_visible == v) return;
            _visible = v;
            foreach (var r in _renderers) if (r != null) r.enabled = v;
        }

        void Update()
        {
            if (Data == null || _planet == null) return;
            if (Data.Kind != _builtKind) Build();
            float dt = Time.deltaTime;
            float alpha = _clock != null ? _clock.State.TickAlpha : 1f;
            Vector3 dir = Vector3.Slerp(Data.PreviousPosition, Data.Position, alpha).normalized;
            if (_cam == null) _cam = UnityEngine.Camera.main;
            float camDistSqr = _cam != null ? (_cam.transform.position - transform.position).sqrMagnitude : 0f;
            bool visible = camDistSqr < HideDistanceSqr;
            SetVisible(visible);
            if (!visible)
            {
                transform.position = _planet.ApproxSurfacePoint(dir);
                _lastDir = dir;
                return;
            }
            bool animate = camDistSqr < AnimationDistanceSqr;

            // ground snapping (raycast) - every frame when close, a few times per second further away
            _groundTimer -= dt;
            if (animate || _groundTimer <= 0f || (dir - _lastDir).sqrMagnitude > 1e-6f && camDistSqr < SnapDistanceSqr)
            {
                _planet.TryGetGround(dir, out _ground, out _normal);
                _groundTimer = animate ? 0f : 0.25f;
            }
            else _ground = _planet.ApproxSurfacePoint(dir) + (_ground - _planet.ApproxSurfacePoint(_lastDir));

            Vector3 planar = Vector3.ProjectOnPlane(_planet.ApproxSurfacePoint(dir) - _planet.ApproxSurfacePoint(_lastDir), dir);
            _lastDir = dir;
            bool moving = Data.Speed > 0.05f && Data.Alive;
            Vector3 face = transform.forward;
            if (planar.sqrMagnitude > 1e-8f && moving) face = planar.normalized;
            else if (Data.State == AnimalState.Attack || Data.State == AnimalState.Chase)
            {
                Vector3 to = _planet.ApproxSurfacePoint(Data.Destination) - transform.position;
                if (to.sqrMagnitude > 0.01f) face = to;
            }
            face = SphericalMath.ProjectTangent(face, dir, transform.right);
            Vector3 up = Vector3.Slerp(dir, _normal, 0.5f).normalized;
            Quaternion targetRot = Quaternion.LookRotation(face, up);
            transform.SetPositionAndRotation(_ground, Quaternion.Slerp(transform.rotation, targetRot, MathUtil.Damp(8f, dt)));
            if (animate) Animate(moving, dt);
        }

        void Animate(bool moving, float dt)
        {
            var d = Data;
            var info = d.Info;
            float gameMinPerSec = SimulationTime.GameMinutesPerRealSecond * (_clock != null ? _clock.State.Speed : 1f);
            float realSpeed = d.Speed * gameMinPerSec;                     // units per real second
            float targetGait = !moving ? 0f : d.Speed > info.WalkSpeed * 1.3f ? 2f : 1f;
            _gait = Mathf.MoveTowards(_gait, targetGait, dt * 4f);
            float stride = Mathf.Max(0.25f, info.Size * (_gait > 1.2f ? 1.4f : 0.9f));
            float freq = Mathf.Clamp(realSpeed / stride, 0f, 7f);
            _phase += dt * freq * Mathf.PI * 2f;
            float t = Time.time + d.Id * 0.73f;

            bool dead = !d.Alive || d.State == AnimalState.Dead;
            bool sleeping = d.State == AnimalState.Sleep;
            _lie = Mathf.MoveTowards(_lie, dead || sleeping ? 1f : 0f, dt * 1.5f);
            bool grazing = d.State == AnimalState.Graze || d.State == AnimalState.Eat;
            _graze = Mathf.MoveTowards(_graze, grazing && !dead ? 1f : 0f, dt * 2f);

            float amp = _gait <= 1f ? Mathf.Lerp(0f, 28f, _gait) : Mathf.Lerp(28f, 45f, _gait - 1f);
            float bob = Mathf.Abs(Mathf.Sin(_phase)) * 0.04f * info.Size * Mathf.Min(_gait, 1.5f);
            float lunge = d.LungeTimer > 0f ? Mathf.Sin(Mathf.Clamp01(1f - d.LungeTimer / 0.6f) * Mathf.PI) : 0f;

            // body: lie down / side for dead (Stage 49: lift dead carcass slightly so it rests cleanly on top of terrain)
            float drop = dead ? -Mathf.Max(0.16f, info.Size * 0.24f) * _lie : _parts.LegLength * 0.82f * _lie;
            float breathe = dead ? 0f : Mathf.Sin(t * 1.6f) * 0.01f * info.Size;
            _model.localPosition = new Vector3(0f, -drop + bob + breathe, lunge * info.Size * 0.25f);
            float roll = dead ? 85f * _lie : 0f;
            float pitch = _gait > 1.2f ? Mathf.Sin(_phase * 2f) * 3f : 0f;
            _model.localRotation = Quaternion.Euler(pitch - lunge * 8f, 0f, roll);

            // legs: trot (diagonal pairs) or gallop (front/back pairs); folded when lying
            for (int i = 0; i < _legs.Length; i++)
            {
                float off;
                if (_parts.Bird) off = i == 0 ? 0f : Mathf.PI;
                else if (_gait > 1.3f) off = i < 2 ? 0f : Mathf.PI * 0.6f;
                else off = i == 0 || i == 3 ? 0f : Mathf.PI;
                float swing = Mathf.Sin(_phase + off) * amp;
                float fold = _lie * (i < 2 || _parts.Bird ? -80f : 80f);
                _legs[i].localRotation = Quaternion.Euler(swing * (1f - _lie) + fold, 0f, 0f);
            }

            // head: graze down, look around while idle, up when lunging, down when sleeping
            float look = d.State == AnimalState.Idle ? Mathf.Sin(t * 0.7f) * 25f : 0f;
            float nod = _parts.Bird && moving ? Mathf.Sin(_phase * 2f) * 12f : 0f;
            float headPitch = _graze * (60f + Mathf.Sin(t * 3.1f) * 6f) + _lie * 20f - lunge * 20f + nod;
            _head.localRotation = Quaternion.Euler(headPitch, look * (1f - _graze), 0f);

            // tail wag
            float wag = (d.Kind == AnimalKind.Dog ? 35f : 12f) * Mathf.Sin(t * (d.Kind == AnimalKind.Dog ? 9f : 2.3f));
            _tail.localRotation = Quaternion.Euler(_gait > 1.2f ? -25f : 0f, dead ? 0f : wag, 0f);

            // wings: flap when running, folded otherwise
            if (_wings != null)
            {
                float flap = _gait > 1.2f || lunge > 0f ? Mathf.Abs(Mathf.Sin(t * 14f)) * 55f : Mathf.Sin(t * 0.9f) * 2f;
                if (_wings.Length > 0) _wings[0].localRotation = Quaternion.Euler(0f, 0f, -flap);
                if (_wings.Length > 1) _wings[1].localRotation = Quaternion.Euler(0f, 0f, flap);
            }
        }
    }
}
