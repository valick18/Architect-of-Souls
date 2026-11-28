using VillageLife.World;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Saving;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 30: the game's black box, so every bug can be handed over with the facts.
    /// - A session log (persistentDataPath/Diagnostics/session_*.log, the last 20 kept): every Unity error, exception
    ///   (with its stack, repeated ones counted instead of flooding), warning, every in-game notification, deaths with
    ///   their cause and needs, saves / loads with their time, new worlds, frame hitches, and once a minute a snapshot
    ///   of every settlement (people, food, wood, stone, buildings, births, deaths, bodies waiting, the hungry, the
    ///   people at funerals, on campaigns, with caravans) and of the whole game (faith, animals, FPS, memory).
    /// - Automatic suspicion checks («ПІДОЗРА» in the log, counted on screen in F3): a villager who walks without moving for
    ///   90 game minutes, a starving villager beside a full store, 15+ people pressed into one spot (not at a
    ///   funeral), a body unburied for more than a day.
    /// - F8: «Звіт про помилку»: the player writes what went wrong; a folder Diagnostics/BugReports/report_* is written with
    ///   report.txt (the note, the game and system data, every settlement, the suspicions, the error summary, the last
    ///   600 log lines), villagers.csv (every person: needs, action, place, roles), save.json (the whole world at that
    ///   moment) and screenshot.png, packed into report_*.zip when the platform can; the folder opens by itself.
    /// </summary>
    public sealed class DiagnosticsRecorder : MonoBehaviour
    {
        public static DiagnosticsRecorder Instance { get; private set; }
        const int RingSize = 3000, KeepSessions = 20;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        string _dir, _logPath, _gameTime = "-";
        StreamWriter _log;
        readonly object _lock = new object();
        readonly Queue<string> _ring = new Queue<string>();
        readonly Dictionary<string, int> _repeats = new Dictionary<string, int>();
        readonly List<string> _suspicions = new List<string>();
        int _errors, _exceptions, _warnings;
        float _flushTimer = 2f, _snapTimer = 15f, _checkTimer = 5f, _hitchTimer;
        int _hitches, _unfocusedFrames;
        float _worstHitch;
        bool _dialog, _busy, _suspendedByMe;
        string _note = "";
        GUIStyle _area;

        sealed class Track { public Vector3 Anchor; public double Since; public bool Reported; }
        readonly Dictionary<int, Track> _tracks = new Dictionary<int, Track>();
        readonly Dictionary<int, int> _hungryDay = new Dictionary<int, int>();
        readonly HashSet<int> _corpseReported = new HashSet<int>();
        readonly Dictionary<int, double> _crowdAt = new Dictionary<int, double>();

        public int Suspicions => _suspicions.Count;
        public int Errors => _errors + _exceptions;
        public string Folder => _dir;

        /// <summary>Writes one line into the session log (any thread).</summary>
        public static void Event(string kind, string text) { if (Instance != null) Instance.Write(kind, text); }

        void Awake()
        {
            Instance = this;
            try
            {
                _dir = Path.Combine(Application.persistentDataPath, "Diagnostics");
                Directory.CreateDirectory(_dir);
                var old = new List<string>(Directory.GetFiles(_dir, "session_*.log"));
                old.Sort(StringComparer.Ordinal);
                for (int i = 0; i < old.Count - (KeepSessions - 1); i++) { try { File.Delete(old[i]); } catch (Exception) { } }
                _logPath = Path.Combine(_dir, "session_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", Inv) + ".log");
                _log = new StreamWriter(_logPath, false, new UTF8Encoding(false));
            }
            catch (Exception e) { Debug.LogWarning("[VillageLife] Diagnostics log could not be opened: " + e.Message); _log = null; }
            Write("СЕСІЯ", "початок. " + SystemLine());
            Application.logMessageReceivedThreaded += OnUnityLog;
            Notifications.Posted += OnNotification;
            GameSession.SessionChanged += OnSession;
        }

        void OnDestroy()
        {
            Application.logMessageReceivedThreaded -= OnUnityLog;
            Notifications.Posted -= OnNotification;
            GameSession.SessionChanged -= OnSession;
            Close();
            if (Instance == this) Instance = null;
        }

        void OnApplicationQuit() { Snapshot(); Write("СЕСІЯ", "гру закрито"); Close(); }

        void Close()
        {
            lock (_lock)
            {
                if (_log == null) return;
                try { _log.Flush(); _log.Dispose(); } catch (Exception) { }
                _log = null;
            }
        }

        static string SystemLine() =>
            "Версія " + Application.version + ", Unity " + Application.unityVersion + ", " + (Debug.isDebugBuild ? "development" : "release") + ", " +
            SystemInfo.operatingSystem + ", CPU " + SystemInfo.processorType + " x" + SystemInfo.processorCount + ", RAM " + SystemInfo.systemMemorySize + " МБ, GPU " +
            SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsMemorySize + " МБ, " + SystemInfo.graphicsDeviceType + "), екран " + Screen.width + "x" + Screen.height;

        void Write(string kind, string text)
        {
            string line = "[" + DateTime.Now.ToString("HH:mm:ss", Inv) + "] [" + _gameTime + "] [" + kind + "] " + text;
            lock (_lock)
            {
                _ring.Enqueue(line);
                while (_ring.Count > RingSize) _ring.Dequeue();
                if (_log != null) { try { _log.WriteLine(line); } catch (Exception) { } }
            }
        }

        void OnUnityLog(string message, string stack, LogType type)
        {
            if (type == LogType.Log) { Write("ЛОГ", message); return; }
            string key = type + ":" + (message.Length > 200 ? message.Substring(0, 200) : message);
            int n;
            lock (_lock) { _repeats.TryGetValue(key, out n); n++; _repeats[key] = n; }
            if (type == LogType.Exception) _exceptions++;
            else if (type == LogType.Warning) _warnings++;
            else _errors++;
            string kind = type == LogType.Exception ? "ВИНЯТОК" : type == LogType.Warning ? "УВАГА" : "ПОМИЛКА";
            if (n <= 3) Write(kind, message + (type != LogType.Warning && !string.IsNullOrEmpty(stack) ? "\n    " + stack.Trim().Replace("\n", "\n    ") : ""));
            else if (n == 10 || n == 100 || n == 1000 || n % 10000 == 0) Write(kind, "(повторилося " + n + " разів) " + message);
        }

        void OnNotification(Notifications.Entry e) => Write("ПОДІЯ", e.Text);

        void OnSession() { Write("СЕСІЯ", "світ завантажено або створено заново"); _tracks.Clear(); _hungryDay.Clear(); _corpseReported.Clear(); _crowdAt.Clear(); }

        void Suspect(string text)
        {
            _suspicions.Add("[" + _gameTime + "] " + text);
            if (_suspicions.Count > 500) _suspicions.RemoveAt(0);
            Write("ПІДОЗРА", text);
        }

        // ------------------------------------------------------------------ the loop

        static bool F8()
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && k.f8Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F8);
#endif
        }

        void Update()
        {
            var root = GameRoot.Instance;
            var t = root != null && root.Clock != null ? root.Clock.State : null;
            if (t != null) _gameTime = "день " + t.Day + " " + Mathf.FloorToInt(t.HourOfDay).ToString("00", Inv) + ":" + Mathf.FloorToInt(t.HourOfDay % 1f * 60f).ToString("00", Inv);
            float dt = Time.unscaledDeltaTime;
            _hitchTimer -= dt;
            // a frame after the window was in the background is not a hitch (the game stood still meanwhile)
            if (!Application.isFocused) _unfocusedFrames = 3; else if (_unfocusedFrames > 0) _unfocusedFrames--;
            if (dt > 0.25f && _unfocusedFrames == 0 && Time.frameCount > 300)
            {
                _hitches++;
                _worstHitch = Mathf.Max(_worstHitch, dt);
                if (_hitchTimer <= 0f)
                {
                    _hitchTimer = 10f;
                    var smh = Sm;
                    Write("ПРОДУКТИВНІСТЬ", "довгий кадр " + Mathf.RoundToInt(dt * 1000f) + " мс; людей " + (smh != null ? smh.TotalPopulation : 0) +
                                       ", висота камери " + (root != null && root.CameraRig != null ? root.CameraRig.Altitude.ToString("0", Inv) : "-") +
                                       ", швидкість " + (t != null ? t.SpeedIndex.ToString(Inv) : "-"));
                }
            }
            if (!_dialog && !InputService.TypingText && F8()) OpenDialog();
            _flushTimer -= dt;
            if (_flushTimer <= 0f) { _flushTimer = 2f; lock (_lock) { try { _log?.Flush(); } catch (Exception) { } } }
            _snapTimer -= dt;
            if (_snapTimer <= 0f) { _snapTimer = 60f; try { Snapshot(); } catch (Exception e) { Write("ПОМИЛКА", "snapshot: " + e.Message); } }
            _checkTimer -= dt;
            if (_checkTimer <= 0f) { _checkTimer = 5f; try { Checks(); } catch (Exception e) { Write("ПОМИЛКА", "checks: " + e.Message); } }
            if (_dialog && !InputService.Suspended) { InputService.Suspended = true; _suspendedByMe = true; }
            if (!_dialog && _suspendedByMe) { InputService.Suspended = false; _suspendedByMe = false; }
        }

        // ------------------------------------------------------------------ snapshots

        static SettlementManager Sm => GameRoot.Instance != null ? GameRoot.Instance.SettlementSystem : null;

        void Snapshot()
        {
            var sm = Sm;
            if (sm == null) return;
            foreach (var line in SettlementLines(sm)) Write("СТАН", line);
            Write("СТАН", GlobalLine(sm));
            _hitches = 0;
            _worstHitch = 0f;
        }

        string GlobalLine(SettlementManager sm)
        {
            var root = GameRoot.Instance;
            int animals = VillageLife.Animals.AnimalManager.Instance != null ? VillageLife.Animals.AnimalManager.Instance.Animals.Count : 0;
            return "світ: поселень " + sm.Settlements.Count + ", людей " + sm.TotalPopulation + ", тварин " + animals +
                   ", караванів " + sm.CaravanCount30 + ", походів " + sm.Warbands.Count +
                   ", віра " + (root != null && root.Powers != null ? Mathf.RoundToInt(root.Powers.Faith) + "/" + Mathf.RoundToInt(root.Powers.FaithCapacity) : "-") +
                   ", пайків голодним " + VillagerBrain.EmergencyMeals30 + ", підозр " + _suspicions.Count +
                   ", помилок " + _errors + ", винятків " + _exceptions + ", FPS " + Mathf.RoundToInt(1f / Mathf.Max(0.001f, Time.smoothDeltaTime)) +
                   ", Mono " + (GC.GetTotalMemory(false) / (1024 * 1024)) + " МБ, швидкість " + (root != null && root.Clock != null ? root.Clock.State.SpeedIndex.ToString(Inv) : "-") +
                   ", довгих кадрів " + _hitches + (_hitches > 0 ? " (найдовший " + Mathf.RoundToInt(_worstHitch * 1000f) + " мс)" : "") +
                   ", висота камери " + (root != null && root.CameraRig != null ? root.CameraRig.Altitude.ToString("0", Inv) : "-");
        }

        IEnumerable<string> SettlementLines(SettlementManager sm)
        {
            foreach (var s in sm.Settlements)
            {
                if (s == null) continue;
                var rt = sm.GetRuntime(s.Id);
                if (rt == null || rt.Population == 0) continue;
                int hungry = 0, starving = 0, mourning = 0, undertakers = 0, war = 0, caravan = 0, sick = 0;
                foreach (var v in rt.Residents)
                {
                    if (v == null || !v.Alive) continue;
                    float f = v.Need(NeedType.Food);
                    if (f < VillagerBrain.UrgentFood) hungry++;
                    if (f < NeedInfo.Critical) starving++;
                    if (v.MourningFor >= 0) mourning++;
                    if (v.Undertaker) undertakers++;
                    if (v.CampaignId != 0) war++;
                    if (v.CaravanId30 != 0) caravan++;
                    if (v.Sick) sick++;
                }
                int bodies = s.Corpses != null ? s.Corpses.Count : 0;
                yield return "«" + s.Name + "»: людей " + rt.Population + ", їжа " + Mathf.RoundToInt(s.Stock.Food) + ", деревина " + Mathf.RoundToInt(s.Stock.Wood) +
                             ", камінь " + Mathf.RoundToInt(s.Stock.Stone) + ", будівель " + s.Buildings.Count + ", народилося " + s.Births + ", померло " + s.Deaths +
                             ", тіл чекає " + bodies + ", голодних " + hungry + " (критично " + starving + "), хворих " + sick + ", на похороні " + mourning +
                             ", гробарів/носіїв " + undertakers + ", у поході " + war + ", з караваном " + caravan;
            }
        }

        // ------------------------------------------------------------------ suspicion checks

        void Checks()
        {
            var sm = Sm;
            var root = GameRoot.Instance;
            if (sm == null || root == null || root.Clock == null || sm.World == null || sm.World.Data == null) return;
            double now = root.Clock.State.TotalMinutes;
            int day = root.Clock.State.Day;
            float R = sm.World.Data.Radius;
            var crowd = new Dictionary<long, int>();
            var crowdHome = new Dictionary<long, int>();
            var seen = new HashSet<int>();
            foreach (var v in sm.Villagers)
            {
                if (v == null || !v.Alive) continue;
                seen.Add(v.Id);
                bool driven = v.Possessed || v.Carried || v.Undertaker || v.CampaignId != 0 || v.CaravanId30 != 0 || v.IsBound || v.InArms;
                // 1) walking without getting anywhere
                if (!_tracks.TryGetValue(v.Id, out var tr)) _tracks[v.Id] = tr = new Track { Anchor = v.Position, Since = now };
                bool walking = v.Phase == ActionPhase.Moving && !driven;
                if (!walking || SphericalMath.ArcDistance(v.Position, tr.Anchor, R) > 0.8f) { tr.Anchor = v.Position; tr.Since = now; tr.Reported = false; }
                else if (!tr.Reported && now - tr.Since > 90.0)
                {
                    tr.Reported = true;
                    var home = sm.GetSettlement(v.SettlementId);
                    Suspect("застряг: " + Who(v, home) + " йде вже " + Mathf.RoundToInt((float)(now - tr.Since)) + " хв і не рухається; дія " + v.Action +
                            ", до цілі " + SphericalMath.ArcDistance(v.Position, v.Destination, R).ToString("0.0", Inv) + ", їжа " + Mathf.RoundToInt(v.Need(NeedType.Food)) +
                            ", вода " + Mathf.RoundToInt(v.Need(NeedType.Water)) + ", місце " + Dir(v.Position));
                }
                // 2) starving beside a full store
                var rt = sm.GetRuntime(v.SettlementId);
                if (rt != null && v.Need(NeedType.Food) < NeedInfo.Critical && rt.Stock.Food >= 5f && !driven &&
                    (!_hungryDay.TryGetValue(v.Id, out var d0) || d0 != day))
                {
                    _hungryDay[v.Id] = day;
                    Suspect("голодує при повному складі (" + Mathf.RoundToInt(rt.Stock.Food) + "): " + Who(v, rt.Data) + ", їжа " + Mathf.RoundToInt(v.Need(NeedType.Food)) +
                            ", дія " + v.Action + "/" + v.Phase + ", до складу " + SphericalMath.ArcDistance(v.Position, rt.StockPoint(v.Position), R).ToString("0.0", Inv) +
                            (v.HoldUntil > now ? ", утримується" : "") + (v.MourningFor >= 0 ? ", на похороні" : ""));
                }
                // 3) a crowd pressed into one spot (cells of about 3 units)
                if (!driven && v.MourningFor < 0)
                {
                    Vector3 p = v.Position.normalized * (R / 3f);
                    long key = ((long)Mathf.RoundToInt(p.x) & 0xFFFFF) | (((long)Mathf.RoundToInt(p.y) & 0xFFFFF) << 20) | (((long)Mathf.RoundToInt(p.z) & 0xFFFFF) << 40);
                    crowd.TryGetValue(key, out int c);
                    crowd[key] = c + 1;
                    crowdHome[key] = v.SettlementId;
                }
            }
            foreach (var kv in crowd)
            {
                if (kv.Value < 15) continue;
                int sid = crowdHome[kv.Key];
                if (_crowdAt.TryGetValue(sid, out var last) && now - last < 60.0) continue;
                _crowdAt[sid] = now;
                var s = sm.GetSettlement(sid);
                if (s != null && s.FestivalMinutesLeft > 0f) continue;
                Suspect("тиснява: " + kv.Value + " людей в одному місці (клітинка ~3 од.) у «" + (s != null ? s.Name : "?") + "»" + DescribeCrowd(sm, kv.Key, R));
            }
            // 4) bodies left unburied for more than a day
            foreach (var s in sm.Settlements)
            {
                if (s == null || s.Corpses == null) continue;
                var rtc = sm.GetRuntime(s.Id);
                if (rtc == null || rtc.Population == 0) continue;   // a dead-out village: nobody is left to bury them
                foreach (var c in s.Corpses)
                    if (c != null && c.Found && now - c.DiedAt > 1440.0 && _corpseReported.Add(c.VillagerId))
                        Suspect("тіло не поховане добу: " + c.Name + " у «" + s.Name + "», етап " + c.Phase + ", носій " + c.CarrierId + ", гробар " + c.DiggerId +
                                ", викопано " + Mathf.RoundToInt(c.DugMinutes) + " хв, місце на кладовищі " + (c.HasPlot ? "є" : "немає"));
            }
            if (_tracks.Count > seen.Count + 200) { var gone = new List<int>(); foreach (var id in _tracks.Keys) if (!seen.Contains(id)) gone.Add(id); foreach (var id in gone) _tracks.Remove(id); }
        }

        static string DescribeCrowd(SettlementManager sm, long key, float R)
        {
            var acts = new Dictionary<string, int>();
            foreach (var v in sm.Villagers)
            {
                if (v == null || !v.Alive) continue;
                Vector3 p = v.Position.normalized * (R / 3f);
                long k = ((long)Mathf.RoundToInt(p.x) & 0xFFFFF) | (((long)Mathf.RoundToInt(p.y) & 0xFFFFF) << 20) | (((long)Mathf.RoundToInt(p.z) & 0xFFFFF) << 40);
                if (k != key) continue;
                string a = v.Action + "/" + v.Phase;
                acts[a] = acts.TryGetValue(a, out int n) ? n + 1 : 1;
            }
            var sb = new StringBuilder("; дії: ");
            foreach (var kv in acts) sb.Append(kv.Key).Append(" ").Append(kv.Value).Append(", ");
            return sb.ToString().TrimEnd(',', ' ');
        }

        static string Who(VillagerData v, SettlementData s) => v.FullName + " (id " + v.Id + ", " + Mathf.FloorToInt(v.AgeYears) + " р., «" + (s != null ? s.Name : "?") + "»)";

        static string Dir(Vector3 d) { var n = d.normalized; return n.x.ToString("0.000", Inv) + ";" + n.y.ToString("0.000", Inv) + ";" + n.z.ToString("0.000", Inv); }

        /// <summary>Called by SettlementManager when somebody dies (before the body is laid down).</summary>
        public static void Death(VillagerData v, string cause)
        {
            if (Instance == null || v == null) return;
            var sm = Sm;
            var s = sm != null ? sm.GetSettlement(v.SettlementId) : null;
            Instance.Write("СМЕРТЬ", Who(v, s) + ": " + (cause ?? "?") + "; їжа " + Mathf.RoundToInt(v.Need(NeedType.Food)) + ", вода " + Mathf.RoundToInt(v.Need(NeedType.Water)) +
                           ", здоров'я " + Mathf.RoundToInt(v.Health) + ", дія " + v.Action + "/" + v.Phase + (s != null ? ", склад " + Mathf.RoundToInt(s.Stock.Food) : ""));
        }

        // ------------------------------------------------------------------ the bug report

        public void OpenDialog() { _dialog = true; _note = ""; }

        void OnGUI()
        {
            if (!_dialog) return;
            if (_area == null) _area = new GUIStyle(GUI.skin.textArea) { fontSize = 15, wordWrap = true };
            GUI.depth = -900;
            float w = Mathf.Min(620f, Screen.width - 40f), h = 330f;
            var r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.Box(r, Loc.Tr("Звіт про помилку (F8)"));
            GUI.Label(new Rect(r.x + 14, r.y + 28, w - 28, 40), Loc.Tr("Опишіть, що сталося і де (необов'язково). Звіт збере журнал, стан світу, усіх людей, збереження й знімок екрана."));
            GUI.SetNextControlName("vl_bug_note");
            _note = GUI.TextArea(new Rect(r.x + 14, r.y + 72, w - 28, h - 140), _note ?? "", 2000, _area);
            GUI.FocusControl("vl_bug_note");
            if (!_busy && GUI.Button(new Rect(r.x + 14, r.y + h - 56, 220, 40), Loc.Tr("Створити звіт"))) StartCoroutine(MakeReport(_note));
            if (GUI.Button(new Rect(r.x + w - 174, r.y + h - 56, 160, 40), Loc.Tr("Скасувати"))) _dialog = false;
            if (_busy) GUI.Label(new Rect(r.x + 250, r.y + h - 48, 200, 30), Loc.Tr("Збираю звіт…"));
        }

        IEnumerator MakeReport(string note)
        {
            _busy = true;
            _dialog = false;
            yield return new WaitForEndOfFrame();   // the screen without the dialog
            string folder = null;
            try
            {
                // Stage 40 (owner: «щоб баг репорти зберігались в одній папці і не архівувались»): every report is a folder inside
                // ONE folder «BugReports» next to the game (VillageLife.exe; the project folder in the editor). No zip: the
                // owner packs the whole folder himself. If that place cannot be written, the old place is used.
                folder = Path.Combine(ReportsRoot40(), "report_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", Inv));
                Directory.CreateDirectory(folder);
                try
                {
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(folder, "screenshot.png"), tex.EncodeToPNG());
                    Destroy(tex);
                }
                catch (Exception e) { Write("ПОМИЛКА", "screenshot: " + e.Message); }
                Write("ЗВІТ", "звіт про помилку: " + (string.IsNullOrEmpty(note) ? "(без опису)" : note));
                File.WriteAllText(Path.Combine(folder, "report.txt"), ReportText(note), new UTF8Encoding(true));
                File.WriteAllText(Path.Combine(folder, "villagers.csv"), VillagersCsv(), new UTF8Encoding(true));
                try
                {
                    var save = GameSession.Capture();
                    if (save != null) File.WriteAllText(Path.Combine(folder, "save.json"), JsonUtility.ToJson(save), new UTF8Encoding(false));
                }
                catch (Exception e) { Write("ПОМИЛКА", "save.json: " + e.Message); }
                lock (_lock) { try { _log?.Flush(); } catch (Exception) { } }
                try { if (_logPath != null) File.Copy(_logPath, Path.Combine(folder, "session.log"), true); } catch (Exception) { }
                int count = 0;
                try { count = Directory.GetDirectories(Path.GetDirectoryName(folder) ?? folder, "report_*").Length; } catch (Exception) { }
                Notifications.Post(Loc.IsEn
                    ? "Bug report saved (" + count + " in folder): " + folder
                    : "Звіт про помилку збережено (" + count + " у папці): " + folder);
                if (!_folderOpened40)   // Stage 40: the folder opens once per session, not after every report
                {
                    _folderOpened40 = true;
                    Application.OpenURL("file:///" + (Path.GetDirectoryName(folder) ?? folder).Replace("\\", "/"));
                }
            }
            catch (Exception e) { Debug.LogError("[VillageLife] Bug report failed: " + e); }
            _busy = false;
        }

        bool _folderOpened40;

        /// <summary>Stage 40: the one folder that collects every bug report (created when missing).</summary>
        string ReportsRoot40()
        {
            try
            {
                string gameDir = Directory.GetParent(Application.dataPath)?.FullName;
                if (!string.IsNullOrEmpty(gameDir))
                {
                    string root = Path.Combine(gameDir, "BugReports");
                    Directory.CreateDirectory(root);
                    string probe = Path.Combine(root, ".write_test");
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                    return root;
                }
            }
            catch (Exception) { }
            string fallback = Path.Combine(_dir ?? Application.persistentDataPath, "BugReports");
            Directory.CreateDirectory(fallback);
            return fallback;
        }

        /// <summary>report_*.zip next to the folder (found at run time). Stage 40: no longer used, reports stay as folders.</summary>
        static string TryZip(string folder)
        {
            try
            {
                var t = Type.GetType("System.IO.Compression.ZipFile, System.IO.Compression.FileSystem") ?? Type.GetType("System.IO.Compression.ZipFile, System.IO.Compression.ZipFile") ??
                        Type.GetType("System.IO.Compression.ZipFile, System.IO.Compression");
                var m = t != null ? t.GetMethod("CreateFromDirectory", new[] { typeof(string), typeof(string) }) : null;
                if (m == null) return null;
                string zip = folder + ".zip";
                if (File.Exists(zip)) File.Delete(zip);
                m.Invoke(null, new object[] { folder, zip });
                return zip;
            }
            catch (Exception) { return null; }
        }

        string ReportText(string note)
        {
            var sb = new StringBuilder();
            sb.AppendLine("ARCHITECT OF SOULS — звіт про помилку");
            sb.AppendLine("Час: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv) + ", у грі: " + _gameTime);
            sb.AppendLine("Опис гравця: " + (string.IsNullOrEmpty(note) ? "(немає)" : note));
            sb.AppendLine("Система: " + SystemLine());
            sb.AppendLine("Журнал сесії: " + _logPath);
            var root = GameRoot.Instance;
            var cam = root != null && root.CameraRig != null ? root.CameraRig.Cam : null;
            if (cam != null) sb.AppendLine("Камера: " + Dir(cam.transform.position) + ", висота " + root.CameraRig.Altitude.ToString("0", Inv));
            var sm = Sm;
            sb.AppendLine();
            sb.AppendLine("== Стан світу ==");
            if (VillageLife.World.WildNature.Instance != null) sb.AppendLine("дика природа: клітинок " + VillageLife.World.WildNature.Instance.CachedCells + " (на розрахунковій поверхні " + VillageLife.World.WildNature.Instance.ApproxCells37 + "), намальовано об'єктів " + VillageLife.World.WildNature.Instance.DrawnInstances + "; крони (етап 39): клітинок " + VillageLife.World.WildNature.Instance.CanopyCells39 + ", намальовано " + VillageLife.World.WildNature.Instance.CanopyDrawn39 + ", густота " + VillageLife.World.WildNature.CanopyDensity39.ToString("0.0", Inv));   // Stage 37, 39
            if (sm != null) sb.AppendLine("далекі поселення (етап 38): намальовано " + sm.FarSettlementsDrawn38 + ", частин " + sm.FarPartsDrawn38);
            if (sm != null) { sb.AppendLine(GlobalLine(sm)); foreach (var l in SettlementLines(sm)) sb.AppendLine(l); }
            sb.AppendLine();
            sb.AppendLine("== Підозри (" + _suspicions.Count + ") ==");
            foreach (var s in _suspicions) sb.AppendLine(s);
            sb.AppendLine();
            sb.AppendLine("== Помилки: " + _errors + ", винятки: " + _exceptions + ", уваги: " + _warnings + " ==");
            lock (_lock) foreach (var kv in _repeats) sb.AppendLine(kv.Value + "x  " + kv.Key);
            sb.AppendLine();
            sb.AppendLine("== Останні записи журналу ==");
            string[] lines;
            lock (_lock) lines = _ring.ToArray();
            for (int i = Mathf.Max(0, lines.Length - 600); i < lines.Length; i++) sb.AppendLine(lines[i]);
            return sb.ToString();
        }

        static string VillagersCsv()
        {
            var sb = new StringBuilder();
            sb.AppendLine("id;name;settlement;age;alive;action;phase;food;water;sleep;rest;safety;health;sick;x;y;z;dest_dist;undertaker;mourning;campaign;caravan;captive;hold;possessed;profession;home");
            var sm = Sm;
            if (sm == null || sm.World == null || sm.World.Data == null) return sb.ToString();
            float R = sm.World.Data.Radius;
            double now = GameRoot.Instance != null && GameRoot.Instance.Clock != null ? GameRoot.Instance.Clock.State.TotalMinutes : 0;
            foreach (var v in sm.Villagers)
            {
                if (v == null) continue;
                var n = v.Position.normalized;
                sb.Append(v.Id).Append(';').Append((v.FullName ?? "").Replace(';', ',')).Append(';').Append(v.SettlementId).Append(';')
                  .Append(v.AgeYears.ToString("0.0", Inv)).Append(';').Append(v.Alive ? 1 : 0).Append(';').Append(v.Action).Append(';').Append(v.Phase).Append(';')
                  .Append(v.Need(NeedType.Food).ToString("0", Inv)).Append(';').Append(v.Need(NeedType.Water).ToString("0", Inv)).Append(';')
                  .Append(v.Need(NeedType.Sleep).ToString("0", Inv)).Append(';').Append(v.Need(NeedType.Rest).ToString("0", Inv)).Append(';')
                  .Append(v.Need(NeedType.Safety).ToString("0", Inv)).Append(';').Append(v.Health.ToString("0", Inv)).Append(';').Append(v.Sick ? 1 : 0).Append(';')
                  .Append(n.x.ToString("0.0000", Inv)).Append(';').Append(n.y.ToString("0.0000", Inv)).Append(';').Append(n.z.ToString("0.0000", Inv)).Append(';')
                  .Append(SphericalMath.ArcDistance(v.Position, v.Destination, R).ToString("0.0", Inv)).Append(';')
                  .Append(v.Undertaker ? 1 : 0).Append(';').Append(v.MourningFor).Append(';').Append(v.CampaignId).Append(';').Append(v.CaravanId30).Append(';')
                  .Append(v.IsCaptive ? 1 : 0).Append(';').Append(v.HoldUntil > now ? 1 : 0).Append(';').Append(v.Possessed ? 1 : 0).Append(';')
                  .Append(v.Profession).Append(';').Append(v.HomeBuildingId).AppendLine();
            }
            return sb.ToString();
        }
    }
}
