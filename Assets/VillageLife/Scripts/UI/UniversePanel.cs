using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Saving;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 30 (task part 1): «Створення Всесвіту», the start of every new world. Older saves load without it.
    /// 1. The story (six captions, 6.5 s each, a click or Space shows the next one, «Пропустити» skips): nothing; a thought
    ///    in the silence; the flash of the Big Bang; matter flying apart and cooling; stars of every colour; a galaxy.
    /// 2. The galaxy: thousands of stars of five colours, nebulae and four spiral arms; five stars of the five kinds pulse
    ///    among them; the player picks one by clicking it (its light and climate are shown), then creates the planet.
    /// 3. The planet (one click from a new seed, again and again), its land and biomes, the moons (none to three).
    /// 4. «Почати життя»: seed, star and moons are saved at once (autosave); the camera flies to a fertile region.
    /// The particles are drawn in one GL batch (UI/Default shader with a soft dot); the other windows are hidden meanwhile.
    /// </summary>
    public sealed class UniversePanel : MonoBehaviour
    {
        public static UniversePanel Instance { get; private set; }
        public static bool Active => Instance != null && Instance._phase != Phase.None;

        enum Phase { None, Story, Galaxy, Planet }
        const float CaptionTime = 6.5f;
        const int GalaxyStars = 2600, FieldStars = 1500, Nebulae = 28;

        static readonly string[] Story =
        {
            "До початку часів не було нічого: ні світла, ні темряви, ні часу.",
            "У цій безмежній тиші прокинулася думка. Думка Творця. Твоя.",
            "Одна мить — і думка стала світлом. Світло стало всім.",
            "Мільярди років мчала молода матерія крізь порожнечу, холонучи й збираючись докупи.",
            "Із пилу й світла народилися зорі: блакитні гіганти, білі, жовті, помаранчеві та червоні карлики.",
            "Вони закрутилися в галактику — і в ній одна зоря чекає на твій світ."
        };
        static readonly Color[] StarColors =
        {
            new Color(0.62f, 0.75f, 1f), new Color(0.95f, 0.96f, 1f), new Color(1f, 0.95f, 0.75f), new Color(1f, 0.78f, 0.5f), new Color(1f, 0.55f, 0.45f)
        };
        static readonly float[] StarWeights = { 0.12f, 0.25f, 0.28f, 0.2f, 0.15f };
        static readonly Color[] NebulaColors =
        {
            new Color(0.45f, 0.3f, 0.85f), new Color(0.25f, 0.45f, 0.9f), new Color(0.85f, 0.35f, 0.6f), new Color(0.3f, 0.7f, 0.8f)
        };

        GameRoot _root;
        Phase _phase;
        float _t, _spin;
        int _star = -1, _moons = 1, _seed, _hover = -1;
        string _summary = "";
        Texture2D _dot;
        Material _glMat;
        struct P { public float A, R, Size, Phase; public int Arm, Col; }
        P[] _g;
        Vector4[] _field;   // x, y (0..1), size, colour index
        Vector4[] _neb;     // x, y (0..1), size, colour index
        readonly System.Random _rng = new System.Random(Environment.TickCount);
        GUIStyle _title, _caption, _text, _small, _btn;
        bool _uiHidden;

        public void Init(GameRoot root)
        {
            Instance = this;
            _root = root;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_dot != null) Destroy(_dot);
            if (_glMat != null) Destroy(_glMat);
        }

        /// <summary>Starts the creation of a new world (the old one is cleared first, as «Нова гра» did).</summary>
        public void Begin()
        {
            if (_root == null || !GameSession.IsReady) return;
            GameSession.NewGame();
            _phase = Phase.Story;
            _t = 0f;
            _spin = 0f;
            _star = -1;
            _moons = 1;
            Build();
            if (_root.Clock != null) _root.Clock.State.SetSpeedIndex(0);
        }

        int PickColor()
        {
            float r = (float)_rng.NextDouble(), acc = 0f;
            for (int i = 0; i < StarWeights.Length; i++) { acc += StarWeights[i]; if (r <= acc) return i; }
            return 2;
        }

        void Build()
        {
            _g = new P[GalaxyStars];
            for (int i = 0; i < _g.Length; i++)
            {
                float r = Mathf.Pow((float)_rng.NextDouble(), 0.8f);
                _g[i] = new P { A = (float)_rng.NextDouble() * Mathf.PI * 2f, R = r, Arm = _rng.Next(4), Size = 1.2f + (float)_rng.NextDouble() * 2.6f, Phase = (float)_rng.NextDouble() * 6.28f, Col = PickColor() };
            }
            _field = new Vector4[FieldStars];
            for (int i = 0; i < _field.Length; i++)
                _field[i] = new Vector4((float)_rng.NextDouble(), (float)_rng.NextDouble(), 0.8f + (float)Math.Pow(_rng.NextDouble(), 4) * 4f, PickColor());
            _neb = new Vector4[Nebulae];
            for (int i = 0; i < _neb.Length; i++)
                _neb[i] = new Vector4(0.1f + (float)_rng.NextDouble() * 0.8f, 0.1f + (float)_rng.NextDouble() * 0.8f, 160f + (float)_rng.NextDouble() * 320f, _rng.Next(NebulaColors.Length));
            if (_dot == null)
            {
                _dot = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = "UniverseDot", wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f)) / 32f;
                        float a = Mathf.Clamp01(1f - r);
                        _dot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * a + 0.6f * Mathf.Exp(-r * r * 40f)));
                    }
                _dot.Apply();
            }
            if (_glMat == null)
            {
                var sh = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default");
                if (sh != null) _glMat = new Material(sh) { mainTexture = _dot, hideFlags = HideFlags.HideAndDontSave };
            }
        }

        void Update()
        {
            HideOtherUi(_phase != Phase.None);
            if (_phase == Phase.None) return;
            float dt = Time.unscaledDeltaTime;
            _t += dt;
            if (_phase != Phase.Planet) _spin += dt * (_phase == Phase.Galaxy ? 0.015f : 0.04f);
            if (_root != null && _root.Clock != null && !_root.Clock.State.IsPaused) _root.Clock.State.SetSpeedIndex(0);   // the world waits
            if (_phase == Phase.Story && _t >= CaptionTime * Story.Length) GoGalaxy();
        }

        /// <summary>The other windows (UI Toolkit) are hidden while the universe is created.</summary>
        void HideOtherUi(bool hide)
        {
            if (hide == _uiHidden) return;
            var ui = UiToolkitRoot.Instance;
            if (ui == null || ui.Root == null) return;
            ui.Root.style.display = hide ? DisplayStyle.None : DisplayStyle.Flex;
            _uiHidden = hide;
        }

        void NextCaption()
        {
            int k = Mathf.FloorToInt(_t / CaptionTime);
            _t = (k + 1) * CaptionTime;
            if (_t >= CaptionTime * Story.Length) GoGalaxy();
        }

        void GoGalaxy()
        {
            _phase = Phase.Galaxy;
            _t = CaptionTime * Story.Length;
        }

        void GoPlanet()
        {
            if (_star < 0) _star = 0;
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
            _caption = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Italic };
            _text = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperCenter, wordWrap = true };
            _text.normal.textColor = new Color(0.9f, 0.92f, 1f);
            _small = new GUIStyle(_text) { fontSize = 14 };
            _btn = new GUIStyle(GUI.skin.button) { fontSize = 16 };
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        // one GL batch of soft dots (falls back to GUI textures when the shader is missing)
        bool _gl;
        void BeginDots()
        {
            _gl = _glMat != null && Event.current.type == EventType.Repaint;
            if (!_gl) return;
            GL.PushMatrix();
            _glMat.SetPass(0);
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            GL.Begin(GL.QUADS);
        }

        void Dot(float x, float y, float size, Color c)
        {
            float h = size * 0.5f;
            if (_gl)
            {
                GL.Color(c);
                GL.TexCoord2(0f, 0f); GL.Vertex3(x - h, y - h, 0f);
                GL.TexCoord2(1f, 0f); GL.Vertex3(x + h, y - h, 0f);
                GL.TexCoord2(1f, 1f); GL.Vertex3(x + h, y + h, 0f);
                GL.TexCoord2(0f, 1f); GL.Vertex3(x - h, y + h, 0f);
                return;
            }
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x - h, y - h, size, size), _dot);
            GUI.color = old;
        }

        void EndDots()
        {
            if (!_gl) return;
            GL.End();
            GL.PopMatrix();
            _gl = false;
        }

        void OnGUI()
        {
            if (_phase == Phase.None) return;
            Styles();
            GUI.depth = -1000;
            float w = Screen.width, h = Screen.height;
            if (_phase == Phase.Story) DrawStory(w, h);
            else if (_phase == Phase.Galaxy) DrawGalaxyPick(w, h);
            else DrawPlanet(w, h);
        }

        /// <summary>Screen position of a galaxy star: from the expansion (e) towards its place in the spiral (s).</summary>
        Vector2 GalaxyPos(in P p, float e, float s, float cx, float cy, float maxR)
        {
            float r1 = p.R * e * maxR;
            float arm = p.Arm * Mathf.PI * 0.5f + (p.A % 0.6f - 0.3f) * (p.R < 0.15f ? 6f : 0.9f);
            float a2 = arm + p.R * 5.2f + _spin;
            float rr = Mathf.Lerp(r1, p.R * maxR, s);
            float a = Mathf.LerpAngle(p.A * Mathf.Rad2Deg, a2 * Mathf.Rad2Deg, s) * Mathf.Deg2Rad;
            return new Vector2(cx + Mathf.Cos(a) * rr, cy + Mathf.Sin(a) * rr * Mathf.Lerp(1f, 0.52f, s));
        }

        void DrawSky(float w, float h, float field, float nebula)
        {
            for (int i = 0; i < _neb.Length && nebula > 0f; i++)
            {
                var n = _neb[i];
                var c = NebulaColors[(int)n.w];
                Dot(n.x * w, n.y * h, n.z, new Color(c.r, c.g, c.b, 0.06f * nebula));
            }
            for (int i = 0; i < _field.Length && field > 0f; i++)
            {
                var f = _field[i];
                var c = StarColors[(int)f.w];
                float tw = 0.55f + 0.45f * Mathf.Sin(_t * (0.8f + (i % 7) * 0.3f) + i);
                Dot(f.x * w, f.y * h, f.z * 2.2f, new Color(c.r, c.g, c.b, field * tw));
            }
        }

        void DrawGalaxy(float w, float h, float e, float s, float heat, float alpha)
        {
            float cx = w * 0.5f, cy = h * 0.46f, maxR = Mathf.Min(w, h) * 0.46f;
            for (int i = 0; i < _g.Length; i++)
            {
                var p = _g[i];
                var pos = GalaxyPos(p, e, s, cx, cy, maxR);
                var c = Color.Lerp(StarColors[p.Col], new Color(1f, 0.97f, 0.85f), heat);
                float tw = 0.7f + 0.3f * Mathf.Sin(_t * 1.3f + p.Phase);
                c.a = alpha * tw;
                Dot(pos.x, pos.y, p.Size * (1.6f + heat * 1.8f), c);
            }
            if (s > 0f)
            {
                Dot(cx, cy, 200f * s, new Color(1f, 0.85f, 0.6f, 0.18f * s));
                Dot(cx, cy, 70f * s, new Color(1f, 0.95f, 0.8f, 0.55f * s));
            }
        }

        void DrawStory(float w, float h)
        {
            Fill(new Rect(0, 0, w, h), Color.black);
            int k = Mathf.Clamp(Mathf.FloorToInt(_t / CaptionTime), 0, Story.Length - 1);
            float tk = _t - k * CaptionTime;
            float cx = w * 0.5f, cy = h * 0.46f;
            BeginDots();
            if (k == 0)
                for (int i = 0; i < 12; i++) Dot(cx + Mathf.Sin(i * 7.1f) * w * 0.3f, cy + Mathf.Cos(i * 3.3f) * h * 0.3f, 3f, new Color(1f, 1f, 1f, 0.06f * Mathf.Abs(Mathf.Sin(_t * 0.7f + i))));
            else if (k == 1)
            {
                float g = Mathf.Clamp01(tk / CaptionTime);
                Dot(cx, cy, 4f + g * 26f, new Color(1f, 0.97f, 0.9f, 0.4f + 0.6f * g));
                Dot(cx, cy, 40f + g * 90f, new Color(1f, 0.9f, 0.7f, 0.15f * g));
            }
            else
            {
                float e = 1f - Mathf.Exp(-(_t - 2f * CaptionTime) * 0.35f);   // the expansion, from caption 3
                float s = Mathf.SmoothStep(0f, 1f, (_t - 4f * CaptionTime) / (1.4f * CaptionTime));   // the spiral, from caption 5
                float heat = Mathf.Clamp01(1f - (_t - 2f * CaptionTime) / (2f * CaptionTime));
                float field = Mathf.Clamp01((_t - 3.5f * CaptionTime) / CaptionTime);
                DrawSky(w, h, field, field);
                DrawGalaxy(w, h, e, s, heat, 1f);
            }
            EndDots();
            if (k == 2 && tk < 1.4f) Fill(new Rect(0, 0, w, h), new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.Abs(tk - 0.35f) * 1.2f)));   // the flash
            float fade = Mathf.Clamp01(tk / 1f) * Mathf.Clamp01((CaptionTime - tk) / 0.8f);
            var old = _caption.normal.textColor;
            _caption.normal.textColor = new Color(1f, 0.95f, 0.85f, fade);
            GUI.Label(new Rect(w * 0.12f, h - 190, w * 0.76f, 110), Story[k], _caption);
            _caption.normal.textColor = old;
            GUI.Label(new Rect(0, h - 64, w, 24), "Клацніть або натисніть Пробіл, щоб продовжити", _small);
            if (GUI.Button(new Rect(w - 200, h - 60, 180, 40), "Пропустити ⏭", _btn)) { GoGalaxy(); return; }
            var ev = Event.current;
            if ((ev.type == EventType.MouseDown && ev.button == 0) || (ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Space || ev.keyCode == KeyCode.Return)))
            {
                NextCaption();
                ev.Use();
            }
        }

        /// <summary>The five stars one can choose: on the arms, at fixed places of the galaxy.</summary>
        Vector2 CandidatePos(int i, float w, float h)
        {
            var p = new P { A = 0f, R = 0.32f + i * 0.12f, Arm = i % 4 };
            p.A = 0.1f + i * 0.13f;
            return GalaxyPos(p, 1f, 1f, w * 0.5f, h * 0.46f, Mathf.Min(w, h) * 0.46f);
        }

        void DrawGalaxyPick(float w, float h)
        {
            Fill(new Rect(0, 0, w, h), Color.black);
            var stars = Universe30.Stars;
            var mouse = Event.current.mousePosition;
            if (Event.current.type == EventType.Repaint || Event.current.type == EventType.MouseMove || Event.current.type == EventType.MouseDown)
            {
                _hover = -1;
                for (int i = 0; i < stars.Length; i++) if ((CandidatePos(i, w, h) - mouse).magnitude < 28f) _hover = i;
            }
            BeginDots();
            DrawSky(w, h, 1f, 1f);
            DrawGalaxy(w, h, 1f, 1f, 0f, 0.85f);
            for (int i = 0; i < stars.Length; i++)
            {
                var s = stars[i];
                var pos = CandidatePos(i, w, h);
                float pulse = 1f + 0.18f * Mathf.Sin(_t * 2.4f + i);
                float big = (i == _star ? 1.5f : i == _hover ? 1.3f : 1f) * pulse;
                Dot(pos.x, pos.y, 70f * s.Size * big, new Color(s.Core.r, s.Core.g, s.Core.b, 0.25f));
                Dot(pos.x, pos.y, 22f * s.Size * big, new Color(s.Core.r, s.Core.g, s.Core.b, 1f));
                if (i == _star) Dot(pos.x, pos.y, 120f * pulse, new Color(1f, 1f, 1f, 0.12f));
            }
            EndDots();
            GUI.Label(new Rect(0, 26, w, 44), "Оберіть зорю для свого світу", _title);
            GUI.Label(new Rect(0, 72, w, 24), "Клацніть на одну з п'яти пульсуючих зір галактики", _text);
            for (int i = 0; i < stars.Length; i++)
            {
                var pos = CandidatePos(i, w, h);
                if (i == _hover || i == _star) GUI.Label(new Rect(pos.x - 120, pos.y + 22, 240, 24), stars[i].Name, _text);
                if (GUI.Button(new Rect(pos.x - 26, pos.y - 26, 52, 52), GUIContent.none, GUIStyle.none)) _star = i;
            }
            if (_star >= 0)
            {
                var s = stars[_star];
                float pw = Mathf.Min(640f, w - 40f);
                var r = new Rect((w - pw) * 0.5f, h - 170f, pw, 150f);
                Fill(r, new Color(0.04f, 0.05f, 0.1f, 0.85f));
                GUI.Label(new Rect(r.x, r.y + 10, pw, 28), s.Name, _title);
                GUI.Label(new Rect(r.x + 14, r.y + 44, pw - 28, 44), s.Climate + "  Світло " + Mathf.RoundToInt(s.Intensity * 100f) + "% · " + (s.TempShift >= 0f ? "+" : "") + s.TempShift.ToString("0") + " °C", _text);
                if (GUI.Button(new Rect(r.x + pw * 0.5f - 160, r.y + 96, 320, 42), "Далі: створити планету", _btn)) GoPlanet();
            }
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
            if (GUI.Button(new Rect(r.x + 240, by, 200, 44), "\u2190 \u0406\u043d\u0448\u0430 \u0437\u043e\u0440\u044f", _btn)) GoGalaxy();
            if (GUI.Button(new Rect(r.x + pw - 290, by, 280, 44), "\u2714 \u041f\u043e\u0447\u0430\u0442\u0438 \u0436\u0438\u0442\u0442\u044f", _btn)) Finish();
        }
    }
}
