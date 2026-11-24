using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Technologies;
using VillageLife.Villagers;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 61: Injuries &amp; Era-Tiered Prosthetics System.
    /// Villagers can suffer leg/arm/eye injuries or deep wounds from brawls, assaults, predators, lightning or work accidents.
    /// Temporary wounds heal with time and medicine; permanent limb/eye losses can be fitted with Wooden, Iron, Mechanical,
    /// or Bionic prosthetics depending on the settlement's technological era!
    /// </summary>
    public sealed partial class SettlementManager
    {
        public void InflictInjury61(SettlementRuntime rt, VillagerData v, InjuryKind61 kind, string cause)
        {
            if (v == null || !v.Alive) return;
            if (v.Injuries61 == null) v.Injuries61 = new List<InjuryRecord61>();
            // Don't stack identical injury twice
            for (int i = 0; i < v.Injuries61.Count; i++)
                if (v.Injuries61[i] != null && v.Injuries61[i].Kind == (int)kind) return;

            bool permanent = kind == InjuryKind61.MissingLeg || kind == InjuryKind61.MissingArm || kind == InjuryKind61.EyeInjury;
            int day = _clock != null ? _clock.State.Day : 1;
            v.Injuries61.Add(new InjuryRecord61
            {
                Kind = (int)kind,
                HealHoursLeft = permanent ? -1f : (kind == InjuryKind61.DeepWound ? 26f : 18f),
                Cause = string.IsNullOrEmpty(cause) ? "нещасний випадок" : cause,
                Day = day
            });
            v.Happiness = Mathf.Max(0f, v.Happiness - (permanent ? 14f : 7f));
            AddHistory(v, day, "отримав(ла) травму: " + InjuryInfo61.Name(kind) + " (" + cause + ")");
            if (rt != null && (permanent || CanPostSocial(rt.Data)))
                Notifications.Post("«" + rt.Data.Name + "»: " + v.FirstName + " отримав(ла) травму — " + InjuryInfo61.Name(kind) + " (" + cause + ")!", v.Position);
        }

        ProstheticTier61 BestProstheticTier61(SettlementData s)
        {
            if (s == null) return ProstheticTier61.Wood;
            if (s.Era >= (int)CivEra.Enlightenment) return ProstheticTier61.Bionic;
            if (s.Era >= (int)CivEra.Kingdom) return ProstheticTier61.Mechanical;
            if (TechTree.Has(s, TechId.Iron) || s.Era >= (int)CivEra.Iron) return ProstheticTier61.Iron;
            return ProstheticTier61.Wood;
        }

        void HourlyInjuries61(SettlementRuntime rt)
        {
            var s = rt.Data;
            float medFactor = TechTree.MedicineFactor(s);
            bool hasHealer = false;
            bool hasWorkshop = false;
            for (int i = 0; i < rt.Residents.Count; i++)
                if (rt.Residents[i].Alive && rt.Residents[i].Profession == Jobs.Profession.Healer) { hasHealer = true; break; }
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b != null && b.Usable && (b.Type == Buildings.BuildingType.Workshop || b.Type == Buildings.BuildingType.Smithy || b.Type == Buildings.BuildingType.Shrine))
                { hasWorkshop = true; break; }
            }

            float healStep = (hasHealer ? 1.8f : 1.0f) * (1f + (1f - medFactor) * 0.8f);
            int day = _clock != null ? _clock.State.Day : 1;

            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (!v.Alive) continue;

                // Small chance of work accident while mining / chopping / hunting
                if ((v.Action == ActionType.Work || v.Action == ActionType.Hunt) && _rng.NextDouble() < 0.0008)
                {
                    var wk = _rng.NextDouble() < 0.45 ? InjuryKind61.ArmWound : (_rng.NextDouble() < 0.7 ? InjuryKind61.LegWound : InjuryKind61.DeepWound);
                    InflictInjury61(rt, v, wk, v.Action == ActionType.Hunt ? "полювання" : "нещасний випадок на роботі");
                }

                if (v.Injuries61 == null || v.Injuries61.Count == 0) continue;
                for (int k = v.Injuries61.Count - 1; k >= 0; k--)
                {
                    var inj = v.Injuries61[k];
                    if (inj == null) { v.Injuries61.RemoveAt(k); continue; }
                    var kind = (InjuryKind61)inj.Kind;

                    if (inj.HealHoursLeft > 0f)
                    {
                        if (kind == InjuryKind61.DeepWound) v.Health = Mathf.Max(5f, v.Health - (hasHealer ? 0.4f : 1.2f));
                        inj.HealHoursLeft -= healStep;
                        if (inj.HealHoursLeft <= 0f)
                        {
                            // Severe untreated limb wound has a small chance to become permanent loss
                            if ((kind == InjuryKind61.LegWound || kind == InjuryKind61.ArmWound) && !hasHealer && _rng.NextDouble() < 0.14)
                            {
                                inj.Kind = (int)(kind == InjuryKind61.LegWound ? InjuryKind61.MissingLeg : InjuryKind61.MissingArm);
                                inj.HealHoursLeft = -1f;
                                AddHistory(v, day, "ускладнення травми: " + InjuryInfo61.Name((InjuryKind61)inj.Kind));
                            }
                            else
                            {
                                v.Injuries61.RemoveAt(k);
                                AddHistory(v, day, "вилікував(ла) травму: " + InjuryInfo61.Name(kind));
                            }
                        }
                    }
                    else
                    {
                        // Permanent limb/eye loss: settlement automatically crafts & fits an era-tiered prosthetic!
                        ProstheticSlot61 slot = kind == InjuryKind61.MissingLeg ? ProstheticSlot61.Leg
                                              : kind == InjuryKind61.MissingArm ? ProstheticSlot61.Arm : ProstheticSlot61.Eye;
                        ProstheticTier61 bestTier = BestProstheticTier61(s);
                        bool hasIt = v.HasProsthetic61(slot, out var curTier);
                        if ((!hasIt || curTier < bestTier) && (hasWorkshop || hasHealer || rt.Stock.Wood >= 4f) && _rng.NextDouble() < 0.08)
                        {
                            if (rt.Stock.Wood >= 2f) rt.Stock.Wood -= 2f;
                            FitProstheticInternal61(rt, v, slot, bestTier, day);
                        }
                    }
                }
            }
        }

        void FitProstheticInternal61(SettlementRuntime rt, VillagerData v, ProstheticSlot61 slot, ProstheticTier61 tier, int day)
        {
            if (v.Prosthetics61 == null) v.Prosthetics61 = new List<ProstheticRecord61>();
            bool updated = false;
            for (int i = 0; i < v.Prosthetics61.Count; i++)
            {
                if (v.Prosthetics61[i] != null && v.Prosthetics61[i].Slot == (int)slot)
                {
                    v.Prosthetics61[i].Tier = (int)tier;
                    v.Prosthetics61[i].FittedDay = day;
                    updated = true;
                    break;
                }
            }
            if (!updated)
                v.Prosthetics61.Add(new ProstheticRecord61 { Slot = (int)slot, Tier = (int)tier, FittedDay = day });

            v.Happiness = Mathf.Min(100f, v.Happiness + 12f);
            string pName = InjuryInfo61.ProstheticName(slot, tier);
            AddHistory(v, day, "встановлено " + pName);
            if (rt != null)
                Notifications.Post("«" + rt.Data.Name + "»: " + v.FirstName + " отримав(ла) " + pName + "!", v.Position);
        }

        /// <summary>Stage 62: combat maiming &amp; limb loss during wars and battles.</summary>
        public void InflictBattleInjury62(SettlementRuntime rt, VillagerData v, string enemyName)
        {
            if (v == null || !v.Alive || v.Possessed) return;
            double r = _rng.NextDouble();
            InjuryKind61 kind = r < 0.32 ? InjuryKind61.MissingArm
                              : r < 0.64 ? InjuryKind61.MissingLeg
                              : r < 0.80 ? InjuryKind61.EyeInjury
                              : InjuryKind61.DeepWound;
            string cause = string.IsNullOrEmpty(enemyName) ? "битва" : ("битва з " + enemyName);
            InflictInjury61(rt, v, kind, cause);
        }

        /// <summary>Stage 62: God's "Повне зцілення" button — miraculously heals ALL wounds, sickness, and restores lost limbs &amp; eyes!</summary>
        public bool GodFullHeal62(VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.Alive) { message = "Цієї людини вже немає."; return false; }

            bool hadInjuries = v.Injuries61 != null && v.Injuries61.Count > 0;
            bool hadProsthetics = v.Prosthetics61 != null && v.Prosthetics61.Count > 0;
            bool hadSickness = v.Sick;
            bool hadLowHp = v.Health < 99.5f;

            if (!hadInjuries && !hadProsthetics && !hadSickness && !hadLowHp)
            {
                message = v.FirstName + " вже повністю здоров" + Ending(v, "ий", "а") + " і ціл" + Ending(v, "ий", "а") + ".";
                return false;
            }

            if (v.Injuries61 != null) v.Injuries61.Clear();
            if (v.Prosthetics61 != null) v.Prosthetics61.Clear();
            v.Sick = false;
            v.SickHours = 0f;
            v.Health = 100f;
            v.Happiness = Mathf.Min(100f, v.Happiness + 22f);

            int day = _clock != null ? _clock.State.Day : 1;
            AddHistory(v, day, "повністю зцілен" + Ending(v, "ий", "а") + " волею бога (відновлено рани й кінцівки)");
            Glow(v, new Color(0.45f, 1f, 0.72f, 0.92f));
            VillagerView.Play(v.Id, Gesture.Cheer, 0f);

            message = "Повне зцілення! " + v.FirstName + " повністю зцілен" + Ending(v, "ий", "а") +
                      (hadInjuries || hadProsthetics ? " — усі рани зажили, втрачені кінцівки відновлено!" : " — здоров'я відновлено на 100%!");
            Deed(v, "повне зцілення " + v.FullName, message);
            return true;
        }
    }
}
