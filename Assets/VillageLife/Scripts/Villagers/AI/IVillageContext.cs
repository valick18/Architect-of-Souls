using UnityEngine;
using VillageLife.Animals;
using VillageLife.Buildings;
using VillageLife.Economy;
using VillageLife.Jobs;
using VillageLife.Technologies;

namespace VillageLife.Villagers.AI
{
    /// <summary>What a villager's brain may ask about its settlement. Implemented by SettlementRuntime;
    /// keeps the AI independent from scene objects (testable, and runs for unrendered settlements).</summary>
    public interface IVillageContext
    {
        int SettlementId { get; }
        Vector3 Camp { get; }
        float Radius { get; }
        int Population { get; }
        Stockpile Stock { get; }
        double NowMinutes { get; }
        bool IsRaining { get; }
        /// <summary>Wood still needed by all unfinished building sites.</summary>
        float WoodDemand { get; }
        bool IsNightAt(Vector3 dir);
        float DangerAt(Vector3 dir);
        TaskPriority PriorityFor(WorkCategory category);
        ResourceNode GetNode(int id);
        ResourceNode FindNode(ResourceType type, Vector3 from, float maxDistance, VillagerData forVillager, bool forWork);
        VillagerData GetVillager(int id);
        VillagerData FindSocialPartner(VillagerData v, float maxDistance);
        BuildingData GetBuilding(int id);
        BuildingData FindBuildSite(VillagerData v);
        /// <summary>Nearest place where goods are stored (campfire stockpile or a finished storehouse).</summary>
        Vector3 StockPoint(Vector3 from);
        /// <summary>Stage 30: where this villager stands to eat from the stock: in front of the store door (never inside it).</summary>
        Vector3 EatSpot30(VillagerData v);
        /// <summary>Personal sleeping place: own home door, or a spot on the ring around the campfire.</summary>
        Vector3 SleepSpot(VillagerData v);
        bool IsFestival { get; }
        /// <summary>Technology multiplier for a kind of work.</summary>
        float WorkBonus(SkillType skill);
        /// <summary>Technology multiplier for food value (cooking).</summary>
        float FoodBonus { get; }
        VillagerData FindSick(VillagerData healer, float maxDistance);
        /// <summary>A far point worth exploring (unknown land around the village).</summary>
        Vector3 ExploreTarget(VillagerData v);
        void AddResearch(float points);
        void OnExplored(VillagerData v, Vector3 at);

        // ---- Stage 7: animals, hunting, taming, herding, fights and prayers (null-safe without an AnimalManager) ----
        bool KnowsTech(TechId id);
        /// <summary>Nearest living animal of this settlement's area. wild: wild ones (else own tame ones);
        /// prey: non-predators (else predators).</summary>
        AnimalData NearestAnimal(Vector3 from, float max, bool wild, bool prey);
        /// <summary>Nearest wild animal that can be tamed and is not being tamed by someone else.</summary>
        AnimalData FindTameable(VillagerData tamer, float max);
        AnimalData GetAnimal(int id);
        /// <summary>Nearest predator that threatens the village (pack raid, attacking people).</summary>
        AnimalData NearestThreat(Vector3 from, float max);
        /// <summary>True while predators attack the village.</summary>
        bool UnderAttack { get; }
        /// <summary>Villager hurts an animal; true when it died.</summary>
        bool DamageAnimal(VillagerData v, AnimalData a, float amount);
        /// <summary>Makes a wild animal tame and owned by this settlement (posts the notification).</summary>
        bool TameAnimal(VillagerData v, AnimalData a);
        int TameAnimalCount { get; }
        /// <summary>Milk, eggs and wool waiting on the tame animals.</summary>
        float AnimalProduce { get; }
        /// <summary>Moves the waiting animal products into the stock; returns the amount.</summary>
        float CollectAnimalProduce();
        /// <summary>Finished pen, else the campfire.</summary>
        Vector3 PenPoint { get; }
        bool HasOpenPrayer { get; }
        void OnPrayed(VillagerData v, float minutes);

        // ---- Fix pack 6B: water and school ----
        /// <summary>Nearest water node of the village ignoring dangers (a thirsty villager risks it).</summary>
        ResourceNode FindWaterAnywhere(Vector3 from, float maxDistance);
        /// <summary>Nearest usable, unburnt school of the village within maxDistance (null = none).</summary>
        BuildingData FindSchool(Vector3 from, float maxDistance);
        /// <summary>Daytime school hours (8-16 local solar time) at this place.</summary>
        bool IsSchoolHours(Vector3 dir);
        /// <summary>Grown-up scholars teaching (studying) within radius of the point.</summary>
        int TeachersNear(Vector3 at, float radius);
    }
}
