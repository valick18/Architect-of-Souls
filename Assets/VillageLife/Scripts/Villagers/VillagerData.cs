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
        /// <summary>Crimes and misdeeds known to the village (pranks caught, assaults, thefts, betrayals).</summary>
        public int Misdeeds;
        /// <summary>Enemies defeated in battle or fights.</summary>
        public int Victories;
        /// <summary>True for a villager who betrayed the home settlement and defected.</summary>
        public bool Defector;
        /// <summary>Game minute of the last prank (runtime cooldown).</summary>
        [NonSerialized] public double LastMischiefMinutes;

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
    }
}
