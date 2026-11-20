using UnityEngine;

namespace VillageLife.God
{
    public enum AimKind { None, Villager, Animal, Building, Node }

    /// <summary>
    /// Stage 30 (task part 4): the object the god pointed at when he used a power (set by InteractionController for the
    /// click, read once by the power). Valid only for the same direction and the same or the next frame.
    /// </summary>
    public static class AimTarget
    {
        static AimKind _kind;
        static int _id = -1;
        static Vector3 _dir;
        static int _frame = -10;

        public static void Set(AimKind kind, int id, Vector3 dir)
        {
            _kind = kind;
            _id = id;
            _dir = dir.normalized;
            _frame = Time.frameCount;
        }

        public static void Clear() { _kind = AimKind.None; _id = -1; }

        public static bool TryTake(Vector3 dir, out AimKind kind, out int id)
        {
            bool ok = _kind != AimKind.None && Time.frameCount - _frame <= 1 && (dir.normalized - _dir).sqrMagnitude < 1e-6f;
            kind = ok ? _kind : AimKind.None;
            id = ok ? _id : -1;
            Clear();
            return ok;
        }
    }
}
