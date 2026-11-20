using UnityEngine;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Jobs;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 9: social actions of the god in a human body (Tab menu in possession): joke, hug, praise, insult,
    /// share food or the load in your hands, teach a craft, make peace, gossip, rob, comfort, bless.
    /// Each action changes relations, needs and happiness, may be seen by witnesses and may provoke a fight.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float AvatarWitnessRange = 8f;

        /// <summary>Short label of a social action for the menu, or null when it makes no sense with this person.</summary>
        public string AvatarActLabel(VillagerData v, VillagerData o, AvatarAct act)
        {
            if (v == null || o == null || !o.Alive) return null;
            bool child = IsChild(o);
            float rel = SocialUtil.ValueOf(v, o.Id);
            switch (act)
            {
                case AvatarAct.Joke: return "Пожартувати";
                case AvatarAct.Hug: return "Обійняти";
                case AvatarAct.Praise: return "Похвалити";
                case AvatarAct.Insult: return child ? null : "Образити";
                case AvatarAct.Gift: return v.CarryAmount > 0f ? "Віддати ношу (" + ResourceInfo.GetName(v.CarryType) + ")" : "Поділитися їжею";
                case AvatarAct.Teach: return child || BestTeachSkill(v, o) < 0 ? null : "Навчити ремесла";
                case AvatarAct.Reconcile: return rel < 0f ? "Помиритися" : null;
                case AvatarAct.Gossip: return child ? null : "Розпустити плітку";
                case AvatarAct.Rob: return child ? null : o.CarryAmount > 0f ? "Відібрати ношу" : "Пограбувати";
                case AvatarAct.Comfort: return "Розрадити";
                case AvatarAct.Bless: return "Благословити (втомлює)";
            }
            return null;
        }

        static int BestTeachSkill(VillagerData v, VillagerData o)
        {
            int best = -1, gap = 0;
            for (int i = 0; i < SkillInfo.Count; i++)
            {
                int d = v.SkillLevel((SkillType)i) - o.SkillLevel((SkillType)i);
                if (d > gap) { gap = d; best = i; }
            }
            return best;
        }

        void WitnessesSee(VillagerData doer, VillagerData target, float delta)
        {
            float R = _planet.Data.Radius;
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var w = _villagerList[i];
                if (w == doer || w == target || !w.Alive) continue;
                if (SphericalMath.ArcDistance(w.Position, doer.Position, R) > AvatarWitnessRange) continue;
                SocialUtil.Change(w, doer, delta);
            }
        }

        /// <summary>Performs a social action. provoked: the person is angry enough to fight now.</summary>
        public bool GodAvatarSocial(VillagerData v, VillagerData o, AvatarAct act, out string message, out bool provoked)
        {
            message = null;
            provoked = false;
            if (v == null || o == null || !o.Alive) return false;
            float rel = SocialUtil.ValueOf(v, o.Id);
            var to = o.Traits;
            bool family = o.Id == v.SpouseId || SocialUtil.Related(v, o);
            SocialUtil.CountMeeting(v, o);
            o.LookAt = v.Position;
            o.HasLookAt = true;
            switch (act)
            {
                case AvatarAct.Joke:
                {
                    double chance = 0.4 + (v.Traits != null ? v.Traits.Sociability * 0.4 : 0.2) + (rel > 20f ? 0.1 : 0.0);
                    if (_rng.NextDouble() < chance)
                    {
                        SocialUtil.Change(v, o, 6f);
                        v.SetNeed(NeedType.Social, v.Need(NeedType.Social) + 15f);
                        o.SetNeed(NeedType.Social, o.Need(NeedType.Social) + 15f);
                        o.Happiness = Mathf.Min(100f, o.Happiness + 4f);
                        WitnessesSee(v, o, 2f);
                        message = o.FirstName + " сміється! Усі навколо усміхаються.";
                    }
                    else { SocialUtil.Change(v, o, -3f); message = "Жарт не вдався. " + o.FirstName + " ніяково мовчить."; }
                    return true;
                }
                case AvatarAct.Hug:
                    if (rel >= 30f || family)
                    {
                        SocialUtil.Change(v, o, 8f);
                        v.SetNeed(NeedType.Social, v.Need(NeedType.Social) + 20f);
                        o.SetNeed(NeedType.Social, o.Need(NeedType.Social) + 20f);
                        o.Happiness = Mathf.Min(100f, o.Happiness + 5f);
                        message = o.FirstName + " тепло обіймає вас";
                    }
                    else { SocialUtil.Change(v, o, -6f); message = o.FirstName + " відсторонюється: ви ще не такі близькі"; }
                    return true;
                case AvatarAct.Praise:
                    SocialUtil.Change(v, o, 5f);
                    o.Happiness = Mathf.Min(100f, o.Happiness + 6f);
                    message = o.FirstName + " зніяковів(ла) від похвали, але радий(а)";
                    return true;
                case AvatarAct.Insult:
                    SocialUtil.Change(v, o, -15f);
                    o.Happiness = Mathf.Max(0f, o.Happiness - 8f);
                    WitnessesSee(v, o, -3f);
                    provoked = to != null && to.Aggression + to.Bravery > 1.0f && o.Health > 30f;
                    message = provoked ? o.FirstName + " не стерпить образи й кидається на вас!" : o.FirstName + " ображено відходить";
                    if (o.SettlementId != v.SettlementId)
                    {
                        var sv = GetSettlement(v.SettlementId);
                        var so = GetSettlement(o.SettlementId);
                        AddGrievance(so, sv, 5f, "образа від " + v.FullName);
                    }
                    return true;
                case AvatarAct.Gift:
                    if (v.CarryAmount > 0f)
                    {
                        float amount = v.CarryAmount;
                        var ort = GetRuntime(o.SettlementId);
                        if (ort != null) ort.Stock.Add(v.CarryType, amount);
                        v.CarryAmount = 0f;
                        SocialUtil.Change(v, o, 8f + amount * 1.5f);
                        o.Happiness = Mathf.Min(100f, o.Happiness + 6f);
                        if (o.SettlementId != v.SettlementId)
                        {
                            var sv = GetSettlement(v.SettlementId);
                            var so = GetSettlement(o.SettlementId);
                            if (AreInContact(sv, so)) ChangeRelation(sv, so, 2f);
                        }
                        message = o.FirstName + " дякує за дарунок! Він піде на склад «" + (ort != null ? ort.Data.Name : "") + "»";
                        return true;
                    }
                    if (v.Need(NeedType.Food) < 40f) { message = "Ви самі голодні: нема чим ділитися"; return false; }
                    v.SetNeed(NeedType.Food, v.Need(NeedType.Food) - 20f);
                    o.SetNeed(NeedType.Food, o.Need(NeedType.Food) + 25f);
                    SocialUtil.Change(v, o, 10f);
                    message = "Ви поділилися їжею з " + o.FirstName;
                    return true;
                case AvatarAct.Teach:
                {
                    int skill = BestTeachSkill(v, o);
                    if (skill < 0) { message = "Вам нема чого навчити " + o.FirstName; return false; }
                    o.AddXp((SkillType)skill, 40f);
                    SocialUtil.Change(v, o, 6f);
                    o.Happiness = Mathf.Min(100f, o.Happiness + 3f);
                    v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) - 8f);
                    message = "Ви вчите " + o.FirstName + " ремесла: " + SkillInfo.GetName((SkillType)skill) + " (" +
                              SkillInfo.LevelName(o.SkillLevel((SkillType)skill)) + ")";
                    return true;
                }
                case AvatarAct.Reconcile:
                    if (rel >= 0f) { message = "Ви й так не сваритеся"; return false; }
                    if (_rng.NextDouble() < 0.35 + (to != null ? to.Friendliness * 0.5 : 0.25))
                    {
                        SocialUtil.Change(v, o, 25f);
                        if (o.SettlementId != v.SettlementId)
                        {
                            var sv = GetSettlement(v.SettlementId);
                            var so = GetSettlement(o.SettlementId);
                            AddGrievance(so, sv, -15f, null);
                        }
                        message = o.FirstName + " простягає руку: ви помирилися";
                    }
                    else { SocialUtil.Change(v, o, -2f); message = o.FirstName + " ще не готовий(а) пробачити"; }
                    return true;
                case AvatarAct.Gossip:
                {
                    var rt = GetRuntime(o.SettlementId);
                    VillagerData third = null;
                    float worst = float.MaxValue;
                    if (rt != null)
                        foreach (var x in rt.Residents)
                        {
                            if (x == v || x == o || !x.Alive) continue;
                            float val = SocialUtil.ValueOf(v, x.Id) + (float)_rng.NextDouble() * 20f;
                            if (val < worst) { worst = val; third = x; }
                        }
                    if (third == null) { message = "Нема про кого пліткувати"; return false; }
                    SocialUtil.Change(o, third, -12f);
                    if (to != null && to.Friendliness > 0.7f && _rng.NextDouble() < 0.3)
                    {
                        SocialUtil.Change(v, o, -5f);
                        message = o.FirstName + " не любить пліток і дорікає вам";
                    }
                    else message = "Ви нашептали " + o.FirstName + " гидоту про " + third.FirstName + ". Тепер " + o.FirstName + " косо дивиться на " + third.FirstName;
                    return true;
                }
                case AvatarAct.Rob:
                {
                    string got;
                    if (o.CarryAmount > 0f && (v.CarryAmount <= 0f || v.CarryType == o.CarryType))
                    {
                        v.CarryType = o.CarryType;
                        v.CarryAmount += o.CarryAmount;
                        got = ResourceInfo.GetName(o.CarryType) + " ×" + Mathf.RoundToInt(o.CarryAmount);
                        o.CarryAmount = 0f;
                    }
                    else
                    {
                        v.SetNeed(NeedType.Food, v.Need(NeedType.Food) + 15f);
                        got = "кілька їстівних припасів";
                    }
                    v.Misdeeds += 2;
                    SocialUtil.Change(v, o, -30f);
                    o.Happiness = Mathf.Max(0f, o.Happiness - 10f);
                    WitnessesSee(v, o, -10f);
                    provoked = to != null && to.Bravery > 0.5f && o.Health > 30f;
                    if (o.SettlementId != v.SettlementId)
                    {
                        var sv = GetSettlement(v.SettlementId);
                        var so = GetSettlement(o.SettlementId);
                        AddGrievance(so, sv, 15f, "грабіж " + o.FullName);
                        if (AreInContact(sv, so)) ChangeRelation(sv, so, -5f);
                    }
                    message = "Ви відібрали в " + o.FirstName + ": " + got + (provoked ? ". " + o.FirstName + " кидається відбивати!" : ". " + o.FirstName + " кличе на допомогу");
                    return true;
                }
                case AvatarAct.Comfort:
                    if (o.Happiness < 50f || o.Sick || o.Need(NeedType.Social) < 40f)
                    {
                        o.Happiness = Mathf.Min(100f, o.Happiness + 12f);
                        o.SetNeed(NeedType.Social, o.Need(NeedType.Social) + 20f);
                        SocialUtil.Change(v, o, 7f);
                        message = o.FirstName + " трохи заспокоївся(лась). Дякує вам";
                    }
                    else { SocialUtil.Change(v, o, 2f); message = o.FirstName + " і так у доброму настрої"; }
                    return true;
                case AvatarAct.Bless:
                    if (v.Need(NeedType.Rest) < 25f) { message = "Ви надто виснажені, щоб творити диво"; return false; }
                    v.SetNeed(NeedType.Rest, v.Need(NeedType.Rest) - 25f);
                    o.Health = Mathf.Min(100f, o.Health + 15f);
                    o.InspiredUntil = _clock.State.TotalMinutes + 120.0;
                    o.Happiness = Mathf.Min(100f, o.Happiness + 8f);
                    SocialUtil.Change(v, o, 10f);
                    WitnessesSee(v, o, 4f);
                    FaithSink?.Invoke(2f);
                    message = "Від ваших рук іде світло: " + o.FirstName + " зцілений(а) й натхненний(а)";
                    return true;
            }
            return false;
        }
    }
}
