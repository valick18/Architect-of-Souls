using System;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using System.Globalization;
using VillageLife.Core;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 30 (task part 12): F3 shows the performance of the game, F4 writes it to a CSV once a second
    /// (persistentDataPath/perf_*.csv) so a long session or a before / after comparison can be measured:
    /// FPS, average and worst frame, time of every big system per second (VL.* markers, also in the Unity Profiler),
    /// draw calls, batches, SetPass, triangles, GC allocated per frame, used memory, villagers, settlements, animals,
    /// wild-nature cells and objects, the last save and load times.
    /// </summary>
    public sealed class PerfOverlay : MonoBehaviour
    {
        bool _show, _log;
        float _timer;
        int _frames;
        double _frameSum, _frameMax;
        readonly double[] _slots = new double[PerfProbe.Count];
        string _text = "";
        ProfilerRecorder _draw, _batches, _setPass, _tris, _gc, _mem;
        StreamWriter _csv;
        GUIStyle _style;

        void OnEnable()
        {
            _draw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _mem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
        }

        void OnDisable()
        {
            _draw.Dispose(); _batches.Dispose(); _setPass.Dispose(); _tris.Dispose(); _gc.Dispose(); _mem.Dispose();
            CloseLog();
        }

        static long Val(ProfilerRecorder r) => r.Valid ? r.LastValue : 0;

        static bool KeyDown(int f)
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null) return false;
            return f == 3 ? k.f3Key.wasPressedThisFrame : k.f4Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(f == 3 ? KeyCode.F3 : KeyCode.F4);
#endif
        }

        void Update()
        {
            if (!InputService.TypingText)
            {
                if (KeyDown(3)) _show = !_show;
                if (KeyDown(4)) { if (_log) CloseLog(); else OpenLog(); }
            }
            double ms = Time.unscaledDeltaTime * 1000.0;
            _frames++;
            _frameSum += ms;
            if (ms > _frameMax) _frameMax = ms;
            _timer += Time.unscaledDeltaTime;
            if (_timer < 1f) return;
            PerfProbe.Drain(_slots);
            double avg = _frameSum / Mathf.Max(1, _frames);
            var root = GameRoot.Instance;
            int people = root != null && root.SettlementSystem != null ? root.SettlementSystem.TotalPopulation : 0;
            int villages = root != null && root.SettlementSystem != null ? root.SettlementSystem.Settlements.Count : 0;
            int animals = VillageLife.Animals.AnimalManager.Instance != null ? VillageLife.Animals.AnimalManager.Instance.Animals.Count : 0;
            var wild = VillageLife.World.WildNature.Instance;
            long gc = Val(_gc), mem = Val(_mem);
            _text = "FPS " + (1000.0 / Math.Max(0.01, avg)).ToString("0") + "   \u043a\u0430\u0434\u0440 " + avg.ToString("0.0") + " \u043c\u0441 (\u043c\u0430\u043a\u0441 " + _frameMax.ToString("0.0") + ")\n" +
                    "Draw calls " + Val(_draw) + "   Batches " + Val(_batches) + "   SetPass " + Val(_setPass) + "   \u0422\u0440\u0438\u043a\u0443\u0442\u043d\u0438\u043a\u0438 " + (Val(_tris) / 1000) + "k\n" +
                    "GC/\u043a\u0430\u0434\u0440 " + (gc / 1024) + " \u041a\u0411   \u041f\u0430\u043c'\u044f\u0442\u044c " + (mem / (1024 * 1024)) + " \u041c\u0411   Mono " + (GC.GetTotalMemory(false) / (1024 * 1024)) + " \u041c\u0411\n" +
                    "\u041b\u044e\u0434\u0435\u0439 " + people + "   \u041f\u043e\u0441\u0435\u043b\u0435\u043d\u044c " + villages + "   \u0422\u0432\u0430\u0440\u0438\u043d " + animals +
                    (wild != null ? "   \u041f\u0440\u0438\u0440\u043e\u0434\u0430: \u0434\u0456\u043b\u044f\u043d\u043e\u043a " + wild.CachedCells + ", \u043e\u0431'\u0454\u043a\u0442\u0456\u0432 " + wild.DrawnInstances : "") + "\n";
            for (int i = 0; i < PerfProbe.Count; i++)
                _text += PerfProbe.Names[i] + " " + (_slots[i] / Mathf.Max(1, _frames)).ToString("0.00") + " \u043c\u0441/\u043a\u0430\u0434\u0440   ";
            _text += "\n\u041f\u0430\u0439\u043a\u0438 \u0433\u043e\u043b\u043e\u0434\u043d\u0438\u043c: " + VillageLife.Villagers.AI.VillagerBrain.EmergencyMeals30;   // Stage 30: should stay 0
            if (DiagnosticsRecorder.Instance != null)
                _text += "   Підозр: " + DiagnosticsRecorder.Instance.Suspicions + "   Помилок: " + DiagnosticsRecorder.Instance.Errors + "   F8 — звіт про помилку";
            _text += "\n\u0417\u0431\u0435\u0440\u0435\u0436\u0435\u043d\u043d\u044f " + PerfProbe.LastSaveMs.ToString("0") + " \u043c\u0441   \u0417\u0430\u0432\u0430\u043d\u0442\u0430\u0436\u0435\u043d\u043d\u044f " + PerfProbe.LastLoadMs.ToString("0") + " \u043c\u0441" +
                     (_log ? "   \u25cf \u0437\u0430\u043f\u0438\u0441 CSV (F4)" : "   F4 \u2014 \u0437\u0430\u043f\u0438\u0441 CSV");
            if (_log && _csv != null)
            {
                _csv.Write(DateTime.Now.ToString("HH:mm:ss") + ";" + (1000.0 / Math.Max(0.01, avg)).ToString("0.0", CultureInfo.InvariantCulture) + ";" + avg.ToString("0.00", CultureInfo.InvariantCulture) + ";" + _frameMax.ToString("0.00", CultureInfo.InvariantCulture) + ";" +
                           Val(_draw) + ";" + Val(_batches) + ";" + Val(_setPass) + ";" + Val(_tris) + ";" + gc + ";" + mem + ";" + people + ";" + villages + ";" + animals + ";" +
                           (wild != null ? wild.CachedCells + ";" + wild.DrawnInstances : "0;0"));
                for (int i = 0; i < PerfProbe.Count; i++) _csv.Write(";" + (_slots[i] / Mathf.Max(1, _frames)).ToString("0.000", CultureInfo.InvariantCulture));
                _csv.WriteLine();
                _csv.Flush();
            }
            _timer = 0f;
            _frames = 0;
            _frameSum = 0;
            _frameMax = 0;
        }

        void OpenLog()
        {
            try
            {
                string dir = DiagnosticsRecorder.Instance != null && DiagnosticsRecorder.Instance.Folder != null ? DiagnosticsRecorder.Instance.Folder : Application.persistentDataPath;
                string path = Path.Combine(dir, "perf_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
                _csv = new StreamWriter(path, false);
                _csv.Write("time;fps;frame_ms;frame_max_ms;draw_calls;batches;setpass;triangles;gc_bytes;memory_bytes;villagers;settlements;animals;wild_cells;wild_objects");
                foreach (var n in PerfProbe.Names) _csv.Write(";" + n + "_ms");
                _csv.WriteLine();
                _log = true;
                Notifications.Post("\u0417\u0430\u043f\u0438\u0441 \u043f\u0440\u043e\u0434\u0443\u043a\u0442\u0438\u0432\u043d\u043e\u0441\u0442\u0456: " + path);
            }
            catch (Exception e) { Debug.LogException(e); _csv = null; _log = false; }
        }

        void CloseLog()
        {
            if (_csv != null) { try { _csv.Dispose(); } catch (Exception) { } }
            _csv = null;
            _log = false;
        }

        void OnGUI()
        {
            if (!_show) return;
            if (_style == null) { _style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 13, wordWrap = true }; _style.normal.textColor = Color.white; }
            GUI.Box(new Rect(Screen.width - 660f, 40f, 650f, 150f), _text, _style);
        }
    }
}
