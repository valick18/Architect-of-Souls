using UnityEngine;
using VillageLife.Core;
using VillageLife.World;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 17: the grave being dug before the funeral arrives. A dark open pit that widens and deepens with each
    /// spadeful, a growing heap of fresh earth beside it, a spade stuck in the heap when the digger rests. While
    /// the grave is filled again the heap shrinks and the pit closes; then the cemetery draws the finished mound.
    /// </summary>
    public sealed class GravePitView : MonoBehaviour
    {
        Transform _hole, _rim, _heap, _spade;
        float _dug;
        float _side = 1f;   // Stage 25: which side of the pit the earth is thrown to (+1 local right, -1 left)

        /// <summary>Stage 20: forward = the grave's long axis (towards the cemetery gate), so the pit is where the grave will be.</summary>
        public static GravePitView Create(Transform parent, Planet planet, Vector3 dir, Vector3 forward) => Create(parent, planet, dir, forward, 1f);

        /// <summary>Stage 25: heapSide = +1 heap on the local right (+X), -1 on the left; the digger stands on the other side.</summary>
        public static GravePitView Create(Transform parent, Planet planet, Vector3 dir, Vector3 forward, float heapSide)
        {
            dir.Normalize();
            planet.TryGetGround(dir, out var g, out _);
            var go = new GameObject("GravePit");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(g + dir * 0.02f, Quaternion.LookRotation(SphericalMath.ProjectTangent(forward, dir, forward), dir));
            var view = go.AddComponent<GravePitView>();
            view._side = heapSide < 0f ? -1f : 1f;   // Stage 25
            view.Build();
            return view;
        }

        static GameObject Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var p = PrimitiveFactory.Create(name, type, parent, pos, scale, m);
            var mr = p.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }

        void Build()
        {
            var earth = MaterialFactory.Get(new Color(0.36f, 0.25f, 0.16f));
            var dark = MaterialFactory.Get(new Color(0.11f, 0.08f, 0.06f));
            var wood = MaterialFactory.Get(new Color(0.5f, 0.36f, 0.22f));
            var iron = MaterialFactory.Get(new Color(0.45f, 0.46f, 0.48f), 0.4f);
            _rim = Part("Rim", PrimitiveType.Cube, transform, new Vector3(0f, 0.025f, 0f), new Vector3(1.15f, 0.05f, 2.25f), earth).transform;
            _hole = Part("Hole", PrimitiveType.Cube, transform, new Vector3(0f, 0.04f, 0f), new Vector3(0.85f, 0.04f, 1.95f), dark).transform;
            // Stage 25: a narrower heap right beside the rim, inside the gap to the neighbouring grave
            _heap = Part("Heap", PrimitiveType.Sphere, transform, new Vector3(1.0f * _side, 0f, 0f), new Vector3(HeapW, 0.5f, HeapL), earth).transform;
            _spade = new GameObject("Spade").transform;
            _spade.SetParent(transform, false);
            _spade.localPosition = new Vector3(1.0f * _side, 0.35f, 0.4f);
            _spade.localRotation = Quaternion.Euler(0f, 0f, -14f * _side);
            Part("Handle", PrimitiveType.Cube, _spade, new Vector3(0f, 0.45f, 0f), new Vector3(0.05f, 0.9f, 0.05f), wood);
            Part("Blade", PrimitiveType.Cube, _spade, new Vector3(0f, -0.08f, 0f), new Vector3(0.22f, 0.28f, 0.03f), iron);
            SetDug(0f, true);
        }

        const float HeapW = 0.7f, HeapL = 1.5f;   // Stage 25 (was 1 x 1.7)

        /// <summary>0..1 how much of the grave is dug. busy = somebody is digging right now (spade in hand).</summary>
        public void SetDug(float k, bool busy)
        {
            _dug = Mathf.Clamp01(k);
            float open = Mathf.Lerp(0.35f, 1f, _dug);
            if (_hole != null) _hole.localScale = new Vector3(0.85f * open, 0.04f, 1.95f * open);
            if (_rim != null) _rim.localScale = new Vector3(0.85f * open + 0.3f, 0.05f, 1.95f * open + 0.3f);
            float heap = Mathf.Lerp(0.15f, 1f, _dug);
            if (_heap != null) _heap.localScale = new Vector3(HeapW * heap, 0.55f * heap, HeapL * heap);
            if (_spade != null) _spade.gameObject.SetActive(_dug >= 1f && !busy);
        }

        /// <summary>0..1 how much of the earth went back in after the coffin was lowered.</summary>
        public void SetFilled(float k)
        {
            float filled = Mathf.Clamp01(k);
            if (_spade != null) _spade.gameObject.SetActive(false);
            float heap = Mathf.Lerp(1f, 0.1f, filled);
            if (_heap != null) _heap.localScale = new Vector3(HeapW * heap, 0.55f * heap, HeapL * heap);
            float open = Mathf.Lerp(1f, 0.2f, filled);
            if (_hole != null) _hole.localScale = new Vector3(0.85f * open, 0.04f, 1.95f * open);
        }
    }
}
