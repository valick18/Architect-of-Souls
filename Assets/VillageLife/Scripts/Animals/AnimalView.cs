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
        public const float HideDistance = 220f;
        public const float AnimationDistance = 85f;
        const float HideDistanceSqr = HideDistance * HideDistance;
        const float AnimationDistanceSqr = AnimationDistance * AnimationDistance;
        const float SnapDistanceSqr = 135f * 135f;

        public AnimalData Data;

        Planet _planet;
        SimulationClock _clock;
        UnityEngine.Camera _cam;
        Transform _model, _head, _tail;
        Transform[] _legs;
        Transform[] _wings;
        Renderer[] _renderers;
        SphereCollider _collider;
        GameObject _selectionRing67;
        bool _selected67;
        AnimalParts _parts;
        AnimalKind _builtKind;
        bool _visible = true;
        float _phase;
        float _lie;          // 0 standing .. 1 lying
        float _graze;        // head down 0..1
        float _gait;         // 0 still .. 1 walk .. 2 run
        float _groundTimer;
        float _groundOffset68;
        Vector3 _ground, _normal;
        Vector3 _lastDir;
        Vector3 _visualDir;   // Stage 64: continuous smooth direction on sphere (eliminates multi-tick rubber-banding & 180° spin!)

        public void Init(AnimalData data, Planet planet, SimulationClock clock, UnityEngine.Camera cam)
        {
            Data = data;
            _planet = planet;
            _clock = clock;
            _cam = cam;
            Build();
            _lastDir = _visualDir = data.Position.normalized;
            Vector3 dir = _visualDir;
            if (_planet.TryGetGround(dir, out _ground, out _normal))
                _groundOffset68 = (_ground - _planet.Center).magnitude - (_planet.ApproxSurfacePoint(dir) - _planet.Center).magnitude;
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
            _collider.radius = Mathf.Max(1.05f, info.Size * 1.35f);   // Stage 49 + 67: generous click radius so animals select reliably
            _collider.center = new Vector3(0f, Mathf.Max(0.35f, _parts.BodyHeight), 0f);
            // Stage 67: golden selection ring under the animal (mirrors VillagerView selection ring)
            if (_selectionRing67 == null)
            {
                float rr = Mathf.Max(0.55f, info.Size * 0.85f);
                var rb = new MeshBuilder();
                int gold = rb.Col(new Color(1f, 0.86f, 0.25f), 0.1f, 1.4f);
                const int Seg = 16;
                for (int k = 0; k < Seg; k++)
                {
                    float a0 = k * Mathf.PI * 2f / Seg, a1 = (k + 1) * Mathf.PI * 2f / Seg;
                    rb.Beam(new Vector3(Mathf.Cos(a0) * rr, 0.08f, Mathf.Sin(a0) * rr),
                            new Vector3(Mathf.Cos(a1) * rr, 0.08f, Mathf.Sin(a1) * rr), 0.045f, 4, gold);
                }
                _selectionRing67 = rb.Build("AnimalSelectRing67").Spawn("SelectRing67", transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
                _selectionRing67.SetActive(_selected67);
            }
            _visible = true;
        }

        public void SetSelected67(bool selected)
        {
            _selected67 = selected;
            if (_selectionRing67 != null) _selectionRing67.SetActive(selected && _visible);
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
            if (_selectionRing67 != null) _selectionRing67.SetActive(_selected67 && v);
        }

        void Update()
        {
            if (Data == null || _planet == null) return;
            if (Data.Kind != _builtKind) Build();
            float dt = Time.deltaTime;
            Vector3 prevDir = Data.PreviousPosition.sqrMagnitude > 0.5f ? Data.PreviousPosition.normalized : Data.Position.normalized;
            Vector3 currDir = Data.Position.normalized;
            float alpha = _clock != null ? _clock.State.TickAlpha : 1f;
            Vector3 targetDir = (prevDir - currDir).sqrMagnitude < 1e-8f ? currDir : Vector3.Slerp(prevDir, currDir, alpha).normalized;
            if (_visualDir.sqrMagnitude < 0.5f) _visualDir = targetDir;

            if (_cam == null) _cam = UnityEngine.Camera.main;
            float camDistSqr = _cam != null ? (_cam.transform.position - transform.position).sqrMagnitude : 0f;
            bool visible = camDistSqr < HideDistanceSqr;
            SetVisible(visible);
            if (!visible)
            {
                _visualDir = targetDir;
                _lastDir = targetDir;
                transform.position = _planet.ApproxSurfacePoint(targetDir);
                return;
            }
            bool animate = camDistSqr < AnimationDistanceSqr;

            // Stage 68 (reports 223343 & 225419): Interpolate between PreviousPosition and Position using TickAlpha, and damp cleanly with continuous ground projection!
            float gap = SphericalMath.ArcDistance(_visualDir, targetDir, _planet.Data.Radius);
            Vector3 dir;
            if (gap > 8f) dir = targetDir; // instant snap only on genuine long teleports
            else dir = Vector3.Slerp(_visualDir, targetDir, MathUtil.Damp(18f, dt)).normalized;
            _visualDir = dir;

            // ground snapping: refresh raycast height offset periodically, but ALWAYS evaluate exact spherical surface point at dir every frame (zero staircase stutter!)
            _groundTimer -= dt;
            bool movedDir = (dir - _lastDir).sqrMagnitude > 1e-9f;
            if (((movedDir || !_visible) && _groundTimer <= 0f) || Planet.CollidersDirty)
            {
                if (_planet.TryGetGround(dir, out var hitPt, out _normal))
                    _groundOffset68 = (hitPt - _planet.Center).magnitude - (_planet.ApproxSurfacePoint(dir) - _planet.Center).magnitude;
                _groundTimer = animate ? 0.18f : 0.55f;
            }
            _ground = _planet.ApproxSurfacePoint(dir) + dir * _groundOffset68;

            Vector3 planar = Vector3.ProjectOnPlane(_planet.ApproxSurfacePoint(dir) - _planet.ApproxSurfacePoint(_lastDir), dir);
            _lastDir = dir;
            bool moving = (Data.Speed > 0.05f || gap > 0.06f) && Data.Alive;
            Vector3 face = transform.forward;
            if (planar.sqrMagnitude > 1e-7f && moving) face = planar.normalized;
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
            // Stage 68: Possessed animal moves in real-time units/sec even when game is paused or fast-forwarded!
            bool possessed = AnimalManager.Instance != null && AnimalManager.Instance.PossessedAnimalId48 == d.Id;
            float realSpeed;
            float targetGait;
            if (possessed)
            {
                realSpeed = moving ? Mathf.Max(1.8f, d.Speed) : 0f;
                targetGait = !moving ? 0f : (d.Speed > info.WalkSpeed * 2.2f ? 2f : 1.25f);
            }
            else
            {
                float gameMinPerSec = SimulationTime.GameMinutesPerRealSecond * (_clock != null ? _clock.State.Speed : 1f);
                realSpeed = d.Speed * gameMinPerSec;                     // units per real second
                targetGait = !moving ? 0f : d.Speed > info.WalkSpeed * 1.3f ? 2f : 1f;
            }
            _gait = Mathf.MoveTowards(_gait, targetGait, dt * 6f);
            float stride = Mathf.Max(0.32f, info.Size * (_gait > 1.2f ? 1.45f : 0.95f));
            float freq = Mathf.Clamp(realSpeed / stride, 0f, 6.5f);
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

            // body: lie down / side for dead (Stage 49: lift dead carcass slightly; Stage 82 report 094456: natural tucked sleeping pose with zero twitching!)
            float drop = dead ? -Mathf.Max(0.16f, info.Size * 0.24f) * _lie : _parts.LegLength * 0.62f * _lie;
            float breathe = (dead || sleeping) ? 0f : Mathf.Sin(t * 1.6f) * 0.01f * info.Size;
            float activeBob = sleeping ? 0f : bob;
            _model.localPosition = new Vector3(0f, -drop + activeBob + breathe, lunge * info.Size * 0.25f);
            float roll = dead ? 85f * _lie : 0f;
            float pitch = (!sleeping && _gait > 1.2f) ? Mathf.Sin(_phase * 2f) * 3f : 0f;
            _model.localRotation = Quaternion.Euler(pitch - lunge * 8f, 0f, roll);

            // legs: trot (diagonal pairs) or gallop (front/back pairs); cleanly tucked under belly when sleeping (not splayed flat!)
            for (int i = 0; i < _legs.Length; i++)
            {
                float off;
                if (_parts.Bird) off = i == 0 ? 0f : Mathf.PI;
                else if (_gait > 1.3f) off = i < 2 ? 0f : Mathf.PI * 0.6f;
                else off = i == 0 || i == 3 ? 0f : Mathf.PI;
                float swing = Mathf.Sin(_phase + off) * amp;
                float fold = _lie * (_parts.Bird ? -70f : (dead ? (i < 2 ? -65f : 65f) : (i < 2 ? 72f : -68f)));
                _legs[i].localRotation = Quaternion.Euler(swing * (1f - _lie) + fold, 0f, 0f);
            }

            // head: graze down, look around while idle, up when lunging, calm & still when sleeping
            float look = d.State == AnimalState.Idle ? Mathf.Sin(t * 0.7f) * 25f : 0f;
            float nod = _parts.Bird && moving ? Mathf.Sin(_phase * 2f) * 12f : 0f;
            float headPitch = _graze * (60f + Mathf.Sin(t * 3.1f) * 6f) + _lie * 12f - lunge * 20f + nod;
            _head.localRotation = Quaternion.Euler(headPitch, look * (1f - _graze) * (1f - _lie), 0f);

            // tail wag (still when dead or sleeping)
            float wag = (d.Kind == AnimalKind.Dog ? 35f : 12f) * Mathf.Sin(t * (d.Kind == AnimalKind.Dog ? 9f : 2.3f));
            _tail.localRotation = Quaternion.Euler(_gait > 1.2f ? -25f : 0f, (dead || sleeping) ? 0f : wag, 0f);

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
