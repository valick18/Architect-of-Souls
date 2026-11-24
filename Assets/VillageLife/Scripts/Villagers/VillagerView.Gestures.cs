using VillageLife.Graphics;
using UnityEngine;
using VillageLife.Core;
using VillageLife.World;

namespace VillageLife.Villagers
{
    /// <summary>One-shot body gestures layered over the procedural animation (Stage 12).</summary>
    public enum Gesture
    {
        None,
        // fighting
        Punch, Hook, Uppercut, Kick, Thrust, Smash, Slash, HitReact, HeavyHit, Block, BlockImpact, Dodge, Shove, Stumble,
        // mischief
        Sneak, PrankHide, PrankThrow, PrankSplash, Whisper, Snatch, KickScatter, Laugh, PointLaugh, Startled, WetShake, ShakeFist, Angry,
        // romance
        Flirt, BlowKiss, Kiss, Hug, Propose, Shy, Reject, HandsToMouth,
        // social
        Joke, Clap, Comfort, Offer, Receive, Explain, Nod, Handshake, ShakeHead, Shrug, Bow, Wave,
        // the divine and reactions
        CastUp, CastForward, CallLightning, Bless, Worship, PrayKneel, Awe, Cower, Cheer,
        // everyday life
        Dig, Mourn, Stretch, Yawn, ScratchHead,
        // Stage 13
        Dance, Hammer, Toast, Preach, Pet,
        // Stage 15
        Shoulder,
        // Stage 26: illness and self-care (picking herbs, grinding a remedy, drinking it, a fever, a cough, a bandage)
        HerbPick, GrindHerbs, DrinkRemedy, Feverish, Cough, BandageSelf
    }

    /// <summary>
    /// Stage 12 gestures: short, clearly readable whole-body or upper-body motions (strikes with wind-up, impact and
    /// recovery, hit reactions, blocks, dodges, pranks, laughter, flirting, kisses, hugs, proposals, miracles,
    /// worship, mourning ...). Any system can start one by villager id (<see cref="Play"/>); the gesture is blended
    /// over the current pose with a short fade, arms follow faster while it runs, and the body may lunge, step back,
    /// hop or face its target. Talking and idling villagers pick conversational / idle gestures on their own.
    /// </summary>
    public sealed partial class VillagerView
    {
        Gesture _gKind;
        float _gTime, _gDur, _gDelay;
        int _gTarget = -1, _gSeed;
        float _gWeight;
        readonly Vector3[] _gp = new Vector3[JC];
        Vector3 _gOff, _gOffNow;
        float _gTilt, _gTiltNow;
        float _sharp = 1f;
        float _autoGestureTimer = 3f;
        Gesture _gNext;
        float _gNextDur;
        int _gNextTarget = -1;

        public Gesture CurrentGesture => _gKind;
        public bool GestureActive => _gKind != Gesture.None && _gDelay <= 0f;

        /// <summary>Starts a gesture on the villager's view (if it exists). Returns false when the view is missing.</summary>
        public static bool Play(int villagerId, Gesture g, float duration = 0f, float delay = 0f, int targetId = -1)
        {
            if (!s_byId.TryGetValue(villagerId, out var v) || v == null) return false;
            v.PlayGesture(g, duration, delay, targetId);
            return true;
        }

        /// <summary>The live view of a villager (null when none).</summary>
        public static VillagerView Find(int villagerId) => s_byId.TryGetValue(villagerId, out var v) ? v : null;

        public void PlayGesture(Gesture g, float duration = 0f, float delay = 0f, int targetId = -1)
        {
            if (g == Gesture.None) { _gKind = Gesture.None; return; }
            // Stage 67: God inside a human body NEVER plays praying/worshipping animations!
            if (Data != null && Data.Possessed && (g == Gesture.PrayKneel || g == Gesture.Worship)) return;
            // a continuous block is only refreshed, never restarted
            if (g == Gesture.Block && _gKind == Gesture.Block && _gDelay <= 0f) { _gDur = Mathf.Max(_gDur, _gTime + Mathf.Max(0.15f, duration)); return; }
            // Stage 25: digging is continuous too: a running dig is extended (same rhythm, no fade, no restart)
            if (g == Gesture.Dig && _gKind == Gesture.Dig && _gDelay <= 0f && _gTime < _gDur) { _gDur = Mathf.Max(_gDur, _gTime + Mathf.Max(0.5f, duration)); return; }
            _gKind = g;
            _gTime = 0f;
            _gDur = duration > 0f ? duration : DefaultDuration(g);
            _gDelay = Mathf.Max(0f, delay);
            _gTarget = targetId;
            _gSeed = Random.Range(0, 1000);
            _blendSlow = 0f;
        }

        public void StopGesture() { _gKind = Gesture.None; _gNext = Gesture.None; }

        /// <summary>Plays g after the current gesture ends (or now when idle).</summary>
        public static bool Queue(int villagerId, Gesture g, float duration = 0f, int targetId = -1)
        {
            if (!s_byId.TryGetValue(villagerId, out var v) || v == null) return false;
            if (v._gKind == Gesture.None) { v.PlayGesture(g, duration, 0f, targetId); return true; }
            v._gNext = g;
            v._gNextDur = duration;
            v._gNextTarget = targetId;
            return true;
        }

        /// <summary>Head point (for effects above a villager).</summary>
        public Vector3 HeadWorld => HeadPoint();

        public static float DefaultDuration(Gesture g)
        {
            switch (g)
            {
                case Gesture.Punch: case Gesture.Hook: return 0.5f;
                case Gesture.Uppercut: case Gesture.Kick: case Gesture.Thrust: return 0.6f;
                case Gesture.Smash: case Gesture.Slash: return 0.7f;
                case Gesture.HitReact: return 0.5f;
                case Gesture.HeavyHit: return 0.9f;
                case Gesture.Block: return 0.3f;
                case Gesture.BlockImpact: return 0.4f;
                case Gesture.Dodge: return 0.5f;
                case Gesture.Shove: return 0.55f;
                case Gesture.Stumble: return 0.8f;
                case Gesture.Sneak: return 1.0f;
                case Gesture.PrankHide: case Gesture.PrankThrow: case Gesture.PrankSplash: case Gesture.Snatch: case Gesture.KickScatter: return 1.0f;
                case Gesture.Whisper: return 1.6f;
                case Gesture.Laugh: case Gesture.PointLaugh: return 1.8f;
                case Gesture.Startled: return 0.9f;
                case Gesture.WetShake: return 1.6f;
                case Gesture.ShakeFist: case Gesture.Angry: return 1.5f;
                case Gesture.Flirt: return 1.6f;
                case Gesture.BlowKiss: return 1.3f;
                case Gesture.Kiss: return 2.2f;
                case Gesture.Hug: return 2.2f;
                case Gesture.Propose: return 3.0f;
                case Gesture.Shy: return 1.8f;
                case Gesture.Reject: return 1.6f;
                case Gesture.HandsToMouth: return 1.3f;
                case Gesture.Joke: case Gesture.Explain: return 2.0f;
                case Gesture.Clap: return 1.4f;
                case Gesture.Comfort: return 2.0f;
                case Gesture.Offer: case Gesture.Receive: return 1.4f;
                case Gesture.Nod: case Gesture.ShakeHead: return 1.0f;
                case Gesture.Handshake: return 1.4f;
                case Gesture.Shrug: return 1.0f;
                case Gesture.Bow: return 1.4f;
                case Gesture.Wave: return 1.4f;
                case Gesture.CastUp: case Gesture.CastForward: return 1.6f;
                case Gesture.CallLightning: return 1.2f;
                case Gesture.Bless: return 1.8f;
                case Gesture.Worship: return 4f;
                case Gesture.PrayKneel: return 3f;
                case Gesture.Awe: return 1.8f;
                case Gesture.Cower: return 2.5f;
                case Gesture.Cheer: return 2f;
                case Gesture.Dig: return 3f;
                case Gesture.Mourn: return 4f;
                case Gesture.Stretch: return 2f;
                case Gesture.Yawn: return 1.6f;
                case Gesture.ScratchHead: return 1.6f;
                case Gesture.Dance: return 4f;
                case Gesture.Hammer: return 3f;
                case Gesture.Toast: return 1.6f;
                case Gesture.Preach: return 4f;
                case Gesture.Pet: return 2.5f;
                case Gesture.Shoulder: return 2f;
                case Gesture.HerbPick: return 4f;
                case Gesture.GrindHerbs: return 4f;
                case Gesture.DrinkRemedy: return 2.6f;
                case Gesture.Feverish: return 2.6f;
                case Gesture.Cough: return 1.5f;
                case Gesture.BandageSelf: return 3.5f;
            }
            return 1f;
        }

        /// <summary>Gestures that move only the upper body (the legs keep walking / standing).</summary>
        static bool UpperOnly(Gesture g)
        {
            switch (g)
            {
                case Gesture.Joke: case Gesture.Clap: case Gesture.Nod: case Gesture.ShakeHead: case Gesture.Shrug:
                case Gesture.Wave: case Gesture.Explain: case Gesture.BlowKiss: case Gesture.ScratchHead: case Gesture.Yawn:
                case Gesture.Laugh: case Gesture.PointLaugh: case Gesture.ShakeFist: case Gesture.Whisper: case Gesture.Offer:
                case Gesture.Receive: case Gesture.Handshake: case Gesture.Comfort: case Gesture.Flirt: case Gesture.Block:
                case Gesture.Toast: case Gesture.Preach: case Gesture.Shoulder:
                case Gesture.Cough: case Gesture.Feverish:   // Stage 26: a sick person coughs while walking too
                    return true;
            }
            return false;
        }

        /// <summary>Stage 14: gestures done on the knees (never while walking).</summary>
        static bool Kneels(Gesture g) =>
            g == Gesture.Worship || g == Gesture.PrayKneel || g == Gesture.Mourn || g == Gesture.Propose || g == Gesture.Pet ||
            g == Gesture.HerbPick || g == Gesture.GrindHerbs || g == Gesture.BandageSelf;   // Stage 26

        static bool IsLegJoint(int j) =>
            j == JHips || j == CharacterRig.JUpperLegL || j == CharacterRig.JLowerLegL || j == CharacterRig.JFootL ||
            j == CharacterRig.JUpperLegR || j == CharacterRig.JLowerLegR || j == CharacterRig.JFootR;

        // ---------------------------------------------------------------- per frame

        /// <summary>Called from Animate after the modifiers: blends the gesture over the pose. Returns the tool to show.</summary>
        int ApplyGesture(float t, float dt, int tool)
        {
            // Stage 14: nobody walks on the knees: a kneeling gesture ends as soon as the body moves
            if (_gKind != Gesture.None && Kneels(_gKind) && _moveBlend > 0.2f) _gKind = Gesture.None;
            _gOff = Vector3.zero;
            _gTilt = 0f;
            bool fighting = Data.Action == ActionType.Fight && Data.Phase == ActionPhase.Performing;
            _sharp = fighting ? 2f : 1f;
            AutoGestures(dt);
            if (_gKind == Gesture.None) { _gWeight = 0f; return tool; }
            if (_gDelay > 0f) { _gDelay -= dt; return tool; }
            _gTime += dt;
            if (_gTime >= _gDur)
            {
                _gKind = Gesture.None;
                _gWeight = 0f;
                if (_gNext != Gesture.None) { var n = _gNext; _gNext = Gesture.None; PlayGesture(n, _gNextDur, 0f, _gNextTarget); }
                return tool;
            }
            float fadeIn = Mathf.Clamp01(_gTime / 0.08f);
            float fadeOut = Mathf.Clamp01((_gDur - _gTime) / 0.18f);
            _gWeight = Mathf.Min(fadeIn, fadeOut);
            float u = Mathf.Clamp01(_gTime / _gDur);

            for (int j = 0; j < JC; j++) _gp[j] = Vector3.zero;
            int gTool = -2;
            float hop = 0f, mouth = -1f, lid = -1f, sway = 0f;
            GesturePose(_gKind, u, _gTime, t, ref gTool, ref hop, ref mouth, ref lid, ref sway);

            bool upper = _horseShown67 || (UpperOnly(_gKind) && _moveBlend > 0.3f);
            float w = _gWeight;
            for (int j = 0; j < JC; j++)
            {
                if (upper && IsLegJoint(j)) continue;
                _ang[j] = Vector3.Lerp(_ang[j], _gp[j], w);
            }
            if (!upper)
            {
                _tSit *= 1f - w;
                _tLie *= 1f - w;
                _poseTwistL *= 1f - w;
                _poseTwistR *= 1f - w;
                _tSway = Mathf.Lerp(_tSway, sway, w);
                _tHop = Mathf.Lerp(_tHop, hop, w);
            }
            if (mouth >= 0f) _tMouth = Mathf.Lerp(_tMouth, mouth, w);
            if (lid >= 0f) _tLid = Mathf.Lerp(_tLid, lid, w);
            if (_horseShown67)
            {
                _gOff = Vector3.zero;
                _gTilt = 0f;
            }
            else
            {
                _gOff *= w;
                _gTilt *= w;
            }
            _sharp = Mathf.Max(_sharp, Mathf.Lerp(1f, 2.6f, w));
            return gTool >= -1 ? gTool : tool;
        }

        /// <summary>Called right after ApplyPose: lunge / step / tilt of the whole model.</summary>
        void ApplyGestureOffset(float dt)
        {
            float k = MathUtil.Damp(_gKind != Gesture.None ? 22f : 10f, dt);
            _gOffNow = Vector3.Lerp(_gOffNow, _gOff, k);
            _gTiltNow = Mathf.Lerp(_gTiltNow, _gTilt, k);
            if (_gOffNow.sqrMagnitude > 1e-6f) _visual.localPosition += _gOffNow;
            if (Mathf.Abs(_gTiltNow) > 0.01f) _visual.localRotation = _visual.localRotation * Quaternion.Euler(_gTiltNow, 0f, 0f);
        }

        /// <summary>While a gesture with a target runs, the body turns to the target.</summary>
        bool TryGestureFace(Vector3 p, Vector3 up, out Vector3 face)
        {
            face = Vector3.zero;
            if (_gKind == Gesture.None || _gTarget < 0) return false;
            if (!s_byId.TryGetValue(_gTarget, out var o) || o == null || o == this) return false;
            Vector3 d = o.transform.position - p;
            if (d.sqrMagnitude < 0.0004f || d.sqrMagnitude > 400f) return false;
            face = SphericalMath.ProjectTangent(d, up, transform.forward);
            return true;
        }

        /// <summary>Talking villagers gesticulate, nod and laugh; idle ones stretch, yawn or scratch their head.</summary>
        void AutoGestures(float dt)
        {
            var d = Data;
            if (d == null || d.Possessed) return;   // Stage 67: no autonomous talking, praying, or idle chatter gestures while God inhabits this body!
            _autoGestureTimer -= dt;
            if (_autoGestureTimer > 0f || _gKind != Gesture.None) return;
            bool performing = d.Phase == ActionPhase.Performing;
            // Stage 26: the sick cough and hold their hot forehead now and then (also on the way and while talking)
            if (d.Sick && !d.Possessed && d.Action != ActionType.Sleep && Random.value < 0.55f)
            {
                _autoGestureTimer = 5f + Random.value * 9f;
                PlayGesture(Random.value < 0.55f ? Gesture.Cough : Gesture.Feverish);
                return;
            }
            if (performing && d.Action == ActionType.Socialize && _stage != LifeStage.Child)
            {
                _autoGestureTimer = 2.5f + Random.value * 4f;
                float r = Random.value;
                Gesture g = r < 0.25f ? Gesture.Joke : r < 0.45f ? Gesture.Nod : r < 0.6f ? Gesture.Laugh :
                            r < 0.72f ? Gesture.Explain : r < 0.82f ? Gesture.Shrug : r < 0.9f ? Gesture.ShakeHead : Gesture.Clap;
                if (d.Happiness < 30f && g == Gesture.Laugh) g = Gesture.ShakeHead;
                PlayGesture(g, 0f, 0f, d.PartnerId);
                return;
            }
            // Stage 13: a festival is danced, toasted and cheered
            if (performing && d.Action == ActionType.Celebrate && !d.Possessed)
            {
                _autoGestureTimer = 3f + Random.value * 3f;
                float r = Random.value;
                PlayGesture(r < 0.45f ? Gesture.Dance : r < 0.65f ? Gesture.Cheer : r < 0.8f ? Gesture.Clap : r < 0.9f ? Gesture.Toast : Gesture.Laugh);
                return;
            }
            // Stage 13: idle people by the shrine pray, by the tavern raise a cup, by the smithy lend a hand
            if (performing && d.Action == ActionType.Idle && !d.Possessed && _moveBlend < 0.05f && _stage != LifeStage.Child && Random.value < 0.5f)
            {
                Vector3 here = transform.position;
                if (VillageLife.Buildings.BuildingView.NearestUsable(here, VillageLife.Buildings.BuildingType.Shrine, 7f) != null)
                {
                    _autoGestureTimer = 14f + Random.value * 16f;
                    PlayGesture(Random.value < 0.6f ? Gesture.PrayKneel : Gesture.Worship, 4f);
                    return;
                }
                if (VillageLife.Buildings.BuildingView.NearestUsable(here, VillageLife.Buildings.BuildingType.Tavern, 8f) != null)
                {
                    _autoGestureTimer = 10f + Random.value * 14f;
                    float r2 = Random.value;
                    PlayGesture(r2 < 0.5f ? Gesture.Toast : r2 < 0.75f ? Gesture.Laugh : Gesture.Dance);
                    return;
                }
                if (VillageLife.Buildings.BuildingView.NearestUsable(here, VillageLife.Buildings.BuildingType.Smithy, 5f) != null)
                {
                    _autoGestureTimer = 12f + Random.value * 12f;
                    PlayGesture(Gesture.Hammer);
                    return;
                }
            }
            if (performing && d.Action == ActionType.Idle && !d.Possessed && _moveBlend < 0.05f)
            {
                _autoGestureTimer = 18f + Random.value * 30f;
                float r = Random.value;
                if (d.Need(NeedType.Sleep) < 35f) PlayGesture(r < 0.6f ? Gesture.Yawn : Gesture.Stretch);
                else if (r < 0.35f) PlayGesture(Gesture.ScratchHead);
                else if (r < 0.6f) PlayGesture(Gesture.Stretch);
                return;
            }
            _autoGestureTimer = 2f;
        }

        // ---------------------------------------------------------------- curves

        static float Seg(float u, float a, float b) => Mathf.Clamp01((u - a) / Mathf.Max(1e-4f, b - a));
        static float Ease(float x) => x * x * (3f - 2f * x);
        static float Bump(float u, float a, float b) { float s = Seg(u, a, b); return Mathf.Sin(s * Mathf.PI); }

        /// <summary>Wind-up (0..1, peaks before the strike), strike (rises fast to 1 at the impact, then recovers).</summary>
        static void StrikeCurve(float u, float windEnd, float hitEnd, out float cock, out float strike)
        {
            cock = u < windEnd ? Ease(u / windEnd) : 1f - Ease(Seg(u, windEnd, hitEnd));
            strike = u < windEnd ? 0f : u < hitEnd ? Ease(Seg(u, windEnd, hitEnd)) : 1f - Ease(Seg(u, hitEnd, 1f));
        }

        void Guard(Vector3[] a, float bob)
        {
            Arm(a, 0, -64f + bob * 3f, 12f, -104f, -26f, 0f);
            Arm(a, 1, -52f + bob * 3f, 14f, -116f, -22f, 0f);
            LegFlat(a, 0, -18f, 10f, 26f + bob * 4f);
            LegFlat(a, 1, 10f, 10f, 22f + bob * 4f);
            a[JHips] = new Vector3(2f, -12f, 0f);
            Torso(a, 10f, 4f, -6f, -6f);
        }

        // ---------------------------------------------------------------- poses

        void GesturePose(Gesture g, float u, float time, float t, ref int tool, ref float hop, ref float mouth, ref float lid, ref float sway)
        {
            var a = _gp;
            float side = (_gSeed & 1) == 0 ? 1f : -1f;
            switch (g)
            {
                // ------------------------------------------------ strikes
                case Gesture.Punch:
                {
                    StrikeCurve(u, 0.3f, 0.48f, out float cock, out float s);
                    Guard(a, 0f);
                    Arm(a, 1, Mathf.Lerp(Mathf.Lerp(-52f, -28f, cock), -94f, s), Mathf.Lerp(14f, 4f, s), Mathf.Lerp(Mathf.Lerp(-116f, -138f, cock), -4f, s), Mathf.Lerp(-22f, -4f, s));
                    a[JChest] = new Vector3(4f, 14f * cock - 30f * s, 0f);
                    a[JSpine].x = 10f + 12f * s;
                    a[JHips] = new Vector3(2f, -10f - 14f * s, 0f);
                    LegFlat(a, 0, -20f - 14f * s, 10f, 28f + 12f * s);
                    _gOff = new Vector3(0f, 0f, 0.22f * s);
                    mouth = 0.55f * s;
                    tool = -1;
                    break;
                }
                case Gesture.Hook:
                {
                    StrikeCurve(u, 0.3f, 0.5f, out float cock, out float s);
                    Guard(a, 0f);
                    Arm(a, 0, Mathf.Lerp(-64f, -86f, Mathf.Max(cock, s)), Mathf.Lerp(Mathf.Lerp(12f, 62f, cock), -4f, s), Mathf.Lerp(-104f, -92f, s), Mathf.Lerp(-26f, 10f, s));
                    a[JChest] = new Vector3(4f, -16f * cock + 34f * s, 0f);
                    a[JHips] = new Vector3(2f, -6f + 16f * s, 0f);
                    a[JSpine].x = 10f + 8f * s;
                    _gOff = new Vector3(0f, 0f, 0.16f * s);
                    mouth = 0.5f * s;
                    tool = -1;
                    break;
                }
                case Gesture.Uppercut:
                {
                    StrikeCurve(u, 0.35f, 0.52f, out float cock, out float s);
                    Guard(a, 0f);
                    Arm(a, 1, Mathf.Lerp(Mathf.Lerp(-52f, 12f, cock), -150f, s), Mathf.Lerp(14f, 8f, s), Mathf.Lerp(Mathf.Lerp(-116f, -118f, cock), -66f, s), -10f);
                    for (int i = 0; i < 2; i++) LegFlat(a, i, (i == 0 ? -22f : 8f) - 10f * cock, 10f, 26f + 34f * cock - 18f * s);
                    a[JSpine].x = 18f * cock - 8f * s;
                    a[JChest].y = 10f * cock - 18f * s;
                    hop = 0.07f * s;
                    _gOff = new Vector3(0f, 0f, 0.18f * s);
                    mouth = 0.6f * s;
                    tool = -1;
                    break;
                }
                case Gesture.Kick:
                {
                    StrikeCurve(u, 0.3f, 0.5f, out float cock, out float s);
                    Arm(a, 0, -64f, 18f + 20f * s, -100f, -26f);
                    Arm(a, 1, -40f, 30f + 25f * s, -90f, -20f);
                    LegFlat(a, 0, 4f, 8f, 16f);
                    Leg(a, 1, Mathf.Lerp(Mathf.Lerp(0f, -62f, cock), -88f, s), 6f, Mathf.Lerp(Mathf.Lerp(10f, 92f, cock), 6f, s), Mathf.Lerp(10f, 38f, s));
                    Torso(a, -10f * s, -4f, 0f, 2f);
                    _gOff = new Vector3(0f, 0f, 0.12f * s);
                    mouth = 0.5f * s;
                    tool = -1;
                    break;
                }
                case Gesture.Thrust:
                {
                    StrikeCurve(u, 0.32f, 0.5f, out float cock, out float s);
                    Arm(a, 1, Mathf.Lerp(Mathf.Lerp(10f, 30f, cock), -82f, s), 10f, Mathf.Lerp(-60f, -4f, s), -8f, Mathf.Lerp(34f, 70f, s));
                    Arm(a, 0, Mathf.Lerp(-40f, -70f, s), 10f, Mathf.Lerp(-80f, -30f, s), -20f);
                    LegFlat(a, 0, -20f - 22f * s, 10f, 26f + 22f * s);
                    LegFlat(a, 1, 12f + 10f * s, 10f, 16f);
                    a[JHips] = new Vector3(2f, -14f + 8f * s, 0f);
                    Torso(a, 6f + 14f * s, 4f, -6f, -8f);
                    a[JChest].y = 12f * cock - 16f * s;
                    _gOff = new Vector3(0f, 0f, 0.36f * s);
                    mouth = 0.6f * s;
                    tool = ToolSpear;
                    break;
                }
                case Gesture.Smash:
                {
                    StrikeCurve(u, 0.38f, 0.56f, out float cock, out float s);
                    Arm(a, 1, Mathf.Lerp(Mathf.Lerp(-60f, -172f, cock), -34f, s), Mathf.Lerp(22f, 6f, s), Mathf.Lerp(Mathf.Lerp(-60f, -84f, cock), -10f, s), -10f);
                    Arm(a, 0, Mathf.Lerp(-60f, -110f, cock) + 40f * s, 18f, -70f, -20f);
                    LegFlat(a, 0, -22f - 10f * s, 10f, 26f + 22f * s);
                    LegFlat(a, 1, 12f, 10f, 22f + 14f * s);
                    Torso(a, -12f * cock + 30f * s, -6f * cock + 8f * s, -6f, -10f + 8f * s);
                    _gOff = new Vector3(0f, 0f, 0.24f * s);
                    hop = 0.04f * cock;
                    mouth = 0.7f * s;
                    tool = ToolClub;
                    break;
                }
                case Gesture.Slash:
                {
                    StrikeCurve(u, 0.35f, 0.55f, out float cock, out float s);
                    Arm(a, 1, Mathf.Lerp(Mathf.Lerp(-60f, -142f, cock), -52f, s), Mathf.Lerp(Mathf.Lerp(14f, 76f, cock), -16f, s), Mathf.Lerp(-60f, -12f, Mathf.Max(cock, s)), Mathf.Lerp(30f, -20f, s));
                    Arm(a, 0, -60f, 16f, -96f, -24f);
                    a[JChest] = new Vector3(4f, 26f * cock - 32f * s, 0f);
                    a[JSpine].x = 8f + 14f * s;
                    LegFlat(a, 0, -20f - 12f * s, 10f, 26f + 14f * s);
                    LegFlat(a, 1, 10f, 10f, 22f);
                    _gOff = new Vector3(0f, 0f, 0.2f * s);
                    mouth = 0.6f * s;
                    tool = ToolClub;
                    break;
                }
                // ------------------------------------------------ reactions
                case Gesture.HitReact:
                {
                    float k = u < 0.14f ? Ease(u / 0.14f) : 1f - Ease(Seg(u, 0.14f, 1f));
                    Torso(a, -14f * k, -8f * k, -10f * k, -26f * k, side * 26f * k, side * 10f * k);
                    for (int i = 0; i < 2; i++) Arm(a, i, -20f - 25f * k, 22f + 36f * k, -40f - 20f * k, 0f);
                    LegFlat(a, 0, -6f + 12f * k, 8f, 14f + 10f * k);
                    LegFlat(a, 1, 8f - 14f * k, 8f, 14f + 18f * k);
                    _gOff = new Vector3(side * 0.05f * k, 0f, -0.3f * k);
                    mouth = 0.65f * k;
                    lid = 0.8f * k;
                    break;
                }
                case Gesture.HeavyHit:
                {
                    float k = u < 0.12f ? Ease(u / 0.12f) : u < 0.55f ? 1f : 1f - Ease(Seg(u, 0.55f, 1f));
                    float wob = Mathf.Sin(time * 9f) * 6f * (1f - u);
                    Torso(a, -18f * k + 22f * Seg(u, 0.25f, 0.6f) * k, -10f * k, -12f * k, -30f * k + wob, side * 30f * k, side * 14f * k);
                    for (int i = 0; i < 2; i++) Arm(a, i, -30f - 40f * k, 30f + 46f * k, -30f, 0f);
                    for (int i = 0; i < 2; i++) LegFlat(a, i, (i == 0 ? -12f : 14f) * k, 10f, 18f + 30f * k);
                    _gOff = new Vector3(side * 0.12f * k, 0f, -0.6f * k);
                    _gTilt = -12f * k;
                    mouth = 0.8f * k;
                    lid = 0.9f * k;
                    break;
                }
                case Gesture.Block:
                case Gesture.BlockImpact:
                {
                    float jolt = g == Gesture.BlockImpact ? (u < 0.15f ? Ease(u / 0.15f) : 1f - Ease(Seg(u, 0.15f, 1f))) : 0f;
                    Arm(a, 0, -104f + 10f * jolt, -12f, -128f, 30f);
                    Arm(a, 1, -98f + 10f * jolt, -14f, -124f, 30f);
                    for (int i = 0; i < 2; i++) LegFlat(a, i, i == 0 ? -20f : 12f, 10f, 30f + 10f * jolt);
                    Torso(a, 12f - 10f * jolt, 6f, 4f, 12f);
                    _gOff = new Vector3(0f, 0f, -0.22f * jolt);
                    lid = 0.3f + 0.5f * jolt;
                    tool = -1;
                    break;
                }
                case Gesture.Dodge:
                {
                    float k = Bump(u, 0f, 1f);
                    for (int i = 0; i < 2; i++) LegFlat(a, i, i == 0 ? -24f : 14f, 14f, 30f + 40f * k);
                    Torso(a, 12f + 24f * k, 6f, -8f, -8f);
                    a[JSpine].z = side * 16f * k;
                    Arm(a, 0, -70f, 14f, -110f, -26f);
                    Arm(a, 1, -60f, 16f, -118f, -22f);
                    sway = side * 0.38f * k;
                    _gOff = new Vector3(side * 0.3f * k, 0f, -0.1f * k);
                    break;
                }
                case Gesture.Shove:
                {
                    StrikeCurve(u, 0.3f, 0.5f, out float cock, out float s);
                    for (int i = 0; i < 2; i++) Arm(a, i, Mathf.Lerp(Mathf.Lerp(-40f, -62f, cock), -92f, s), 10f, Mathf.Lerp(-112f, -8f, s), -14f, -55f * s);
                    LegFlat(a, 0, -16f - 22f * s, 10f, 24f + 16f * s);
                    LegFlat(a, 1, 12f + 8f * s, 10f, 16f);
                    Torso(a, 8f + 14f * s, 4f, -4f, -4f);
                    _gOff = new Vector3(0f, 0f, 0.3f * s);
                    mouth = 0.5f * s;
                    break;
                }
                case Gesture.Stumble:
                {
                    float k = u < 0.2f ? Ease(u / 0.2f) : 1f - Ease(Seg(u, 0.2f, 1f));
                    for (int i = 0; i < 2; i++) Arm(a, i, -60f - 50f * k, 40f + 34f * k, -30f, 0f);
                    float step = Mathf.Sin(time * 14f) * 18f * k;
                    LegFlat(a, 0, -10f + step, 10f, 20f + 10f * k);
                    LegFlat(a, 1, 10f - step, 10f, 20f + 10f * k);
                    Torso(a, -16f * k, -8f * k, -6f, -14f * k, 0f, side * 8f * k);
                    _gOff = new Vector3(0f, 0f, -0.7f * Ease(Seg(u, 0f, 0.5f)) * (1f - Seg(u, 0.7f, 1f)));
                    hop = 0.05f * k;
                    mouth = 0.7f * k;
                    break;
                }
                // ------------------------------------------------ mischief
                case Gesture.Sneak:
                {
                    float bob = Mathf.Sin(time * 6f);
                    for (int i = 0; i < 2; i++) Leg(a, i, (i == 0 ? -34f : -6f) + bob * 6f * (i == 0 ? 1f : -1f), 10f, 56f, -20f);
                    Torso(a, 26f, 8f, -10f, -14f, Mathf.Sin(time * 2.5f) * 30f);
                    Arm(a, 1, -40f, 6f, -142f, -62f, 0f);   // finger to the lips
                    Arm(a, 0, -20f, 34f, -40f, 0f);
                    mouth = 0f;
                    break;
                }
                case Gesture.PrankHide:
                {
                    float reach = Bump(u, 0f, 0.5f), hide = Seg(u, 0.4f, 0.7f);
                    Arm(a, 1, Mathf.Lerp(Mathf.Lerp(0f, -82f, reach), 42f, hide), Mathf.Lerp(6f, 10f, hide), Mathf.Lerp(-10f, -70f, hide), 0f);
                    Arm(a, 0, -10f, 14f, -20f, 0f);
                    Torso(a, 24f * reach, 6f * reach, 0f, 4f, Mathf.Sin(time * 7f) * 30f * hide);
                    for (int i = 0; i < 2; i++) LegFlat(a, i, -10f * reach, 8f, 20f * reach);
                    mouth = 0.3f * hide;
                    break;
                }
                case Gesture.PrankThrow:
                {
                    float scoop = Seg(u, 0f, 0.35f), toss = Ease(Seg(u, 0.35f, 0.55f));
                    for (int i = 0; i < 2; i++) Arm(a, i, Mathf.Lerp(-40f, -150f, toss), -6f + 20f * toss, Mathf.Lerp(-70f, -18f, toss), -30f);
                    for (int i = 0; i < 2; i++) LegFlat(a, i, -14f * scoop * (1f - toss), 8f, 30f * scoop * (1f - toss));
                    Torso(a, 26f * scoop * (1f - toss) - 6f * toss, 6f, 0f, -14f * toss);
                    hop = 0.08f * Bump(u, 0.35f, 0.7f);
                    mouth = 0.6f * toss;
                    break;
                }
                case Gesture.PrankSplash:
                {
                    float scoop = Ease(Seg(u, 0f, 0.4f)), thr = Ease(Seg(u, 0.4f, 0.58f));
                    for (int i = 0; i < 2; i++) Arm(a, i, Mathf.Lerp(Mathf.Lerp(-10f, -30f, scoop), -122f, thr), 8f, Mathf.Lerp(-12f, -6f, thr), -16f, -40f * scoop * (1f - thr));
                    for (int i = 0; i < 2; i++) LegFlat(a, i, i == 0 ? -18f - 12f * thr : 10f, 10f, 20f + 36f * scoop * (1f - thr));
                    Torso(a, 44f * scoop * (1f - thr) - 6f * thr, 10f * scoop * (1f - thr), 0f, -8f * thr);
                    _gOff = new Vector3(0f, 0f, 0.15f * thr);
                    mouth = 0.6f * thr;
                    break;
                }
                case Gesture.Whisper:
                {
                    float lean = Ease(Seg(u, 0f, 0.2f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    Arm(a, 1, -52f, 32f, -150f, -72f, 0f);   // hand cupped at the mouth
                    Arm(a, 0, -6f, 10f, -12f, 0f);
                    Torso(a, 10f * lean, 4f, 6f, 6f, 24f * lean, 8f * lean);
                    a[JSpine].z = 10f * lean;
                    mouth = 0.15f + 0.15f * Mathf.Abs(Mathf.Sin(time * 11f));
                    break;
                }
                case Gesture.Snatch:
                {
                    float reach = Ease(Seg(u, 0f, 0.3f)) * (1f - Seg(u, 0.3f, 0.5f)), pull = Seg(u, 0.3f, 0.55f);
                    Arm(a, 1, Mathf.Lerp(-30f, -88f, reach) + 40f * pull, 8f, Mathf.Lerp(-30f, -4f, reach) - 110f * pull, -30f * pull);
                    Arm(a, 0, -40f * pull, 14f, -60f * pull, -20f);
                    Torso(a, 18f * reach, 4f, 0f, 0f, 40f * pull);
                    a[JChest].y = 30f * pull;
                    _gOff = new Vector3(0f, 0f, 0.25f * reach - 0.2f * pull);
                    hop = 0.06f * Bump(u, 0.35f, 0.7f);
                    mouth = 0.5f * pull;
                    break;
                }
                case Gesture.KickScatter:
                {
                    StrikeCurve(u, 0.3f, 0.5f, out float cock, out float s);
                    Arm(a, 0, -20f, 30f + 20f * s, -40f, 0f);
                    Arm(a, 1, -10f, 30f + 20f * s, -40f, 0f);
                    LegFlat(a, 0, 4f, 8f, 16f);
                    Leg(a, 1, Mathf.Lerp(Mathf.Lerp(0f, 30f, cock), -60f, s), 10f, Mathf.Lerp(40f * cock, 6f, s), 30f * s);
                    Torso(a, -6f * s, 0f, 0f, 6f);
                    mouth = 0.6f * s;
                    break;
                }
                case Gesture.Laugh:
                case Gesture.PointLaugh:
                {
                    float shake = Mathf.Sin(time * 15f);
                    float rock = Mathf.Sin(time * 3.2f);
                    Torso(a, -6f + 16f * Mathf.Max(0f, rock) + shake * 3f, -4f, -6f, -18f + shake * 5f, 0f, rock * 6f);
                    Arm(a, 0, -26f, 6f, -96f, -42f, 0f);   // hand on the belly
                    if (g == Gesture.PointLaugh) Arm(a, 1, -90f + shake * 3f, 6f, -4f, -6f, 0f);
                    else Arm(a, 1, -24f, 6f, -98f, -44f, 0f);
                    for (int i = 0; i < 2; i++) LegFlat(a, i, -4f, 6f, 10f + 6f * Mathf.Max(0f, rock));
                    hop = 0.025f * Mathf.Abs(shake);
                    mouth = 0.55f + 0.3f * Mathf.Abs(shake);
                    lid = 0.45f;
                    break;
                }
                case Gesture.Startled:
                {
                    float jump = Bump(u, 0f, 0.4f), k = 1f - Ease(Seg(u, 0.35f, 1f));
                    for (int i = 0; i < 2; i++) Arm(a, i, -120f * k, 60f * k, -40f * k, 0f);
                    for (int i = 0; i < 2; i++) LegFlat(a, i, -10f * jump, 8f, 30f * jump);
                    Torso(a, -12f * k, -6f * k, -8f * k, -16f * k);
                    hop = 0.28f * jump;
                    _gOff = new Vector3(0f, 0f, -0.25f * k);
                    mouth = 0.9f * k;
                    lid = 0f;
                    break;
                }
                case Gesture.WetShake:
                {
                    float sh = Mathf.Sin(time * 32f);
                    for (int i = 0; i < 2; i++) Arm(a, i, -46f, -30f, -132f, 30f, 0f);   // hugging itself
                    Torso(a, 8f, 6f, 0f, 6f, Mathf.Sin(time * 24f) * 22f * (1f - u));
                    a[JChest].z = sh * 6f;
                    for (int i = 0; i < 2; i++) LegFlat(a, i, -4f, 4f, 14f + sh * 3f);
                    mouth = 0.2f;
                    lid = 0.5f;
                    break;
                }
                case Gesture.ShakeFist:
                {
                    float sh = Mathf.Sin(time * 14f);
                    Arm(a, 1, -152f, 22f, -82f + sh * 18f, 0f, 0f);
                    Arm(a, 0, -8f, 36f, -100f, -40f, 0f);   // hand on the hip
                    Torso(a, 8f, 6f, 6f, 6f + sh * 3f);
                    mouth = 0.4f + 0.3f * Mathf.Abs(sh);
                    break;
                }
                case Gesture.Angry:
                {
                    float st = Mathf.Sin(time * 9f);
                    for (int i = 0; i < 2; i++) LegFlat(a, i, (i == 0 ? -1f : 1f) * st * 10f, 8f, 12f + 12f * Mathf.Max(0f, st * (i == 0 ? 1f : -1f)));
                    for (int i = 0; i < 2; i++) Arm(a, i, 10f, 22f, -40f, 0f);
                    Torso(a, 12f, 6f, 8f, 10f, Mathf.Sin(time * 4f) * 10f);
                    hop = 0.03f * Mathf.Abs(st);
                    mouth = 0.5f;
                    break;
                }
                // ------------------------------------------------ romance
                case Gesture.Flirt:
                {
                    float bow = Bump(u, 0.25f, 0.8f);
                    Arm(a, 1, -46f, -10f, -122f, -56f, 0f);   // hand on the heart
                    Arm(a, 0, -30f, 36f, -30f, 20f, 0f);
                    Torso(a, 16f * bow, 4f, 4f, 6f, 0f, 14f);
                    LegFlat(a, 0, -6f, 6f, 8f + 10f * bow);
                    LegFlat(a, 1, 6f, 6f, 18f * bow);
                    mouth = 0.15f;
                    lid = 0.25f;
                    break;
                }
                case Gesture.BlowKiss:
                {
                    float send = Ease(Seg(u, 0.45f, 0.65f));
                    Arm(a, 1, Mathf.Lerp(-62f, -112f, send), 6f, Mathf.Lerp(-150f, -10f, send), Mathf.Lerp(-52f, 0f, send), 0f);
                    Arm(a, 0, -6f, 12f, -12f, 0f);
                    Torso(a, 4f + 8f * send, 2f, 0f, 4f - 10f * send, 0f, 8f);
                    lid = 0.4f * (1f - send);
                    mouth = 0.2f;
                    break;
                }
                case Gesture.Kiss:
                {
                    float lean = Ease(Seg(u, 0f, 0.3f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    for (int i = 0; i < 2; i++) Arm(a, i, -76f * lean, 26f, -56f * lean - 8f, -26f * lean);
                    Torso(a, 14f * lean, 6f * lean, 8f * lean, 6f * lean, 0f, 16f * lean);
                    LegFlat(a, 1, 8f, 6f, 10f * lean);
                    Leg(a, 0, -4f, 6f, 30f * lean, 20f * lean);   // the cute foot lift
                    _gOff = new Vector3(0f, 0f, 0.18f * lean);
                    lid = lean;
                    mouth = 0.1f;
                    break;
                }
                case Gesture.Hug:
                {
                    float k = Ease(Seg(u, 0f, 0.25f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    float sw = Mathf.Sin(time * 2.2f) * 5f * k;
                    for (int i = 0; i < 2; i++) Arm(a, i, -78f * k - 6f, 36f * k + 8f, -100f * k - 6f, -46f * k);
                    Torso(a, 8f * k, 4f * k, 4f, 4f, 22f * k, 6f * k);
                    a[JSpine].z = sw;
                    for (int i = 0; i < 2; i++) LegFlat(a, i, -4f, 6f, 8f);
                    _gOff = new Vector3(0f, 0f, 0.22f * k);
                    lid = 0.65f * k;
                    mouth = 0.1f;
                    break;
                }
                case Gesture.Propose:
                {
                    float k = Ease(Seg(u, 0f, 0.25f)) * (1f - Ease(Seg(u, 0.9f, 1f)));
                    Leg(a, 0, -88f * k, 4f, 92f * k, -4f * k);           // front foot planted
                    Leg(a, 1, 8f * k, 4f, 104f * k, 70f * k);            // knee on the ground
                    for (int i = 0; i < 2; i++) Arm(a, i, -76f * k, 10f, -22f * k, -10f, -30f * k);
                    Torso(a, 4f * k, 0f, -6f * k, -12f * k);
                    mouth = 0.25f;
                    break;
                }
                case Gesture.Shy:
                {
                    float sw = Mathf.Sin(time * 2.6f);
                    for (int i = 0; i < 2; i++) Arm(a, i, 28f, 6f, -40f, 0f);   // hands behind the back
                    Torso(a, 6f, 2f, 8f, 26f, 18f, 8f);
                    a[JHips].z = sw * 4f;
                    LegFlat(a, 0, -4f, 4f, 8f);
                    Leg(a, 1, -2f, 4f, 16f, 30f, 20f + sw * 15f);
                    lid = 0.4f;
                    mouth = 0.05f;
                    break;
                }
                case Gesture.Reject:
                {
                    float k = Ease(Seg(u, 0f, 0.2f));
                    for (int i = 0; i < 2; i++) Arm(a, i, -52f, -40f, -122f, 30f, 0f);   // arms crossed
                    Torso(a, -4f, -4f, -6f, -12f * k, 55f * k * side, 0f);
                    LegFlat(a, 0, 4f, 8f, 8f);
                    LegFlat(a, 1, -4f, 8f, 8f);
                    _gOff = new Vector3(0f, 0f, -0.15f * k);
                    lid = 0.35f;
                    break;
                }
                case Gesture.HandsToMouth:
                {
                    float k = Ease(Seg(u, 0f, 0.2f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    for (int i = 0; i < 2; i++) Arm(a, i, -58f * k, -14f, -150f * k, -40f * k, 0f);
                    Torso(a, 6f * k, 4f, 0f, -6f * k);
                    hop = 0.06f * Bump(u, 0f, 0.4f);
                    mouth = 0.8f * k;
                    break;
                }
                // ------------------------------------------------ social
                case Gesture.Joke:
                case Gesture.Explain:
                {
                    float p = Mathf.Sin(time * 4.2f), q = Mathf.Sin(time * 4.2f + 1.9f);
                    Arm(a, 1, -48f + p * 22f, 20f + p * 18f, -62f + q * 18f, -10f, -20f);
                    if (g == Gesture.Joke) Arm(a, 0, -40f + q * 20f, 22f + q * 16f, -60f + p * 16f, -10f, -20f);
                    else Arm(a, 0, -8f, 36f, -100f, -40f, 0f);
                    Torso(a, 2f, 2f, 0f, 2f + p * 4f, q * 10f);
                    mouth = 0.2f + 0.35f * Mathf.Abs(Mathf.Sin(time * 11f));
                    break;
                }
                case Gesture.Clap:
                {
                    float c = Mathf.Sin(time * 16f);
                    for (int i = 0; i < 2; i++) Arm(a, i, -62f, -4f + c * 12f, -72f, -42f, 0f);
                    Torso(a, 2f, 0f, 0f, -4f);
                    mouth = 0.5f;
                    hop = 0.02f * Mathf.Abs(c);
                    break;
                }
                case Gesture.Comfort:
                {
                    float k = Ease(Seg(u, 0f, 0.2f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    Arm(a, 1, -76f * k, 14f, -26f - Mathf.Sin(time * 3f) * 8f * k, -6f);   // hand on the shoulder
                    Arm(a, 0, -6f, 10f, -14f, 0f);
                    Torso(a, 8f * k, 4f, 6f, 10f * k, 0f, 12f * k);
                    _gOff = new Vector3(0f, 0f, 0.12f * k);
                    lid = 0.25f;
                    break;
                }
                case Gesture.Offer:
                case Gesture.Receive:
                {
                    float k = Ease(Seg(u, 0f, 0.3f));
                    float pull = g == Gesture.Receive ? Ease(Seg(u, 0.55f, 0.85f)) : 0f;
                    for (int i = 0; i < 2; i++) Arm(a, i, Mathf.Lerp(-74f * k, -40f, pull), 8f, Mathf.Lerp(-24f, -110f, pull), -16f, -34f * k * (1f - pull));
                    Torso(a, 12f * k * (1f - pull), 4f, 0f, 8f);
                    mouth = 0.3f;
                    break;
                }
                case Gesture.Nod:
                    Torso(a, 2f, 0f, 4f, 6f + Mathf.Sin(time * 9f) * 14f * (1f - u));
                    mouth = 0.15f;
                    break;
                case Gesture.ShakeHead:
                    Torso(a, 2f, 0f, 0f, 6f, Mathf.Sin(time * 10f) * 26f * (1f - u));
                    mouth = 0.1f;
                    break;
                case Gesture.Handshake:
                {
                    float k = Ease(Seg(u, 0f, 0.2f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    Arm(a, 1, -56f * k + Mathf.Sin(time * 12f) * 10f * k, 8f, -36f * k, -6f);
                    Arm(a, 0, -6f, 10f, -14f, 0f);
                    Torso(a, 8f * k, 2f, 0f, 6f);
                    _gOff = new Vector3(0f, 0f, 0.14f * k);
                    mouth = 0.3f;
                    break;
                }
                case Gesture.Shrug:
                {
                    float k = Bump(u, 0f, 1f);
                    for (int i = 0; i < 2; i++) { Shoulder(a, i, 14f * k); Arm(a, i, -22f * k, 28f * k, -72f * k, 60f * k); }
                    Torso(a, 0f, -2f, 0f, -4f, 0f, 10f * k);
                    mouth = 0.2f;
                    break;
                }
                case Gesture.Bow:
                {
                    float k = Bump(u, 0f, 1f);
                    Torso(a, 40f * k, 12f * k, 8f * k, 10f * k);
                    for (int i = 0; i < 2; i++) Arm(a, i, -10f * k, 4f, -10f, 0f);
                    for (int i = 0; i < 2; i++) LegFlat(a, i, -6f * k, 6f, 6f * k);
                    break;
                }
                case Gesture.Wave:
                    WaveArm(a, time);
                    Arm(a, 0, -4f, 10f, -10f, 0f);
                    Torso(a, 0f, 0f, 0f, -4f);
                    mouth = 0.4f;
                    break;
                // ------------------------------------------------ the divine
                case Gesture.CastUp:
                {
                    float k = Ease(Seg(u, 0f, 0.3f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    float pul = Mathf.Sin(time * 6f) * 4f;
                    for (int i = 0; i < 2; i++) Arm(a, i, -170f * k + pul, 30f * k, -10f, 0f, -20f * k);
                    Torso(a, -10f * k, -6f * k, -10f * k, -34f * k);
                    for (int i = 0; i < 2; i++) LegFlat(a, i, -4f, 10f * k, 8f);
                    hop = 0.05f * k;
                    mouth = 0.4f * k;
                    lid = 0f;
                    break;
                }
                case Gesture.CastForward:
                {
                    float k = Ease(Seg(u, 0.1f, 0.35f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    float draw = Bump(u, 0f, 0.25f);
                    for (int i = 0; i < 2; i++) Arm(a, i, -40f * draw - 96f * k, 12f, -110f * draw - 4f * k, -10f, -70f * k);
                    LegFlat(a, 0, -22f * k, 10f, 26f * k);
                    LegFlat(a, 1, 12f * k, 10f, 14f);
                    Torso(a, 6f * k, 2f, -4f, -6f);
                    _gOff = new Vector3(0f, 0f, 0.16f * k);
                    mouth = 0.5f * k;
                    break;
                }
                case Gesture.CallLightning:
                {
                    float up = Ease(Seg(u, 0f, 0.4f)), down = Ease(Seg(u, 0.45f, 0.6f)), end = 1f - Ease(Seg(u, 0.85f, 1f));
                    Arm(a, 1, Mathf.Lerp(-176f * up, -84f, down) * end, 10f, -6f, 0f, 0f);
                    Arm(a, 0, -30f * end, 60f * end, -20f, 0f);
                    Torso(a, -12f * up * (1f - down) + 10f * down, 0f, -8f * up * (1f - down), -30f * up * (1f - down) + 4f * down);
                    LegFlat(a, 0, -20f * down, 10f, 26f * down);
                    LegFlat(a, 1, 10f * down, 10f, 14f);
                    _gOff = new Vector3(0f, 0f, 0.15f * down * end);
                    mouth = 0.7f * down;
                    break;
                }
                case Gesture.Bless:
                {
                    float k = Ease(Seg(u, 0f, 0.3f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    float pul = Mathf.Sin(time * 3f) * 6f;
                    for (int i = 0; i < 2; i++) Arm(a, i, -118f * k + pul, 44f * k, -22f, 0f, -40f * k);
                    Torso(a, 6f * k, 2f, 6f, 12f * k);
                    lid = 0.5f * k;
                    mouth = 0.15f;
                    break;
                }
                case Gesture.Worship:
                {
                    float k = Ease(Seg(u, 0f, 0.15f)) * (1f - Ease(Seg(u, 0.9f, 1f)));
                    float bow = 0.5f + 0.5f * Mathf.Sin(time * 1.6f);
                    Kneel(a, 6f);
                    for (int j = CharacterRig.JUpperLegL; j <= CharacterRig.JFootR; j++) a[j] *= k;
                    Torso(a, (25f + 45f * bow) * k, 18f * bow * k, 6f, 10f * k);
                    for (int i = 0; i < 2; i++) Arm(a, i, -168f * k, 18f * k, -6f, 0f, -20f * k);
                    lid = 0.6f;
                    mouth = 0.2f + 0.2f * Mathf.Abs(Mathf.Sin(time * 5f));
                    break;
                }
                case Gesture.PrayKneel:
                {
                    float k = Ease(Seg(u, 0f, 0.2f)) * (1f - Ease(Seg(u, 0.9f, 1f)));
                    Kneel(a, 4f);
                    for (int j = CharacterRig.JUpperLegL; j <= CharacterRig.JFootR; j++) a[j] *= k;
                    for (int i = 0; i < 2; i++) Arm(a, i, -42f * k, -24f, -130f * k, 50f * k);
                    Torso(a, 6f * k, 4f, 6f, 20f * k);
                    lid = 0.8f * k;
                    mouth = 0.1f + 0.1f * Mathf.Abs(Mathf.Sin(time * 6f));
                    break;
                }
                case Gesture.Awe:
                {
                    float k = Ease(Seg(u, 0f, 0.25f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    for (int i = 0; i < 2; i++) Arm(a, i, -60f * k, -6f, -154f * k, -30f * k, 0f);   // hands on the cheeks
                    Torso(a, -6f * k, -4f, -6f, -12f * k);
                    LegFlat(a, 1, 16f * k, 8f, 10f);
                    _gOff = new Vector3(0f, 0f, -0.2f * k);
                    mouth = 0.9f * k;
                    lid = 0f;
                    break;
                }
                case Gesture.Cower:
                {
                    float k = Ease(Seg(u, 0f, 0.2f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    float tr = Mathf.Sin(time * 38f) * 1.6f;
                    for (int i = 0; i < 2; i++) { LegFlat(a, i, -78f * k, 12f, 118f * k); Arm(a, i, -150f * k + tr, 22f, -115f * k - tr, -30f * k, 0f); }
                    Torso(a, 30f * k + tr * 0.5f, 14f * k, 10f * k, 20f * k);
                    mouth = 0.25f;
                    lid = 0.5f;
                    break;
                }
                case Gesture.Cheer:
                {
                    float b = Mathf.Sin(time * 7f);
                    hop = Mathf.Abs(b) * 0.09f;
                    for (int i = 0; i < 2; i++)
                    {
                        float ph = Mathf.Sin(time * 7f + i * 0.6f);
                        Arm(a, i, -165f + ph * 12f, 25f, -30f + ph * 20f, 0f, 0f);
                        LegFlat(a, i, -6f - 8f * (1f - Mathf.Abs(b)), 4f, 10f + 16f * (1f - Mathf.Abs(b)));
                    }
                    Torso(a, -3f, -4f, 0f, -10f);
                    mouth = 0.65f;
                    break;
                }
                // ------------------------------------------------ Stage 13
                case Gesture.Dance:
                {
                    float bt = Mathf.Sin(time * 6f), sw = Mathf.Cos(time * 3f);
                    hop = Mathf.Abs(bt) * 0.07f;
                    Arm(a, 0, -100f + sw * 40f, 40f + bt * 20f, -40f, 0f, 0f);
                    Arm(a, 1, -100f - sw * 40f, 40f - bt * 20f, -40f, 0f, 0f);
                    LegFlat(a, 0, -20f * Mathf.Max(0f, bt), 6f, 30f * Mathf.Max(0f, bt));
                    LegFlat(a, 1, -20f * Mathf.Max(0f, -bt), 6f, 30f * Mathf.Max(0f, -bt));
                    Torso(a, 0f, 0f, 0f, -6f, sw * 20f, bt * 8f);
                    mouth = 0.5f;
                    break;
                }
                case Gesture.Hammer:
                {
                    float hb = Mathf.Max(0f, Mathf.Sin(time * 5f));
                    Arm(a, 1, Mathf.Lerp(-150f, -40f, hb), 10f, Mathf.Lerp(-80f, -15f, hb), -10f, 0f);
                    Arm(a, 0, -55f, 14f, -80f, -20f);
                    LegFlat(a, 0, -16f, 10f, 20f);
                    LegFlat(a, 1, 10f, 10f, 18f);
                    Torso(a, 10f + 14f * hb, 6f, 0f, 14f);
                    tool = ToolHammer;
                    break;
                }
                case Gesture.Toast:
                {
                    float tk = Bump(u, 0f, 1f);
                    Arm(a, 1, Mathf.Lerp(-40f, -150f, tk), 10f, -20f - 40f * (1f - tk), 0f, 0f);
                    Arm(a, 0, -20f, 8f, -30f);
                    Torso(a, -4f * tk, -4f * tk, -4f, -12f * tk);
                    mouth = 0.5f * tk;
                    break;
                }
                case Gesture.Preach:
                {
                    float pw = 0.5f + 0.5f * Mathf.Sin(time * 2.2f);
                    for (int i = 0; i < 2; i++) Arm(a, i, Mathf.Lerp(-80f, -130f, pw), Mathf.Lerp(50f, 30f, pw), -20f, 0f, -10f);
                    Torso(a, -4f, -6f * pw, -4f, -10f * pw, Mathf.Sin(time * 0.9f) * 25f);
                    mouth = 0.3f + 0.4f * Mathf.Abs(Mathf.Sin(time * 7f));
                    break;
                }
                case Gesture.Shoulder:   // Stage 15: carrying a coffin on the shoulders, both hands up holding it
                {
                    float k = Ease(Seg(u, 0f, 0.1f)) * (1f - Ease(Seg(u, 0.95f, 1f)));
                    for (int i = 0; i < 2; i++) Arm(a, i, -150f * k, 18f, -115f * k, 0f, -10f * k);
                    Torso(a, 4f * k, 2f, 0f, -4f * k);
                    break;
                }
                case Gesture.Pet:
                {
                    float pk = Ease(Seg(u, 0f, 0.2f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    float st = Mathf.Sin(time * 4f);
                    Kneel(a, 4f);
                    for (int j = CharacterRig.JUpperLegL; j <= CharacterRig.JFootR; j++) a[j] *= pk;
                    Arm(a, 1, -50f * pk + st * 10f, 8f, -30f * pk, -10f, 10f);
                    Arm(a, 0, -20f * pk, 8f, -20f);
                    Torso(a, 26f * pk, 8f, 6f, 16f * pk);
                    mouth = 0.3f;
                    break;
                }
                // ------------------------------------------------ everyday life
                case Gesture.Dig:
                {
                    float d = Mathf.Max(0f, Mathf.Sin(time * 4f));
                    for (int i = 0; i < 2; i++)
                    {
                        Arm(a, i, Mathf.Lerp(-110f, -26f, d), 6f, Mathf.Lerp(-50f, -10f, d), -14f, 10f);
                        LegFlat(a, i, i == 0 ? -24f : 10f, 10f, 24f + 18f * d);
                    }
                    Torso(a, 18f + 22f * d, 8f, 0f, 10f);
                    tool = ToolShovel;   // Stage 17: a real spade for digging
                    break;
                }
                // ------------------------------------------------ Stage 26: illness and self-care
                case Gesture.HerbPick:   // on the knees: one hand picks herbs from the ground, the other holds the bundle
                {
                    float hk = Ease(Seg(u, 0f, 0.15f)) * (1f - Ease(Seg(u, 0.9f, 1f)));
                    float pick = 0.5f + 0.5f * Mathf.Sin(time * 3.2f);   // 0 at the ground, 1 at the bundle
                    Kneel(a, 4f);
                    for (int j = CharacterRig.JUpperLegL; j <= CharacterRig.JFootR; j++) a[j] *= hk;
                    Arm(a, 1, Mathf.Lerp(-34f, -72f, pick) * hk, 10f, Mathf.Lerp(-12f, -96f, pick) * hk, -14f * pick, 22f * (1f - pick));
                    Arm(a, 0, -52f * hk, 18f, -88f * hk, 20f, -10f);
                    Torso(a, (36f - 12f * pick) * hk, 8f, 6f, 20f * hk, 8f * Mathf.Sin(time * 1.1f));
                    lid = 0.35f;
                    break;
                }
                case Gesture.GrindHerbs:   // on the knees over a pot: the pestle circles, the other hand steadies the pot
                {
                    float gk = Ease(Seg(u, 0f, 0.15f)) * (1f - Ease(Seg(u, 0.9f, 1f)));
                    float gc = Mathf.Sin(time * 5f), gs = Mathf.Cos(time * 5f);
                    Kneel(a, 4f);
                    for (int j = CharacterRig.JUpperLegL; j <= CharacterRig.JFootR; j++) a[j] *= gk;
                    Arm(a, 1, (-58f + gc * 9f) * gk, 12f + gs * 8f, (-68f + gs * 12f) * gk, -24f, 0f);
                    Arm(a, 0, -48f * gk, 14f, -82f * gk, 26f, 0f);
                    Torso(a, (22f + gc * 3f) * gk, 6f, 6f, 22f * gk);
                    tool = ToolStick;   // the pestle
                    lid = 0.3f;
                    break;
                }
                case Gesture.DrinkRemedy:   // both hands lift the bowl to the mouth, the head tips back for the sip
                {
                    float dk = Ease(Seg(u, 0f, 0.25f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    float sip = Ease(Seg(u, 0.3f, 0.5f)) * (1f - Ease(Seg(u, 0.72f, 0.88f)));
                    for (int i = 0; i < 2; i++) Arm(a, i, (-72f - 28f * sip) * dk, -8f, (-118f - 12f * sip) * dk, -40f, 0f);
                    Torso(a, -2f * dk, -4f * sip, -6f * sip, -20f * sip);
                    mouth = 0.35f * sip;
                    lid = 0.55f * sip;
                    break;
                }
                case Gesture.Feverish:   // a hand on the hot forehead, the other arm round the body, shivering
                {
                    float fk = Ease(Seg(u, 0f, 0.2f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    float tr = Mathf.Sin(time * 30f) * 1.5f;
                    Arm(a, 1, -150f * fk + tr, 30f, -140f * fk, -20f, 0f);
                    Arm(a, 0, -22f * fk + tr, 34f, -70f * fk, 34f, 0f);
                    Torso(a, 10f * fk + tr * 0.4f, 6f, 6f, 12f * fk, 0f, 8f * fk);
                    lid = 0.6f;
                    mouth = 0.15f;
                    break;
                }
                case Gesture.Cough:   // bends forward in fits, fist to the mouth
                {
                    float ck = Bump(u, 0f, 1f);
                    float fit = Mathf.Max(0f, Mathf.Sin(time * 14f)) * Mathf.Max(0f, Mathf.Sin(time * 2.2f + 0.5f));
                    Arm(a, 1, -60f * ck, -6f, -146f * ck, -36f, -18f);
                    Arm(a, 0, -14f, 12f, -30f, 10f);
                    Torso(a, (10f + 24f * fit) * ck, 10f * fit, 6f, 14f * fit * ck);
                    mouth = 0.5f * fit;
                    lid = 0.6f * fit;
                    break;
                }
                case Gesture.BandageSelf:   // on the knees: one forearm held out, the other hand winds a cloth round it
                {
                    float bk = Ease(Seg(u, 0f, 0.15f)) * (1f - Ease(Seg(u, 0.9f, 1f)));
                    float wind = time * 4.5f;
                    Kneel(a, 4f);
                    for (int j = CharacterRig.JUpperLegL; j <= CharacterRig.JFootR; j++) a[j] *= bk;
                    Arm(a, 0, -55f * bk, 20f, -70f * bk, 30f, 0f);
                    Arm(a, 1, (-62f + Mathf.Sin(wind) * 14f) * bk, 10f + Mathf.Cos(wind) * 14f, (-78f + Mathf.Cos(wind) * 12f) * bk, -30f, 0f);
                    Torso(a, 18f * bk, 6f, 6f, 22f * bk, -10f);
                    lid = 0.3f;
                    break;
                }
                case Gesture.Mourn:
                {
                    float k = Ease(Seg(u, 0f, 0.15f)) * (1f - Ease(Seg(u, 0.9f, 1f)));
                    float sob = Mathf.Max(0f, Mathf.Sin(time * 7f)) * Mathf.Max(0f, Mathf.Sin(time * 0.9f));
                    Kneel(a, 6f);
                    for (int j = CharacterRig.JUpperLegL; j <= CharacterRig.JFootR; j++) a[j] *= k;
                    for (int i = 0; i < 2; i++) Arm(a, i, -60f * k, -6f, -140f * k, -36f, -18f);   // hands over the face
                    Torso(a, (24f + sob * 6f) * k, 12f, 8f, 24f * k);
                    for (int i = 0; i < 2; i++) Shoulder(a, i, 6f + sob * 6f);
                    lid = 0.9f;
                    mouth = 0.2f * sob;
                    break;
                }
                case Gesture.Stretch:
                {
                    float k = Bump(u, 0f, 1f);
                    for (int i = 0; i < 2; i++) Arm(a, i, -176f * k, 16f * k, -10f, 0f, -20f * k);
                    Torso(a, -10f * k, -8f * k, -6f * k, -16f * k);
                    hop = 0.04f * k;
                    lid = 0.7f * k;
                    mouth = 0.6f * k;
                    break;
                }
                case Gesture.Yawn:
                {
                    float k = Bump(u, 0f, 1f);
                    Arm(a, 1, -62f * k, 10f, -150f * k, -46f * k, 0f);
                    Arm(a, 0, -10f, 12f, -14f, 0f);
                    Torso(a, -4f * k, -4f, -6f * k, -22f * k);
                    lid = 0.85f * k;
                    mouth = k;
                    break;
                }
                case Gesture.ScratchHead:
                {
                    float k = Ease(Seg(u, 0f, 0.2f)) * (1f - Ease(Seg(u, 0.85f, 1f)));
                    Arm(a, 1, -150f * k, 34f * k, -140f * k, -20f, Mathf.Sin(time * 14f) * 20f * k);
                    Arm(a, 0, -4f, 10f, -10f, 0f);
                    Torso(a, 2f, 0f, 2f, 6f, 10f * k, 12f * k);
                    lid = 0.2f;
                    break;
                }
            }
        }
    }
}
