using UnityEngine;
using VillageLife.Graphics;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Possession
{
    /// <summary>
    /// Stage 12: what the god's body does is visible. Strikes have a wind-up and an impact (fists: jab, hook,
    /// uppercut or kick by combo; club smash, spear thrust, sword slash by the village's weapons), the victim
    /// flinches or staggers on the impact frame with sparks and a damage number, opponents swing before their
    /// blow lands (block, dodge and miss are shown), pranks, flirting, kisses, hugs, proposals and every Tab
    /// action have their own gestures for both people.
    /// </summary>
    public sealed partial class PossessionController
    {
        static readonly Color DamageColor = new Color(1f, 0.35f, 0.3f);
        static readonly Color GoodColor = new Color(1f, 0.9f, 0.45f);
        static readonly Color LoveColor = new Color(1f, 0.45f, 0.6f);

        Gesture StrikeFor(SettlementData home, int combo)
        {
            if (home != null)
            {
                if (TechTree.Has(home, TechId.Iron) || TechTree.Has(home, TechId.Bronze)) return combo >= 3 ? Gesture.Smash : Gesture.Slash;
                if (TechTree.Has(home, TechId.Hunting)) return combo >= 3 ? Gesture.Smash : Gesture.Thrust;
                if (TechTree.Has(home, TechId.StoneTools)) return combo == 2 ? Gesture.Hook : Gesture.Smash;
            }
            switch (combo)
            {
                case 2: return Gesture.Hook;
                case 3: return Random.value < 0.5f ? Gesture.Uppercut : Gesture.Kick;
                default: return Gesture.Punch;
            }
        }

        static float ImpactDelay(Gesture g) => VillagerView.DefaultDuration(g) * (g == Gesture.Smash || g == Gesture.Slash ? 0.5f : 0.44f);

        static Gesture NpcStrike(VillagerData o)
        {
            float r = Random.value;
            return r < 0.4f ? Gesture.Punch : r < 0.7f ? Gesture.Hook : r < 0.85f ? Gesture.Uppercut : Gesture.Kick;
        }

        Vector3 ChestOf(VillagerData v)
        {
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var st = sp.StageOf(v.AgeYears);
            float chestH = 1.12f * sp.BodyScale * (st == LifeStage.Child ? 0.56f : st == LifeStage.Teen ? 0.84f : 1f);
            var view = _settlements.GetView(v.Id);
            Vector3 up = v.Position.normalized;
            if (view != null) return view.transform.position + view.transform.up * chestH;
            _planet.TryGetGround(up, out var g, out _);
            return g + up * chestH;
        }

        /// <summary>The visible part of the player's blow at a person: victim reaction, sparks, number.</summary>
        void ShowStrikeOnVillager(VillagerData o, float damage, bool killed, bool heavy, float impact)
        {
            Vector3 up = o.Position.normalized;
            Vector3 at = ChestOf(o);
            GestureFx.Hit(at, up, heavy || killed, impact);
            if (damage > 0.5f) FloatingText.Spawn(at, up, "-" + Mathf.RoundToInt(damage), DamageColor, heavy ? 24 : 19, impact);
            if (killed) { FloatingText.Spawn(at, up, "Смертельний удар!", DamageColor, 20, impact + 0.2f); return; }
            VillagerView.Play(o.Id, heavy ? Gesture.HeavyHit : Gesture.HitReact, 0f, impact, _target.Id);
            if (heavy) GestureFx.Stars(at + up * 0.55f, up, impact + 0.2f);
        }

        void ShowStrikeOnAnimal(Vector3 animalPos, float impact)
        {
            Vector3 up = animalPos.normalized;
            _planet.TryGetGround(up, out var g, out _);
            GestureFx.Hit(g + up * 0.7f, up, false, impact);
        }

        /// <summary>An opponent's swing: the gesture now, the blow (EnemyHit) lands at the impact frame.</summary>
        float StartEnemySwing(VillagerData o)
        {
            var g = NpcStrike(o);
            VillagerView.Play(o.Id, g, 0f, 0f, _target.Id);
            return ImpactDelay(g);
        }

        // ---------------------------------------------------------------- pranks and romance

        void PullClose(VillagerData o, float dist)
        {
            float R = _planet.Data.Radius;
            float d = SphericalMath.ArcDistance(o.Position, _target.Position, R);
            if (d <= dist + 0.05f) return;
            Vector3 p = SphericalMath.MoveTowards(_target.Position, o.Position, dist / R);
            if (_planet.Data.IsWater(p)) return;
            o.PreviousPosition = o.Position;
            o.Position = o.Destination = p;
        }

        void PrankGestures(VillagerData o, PrankType t, bool angry)
        {
            int me = _target.Id;
            Vector3 up = o.Position.normalized;
            Vector3 at = ChestOf(o);
            switch (t)
            {
                case PrankType.HideTools:
                    VillagerView.Play(me, Gesture.PrankHide, 0f, 0f, o.Id);
                    VillagerView.Play(o.Id, Gesture.ScratchHead, 0f, 0.6f);
                    break;
                case PrankType.FrogInBed:
                    VillagerView.Play(me, Gesture.PrankThrow, 0f, 0f, o.Id);
                    VillagerView.Play(o.Id, Gesture.Startled, 0f, 0.55f, me);
                    FloatingText.Spawn(at, up, "Ква!", new Color(0.5f, 0.9f, 0.4f), 20, 0.5f);
                    break;
                case PrankType.Splash:
                    VillagerView.Play(me, Gesture.PrankSplash, 0f, 0f, o.Id);
                    GestureFx.Splash(at, up, 0.55f);
                    VillagerView.Play(o.Id, Gesture.WetShake, 0f, 0.6f);
                    break;
                case PrankType.Gossip:
                    VillagerView.Play(me, Gesture.Whisper, 0f, 0f, o.Id);
                    VillagerView.Play(o.Id, Gesture.HandsToMouth, 0f, 0.9f, me);
                    break;
                case PrankType.StealFood:
                    VillagerView.Play(me, Gesture.Snatch, 0f, 0f, o.Id);
                    VillagerView.Play(o.Id, Gesture.ShakeFist, 0f, 0.6f, me);
                    break;
                default:
                    VillagerView.Play(me, Gesture.KickScatter, 0f, 0f, o.Id);
                    VillagerView.Play(o.Id, Gesture.Angry, 0f, 0.6f, me);
                    break;
            }
            if (angry)
            {
                VillagerView.Queue(o.Id, Gesture.Shove, 0f, me);
                GestureFx.Anger(ChestOf(o) + up * 0.6f, up, 0.7f);
                VillagerView.Queue(me, Gesture.Stumble);
            }
            else VillagerView.Queue(me, Gesture.PointLaugh, 0f, o.Id);
        }

        void RomanceGestures(VillagerData o, RomanceResult result)
        {
            int me = _target.Id;
            Vector3 up = o.Position.normalized;
            Vector3 mid = (ChestOf(o) + ChestOf(_target)) * 0.5f + up * 0.6f;
            switch (result)
            {
                case RomanceResult.Spouse:
                case RomanceResult.Affair:
                    PullClose(o, 0.62f);
                    VillagerView.Play(me, Gesture.Kiss, 0f, 0f, o.Id);
                    VillagerView.Play(o.Id, Gesture.Kiss, 0f, 0.05f, me);
                    GestureFx.Hearts(mid, up, result == RomanceResult.Spouse ? 5 : 3, 0.5f);
                    break;
                case RomanceResult.Married:
                    VillagerView.Play(me, Gesture.Propose, 0f, 0f, o.Id);
                    VillagerView.Play(o.Id, Gesture.HandsToMouth, 0f, 0.8f, me);
                    VillagerView.Queue(o.Id, Gesture.Hug, 0f, me);
                    VillagerView.Queue(me, Gesture.Hug, 0f, o.Id);
                    GestureFx.Hearts(mid, up, 9, 1.4f);
                    GestureFx.Sparkles(mid - up * 0.6f, up, new Color(1f, 0.85f, 0.5f), 14, 2.2f, 1.4f);
                    FloatingText.Spawn(mid, up, "Так!", LoveColor, 24, 1.3f);
                    break;
                case RomanceResult.Kin:
                    VillagerView.Play(me, Gesture.Hug, 0f, 0f, o.Id);
                    VillagerView.Play(o.Id, Gesture.Hug, 0f, 0.05f, me);
                    PullClose(o, 0.75f);
                    break;
                case RomanceResult.Flirt:
                {
                    VillagerView.Play(me, Random.value < 0.5f ? Gesture.Flirt : Gesture.BlowKiss, 0f, 0f, o.Id);
                    float rel = SocialUtil.ValueOf(o, me);
                    if (rel >= 15f) { VillagerView.Play(o.Id, Gesture.Shy, 0f, 0.7f, me); GestureFx.Hearts(mid, up, 2, 0.8f); }
                    else { VillagerView.Play(o.Id, Gesture.Reject, 0f, 0.7f, me); FloatingText.Spawn(ChestOf(o) + up * 0.6f, up, "Пф!", new Color(0.8f, 0.8f, 0.85f), 18, 0.7f); }
                    break;
                }
            }
        }

        void ActGestures(AvatarAct act, VillagerData o, bool provoked)
        {
            int me = _target.Id;
            Vector3 up = o.Position.normalized;
            Vector3 at = ChestOf(o);
            switch (act)
            {
                case AvatarAct.Joke: VillagerView.Play(me, Gesture.Joke, 0f, 0f, o.Id); VillagerView.Play(o.Id, Gesture.Laugh, 0f, 1.2f, me); break;
                case AvatarAct.Hug: PullClose(o, 0.75f); VillagerView.Play(me, Gesture.Hug, 0f, 0f, o.Id); VillagerView.Play(o.Id, Gesture.Hug, 0f, 0.05f, me); GestureFx.Hearts(at + up * 0.6f, up, 2, 0.6f); break;
                case AvatarAct.Praise: VillagerView.Play(me, Gesture.Clap, 0f, 0f, o.Id); VillagerView.Play(o.Id, Gesture.Bow, 0f, 0.6f, me); break;
                case AvatarAct.Comfort: PullClose(o, 0.9f); VillagerView.Play(me, Gesture.Comfort, 0f, 0f, o.Id); VillagerView.Play(o.Id, Gesture.Nod, 0f, 0.8f, me); break;
                case AvatarAct.Gift: VillagerView.Play(me, Gesture.Offer, 0f, 0f, o.Id); VillagerView.Play(o.Id, Gesture.Receive, 0f, 0.4f, me); VillagerView.Queue(o.Id, Gesture.Bow, 0f, me); break;
                case AvatarAct.Teach: VillagerView.Play(me, Gesture.Explain, 0f, 0f, o.Id); VillagerView.Play(o.Id, Gesture.Nod, 0f, 1f, me); break;
                case AvatarAct.Reconcile: PullClose(o, 0.95f); VillagerView.Play(me, Gesture.Handshake, 0f, 0f, o.Id); VillagerView.Play(o.Id, Gesture.Handshake, 0f, 0.05f, me); break;
                case AvatarAct.Bless:
                    VillagerView.Play(me, Gesture.Bless, 0f, 0f, o.Id);
                    VillagerView.Play(o.Id, Gesture.PrayKneel, 2.2f, 0.4f, me);
                    GestureFx.Sparkles(at - up * 1.1f, up, new Color(1f, 0.88f, 0.5f), 16, 2f, 0.3f);
                    break;
                case AvatarAct.Gossip: VillagerView.Play(me, Gesture.Whisper, 0f, 0f, o.Id); VillagerView.Play(o.Id, Gesture.HandsToMouth, 0f, 1f, me); break;
                case AvatarAct.Insult:
                    VillagerView.Play(me, Gesture.ShakeFist, 0f, 0f, o.Id);
                    VillagerView.Play(o.Id, provoked ? Gesture.Angry : Gesture.Reject, 0f, 0.5f, me);
                    GestureFx.Anger(at + up * 0.6f, up, 0.6f);
                    break;
                case AvatarAct.Rob: VillagerView.Play(me, Gesture.Snatch, 0f, 0f, o.Id); VillagerView.Play(o.Id, Gesture.Startled, 0f, 0.5f, me); VillagerView.Queue(o.Id, Gesture.ShakeFist, 0f, me); break;
            }
        }
    }
}
