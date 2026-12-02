using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Economy;
using VillageLife.Jobs;

namespace VillageLife.Settlements
{
    /// <summary>Full = individual agents rendered; Simplified/Aggregated reserved for far-away population models.</summary>
    public enum SimulationDetail { Full, Simplified, Aggregated }

    /// <summary>Stage 40: a grove of a village: a stone-ringed plot where the villagers plant trees for wood.</summary>
    [Serializable]
    public sealed class Grove40
    {
        public Vector3 Center;
        public float Radius;
        public int FoundedDay;
        /// <summary>Ids of the wood nodes planted in the grove (Growth -1 = an empty spot waiting for a sapling).</summary>
        public List<int> Plots = new List<int>();
    }

    [Serializable]
    public sealed class DangerZone
    {
        public int Id;
        public string Name;
        public Vector3 Center;
        public float Radius;
    }

    [Serializable]
    public sealed class SettlementData
    {
        public int Id;               // civilisation / population id
        public string Name;
        public string SpeciesId = "human";
        public Vector3 Center;       // unit direction on the planet (campfire)
        public float Radius = 35f;   // world units
        public int FoundedDay;
        public Color Banner;
        public List<int> Residents = new List<int>();
        public List<BuildingData> Buildings = new List<BuildingData>();
        public Stockpile Stock = new Stockpile { Berries = 12f, Wood = 4f };
        public TaskPriority FoodPriority = TaskPriority.Normal;
        /// <summary>Stage 21: the god's law for the village (0 mild, 1 usual, 2 harsh) and whether it takes in exiles.</summary>
        public int GodLaw = 1;
        public bool GodNoExiles;
        /// <summary>War draft (SettlementManager.Draft): 0 the custom of the community (grown-up men and women, the old
        /// behaviour), 1 men only, 2 women only, 3 men and women, 4 all but children, 5 everybody, even children.</summary>
        public int WarDraft;
        /// <summary>True while the council (not the god) chose the current WarDraft.</summary>
        public bool WarDraftByCouncil;
        public TaskPriority WoodPriority = TaskPriority.Normal;
        public TaskPriority BuildPriority = TaskPriority.Normal;
        public TaskPriority StonePriority51 = TaskPriority.Normal;   // Stage 51: stone & mining priority
        public TaskPriority CraftPriority51 = TaskPriority.Normal;   // Stage 51: workshops & era factories priority
        public List<DangerZone> Dangers = new List<DangerZone>();
        public bool HasWater;
        public int Births;
        public int Deaths;
        public int Marriages;
        public float RainMinutesLeft;
        public float FestivalMinutesLeft;
        public List<int> Techs = new List<int>();
        public int Researching = -1;
        public float ResearchPoints;
        public int Discoveries;
        public int ExploredCount;
        public int LastHungerWarningDay = -1;
        public int LastThirstWarningDay = -1;
        public bool ExtinctReported;

        // ---------- interaction between civilisations (design doc 25.8) ----------
        /// <summary>Ids of settlements this one knows about. Kept symmetric by SettlementManager.</summary>
        /// <summary>Stage 40: stone-ringed groves where the villagers plant trees (SettlementManager.Groves40).</summary>
        public List<Grove40> Groves40 = new List<Grove40>();
        public List<int> Contacts = new List<int>();
        /// <summary>Relation to Contacts[i], -100 (hostile) .. 100 (friendly). Parallel to Contacts.</summary>
        public List<float> ContactRelations = new List<float>();
        /// <summary>True while the quarrel with Contacts[i] is announced (relation below -50). Parallel to Contacts.</summary>
        public List<bool> ContactQuarrel = new List<bool>();
        public int TradesDone;
        /// <summary>Technologies this settlement passed on to its trading partners.</summary>
        public int TechsShared;
        public int LastMigrationDay = -100;
        public int MigrationsSent;
        /// <summary>Id of the settlement the founders came from (-1 = founded by the god).</summary>
        public int MotherSettlementId = -1;

        // ---------- prayers to the god and goals (God/Prayers.cs, God/Goals.cs) ----------
        /// <summary>Open prayer (God.PrayerType as int, 0 = none). One prayer per settlement at a time.</summary>
        public int PrayerType;
        /// <summary>Game minute when the open prayer expires.</summary>
        public double PrayerDeadlineMinutes;
        public int PrayersAnswered;
        public int PrayersIgnored;
        /// <summary>No new prayer before this game minute.</summary>
        public double PrayerCooldownUntil;
        /// <summary>Last day it rained here (drought detection for rain prayers).</summary>
        public int LastRainDay = -1;
        /// <summary>Day since which a married couple waits for its first child (-1 = none).</summary>
        public int ChildlessSinceDay = -1;
        /// <summary>Technology count seen by the prayer system and the day it last changed.</summary>
        public int PrayerTechCount;
        public int PrayerTechDay = -1;
        /// <summary>Ids of completed goals (God.GoalSystem). Only the FIRST (oldest) settlement's list is used.</summary>
        public List<int> GoalsDone = new List<int>();

        // ---------- Stage 8: council, wars, alliances, society, civilisation ----------
        /// <summary>Villager id of the elected chief (-1 = none yet). Chosen by the council.</summary>
        public int LeaderId = -1;
        public int LeaderSinceDay = -1;
        /// <summary>Current council focus (CivPolicy as int).</summary>
        public int Policy;
        /// <summary>Chosen development path (CivPath as int, 0 = not chosen yet).</summary>
        public int Path;
        /// <summary>Current historical age (CivEra as int).</summary>
        public int Era;
        /// <summary>Ids of allied settlements (kept symmetric).</summary>
        public List<int> Allies = new List<int>();
        public List<WarRecord> Wars = new List<WarRecord>();
        public List<Truce> Truces = new List<Truce>();
        public List<Grievance> Grievances = new List<Grievance>();
        /// <summary>Id of the settlement this one pays tribute to (-1 = independent).</summary>
        public int TributeTo = -1;
        public int TributeUntilDay = -1;
        /// <summary>0..100: grows with losses and long wars, makes the council want peace.</summary>
        public float WarWeariness;
        /// <summary>0..100: fighting spirit, rises with victories and a brave chief.</summary>
        public float Morale = 60f;
        public int WarsFought;
        public int BattlesWon;
        public int BattlesLost;
        public int AlliancesMade;
        public int Pranks;
        public int Brawls;
        public int Affairs;
        public int Divorces;
        public int Betrayals;
        public int NewClans;
        public int Adoptions;
        /// <summary>True when the council (not the player) raised a work priority; it lowers it again itself.</summary>
        public bool CouncilFood, CouncilWood, CouncilBuild;
        /// <summary>True when the player picked the current research in the tech panel (the council keeps it).</summary>
        public bool PlayerResearch;
        /// <summary>Set when the settlement was absorbed by a conqueror (no "died out" message).</summary>
        public int AbsorbedBy = -1;
        // Stage 12: bodies waiting for burial, the cemetery, the pasture and the roads
        public List<VillageLife.Villagers.CorpseRecord> Corpses = new List<VillageLife.Villagers.CorpseRecord>();
        public List<VillageLife.Villagers.GraveData> Graves = new List<VillageLife.Villagers.GraveData>();
        public bool HasCemetery;
        public Vector3 Cemetery;
        /// <summary>Stage 13: further cemeteries laid out when the earlier ones are full. Stage 26: old saves only; they are
        /// merged into the one cemetery (which grows instead) the first time the settlement is simulated.</summary>
        public List<Vector3> MoreCemeteries = new List<Vector3>();
        /// <summary>Stage 26: fence radius of the settlement's cemetery (0 = the smallest, 6.2); it grows so one plot is always free.</summary>
        public float CemeteryRadius;
        /// <summary>Stage 26: the point the main cemetery's gate faces when it came from another village (else the centre).</summary>
        public Vector3 CemeteryToward;
        public bool HasCemeteryToward;
        /// <summary>Stage 26: cemeteries of villages that joined this one (union, conquest, an emptied neighbour): kept for ever.</summary>
        public List<VillageLife.Villagers.CemeteryYard> InheritedYards = new List<VillageLife.Villagers.CemeteryYard>();
        /// <summary>Stage 27: people whose unburied remains turned into a skeleton and then vanished (they can be raised).</summary>
        public List<MissingRecord> Missing = new List<MissingRecord>();
        /// <summary>Stage 27: memorial statues of the heroes of the village (great discoveries, defence of the village).</summary>
        public List<StatueRecord> Statues = new List<StatueRecord>();
        /// <summary>Stage 28: the level building ground made when the village was founded (radius 0 = none / an old save).</summary>
        public float LevelRadius, LevelHeight;
        public int LevelGrownDay = -1;
        public bool HasPasture;
        public Vector3 Pasture;
        /// <summary>Stage 24: a village on stilts over the water (decks, piers to the shore) and the shore its pier reaches.</summary>
        public bool OnWater;
        public Vector3 WaterShore;
        /// <summary>Stage 24: the square round the fire (0 grass, 1 trodden earth, 2 stone, 3 paved square, 4 main square).</summary>
        public int PlazaLevel;
        /// <summary>Stage 34: the market (ярмарок): its place (0 = none yet), how far it is built (1 = done), its stalls.</summary>
        public UnityEngine.Vector3 Market34;
        public float MarketBuilt34;
        public int MarketStalls34;
        public float MarketYaw81;
        public float PastureYaw81;
        public UnityEngine.Vector3 FountainPos81;
        public float FountainYaw81;
        /// <summary>Stage 25: the village campfire (SettlementManager.Hearth): 0 unlit, 1 burning, 2 embers, 3 cleared for good.</summary>
        public int HearthState;
        /// <summary>Stage 25: game minutes the fire still burns / the embers still glow; lighting progress 0..1.</summary>
        public float HearthFuel, HearthEmbers, HearthLight;
        /// <summary>Stage 25: the fire keeper's villager id + 1 (0 = nobody) and since when he tends it.</summary>
        public int HearthKeeper;
        public double HearthKeeperSince;
        /// <summary>Stage 25: lit at least once; the god brought the fire back (it is not cleared by growth again).</summary>
        public bool HearthEverLit, HearthGodKept;
        /// <summary>Stage 13: 0..3, the pasture fence moves outwards when the herd outgrows it.</summary>
        public int PastureLevel;
        /// <summary>Stage 14: day the settlement became empty (-1 = inhabited) and whether its ruins are gone for good.</summary>
        public int AbandonedDay = -1;
        /// <summary>Stage 71 (report 152214): conscription policy (0 = Men &amp; Women, 1 = Men only, 2 = Women only, 3 = Everyone Teen+).</summary>
        public int ConscriptionPolicy71;
        public bool Erased;
        /// <summary>Stage 30: blast radius of the meteor that erased it (0 = the ruins just overgrew); replayed on loading.</summary>
        public float MeteorBlastRadius;
        /// <summary>Stage 30: the widest the village was ever paved (the paving never shrinks with the population).</summary>
        public float PavedRadiusKept;
        /// <summary>Stage 41: crafted suits of armor forged in workshops/smithies for warriors in battle.</summary>
        public float Armor41;
        /// <summary>Stage 42: Monarchy, dynasties, rule styles, revolution state & ruler history.</summary>
        public MonarchyState42 Monarchy42 = new MonarchyState42();
        [NonSerialized] public bool EraseQueued;

        /// <summary>Social news posted today (pranks, brawls) - throttles the chronicle.</summary>
        [NonSerialized] public int SocialPostsToday;

        /// <summary>Trades with Contacts[i] since the last daily relation drift (runtime only, parallel to Contacts).</summary>
        [NonSerialized] public List<int> ContactTradesToday = new List<int>();
        /// <summary>Game minutes owed to the villagers of a far-away settlement (multi-level simulation, 25.10).</summary>
        [NonSerialized] public float LodPendingMinutes;
        [NonSerialized] public SimulationDetail Detail;
        [NonSerialized] public Vector3 SurfacePoint;

        public int Population => Residents.Count;
        public bool IsRaining => RainMinutesLeft > 0f;
        public bool IsFestival => FestivalMinutesLeft > 0f;

        public int Beds
        {
            get
            {
                int n = 0;
                foreach (var b in Buildings) n += b.Beds;
                return n;
            }
        }
    }
}
