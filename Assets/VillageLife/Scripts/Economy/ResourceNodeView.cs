using UnityEngine;
using VillageLife.Graphics;
using VillageLife.World;

namespace VillageLife.Economy
{
    /// <summary>
    /// Visual + pick target of a resource node. Shows depletion (empty bush, worked-out quarry) and regrowth.
    /// Stage 14 trees: the first cut fells the tree (it falls over).
    /// Fix pack: a felled tree leaves NO stump. The trunk is cut into logs that lie in a neat stack beside the spot
    /// (parallel logs in a 3-2-1 pyramid, each upper log in the groove of two below, the stack resting on the ground
    /// and following its slope). The stack shrinks from the top while the woodcutters carry the logs to the store;
    /// then the spot is clean ground (no model, no pick collider) until a sapling grows there into a tree again.
    /// </summary>
    public sealed class ResourceNodeView : MonoBehaviour
    {
        public ResourceNode Node { get; private set; }
        GameObject[] _fullParts;
        Transform _trunk;
        Vector3 _trunkScale, _trunkPos;
        bool _depletedShown;
        float _timer;

        bool _isTree;
        Transform[] _parts;
        Vector3[] _pos, _scale;
        Quaternion[] _rot;
        int _state = -1;
        float _shownGrowth = -1f, _shownLogs = -1f;
        float _fall = -1f;
        Vector3 _fallAxis = Vector3.right;
        Transform _logs;
        SphereCollider _col;

        static readonly int[] LogLayers = { 3, 2, 1 };   // bottom to top
        const int LogCount = 6;
        const float LogScale = 1.5f;   // the log piece is 1.6 long and 0.32 thick: 2.4 x 0.48 at this scale
        const float LogGap = 0.5f;     // centre to centre inside a layer (a hair more than the thickness: no overlap)

        public void Bind(ResourceNode node, GameObject[] fullParts, Transform trunk, float colliderRadius, float colliderHeight)
        {
            Node = node;
            _fullParts = fullParts ?? new GameObject[0];
            _trunk = trunk;
            if (_trunk != null) { _trunkScale = _trunk.localScale; _trunkPos = _trunk.localPosition; }
            _isTree = node != null && node.Type == ResourceType.Wood && trunk != null;
            if (_isTree)
            {
                _parts = new Transform[1 + _fullParts.Length];
                _parts[0] = trunk;
                for (int i = 0; i < _fullParts.Length; i++) _parts[i + 1] = _fullParts[i] != null ? _fullParts[i].transform : null;
                _pos = new Vector3[_parts.Length];
                _scale = new Vector3[_parts.Length];
                _rot = new Quaternion[_parts.Length];
                for (int i = 0; i < _parts.Length; i++)
                {
                    if (_parts[i] == null) continue;
                    _pos[i] = _parts[i].localPosition;
                    _scale[i] = _parts[i].localScale;
                    _rot[i] = _parts[i].localRotation;
                }
                float a = (node.Id * 137) % 360 * Mathf.Deg2Rad;
                _fallAxis = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            }
            var col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = colliderRadius;
            col.center = new Vector3(0f, colliderHeight, 0f);
            _col = col;
            _timer = ((node != null ? node.Id : 0) % 10) * 0.05f;
            Refresh(true);
        }

        void Update()
        {
            if (_fall >= 0f) AnimateFall(Time.deltaTime);
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 0.5f;
            Refresh(false);
        }

        void Refresh(bool force)
        {
            if (Node == null) return;
            if (_isTree) { RefreshTree(force); return; }
            bool depleted = !Node.Available;
            if (!force && depleted == _depletedShown) return;
            _depletedShown = depleted;
            for (int i = 0; i < _fullParts.Length; i++) if (_fullParts[i] != null) _fullParts[i].SetActive(!depleted);
            if (_trunk != null)
            {
                _trunk.localScale = depleted ? new Vector3(_trunkScale.x, _trunkScale.y * 0.2f, _trunkScale.z) : _trunkScale;
                _trunk.localPosition = depleted ? new Vector3(_trunkPos.x, _trunkPos.y * 0.2f, _trunkPos.z) : _trunkPos;
            }
        }

        void RefreshTree(bool force)
        {
            var n = Node;
            if (!n.Felled && n.Amount < 1f) { n.Felled = true; n.Growth = 0f; }   // burnt or emptied in an old save
            int state = !n.Felled ? 0 : n.Growth >= 0.15f ? 3 : n.Amount >= 1f ? 1 : 2;
            if (_fall >= 0f) return;
            if (state == _state && !force)
            {
                if (state == 3 && Mathf.Abs(n.Growth - _shownGrowth) > 0.04f) ShowSapling(n.Growth);
                if (state == 1 && Mathf.Abs(n.Amount - _shownLogs) >= 1f) ShowLogs(n.Amount / Mathf.Max(1f, n.MaxAmount));
                return;
            }
            int old = _state;
            _state = state;
            if (state == 1 && old == 0 && !force) { _fall = 0f; return; }   // it falls, then becomes a stump
            ApplyState(state);
        }

        void ApplyState(int state)
        {
            var n = Node;
            switch (state)
            {
                case 0: ShowStanding(1f); SetLogs(false); SetPickable(true); break;
                case 1: ShowCleared(); ShowLogs(n.Amount / Mathf.Max(1f, n.MaxAmount)); SetPickable(true); break;
                case 2: ShowCleared(); SetLogs(false); SetPickable(false); break;   // clean ground: nothing to see or click
                default: ShowSapling(n.Growth); SetLogs(false); SetPickable(true); break;
            }
        }

        void ShowStanding(float k)
        {
            for (int i = 0; i < _parts.Length; i++)
            {
                var p = _parts[i];
                if (p == null) continue;
                p.gameObject.SetActive(true);
                p.localRotation = _rot[i];
                p.localPosition = _pos[i] * k;
                p.localScale = _scale[i] * k;
            }
        }

        /// <summary>Fix pack: nothing of the tree is left on the spot (no stump, no hidden leftover model).</summary>
        void ShowCleared()
        {
            for (int i = 0; i < _parts.Length; i++)
            {
                var p = _parts[i];
                if (p == null) continue;
                p.localRotation = _rot[i];
                p.localPosition = _pos[i];
                p.localScale = _scale[i];
                p.gameObject.SetActive(false);
            }
        }

        void SetPickable(bool on)
        {
            if (_col != null && _col.enabled != on) _col.enabled = on;
        }

        void ShowSapling(float growth)
        {
            _shownGrowth = growth;
            ShowStanding(Mathf.Clamp(growth, 0.15f, 1f));
        }

        void ShowLogs(float share)
        {
            _shownLogs = Node.Amount;
            SetLogs(true);
            int shown = Mathf.Clamp(Mathf.CeilToInt(share * LogCount), 1, LogCount);   // the top logs go first
            for (int i = 0; i < _logs.childCount; i++) _logs.GetChild(i).gameObject.SetActive(i < shown);
        }

        void SetLogs(bool on)
        {
            if (on && _logs == null)
            {
                _logs = new GameObject("Logs").transform;
                _logs.SetParent(transform, false);
                Vector3 side = Vector3.Cross(Vector3.up, _fallAxis).normalized;
                _logs.localPosition = side * 1.5f;
                _logs.localRotation = Quaternion.LookRotation(side, Vector3.up);   // the logs lie along local Z
                var log = AssetLibrary.LogPiece();
                float thick = 0.32f * LogScale;
                float rise = Mathf.Sqrt(thick * thick - 0.25f * LogGap * LogGap);   // an upper log rests in the groove of two
                for (int layer = 0; layer < LogLayers.Length; layer++)
                    for (int k = 0; k < LogLayers[layer]; k++)
                    {
                        float x = (k - (LogLayers[layer] - 1) * 0.5f) * LogGap;
                        float y = thick * 0.5f + layer * rise;
                        log.Spawn("Log", _logs, new Vector3(x, y, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * LogScale);
                    }
                GroundLogs();
            }
            if (_logs != null) _logs.gameObject.SetActive(on);
        }

        /// <summary>Fix pack: the stack rests on the real ground under it (raycast) and follows its slope: never in the air.</summary>
        void GroundLogs()
        {
            var planet = Planet.Instance;
            if (planet == null || planet.Data == null || _logs == null) return;
            Vector3 c = _logs.position;
            Vector3 dir = planet.DirectionOf(c);
            float k = transform.lossyScale.x;
            Vector3 along = _logs.forward * (0.8f * LogScale * 0.85f * k), across = _logs.right * (LogGap * k);
            Vector3[] probes = { c, c + along, c - along, c + across, c - across };
            Vector3 nsum = Vector3.zero;
            float centre = -1f;
            for (int i = 0; i < probes.Length; i++)
            {
                Vector3 d = planet.DirectionOf(probes[i]);
                if (i > 0 && planet.Data.IsWater(d)) continue;
                planet.TryGetGround(d, out var g, out var nrm);
                if (i == 0) centre = (g - planet.Center).magnitude;
                nsum += nrm;
            }
            if (centre < 0f || nsum.sqrMagnitude < 1e-6f) return;
            Vector3 up = Vector3.Slerp(dir, nsum.normalized, 0.85f).normalized;
            _logs.rotation = Quaternion.FromToRotation(_logs.up, up) * _logs.rotation;
            _logs.position = planet.Center + dir * (centre - 0.05f);
        }

        void AnimateFall(float dt)
        {
            _fall += dt / 1.4f;
            float e = Mathf.Min(1f, _fall);
            Quaternion q = Quaternion.AngleAxis(88f * e * e, _fallAxis);
            for (int i = 0; i < _parts.Length; i++)
            {
                var p = _parts[i];
                if (p == null) continue;
                p.gameObject.SetActive(true);
                p.localRotation = q * _rot[i];
                p.localPosition = q * _pos[i];
                p.localScale = _scale[i];
            }
            if (_fall < 1f) return;
            _fall = -1f;
            Vector3 side = Vector3.Cross(_fallAxis, Vector3.up).normalized;
            GestureFx.Dust(transform.position + transform.rotation * (side * 2.2f), transform.up);
            ApplyState(_state);
        }

        public string Describe()
        {
            if (Node == null) return "";
            // Stage 74 (report 140858): show the real fruit tree / wild plant name (e.g. «Дика яблуня», «Бананова пальма») instead of generic «Ягоди»!
            string floraName = Node.Flora > 0 ? FloraInfo.Name(Node.Flora) : null;
            string name = !string.IsNullOrEmpty(floraName) ? floraName : ResourceInfo.GetName(Node.Type);
            if (_isTree && Node.Felled)
                return Node.Amount >= 1f ? "Зрубане дерево: колод " + Mathf.FloorToInt(Node.Amount)
                     : Node.Growth >= 0.15f ? "Молоде дерево: " + Mathf.RoundToInt(Node.Growth * 100f) + "%" : "Вирубка: чиста ділянка";
            return Node.Infinite ? name : name + ": " + Mathf.FloorToInt(Node.Amount) + "/" + Mathf.RoundToInt(Node.MaxAmount);
        }
    }
}
