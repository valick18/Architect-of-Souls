using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Economy;
using VillageLife.Jobs;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Complete simulation state of one villager. Plain serializable data: no MonoBehaviour,
    /// so it can be simulated when not rendered and written to save files as JSON.
    /// </summary>
    [Serializable]
    public sealed class VillagerData
    {
        // Identity
        public int Id;
        public int SettlementId;
        public string SpeciesId = "human";
        public string FirstName;
        public string FamilyName;
        public Gender Gender;
        public float AgeYears;
        public Appearance Appearance;
        public PersonalityTraits Traits;
        public int Generation = 1;
        public int BornDay;
        public bool CreatedByGod;

        // Condition
        public bool Alive = true;
        public float Health = 100f;
        public float[] Needs = { 85f, 85f, 90f, 100f, 70f, 90f };
        public float Mood = 80f;
        public float Happiness = 75f;
        public double InspiredUntil;     // game minutes; works faster while blessed
        public bool Sick;
        public float SickHours;
        /// <summary>Stage 26: what this person has learnt about treating illness with herbs, rest and broths (self-care
        /// sessions, nursing others, being nursed, the healer's teaching). SettlementManager.SelfCare turns it into a skill.</summary>
        public float HealingXp;
        /// <summary>Stage 26: game minute until which the last remedy still works (the illness wears the body down slower).</summary>
        public double TreatedUntil;

        // Family
        public int SpouseId = -1;
        public int MotherId = -1;
        public int FatherId = -1;
        public List<int> ChildrenIds = new List<int>();
        /// <summary>Stage 30 (task part 8): technologies this person knows from the villages they lived in (carried when they
        /// move). Null or empty in older saves.</summary>
        public List<int> KnownTechs = new List<int>();
        public bool Pregnant;
        public float PregnancyYears;
        public int PregnancyFatherId = -1;
        public float BirthCooldownYears;
        public int HomeBuildingId = -1;
        /// <summary>Secret lover (-1 = none). Affairs can be discovered and end marriages (SettlementManager.Society).</summary>
        public int LoverId = -1;
        public int ExSpouseId = -1;
        /// <summary>Clan founder flag: this villager started a new family name.</summary>
        public bool ClanFounder;

        // Work and skills
        public Profession Profession;
        /// <summary>Stage 30: the trade was given by the village (true) or chosen by the player (false).</summary>
        public bool ProfessionAuto30;
        /// <summary>Stage 33: the trade the people know this person by (a profession, or 100 + the building type of a
        /// workshop / field), how many days in a row, the workshop worked at last, and whether the god gave the family name.</summary>
        public int Trade33 = -1;
        public int TradeDays33;
        public int TradeLastDay33 = -1;
        public int TradeBuilding33 = -1;
        public int TradeBuildingType33 = -1;
        public int TradeBuildingDay33 = -1;
        public bool FamilyNameByGod33;
        /// <summary>Stage 34: what the person carries only to be seen (a basket of grain, flour or bread on the way of the
        /// bread; -1 nothing), and the good miracles of the god's body in this person that the people saw.</summary>
        public int VisualCarry34 = -1;
        public int MessiahDeeds34;
        public int MessiahWitnesses34;
        public int MessiahStyle34 = -1;
        public bool MessiahStatue34;
        /// <summary>Stage 36: the day the village puts up the messiah's statue (-1 = none planned).</summary>
        public int MessiahDueDay36 = -1;
        public PlayerTask Task = new PlayerTask();
        public float[] SkillXp = new float[SkillInfo.Count];
        public int WorkUnitsDone;
        public ResourceType WorkType;
        public ResourceType CarryType;
        public float CarryAmount;
        public int TargetBuildingId = -1;
        public int BuildStep;            // 0 fetch wood, 1 carry to site, 2 construct

        // Social
        public List<Relationship> Relationships = new List<Relationship>();
        /// <summary>Crimes and misdeeds known to the village (pranks caught, quarrels, thefts, assaults).</summary>
        public int Misdeeds;
        /// <summary>Stage 66: serious crimes only (thefts, sabotage, brutal assaults, maiming, murder). Only these can lead to exile or execution — never silly pranks!</summary>
        public int SevereCrimes66;
        /// <summary>Stage 67: detailed log of sins/crimes (e.g. exact murder victims) & good deeds, plus whether the sinner repented.</summary>
        public List<string> SinLog67 = new List<string>();
        public List<string> GoodLog67 = new List<string>();
        public bool Repented67;
        public int GoodDeedsSinceSin67;
        /// <summary>Stage 68: unprovoked murders (each requires 10 good deeds to atone) and forgiven self-defense kills.</summary>
        public int Murders68;
        public int SelfDefenseKills68;
        /// <summary>Stage 67: true while this villager is mounted on a tamed horse (HorseRiding tech).</summary>
        [NonSerialized] public bool Mounted67;
        /// <summary>Enemies defeated in battle or fights.</summary>
        public int Victories;
        /// <summary>True for a villager who betrayed the home settlement and defected.</summary>
        public bool Defector;
        /// <summary>Game minute of the last prank/incident (runtime cooldown).</summary>
        [NonSerialized] public double LastMischiefMinutes;
        /// <summary>Stage 64: cumulative conflict/stress tension (0..100). Brawls and crimes only happen after tension builds up!</summary>
        public float ConflictTension64;
        /// <summary>Stage 65: game day of last migration/exile so villagers never ping-pong between settlements.</summary>
        public int LastMigrationDay65 = -999;

        // Position (unit direction on the planet) and current action
        public Vector3 Position;
        public Vector3 PreviousPosition;
        public Vector3 Destination;
        public ActionType Action;
        public ActionPhase Phase = ActionPhase.Performing;
        public float ActionMinutes;
        public float ActionDuration = 5f;
        public int TargetNodeId = -1;
        public int PartnerId = -1;
        public bool Delivering;
        public Vector3 LookAt;
        public bool HasLookAt;
        public int DecisionCounter;
        public int CampSlot;

        // Direct orders of the god (context menu / villager panel)
        /// <summary>Game minute until which the villager obeys a direct order (0 = no order). See VillagerBrain.Command.</summary>
        public double OrderUntil;
        /// <summary>The ordered action; the order counts only while Action == OrderAction.</summary>
        public ActionType OrderAction;

        /// <summary>True while the god's hand holds this villager (simulation pauses its actions).</summary>
        [NonSerialized] public bool Carried;

        /// <summary>Stage 91 (report 124750): true while this villager is physically flying inside a Helicopter or Flying Car.</summary>
        [NonSerialized] public bool InAirVehicle91;
        /// <summary>Stage 92: Living workplace assignment, God pin, physical production chain stage &amp; visible carried cargo.</summary>
        public int AssignedBuildingId92 = -1;
        public bool PinnedByGod92;
        [NonSerialized] public int WorkStage92;      // 0 = FetchInput, 1 = ProcessAtStation, 2 = DeliverOutput
        [NonSerialized] public int VisualCargo92;    // 0=none, 1=grain/flour sack, 2=bread/food basket, 3=lumber, 4=stone/ore/brick, 5=barrel, 6=fuel/battery, 7=water bucket
        [NonSerialized] public string WorkActivity92;
        [NonSerialized] public float FireBucketUntil92;
        [NonSerialized] public bool WorkplaceControlled92;

        /// <summary>True while the god is inside this villager's body (Possession.PossessionController drives it,
        /// the brain only updates its needs).</summary>
        [NonSerialized] public bool Possessed;

        /// <summary>True while this villager fights the god's body hand to hand (PossessionController drives it,
        /// the brain only updates its needs).</summary>
        [NonSerialized] public bool Brawling;

        /// <summary>Warband id while on a war campaign (negative: defending against that warband, 0 = none).
        /// The SettlementManager moves the villager, the brain only updates its needs.</summary>
        [NonSerialized] public int CampaignId;
        /// <summary>Stage 30: id of the trade caravan this person travels with (0 = at home). Saved.</summary>
        public int CaravanId30;
        /// <summary>Stage 12: carrying a body to the cemetery / burying it (SettlementManager.Funeral moves it).</summary>
        /// <summary>Stage 18: FoodKind of the crop carried from a field (-1 = the plain CarryType).</summary>
        [NonSerialized] public int CarryCrop = -1;
        /// <summary>Stage 18: the story of a life (birth, family, crimes, verdicts, the god's deeds), newest last.</summary>
        public System.Collections.Generic.List<string> History = new System.Collections.Generic.List<string>();
        /// <summary>Stage 18: the community's verdict (0 none, 1 exile, 2 death), the time it is carried out, the god's pardon.</summary>
        public int Verdict;
        public double VerdictAt;
        public double PardonedUntil;
        [NonSerialized] public bool Undertaker;
        /// <summary>Stage 14: game minute until which the villager stands still (kneeling, mourning, listening); the brain waits.</summary>
        [NonSerialized] public double HoldUntil;
        /// <summary>Stage 14: game minutes the villager is still burning (0 = not on fire).</summary>
        [NonSerialized] public float BurnMinutes;
        /// <summary>Stage 15: id of the dead person whose funeral this villager attends (-1 = none).</summary>
        [NonSerialized] public int MourningFor = -1;

        /// <summary>Stage 23: good deeds (healing, adoption, building, burying the dead, helping) and the latest ones.</summary>
        public int GoodDeeds;
        public string LastGoodDeed;
        public string LastMisdeed;
        /// <summary>Stage 23: who carries this baby on the shoulder (the mother, else the father or a nurse); -1 = nobody.</summary>
        [NonSerialized] public int CarrierId = -1;
        /// <summary>Stage 29: a baby riding in someone's arms (sling). It shares its carrier's position, so it is never a target of
        /// its own for blows, bites, lightning or fire aimed at that spot: the carrier is. Its body, view and colliders stay.</summary>
        public bool InArms => CarrierId >= 0;
        /// <summary>Stage 23: years the god took away (rejuvenation), for the life story and the card.</summary>
        public float YearsGiven;

        // Prisoners of war (SettlementManager.Captives): plain fields, saved with the villager
        /// <summary>Id of the settlement holding this person prisoner (-1 = free; settlement ids start at 1).</summary>
        public int CaptorSettlementId = -1;
        public int CaptiveSinceDay;
        /// <summary>0 held for ransom (bound at the stake), 1 forced labour.</summary>
        public int CaptiveMode;
        /// <summary>Ransom in coins the captors demand from the home village.</summary>
        public int RansomAsked;
        /// <summary>The home settlement to return to (-1 = none).</summary>
        public int HomeSettlementBeforeCapture = -1;
        /// <summary>Freed (ransomed, released, escaped) and walking home.</summary>
        public bool ReturningHome;

        // Stage 42: Explicit royal title & dynasty memory (saved with the villager)
        /// <summary>RoyalStatus42 as int (0 None, 1 Monarch, 2 Consort, 3 Heir, 4 RoyalFamily, 5 Deposed, 6 Exiled, 7 Imprisoned, 8 Executed, 9 DeceasedMonarch).</summary>
        public int RoyalTitle42;
        public string Dynasty42;
        public int DeposedFromSettlement42 = -1;
        public int DeposedDay42 = -1;

        // Stage 60: Reincarnation lineage — previous lives remembered across rebirths (saved with the villager)
        public List<PastLifeRecord60> PastLives60 = new List<PastLifeRecord60>();

        // Stage 61: Injuries & Prosthetics system (saved with the villager)
        public List<InjuryRecord61> Injuries61 = new List<InjuryRecord61>();
        public List<ProstheticRecord61> Prosthetics61 = new List<ProstheticRecord61>();

        // Stage 74 (report 004544): Rare villager habits (smoking tobacco/cigarettes & drinking alcohol) + Heresies / False-God Cults (1=Dark Idol, 2=Fire Serpent, 3=Satanism/Abyss)
        public bool Smokes74, Drinks74;
        public float HabitRisk74;
        public int Heresy74;

        public string FullName => FirstName + " " + FamilyName;
        public float Need(NeedType n) => Needs[(int)n];
        public void SetNeed(NeedType n, float value) => Needs[(int)n] = Mathf.Clamp(value, 0f, 100f);
        public bool IsMarried => SpouseId >= 0;
        /// <summary>A prisoner of war (held or at forced labour).</summary>
        public bool IsCaptive => CaptorSettlementId > 0;
        /// <summary>A prisoner bound at the stake (held for ransom): no work, no walking, no fighting.</summary>
        public bool IsBound => CaptorSettlementId > 0 && CaptiveMode == 0;
        public int SkillLevel(SkillType s) => SkillInfo.LevelOf(SkillXp[(int)s]);
        public void AddXp(SkillType s, float xp) => SkillXp[(int)s] += xp * (0.6f + 0.8f * Traits.LearningAptitude);

        /// <summary>Stage 61 + 90: walking speed multiplier from leg injuries and leg prosthetics (bionic/mechanical can exceed 1.0x).</summary>
        public float WalkSpeedFactor61()
        {
            float f = 1f;
            bool missingLeg = false;
            if (Injuries61 != null)
            {
                for (int i = 0; i < Injuries61.Count; i++)
                {
                    var inj = Injuries61[i];
                    if (inj == null) continue;
                    if (inj.Kind == (int)InjuryKind61.MissingLeg)
                    {
                        missingLeg = true;
                        f *= HasProsthetic61(ProstheticSlot61.Leg, out var tier) ? ProstheticWalkBonus(tier) : 0.56f;
                    }
                    else if (inj.Kind == (int)InjuryKind61.LegWound) f *= 0.78f;
                    else if (inj.Kind == (int)InjuryKind61.DeepWound) f *= 0.88f;
                }
            }
            if (!missingLeg && HasProsthetic61(ProstheticSlot61.Leg, out var t2)) f = Mathf.Max(f, ProstheticWalkBonus(t2));
            return Mathf.Clamp(f, 0.45f, 1.20f);
        }

        /// <summary>Stage 61 + 90: work efficiency multiplier from arm/eye injuries and prosthetics.</summary>
        public float WorkSpeedFactor61()
        {
            float f = 1f;
            bool missingArm = false;
            if (Injuries61 != null)
            {
                for (int i = 0; i < Injuries61.Count; i++)
                {
                    var inj = Injuries61[i];
                    if (inj == null) continue;
                    if (inj.Kind == (int)InjuryKind61.MissingArm)
                    {
                        missingArm = true;
                        f *= HasProsthetic61(ProstheticSlot61.Arm, out var tier) ? ProstheticWorkBonus(tier) : 0.58f;
                    }
                    else if (inj.Kind == (int)InjuryKind61.ArmWound) f *= 0.80f;
                    else if (inj.Kind == (int)InjuryKind61.EyeInjury) f *= HasProsthetic61(ProstheticSlot61.Eye, out var et) ? ProstheticWorkBonus(et) : 0.86f;
                }
            }
            if (!missingArm && HasProsthetic61(ProstheticSlot61.Arm, out var t2)) f = Mathf.Max(f, ProstheticWorkBonus(t2));
            if (VillageLife.God.CommandmentsSystem90.Instance != null)
                f *= VillageLife.God.CommandmentsSystem90.Instance.WorkSpeedMultiplier(SpeciesId);
            if (VillageLife.Rocketry.MultiPlanetManager90.Instance != null && VillageLife.Rocketry.MultiPlanetManager90.Instance.UpgradeTitanium90)
                f *= 1.35f;
            return Mathf.Clamp(f, 0.45f, 1.75f);
        }

        public bool HasInjury61(InjuryKind61 kind)
        {
            if (Injuries61 == null) return false;
            for (int i = 0; i < Injuries61.Count; i++)
                if (Injuries61[i] != null && Injuries61[i].Kind == (int)kind) return true;
            return false;
        }

        public bool HasProsthetic61(ProstheticSlot61 slot, out ProstheticTier61 tier)
        {
            tier = ProstheticTier61.Wood;
            if (Prosthetics61 == null) return false;
            for (int i = 0; i < Prosthetics61.Count; i++)
                if (Prosthetics61[i] != null && Prosthetics61[i].Slot == (int)slot) { tier = (ProstheticTier61)Prosthetics61[i].Tier; return true; }
            return false;
        }

        public static float ProstheticWalkBonus(ProstheticTier61 t) => t == ProstheticTier61.Bionic ? 1.10f : t == ProstheticTier61.Mechanical ? 1.00f : t == ProstheticTier61.Iron ? 0.92f : 0.84f;
        public static float ProstheticWorkBonus(ProstheticTier61 t) => t == ProstheticTier61.Bionic ? 1.12f : t == ProstheticTier61.Mechanical ? 1.02f : t == ProstheticTier61.Iron ? 0.94f : 0.85f;

        public string InjuriesText61()
        {
            if (Injuries61 == null || Injuries61.Count == 0) return null;
            var parts = new List<string>();
            for (int i = 0; i < Injuries61.Count; i++)
                if (Injuries61[i] != null) parts.Add(InjuryInfo61.Name((InjuryKind61)Injuries61[i].Kind));
            return parts.Count > 0 ? string.Join(", ", parts) : null;
        }

        public string ProstheticsText61()
        {
            if (Prosthetics61 == null || Prosthetics61.Count == 0) return null;
            var parts = new List<string>();
            for (int i = 0; i < Prosthetics61.Count; i++)
                if (Prosthetics61[i] != null) parts.Add(InjuryInfo61.ProstheticName((ProstheticSlot61)Prosthetics61[i].Slot, (ProstheticTier61)Prosthetics61[i].Tier));
            return parts.Count > 0 ? string.Join(", ", parts) : null;
        }
    }

    public enum InjuryKind61 { LegWound = 0, MissingLeg = 1, ArmWound = 2, MissingArm = 3, EyeInjury = 4, DeepWound = 5 }
    public enum ProstheticSlot61 { Leg = 0, Arm = 1, Eye = 2 }
    public enum ProstheticTier61 { Wood = 0, Iron = 1, Mechanical = 2, Bionic = 3 }

    [Serializable]
    public sealed class InjuryRecord61
    {
        public int Kind;
        public float HealHoursLeft;   // > 0 for healable wounds; < 0 for permanent limb/eye loss
        public string Cause;
        public int Day;
    }

    [Serializable]
    public sealed class ProstheticRecord61
    {
        public int Slot;
        public int Tier;
        public int FittedDay;
    }

    public static class InjuryInfo61
    {
        public static string Name(InjuryKind61 k)
        {
            switch (k)
            {
                case InjuryKind61.LegWound: return "травма ноги";
                case InjuryKind61.MissingLeg: return "втрата ноги";
                case InjuryKind61.ArmWound: return "травма руки";
                case InjuryKind61.MissingArm: return "втрата руки";
                case InjuryKind61.EyeInjury: return "травма ока";
                default: return "глибока рана";
            }
        }

        public static string ProstheticName(ProstheticSlot61 slot, ProstheticTier61 tier)
        {
            string mat = tier == ProstheticTier61.Bionic ? "біонічний" : tier == ProstheticTier61.Mechanical ? "механічний" : tier == ProstheticTier61.Iron ? "залізний" : "дерев'яний";
            string part = slot == ProstheticSlot61.Leg ? "протез ноги" : slot == ProstheticSlot61.Arm ? "протез руки" : "протез ока";
            return mat + " " + part;
        }
    }

    /// <summary>Stage 60: one completed past life in a reincarnated villager's soul lineage.</summary>
    [Serializable]
    public sealed class PastLifeRecord60
    {
        public int LifeNumber;
        public string FullName;
        public string SettlementName;
        public float AgeAtDeath;
        public int DiedDay;
        public int GoodDeeds;
        public int BadDeeds;
        public string AfterlifeRealm;
        public string CauseOfDeath;
    }
}
