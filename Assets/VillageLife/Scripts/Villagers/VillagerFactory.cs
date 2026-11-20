using UnityEngine;

namespace VillageLife.Villagers
{
    /// <summary>Creates villagers with a unique identity, appearance and personality, and newborn children.</summary>
    public sealed class VillagerFactory
    {
        readonly NameGenerator _names;
        readonly System.Random _rng;
        int _nextId = 1;

        public VillagerFactory(NameGenerator names, int seed)
        {
            _names = names;
            _rng = new System.Random(seed);
        }

        public int NextId { get => _nextId; set => _nextId = value; }
        public System.Random Rng => _rng;

        public VillagerData Create(int settlementId, string speciesId, Gender gender, float age, Vector3 position)
        {
            _names.NextPerson(gender, out string first, out string family);
            var v = new VillagerData
            {
                Id = _nextId++,
                SettlementId = settlementId,
                SpeciesId = speciesId,
                FirstName = first,
                FamilyName = family,
                Gender = gender,
                AgeYears = age,
                Appearance = RaceBook.RandomAppearance(speciesId, _rng, gender),   // Stage 27: in the likeness of the race
                Traits = RaceBook.RandomTraits(speciesId, _rng),
                Position = position.normalized,
                PreviousPosition = position.normalized,
                Destination = position.normalized,
                Action = ActionType.Idle,
                Phase = ActionPhase.Performing,
                ActionDuration = 2f + (float)_rng.NextDouble() * 8f,
                CampSlot = _rng.Next(1000)
            };
            for (int i = 0; i < v.SkillXp.Length; i++) v.SkillXp[i] = (float)_rng.NextDouble() * Mathf.Max(0f, age - 14f) * 1.5f;
            return v;
        }

        /// <summary>A newborn: family name from the father, looks and personality inherited from both parents.</summary>
        public VillagerData CreateChild(VillagerData mother, VillagerData father, Vector3 position, int day) => CreateChild(mother, father, position, day, null);

        /// <summary>Stage 28: forced = the sex of the child (a tiny village that lacks boys or girls), null = by chance.</summary>
        public VillagerData CreateChild(VillagerData mother, VillagerData father, Vector3 position, int day, Gender? forced)
        {
            Gender g = forced ?? (_rng.NextDouble() < 0.5 ? Gender.Male : Gender.Female);
            string first = _names.NextFirstName(g, father.FamilyName);
            var v = new VillagerData
            {
                Id = _nextId++,
                SettlementId = mother.SettlementId,
                SpeciesId = mother.SpeciesId,
                FirstName = first,
                FamilyName = father.FamilyName,
                Gender = g,
                AgeYears = 0f,
                Appearance = Appearance.Inherit(mother.Appearance, father.Appearance, _rng, g),
                Traits = PersonalityTraits.Inherit(mother.Traits, father.Traits, _rng),
                Position = position.normalized,
                PreviousPosition = position.normalized,
                Destination = position.normalized,
                Action = ActionType.Idle,
                Phase = ActionPhase.Performing,
                MotherId = mother.Id,
                FatherId = father.Id,
                Generation = Mathf.Max(mother.Generation, father.Generation) + 1,
                BornDay = day,
                HomeBuildingId = mother.HomeBuildingId,
                CampSlot = _rng.Next(1000),
                Needs = new[] { 90f, 90f, 90f, 100f, 80f, 90f }
            };
            return v;
        }

        /// <summary>Founding population age mix: the first two are a young adult couple, then adults, children, an elder.</summary>
        public float FounderAge(int index, int count)
        {
            if (index < 2) return 19f + (float)_rng.NextDouble() * 6f;
            if (count >= 6 && index == count - 1) return 56f + (float)_rng.NextDouble() * 6f;
            if (count >= 8 && index >= count - 3) return 5f + (float)_rng.NextDouble() * 8f;
            return 18f + (float)_rng.NextDouble() * 20f;
        }
    }
}
