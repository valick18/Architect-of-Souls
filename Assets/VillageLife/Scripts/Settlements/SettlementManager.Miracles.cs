using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    public enum MiracleKind { Heal, Lightning, Resurrect, Blessing, Fire, Bread, Calm,
        // Stage 13
        Rain, Harvest, Sermon, Tame }

    /// <summary>
    /// Stage 12: how people react to a miracle they see. Kind miracles (healing, resurrection, a child's blessing,
    /// bread, calm) make witnesses kneel and worship, gasp in awe or cheer; a resurrection also terrifies some of
    /// them, who run away. Harmful miracles (lightning, fire) scatter the timid, make others beg for mercy, and the
    /// brave relatives and friends of the victim may turn on the god's body. Reactions shape faith, happiness and
    /// how the village thinks of the person whose body the god wears.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float MiracleSight = 18f;

        static bool Benevolent(MiracleKind k) => k != MiracleKind.Lightning && k != MiracleKind.Fire;

        /// <summary>Returns how many people saw it. Brave witnesses who want to fight the doer go into attackers.</summary>
        public int MiracleWitnesses(VillagerData doer, Vector3 at, MiracleKind kind, VillagerData target, List<VillagerData> attackers = null)
        {
            float R = _planet.Data.Radius;
            int seen = 0, worship = 0, fled = 0, angry = 0;
            bool good = Benevolent(kind);
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var o = _villagerList[i];
                if (o == doer || o == target || !o.Alive || o.Possessed || o.Carried || o.CampaignId != 0 || o.Undertaker) continue;
                float d = SphericalMath.ArcDistance(o.Position, at, R);
                if (d > MiracleSight) continue;
                bool asleep = o.Action == ActionType.Sleep && o.Phase == ActionPhase.Performing;
                if (asleep) continue;
                seen++;
                var t = o.Traits;
                float brave = t != null ? t.Bravery : 0.5f, aggr = t != null ? t.Aggression : 0.3f;
                double roll = _rng.NextDouble();
                o.LookAt = at;
                o.HasLookAt = true;
                var rt = GetRuntime(o.SettlementId);
                if (good)
                {
                    o.Happiness = Mathf.Min(100f, o.Happiness + (kind == MiracleKind.Resurrect ? 12f : 6f));
                    if (doer != null) SocialUtil.Change(o, doer, 6f);
                    if (kind == MiracleKind.Resurrect && roll < 0.22 + (1f - brave) * 0.2f)
                    {
                        Flee(o, rt, at, 14f);
                        VillagerView.Play(o.Id, Gesture.Startled, 0f, Random.value * 0.3f, -1);
                        fled++;
                        continue;
                    }
                    if (roll < 0.55)
                    {
                        VillagerView.Play(o.Id, roll < 0.3 ? Gesture.Worship : Gesture.PrayKneel, 3.5f + Random.value * 2f, Random.value * 0.6f, doer != null ? doer.Id : -1);
                        HoldVillager(o, 12f, at);   // Stage 14: kneels where it stands
                        worship++;
                    }
                    else if (roll < 0.82) { VillagerView.Play(o.Id, Gesture.Awe, 0f, Random.value * 0.4f, doer != null ? doer.Id : -1); HoldVillager(o, 4f, at); }
                    else VillagerView.Play(o.Id, Gesture.Cheer, 2f, Random.value * 0.4f);
                }
                else
                {
                    o.Happiness = Mathf.Max(0f, o.Happiness - 8f);
                    bool close = target != null && (o.SpouseId == target.Id || SocialUtil.Related(o, target) || SocialUtil.ValueOf(o, target.Id) >= 45f);
                    if (doer != null) SocialUtil.Change(o, doer, close ? -25f : -8f);
                    if (close && brave + aggr > 1.0f && attackers != null && SpeciesRegistry.Get(o.SpeciesId).StageOf(o.AgeYears) >= LifeStage.Teen)
                    {
                        attackers.Add(o);
                        VillagerView.Play(o.Id, Gesture.ShakeFist, 0f, 0.2f, doer != null ? doer.Id : -1);
                        angry++;
                        continue;
                    }
                    if (roll < 0.35 + (1f - brave) * 0.4f)
                    {
                        Flee(o, rt, at, 16f);
                        fled++;
                    }
                    else if (roll < 0.8)
                    {
                        o.SetNeed(NeedType.Safety, Mathf.Min(o.Need(NeedType.Safety), 30f));
                        VillagerView.Play(o.Id, Gesture.PrayKneel, 3f, Random.value * 0.4f, doer != null ? doer.Id : -1);
                        HoldVillager(o, 10f, at);
                        worship++;
                    }
                    else { VillagerView.Play(o.Id, Gesture.Cower, 2.5f, Random.value * 0.3f); HoldVillager(o, 6f, at); }
                }
            }
            if (seen > 0)
            {
                FaithSink?.Invoke(good ? worship * 0.8f + seen * 0.3f : worship * 0.5f + fled * 0.3f);
                Vector3 up = at.normalized;
                _planet.TryGetGround(up, out var g, out _);
                string cry = good ? (kind == MiracleKind.Resurrect ? "Мертвий ожив!" : "Диво!") : (fled > worship ? "Рятуйтеся!" : "Помилуй!");
                FloatingText.Spawn(g + up * 2.2f, up, cry, good ? new Color(1f, 0.9f, 0.45f) : new Color(1f, 0.5f, 0.4f), 22, 0.3f, 1.8f);
            }
            return seen;
        }

        void Flee(VillagerData o, SettlementRuntime rt, Vector3 from, float dist)
        {
            o.SetNeed(NeedType.Safety, 0f);
            if (rt == null) return;
            float R = _planet.Data.Radius;
            Vector3 away = SphericalMath.ProjectTangent(o.Position - from, o.Position, Vector3.forward);
            Vector3 spot = SphericalMath.Rotate(o.Position.normalized, away, dist / R);
            if (!_planet.Data.IsWater(spot)) _brain.OrderMove(o, rt, spot);
        }

        // ---------------------------------------------------------------- the miracles themselves

        /// <summary>A healing touch: health, sickness and strength restored.</summary>
        public void MiracleHeal(VillagerData who)
        {
            who.Health = Mathf.Min(100f, who.Health + 55f);
            who.Sick = false;
            who.SickHours = 0f;
            who.SetNeed(NeedType.Rest, who.Need(NeedType.Rest) + 30f);
            who.Happiness = Mathf.Min(100f, who.Happiness + 12f);
        }

        /// <summary>A child for a woman: with her husband / lover, else with the god's body. False when impossible.</summary>
        public bool MiracleChild(VillagerData woman, VillagerData godBody, out string message)
        {
            message = null;
            var sp = SpeciesRegistry.Get(woman.SpeciesId);
            if (woman.Gender != Gender.Female) { message = "Благословити дитям можна жінку"; return false; }
            if (sp.StageOf(woman.AgeYears) != LifeStage.Adult) { message = woman.FirstName + ": для цього потрібна доросла жінка (не дитина і не літня)"; return false; }
            if (woman.Pregnant) { message = woman.FirstName + " вже чекає дитину"; return false; }
            if (woman.IsCaptive) { message = woman.FirstName + " у полоні: це благословення неможливе"; return false; }
            int father = woman.SpouseId >= 0 && GetVillager(woman.SpouseId) != null ? woman.SpouseId :
                         woman.LoverId >= 0 && GetVillager(woman.LoverId) != null ? woman.LoverId :
                         godBody != null && godBody.Gender == Gender.Male ? godBody.Id : -1;
            woman.Pregnant = true;
            woman.PregnancyYears = 0f;
            woman.PregnancyFatherId = father;
            woman.BirthCooldownYears = 0f;
            woman.Happiness = Mathf.Min(100f, woman.Happiness + 20f);
            var f = GetVillager(father);
            message = woman.FirstName + " отримала благословення: вона чекає дитину" + (f != null && f != godBody ? " від " + f.FirstName : "") + "!";
            return true;
        }

        /// <summary>Bread from the sky for the village stock.</summary>
        public float MiracleBread(VillagerData near)
        {
            var rt = GetRuntime(near.SettlementId);
            if (rt == null) return 0f;
            float amount = 8f + rt.Population * 1.5f;
            rt.Stock.Berries += amount;
            return amount;
        }

        /// <summary>Ends the village fistfights near a point. Returns how many fights stopped.</summary>
        public int MiracleCalm(Vector3 at, float radius)
        {
            float R = _planet.Data.Radius;
            int n = 0;
            for (int i = _fistfights.Count - 1; i >= 0; i--)
            {
                var f = _fistfights[i];
                if (f.A == null || SphericalMath.ArcDistance(f.A.Position, at, R) > radius) continue;
                f.Minutes = 0f;
                if (f.A != null && f.B != null) { SocialUtil.Change(f.A, f.B, 15f); SocialUtil.Change(f.B, f.A, 15f); }
                n++;
            }
            foreach (var o in _villagerList)
                if (o.Alive && SphericalMath.ArcDistance(o.Position, at, R) < radius)
                {
                    o.SetNeed(NeedType.Safety, Mathf.Max(o.Need(NeedType.Safety), 70f));
                    o.Happiness = Mathf.Min(100f, o.Happiness + 4f);
                }
            return n;
        }

        /// <summary>
        /// Stage 13: the god in a human body preaches. Everyone awake nearby stops and listens: most kneel or nod,
        /// a few devout ones worship, a sceptic shrugs. Happiness, company and the faith grow; listeners like the preacher.
        /// </summary>
        public int MiracleSermon(VillagerData preacher, float radius)
        {
            float R = _planet.Data.Radius;
            int n = 0, devout = 0;
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var o = _villagerList[i];
                if (o == preacher || !o.Alive || o.Possessed || o.Carried || o.CampaignId != 0 || o.Undertaker) continue;
                if (o.Action == ActionType.Sleep && o.Phase == ActionPhase.Performing) continue;
                if (SphericalMath.ArcDistance(o.Position, preacher.Position, R) > radius) continue;
                n++;
                o.LookAt = preacher.Position;
                o.HasLookAt = true;
                HoldVillager(o, 14f, preacher.Position);   // Stage 14: listens without wandering off
                o.Happiness = Mathf.Min(100f, o.Happiness + 8f);
                o.SetNeed(NeedType.Social, Mathf.Min(100f, o.Need(NeedType.Social) + 20f));
                SocialUtil.Change(o, preacher, 5f);
                double roll = _rng.NextDouble();
                float delay = Random.value * 0.8f;
                if (roll < 0.4) VillagerView.Play(o.Id, Gesture.PrayKneel, 5f, delay, preacher.Id);
                else if (roll < 0.7) VillagerView.Play(o.Id, Gesture.Nod, 0f, delay, preacher.Id);
                else if (roll < 0.9) { VillagerView.Play(o.Id, Gesture.Worship, 5f, delay, preacher.Id); devout++; }
                else VillagerView.Play(o.Id, Gesture.Shrug, 0f, delay, preacher.Id);
            }
            if (n > 0)
            {
                FaithSink?.Invoke(n * 0.6f + devout * 0.6f);
                Vector3 up = preacher.Position.normalized;
                _planet.TryGetGround(up, out var g, out _);
                FloatingText.Spawn(g + up * 2.4f, up, "Амінь!", new Color(1f, 0.9f, 0.5f), 20, 1.2f, 1.6f);
            }
            return n;
        }
    }
}
