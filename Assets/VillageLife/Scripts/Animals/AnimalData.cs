using System;
using UnityEngine;

namespace VillageLife.Animals
{
    /// <summary>
    /// One animal (wild or tame). Saved whole through JsonUtility (SaveGame.Animals); fields added later keep their
    /// defaults in older files. Positions are unit directions on the planet, like villagers.
    /// </summary>
    [Serializable]
    public sealed class AnimalData
    {
        public int Id;
        public AnimalKind Kind;
        public int Variant;
        public bool Male;
        public Vector3 Position;
        public Vector3 Destination;
        /// <summary>Centre of the herd's range (wild) - drifts slowly with the herd leader.</summary>
        public Vector3 Home;
        public int HerdId;
        /// <summary>Settlement whose surroundings this animal lives in (simulation area / LOD).</summary>
        public int AreaId = -1;
        public bool Tame;
        public int OwnerSettlementId = -1;
        /// <summary>Stage 67: specific villager owner for tame dogs (follows &amp; protects owner instead of sitting in pens!).</summary>
        public int OwnerVillagerId67 = -1;
        public bool OwnerPrayedResurrect67;
        public float Health = 50f;
        public bool Alive = true;
        public float Hunger = 80f;            // 100 = full
        public float AgeDays;
        public AnimalState State;
        public float StateMinutes;
        public float StateDuration = 5f;
        public int TargetAnimalId = -1;
        public int TargetVillagerId = -1;
        /// <summary>Villager that hurt this animal last (boars, bears and wolves fight back).</summary>
        public int ProvokerId = -1;
        public bool Raider;
        public double RaidUntil;
        public float AttackCooldown;
        /// <summary>Product stored on a tame animal, waiting for a herder (milk, eggs, wool units).</summary>
        public float Produce;
        public float Produce2;
        public float TameProgress;
        public double DiedAt;
        public string DeathCause;
        /// <summary>Stage 30: driven away by the god (card «Прогнати»): until this game minute it keeps far from the village
        /// centred at ShooedFrom and attacks nobody there. 0 in older saves.</summary>
        public double ShooedUntil;
        public Vector3 ShooedFrom;
        /// <summary>Stage 30 (task part 3): villagers this animal went for in the current attack (limit 1-2), people it killed,
        /// size of the raiding pack it came with. 0 in older saves.</summary>
        public int TargetsTried;
        public int Victims;
        public int PackSize;

        // ---- runtime only ----
        [NonSerialized] public Vector3 PreviousPosition;
        [NonSerialized] public float Speed;           // current speed, units per game minute (animation)
        [NonSerialized] public int TamerId = -1;      // villager trying to tame it now
        [NonSerialized] public int ThinkCounter;
        [NonSerialized] public float LungeTimer;      // > 0 while biting (view lunge)

        public AnimalKindInfo Info => AnimalInfo.Get(Kind);
        public string Name => AnimalInfo.Name(Kind);
        public bool Wild => !Tame;
        public float MaxHealth => Info.MaxHealth;

        public void ResetRuntime()
        {
            PreviousPosition = Position;
            Speed = 0f;
            TamerId = -1;
            ThinkCounter = Id % 4;
            LungeTimer = 0f;
        }
    }
}
