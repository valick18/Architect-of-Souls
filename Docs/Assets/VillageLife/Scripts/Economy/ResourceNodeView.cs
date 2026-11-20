using UnityEngine;
using VillageLife.Graphics;

namespace VillageLife.Economy
{
    /// <summary>
    /// Visual + pick target of a resource node. Shows depletion (empty bush, worked-out quarry) and regrowth.
    /// Stage 14 trees: the first cut fells the tree (it falls over), the stump stays with a pile of logs that
    /// shrinks as they are carried away, then a sapling grows on the spot into a full tree again.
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
            _timer = (node.Id % 10) * 0.05f;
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
                case 0: ShowStanding(1f); SetLogs(false); break;
                case 1: ShowStump(); ShowLogs(n.Amount / Mathf.Max(1f, n.MaxAmount)); break;
                case 2: ShowStump(); SetLogs(false); break;
                default: ShowSapling(n.Growth); SetLogs(false); break;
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

        void ShowStump()
        {
            for (int i = 1; i < _parts.Length; i++) if (_parts[i] != null) _parts[i].gameObject.SetActive(false);
            _trunk.gameObject.SetActive(true);
            _trunk.localRotation = _rot[0];
            _trunk.localScale = new Vector3(_trunkScale.x, _trunkScale.y * 0.2f, _trunkScale.z);
            _trunk.localPosition = new Vector3(_trunkPos.x, _trunkPos.y * 0.2f, _trunkPos.z);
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
            int shown = Mathf.Clamp(Mathf.CeilToInt(share * 5f), 1, 5);
            for (int i = 0; i < _logs.childCount; i++) _logs.GetChild(i).gameObject.SetActive(i < shown);
        }

        void SetLogs(bool on)
        {
            if (on && _logs == null)
            {
                _logs = new GameObject("Logs").transform;
                _logs.SetParent(transform, false);
                Vector3 side = Vector3.Cross(Vector3.up, _fallAxis).normalized;
                _logs.localPosition = side * 1.3f;
                _logs.localRotation = Quaternion.LookRotation(side, Vector3.up);
                var log = AssetLibrary.LogPiece();
                for (int i = 0; i < 5; i++)
                {
                    int row = i < 3 ? 0 : 1;
                    float x = row == 0 ? (i - 1) * 0.32f : (i - 3.5f) * 0.32f;
                    log.Spawn("Log", _logs, new Vector3(x, 0.12f + row * 0.26f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.6f);
                }
            }
            if (_logs != null) _logs.gameObject.SetActive(on);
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
            string name = ResourceInfo.GetName(Node.Type);
            if (_isTree && Node.Felled)
                return Node.Amount >= 1f ? "Зрубане дерево: колод " + Mathf.FloorToInt(Node.Amount) : "Пень, росте нове дерево " + Mathf.RoundToInt(Node.Growth * 100f) + "%";
            return Node.Infinite ? name : name + ": " + Mathf.FloorToInt(Node.Amount) + "/" + Mathf.RoundToInt(Node.MaxAmount);
        }
    }
}
