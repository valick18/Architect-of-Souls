using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Audio;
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
    /// Stage 30 / Stage 86: Cinematic «Створення Всесвіту» (Universe Genesis) at the start of every new world.
    /// 1. Six-chapter cinematic story with Cormorant Garamond typography, letterbox framing, deep-space nebulae,
    ///    interactive «Click to Ignite the Universe» climax (auto-ignites smoothly after 3.8s), blinding golden-white
    ///    Big Bang with horizontal anamorphic flare & dual expanding shockwaves, cooling nebulae, diffraction stars,
    ///    and a 4-arm spiral galaxy with subtle mouse parallax and procedural audio accents.
    /// 2. Star selection: 5 pulsing stars with orbital reticles & star-chart labels; selecting one opens a sleek
    ///    dark-glass dossier card with climate, luminosity, and temperature badges.
    /// 3. Planet genesis: live 3D planet reseed, biome composition bar, moon selector (0–3), and «Почати життя».
    /// </summary>
    public sealed class UniversePanel : MonoBehaviour
    {
        public static UniversePanel Instance { get; private set; }
        public static bool Active => Instance != null && Instance._phase != Phase.None;

        enum Phase { None, Story, Galaxy, SolarSystem, Planet }

        const float StorySceneDuration = 4.8f;
        const float ClimaxAutoWait = 3.2f;      // auto-ignites the Big Bang if the player does not click
        const float ClimaxPromptDelay = 1.1f;   // wait before showing «Click to ignite» prompt
        const float ImplosionDur = 0.46f;       // gravitational collapse before detonation
        const float SilenceDur = 0.09f;         // 90ms vacuum micro-silence at max compression
        const float DetonateAt = ImplosionDur + SilenceDur; // 0.55s
        const int GalaxyStars = 3400, FieldStars = 1800, Nebulae = 42, VortexSparks = 84, BurstCount = 420, RayCount = 28;

        static readonly string[] ChapterNum = { "I", "II", "III", "IV", "V", "VI" };

        static readonly string[] ChapterTitleUa =
        {
            "ДО ПОЧАТКУ ЧАСІВ",
            "ПЕРША ДУМКА",
            "НАРОДЖЕННЯ СВІТЛА",
            "ЕПОХА ТУМАННОСТЕЙ",
            "ПЕРШІ СВІТИЛА",
            "СЕРЦЕ ГАЛАКТИКИ"
        };
        static readonly string[] ChapterTitleEn =
        {
            "BEFORE TIME",
            "THE FIRST THOUGHT",
            "BIRTH OF LIGHT",
            "AGE OF NEBULAE",
            "THE FIRST STARS",
            "HEART OF THE GALAXY"
        };

        static readonly string[] StoryUa =
        {
            "Не було ні світла, ні темряви, ні часу — лише безмежна тиша небуття.",
            "У цій тиші прокинулася думка. Думка Творця. Твоя.",
            "Одна мить — і думка спалахнула світлом. Світло стало всім.",
            "Мільярди років мчала молода матерія крізь порожнечу, холонучи у хмари туманностей.",
            "Із пилу й світла спалахнули зорі — блакитні гіганти, золоті сонця та багряні карлики.",
            "Вони сплелися у величну галактику — і в її рукавах одна зоря вже чекає на твій світ."
        };
        static readonly string[] StoryEn =
        {
            "There was neither light, nor darkness, nor time — only the boundless silence of the void.",
            "Within that stillness, a thought awakened. The thought of a Creator. Yours.",
            "A single instant — and thought blazed into light. Light became all things.",
            "For billions of years young matter raced through the void, cooling into vast nebulae.",
            "From dust and light the stars ignited — blue giants, golden suns, and crimson dwarfs.",
            "They wove themselves into a grand galaxy — and within its arms, one star awaits your world."
        };

        static readonly Color[] StarColors =
        {
            new Color(0.58f, 0.76f, 1.00f),
            new Color(0.95f, 0.97f, 1.00f),
            new Color(1.00f, 0.93f, 0.72f),
            new Color(1.00f, 0.74f, 0.44f),
            new Color(0.98f, 0.48f, 0.38f)
        };
        static readonly float[] StarWeights = { 0.13f, 0.25f, 0.28f, 0.20f, 0.14f };

        static readonly Color[] NebulaColors =
        {
            new Color(0.36f, 0.24f, 0.78f),
            new Color(0.16f, 0.42f, 0.86f),
            new Color(0.78f, 0.28f, 0.56f),
            new Color(0.18f, 0.64f, 0.76f),
            new Color(0.86f, 0.58f, 0.28f)
        };

        GameRoot _root;
        Phase _phase;
        float _t;                 // total elapsed time in current sequence
        float _chapterT;          // elapsed time in current story chapter
        int _chapter;             // 0..5 during Phase.Story
        float _bangAge = -1f;     // seconds since Big Bang ignition (< 0 before ignition)
        float _spin;
        float _letterbox;         // 0..1 smooth letterbox height factor
        float _phaseFade;         // 0..1 smooth fade-in when entering Galaxy or Planet
        float _planetFlash;       // 1..0 soft golden reveal flash on planet generation
        Vector2 _parallax;        // smoothed -1..1 mouse offset for subtle depth
        Vector2 _mouseTarget;     // updated in OnGUI (New Input System safe)

        int _star = -1, _moons = 1, _seed, _hover = -1, _lastHover = -1;
        int _sysPlanet = -1, _sysHover = -1, _sysLastHover = -1;
        bool _inGameMap90;
        int _savedSpeed90 = 1;
        string _mapStatus90;
        float _lastStarClickT = -10f, _lastPlanetClickT = -10f;
        int _lastStarClickIdx = -1, _lastPlanetClickIdx = -1;
        readonly int[] _starSystemSeeds = new int[5];
        bool _customOpen, _customDirty;
        Universe30.PlanetProfile86 _editProfile = Universe30.PlanetProfile86.Default;
        string _planetName = "";
        string _summary = "";

        // Dedicated pitch-neutral cinema sound design (never clashes with studio BGM)
        AudioSource _cueSrc;
        AudioClip _clipBigBang, _clipWhoosh, _clipTick;

        // Procedural high-res cosmic textures
        Texture2D _dot, _starTex, _ringTex, _nebTex, _rayTex, _sphereTex, _saturnRingTex, _bgGrad, _vignette;
        Material _glMat, _glAddMat;

        struct P { public float A, R, Size, Phase, Drift; public int Arm, Col; public bool Bright; }
        struct Neb { public float X, Y, Size, Rot, Depth; public int Col; }
        struct Spark { public float Angle, Dist, Speed, Size, Phase; }
        struct Burst3D { public float Vx, Vy, Vz, Size, Heat, Drag, Phase; public int Col; }
        struct Ray { public float Angle, Len, Width, Speed, Alpha, Phase; }

        P[] _g;
        Vector4[] _field;         // x, y (0..1), size, colour index
        Neb[] _neb;
        Spark[] _sparks;
        Burst3D[] _burst;
        Ray[] _rays;
        readonly System.Random _rng = new System.Random(Environment.TickCount);

        // Fonts & styles
        Font _cineFont, _cineItalic;
        bool _fontsLoaded, _stylesReady;
        GUIStyle _eyebrow, _caption, _captionShadow, _promptStyle, _hintStyle;
        GUIStyle _galTitle, _galSub, _starTag, _starTagHot, _cardTitle, _cardBody, _badgeStyle;
        GUIStyle _btnGhost, _btnPrimary, _btnSecondary, _btnSeg, _btnSegOn;
        GUIStyle _pTitle31, _pStar31, _pText31, _pSmall31;
        readonly List<Texture2D> _ownedTex = new List<Texture2D>();
        bool _uiHidden;

        public void Init(GameRoot root)
        {
            Instance = this;
            _root = root;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            DestroyTex(ref _dot);
            DestroyTex(ref _starTex);
            DestroyTex(ref _ringTex);
            DestroyTex(ref _nebTex);
            DestroyTex(ref _rayTex);
            DestroyTex(ref _sphereTex);
            DestroyTex(ref _saturnRingTex);
            DestroyTex(ref _bgGrad);
            DestroyTex(ref _vignette);
            for (int i = 0; i < _ownedTex.Count; i++) if (_ownedTex[i] != null) Destroy(_ownedTex[i]);
            _ownedTex.Clear();
            if (_glMat != null) Destroy(_glMat);
            if (_glAddMat != null) Destroy(_glAddMat);
            DestroyClip(ref _clipBigBang);
            DestroyClip(ref _clipWhoosh);
            DestroyClip(ref _clipTick);
        }

        static void DestroyTex(ref Texture2D t)
        {
            if (t != null) { Destroy(t); t = null; }
        }

        static void DestroyClip(ref AudioClip c)
        {
            if (c != null) { Destroy(c); c = null; }
        }

        /// <summary>Starts the cinematic creation of a new world.</summary>
        public void Begin()
        {
            if (_root == null || !GameSession.IsReady) return;
            _inGameMap90 = false;
            _mapStatus90 = null;
            GameSession.NewGame();
            _phase = Phase.Story;
            _t = 0f;
            _chapter = 0;
            _chapterT = 0f;
            _bangAge = -1f;
            _spin = 0f;
            _letterbox = 0f;
            _phaseFade = 0f;
            _planetFlash = 0f;
            _parallax = Vector2.zero;
            _mouseTarget = Vector2.zero;
            _star = -1;
            _hover = -1;
            _lastHover = -1;
            _sysPlanet = -1;
            _sysHover = -1;
            _sysLastHover = -1;
            _customOpen = false;
            _customDirty = false;
            _planetName = "";
            _moons = 1;
            for (int i = 0; i < _starSystemSeeds.Length; i++)
                _starSystemSeeds[i] = _rng.Next(10000, int.MaxValue);
            Build();
            BuildCosmicAudio();
            if (_root.Clock != null) _root.Clock.State.SetSpeedIndex(0);
        }

        /// <summary>
        /// Stage 90: Opens the exact same Solar System Planetary Map during gameplay (Space Era)
        /// so the God can inspect every planet in the star system, launch real colonists from a Spaceport,
        /// and travel to any full-scale 3D planet!
        /// </summary>
        bool _pendingOpenInGameMap91;

        public void OpenInGamePlanetaryMap90()
        {
            // Stage 91: NEVER call Build()/Resources.Load() synchronously inside OnGUI() (crashes Unity 6 D3D12!).
            // Defer opening safely to Update() on the main simulation loop!
            _pendingOpenInGameMap91 = true;
        }

        void ExecuteOpenInGamePlanetaryMap91()
        {
            if (_root == null || !GameSession.IsReady) return;
            var mp = VillageLife.Rocketry.MultiPlanetManager90.Instance;
            if (mp != null)
            {
                mp.EnsureSystemInitialized();
                mp.SnapshotCurrentPlanet();
            }
            _inGameMap90 = true;
            _mapStatus90 = null;
            _star = Universe30.Star;
            _sysPlanet = mp != null ? mp.CurrentPlanetIndex : Mathf.Clamp(Universe30.SelectedPlanetIndex, 0, Mathf.Max(0, Universe30.SystemPlanets.Count - 1));
            _sysHover = -1;
            _sysLastHover = -1;
            _phase = Phase.SolarSystem;
            _phaseFade = 0f;
            if (_g == null || _dot == null || _sphereTex == null) Build();
            BuildCosmicAudio();
            PlayCosmic(_clipWhoosh, 0.45f);
            if (_root.Clock != null)
            {
                _savedSpeed90 = _root.Clock.State.IsPaused ? 1 : _root.Clock.State.SpeedIndex;
                _root.Clock.State.SetSpeedIndex(0);
            }
        }

        public void CloseInGamePlanetaryMap90()
        {
            if (!_inGameMap90) return;
            _inGameMap90 = false;
            _mapStatus90 = null;
            _phase = Phase.None;
            if (_root != null && _root.Clock != null)
                _root.Clock.State.SetSpeedIndex(Mathf.Max(1, _savedSpeed90));
        }

        void EnsureAudioSources()
        {
            if (_cueSrc == null)
            {
                _cueSrc = gameObject.AddComponent<AudioSource>();
                _cueSrc.playOnAwake = false;
                _cueSrc.loop = false;
                _cueSrc.spatialBlend = 0f;
            }
        }

        void PlayCosmic(AudioClip clip, float vol)
        {
            if (clip == null) return;
            EnsureAudioSources();
            _cueSrc.PlayOneShot(clip, vol);
        }

        void BuildCosmicAudio()
        {
            const int sr = 22050;
            if (_clipBigBang == null) _clipBigBang = SynthBigBangCinema(sr, 5.4f);
            if (_clipWhoosh == null) _clipWhoosh = SynthCosmicWhoosh(sr, 1.35f);
            if (_clipTick == null) _clipTick = SynthSoftTick(sr, 0.12f);
        }

        static AudioClip MakeClip(string name, float[] data, int sr)
        {
            var clip = AudioClip.Create(name, data.Length, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Pitch-neutral cinema Big Bang: 0..0.46s gravitational suction -> 0.46..0.55s vacuum silence
        /// -> 0.55s deep chest-thumping sub-drop + layered low-pass cosmic shockwave roar + long reverb tail.
        /// Zero musical synth chords so it never clashes with the game's studio BGM.
        /// </summary>
        static AudioClip SynthBigBangCinema(int sr, float secs)
        {
            int n = Mathf.RoundToInt(sr * secs);
            var d = new float[n];
            var rng = new System.Random(8621);
            float subPh = 0f, lp1 = 0f, lp2 = 0f, lp3 = 0f, hp = 0f, prevWn = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float wn = (float)(rng.NextDouble() * 2.0 - 1.0);

                if (t < ImplosionDur)
                {
                    // Reverse-air gravitational suction building tension
                    float u = t / ImplosionDur;
                    float cut = 0.015f + 0.14f * u * u;
                    lp1 += (wn - lp1) * cut;
                    lp2 += (lp1 - lp2) * cut;
                    float subIn = Mathf.Sin(6.28318f * (38f + 55f * u * u) * t) * u * u * 0.28f;
                    float env = u * u * Mathf.Clamp01((ImplosionDur - t) / 0.025f);
                    d[i] = (lp2 * 1.4f + subIn) * env * 0.65f;
                }
                else if (t < DetonateAt)
                {
                    // Pure 90ms vacuum micro-silence right before detonation
                    d[i] = 0f;
                }
                else
                {
                    float bt = t - DetonateAt;
                    // 1. Deep percussive cinema sub-drop (98 Hz -> 26 Hz)
                    float subF = 26f + 72f * Mathf.Exp(-bt * 4.8f);
                    subPh += 6.28318f * subF / sr;
                    float subEnv = Mathf.Clamp01(bt / 0.014f) * Mathf.Exp(-bt * 1.15f);
                    float sub = (float)Math.Tanh(Mathf.Sin(subPh) * 1.85f) * subEnv * 0.72f;

                    // 2. Massive warm cosmic shockwave roar (3-pole cascaded low-pass rumble)
                    float rCut = 0.008f + 0.18f * Mathf.Exp(-bt * 1.45f);
                    lp1 += (wn - lp1) * rCut;
                    lp2 += (lp1 - lp2) * (rCut * 0.75f);
                    lp3 += (lp2 - lp3) * (rCut * 0.6f);
                    float roarEnv = Mathf.Clamp01(bt / 0.03f) * Mathf.Exp(-bt * 0.68f);
                    float roar = lp3 * 3.2f * roarEnv;

                    // 3. Ethereal high-frequency stardust shimmer tail (gentle band-limited air)
                    hp = 0.88f * (hp + wn - prevWn);
                    prevWn = wn;
                    float airEnv = Mathf.SmoothStep(0.02f, 0.25f, bt) * Mathf.Exp(-bt * 1.25f);
                    float air = hp * airEnv * 0.055f;

                    float tail = Mathf.Clamp01((secs - t) / 0.65f);
                    d[i] = Mathf.Clamp((sub + roar + air) * tail, -0.92f, 0.92f);
                }
            }
            return MakeClip("CosmicBigBangCinema", d, sr);
        }

        /// <summary>Silky pitch-neutral cosmic wind/air sweep for transitions.</summary>
        static AudioClip SynthCosmicWhoosh(int sr, float secs)
        {
            int n = Mathf.RoundToInt(sr * secs);
            var d = new float[n];
            var rng = new System.Random(8622);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float u = t / secs;
                float env = Mathf.Sin(u * Mathf.PI);
                env *= env;
                float wn = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cut = 0.02f + 0.11f * Mathf.Sin(u * Mathf.PI);
                lp1 += (wn - lp1) * cut;
                lp2 += (lp1 - lp2) * cut;
                d[i] = lp2 * env * 1.35f;
            }
            return MakeClip("CosmicWhoosh", d, sr);
        }

        /// <summary>Ultra-clean, whisper-soft tactile UI tap (no tonal beep).</summary>
        static AudioClip SynthSoftTick(int sr, float secs)
        {
            int n = Mathf.RoundToInt(sr * secs);
            var d = new float[n];
            var rng = new System.Random(8623);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float wn = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (wn - lp) * 0.18f;
                float env = Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t * 48f);
                float thump = Mathf.Sin(6.28318f * (160f + 90f * Mathf.Exp(-t * 60f)) * t) * Mathf.Exp(-t * 55f);
                d[i] = (lp * 0.35f + thump * 0.45f) * env * 0.55f;
            }
            return MakeClip("CosmicTick", d, sr);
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
                float r = Mathf.Pow((float)_rng.NextDouble(), 0.78f);
                bool bright = _rng.NextDouble() < 0.045;
                _g[i] = new P
                {
                    A = (float)_rng.NextDouble() * Mathf.PI * 2f,
                    R = r,
                    Arm = _rng.Next(4),
                    Size = bright ? (3.4f + (float)_rng.NextDouble() * 3.2f) : (1.1f + (float)_rng.NextDouble() * 2.5f),
                    Phase = (float)_rng.NextDouble() * 6.283f,
                    Drift = 0.7f + (float)_rng.NextDouble() * 0.6f,
                    Col = PickColor(),
                    Bright = bright
                };
            }

            _field = new Vector4[FieldStars];
            for (int i = 0; i < _field.Length; i++)
                _field[i] = new Vector4((float)_rng.NextDouble(), (float)_rng.NextDouble(), 0.85f + (float)Math.Pow(_rng.NextDouble(), 4.2) * 5.2f, PickColor());

            _neb = new Neb[Nebulae];
            for (int i = 0; i < _neb.Length; i++)
            {
                // Concentrate ~half the nebulae gently along the galactic belt for richer composition
                bool belt = i < Nebulae / 2;
                float nx = belt ? (0.22f + (float)_rng.NextDouble() * 0.56f) : (0.06f + (float)_rng.NextDouble() * 0.88f);
                float ny = belt ? (0.28f + (float)_rng.NextDouble() * 0.40f) : (0.08f + (float)_rng.NextDouble() * 0.84f);
                _neb[i] = new Neb
                {
                    X = nx,
                    Y = ny,
                    Size = belt ? (220f + (float)_rng.NextDouble() * 320f) : (260f + (float)_rng.NextDouble() * 440f),
                    Rot = (float)_rng.NextDouble() * Mathf.PI * 2f,
                    Depth = 0.4f + (float)_rng.NextDouble() * 0.8f,
                    Col = _rng.Next(NebulaColors.Length)
                };
            }

            _sparks = new Spark[VortexSparks];
            for (int i = 0; i < _sparks.Length; i++)
            {
                _sparks[i] = new Spark
                {
                    Angle = (float)_rng.NextDouble() * Mathf.PI * 2f,
                    Dist = 0.12f + (float)_rng.NextDouble() * 0.88f,
                    Speed = 0.42f + (float)_rng.NextDouble() * 0.72f,
                    Size = 2.5f + (float)_rng.NextDouble() * 4.8f,
                    Phase = (float)_rng.NextDouble() * 6.283f
                };
            }

            // 3D perspective blast particles (fly outward AND toward the camera in 3D!)
            _burst = new Burst3D[BurstCount];
            for (int i = 0; i < _burst.Length; i++)
            {
                float theta = (float)_rng.NextDouble() * Mathf.PI * 2f;
                float u = (float)_rng.NextDouble() * 2f - 1f;
                float s = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                float spd = 0.25f + Mathf.Pow((float)_rng.NextDouble(), 0.7f) * 1.45f;
                // Bias some particles forward (-Z toward camera) for dramatic 3D fly-past depth
                float vz = u * spd * 1.15f - 0.18f;
                _burst[i] = new Burst3D
                {
                    Vx = Mathf.Cos(theta) * s * spd,
                    Vy = Mathf.Sin(theta) * s * spd,
                    Vz = vz,
                    Size = 3.2f + Mathf.Pow((float)_rng.NextDouble(), 2.2f) * 11f,
                    Heat = 0.55f + (float)_rng.NextDouble() * 0.45f,
                    Drag = 0.32f + (float)_rng.NextDouble() * 0.48f,
                    Phase = (float)_rng.NextDouble() * 6.283f,
                    Col = PickColor()
                };
            }

            // Volumetric radial god-rays for the detonation
            _rays = new Ray[RayCount];
            for (int i = 0; i < _rays.Length; i++)
            {
                _rays[i] = new Ray
                {
                    Angle = (i / (float)RayCount) * Mathf.PI * 2f + ((float)_rng.NextDouble() - 0.5f) * 0.18f,
                    Len = 0.45f + (float)_rng.NextDouble() * 0.95f,
                    Width = 18f + (float)_rng.NextDouble() * 54f,
                    Speed = ((float)_rng.NextDouble() - 0.5f) * 0.12f,
                    Alpha = 0.28f + (float)_rng.NextDouble() * 0.52f,
                    Phase = (float)_rng.NextDouble() * 6.283f
                };
            }

            BuildTextures();
        }

        void BuildTextures()
        {
            if (_dot == null)
            {
                const int N = 128;
                _dot = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "UniverseDot", wrapMode = TextureWrapMode.Clamp };
                float half = N * 0.5f;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                        float a = Mathf.Clamp01(1f - r);
                        float glow = a * a * a * 0.65f + 0.85f * Mathf.Exp(-r * r * 36f);
                        _dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(glow)));
                    }
                _dot.Apply();
            }

            if (_starTex == null)
            {
                const int N = 128;
                _starTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "UniverseStar", wrapMode = TextureWrapMode.Clamp };
                float half = N * 0.5f;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f - half) / half;
                        float dy = (y + 0.5f - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float core = Mathf.Exp(-r * r * 52f);
                        float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 4f) * 0.42f;
                        // 4-point diffraction spikes
                        float sx = Mathf.Exp(-Mathf.Abs(dy) * 34f) * Mathf.Exp(-Mathf.Abs(dx) * 3.4f);
                        float sy = Mathf.Exp(-Mathf.Abs(dx) * 34f) * Mathf.Exp(-Mathf.Abs(dy) * 3.4f);
                        // Subtle diagonal micro-spikes
                        float u = (dx + dy) * 0.7071f, v = (dx - dy) * 0.7071f;
                        float diag = (Mathf.Exp(-Mathf.Abs(v) * 44f) * Mathf.Exp(-Mathf.Abs(u) * 6.5f)
                                    + Mathf.Exp(-Mathf.Abs(u) * 44f) * Mathf.Exp(-Mathf.Abs(v) * 6.5f)) * 0.35f;
                        float edgeFade = Mathf.Clamp01((1f - r) * 4f);
                        float a = Mathf.Clamp01((core + halo + (sx + sy) * 0.78f + diag) * edgeFade);
                        _starTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                _starTex.Apply();
            }

            if (_ringTex == null)
            {
                const int N = 256;
                _ringTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "UniverseRing", wrapMode = TextureWrapMode.Clamp };
                float half = N * 0.5f;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f - half) / half;
                        float dy = (y + 0.5f - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float d = r - 0.84f;
                        float sharp = Mathf.Exp(-(d * d) * 680f);
                        float soft = Mathf.Exp(-(d * d) * 48f) * 0.35f;
                        float innerTrail = r < 0.84f ? Mathf.Exp(-Mathf.Pow((0.84f - r) * 6f, 2f)) * 0.16f : 0f;
                        float a = Mathf.Clamp01((sharp + soft + innerTrail) * Mathf.Clamp01((1f - r) * 10f));
                        _ringTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                _ringTex.Apply();
            }

            if (_nebTex == null)
            {
                const int N = 192;
                _nebTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "UniverseNebula", wrapMode = TextureWrapMode.Clamp };
                float half = N * 0.5f;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f - half) / half;
                        float dy = (y + 0.5f - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        if (r >= 1f) { _nebTex.SetPixel(x, y, Color.clear); continue; }
                        // 3-octave organic wispy turbulence
                        float n1 = Mathf.PerlinNoise(dx * 2.1f + 3.7f, dy * 2.1f + 1.9f);
                        float n2 = Mathf.PerlinNoise(dx * 4.6f + 11.3f, dy * 4.6f + 7.1f);
                        float n3 = Mathf.PerlinNoise(dx * 9.2f + 23.1f, dy * 9.2f + 17.5f);
                        float wisps = n1 * 0.55f + n2 * 0.30f + n3 * 0.15f;
                        float falloff = Mathf.Pow(1f - r, 2.1f);
                        float a = Mathf.Clamp01(falloff * Mathf.SmoothStep(0.22f, 0.85f, wisps));
                        _nebTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                _nebTex.Apply();
            }

            if (_bgGrad == null)
            {
                const int N = 64;
                _bgGrad = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "UniverseBg", wrapMode = TextureWrapMode.Clamp };
                Color inner = new Color(0.032f, 0.048f, 0.115f, 1f);
                Color mid = new Color(0.014f, 0.022f, 0.058f, 1f);
                Color outer = new Color(0.004f, 0.006f, 0.016f, 1f);
                float half = N * 0.5f;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f - half) / half;
                        float dy = (y + 0.5f - half) / half;
                        float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) * 0.82f);
                        Color c = r < 0.5f ? Color.Lerp(inner, mid, r * 2f) : Color.Lerp(mid, outer, (r - 0.5f) * 2f);
                        _bgGrad.SetPixel(x, y, c);
                    }
                _bgGrad.Apply();
            }

            if (_vignette == null)
            {
                const int N = 128;
                _vignette = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "UniverseVignette", wrapMode = TextureWrapMode.Clamp };
                float half = N * 0.5f;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f - half) / half;
                        float dy = (y + 0.5f - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(Mathf.SmoothStep(0.55f, 1.25f, r)) * 0.72f;
                        _vignette.SetPixel(x, y, new Color(0f, 0f, 0f, a));
                    }
                _vignette.Apply();
            }

            if (_rayTex == null)
            {
                // Tapered volumetric light beam (bright near center, silky feathered edges along X & Y)
                const int W = 128, H = 32;
                _rayTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "UniverseRay", wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < H; y++)
                {
                    float vy = ((y + 0.5f) / H - 0.5f) * 2f;
                    float yProfile = Mathf.Exp(-vy * vy * 6.5f) * Mathf.Clamp01((1f - Mathf.Abs(vy)) * 3f);
                    for (int x = 0; x < W; x++)
                    {
                        float ux = (x + 0.5f) / W;
                        float xProfile = Mathf.Sin(Mathf.Clamp01(ux * 3.5f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - ux, 1.85f);
                        _rayTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(xProfile * yProfile)));
                    }
                }
                _rayTex.Apply();
            }

            if (_sphereTex == null)
            {
                // Crisp 3D-lit planet globe: +X faces the star (lit side), -X is night side, smooth atmospheric rim
                const int N = 128;
                _sphereTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "UniverseSphere", wrapMode = TextureWrapMode.Clamp };
                float half = N * 0.5f;
                Vector3 lightDir = new Vector3(0.84f, -0.22f, 0.49f).normalized;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f - half) / (half - 1.5f);
                        float dy = (y + 0.5f - half) / (half - 1.5f);
                        float r2 = dx * dx + dy * dy;
                        if (r2 >= 1f) { _sphereTex.SetPixel(x, y, Color.clear); continue; }
                        float r = Mathf.Sqrt(r2);
                        float z = Mathf.Sqrt(Mathf.Max(0f, 1f - r2));
                        Vector3 nrm = new Vector3(dx, dy, z);
                        float ndl = Mathf.Clamp01(Vector3.Dot(nrm, lightDir));
                        // Subtle organic cloud/surface marbling
                        float tex = 0.88f + 0.22f * Mathf.PerlinNoise(dx * 2.4f + 4.1f, dy * 3.8f + 2.3f);
                        // Crisp day/night terminator + subtle atmospheric rim on sunlit limb
                        float shade = (0.14f + 0.86f * Mathf.Pow(ndl, 0.72f)) * tex;
                        float rim = Mathf.Pow(1f - z, 3.2f) * (0.20f + 0.65f * ndl);
                        float lum = Mathf.Clamp01(shade + rim * 0.42f);
                        float aa = Mathf.Clamp01((1f - r) * 28f);
                        _sphereTex.SetPixel(x, y, new Color(lum, lum, lum, aa));
                    }
                _sphereTex.Apply();
            }

            if (_saturnRingTex == null)
            {
                // Crisp multi-band planetary ring system with Cassini division gap
                const int N = 256;
                _saturnRingTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "UniverseSaturnRing", wrapMode = TextureWrapMode.Clamp };
                float half = N * 0.5f;
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f - half) / half;
                        float dy = (y + 0.5f - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        if (r < 0.52f || r > 0.98f) { _saturnRingTex.SetPixel(x, y, Color.clear); continue; }
                        float a = 0f;
                        // Inner faint C-ring (0.54..0.64)
                        if (r >= 0.54f && r < 0.64f) a = 0.28f * Mathf.Sin((r - 0.54f) / 0.10f * Mathf.PI);
                        // Bright dense B-ring (0.64..0.80)
                        else if (r >= 0.64f && r < 0.80f) a = (0.72f + 0.18f * Mathf.Sin(r * 95f)) * Mathf.SmoothStep(0.64f, 0.66f, r) * Mathf.SmoothStep(0.80f, 0.78f, r);
                        // Cassini division dark gap (0.80..0.84)
                        // Outer A-ring (0.84..0.96)
                        else if (r >= 0.84f && r <= 0.96f) a = (0.52f + 0.14f * Mathf.Sin(r * 110f)) * Mathf.SmoothStep(0.84f, 0.86f, r) * Mathf.SmoothStep(0.96f, 0.93f, r);
                        _saturnRingTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
                    }
                _saturnRingTex.Apply();
            }

            if (_glMat == null)
            {
                var sh = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default");
                if (sh != null) _glMat = new Material(sh) { mainTexture = _dot, hideFlags = HideFlags.HideAndDontSave };
            }
            if (_glAddMat == null)
            {
                var shAdd = Resources.Load<Shader>("VL_CosmicAdditive") ?? Shader.Find("VillageLife/CosmicAdditive") ?? Shader.Find("UI/Default");
                if (shAdd != null) _glAddMat = new Material(shAdd) { mainTexture = _dot, hideFlags = HideFlags.HideAndDontSave };
            }
        }

        void Update()
        {
            if (_pendingOpenInGameMap91)
            {
                _pendingOpenInGameMap91 = false;
                ExecuteOpenInGamePlanetaryMap91();
            }
            HideOtherUi(_phase != Phase.None);
            if (_phase == Phase.None) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _t += dt;
            if (_bangAge >= 0f) _bangAge += dt;

            // Smooth mouse parallax (fed from Event.current.mousePosition in OnGUI — safe under New Input System)
            _parallax = Vector2.Lerp(_parallax, _mouseTarget, dt * 3.5f);

            // Smooth letterbox & reveal transitions
            float targetLetterbox = _phase == Phase.Story ? 1f : 0f;
            _letterbox = Mathf.MoveTowards(_letterbox, targetLetterbox, dt * 1.45f);
            _phaseFade = Mathf.Clamp01(_phaseFade + dt * 1.6f);
            if (_planetFlash > 0f) _planetFlash = Mathf.Max(0f, _planetFlash - dt * 1.25f);

            if (_phase != Phase.Planet)
                _spin += dt * (_phase == Phase.Galaxy ? 0.016f : 0.042f);

            if (_root != null && _root.Clock != null && !_root.Clock.State.IsPaused)
                _root.Clock.State.SetSpeedIndex(0);   // the world waits

            if (_phase == Phase.Story)
            {
                _chapterT += dt;
                float limit = _chapter == 1 ? (ClimaxPromptDelay + ClimaxAutoWait)
                            : _chapter == 2 ? (StorySceneDuration + DetonateAt)
                            : StorySceneDuration;
                if (_chapterT >= limit)
                    AdvanceChapter();
            }
        }

        void AdvanceChapter()
        {
            if (_chapter == 1)
            {
                IgniteBigBang();
                return;
            }
            _chapter++;
            _chapterT = 0f;
            if (_chapter == 5) PlayCosmic(_clipWhoosh, 0.35f);
            if (_chapter >= StoryUa.Length) GoGalaxy();
        }

        void IgniteBigBang()
        {
            _chapter = 2;
            _chapterT = 0f;
            _bangAge = 0f;
            PlayCosmic(_clipBigBang, 0.92f);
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

        void GoGalaxy()
        {
            _phase = Phase.Galaxy;
            _phaseFade = 0f;
            if (_bangAge < 0f) _bangAge = 20f;
            PlayCosmic(_clipWhoosh, 0.42f);
        }

        void GoSolarSystem(bool reroll = false)
        {
            if (_star < 0) _star = 0;
            if (reroll || _starSystemSeeds[_star] == 0)
                _starSystemSeeds[_star] = _rng.Next(10000, int.MaxValue);
            Universe30.GenerateSystem(_star, _starSystemSeeds[_star]);
            _sysPlanet = Universe30.SelectedPlanetIndex;
            _sysHover = -1;
            _sysLastHover = -1;
            _phase = Phase.SolarSystem;
            _phaseFade = 0f;
            PlayCosmic(_clipWhoosh, 0.48f);
        }

        void GoPlanetFromSystem()
        {
            if (_star < 0) _star = 0;
            if (_sysPlanet < 0 || _sysPlanet >= Universe30.SystemPlanets.Count)
                _sysPlanet = Mathf.Clamp(Universe30.SelectedPlanetIndex, 0, Mathf.Max(0, Universe30.SystemPlanets.Count - 1));

            Universe30.SelectedPlanetIndex = _sysPlanet;
            var sp = Universe30.SystemPlanets[_sysPlanet];
            _moons = Mathf.Clamp(sp.Moons, 1, 3);
            _planetName = sp.Name;
            _editProfile = sp.Profile;
            _customOpen = false;
            _customDirty = false;

            var settings = _root.World != null ? _root.World.Settings : null;
            Universe30.Set(settings, _star, _moons);
            Universe30.ApplyCustomProfile(settings, _editProfile, true);
            _phase = Phase.Planet;
            _phaseFade = 0f;
            _planetFlash = 0.72f;
            PlayCosmic(_clipWhoosh, 0.58f);
            NewPlanetWithSeed(sp.Seed);
        }

        void NewPlanet(bool unusedClimate = false)
        {
            NewPlanetWithSeed(_rng.Next(1, int.MaxValue));
        }

        void NewPlanetWithSeed(int seed)
        {
            _seed = seed;
            var settings = _root.World != null ? _root.World.Settings : null;
            Universe30.Set(settings, _star, _moons);
            Universe30.ApplyCustomProfile(settings, _editProfile, true);
            float t0 = Time.realtimeSinceStartup;
            _root.World.Reseed30(_seed);
            Debug.Log("[VillageLife] Universe: planet " + _seed + " generated in " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0") + " ms");
            _summary = Summary(_root.World.Data);
            if (_root.CameraRig != null) _root.CameraRig.SetLevel(ZoomLevel.Planet);
            _customDirty = false;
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
            Shares31.Clear();
            for (int i = 0; i < parts.Count; i++) Shares31.Add(new KeyValuePair<Biome, float>(parts[i].Key, parts[i].Value / (float)n));
            Water31 = water / (float)n;
            Land31 = 1f - Water31;
            string s = "\u0421\u0443\u0445\u043e\u0434\u0456\u043b " + Mathf.RoundToInt(100f * (n - water) / n) + "% \u00b7 \u0432\u043e\u0434\u0430 " + Mathf.RoundToInt(100f * water / n) + "%\n";
            for (int i = 0; i < parts.Count; i++) s += (i > 0 ? " \u00b7 " : "") + BiomeInfo.GetName(parts[i].Key) + " " + Mathf.Max(1, Mathf.RoundToInt(100f * parts[i].Value / n)) + "%";
            return s;
        }

        void Finish()
        {
            var settings = _root.World != null ? _root.World.Settings : null;
            Universe30.Set(settings, _star, _moons);
            _phase = Phase.None;
            PlayCosmic(_clipWhoosh, 0.62f);
            var human = SpeciesRegistry.Get("human");
            var site = SiteEvaluator.FindGoodSite(_root.World.Data, human, new System.Random(_seed), 300, out _);
            if (_root.CameraRig != null)
            {
                _root.CameraRig.Teleport(site, _root.CameraRig.PlanetAltitude);
                _root.CameraRig.FocusOn(site, _root.CameraRig.RegionAltitude * 0.45f);
            }
            if (_root.Clock != null) _root.Clock.State.SetSpeedIndex(new SimulationTime().SpeedIndex);
            Notifications.Post(Loc.T(
                "Світ створено: " + Universe30.Current.Name + ", супутників " + _moons + ". Створіть чоловіка й жінку (панель внизу, клавіші M і N).",
                "World created: " + Loc.Tr(Universe30.Current.Name) + ", moons: " + _moons + ". Create a man and a woman (bottom bar, keys M and N)."));
            DiagnosticsRecorder.Event("СВІТ", "новий світ: seed " + _seed + ", зоря " + Universe30.Current.Name + ", супутників " + _moons + "; " + _summary.Replace("\n", " "));
            try { GameSession.SaveTo(SaveSystem.AutoSaveSlot); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ------------------------------------------------------------------ styles & helpers

        Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            _ownedTex.Add(t);
            return t;
        }

        GUIStyle MakeButton(Color bg, Color hover, Color text, int size, Font font = null, bool bold = false)
        {
            var s = new GUIStyle(GUI.skin.button)
            {
                fontSize = size,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(14, 14, 6, 6),
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal
            };
            if (font != null) s.font = font;
            s.normal.background = MakeTex(bg);
            s.hover.background = MakeTex(hover);
            s.active.background = MakeTex(Color.Lerp(bg, Color.black, 0.25f));
            s.focused.background = s.normal.background;
            s.onNormal.background = s.normal.background;
            s.onHover.background = s.hover.background;
            s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = s.onNormal.textColor = s.onHover.textColor = text;
            return s;
        }

        void EnsureStyles()
        {
            UiStyles.ApplyWebFontToSkin();
            if (!_fontsLoaded)
            {
                _fontsLoaded = true;
                _cineFont = Resources.Load<Font>("CinematicFont");
                _cineItalic = Resources.Load<Font>("CinematicFontItalic") ?? _cineFont;
            }
            if (_stylesReady) return;
            _stylesReady = true;

            var serif = _cineFont != null ? _cineFont : GUI.skin.font;
            var serifIt = _cineItalic != null ? _cineItalic : serif;

            _eyebrow = new GUIStyle(GUI.skin.label)
            {
                font = serif,
                fontSize = 15,
                alignment = TextAnchor.MiddleCenter,
                richText = false
            };
            _eyebrow.normal.textColor = new Color(0.88f, 0.74f, 0.45f, 0.92f);

            _caption = new GUIStyle(GUI.skin.label)
            {
                font = serifIt,
                fontSize = 34,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                fontStyle = _cineItalic == null ? FontStyle.Italic : FontStyle.Normal
            };
            _caption.normal.textColor = new Color(0.99f, 0.96f, 0.89f, 1f);

            _captionShadow = new GUIStyle(_caption);
            _captionShadow.normal.textColor = new Color(0f, 0f, 0f, 0.85f);

            _promptStyle = new GUIStyle(GUI.skin.label)
            {
                font = serif,
                fontSize = 20,
                alignment = TextAnchor.MiddleCenter
            };
            _promptStyle.normal.textColor = new Color(1f, 0.88f, 0.56f, 1f);

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleLeft
            };
            _hintStyle.normal.textColor = new Color(0.90f, 0.93f, 0.99f, 0.90f);

            _galTitle = new GUIStyle(GUI.skin.label)
            {
                font = serif,
                fontSize = 38,
                alignment = TextAnchor.MiddleCenter
            };
            _galTitle.normal.textColor = new Color(0.98f, 0.90f, 0.72f, 1f);

            _galSub = new GUIStyle(GUI.skin.label)
            {
                font = serif,
                fontSize = 20,
                alignment = TextAnchor.MiddleCenter
            };
            _galSub.normal.textColor = new Color(0.92f, 0.95f, 1f, 0.96f);

            _starTag = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _starTag.normal.textColor = new Color(0.92f, 0.95f, 1f, 0.92f);

            _starTagHot = new GUIStyle(GUI.skin.label)
            {
                font = serif,
                fontSize = 19,
                alignment = TextAnchor.MiddleCenter
            };
            _starTagHot.normal.textColor = new Color(1f, 0.94f, 0.78f, 1f);

            _cardTitle = new GUIStyle(GUI.skin.label)
            {
                font = serif,
                fontSize = 28,
                alignment = TextAnchor.MiddleLeft
            };
            _cardTitle.normal.textColor = new Color(0.99f, 0.90f, 0.68f, 1f);

            _cardBody = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            _cardBody.normal.textColor = new Color(0.95f, 0.97f, 1f, 1f);

            _badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _badgeStyle.normal.textColor = new Color(0.98f, 0.90f, 0.70f, 1f);

            _btnGhost = MakeButton(
                new Color(0.08f, 0.10f, 0.16f, 0.55f),
                new Color(0.18f, 0.21f, 0.30f, 0.85f),
                new Color(0.92f, 0.86f, 0.72f, 0.95f), 14, null, false);

            _btnPrimary = MakeButton(
                new Color(0.84f, 0.60f, 0.22f, 0.98f),
                new Color(0.95f, 0.72f, 0.32f, 1.00f),
                new Color(0.09f, 0.06f, 0.02f, 1.00f), 17, null, true);

            _btnSecondary = MakeButton(
                new Color(0.10f, 0.13f, 0.20f, 0.92f),
                new Color(0.18f, 0.22f, 0.32f, 0.98f),
                new Color(0.92f, 0.94f, 0.99f, 0.96f), 15, null, false);

            _btnSeg = MakeButton(
                new Color(0.08f, 0.10f, 0.16f, 0.92f),
                new Color(0.16f, 0.20f, 0.29f, 0.96f),
                new Color(0.80f, 0.84f, 0.94f, 0.92f), 14, null, false);

            _btnSegOn = MakeButton(
                new Color(0.70f, 0.48f, 0.17f, 0.98f),
                new Color(0.80f, 0.56f, 0.22f, 1.00f),
                Color.white, 14, null, true);

            _pTitle31 = new GUIStyle(GUI.skin.label)
            {
                font = serif,
                fontSize = 28,
                alignment = TextAnchor.MiddleLeft
            };
            _pTitle31.normal.textColor = new Color(0.99f, 0.90f, 0.68f, 1f);

            _pStar31 = new GUIStyle(GUI.skin.label)
            {
                font = serifIt,
                fontSize = 20,
                alignment = TextAnchor.MiddleRight
            };
            _pStar31.normal.textColor = new Color(1f, 0.94f, 0.80f, 0.96f);

            _pText31 = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            _pText31.normal.textColor = new Color(0.90f, 0.93f, 1f, 0.94f);

            _pSmall31 = new GUIStyle(_pText31) { fontSize = 13 };
            _pSmall31.normal.textColor = new Color(0.76f, 0.80f, 0.90f, 0.92f);
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void DrawGlassCard(Rect r, float alpha = 1f)
        {
            Fill(r, new Color(0.035f, 0.048f, 0.090f, 0.90f * alpha));
            // Subtle top inner sheen
            Fill(new Rect(r.x + 1, r.y + 2, r.width - 2, 26f), new Color(0.85f, 0.72f, 0.45f, 0.045f * alpha));
            // Gold top hairline & crisp muted frame
            Fill(new Rect(r.x, r.y, r.width, 2f), new Color(0.92f, 0.74f, 0.40f, 0.88f * alpha));
            var rim = new Color(0.86f, 0.70f, 0.38f, 0.34f * alpha);
            Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), rim);
            Fill(new Rect(r.x, r.y, 1f, r.height), rim);
            Fill(new Rect(r.xMax - 1f, r.y, 1f, r.height), rim);
        }

        // ------------------------------------------------------------------ GL batching

        bool _gl;
        Texture2D _batchTex;

        void BeginBatch(Texture2D tex, bool additive = true)
        {
            _batchTex = tex;
            var mat = additive && _glAddMat != null ? _glAddMat : _glMat;
            _gl = mat != null && tex != null && Event.current.type == EventType.Repaint;
            if (!_gl) return;
            mat.mainTexture = tex;
            GL.PushMatrix();
            mat.SetPass(0);
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            GL.Begin(GL.QUADS);
        }

        void Quad(float x, float y, float w, float h, Color c)
        {
            float hw = w * 0.5f, hh = h * 0.5f;
            if (_gl)
            {
                GL.Color(c);
                GL.TexCoord2(0f, 0f); GL.Vertex3(x - hw, y - hh, 0f);
                GL.TexCoord2(1f, 0f); GL.Vertex3(x + hw, y - hh, 0f);
                GL.TexCoord2(1f, 1f); GL.Vertex3(x + hw, y + hh, 0f);
                GL.TexCoord2(0f, 1f); GL.Vertex3(x - hw, y + hh, 0f);
                return;
            }
            if (Event.current.type != EventType.Repaint || _batchTex == null) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x - hw, y - hh, w, h), _batchTex);
            GUI.color = old;
        }

        void QuadRot(float x, float y, float w, float h, float rad, Color c)
        {
            if (!_gl) { Quad(x, y, w, h, c); return; }
            float hw = w * 0.5f, hh = h * 0.5f;
            float cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            float rx0 = -hw * cs - -hh * sn, ry0 = -hw * sn + -hh * cs;
            float rx1 =  hw * cs - -hh * sn, ry1 =  hw * sn + -hh * cs;
            float rx2 =  hw * cs -  hh * sn, ry2 =  hw * sn +  hh * cs;
            float rx3 = -hw * cs -  hh * sn, ry3 = -hw * sn +  hh * cs;
            GL.Color(c);
            GL.TexCoord2(0f, 0f); GL.Vertex3(x + rx0, y + ry0, 0f);
            GL.TexCoord2(1f, 0f); GL.Vertex3(x + rx1, y + ry1, 0f);
            GL.TexCoord2(1f, 1f); GL.Vertex3(x + rx2, y + ry2, 0f);
            GL.TexCoord2(0f, 1f); GL.Vertex3(x + rx3, y + ry3, 0f);
        }

        void QuadRotHalf(float x, float y, float w, float h, float rad, Color c, bool frontHalf)
        {
            if (!_gl) { Quad(x, y, w, h, c); return; }
            float hw = w * 0.5f, hh = h * 0.5f;
            float y0 = frontHalf ? 0f : -hh;
            float y1 = frontHalf ? hh : 0f;
            float v0 = frontHalf ? 0.5f : 0f;
            float v1 = frontHalf ? 1f : 0.5f;
            float cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            float rx0 = -hw * cs - y0 * sn, ry0 = -hw * sn + y0 * cs;
            float rx1 =  hw * cs - y0 * sn, ry1 =  hw * sn + y0 * cs;
            float rx2 =  hw * cs - y1 * sn, ry2 =  hw * sn + y1 * cs;
            float rx3 = -hw * cs - y1 * sn, ry3 = -hw * sn + y1 * cs;
            GL.Color(c);
            GL.TexCoord2(0f, v0); GL.Vertex3(x + rx0, y + ry0, 0f);
            GL.TexCoord2(1f, v0); GL.Vertex3(x + rx1, y + ry1, 0f);
            GL.TexCoord2(1f, v1); GL.Vertex3(x + rx2, y + ry2, 0f);
            GL.TexCoord2(0f, v1); GL.Vertex3(x + rx3, y + ry3, 0f);
        }

        void EndBatch()
        {
            if (!_gl) return;
            GL.End();
            GL.PopMatrix();
            _gl = false;
        }

        /// <summary>Draws a smooth, anti-aliased feathered ellipse in screen space (no jagged 1px GL.LINES aliasing).</summary>
        void DrawOrbitEllipse(float cx, float cy, float rx, float ry, Color c, int segments = 128)
        {
            if (_glMat == null || Event.current.type != EventType.Repaint) return;
            _glMat.mainTexture = _dot != null ? _dot : Texture2D.whiteTexture;
            GL.PushMatrix();
            _glMat.SetPass(0);
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            GL.Begin(GL.QUADS);
            Color sc = new Color(c.r, c.g, c.b, Mathf.Clamp01(c.a * 1.15f));
            GL.Color(sc);
            float halfW = 1.65f;
            float step = Mathf.PI * 2f / segments;
            float px = cx + rx, py = cy;
            for (int i = 1; i <= segments; i++)
            {
                float a = i * step;
                float nx = cx + Mathf.Cos(a) * rx;
                float ny = cy + Mathf.Sin(a) * ry;
                float dx = nx - px, dy = ny - py;
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                if (len > 0.001f)
                {
                    float ox = -dy / len * halfW;
                    float oy = dx / len * halfW;
                    // Use the middle horizontal band of _dot (u=0.5, v=0..1) for silky vertical AA feathering!
                    GL.TexCoord2(0.5f, 0f); GL.Vertex3(px - ox, py - oy, 0f);
                    GL.TexCoord2(0.5f, 1f); GL.Vertex3(px + ox, py + oy, 0f);
                    GL.TexCoord2(0.5f, 1f); GL.Vertex3(nx + ox, ny + oy, 0f);
                    GL.TexCoord2(0.5f, 0f); GL.Vertex3(nx - ox, ny - oy, 0f);
                }
                px = nx; py = ny;
            }
            GL.End();
            GL.PopMatrix();
        }

        // ------------------------------------------------------------------ main OnGUI

        void OnGUI()
        {
            if (_phase == Phase.None) return;
            EnsureStyles();
            GUI.depth = -1000;
            float w = Screen.width, h = Screen.height;
            if (w > 0f && h > 0f && Event.current != null)
            {
                var mp = Event.current.mousePosition;
                _mouseTarget = new Vector2(Mathf.Clamp((mp.x / w - 0.5f) * 2f, -1f, 1f),
                                           Mathf.Clamp((mp.y / h - 0.5f) * 2f, -1f, 1f));
            }
            if (_phase == Phase.Story) DrawStory(w, h);
            else if (_phase == Phase.Galaxy) DrawGalaxyPick(w, h);
            else if (_phase == Phase.SolarSystem) DrawSolarSystem(w, h);
            else DrawPlanet(w, h);
        }

        void DrawBackdrop(float w, float h, float brightness)
        {
            if (_bgGrad != null && brightness > 0.01f)
            {
                Fill(new Rect(0, 0, w, h), new Color(0.004f, 0.006f, 0.014f, 1f));
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(brightness));
                GUI.DrawTexture(new Rect(0, 0, w, h), _bgGrad);
                GUI.color = old;
            }
            else
            {
                Fill(new Rect(0, 0, w, h), new Color(0.004f, 0.006f, 0.014f, 1f));
            }
        }

        void DrawVignette(float w, float h, float alpha = 1f)
        {
            if (_vignette == null || alpha <= 0.01f) return;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(0, 0, w, h), _vignette);
            GUI.color = old;
        }

        void DrawLetterbox(float w, float h)
        {
            if (_letterbox <= 0.005f) return;
            float barH = Mathf.Round(h * 0.095f * _letterbox);
            Fill(new Rect(0, 0, w, barH), new Color(0.01f, 0.012f, 0.02f, 0.98f));
            Fill(new Rect(0, h - barH, w, barH), new Color(0.01f, 0.012f, 0.02f, 0.98f));
            var goldLine = new Color(0.86f, 0.70f, 0.38f, 0.24f * _letterbox);
            Fill(new Rect(0, barH - 1f, w, 1f), goldLine);
            Fill(new Rect(0, h - barH, w, 1f), goldLine);
        }

        // ------------------------------------------------------------------ cosmic sky & galaxy

        Vector2 GalaxyPos(in P p, float e, float s, float cx, float cy, float maxR)
        {
            float r1 = p.R * e * maxR;
            float arm = p.Arm * Mathf.PI * 0.5f + (p.A % 0.65f - 0.325f) * (p.R < 0.16f ? 5.8f : 0.88f);
            float a2 = arm + p.R * 5.4f + _spin;
            float rr = Mathf.Lerp(r1, p.R * maxR, s);
            float a = Mathf.LerpAngle(p.A * Mathf.Rad2Deg, a2 * Mathf.Rad2Deg, s) * Mathf.Deg2Rad;
            return new Vector2(cx + Mathf.Cos(a) * rr, cy + Mathf.Sin(a) * rr * Mathf.Lerp(1f, 0.50f, s));
        }

        void DrawNebulae(float w, float h, float alpha)
        {
            if (alpha <= 0.005f || _neb == null) return;
            BeginBatch(_nebTex);
            for (int i = 0; i < _neb.Length; i++)
            {
                var n = _neb[i];
                var c = NebulaColors[n.Col];
                float px = n.X * w + _parallax.x * 16f * n.Depth;
                float py = n.Y * h + _parallax.y * 10f * n.Depth;
                float breathe = 1f + 0.04f * Mathf.Sin(_t * 0.35f + i);
                QuadRot(px, py, n.Size * breathe, n.Size * breathe * 0.78f, n.Rot + _t * 0.01f * (i % 2 == 0 ? 1f : -1f),
                    new Color(c.r, c.g, c.b, 0.135f * alpha));
            }
            EndBatch();
        }

        void DrawStarfield(float w, float h, float alpha)
        {
            if (alpha <= 0.005f || _field == null) return;
            // Soft dots for all field stars
            BeginBatch(_dot);
            for (int i = 0; i < _field.Length; i++)
            {
                var f = _field[i];
                var c = StarColors[(int)f.w];
                float tw = 0.50f + 0.50f * Mathf.Sin(_t * (0.9f + (i % 7) * 0.32f) + i * 1.7f);
                float px = f.x * w + _parallax.x * (4f + f.z * 2.2f);
                float py = f.y * h + _parallax.y * (3f + f.z * 1.6f);
                Quad(px, py, f.z * 2.3f, f.z * 2.3f, new Color(c.r, c.g, c.b, alpha * tw * 0.92f));
            }
            EndBatch();

            // 4-point diffraction spikes for the brightest background stars
            BeginBatch(_starTex);
            for (int i = 0; i < _field.Length; i += 23)
            {
                var f = _field[i];
                if (f.z < 2.2f) continue;
                var c = StarColors[(int)f.w];
                float tw = 0.65f + 0.35f * Mathf.Sin(_t * 1.6f + i);
                float px = f.x * w + _parallax.x * (4f + f.z * 2.2f);
                float py = f.y * h + _parallax.y * (3f + f.z * 1.6f);
                float sz = f.z * 7.5f * tw;
                Quad(px, py, sz, sz, new Color(c.r, c.g, c.b, alpha * 0.75f * tw));
            }
            EndBatch();
        }

        void DrawGalaxy(float w, float h, float e, float s, float heat, float alpha)
        {
            float cx = w * 0.5f + _parallax.x * 12f;
            float cy = h * 0.45f + _parallax.y * 8f;
            float maxR = Mathf.Min(w, h) * 0.46f;

            // Warm galactic dust halo behind the spiral arms
            if (s > 0.05f)
            {
                BeginBatch(_nebTex);
                QuadRot(cx, cy, maxR * 1.65f * s, maxR * 0.95f * s, _spin * 0.6f, new Color(0.42f, 0.30f, 0.82f, 0.16f * s * alpha));
                QuadRot(cx, cy, maxR * 1.10f * s, maxR * 0.64f * s, -_spin * 0.4f, new Color(0.95f, 0.68f, 0.35f, 0.14f * s * alpha));
                EndBatch();
            }

            // Main star cloud
            BeginBatch(_dot);
            for (int i = 0; i < _g.Length; i++)
            {
                var p = _g[i];
                var pos = GalaxyPos(p, e, s, cx, cy, maxR);
                var c = Color.Lerp(StarColors[p.Col], new Color(1f, 0.95f, 0.80f), heat);
                float tw = 0.68f + 0.32f * Mathf.Sin(_t * 1.5f + p.Phase);
                c.a = alpha * tw * (p.Bright ? 1f : 0.88f);
                float sz = p.Size * (1.55f + heat * 2.1f);
                Quad(pos.x, pos.y, sz, sz, c);
            }
            if (s > 0f)
            {
                Quad(cx, cy, 290f * s, 180f * s, new Color(1f, 0.82f, 0.52f, 0.24f * s * alpha));
                Quad(cx, cy, 125f * s, 95f * s, new Color(1f, 0.93f, 0.76f, 0.52f * s * alpha));
                Quad(cx, cy, 46f * s, 46f * s, new Color(1f, 0.98f, 0.92f, 0.85f * s * alpha));
            }
            EndBatch();

            // Diffraction flares on the brightest stars & galactic core
            BeginBatch(_starTex);
            for (int i = 0; i < _g.Length; i++)
            {
                var p = _g[i];
                if (!p.Bright) continue;
                var pos = GalaxyPos(p, e, s, cx, cy, maxR);
                var c = Color.Lerp(StarColors[p.Col], new Color(1f, 0.96f, 0.84f), heat);
                float tw = 0.65f + 0.35f * Mathf.Sin(_t * 2.1f + p.Phase);
                float sz = p.Size * (4.6f + heat * 2.5f) * tw;
                Quad(pos.x, pos.y, sz, sz, new Color(c.r, c.g, c.b, alpha * 0.62f * tw));
            }
            if (s > 0.1f)
                Quad(cx, cy, 170f * s, 110f * s, new Color(1f, 0.94f, 0.78f, 0.48f * s * alpha));
            EndBatch();
        }

        // ------------------------------------------------------------------ Phase 1: Cinematic Story

        void DrawStory(float w, float h)
        {
            float cx = w * 0.5f, cy = h * 0.45f;
            float bgGlow = _chapter == 0 ? 0.18f : _chapter == 1 ? 0.35f : 1f;
            DrawBackdrop(w, h, bgGlow);

            if (_chapter == 0)
            {
                // I: Boundless void — faint drifting quantum motes slowly drawn toward center
                BeginBatch(_dot);
                for (int i = 0; i < 48; i++)
                {
                    float a = i * 2.3999f + _t * 0.08f;
                    float dist = (0.08f + ((i * 0.037f) % 0.42f)) * Mathf.Min(w, h);
                    float px = cx + Mathf.Cos(a) * dist * 1.45f;
                    float py = cy + Mathf.Sin(a) * dist * 0.85f;
                    float pulse = Mathf.Abs(Mathf.Sin(_t * 0.65f + i * 0.9f));
                    Quad(px, py, 3.5f + pulse * 3f, 3.5f + pulse * 3f, new Color(0.75f, 0.84f, 1f, 0.12f * pulse));
                }
                // Subtle distant embryo pulse at center
                float cPulse = 0.5f + 0.5f * Mathf.Sin(_t * 1.4f);
                Quad(cx, cy, 44f + cPulse * 26f, 44f + cPulse * 26f, new Color(0.65f, 0.75f, 1f, 0.05f * Mathf.Clamp01(_chapterT * 0.4f)));
                EndBatch();
            }
            else if (_chapter == 1)
            {
                // II: The First Thought — Luminous swirling cosmic accretion vortex (NO flat geometric ring!)
                float g = Mathf.Clamp01(_chapterT / (ClimaxPromptDelay + ClimaxAutoWait));
                float easeG = g * g * (3f - 2f * g);
                float pulse = 1f + 0.10f * Mathf.Sin(_t * (3.2f + g * 4.5f));
                float baseR = Mathf.Min(w, h);

                // Deep indigo & molten-gold rotating volumetric nebula embryo
                BeginBatch(_nebTex, true);
                QuadRot(cx, cy, baseR * (0.48f + easeG * 0.24f) * pulse, baseR * (0.34f + easeG * 0.18f) * pulse,
                    _t * 0.22f, new Color(0.20f, 0.42f, 0.92f, 0.22f + easeG * 0.22f));
                QuadRot(cx, cy, baseR * (0.32f + easeG * 0.18f) * pulse, baseR * (0.28f + easeG * 0.14f) * pulse,
                    -_t * 0.34f + 1.2f, new Color(0.95f, 0.66f, 0.28f, 0.24f + easeG * 0.28f));
                QuadRot(cx, cy, baseR * (0.18f + easeG * 0.10f) * pulse, baseR * (0.18f + easeG * 0.10f) * pulse,
                    _t * 0.55f, new Color(1.00f, 0.86f, 0.52f, 0.28f + easeG * 0.30f));
                EndBatch();

                // Luminous inward-spiraling plasma filaments (velocity-aligned streaks)
                BeginBatch(_dot, true);
                for (int i = 0; i < _sparks.Length; i++)
                {
                    var sp = _sparks[i];
                    float frac = 1f - ((_chapterT * sp.Speed * (0.36f + easeG * 0.72f) + sp.Dist) % 1f);
                    float rad = Mathf.Pow(frac, 1.15f) * baseR * 0.40f;
                    float ang = sp.Angle + (1f - frac) * 3.4f + _t * 0.32f;
                    float px = cx + Mathf.Cos(ang) * rad * 1.18f;
                    float py = cy + Mathf.Sin(ang) * rad * 0.76f;
                    float a = Mathf.Sin(frac * Mathf.PI) * (0.55f + 0.45f * easeG);
                    Color sc = Color.Lerp(new Color(0.58f, 0.82f, 1.00f), new Color(1.00f, 0.88f, 0.56f), 1f - frac);
                    float streakLen = (14f + 30f * (1f - frac)) * (0.65f + 0.45f * easeG);
                    float streakW = sp.Size * (0.65f + 0.55f * (1f - frac));
                    // Orient streak tangent-inward along the spiral
                    float tang = ang + Mathf.PI * 0.62f;
                    QuadRot(px, py, streakLen, streakW, tang, new Color(sc.r, sc.g, sc.b, a * 0.85f));
                }
                // Multi-layered additive singularity corona + horizontal anamorphic glint
                Quad(cx, cy, (180f + easeG * 220f) * pulse, (140f + easeG * 170f) * pulse, new Color(0.95f, 0.70f, 0.34f, 0.26f + easeG * 0.24f));
                Quad(cx, cy, (68f + easeG * 90f) * pulse, (68f + easeG * 90f) * pulse, new Color(1.00f, 0.90f, 0.64f, 0.58f + easeG * 0.32f));
                Quad(cx, cy, (18f + easeG * 24f) * pulse, (18f + easeG * 24f) * pulse, new Color(1f, 0.99f, 0.95f, 0.95f));
                // Subtle horizontal cinema lens flare growing with tension
                Quad(cx, cy, (220f + easeG * 460f) * pulse, (14f + easeG * 10f), new Color(1.00f, 0.88f, 0.60f, 0.24f + easeG * 0.38f));
                Quad(cx, cy, (140f + easeG * 280f) * pulse, 5f, new Color(0.76f, 0.90f, 1.00f, 0.22f + easeG * 0.34f));
                EndBatch();

                // Soft radial light rays emerging gently as energy builds
                if (_rays != null)
                {
                    BeginBatch(_rayTex, true);
                    for (int i = 0; i < _rays.Length; i += 2)
                    {
                        var ry = _rays[i];
                        float ang = ry.Angle + _t * (ry.Speed * 0.6f);
                        float len = (60f + easeG * 190f) * (0.6f + 0.5f * ry.Len) * pulse;
                        float rx = cx + Mathf.Cos(ang) * (len * 0.42f);
                        float ryy = cy + Mathf.Sin(ang) * (len * 0.42f);
                        QuadRot(rx, ryy, len, ry.Width * 0.48f, ang,
                            new Color(1.00f, 0.86f, 0.56f, (0.08f + easeG * 0.24f) * ry.Alpha));
                    }
                    EndBatch();
                }

                // Radiant 4-point diffraction star at the singularity heart
                BeginBatch(_starTex, true);
                float starSz = (96f + easeG * 185f) * pulse;
                Quad(cx, cy, starSz * 1.45f, starSz, new Color(1f, 0.96f, 0.86f, 0.80f + easeG * 0.20f));
                EndBatch();
            }
            else
            {
                // III–VI: Implosion -> 90ms Vacuum Silence -> True Additive 3D Detonation -> Nebulae & Galaxy
                float age = Mathf.Max(0f, _bangAge);
                if (age < ImplosionDur)
                {
                    // Stage A: Violent gravitational collapse inward
                    float u = age / ImplosionDur;
                    float inv = 1f - u * u;
                    BeginBatch(_nebTex, true);
                    QuadRot(cx, cy, 240f * inv + 18f, 240f * inv + 18f, _t * 2.2f,
                        new Color(0.55f, 0.72f, 1f, 0.22f * inv + 0.08f));
                    EndBatch();

                    BeginBatch(_dot, true);
                    for (int i = 0; i < _sparks.Length; i++)
                    {
                        var sp = _sparks[i];
                        float rad = (sp.Dist * inv) * Mathf.Min(w, h) * 0.44f;
                        float ang = sp.Angle + u * 4.2f;
                        float px = cx + Mathf.Cos(ang) * rad;
                        float py = cy + Mathf.Sin(ang) * rad * 0.85f;
                        float len = 10f + 28f * u;
                        Color sc = Color.Lerp(new Color(0.55f, 0.80f, 1f), new Color(1f, 0.96f, 0.82f), u);
                        QuadRot(px, py, len, 3.2f, ang, new Color(sc.r, sc.g, sc.b, 0.75f * (0.3f + 0.7f * u)));
                    }
                    Quad(cx, cy, 110f * inv + 16f, 110f * inv + 16f, new Color(0.78f, 0.90f, 1f, 0.65f));
                    Quad(cx, cy, 26f * inv + 7f, 26f * inv + 7f, new Color(1f, 0.99f, 0.96f, 1f));
                    EndBatch();

                    BeginBatch(_starTex, true);
                    float sSz = 160f * inv + 24f;
                    Quad(cx, cy, sSz, sSz, new Color(0.90f, 0.95f, 1f, 0.95f));
                    EndBatch();
                }
                else if (age < DetonateAt)
                {
                    // Stage B: 90ms vacuum micro-silence at maximum compression (tiny blazing pinpoint)
                    float jitterX = Mathf.Sin(age * 260f) * 2.5f;
                    float jitterY = Mathf.Cos(age * 310f) * 2.5f;
                    BeginBatch(_starTex, true);
                    Quad(cx + jitterX, cy + jitterY, 42f, 42f, new Color(1f, 0.98f, 0.92f, 1f));
                    EndBatch();
                    BeginBatch(_dot, true);
                    Quad(cx + jitterX, cy + jitterY, 12f, 12f, Color.white);
                    EndBatch();
                }
                else
                {
                    // Stage C: Detonation! Camera shake + volumetric god-rays + turbulent plasma shell + 3D perspective burst
                    float bt = age - DetonateAt;
                    float shakeMag = 17f * Mathf.Exp(-bt * 4.6f);
                    float sx = shakeMag > 0.1f ? Mathf.Sin(bt * 78f) * shakeMag : 0f;
                    float sy = shakeMag > 0.1f ? Mathf.Cos(bt * 93f) * shakeMag * 0.85f : 0f;
                    float bx = cx + sx, by = cy + sy;

                    // Underlying cosmos emerging smoothly out of the detonation wake
                    float e = 1f - Mathf.Exp(-bt * 0.52f);
                    float s = Mathf.SmoothStep(0f, 1f, (bt - StorySceneDuration * 1.95f) / (StorySceneDuration * 1.55f));
                    float heat = Mathf.Clamp01(1f - bt / (StorySceneDuration * 1.5f));
                    float nebAlpha = Mathf.SmoothStep(0f, 1f, (bt - 0.85f) / (StorySceneDuration * 1.25f));
                    float fieldAlpha = Mathf.SmoothStep(0f, 1f, (bt - StorySceneDuration * 0.95f) / (StorySceneDuration * 1.0f));
                    float galAlpha = Mathf.SmoothStep(0.15f, 1.35f, bt);

                    DrawNebulae(w, h, nebAlpha);
                    DrawStarfield(w, h, fieldAlpha);
                    if (galAlpha > 0.01f) DrawGalaxy(w, h, e, s, heat, galAlpha);

                    // 1. Volumetric radial god-rays shooting outward (0..4.2s)
                    if (bt < 4.2f && _rays != null)
                    {
                        float rayGrow = 1f - Mathf.Exp(-bt * 3.8f);
                        float rayFade = Mathf.Clamp01(1f - bt / 4.2f);
                        rayFade *= rayFade;
                        float maxLen = Mathf.Max(w, h) * 0.88f;
                        BeginBatch(_rayTex, true);
                        for (int i = 0; i < _rays.Length; i++)
                        {
                            var ry = _rays[i];
                            float ang = ry.Angle + bt * ry.Speed;
                            float len = ry.Len * maxLen * (0.28f + 0.72f * rayGrow);
                            float wid = ry.Width * (0.7f + 0.7f * rayGrow);
                            float rx = bx + Mathf.Cos(ang) * (len * 0.44f);
                            float ryy = by + Mathf.Sin(ang) * (len * 0.44f);
                            Color rc = i % 3 == 0
                                ? new Color(0.74f, 0.88f, 1.00f, ry.Alpha * rayFade * 0.65f)
                                : new Color(1.00f, 0.82f, 0.48f, ry.Alpha * rayFade * 0.78f);
                            QuadRot(rx, ryy, len, wid, ang, rc);
                        }
                        EndBatch();
                    }

                    // 2. Turbulent supernova plasma shockfront (24 overlapping wispy additive clouds — NOT a flat ring!)
                    if (bt < 4.5f)
                    {
                        float shellR = Mathf.Pow(bt * 0.55f, 0.62f) * Mathf.Max(w, h) * 0.78f;
                        float shellFade = Mathf.Clamp01(1f - bt / 4.5f);
                        shellFade = shellFade * shellFade;
                        BeginBatch(_nebTex, true);
                        const int Arcs = 24;
                        for (int i = 0; i < Arcs; i++)
                        {
                            float a = (i / (float)Arcs) * Mathf.PI * 2f + bt * (i % 2 == 0 ? 0.08f : -0.06f);
                            float jitterR = shellR * (0.86f + 0.26f * Mathf.Sin(i * 3.7f));
                            float px = bx + Mathf.Cos(a) * jitterR;
                            float py = by + Mathf.Sin(a) * jitterR * 0.88f;
                            float cloudW = (140f + shellR * 0.58f);
                            float cloudH = (80f + shellR * 0.30f);
                            // Leading fiery gold-orange edge + inner white-gold + trailing violet-magenta plasma
                            Color cOuter = i % 3 == 0
                                ? new Color(0.68f, 0.26f, 0.86f, 0.34f * shellFade)
                                : new Color(1.00f, 0.56f, 0.18f, 0.42f * shellFade);
                            QuadRot(px, py, cloudW, cloudH, a + Mathf.PI * 0.5f, cOuter);

                            float inR = jitterR * 0.74f;
                            QuadRot(bx + Mathf.Cos(a) * inR, by + Mathf.Sin(a) * inR * 0.88f,
                                cloudW * 0.72f, cloudH * 0.72f, a + Mathf.PI * 0.5f,
                                new Color(1.00f, 0.88f, 0.55f, 0.32f * shellFade));
                        }
                        EndBatch();
                    }

                    // 3. True 3D perspective burst particles (fly outward AND toward the camera with velocity streaks!)
                    if (bt < 6.5f && _burst != null)
                    {
                        float bFade = Mathf.Clamp01(1f - Mathf.Max(0f, bt - 1.6f) / 4.9f);
                        float focal = Mathf.Min(w, h) * 0.62f;
                        BeginBatch(_dot, true);
                        for (int i = 0; i < _burst.Length; i++)
                        {
                            var bp = _burst[i];
                            // Fast explosive launch with smooth cosmic drag
                            float dist = (1f - Mathf.Exp(-bt * (1.25f + bp.Drag))) / (0.65f + bp.Drag * 0.5f);
                            float z = 1.45f + bp.Vz * dist * 1.15f;
                            if (z < 0.14f) continue; // flew past the camera!
                            float persp = 1.45f / z;
                            float px = bx + bp.Vx * dist * focal * persp;
                            float py = by + bp.Vy * dist * focal * persp;
                            if (px < -120f || px > w + 120f || py < -120f || py > h + 120f) continue;

                            float cool = Mathf.Clamp01(bt * 0.38f);
                            Color hotCol = Color.Lerp(new Color(1f, 0.96f, 0.82f), new Color(1f, 0.52f, 0.16f), Mathf.Clamp01(bt * 0.7f));
                            Color finalCol = Color.Lerp(hotCol, StarColors[bp.Col], cool);
                            float depthAlpha = Mathf.Clamp01((z - 0.14f) * 2.5f) * Mathf.Clamp01(2.8f - z * 0.7f);
                            finalCol.a = bFade * depthAlpha * (0.55f + 0.45f * bp.Heat);

                            float sz = bp.Size * persp * (0.85f + 0.55f * Mathf.Exp(-bt * 0.9f));
                            float streak = 1f + 3.8f * Mathf.Exp(-bt * 1.6f) * Mathf.Clamp01(Mathf.Sqrt(bp.Vx * bp.Vx + bp.Vy * bp.Vy));
                            float ang = Mathf.Atan2(py - by, px - bx);
                            QuadRot(px, py, sz * streak, sz * 0.75f, ang, finalCol);
                        }
                        EndBatch();
                    }

                    // 4. Blazing additive core bloom + horizontal anamorphic lens flare (never a flat full-screen wall!)
                    if (bt < 2.8f)
                    {
                        float coreF = Mathf.Exp(-bt * 2.2f);
                        float flareF = Mathf.Exp(-bt * 1.55f);
                        BeginBatch(_dot, true);
                        float coreR = Mathf.Max(w, h) * (0.35f + 0.75f * (1f - Mathf.Exp(-bt * 5.5f)));
                        Quad(bx, by, coreR, coreR, new Color(1f, 0.86f, 0.52f, coreF * 0.85f));
                        Quad(bx, by, coreR * 0.48f, coreR * 0.48f, new Color(1f, 0.98f, 0.92f, coreF * 0.98f));
                        // Crisp horizontal cinema anamorphic streak
                        Quad(bx, by, w * (1.15f + bt * 0.35f), Mathf.Lerp(88f, 10f, Mathf.Clamp01(bt * 0.75f)),
                            new Color(1f, 0.90f, 0.65f, flareF * 0.78f));
                        Quad(bx, by, w * 0.72f, Mathf.Lerp(26f, 4f, Mathf.Clamp01(bt * 0.9f)),
                            new Color(0.75f, 0.90f, 1f, flareF * 0.65f));
                        EndBatch();

                        BeginBatch(_starTex, true);
                        float stR = Mathf.Max(w, h) * (0.28f + 0.42f * (1f - Mathf.Exp(-bt * 4f)));
                        Quad(bx, by, stR * 1.3f, stR, new Color(1f, 0.96f, 0.86f, coreF * 0.92f));
                        EndBatch();
                    }
                }
            }

            DrawVignette(w, h, 0.85f);
            DrawLetterbox(w, h);

            // Scaled cinematic typography overlay
            var keep = GUI.matrix;
            float k = Mathf.Clamp(h / 1080f, 0.72f, 1.8f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
            float sw = w / k, sh = h / k;

            float sceneLen = _chapter == 1 ? (ClimaxPromptDelay + ClimaxAutoWait) : StorySceneDuration;
            float fadeIn = Mathf.Clamp01(_chapterT / 0.85f);
            float fadeOut = _chapter == 1 ? 1f : Mathf.Clamp01((sceneLen - _chapterT) / 0.75f);
            float textAlpha = fadeIn * fadeOut;

            // Clean, luminous interactive climax prompt (no clunky countdown bar)
            if (_chapter == 1 && _chapterT >= ClimaxPromptDelay)
            {
                float pFade = Mathf.Clamp01((_chapterT - ClimaxPromptDelay) / 0.55f);
                float pPulse = 0.78f + 0.22f * Mathf.Sin(_t * 3.8f);
                string prompt = Loc.T("✦   Натисніть, щоб запалити Всесвіт   ✦", "✦   Click to Ignite the Universe   ✦");
                var oldC = GUI.color;
                GUI.color = new Color(1f, 0.96f, 0.86f, pFade * pPulse);
                GUI.Label(new Rect(0, sh * 0.63f, sw, 36f), prompt, _promptStyle);
                GUI.color = oldC;
            }

            // Chapter header + ornamental divider + poetic caption
            float capY = sh - 246f;
            var prevGui = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, textAlpha);

            string eyebrow = ChapterNum[_chapter] + "   ·   " + Loc.T(ChapterTitleUa[_chapter], ChapterTitleEn[_chapter]);
            GUI.Label(new Rect(sw * 0.15f, capY - 34f, sw * 0.70f, 26f), eyebrow, _eyebrow);

            float lineW = 140f * fadeIn;
            Fill(new Rect((sw - lineW) * 0.5f, capY - 4f, lineW, 1f), new Color(0.90f, 0.74f, 0.42f, 0.45f * textAlpha));

            string capText = Loc.T(StoryUa[_chapter], StoryEn[_chapter]);
            var capRect = new Rect(sw * 0.13f, capY + 6f, sw * 0.74f, 108f);
            // Soft drop shadow for cinema legibility
            GUI.Label(new Rect(capRect.x, capRect.y + 2f, capRect.width, capRect.height), capText, _captionShadow);
            GUI.Label(capRect, capText, _caption);
            GUI.color = prevGui;

            // Bottom letterbox bar controls: left hint, center 6-chapter progress dots, right Skip button
            float barH = sh * 0.095f;
            float barMidY = sh - barH * 0.5f;

            GUI.Label(new Rect(36f, barMidY - 12f, 380f, 24f),
                Loc.T("Клік або Пробіл — далі", "Click or Space — continue"), _hintStyle);

            // 6 chapter progress pips
            float pipGap = 18f;
            float pipStartX = sw * 0.5f - (StoryUa.Length - 1) * pipGap * 0.5f;
            for (int i = 0; i < StoryUa.Length; i++)
            {
                bool active = i == _chapter;
                bool done = i < _chapter;
                float sz = active ? 8f : 5f;
                Color pc = active ? new Color(0.98f, 0.82f, 0.46f, 0.95f)
                         : done   ? new Color(0.82f, 0.68f, 0.40f, 0.48f)
                                  : new Color(0.60f, 0.64f, 0.74f, 0.25f);
                Fill(new Rect(pipStartX + i * pipGap - sz * 0.5f, barMidY - sz * 0.5f, sz, sz), pc);
            }

            bool skipClicked = GUI.Button(new Rect(sw - 196f, barMidY - 18f, 160f, 36f),
                Loc.T("Пропустити  »", "Skip  »"), _btnGhost);
            GUI.matrix = keep;

            if (skipClicked)
            {
                PlayCosmic(_clipTick, 0.45f);
                GoGalaxy();
                return;
            }

            var ev = Event.current;
            if ((ev.type == EventType.MouseDown && ev.button == 0) ||
                (ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Space || ev.keyCode == KeyCode.Return)))
            {
                AdvanceChapter();
                ev.Use();
            }
        }

        // ------------------------------------------------------------------ Phase 2: Galaxy Star Selection

        Vector2 CandidatePos(int i, float w, float h)
        {
            var p = new P { A = 0.1f + i * 0.13f, R = 0.31f + i * 0.125f, Arm = i % 4 };
            return GalaxyPos(p, 1f, 1f, w * 0.5f + _parallax.x * 12f, h * 0.45f + _parallax.y * 8f, Mathf.Min(w, h) * 0.46f);
        }

        void DrawGalaxyPick(float w, float h)
        {
            DrawBackdrop(w, h, 1f);
            var stars = Universe30.Stars;
            var mouse = Event.current.mousePosition;

            if (Event.current.type == EventType.Repaint || Event.current.type == EventType.MouseMove || Event.current.type == EventType.MouseDown)
            {
                _hover = -1;
                for (int i = 0; i < stars.Length; i++)
                    if ((CandidatePos(i, w, h) - mouse).magnitude < 34f) _hover = i;
                if (_hover >= 0 && _hover != _lastHover)
                    PlayCosmic(_clipTick, 0.22f);
                _lastHover = _hover;
            }

            DrawNebulae(w, h, 1f);
            DrawStarfield(w, h, 1f);
            DrawGalaxy(w, h, 1f, 1f, 0f, 0.88f);

            // Candidate star coronas
            BeginBatch(_dot);
            for (int i = 0; i < stars.Length; i++)
            {
                var s = stars[i];
                var pos = CandidatePos(i, w, h);
                float pulse = 1f + 0.16f * Mathf.Sin(_t * 2.4f + i * 1.3f);
                float big = (i == _star ? 1.55f : i == _hover ? 1.32f : 1f) * pulse;
                Quad(pos.x, pos.y, 92f * s.Size * big, 92f * s.Size * big, new Color(s.Core.r, s.Core.g, s.Core.b, 0.28f));
                Quad(pos.x, pos.y, 26f * s.Size * big, 26f * s.Size * big, new Color(s.Core.r, s.Core.g, s.Core.b, 1f));
            }
            EndBatch();

            // Candidate star 4-point diffraction flares
            BeginBatch(_starTex);
            for (int i = 0; i < stars.Length; i++)
            {
                var s = stars[i];
                var pos = CandidatePos(i, w, h);
                float pulse = 1f + 0.14f * Mathf.Sin(_t * 2.6f + i * 1.3f);
                float big = (i == _star ? 1.65f : i == _hover ? 1.35f : 1f) * pulse;
                float sz = 66f * s.Size * big;
                Quad(pos.x, pos.y, sz, sz, new Color(s.Core.r, s.Core.g, s.Core.b, 0.92f));
            }
            EndBatch();

            // Orbital reticle rings around candidate stars
            BeginBatch(_ringTex);
            for (int i = 0; i < stars.Length; i++)
            {
                var s = stars[i];
                var pos = CandidatePos(i, w, h);
                bool sel = i == _star, hov = i == _hover;
                float pulse = 1f + 0.08f * Mathf.Sin(_t * 2.8f + i);
                float r1 = (sel ? 76f : hov ? 62f : 44f) * pulse;
                Color rc = sel ? new Color(1f, 0.86f, 0.50f, 0.92f)
                         : hov ? new Color(s.Core.r, s.Core.g, s.Core.b, 0.78f)
                               : new Color(s.Core.r, s.Core.g, s.Core.b, 0.34f);
                Quad(pos.x, pos.y, r1, r1, rc);
                if (sel)
                    Quad(pos.x, pos.y, 108f * (1f + 0.06f * Mathf.Sin(_t * 2f)), 108f * (1f + 0.06f * Mathf.Sin(_t * 2f)),
                        new Color(1f, 0.88f, 0.56f, 0.36f));
            }
            EndBatch();

            DrawVignette(w, h, 0.72f);
            DrawLetterbox(w, h);

            // Clickable star hitboxes & floating star-chart labels (in screen space so positions match GL exactly)
            for (int i = 0; i < stars.Length; i++)
            {
                var pos = CandidatePos(i, w, h);
                bool hot = i == _hover || i == _star;
                string sName = Loc.Tr(stars[i].Name);
                GUI.Label(new Rect(pos.x - 130f, pos.y + (hot ? 30f : 24f), 260f, 26f), sName, hot ? _starTagHot : _starTag);
                if (GUI.Button(new Rect(pos.x - 32f, pos.y - 32f, 64f, 64f), GUIContent.none, GUIStyle.none))
                {
                    float nowT = Time.unscaledTime;
                    bool dbl = _lastStarClickIdx == i && (nowT - _lastStarClickT) < 0.42f;
                    _lastStarClickIdx = i;
                    _lastStarClickT = nowT;
                    _star = i;
                    PlayCosmic(_clipTick, 0.60f);
                    if (dbl) { GoSolarSystem(false); return; }
                }
            }

            // Scaled header & selected star dossier card
            var keep = GUI.matrix;
            float k = Mathf.Clamp(h / 1080f, 0.75f, 1.85f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
            float sw = w / k, sh = h / k;

            var oldGui = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, _phaseFade);

            GUI.Label(new Rect(0, 28f, sw, 46f), Loc.T("ОБЕРІТЬ ЗОРЮ ДЛЯ СВОГО СВІТУ", "CHOOSE A STAR FOR YOUR WORLD"), _galTitle);
            Fill(new Rect((sw - 180f) * 0.5f, 78f, 180f, 1f), new Color(0.90f, 0.74f, 0.42f, 0.48f));
            GUI.Label(new Rect(0, 84f, sw, 28f), Loc.T("Клацніть на одну з п'яти пульсуючих зір галактики", "Click one of the five pulsing stars in the galaxy"), _galSub);

            if (_star >= 0)
            {
                var s = stars[_star];
                float pw = Mathf.Min(720f, sw - 48f), ph = 166f;
                var r = new Rect((sw - pw) * 0.5f, sh - ph - 32f, pw, ph);
                DrawGlassCard(r, _phaseFade);

                // Star color orb preview on the left
                float orbX = r.x + 56f, orbY = r.y + ph * 0.5f;
                if (_dot != null)
                {
                    GUI.color = new Color(s.Core.r, s.Core.g, s.Core.b, 0.38f * _phaseFade);
                    GUI.DrawTexture(new Rect(orbX - 42f, orbY - 42f, 84f, 84f), _dot);
                    GUI.color = new Color(s.Core.r, s.Core.g, s.Core.b, _phaseFade);
                    GUI.DrawTexture(new Rect(orbX - 20f, orbY - 20f, 40f, 40f), _dot);
                }
                if (_starTex != null)
                {
                    GUI.color = new Color(1f, 0.98f, 0.92f, 0.90f * _phaseFade);
                    GUI.DrawTexture(new Rect(orbX - 30f, orbY - 30f, 60f, 60f), _starTex);
                }
                GUI.color = new Color(1f, 1f, 1f, _phaseFade);

                float tx = r.x + 112f, tw = pw - 134f;
                GUI.Label(new Rect(tx, r.y + 16f, tw - 230f, 34f), Loc.Tr(s.Name), _cardTitle);

                // Luminosity & Temperature pill badges in top-right of card
                string lightTxt = Loc.T("Світло ", "Light ") + Mathf.RoundToInt(s.Intensity * 100f) + "%";
                string tempTxt = (s.TempShift >= 0f ? "+" : "") + s.TempShift.ToString("0") + " °C";
                DrawPillBadge(new Rect(r.xMax - 236f, r.y + 20f, 126f, 26f), lightTxt, _phaseFade);
                DrawPillBadge(new Rect(r.xMax - 102f, r.y + 20f, 80f, 26f), tempTxt, _phaseFade);

                GUI.Label(new Rect(tx, r.y + 54f, tw, 44f), Loc.Tr(s.Climate), _cardBody);

                if (GUI.Button(new Rect(r.xMax - 282f, r.yMax - 56f, 260f, 40f),
                    Loc.T("Увійти в систему  →", "Enter Solar System  →"), _btnPrimary))
                {
                    GUI.color = oldGui;
                    GUI.matrix = keep;
                    GoSolarSystem(false);
                    return;
                }
            }
            else
            {
                // Subtle floating prompt at bottom when no star is selected yet
                float pw = 420f, ph = 46f;
                var r = new Rect((sw - pw) * 0.5f, sh - ph - 36f, pw, ph);
                Fill(r, new Color(0.04f, 0.055f, 0.10f, 0.68f * _phaseFade));
                Fill(new Rect(r.x, r.y, r.width, 1f), new Color(0.90f, 0.74f, 0.42f, 0.35f * _phaseFade));
                GUI.Label(r, Loc.T("✦  Оберіть зорю, щоб побачити її клімат  ✦", "✦  Select a star to inspect its climate  ✦"), _galSub);
            }

            GUI.color = oldGui;
            GUI.matrix = keep;
        }

        void DrawPillBadge(Rect r, string text, float alpha)
        {
            Fill(r, new Color(0.10f, 0.13f, 0.22f, 0.92f * alpha));
            var rim = new Color(0.86f, 0.70f, 0.38f, 0.42f * alpha);
            Fill(new Rect(r.x, r.y, r.width, 1f), rim);
            Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), rim);
            Fill(new Rect(r.x, r.y, 1f, r.height), rim);
            Fill(new Rect(r.xMax - 1f, r.y, 1f, r.height), rim);
            GUI.Label(r, text, _badgeStyle);
        }

        // ------------------------------------------------------------------ Phase 2.5: Solar System Orbital Map

        Vector2 SystemPlanetPos(in Universe30.SolarPlanet sp, float cx, float cy, float maxRx, float maxRy)
        {
            float ang = sp.StartAngle + _t * sp.OrbitSpeed;
            return new Vector2(cx + Mathf.Cos(ang) * sp.OrbitRadius * maxRx,
                               cy + Mathf.Sin(ang) * sp.OrbitRadius * maxRy);
        }

        void DrawSolarSystem(float w, float h)
        {
            DrawBackdrop(w, h, 1f);
            DrawNebulae(w, h, 0.55f);
            DrawStarfield(w, h, 0.90f);

            var star = Universe30.Stars[Mathf.Clamp(_star, 0, Universe30.Stars.Length - 1)];
            var list = Universe30.SystemPlanets;
            float cx = w * 0.5f + _parallax.x * 10f;
            float cy = h * 0.44f + _parallax.y * 6f;
            float maxRx = Mathf.Min(w * 0.43f, h * 0.62f);
            float maxRy = maxRx * 0.50f;

            // Hover hit-testing
            var mouse = Event.current.mousePosition;
            if (Event.current.type == EventType.Repaint || Event.current.type == EventType.MouseMove || Event.current.type == EventType.MouseDown)
            {
                _sysHover = -1;
                for (int i = 0; i < list.Count; i++)
                {
                    var pos = SystemPlanetPos(list[i], cx, cy, maxRx, maxRy);
                    float hitR = Mathf.Max(28f, 17f * list[i].VisualSize + 10f);
                    if ((pos - mouse).magnitude < hitR) _sysHover = i;
                }
                if (_sysHover >= 0 && _sysHover != _sysLastHover)
                    PlayCosmic(_clipTick, 0.20f);
                _sysLastHover = _sysHover;
            }

            // 1. Luminous royal-gold inner & sapphire-blue outer elliptical orbits (matching astronomical reference!)
            for (int i = 0; i < list.Count; i++)
            {
                var sp = list[i];
                bool sel = i == _sysPlanet, hov = i == _sysHover;
                float rx = sp.OrbitRadius * maxRx;
                float ry = sp.OrbitRadius * maxRy;
                float outerT = list.Count > 1 ? i / (float)(list.Count - 1) : 0f;
                Color baseOrb = Color.Lerp(new Color(0.95f, 0.78f, 0.42f, 0.46f), new Color(0.28f, 0.60f, 0.96f, 0.40f), outerT);
                Color oc = sel ? new Color(1.00f, 0.88f, 0.50f, 0.86f)
                         : hov ? new Color(0.92f, 0.95f, 1.00f, 0.62f)
                               : baseOrb;
                DrawOrbitEllipse(cx, cy, rx, ry, oc, 128);
            }

            // 2. Central blazing star (additive corona + crisp core + diffraction rays)
            float sPulse = 1f + 0.04f * Mathf.Sin(_t * 2.4f);
            BeginBatch(_dot, true);
            Quad(cx, cy, 195f * star.Size * sPulse, 195f * star.Size * sPulse, new Color(star.Core.r, star.Core.g, star.Core.b, 0.30f));
            Quad(cx, cy, 86f * star.Size * sPulse, 86f * star.Size * sPulse, new Color(star.Core.r, star.Core.g, star.Core.b, 0.80f));
            Quad(cx, cy, 38f * star.Size * sPulse, 38f * star.Size * sPulse, new Color(1f, 0.99f, 0.94f, 1f));
            EndBatch();
            BeginBatch(_starTex, true);
            Quad(cx, cy, 155f * star.Size * sPulse, 120f * star.Size * sPulse, new Color(star.Core.r, star.Core.g, star.Core.b, 0.84f));
            EndBatch();

            // 3. Soft additive atmospheric glow behind each planet
            BeginBatch(_dot, true);
            for (int i = 0; i < list.Count; i++)
            {
                var sp = list[i];
                var pos = SystemPlanetPos(sp, cx, cy, maxRx, maxRy);
                bool sel = i == _sysPlanet, hov = i == _sysHover;
                float dia = (24f * sp.VisualSize) * (sel ? 1.15f : hov ? 1.08f : 1f);
                Quad(pos.x, pos.y, dia * 2.25f, dia * 2.25f, new Color(sp.ColorMain.r, sp.ColorMain.g, sp.ColorMain.b, sel ? 0.36f : 0.22f));
            }
            EndBatch();

            // 3.5 Back half of planetary rings (drawn BEHIND the planet globes!)
            BeginBatch(_saturnRingTex, false);
            for (int i = 0; i < list.Count; i++)
            {
                var sp = list[i];
                if (!sp.HasRings) continue;
                var pos = SystemPlanetPos(sp, cx, cy, maxRx, maxRy);
                bool sel = i == _sysPlanet, hov = i == _sysHover;
                float dia = (34f * sp.VisualSize) * (sel ? 1.18f : hov ? 1.10f : 1f);
                QuadRotHalf(pos.x, pos.y, dia * 2.45f, dia * 0.86f, -0.28f, new Color(sp.RingColor.r, sp.RingColor.g, sp.RingColor.b, 0.80f), false);
            }
            EndBatch();

            // 4. Crisp 3D-lit planetary globes with atmospheric glow halos & realistic depth-sorted prograde tilted moon orbits (reports 122315, 105434)
            // Rich layered nebula & golden-cyan solar corona glow behind the central star
            if (_dot != null)
            {
                BeginBatch(_dot, true);
                Quad(cx, cy, maxRx * 1.45f, maxRy * 1.35f, new Color(0.10f, 0.18f, 0.42f, 0.18f));
                Quad(cx, cy, maxRx * 0.72f, maxRy * 0.68f, new Color(0.30f, 0.20f, 0.52f, 0.14f));
                Quad(cx, cy, 170f, 170f, new Color(star.Light.r, star.Light.g, star.Light.b, 0.28f));
                Quad(cx, cy, 92f, 92f, new Color(1.0f, 0.94f, 0.78f, 0.45f));
                // Atmospheric glow halos around every planet so they pop crisply off deep space!
                for (int i = 0; i < list.Count; i++)
                {
                    var sp = list[i];
                    var pos = SystemPlanetPos(sp, cx, cy, maxRx, maxRy);
                    bool sel = i == _sysPlanet, hov = i == _sysHover;
                    float dia = (34f * sp.VisualSize) * (sel ? 1.18f : hov ? 1.10f : 1f);
                    Color hc = Color.Lerp(sp.ColorMain, Color.white, 0.25f);
                    Quad(pos.x, pos.y, dia * 2.1f, dia * 2.1f, new Color(hc.r, hc.g, hc.b, sel ? 0.38f : 0.22f));
                }
                EndBatch();
            }

            // Stage 91 (report 115024): removed cluttered moon orbit ellipses around planets; only show moons on landable planets!

            BeginBatch(_sphereTex, false);
            // 4a. Back-half moons (ONLY on landable planets, zero moons on gas/ice giants!)
            for (int i = 0; i < list.Count; i++)
            {
                var sp = list[i];
                if (sp.Moons <= 0 || !VillageLife.Rocketry.MultiPlanetManager90.IsLandable(sp)) continue;
                var pos = SystemPlanetPos(sp, cx, cy, maxRx, maxRy);
                bool sel = i == _sysPlanet, hov = i == _sysHover;
                float dia = (34f * sp.VisualSize) * (sel ? 1.18f : hov ? 1.10f : 1f);
                float toStar = Mathf.Atan2(cy - pos.y, cx - pos.x);
                for (int m = 0; m < sp.Moons; m++)
                {
                    float mPhase = (i * 1.73f + m * 2.15f) % (Mathf.PI * 2f);
                    float mSpeed = 0.36f / (1f + m * 0.45f); // calm, smooth prograde Keplerian speed!
                    float mAng = _t * mSpeed + mPhase;
                    if (Mathf.Sin(mAng) >= 0f) continue;
                    float mRad = dia * (0.92f + m * 0.32f);
                    float mx = pos.x + Mathf.Cos(mAng) * mRad;
                    float my = pos.y + Mathf.Sin(mAng) * mRad * 0.42f;
                    QuadRot(mx, my, 5.6f, 5.6f, toStar, new Color(0.78f, 0.82f, 0.92f, 0.88f));
                }
            }

            // 4b. Planet globes (sunlit side facing star, 1.4x larger & brighter!)
            for (int i = 0; i < list.Count; i++)
            {
                var sp = list[i];
                var pos = SystemPlanetPos(sp, cx, cy, maxRx, maxRy);
                bool sel = i == _sysPlanet, hov = i == _sysHover;
                float dia = (34f * sp.VisualSize) * (sel ? 1.18f : hov ? 1.10f : 1f);
                float toStar = Mathf.Atan2(cy - pos.y, cx - pos.x);
                Color body = Color.Lerp(sp.ColorMain, sp.ColorAccent, 0.22f);
                body = Color.Lerp(body, Color.white, 0.08f);
                body.a = 1f;
                QuadRot(pos.x, pos.y, dia, dia, toStar, body);
            }

            // 4c. Front-half moons (ONLY on landable planets, zero moons on gas/ice giants!)
            for (int i = 0; i < list.Count; i++)
            {
                var sp = list[i];
                if (sp.Moons <= 0 || !VillageLife.Rocketry.MultiPlanetManager90.IsLandable(sp)) continue;
                var pos = SystemPlanetPos(sp, cx, cy, maxRx, maxRy);
                bool sel = i == _sysPlanet, hov = i == _sysHover;
                float dia = (34f * sp.VisualSize) * (sel ? 1.18f : hov ? 1.10f : 1f);
                float toStar = Mathf.Atan2(cy - pos.y, cx - pos.x);
                for (int m = 0; m < sp.Moons; m++)
                {
                    float mPhase = (i * 1.73f + m * 2.15f) % (Mathf.PI * 2f);
                    float mSpeed = 0.36f / (1f + m * 0.45f);
                    float mAng = _t * mSpeed + mPhase;
                    if (Mathf.Sin(mAng) < 0f) continue;
                    float mRad = dia * (0.92f + m * 0.32f);
                    float mx = pos.x + Mathf.Cos(mAng) * mRad;
                    float my = pos.y + Mathf.Sin(mAng) * mRad * 0.42f;
                    QuadRot(mx, my, 6.4f, 6.4f, toStar, new Color(0.94f, 0.96f, 1.00f, 0.98f));
                }
            }
            EndBatch();

            // 5. Front half of planetary rings (drawn IN FRONT of the planet globes!)
            BeginBatch(_saturnRingTex, false);
            for (int i = 0; i < list.Count; i++)
            {
                var sp = list[i];
                if (!sp.HasRings) continue;
                var pos = SystemPlanetPos(sp, cx, cy, maxRx, maxRy);
                bool sel = i == _sysPlanet, hov = i == _sysHover;
                float dia = (34f * sp.VisualSize) * (sel ? 1.18f : hov ? 1.10f : 1f);
                QuadRotHalf(pos.x, pos.y, dia * 2.45f, dia * 0.86f, -0.28f, new Color(sp.RingColor.r, sp.RingColor.g, sp.RingColor.b, 0.92f), true);
            }
            EndBatch();

            // 6. Crisp 1px vector selection & habitable markers (no thick blurry donuts!)
            for (int i = 0; i < list.Count; i++)
            {
                var sp = list[i];
                bool sel = i == _sysPlanet, hov = i == _sysHover;
                if (!sel && !hov && !sp.Habitable) continue;
                var pos = SystemPlanetPos(sp, cx, cy, maxRx, maxRy);
                float dia = (34f * sp.VisualSize) * (sel ? 1.18f : hov ? 1.10f : 1f);
                float rr = dia * (sel ? 0.92f : 0.78f) + (sel ? 5f : 3f);
                Color rc = sel ? new Color(1.00f, 0.86f, 0.48f, 0.92f)
                         : hov ? new Color(0.95f, 0.97f, 1.00f, 0.72f)
                               : new Color(0.40f, 0.92f, 0.65f, 0.58f);
                DrawOrbitEllipse(pos.x, pos.y, rr, rr, rc, 48);
                if (sel) DrawOrbitEllipse(pos.x, pos.y, rr + 5f, rr + 5f, new Color(1f, 0.86f, 0.48f, 0.34f), 48);
            }

            DrawVignette(w, h, 0.62f);

            // Clickable planet hitboxes & labels (screen space)
            var mp90 = _inGameMap90 ? VillageLife.Rocketry.MultiPlanetManager90.Instance : null;
            if (_inGameMap90 && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                Event.current.Use();
                CloseInGamePlanetaryMap90();
                return;
            }
            int habTotal = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var sp = list[i];
                if (sp.Habitable) habTotal++;
                var pos = SystemPlanetPos(sp, cx, cy, maxRx, maxRy);
                bool hot = i == _sysPlanet || i == _sysHover;
                float r = 17f * sp.VisualSize;
                string tag;
                bool isHereMark = false;
                if (_inGameMap90 && mp90 != null)
                {
                    var rec = mp90.GetRecord(i);
                    bool isHome = i == mp90.HomePlanetIndex;
                    bool isHere = i == mp90.CurrentPlanetIndex;
                    isHereMark = isHere;
                    string badge = isHome ? " ★"
                                 : (rec != null && rec.PendingColonists.Count > 0) ? " ·→"
                                 : (rec != null && rec.Colonized) ? " ●"
                                 : "";
                    tag = sp.Name + badge + (isHere ? Loc.T(" [Ви тут]", " [Here]") : "");
                }
                else tag = sp.Name + (sp.Habitable ? " ✦" : "");

                // Diamond pointer above current planet + sleek dark-obsidian gold-bordered name pill below every planet!
                if (isHereMark)
                    GUI.Label(new Rect(pos.x - 16f, pos.y - r - 30f, 32f, 22f), "◇", _starTagHot);
                float pillW = Mathf.Clamp(tag.Length * 8.2f + 26f, 92f, 220f);
                Rect pillR = new Rect(pos.x - pillW * 0.5f, pos.y + r + 10f, pillW, 24f);
                Fill(pillR, new Color(0.05f, 0.07f, 0.13f, hot ? 0.92f : 0.82f));
                Color bCol = hot ? new Color(0.95f, 0.78f, 0.40f, 0.90f) : new Color(0.76f, 0.62f, 0.34f, 0.48f);
                Fill(new Rect(pillR.x, pillR.y, pillR.width, 1f), bCol);
                Fill(new Rect(pillR.x, pillR.yMax - 1f, pillR.width, 1f), bCol);
                Fill(new Rect(pillR.x, pillR.y, 1f, pillR.height), bCol);
                Fill(new Rect(pillR.xMax - 1f, pillR.y, 1f, pillR.height), bCol);
                GUI.Label(pillR, tag, hot ? _starTagHot : _starTag);
                if (GUI.Button(new Rect(pos.x - Mathf.Max(28f, r + 12f), pos.y - Mathf.Max(28f, r + 12f),
                    Mathf.Max(56f, (r + 12f) * 2f), Mathf.Max(56f, (r + 12f) * 2f)), GUIContent.none, GUIStyle.none))
                {
                    float nowT = Time.unscaledTime;
                    bool dbl = _lastPlanetClickIdx == i && (nowT - _lastPlanetClickT) < 0.42f;
                    _lastPlanetClickIdx = i;
                    _lastPlanetClickT = nowT;
                    _sysPlanet = i;
                    _mapStatus90 = null;
                    PlayCosmic(_clipTick, 0.55f);
                    if (dbl)
                    {
                        if (_inGameMap90 && mp90 != null)
                        {
                            if (VillageLife.Rocketry.MultiPlanetManager90.IsLandable(sp))
                            {
                                CloseInGamePlanetaryMap90();
                                mp90.SwitchToPlanet(i);
                                return;
                            }
                        }
                        else if (sp.Habitable) { GoPlanetFromSystem(); return; }
                    }
                }
            }

            // Scaled header, nav buttons, and bottom planet dossier card
            var keep = GUI.matrix;
            float k = Mathf.Clamp(h / 1080f, 0.75f, 1.85f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
            float sw = w / k, sh = h / k;

            var oldGui = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, _phaseFade);

            // Royal golden sun-crest above header
            if (_dot != null)
            {
                GUI.color = new Color(1.0f, 0.82f, 0.36f, 0.62f * _phaseFade);
                GUI.DrawTexture(new Rect(sw * 0.5f - 64f, 4f, 128f, 34f), _dot);
                GUI.color = new Color(1f, 1f, 1f, _phaseFade);
            }
            Fill(new Rect((sw - 340f) * 0.5f, 22f, 340f, 1f), new Color(0.92f, 0.76f, 0.40f, 0.52f));
            GUI.Label(new Rect(0, 26f, sw, 46f),
                Loc.Tr(star.Name).ToUpperInvariant() + "  ·  " + (_inGameMap90 ? Loc.T("ПЛАНЕТАРНА КАРТА", "PLANETARY MAP") : Loc.T("СОНЯЧНА СИСТЕМА", "SOLAR SYSTEM")), _galTitle);
            Fill(new Rect((sw - 260f) * 0.5f, 76f, 260f, 1f), new Color(0.92f, 0.76f, 0.42f, 0.55f));
            GUI.Label(new Rect(0, 82f, sw, 28f),
                _inGameMap90 && mp90 != null
                    ? Loc.T($"Планет у системі: {list.Count}   ·   Колоній: {mp90.ColonizedSiblingCount}   ·   Клікніть по планеті, щоб перейти або відправити ракету",
                            $"Planets in system: {list.Count}   ·   Colonies: {mp90.ColonizedSiblingCount}   ·   Click any planet to travel or launch colonists")
                    : Loc.T($"Планет у системі: {list.Count}   ·   Придатних для життя (✦): {habTotal}",
                            $"Planets in system: {list.Count}   ·   Habitable worlds (✦): {habTotal}"), _galSub);

            // Top-left navigation buttons (clean text, zero missing glyphs)
            if (_inGameMap90)
            {
                if (GUI.Button(new Rect(28f, 28f, 224f, 36f), Loc.T("←  Повернутися на планету", "←  Return to Planet"), _btnSecondary))
                {
                    GUI.color = oldGui; GUI.matrix = keep;
                    CloseInGamePlanetaryMap90();
                    return;
                }
            }
            else
            {
                if (GUI.Button(new Rect(28f, 28f, 160f, 36f), Loc.T("←  Галактика", "←  Galaxy"), _btnSecondary))
                {
                    GUI.color = oldGui; GUI.matrix = keep;
                    GoGalaxy();
                    return;
                }
                if (GUI.Button(new Rect(198f, 28f, 168f, 36f), Loc.T("Нова система", "New System"), _btnSecondary))
                {
                    GUI.color = oldGui; GUI.matrix = keep;
                    GoSolarSystem(true);
                    return;
                }
            }

            if (_sysPlanet >= 0 && _sysPlanet < list.Count)
            {
                var sp = list[_sysPlanet];
                float pw = Mathf.Min(840f, sw - 48f), ph = 178f;
                var r = new Rect((sw - pw) * 0.5f, sh - ph - 24f, pw, ph);
                DrawGlassCard(r, _phaseFade);
                // Royal 1px gold frame + glowing top-center flare (matching reference card!)
                Color gEdge = new Color(0.90f, 0.74f, 0.38f, 0.65f * _phaseFade);
                Fill(new Rect(r.x, r.y, r.width, 1.5f), gEdge);
                Fill(new Rect(r.x, r.yMax - 1.5f, r.width, 1.5f), gEdge);
                Fill(new Rect(r.x, r.y, 1.5f, r.height), gEdge);
                Fill(new Rect(r.xMax - 1.5f, r.y, 1.5f, r.height), gEdge);
                if (_dot != null)
                {
                    GUI.color = new Color(1.0f, 0.85f, 0.46f, 0.52f * _phaseFade);
                    GUI.DrawTexture(new Rect(r.x + pw * 0.5f - 130f, r.y - 12f, 260f, 24f), _dot);
                    GUI.color = new Color(1f, 1f, 1f, _phaseFade);
                }

                // Crisp 3D-lit planet globe preview on the left (larger 82x82 with halo & rings!)
                float ox = r.x + 68f, oy = r.y + ph * 0.5f;
                if (_dot != null)
                {
                    GUI.color = new Color(sp.ColorMain.r, sp.ColorMain.g, sp.ColorMain.b, 0.34f * _phaseFade);
                    GUI.DrawTexture(new Rect(ox - 58f, oy - 58f, 116f, 116f), _dot);
                }
                if (sp.HasRings && _saturnRingTex != null)
                {
                    GUI.color = new Color(sp.RingColor.r, sp.RingColor.g, sp.RingColor.b, 0.82f * _phaseFade);
                    GUI.DrawTextureWithTexCoords(new Rect(ox - 64f, oy - 20f, 128f, 20f), _saturnRingTex, new Rect(0f, 0.5f, 1f, 0.5f));
                }
                if (_sphereTex != null)
                {
                    Color pc = Color.Lerp(sp.ColorMain, sp.ColorAccent, 0.2f);
                    pc.a = _phaseFade;
                    GUI.color = pc;
                    GUI.DrawTexture(new Rect(ox - 40f, oy - 40f, 80f, 80f), _sphereTex);
                }
                if (sp.HasRings && _saturnRingTex != null)
                {
                    GUI.color = new Color(sp.RingColor.r, sp.RingColor.g, sp.RingColor.b, 0.92f * _phaseFade);
                    GUI.DrawTextureWithTexCoords(new Rect(ox - 64f, oy, 128f, 20f), _saturnRingTex, new Rect(0f, 0f, 1f, 0.5f));
                }
                GUI.color = new Color(1f, 1f, 1f, _phaseFade);

                float tx = r.x + 134f, tw = pw - 154f;
                GUI.Label(new Rect(tx, r.y + 14f, tw - 260f, 34f), sp.Name, _cardTitle);
                // Stage 91 (report 115024): clean uncluttered card without overlapping bottom landscape banner!

                // Status & Moons pill badges
                string kindTxt = Loc.T(Universe30.KindLabelUa(sp.Kind), Universe30.KindLabelEn(sp.Kind));
                string moonTxt = Loc.T("Супутників: ", "Moons: ") + (VillageLife.Rocketry.MultiPlanetManager90.IsLandable(sp) ? sp.Moons : 0);
                DrawPillBadge(new Rect(r.xMax - 256f, r.y + 18f, 128f, 26f), moonTxt, _phaseFade);
                DrawPillBadge(new Rect(r.xMax - 120f, r.y + 18f, 98f, 26f),
                    sp.Habitable ? Loc.T("✦ Придатна", "✦ Habitable") : Loc.T("Непридатна", "Harsh"), _phaseFade);

                if (_inGameMap90 && mp90 != null)
                {
                    var rec = mp90.GetRecord(_sysPlanet);
                    bool isHome = _sysPlanet == mp90.HomePlanetIndex;
                    bool isHere = _sysPlanet == mp90.CurrentPlanetIndex;
                    bool landable = VillageLife.Rocketry.MultiPlanetManager90.IsLandable(sp);
                    int terraPct = rec != null ? Mathf.RoundToInt(rec.Terraforming01 * 100f) : (isHome ? 100 : 0);
                    int pop = rec != null ? rec.CachedPopulation : 0;
                    int pending = rec != null ? rec.PendingColonists.Count : 0;

                    string statusTxt = isHome
                        ? Loc.T("★ Рідна планета", "★ Home Planet")
                        : pending > 0
                            ? Loc.T($"🚀 Летять {pending} жителів!", $"🚀 {pending} colonists en route!")
                            : (rec != null && rec.Colonized)
                                ? Loc.T($"Колонія · {pop} мешк. · Тераформинг {terraPct}%", $"Colony · {pop} pop · Terraforming {terraPct}%")
                                : landable
                                    ? Loc.T("Неосвоєна · Тераформинг 0% (потрібна ракета з Космодрому)", "Uncolonized · 0% Terraforming (launch rocket from Spaceport)")
                                    : Loc.T("Газовий / крижаний гігант — висадка неможлива.", "Gas / Ice giant — cannot land here.");

                    GUI.Label(new Rect(tx, r.y + 50f, tw, 24f), kindTxt + "  ·  " + statusTxt, _cardBody);
                    if (!string.IsNullOrEmpty(_mapStatus90))
                        GUI.Label(new Rect(tx, r.y + 74f, tw, 26f), _mapStatus90, _pSmall31);

                    if (landable)
                    {
                        string goLbl = isHere
                            ? Loc.T("На поверхню  →", "To Surface  →")
                            : pending > 0
                                ? Loc.T("Зустріти ракету  →", "Meet Rocket  →")
                                : Loc.T("Перейти на планету  →", "Travel Here  →");
                        if (GUI.Button(new Rect(r.xMax - 272f, r.yMax - 50f, 252f, 38f), goLbl, _btnPrimary))
                        {
                            GUI.color = oldGui; GUI.matrix = keep;
                            CloseInGamePlanetaryMap90();
                            if (!isHere) mp90.SwitchToPlanet(_sysPlanet);
                            return;
                        }
                        // Stage 90 (report 122810): clean, non-clipped Moon buttons with zero broken unicode glyphs!
                        if (isHome)
                        {
                            int moons = mp90.HomeMoonCount90;
                            float mx = r.xMax - 282f;
                            string[] roman = { "I", "II", "III" };
                            for (int mi = moons - 1; mi >= 0; mi--)
                            {
                                int mIdx = VillageLife.Rocketry.MultiPlanetManager90.MoonIndexBase + mi;
                                string mName = Loc.T("Місяць ", "Moon ") + roman[Mathf.Clamp(mi, 0, 2)];
                                float mw = 108f;
                                mx -= mw + 6f;
                                if (GUI.Button(new Rect(mx, r.yMax - 50f, mw, 38f), mName, _btnSecondary))
                                {
                                    GUI.color = oldGui; GUI.matrix = keep;
                                    CloseInGamePlanetaryMap90();
                                    mp90.SwitchToPlanet(mIdx);
                                    return;
                                }
                            }
                        }
                    }
                    else
                    {
                        GUI.Label(new Rect(tx, r.yMax - 40f, tw, 24f),
                            Loc.T("Оберіть кам'янисту планету системи, щоб висадити жителів і почати тераформинг.",
                                  "Pick a rocky planet in the system to land real colonists and begin terraforming."), _pSmall31);
                    }
                }
                else
                {
                    float totalTemp = star.TempShift + sp.Profile.TempOffset;
                    string desc = sp.Habitable
                        ? kindTxt + "  ·  " + Loc.T("Клімат орбіти: ", "Orbital climate: ") + (totalTemp >= 0 ? "+" : "") + totalTemp.ToString("0") + " °C"
                        : kindTxt + "  ·  " + Loc.T("Оглядова планета системи — занадто екстремальна для зародження життя.",
                                                     "System neighbor — too extreme for life to emerge.");
                    GUI.Label(new Rect(tx, r.y + 52f, tw, 40f), desc, _cardBody);

                    if (sp.Habitable)
                    {
                        if (GUI.Button(new Rect(r.xMax - 278f, r.yMax - 52f, 256f, 38f),
                            Loc.T("Обрати планету  →", "Select Planet  →"), _btnPrimary))
                        {
                            GUI.color = oldGui; GUI.matrix = keep;
                            GoPlanetFromSystem();
                            return;
                        }
                    }
                    else
                    {
                        GUI.Label(new Rect(tx, r.yMax - 40f, tw, 24f),
                            Loc.T("Оберіть одну з планет із міткою ✦, щоб створити на ній світ.",
                                  "Select one of the worlds marked with ✦ to begin life there."), _pSmall31);
                    }
                }
            }

            GUI.color = oldGui;
            GUI.matrix = keep;
        }

        // ------------------------------------------------------------------ Phase 3: Planet Genesis & Optional Customizer

        static readonly List<KeyValuePair<Biome, float>> Shares31 = new List<KeyValuePair<Biome, float>>();
        static float Water31, Land31;
        static readonly Color WaterColor31 = new Color(0.20f, 0.44f, 0.76f);

        void DrawPlanet(float w, float h)
        {
            if (_planetFlash > 0.005f)
                Fill(new Rect(0, 0, w, h), new Color(1f, 0.96f, 0.86f, _planetFlash * _planetFlash * 0.75f));

            var keep = GUI.matrix;
            float k = Mathf.Clamp(h / 1080f, 0.75f, 2f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
            w /= k;
            h /= k;

            // Sleek, compact bottom Planet bar (Moons moved into Customizer so the 3D planet breathes freely!)
            float pw = Mathf.Min(920f, w - 40f), ph = 186f;
            var r = new Rect((w - pw) * 0.5f, h - ph - 22f, pw, ph);
            DrawGlassCard(r, _phaseFade);

            var oldGui = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, _phaseFade);

            float x = r.x + 24f, y = r.y + 12f, iw = pw - 48f;
            string pHeading = string.IsNullOrEmpty(_planetName)
                ? Loc.T("Ваша планета", "Your Planet")
                : _planetName;
            GUI.Label(new Rect(x, y, iw * 0.48f, 34f), pHeading, _pTitle31);

            string rightInfo = "✦  " + Loc.Tr(Universe30.Current.Name) + "   ·   " + Loc.T("Супутників: ", "Moons: ") + Mathf.Max(1, _moons);
            GUI.Label(new Rect(x + iw * 0.36f, y + 2f, iw * 0.64f, 30f), rightInfo, _pStar31);
            y += 38f;

            // Biome distribution bar with crisp inner sheen
            var bar = new Rect(x, y, iw, 12f);
            Fill(bar, new Color(0.08f, 0.10f, 0.15f, 1f));
            float bx = bar.x;
            if (Water31 > 0f) { float ww = bar.width * Water31; Fill(new Rect(bx, bar.y, ww, bar.height), WaterColor31); bx += ww; }
            for (int i = 0; i < Shares31.Count; i++)
            {
                float sw = bar.width * Shares31[i].Value;
                if (sw <= 0f) continue;
                Fill(new Rect(bx, bar.y, Mathf.Min(sw, bar.xMax - bx), bar.height), BiomeInfo.GetColor(Shares31[i].Key));
                bx += sw;
            }
            Fill(new Rect(bar.x, bar.y, bar.width, 2f), new Color(1f, 1f, 1f, 0.18f));
            y += 18f;

            // Legend (one clean line)
            float lx = x;
            for (int i = -1; i < Shares31.Count; i++)
            {
                string name = Loc.Tr(i < 0 ? "Вода" : BiomeInfo.GetName(Shares31[i].Key));
                float share = i < 0 ? Water31 : Shares31[i].Value;
                if (share <= 0f) continue;
                string text = name + " " + Mathf.Max(1, Mathf.RoundToInt(share * 100f)) + "%";
                float tw = _pSmall31.CalcSize(new GUIContent(text)).x;
                if (lx + 14f + tw > x + iw) break;
                Fill(new Rect(lx, y + 5f, 9f, 9f), i < 0 ? WaterColor31 : BiomeInfo.GetColor(Shares31[i].Key));
                GUI.Label(new Rect(lx + 13f, y, tw + 4f, 20f), text, _pSmall31);
                lx += 13f + tw + 16f;
            }

            // Action row (clean, balanced, zero missing glyphs)
            float by = r.yMax - 54f;
            if (GUI.Button(new Rect(x, by, 178f, 38f), Loc.T("←  Сонячна система", "←  Solar System"), _btnSecondary))
            {
                PlayCosmic(_clipTick, 0.42f);
                GoSolarSystem(false);
            }
            else if (GUI.Button(new Rect(x + 188f, by, 160f, 38f), Loc.T("Інший рельєф", "Reroll Terrain"), _btnSecondary))
            {
                _planetFlash = 0.46f;
                PlayCosmic(_clipWhoosh, 0.48f);
                NewPlanet();
            }
            else if (GUI.Button(new Rect(x + 358f, by, 210f, 38f),
                _customOpen ? Loc.T("Сховати налаштування", "Hide Customizer")
                            : Loc.T("Налаштувати планету", "Customize Planet"),
                _customOpen ? _btnSegOn : _btnSecondary))
            {
                _customOpen = !_customOpen;
                PlayCosmic(_clipTick, 0.45f);
            }
            else if (GUI.Button(new Rect(r.xMax - 24f - 246f, by, 246f, 38f), Loc.T("Почати життя  →", "Begin Life  →"), _btnPrimary))
            {
                if (_customDirty) NewPlanetWithSeed(_seed);
                Finish();
            }

            // Optional collapsible right-side Planet Customizer drawer
            if (_customOpen) DrawPlanetCustomizer(w, h, r.y - 16f);

            GUI.color = oldGui;
            GUI.matrix = keep;
        }

        void DrawPlanetCustomizer(float w, float h, float maxBottomY)
        {
            float cw = 356f, ch = 610f;
            float cx = w - cw - 24f;
            float cy = Mathf.Max(20f, Mathf.Min((maxBottomY - ch) * 0.5f, maxBottomY - ch));
            var cr = new Rect(cx, cy, cw, ch);
            DrawGlassCard(cr, _phaseFade);

            float x = cr.x + 18f, y = cr.y + 14f, iw = cw - 36f;
            GUI.Label(new Rect(x, y, iw, 30f), Loc.T("Налаштування планети", "Planet Customizer"), _cardTitle);
            y += 38f;

            // Moons selector (moved cleanly inside Planet Customizer, minimum 1)
            GUI.Label(new Rect(x, y + 4f, 110f, 24f), Loc.T("Супутники", "Moons"), _pText31);
            if (_moons < 1) _moons = 1;
            float mbw = (iw - 116f - 12f) / 3f;
            for (int m = 1; m <= 3; m++)
            {
                bool on = _moons == m;
                if (GUI.Button(new Rect(x + 116f + (m - 1) * (mbw + 6f), y, mbw, 28f), m.ToString(), on ? _btnSegOn : _btnSeg))
                {
                    _moons = m;
                    Universe30.Set(_root.World.Settings, _star, _moons);
                    PlayCosmic(_clipTick, 0.42f);
                }
            }
            y += 38f;

            // 5 Tuned Quick Presets (with real MoistureBias so Desert is truly golden desert!)
            GUI.Label(new Rect(x, y, iw, 20f), Loc.T("Швидкі пресети", "Quick Presets"), _pSmall31);
            y += 22f;
            float bw3 = (iw - 12f) / 3f;
            if (GUI.Button(new Rect(x, y, bw3, 28f), Loc.T("Земля", "Earth"), _btnSeg))
                ApplyPreset(new Universe30.PlanetProfile86 { SeaLevelBias = 0.08f, ContinentFrequency = 1.5f, LandHeight = 22f, TempOffset = 0f, MoistureBias = 0f, SeasonalAmplitude = 12f });
            if (GUI.Button(new Rect(x + bw3 + 6f, y, bw3, 28f), Loc.T("Архіпелаг", "Islands"), _btnSeg))
                ApplyPreset(new Universe30.PlanetProfile86 { SeaLevelBias = 0.24f, ContinentFrequency = 2.6f, LandHeight = 16f, TempOffset = 4f, MoistureBias = 0.08f, SeasonalAmplitude = 7f });
            if (GUI.Button(new Rect(x + (bw3 + 6f) * 2f, y, bw3, 28f), Loc.T("Пангея", "Pangaea"), _btnSeg))
                ApplyPreset(new Universe30.PlanetProfile86 { SeaLevelBias = -0.10f, ContinentFrequency = 0.85f, LandHeight = 28f, TempOffset = 1f, MoistureBias = -0.04f, SeasonalAmplitude = 14f });
            y += 34f;
            float bw2 = (iw - 6f) * 0.5f;
            if (GUI.Button(new Rect(x, y, bw2, 28f), Loc.T("Льодовик", "Glacier"), _btnSeg))
                ApplyPreset(new Universe30.PlanetProfile86 { SeaLevelBias = 0.04f, ContinentFrequency = 1.35f, LandHeight = 26f, TempOffset = -26f, MoistureBias = 0.05f, SeasonalAmplitude = 16f });
            if (GUI.Button(new Rect(x + bw2 + 6f, y, bw2, 28f), Loc.T("Пустеля", "Desert"), _btnSeg))
                ApplyPreset(new Universe30.PlanetProfile86 { SeaLevelBias = -0.18f, ContinentFrequency = 1.25f, LandHeight = 20f, TempOffset = 16f, MoistureBias = -0.40f, SeasonalAmplitude = 9f });
            y += 38f;

            Fill(new Rect(x, y, iw, 1f), new Color(0.86f, 0.70f, 0.38f, 0.28f));
            y += 10f;

            // 6 Custom Sliders (including Moisture / Aridity!)
            _editProfile.SeaLevelBias = CustomSlider(x, ref y, iw,
                Loc.T("Рівень океану", "Ocean Level"),
                Mathf.RoundToInt(Mathf.InverseLerp(-0.22f, 0.32f, _editProfile.SeaLevelBias) * 100f) + "%",
                _editProfile.SeaLevelBias, -0.22f, 0.32f);

            _editProfile.ContinentFrequency = CustomSlider(x, ref y, iw,
                Loc.T("Дрібність континентів", "Continent Split"),
                _editProfile.ContinentFrequency.ToString("0.0") + "x",
                _editProfile.ContinentFrequency, 0.75f, 3.00f);

            _editProfile.LandHeight = CustomSlider(x, ref y, iw,
                Loc.T("Висота гір", "Mountain Height"),
                Mathf.RoundToInt(_editProfile.LandHeight) + " m",
                _editProfile.LandHeight, 10f, 36f);

            _editProfile.TempOffset = CustomSlider(x, ref y, iw,
                Loc.T("Зсув температури", "Temperature Shift"),
                (_editProfile.TempOffset >= 0f ? "+" : "") + _editProfile.TempOffset.ToString("0") + " °C",
                _editProfile.TempOffset, -30f, 22f);

            _editProfile.MoistureBias = CustomSlider(x, ref y, iw,
                Loc.T("Вологість / Сухість", "Moisture / Aridity"),
                (_editProfile.MoistureBias >= 0f ? "+" : "") + Mathf.RoundToInt(_editProfile.MoistureBias * 100f) + "%",
                _editProfile.MoistureBias, -0.50f, 0.38f);

            _editProfile.SeasonalAmplitude = CustomSlider(x, ref y, iw,
                Loc.T("Суворість сезонів", "Seasonal Swing"),
                "±" + _editProfile.SeasonalAmplitude.ToString("0") + " °C",
                _editProfile.SeasonalAmplitude, 4f, 22f);

            float ay = cr.yMax - 50f;
            if (GUI.Button(new Rect(x, ay, 100f, 36f), Loc.T("Скинути", "Reset"), _btnSecondary))
            {
                var def = (_sysPlanet >= 0 && _sysPlanet < Universe30.SystemPlanets.Count)
                    ? Universe30.SystemPlanets[_sysPlanet].Profile
                    : Universe30.PlanetProfile86.Default;
                ApplyPreset(def);
            }
            if (GUI.Button(new Rect(x + 108f, ay, iw - 108f, 36f),
                _customDirty ? Loc.T("Застосувати  ✦", "Apply Changes  ✦") : Loc.T("Оновити 3D", "Rebuild 3D"),
                _customDirty ? _btnPrimary : _btnSecondary))
            {
                _planetFlash = 0.38f;
                PlayCosmic(_clipWhoosh, 0.45f);
                NewPlanetWithSeed(_seed);
            }
        }

        void ApplyPreset(Universe30.PlanetProfile86 p)
        {
            _editProfile = p;
            _planetFlash = 0.40f;
            PlayCosmic(_clipWhoosh, 0.45f);
            NewPlanetWithSeed(_seed);
        }

        float CustomSlider(float x, ref float y, float w, string label, string valText, float val, float min, float max)
        {
            GUI.Label(new Rect(x, y, w * 0.68f, 19f), label, _pSmall31);
            GUI.Label(new Rect(x + w * 0.65f, y, w * 0.35f, 19f), valText, _badgeStyle);
            y += 20f;
            float next = GUI.HorizontalSlider(new Rect(x, y, w, 18f), val, min, max);
            if (Mathf.Abs(next - val) > 0.0005f) _customDirty = true;
            y += 26f;
            return next;
        }

        static readonly Dictionary<int, Texture2D> _biomeBannerCache91 = new Dictionary<int, Texture2D>();

        void DrawBiomeBanner91(Rect rect, Universe30.PlanetKind kind, float terra01, float alpha)
        {
            int bucket = (terra01 >= 0.75f) ? 0
                       : (kind == Universe30.PlanetKind.Molten) ? 1
                       : (kind == Universe30.PlanetKind.Tundra) ? 2
                       : (kind == Universe30.PlanetKind.GasGiant || kind == Universe30.PlanetKind.IceGiant) ? 3
                       : 4; // Arid / Martian
            if (!_biomeBannerCache91.TryGetValue(bucket, out var tex) || tex == null)
            {
                const int W = 256, H = 64;
                tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                Color skyTop, skyBot, mtnFar, mtnNear, ground, accent;
                switch (bucket)
                {
                    case 0: // Lush valley + misty mountains + winding blue river
                        skyTop = new Color(0.08f, 0.14f, 0.24f); skyBot = new Color(0.24f, 0.38f, 0.48f);
                        mtnFar = new Color(0.16f, 0.26f, 0.34f); mtnNear = new Color(0.12f, 0.22f, 0.18f);
                        ground = new Color(0.18f, 0.34f, 0.14f); accent = new Color(0.24f, 0.56f, 0.78f);
                        break;
                    case 1: // Volcanic obsidian peaks + glowing lava river
                        skyTop = new Color(0.12f, 0.05f, 0.05f); skyBot = new Color(0.42f, 0.14f, 0.06f);
                        mtnFar = new Color(0.22f, 0.09f, 0.07f); mtnNear = new Color(0.14f, 0.08f, 0.08f);
                        ground = new Color(0.10f, 0.07f, 0.07f); accent = new Color(0.98f, 0.42f, 0.10f);
                        break;
                    case 2: // Frozen icy peaks + glacial valley
                        skyTop = new Color(0.06f, 0.12f, 0.22f); skyBot = new Color(0.32f, 0.48f, 0.64f);
                        mtnFar = new Color(0.46f, 0.60f, 0.74f); mtnNear = new Color(0.68f, 0.78f, 0.88f);
                        ground = new Color(0.54f, 0.68f, 0.80f); accent = new Color(0.24f, 0.52f, 0.74f);
                        break;
                    case 3: // Swirling atmospheric gas bands
                        skyTop = new Color(0.12f, 0.09f, 0.16f); skyBot = new Color(0.56f, 0.38f, 0.22f);
                        mtnFar = new Color(0.44f, 0.28f, 0.18f); mtnNear = new Color(0.66f, 0.48f, 0.30f);
                        ground = new Color(0.32f, 0.20f, 0.14f); accent = new Color(0.84f, 0.68f, 0.44f);
                        break;
                    default: // Red Martian canyons & dusty mesas
                        skyTop = new Color(0.14f, 0.08f, 0.10f); skyBot = new Color(0.54f, 0.28f, 0.18f);
                        mtnFar = new Color(0.42f, 0.20f, 0.14f); mtnNear = new Color(0.32f, 0.15f, 0.10f);
                        ground = new Color(0.48f, 0.24f, 0.15f); accent = new Color(0.68f, 0.40f, 0.24f);
                        break;
                }
                for (int y = 0; y < H; y++)
                {
                    float v = y / (float)(H - 1);
                    for (int x = 0; x < W; x++)
                    {
                        float u = x / (float)(W - 1);
                        Color c = Color.Lerp(skyBot, skyTop, v);
                        if (bucket == 3)
                        {
                            float swirl = 0.5f + 0.5f * Mathf.Sin(v * 18f + Mathf.Sin(u * 10f) * 1.4f);
                            c = Color.Lerp(mtnFar, Color.Lerp(mtnNear, accent, swirl * 0.5f), swirl);
                        }
                        else
                        {
                            float hFar = 0.42f + 0.20f * Mathf.Sin(u * 9.5f + 0.4f) + 0.11f * Mathf.Sin(u * 23f);
                            float hNear = 0.28f + 0.14f * Mathf.Sin(u * 13.0f + 2.1f) + 0.06f * Mathf.Sin(u * 31f);
                            if (v < hFar) c = Color.Lerp(mtnFar, skyBot, Mathf.Clamp01((hFar - v) * 0.6f));
                            if (v < hNear) c = mtnNear;
                            if (v < 0.22f)
                            {
                                float riverCx = 0.52f + 0.14f * Mathf.Sin(v * 26f);
                                float riverDist = Mathf.Abs(u - riverCx);
                                float riverW = 0.015f + (0.22f - v) * 0.28f;
                                c = riverDist < riverW ? accent : Color.Lerp(ground, mtnNear, v / 0.22f);
                            }
                        }
                        // Soft dark vignette fade on left/right edges so it blends seamlessly into the card
                        float edgeFade = Mathf.Clamp01(Mathf.Min(u * 6f, (1f - u) * 6f));
                        c.a = edgeFade * 0.92f;
                        tex.SetPixel(x, y, c);
                    }
                }
                tex.Apply();
                _biomeBannerCache91[bucket] = tex;
            }
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(rect, tex);
            GUI.color = old;
        }
    }
}
