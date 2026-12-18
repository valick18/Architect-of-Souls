using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Core
{
    public interface IUiPanel
    {
        /// <summary>Pointer position in GUI space (top-left origin, divided by UiScale).</summary>
        bool ContainsPointer(Vector2 guiPosition);
    }

    /// <summary>Global UI scale for IMGUI (designed for 1080p) with user-configurable multiplier (80%..135%).</summary>
    public static class UiScale
    {
        const string PrefKey = "VL_UiScaleUser";
        static float _userScale = -1f;

        public static float UserScale
        {
            get
            {
                if (_userScale < 0f) _userScale = Mathf.Clamp(PlayerPrefs.GetFloat(PrefKey, 1f), 0.8f, 1.35f);
                return _userScale;
            }
            set
            {
                float c = Mathf.Clamp(value, 0.8f, 1.35f);
                if (Mathf.Approximately(c, _userScale)) return;
                _userScale = c;
                PlayerPrefs.SetFloat(PrefKey, c);
                PlayerPrefs.Save();
            }
        }

        public static float Factor => Mathf.Max(0.6f, (Screen.height / 1080f) * UserScale);
        public static float VirtualWidth => Screen.width / Factor;
        public static float VirtualHeight => Screen.height / Factor;
        public static Vector2 ScreenToGui(Vector2 screen) => new Vector2(screen.x, Screen.height - screen.y) / Factor;
        public static void Apply() => GUI.matrix = Matrix4x4.Scale(new Vector3(Factor, Factor, 1f));
    }

    /// <summary>Lets world input (camera, selection) ignore the pointer while it is over a UI panel.</summary>
    public static class UiBlocker
    {
        static readonly List<IUiPanel> Panels = new List<IUiPanel>();

        public static void Register(IUiPanel panel) { if (!Panels.Contains(panel)) Panels.Add(panel); }
        public static void Unregister(IUiPanel panel) => Panels.Remove(panel);

        public static bool IsPointerOverUi
        {
            get
            {
                if (GUIUtility.hotControl != 0) return true;
                Vector2 p = UiScale.ScreenToGui(InputService.PointerPosition);
                for (int i = 0; i < Panels.Count; i++)
                    if (Panels[i] != null && Panels[i].ContainsPointer(p)) return true;
                return false;
            }
        }

        /// <summary>Stage 12: true when a GUI-space point lies on any open panel (world labels skip it).</summary>
        public static bool IsGuiPointOverUi(Vector2 guiPoint)
        {
            for (int i = 0; i < Panels.Count; i++)
                if (Panels[i] != null && Panels[i].ContainsPointer(guiPoint)) return true;
            return false;
        }

        /// <summary>Stage 12: true when a GUI-space rectangle touches an open panel (centre, corners, edge midpoints).</summary>
        public static bool OverlapsUi(Rect r)
        {
            if (IsGuiPointOverUi(r.center)) return true;
            if (IsGuiPointOverUi(new Vector2(r.xMin, r.yMin)) || IsGuiPointOverUi(new Vector2(r.xMax, r.yMin))) return true;
            if (IsGuiPointOverUi(new Vector2(r.xMin, r.yMax)) || IsGuiPointOverUi(new Vector2(r.xMax, r.yMax))) return true;
            if (IsGuiPointOverUi(new Vector2(r.center.x, r.yMin)) || IsGuiPointOverUi(new Vector2(r.center.x, r.yMax))) return true;
            return false;
        }
    }
}
