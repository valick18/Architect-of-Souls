using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Saving;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 30 (task part 1): «Створення Всесвіту», the start of every new world («Новий світ»). Older saves load as
    /// before, without it.
    /// 1. The Big Bang: from nothing, a point, a flash, the matter flying apart, cooling and gathering into the spiral
    ///    arms of a galaxy (about 10 s, may be skipped).
    /// 2. The star: five kinds (yellow, orange and red dwarfs, a white star, a blue giant), each with its light and its
    ///    climate (Universe30): the player picks the one for the planet.
    /// 3. The planet: generated with one click from a new seed (relief, seas, biomes by the star's climate), shown from
    ///    orbit with a summary of land and biomes; «Інша планета» makes another, the moons are chosen (none to three).
    /// 4. «Почати життя»: the world is fixed (seed, star, moons go into every save, and an autosave is written at once,
    ///    so a restart continues on the same planet) and the camera flies to a fertile region.
    /// Drawn with IMGUI over everything; the simulation stands still meanwhile; no other window is shown.
    /// </summary>
    public sealed class UniversePanel : MonoBehaviour
    {
        public static UniversePanel Instance { get; private set; }
        public static bool Active => Instance != null && Instance._phase != Phase.None;

        enum Phase { None, Bang, Star, Planet }
        const float BangLength = 10f;
        const int Particles = 900;

        GameRoot _root;
        Phase _phase;
        float _t;
        int _star, _moons = 1, _seed;
        string _summary = "";
        Texture2D _dot;
        Vector4[] _p;   // angle, speed, arm, size
        readonly System.Random _rng = new System.Random(Environment.TickCount);
        GUIStyle _title, _text, _small, _btn;

        public void Init(GameRoot root)
        {
            Instance = this;
            _root = root;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_dot != null) Destroy(_dot);
        }

        /// <summary>Starts the creation of a new world (the old one is cleared first, as «Нова гра» did).</summary>
        public void Begin()
        {
            if (_root == null || !GameSession.IsReady) return;
            GameSession.NewGame();
            _phase = Phase.Bang;
            _t = 0f;
            _star = 0;
            _moons = 1;
            BuildParticles();
            if (_root.Clock != null) _root.Clock.State.SetSpeedIndex(0);
        }

        void BuildParticles()
        {
            _p = new Vector4[Particles];
            for (int i = 0; i < Particles; i++)
                _p[i] = new Vector4((float)_rng.NextDouble() * Mathf.PI * 2f, 0.12f + (float)_rng.NextDouble() * 0.88f, _rng.Next(3), 1f + (float)_rng.NextDouble() * 3f);
            if (_dot == null)
            {
                _dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "UniverseDot", wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16f, 16f)) / 16f;
                        _dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r)));
                    }
                _dot.Apply();
            }
        }

        void Update()
        {
            if (_phase == Phase.None) return;
            _t += Time.unscaledDeltaTime;
            if (_root != null && _root.Clock != null && !_root.Clock.State.IsPaused) _root.Clock.State.SetSpeedIndex(0);   // the world waits
            if (_phase == Phase.Bang && _t >= BangLength) GoStar();
        }

        void GoStar()
        {
            _phase = Phase.Star;
            _t = 0f;
        }

        void GoPlanet()
        {
            var settings = _root.World != null ? _root.World.Settings : null;
            bool climate = Universe30.Set(settings, _star, _moons);
            _phase = Phase.Planet;
            NewPlanet(climate);
        }

        void NewPlanet(bool unusedClimate = false)
        {
            _seed = _rng.Next(1, int.MaxValue);
            float t0 = Time.realtimeSinceStartup;
            _root.World.Reseed30(_seed);
            Debug.Log("[VillageLife] Universe: planet " + _seed + " generated in " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0") + " ms");
            _summary = Summary(_root.World.Data);
            if (_root.CameraRig != null) _root.CameraRig.SetLevel(ZoomLevel.Planet);
        }

        /// <summary>Land, sea and the share of every biome, from 1500 points spread evenly over the sphere.</summary>
        static string Summary(PlanetData data)
        {
            const int n = 1500;
            var counts = new Dictionary<Biome, int>();
            int water = 0;
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int i = 0; i < n; i++)
            {
                float y = 1f - (i + 0.5f) * 2f / n, r = Mathf.Sqrt(1f - y * y), a = golden * i;
                var dir = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                if (data.IsWater(dir)) { water++; continue; }
                var b = data.Sample(dir).Biome;
                counts[b] = counts.TryGetValue(b, out var c) ? c + 1 : 1;
            }
            var parts = new List<KeyValuePair<Biome, int>>(counts);
            parts.Sort((p, q) => q.Value.CompareTo(p.Value));
            string s = "\u0421\u0443\u0445\u043e\u0434\u0456\u043b " + Mathf.RoundToInt(100f * (n - water) / n) + "% \u00b7 \u0432\u043e\u0434\u0430 " + Mathf.RoundToInt(100f * water / n) + "%\n";
            for (int i = 0; i < parts.Count; i++) s += (i > 0 ? " \u00b7 " : "") + BiomeInfo.GetName(parts[i].Key) + " " + Mathf.Max(1, Mathf.RoundToInt(100f * parts[i].Value / n)) + "%";
            return s;
        }

        void Finish()
        {
            var settings = _root.World != null ? _root.World.Settings : null;
            Universe30.Set(settings, _star, _moons);
            _phase = Phase.None;
            var human = SpeciesRegistry.Get("human");
            var site = SiteEvaluator.FindGoodSite(_root.World.Data, human, new System.Random(_seed), 300, out _);
            if (_root.CameraRig != null)
            {
                _root.CameraRig.Teleport(site, _root.CameraRig.PlanetAltitude);
                _root.CameraRig.FocusOn(site, _root.CameraRig.RegionAltitude * 0.45f);
            }
            if (_root.Clock != null) _root.Clock.State.SetSpeedIndex(new SimulationTime().SpeedIndex);
            Notifications.Post("\u0421\u0432\u0456\u0442 \u0441\u0442\u0432\u043e\u0440\u0435\u043d\u043e: " + Universe30.Current.Name + ", \u0441\u0443\u043f\u0443\u0442\u043d\u0438\u043a\u0456\u0432 " + _moons +
                               ". \u0421\u0442\u0432\u043e\u0440\u0456\u0442\u044c \u0447\u043e\u043b\u043e\u0432\u0456\u043a\u0430 \u0439 \u0436\u0456\u043d\u043a\u0443 (\u043f\u0430\u043d\u0435\u043b\u044c \u0432\u043d\u0438\u0437\u0443, \u043a\u043b\u0430\u0432\u0456\u0448\u0456 M \u0456 N).");
            DiagnosticsRecorder.Event("СВІТ", "новий світ: seed " + _seed + ", зоря " + Universe30.Current.Name + ", супутників " + _moons + "; " + _summary.Replace("\n", " "));
            try { GameSession.SaveTo(SaveSystem.AutoSaveSlot); }   // the chosen world is kept at once
            catch (Exception e) { Debug.LogException(e); }
        }

        // ------------------------------------------------------------------ drawing

        void Styles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
            _title.normal.textColor = new Color(1f, 0.93f, 0.75f);
            _text = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.UpperCenter, wordWrap = true };
            _text.normal.textColor = new Color(0.9f, 0.92f, 1f);
            _small = new GUIStyle(_text) { fontSize = 13 };
            _btn = new GUIStyle(GUI.skin.button) { fontSize = 15 };
        }

        void OnGUI()
        {
            if (_phase == Phase.None) return;
            Styles();
            GUI.depth = -1000;
            float w = Screen.width, h = Screen.height;
            if (_phase == Phase.Bang) DrawBang(w, h);
            else if (_phase == Phase.Star) DrawStars(w, h);
            else DrawPlanet(w, h);
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void Dot(float x, float y, float size, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), _dot);
            GUI.color = old;
        }

        void DrawBang(float w, float h)
        {
            Fill(new Rect(0, 0, w, h), Color.black);
            float cx = w * 0.5f, cy = h * 0.5f, maxR = Mathf.Min(w, h) * 0.48f;
            float t = _t;
            if (t < 1f) Dot(cx, cy, 4f + t * 30f, new Color(1f, 1f, 1f, Mathf.Clamp01(t * 2f)));
            else
            {
                float expand = 1f - Mathf.Exp(-(t - 1f) * 0.9f);
                float spiral = Mathf.SmoothStep(0f, 1f, (t - 4f) / 3.5f);
                for (int i = 0; i < _p.Length; i++)
                {
                    var p = _p[i];
                    float r1 = p.y * expand * maxR;
                    float a1 = p.x;
                    // the galaxy: the matter gathers into three arms that wind round the centre
                    float rr = Mathf.Lerp(r1, p.y * maxR * 0.85f, spiral);
                    float arm = p.z * Mathf.PI * 2f / 3f + (p.x % 0.5f - 0.25f) * 0.7f;
                    float a2 = arm + rr / maxR * 4.2f + (t - 4f) * 0.12f;
                    float a = Mathf.LerpAngle(a1 * Mathf.Rad2Deg, a2 * Mathf.Rad2Deg, spiral) * Mathf.Deg2Rad;
                    float x = cx + Mathf.Cos(a) * rr, y = cy + Mathf.Sin(a) * rr * Mathf.Lerp(1f, 0.55f, spiral);
                    float heat = Mathf.Clamp01(1f - (t - 1f) / 4f);
                    Color c = Color.Lerp(p.y > 0.6f ? new Color(0.6f, 0.75f, 1f, 0.9f) : new Color(1f, 0.85f, 0.6f, 0.9f), new Color(1f, 0.95f, 0.8f, 1f), heat);
                    Dot(x, y, p.w * (1f + heat * 1.5f), c);
                }
                if (spiral > 0f) Dot(cx, cy, 60f * spiral, new Color(1f, 0.9f, 0.7f, 0.5f * spiral));
            }
            if (t > 0.8f && t < 2f) Fill(new Rect(0, 0, w, h), new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.Abs(t - 1.1f) * 1.6f)));   // the flash
            string caption = t < 1f ? "\u0421\u043f\u043e\u0447\u0430\u0442\u043a\u0443 \u043d\u0435 \u0431\u0443\u043b\u043e \u043d\u0456\u0447\u043e\u0433\u043e\u2026" : t < 4f ? "\u0412\u0435\u043b\u0438\u043a\u0438\u0439 \u0432\u0438\u0431\u0443\u0445" :
                             t < 7.5f ? "\u0417 \u043f\u0438\u043b\u0443 \u0439 \u0441\u0432\u0456\u0442\u043b\u0430 \u043d\u0430\u0440\u043e\u0434\u0436\u0443\u044e\u0442\u044c\u0441\u044f \u0437\u043e\u0440\u0456 \u0442\u0430 \u0433\u0430\u043b\u0430\u043a\u0442\u0438\u043a\u0438" : "\u0421\u0435\u0440\u0435\u0434 \u043c\u0456\u043b\u044c\u044f\u0440\u0434\u0456\u0432 \u0437\u0456\u0440 \u2014 \u043e\u0434\u043d\u0430 \u0434\u043b\u044f \u0432\u0430\u0448\u043e\u0433\u043e \u0441\u0432\u0456\u0442\u0443";
            GUI.Label(new Rect(0, h - 140, w, 50), caption, _title);
            if (GUI.Button(new Rect(w - 190, h - 60, 170, 40), "\u041f\u0440\u043e\u043f\u0443\u0441\u0442\u0438\u0442\u0438 \u23ed", _btn)) GoStar();
        }

        void StarField(float w, float h)
        {
            Fill(new Rect(0, 0, w, h), new Color(0.01f, 0.01f, 0.03f, 1f));
            for (int i = 0; i < _p.Length; i += 2)
            {
                var p = _p[i];
                float x = (Mathf.Sin(p.x * 13.7f) * 0.5f + 0.5f) * w, y = (Mathf.Cos(p.x * 7.3f + p.y * 5f) * 0.5f + 0.5f) * h;
                Dot(x, y, p.w * 0.8f, new Color(1f, 1f, 1f, 0.25f + 0.5f * Mathf.Abs(Mathf.Sin(_t * 0.7f + i))));
            }
        }

        void DrawStars(float w, float h)
        {
            StarField(w, h);
            GUI.Label(new Rect(0, 40, w, 50), "\u041e\u0431\u0435\u0440\u0456\u0442\u044c \u0437\u043e\u0440\u044e \u0434\u043b\u044f \u0441\u0432\u043e\u0433\u043e \u0441\u0432\u0456\u0442\u0443", _title);
            var stars = Universe30.Stars;
            float cw = Mathf.Min(220f, (w - 80f) / stars.Length - 12f), ch = 300f;
            float x0 = (w - (cw + 12f) * stars.Length + 12f) * 0.5f, y0 = h * 0.5f - ch * 0.5f;
            for (int i = 0; i < stars.Length; i++)
            {
                var r = new Rect(x0 + i * (cw + 12f), y0, cw, ch);
                Fill(r, i == _star ? new Color(0.35f, 0.28f, 0.12f, 0.9f) : new Color(1f, 1f, 1f, 0.06f));
                var s = stars[i];
                float pulse = 1f + 0.05f * Mathf.Sin(_t * 2f + i);
                Dot(r.center.x, r.y + 80f, 90f * s.Size * pulse, s.Core);
                Dot(r.center.x, r.y + 80f, 160f * s.Size * pulse, new Color(s.Core.r, s.Core.g, s.Core.b, 0.25f));
                GUI.Label(new Rect(r.x + 8, r.y + 150, cw - 16, 30), s.Name, _text);
                GUI.Label(new Rect(r.x + 8, r.y + 180, cw - 16, 80), s.Climate, _small);
                GUI.Label(new Rect(r.x + 8, r.y + 255, cw - 16, 24), "\u0421\u0432\u0456\u0442\u043b\u043e " + Mathf.RoundToInt(s.Intensity * 100f) + "% \u00b7 " + (s.TempShift >= 0f ? "+" : "") + s.TempShift.ToString("0") + " \u00b0C", _small);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) _star = i;
            }
            if (GUI.Button(new Rect(w * 0.5f - 160, y0 + ch + 30, 320, 46), "\u0414\u0430\u043b\u0456: \u0441\u0442\u0432\u043e\u0440\u0438\u0442\u0438 \u043f\u043b\u0430\u043d\u0435\u0442\u0443", _btn)) GoPlanet();
        }

        void DrawPlanet(float w, float h)
        {
            float pw = Mathf.Min(820f, w - 40f), ph = 200f;
            var r = new Rect((w - pw) * 0.5f, h - ph - 20f, pw, ph);
            Fill(r, new Color(0.05f, 0.06f, 0.1f, 0.88f));
            GUI.Label(new Rect(r.x, r.y + 8, pw, 30), "\u0412\u0430\u0448\u0430 \u043f\u043b\u0430\u043d\u0435\u0442\u0430 \u00b7 " + Universe30.Current.Name, _text);
            GUI.Label(new Rect(r.x + 10, r.y + 36, pw - 20, 50), _summary, _small);
            GUI.Label(new Rect(r.x + 10, r.y + 92, 160, 30), "\u0421\u0443\u043f\u0443\u0442\u043d\u0438\u043a\u0438:", _text);
            for (int m = 0; m <= 3; m++)
            {
                string label = m == 0 ? "\u043d\u0435\u043c\u0430\u0454" : m.ToString();
                bool on = _moons == m;
                if (GUI.Button(new Rect(r.x + 170 + m * 90, r.y + 90, 82, 30), (on ? "\u25cf " : "") + label, _btn)) { _moons = m; Universe30.Set(_root.World.Settings, _star, _moons); }
            }
            float by = r.y + ph - 56;
            if (GUI.Button(new Rect(r.x + 10, by, 220, 44), "\u21bb \u0406\u043d\u0448\u0430 \u043f\u043b\u0430\u043d\u0435\u0442\u0430", _btn)) NewPlanet();
            if (GUI.Button(new Rect(r.x + 240, by, 200, 44), "\u2190 \u0406\u043d\u0448\u0430 \u0437\u043e\u0440\u044f", _btn)) GoStar();
            if (GUI.Button(new Rect(r.x + pw - 290, by, 280, 44), "\u2714 \u041f\u043e\u0447\u0430\u0442\u0438 \u0436\u0438\u0442\u0442\u044f", _btn)) Finish();
        }
    }
}
