using System.Collections;
using UnityEngine;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Settlements;

namespace VillageLife.Audio
{
    /// <summary>
    /// Owns all game audio. Every clip is synthesized at startup by <see cref="ProceduralAudio"/>.
    /// Ambient beds (wind, birds, crickets, rain, campfire) are mixed every frame from the camera state;
    /// a calm chord pad crossfades chord by chord (day set / night set); one-shots come from a small pool of
    /// 3D sources with per-sound rate limits. No allocations per frame.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public enum Sfx { Chop, Hammer, Gather, Splash, Chime, Thunder, Birth, Death, UiClick,
            // Stage 19
            Dig, Stone, Whoosh, Crackle,
            // Stage 74 (report 004651): real crackling firework explosion boom
            Firework,
            // Stage 82: crisp firearm gunshot (replaces reused Firework sound)
            Gunshot,
            // Stage 88: Era musical instruments (Flute, Drum, Lute, Violin)
            MusicFlute, MusicDrum, MusicLute, MusicViolin }

        public static AudioManager Instance { get; private set; }

        const string VolumeKey = "VL_Volume";
        const string MusicKey = "VL_Music";
        const string MusicVolKey = "VL_MusicVol";
        const string SfxVolKey = "VL_SfxVol";
        const string AmbienceVolKey = "VL_AmbienceVol";
        const int Seed = 91373;
        const int PoolSize3D = 16;
        const int PoolSize2D = 4;
        const float MaxSfxDistance = 90f;
        const float FireRange = 40f;
        const float MusicLevel = 0.25f;
        const float CustomMusicLevel70 = 0.15f;   // Stage 70: gentle, atmospheric music volume that blends with ambience & SFX
        const float WorkSoundsPerSecond = 6f;
        const float AmbientSharpness = 1.5f;

        static readonly float[] SfxGain = { 0.8f, 0.7f, 0.5f, 0.65f, 0.9f, 1f, 0.7f, 0.6f, 0.5f, 0.75f, 0.7f, 0.8f, 0.65f, 0.95f, 0.88f, 0.52f, 0.50f, 0.55f, 0.50f };
        static readonly float[] SfxMinInterval = { 0.05f, 0.05f, 0.08f, 0.2f, 0.08f, 0.15f, 0.15f, 0.15f, 0.03f, 0.25f, 0.12f, 0.5f, 0.3f, 0.12f, 0.05f, 1.8f, 1.6f, 1.8f, 1.8f };

        PlanetCamera _camera;
        Transform _camTransform;
        World.DayNightCycle _dayNight;
        SettlementManager _settlements;

        AudioSource _wind, _birds, _crickets, _rain, _fire, _cosmic54;
        float _vWind, _vBirds, _vCrickets, _vRain, _vFire, _vCosmic54;
        AudioSource _musicA, _musicB;
        bool _musicFrontIsA = true;
        float _vMusic;
        int _chordIndex = -1;

        readonly AudioSource[] _pool3D = new AudioSource[PoolSize3D];
        readonly AudioSource[] _pool2D = new AudioSource[PoolSize2D];
        int _next3D, _next2D;

        readonly AudioClip[] _sfx = new AudioClip[SfxGain.Length];
        readonly AudioClip[] _ambient = new AudioClip[5];
        readonly AudioClip[] _music = new AudioClip[ProceduralAudio.ChordCount * 2];   // [0..3] day, [4..7] night
        AudioClip[] _bgmPlanet70, _bgmHeaven70, _bgmHell70;
        bool _hasCustomBgm70;
        int _bgmRealm70 = -1;
        int _bgmTrackIdx70 = -1;
        float _bgmFadeA70, _bgmFadeB70;
        readonly float[] _lastPlay = new float[SfxGain.Length];

        float _workTokens = WorkSoundsPerSecond;
        float _workTokenTime;
        float _queryTimer;
        bool _raining;
        float _fireProximity;
        bool _ready;

        float _master = 0.8f;
        float _musicVol = 1f;
        float _sfxVol = 1f;
        float _ambienceVol = 1f;
        bool _musicOn = true;

        /// <summary>Global volume 0..1 (drives AudioListener.volume). Persisted in PlayerPrefs "VL_Volume".</summary>
        public float MasterVolume
        {
            get => _master;
            set
            {
                _master = Mathf.Clamp01(value);
                AudioListener.volume = _master;
                PlayerPrefs.SetFloat(VolumeKey, _master);
            }
        }

        /// <summary>Music volume 0..1. Persisted in PlayerPrefs "VL_MusicVol".</summary>
        public float MusicVolume
        {
            get => _musicVol;
            set
            {
                _musicVol = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MusicVolKey, _musicVol);
            }
        }

        /// <summary>SFX &amp; UI volume 0..1. Persisted in PlayerPrefs "VL_SfxVol".</summary>
        public float SfxVolume
        {
            get => _sfxVol;
            set
            {
                _sfxVol = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(SfxVolKey, _sfxVol);
            }
        }

        /// <summary>Ambient environment volume 0..1 (wind, birds, rain, fire). Persisted in PlayerPrefs "VL_AmbienceVol".</summary>
        public float AmbienceVolume
        {
            get => _ambienceVol;
            set
            {
                _ambienceVol = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(AmbienceVolKey, _ambienceVol);
            }
        }

        /// <summary>Background music on/off (fades). Persisted in PlayerPrefs "VL_Music".</summary>
        public bool MusicOn
        {
            get => _musicOn;
            set
            {
                _musicOn = value;
                PlayerPrefs.SetInt(MusicKey, value ? 1 : 0);
            }
        }

        public bool IsReady => _ready;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        public void Init(PlanetCamera camera, World.DayNightCycle dayNight, SettlementManager settlements)
        {
            if (_ready) return;
            if (Instance == null) Instance = this;
            if (Instance != this) return;   // duplicate component (destroyed in Awake)
            _camera = camera;
            _camTransform = camera != null ? camera.transform : null;
            _dayNight = dayNight;
            _settlements = settlements;

            EnsureListener();
            _master = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 0.8f));
            _musicVol = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolKey, 1f));
            _sfxVol = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolKey, 1f));
            _ambienceVol = Mathf.Clamp01(PlayerPrefs.GetFloat(AmbienceVolKey, 1f));
            _musicOn = PlayerPrefs.GetInt(MusicKey, 1) == 1;
            AudioListener.volume = _master;

            float t0 = Time.realtimeSinceStartup;
            _sfx[(int)Sfx.Chop] = ProceduralAudio.Chop(Seed + 1);
            _sfx[(int)Sfx.Hammer] = ProceduralAudio.Hammer(Seed + 2);
            _sfx[(int)Sfx.Gather] = ProceduralAudio.Gather(Seed + 3);
            _sfx[(int)Sfx.Splash] = ProceduralAudio.Splash(Seed + 4);
            _sfx[(int)Sfx.Chime] = ProceduralAudio.Chime(Seed + 5);
            _sfx[(int)Sfx.Thunder] = ProceduralAudio.Thunder(Seed + 6);
            _sfx[(int)Sfx.Birth] = ProceduralAudio.Birth(Seed + 7);
            _sfx[(int)Sfx.Death] = ProceduralAudio.Death(Seed + 8);
            _sfx[(int)Sfx.UiClick] = ProceduralAudio.UiClick(Seed + 9);
            _sfx[(int)Sfx.Dig] = ProceduralAudio.Dig(Seed + 10);         // Stage 19
            _sfx[(int)Sfx.Stone] = ProceduralAudio.StoneKnock(Seed + 11);
            _sfx[(int)Sfx.Whoosh] = ProceduralAudio.Whoosh(Seed + 12);
            _sfx[(int)Sfx.Crackle] = ProceduralAudio.Crackle(Seed + 13);
            _sfx[(int)Sfx.Firework] = ProceduralAudio.Firework(Seed + 14);
            _sfx[(int)Sfx.Gunshot] = ProceduralAudio.Gunshot(Seed + 15);
            _sfx[(int)Sfx.MusicFlute] = ProceduralAudio.MusicFlute88(Seed + 881);
            _sfx[(int)Sfx.MusicDrum] = ProceduralAudio.MusicDrum88(Seed + 882);
            _sfx[(int)Sfx.MusicLute] = ProceduralAudio.MusicLute88(Seed + 883);
            _sfx[(int)Sfx.MusicViolin] = ProceduralAudio.MusicViolin88(Seed + 884);

            _ambient[0] = ProceduralAudio.Wind(Seed + 20);
            _ambient[1] = ProceduralAudio.Birds(Seed + 21);
            _ambient[2] = ProceduralAudio.Crickets(Seed + 22);
            _ambient[3] = ProceduralAudio.Rain(Seed + 23);
            _ambient[4] = ProceduralAudio.Fire(Seed + 24);

            _wind = MakeLoopSource("Amb_Wind", _ambient[0]);
            _birds = MakeLoopSource("Amb_Birds", _ambient[1]);
            _crickets = MakeLoopSource("Amb_Crickets", _ambient[2]);
            _rain = MakeLoopSource("Amb_Rain", _ambient[3]);
            _fire = MakeLoopSource("Amb_Fire", _ambient[4]);
            _cosmic54 = MakeLoopSource("Amb_Cosmic54", ProceduralAudio.CosmicAmbience54(Seed + 54));

            _musicA = MakeSource("Music_A", false, 0f);
            _musicB = MakeSource("Music_B", false, 0f);
            _musicA.priority = _musicB.priority = 32;

            // Stage 70: Load realm-specific background music tracks from Resources/Music
            LoadCustomMusic70();

            for (int i = 0; i < PoolSize3D; i++)
            {
                var s = MakeSource("Sfx3D_" + i, false, 1f);
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 4f;
                s.maxDistance = 70f;
                _pool3D[i] = s;
            }
            for (int i = 0; i < PoolSize2D; i++) _pool2D[i] = MakeSource("Sfx2D_" + i, false, 0f);

            for (int i = 0; i < _lastPlay.Length; i++) _lastPlay[i] = -10f;
            _workTokenTime = Time.unscaledTime;
            _ready = true;
            Debug.Log("[VillageLife] Procedural audio synthesized in " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0") + " ms");
            if (!_hasCustomBgm70) StartCoroutine(BuildMusic());
        }

        /// <summary>Chord pads are heavier to synthesize: one per frame so startup does not hitch.</summary>
        IEnumerator BuildMusic()
        {
            for (int i = 0; i < ProceduralAudio.ChordCount; i++)
            {
                _music[i] = ProceduralAudio.MusicChord(i, false, Seed + 40);
                yield return null;
                _music[ProceduralAudio.ChordCount + i] = ProceduralAudio.MusicChord(i, true, Seed + 40);
                yield return null;
            }
        }

        void EnsureListener()
        {
            GameObject host = _camera != null ? _camera.gameObject : null;
            if (host == null)
            {
                var main = UnityEngine.Camera.main;
                if (main != null) host = main.gameObject;
            }
            if (host == null) return;
            if (host.GetComponent<AudioListener>() != null) return;
            // Exactly one listener must be active: disable others (e.g. a scene camera that is not Camera.main).
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) l.enabled = false;
            host.AddComponent<AudioListener>();
        }

        AudioSource MakeSource(string sourceName, bool loop, float spatialBlend)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = spatialBlend;
            s.dopplerLevel = 0f;
            s.volume = 0f;
            s.pitch = 1f;
            return s;
        }

        AudioSource MakeLoopSource(string sourceName, AudioClip clip)
        {
            var s = MakeSource(sourceName, true, 0f);
            s.clip = clip;
            s.priority = 64;
            s.Play();
            // Desynchronize loops so their seams never line up.
            if (clip != null && clip.samples > 0) s.timeSamples = Random.Range(0, clip.samples);
            return s;
        }

        // ================= public one-shot API =================

        /// <summary>Plays a positional one-shot. No-op without an AudioManager, or when the point is farther
        /// than 90 units from the camera (Chime and Thunder, being god-power feedback, fall back to a quieter 2D
        /// play instead of being dropped).</summary>
        public static void PlayAt(Sfx s, Vector3 worldPos, float volume = 1f)
        {
            var m = Instance;
            if (m == null || !m._ready) return;
            m.PlayAtInternal(s, worldPos, volume);
        }

        /// <summary>Plays a non-positional one-shot (UI, global events).</summary>
        public static void Play2D(Sfx s, float volume = 1f)
        {
            var m = Instance;
            if (m == null || !m._ready) return;
            if (!m.PassRateLimit(s)) return;
            m.PlayOn(m.Next2D(), s, volume);
        }

        void PlayAtInternal(Sfx s, Vector3 worldPos, float volume)
        {
            float dist = _camTransform != null ? (worldPos - _camTransform.position).magnitude : 0f;
            bool feedback = s == Sfx.Chime || s == Sfx.Thunder;
            if (feedback && dist > 55f)
            {
                if (!PassRateLimit(s)) return;
                float k = Mathf.InverseLerp(55f, 800f, dist);
                PlayOn(Next2D(), s, volume * Mathf.Lerp(0.8f, 0.35f, k));
                return;
            }
            if (dist > MaxSfxDistance) return;
            if (!PassRateLimit(s)) return;
            var src = Next3D();
            src.transform.position = worldPos;
            PlayOn(src, s, volume);
        }

        void PlayOn(AudioSource src, Sfx s, float volume)
        {
            int idx = (int)s;
            var clip = (idx >= 0 && idx < _sfx.Length) ? _sfx[idx] : null;
            if (src == null || clip == null) return;
            src.Stop();
            src.clip = clip;
            src.pitch = Random.Range(0.92f, 1.08f);
            float gain = (idx >= 0 && idx < SfxGain.Length) ? SfxGain[idx] : 0.7f;
            src.volume = Mathf.Clamp01(volume * gain * _sfxVol);
            src.Play();
        }

        bool PassRateLimit(Sfx s)
        {
            float now = Time.unscaledTime;
            int i = (int)s;
            if (i < 0 || i >= _lastPlay.Length) return true;
            float minInterval = (i < SfxMinInterval.Length) ? SfxMinInterval[i] : 0.1f;
            if (now - _lastPlay[i] < minInterval) return false;
            if (s == Sfx.Chop || s == Sfx.Hammer || s == Sfx.Gather)
            {
                _workTokens = Mathf.Min(WorkSoundsPerSecond, _workTokens + (now - _workTokenTime) * WorkSoundsPerSecond);
                _workTokenTime = now;
                if (_workTokens < 1f) return false;
                _workTokens -= 1f;
            }
            _lastPlay[i] = now;
            return true;
        }

        AudioSource Next3D()
        {
            for (int k = 0; k < PoolSize3D; k++)
            {
                int i = (_next3D + k) % PoolSize3D;
                if (!_pool3D[i].isPlaying) { _next3D = (i + 1) % PoolSize3D; return _pool3D[i]; }
            }
            var steal = _pool3D[_next3D];   // all busy: reuse the oldest in round-robin order
            _next3D = (_next3D + 1) % PoolSize3D;
            return steal;
        }

        AudioSource Next2D()
        {
            for (int k = 0; k < PoolSize2D; k++)
            {
                int i = (_next2D + k) % PoolSize2D;
                if (!_pool2D[i].isPlaying) { _next2D = (i + 1) % PoolSize2D; return _pool2D[i]; }
            }
            var steal = _pool2D[_next2D];
            _next2D = (_next2D + 1) % PoolSize2D;
            return steal;
        }

        // ================= mixing =================

        void Update()
        {
            if (!_ready || _camera == null || _camTransform == null) return;
            float dt = Time.unscaledDeltaTime;

            float alt = _camera.Altitude;
            float nature = 1f - MathUtil.SmoothRange(_camera.MinAltitude, _camera.RegionAltitude, alt);
            float high = MathUtil.SmoothRange(_camera.SettlementAltitude, _camera.RegionAltitude * 2f, alt);
            float elev = _dayNight != null ? _dayNight.SunElevation(_camera.FocusDirection) : 1f;
            float day = MathUtil.SmoothRange(-0.06f, 0.12f, elev);
            float night = 1f - MathUtil.SmoothRange(-0.12f, 0.04f, elev);

            _queryTimer -= dt;
            if (_queryTimer <= 0f)
            {
                _queryTimer = 0.25f;
                QuerySettlements();
            }
            float rain = _raining ? 1f : 0f;

            float k = MathUtil.Damp(AmbientSharpness, dt);
            // Stage 54 + 55: during Universe Creation, Main Menu, or Heaven/Hell, mute earthly birds/water and play serene cosmic ambience!
            bool cosmicMode = VillageLife.UI.UniversePanel.Active || VillageLife.UI.MainMenuPanel.IsBlocking || VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife;
            if (cosmicMode)
            {
                Mix(_wind, ref _vWind, 0f, k);
                Mix(_birds, ref _vBirds, 0f, k);
                Mix(_crickets, ref _vCrickets, 0f, k);
                Mix(_rain, ref _vRain, 0f, k);
                Mix(_fire, ref _vFire, 0f, MathUtil.Damp(4f, dt));
                Mix(_cosmic54, ref _vCosmic54, (_hasCustomBgm70 ? (_musicOn ? 0.07f : 0.05f) : (_musicOn ? 0.38f : 0.14f)) * _ambienceVol, k);
                if (_hasCustomBgm70) UpdateCustomMusic70(dt);
                else
                {
                    if (_musicA != null) _musicA.volume = Mathf.Lerp(_musicA.volume, 0f, k);
                    if (_musicB != null) _musicB.volume = Mathf.Lerp(_musicB.volume, 0f, k);
                }
                return;
            }
            Mix(_cosmic54, ref _vCosmic54, 0f, k);
            Mix(_wind, ref _vWind, (Mathf.Lerp(0.10f, 0.42f, high) + 0.08f * rain * nature) * _ambienceVol, k);
            Mix(_birds, ref _vBirds, 0.22f * nature * day * (1f - 0.75f * rain) * _ambienceVol, k);
            Mix(_crickets, ref _vCrickets, 0.16f * nature * night * (1f - 0.8f * rain) * _ambienceVol, k);
            Mix(_rain, ref _vRain, 0.45f * rain * nature * _ambienceVol, k);
            Mix(_fire, ref _vFire, 0.5f * _fireProximity * (1f - 0.4f * rain) * _ambienceVol, MathUtil.Damp(4f, dt));

            if (_hasCustomBgm70) UpdateCustomMusic70(dt);
            else UpdateMusic(dt, elev);
        }

        static void Mix(AudioSource src, ref float current, float target, float k)
        {
            current = Mathf.Lerp(current, Mathf.Clamp01(target), k);
            if (src != null) src.volume = current;
        }

        void QuerySettlements()
        {
            _raining = false;
            _fireProximity = 0f;
            if (_settlements == null) return;
            Vector3 focus = _camera.FocusDirection;
            // Stage 74 (report 231810): Winter precipitation is silent drifting snow, never liquid rain audio!
            bool winter74 = GameRoot.Instance != null && GameRoot.Instance.Clock != null && GameRoot.Instance.Clock.State.Season == Season.Winter;
            _raining = !winter74 && _settlements.IsRainingNear(focus);
            var s = _settlements.NearestSettlement(focus, 200f);
            if (s == null) return;
            float d = (_camTransform.position - s.SurfacePoint).magnitude;
            // Camera-to-campfire distance (the camera hovers ~Altitude units above its focus), gentle curve so the
            // fire is already audible at settlement zoom and full when close.
            _fireProximity = d < FireRange ? Mathf.Pow(1f - d / FireRange, 0.6f) : 0f;
        }

        void UpdateMusic(float dt, float elev)
        {
            _vMusic = Mathf.Lerp(_vMusic, _musicOn ? MusicLevel * _musicVol : 0f, MathUtil.Damp(0.8f, dt));
            _musicA.volume = _vMusic;
            _musicB.volume = _vMusic;
            if (!_musicOn)
            {
                if (_vMusic < 0.002f)
                {
                    if (_musicA.isPlaying) _musicA.Stop();
                    if (_musicB.isPlaying) _musicB.Stop();
                }
                return;
            }

            var front = _musicFrontIsA ? _musicA : _musicB;
            var clip = front.clip;
            if (front.isPlaying && clip != null)
            {
                int remaining = clip.samples - front.timeSamples;
                if (remaining > (int)(ProceduralAudio.ChordReleaseSeconds * clip.frequency)) return;
            }
            // Front chord is in its baked release (or nothing plays): start the next chord on the other source.
            var next = NextChord(elev < 0f);
            if (next == null) return;
            var back = _musicFrontIsA ? _musicB : _musicA;
            back.Stop();
            back.clip = next;
            back.Play();
            _musicFrontIsA = !_musicFrontIsA;
        }

        AudioClip NextChord(bool night)
        {
            int offset = night ? ProceduralAudio.ChordCount : 0;
            for (int k = 1; k <= ProceduralAudio.ChordCount; k++)
            {
                int i = (_chordIndex + k) % ProceduralAudio.ChordCount;
                if (i < 0) i += ProceduralAudio.ChordCount;
                var c = _music[offset + i];
                if (c != null) { _chordIndex = i; return c; }
            }
            return null;
        }

        // ------------------------------------------------------------------ Stage 70: Realm-Specific Background Music (Planet, Heaven, Hell)

        void LoadCustomMusic70()
        {
            _bgmPlanet70 = LoadClipList70("Music/planet_1", "Music/planet_2", "Music/planet_3");
            _bgmHeaven70 = LoadClipList70("Music/paradise_1");
            _bgmHell70 = LoadClipList70("Music/hell_1", "Music/hell_2");
            _hasCustomBgm70 = (_bgmPlanet70.Length + _bgmHeaven70.Length + _bgmHell70.Length) > 0;
        }

        static AudioClip[] LoadClipList70(params string[] paths)
        {
            var list = new System.Collections.Generic.List<AudioClip>();
            for (int i = 0; i < paths.Length; i++)
            {
                var c = Resources.Load<AudioClip>(paths[i]);
                if (c != null) list.Add(c);
            }
            return list.ToArray();
        }

        void UpdateCustomMusic70(float dt)
        {
            int wantRealm = 0;
            var am = VillageLife.Afterlife.AfterlifeManager55.Instance;
            if (am != null && am.ViewingRealm == 1 && _bgmHeaven70 != null && _bgmHeaven70.Length > 0) wantRealm = 1;
            else if (am != null && am.ViewingRealm == 2 && _bgmHell70 != null && _bgmHell70.Length > 0) wantRealm = 2;

            float targetLevel = _musicOn ? CustomMusicLevel70 * _musicVol : 0f;
            float fadeRate = MathUtil.Damp(0.95f, dt);

            if (!_musicOn)
            {
                _bgmFadeA70 = Mathf.Lerp(_bgmFadeA70, 0f, fadeRate);
                _bgmFadeB70 = Mathf.Lerp(_bgmFadeB70, 0f, fadeRate);
                if (_musicA != null) { _musicA.volume = _bgmFadeA70; if (_bgmFadeA70 < 0.002f && _musicA.isPlaying) _musicA.Stop(); }
                if (_musicB != null) { _musicB.volume = _bgmFadeB70; if (_bgmFadeB70 < 0.002f && _musicB.isPlaying) _musicB.Stop(); }
                return;
            }

            var front = _musicFrontIsA ? _musicA : _musicB;
            bool needSwitch = wantRealm != _bgmRealm70;
            if (!needSwitch)
            {
                if (front == null || !front.isPlaying || front.clip == null) needSwitch = true;
                else if (front.clip.length > 6f && front.time >= front.clip.length - 2.5f) needSwitch = true;
            }

            if (needSwitch)
            {
                var list = wantRealm == 1 ? _bgmHeaven70 : wantRealm == 2 ? _bgmHell70 : _bgmPlanet70;
                if (list != null && list.Length > 0)
                {
                    if (wantRealm != _bgmRealm70) _bgmTrackIdx70 = 0;
                    else _bgmTrackIdx70 = (_bgmTrackIdx70 + 1) % list.Length;
                    _bgmRealm70 = wantRealm;
                    var nextClip = list[_bgmTrackIdx70];
                    var back = _musicFrontIsA ? _musicB : _musicA;
                    if (back != null && nextClip != null)
                    {
                        back.Stop();
                        back.clip = nextClip;
                        back.loop = list.Length == 1;
                        back.volume = 0f;
                        back.Play();
                        _musicFrontIsA = !_musicFrontIsA;
                        if (_musicFrontIsA) _bgmFadeA70 = 0f; else _bgmFadeB70 = 0f;
                    }
                }
            }

            float targetA = _musicFrontIsA ? targetLevel : 0f;
            float targetB = _musicFrontIsA ? 0f : targetLevel;
            _bgmFadeA70 = Mathf.Lerp(_bgmFadeA70, targetA, fadeRate);
            _bgmFadeB70 = Mathf.Lerp(_bgmFadeB70, targetB, fadeRate);
            if (_musicA != null) { _musicA.volume = _bgmFadeA70; if (targetA <= 0f && _bgmFadeA70 < 0.002f && _musicA.isPlaying) _musicA.Stop(); }
            if (_musicB != null) { _musicB.volume = _bgmFadeB70; if (targetB <= 0f && _bgmFadeB70 < 0.002f && _musicB.isPlaying) _musicB.Stop(); }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            DestroyClips(_sfx);
            DestroyClips(_ambient);
            DestroyClips(_music);
        }

        static void DestroyClips(AudioClip[] clips)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null) Destroy(clips[i]);
                clips[i] = null;
            }
        }
    }
}
