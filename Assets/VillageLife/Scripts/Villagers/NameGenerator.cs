using System.Collections.Generic;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Generates world-unique villager and settlement names.
    /// Stage 90 (report 124853): uses genuine native English names when Loc.IsEn is true (zero Ukrainian transliteration!)
    /// and native Ukrainian names when Ukrainian is active.
    /// </summary>
    public sealed class NameGenerator
    {
        static readonly string[] MaleUk = { "Андрій", "Богдан", "Василь", "Григорій", "Дмитро", "Євген", "Іван", "Олег", "Тарас", "Микола", "Петро", "Остап", "Ярослав", "Максим", "Роман", "Степан", "Юрій", "Святослав", "Назар", "Матвій", "Орест", "Захар", "Мирон", "Лука" };
        static readonly string[] FemaleUk = { "Оксана", "Олена", "Марія", "Ганна", "Ірина", "Катерина", "Соломія", "Леся", "Дарина", "Зоряна", "Наталія", "Христина", "Мирослава", "Софія", "Яна", "Уляна", "Віра", "Надія", "Любов", "Злата", "Мар'яна", "Ольга", "Тетяна", "Василина" };
        static readonly string[] FamilyUk = { "Коваленко", "Шевченко", "Бондаренко", "Ткаченко", "Кравчук", "Мельник", "Поліщук", "Савчук", "Гончаренко", "Лисенко", "Руденко", "Марченко", "Петренко", "Клименко", "Олійник", "Бойко", "Ковальчук", "Мороз", "Сидоренко", "Павленко", "Вовк", "Гнатюк", "Дорошенко", "Ничипорук" };
        static readonly string[] PlacesUk =
        {
            "Вербівка", "Калинівка", "Соснівка", "Березівка", "Липове", "Яблунівка", "Зелений Гай", "Тихий Берег",
            "Сонячне", "Вишневе", "Дубове", "Ясенівка", "Кринички", "Витоки", "Світлодар", "Заріччя",
            "Поділля", "Малинівка", "Озерне", "Степове", "Гірське", "Лугівка", "Річкове", "Лісове",
            "Квітневе", "Журавлівка", "Соколівка", "Орлівка", "Лебедин", "Ластівка", "Черешневе", "Горіхове",
            "Тополеве", "Кленове", "Вільхівка", "Романівка", "Богданівка", "Зоряний Гай", "Миколаївка", "Тарасівка",
            "Зоряне", "Веселка", "Світанок", "Затишне", "Приморське", "Затока", "Гавань", "Пристань",
            "Берегове", "Хвильове", "Кам'янка", "Піщане", "Глиняне", "Золотий Луг", "Тиха Долина", "Білий Яр"
        };

        static readonly string[] MaleEn = { "Arthur", "Oliver", "Henry", "Edward", "William", "Thomas", "James", "George", "Samuel", "Daniel", "Nathan", "Lucas", "Benjamin", "Owen", "Ethan", "Caleb", "Liam", "Noah", "Julian", "Victor", "Martin", "Simon", "David", "Peter" };
        static readonly string[] FemaleEn = { "Clara", "Eleanor", "Rose", "Alice", "Emma", "Grace", "Hannah", "Charlotte", "Amelia", "Evelyn", "Lucy", "Nora", "Martha", "Sophia", "Lillian", "Audrey", "Julia", "Hazel", "Iris", "Violet", "Margaret", "Sarah", "Emily", "Claire" };
        static readonly string[] FamilyEn = { "Miller", "Thorne", "Ashford", "Baker", "Carter", "Fletcher", "Wright", "Turner", "Cooper", "Ward", "Bennett", "Brooks", "Foster", "Hawkins", "Palmer", "Reed", "Stone", "Walker", "Wood", "Clarke", "Hayes", "Mercer", "Grant", "Ellis" };
        static readonly string[] PlacesEn =
        {
            "Willowbrook", "Oakridge", "Pinehaven", "Birchwood", "Lindenvale", "Appleford", "Greenwood", "Quietshore",
            "Sunfield", "Cherrywood", "Oakhaven", "Ashford", "Clearwell", "Springhead", "Brightvale", "Riverbend",
            "Meadowbrook", "Berryhill", "Lakeview", "Highsteppe", "Stonehill", "Fairfield", "Brookside", "Forestglen",
            "Bloomfield", "Cranehollow", "Falconridge", "Eaglecrest", "Swanlake", "Swallowtail", "Orchardton", "Nutwood",
            "Poplarvale", "Maplecrest", "Alderbrook", "Rosewood", "Starwood", "Dawnwatch", "Cozyhollow", "Seabreeze",
            "Bayhaven", "Harborview", "Goldmeadow", "Quietvalley", "Whitecreek", "Silverford", "Redcliff", "Sandbay"
        };

        readonly HashSet<string> _usedPeople = new HashSet<string>();
        readonly HashSet<string> _usedPlaces = new HashSet<string>();
        readonly System.Random _rng;

        public NameGenerator(int seed) { _rng = new System.Random(unchecked(seed * 486187739 ^ System.Environment.TickCount)); }

        public void Reserve(string fullName) => _usedPeople.Add(fullName);
        public void ReservePlace(string name) => _usedPlaces.Add(name);

        static string[] MalePool() => VillageLife.Core.Loc.IsEn ? MaleEn : MaleUk;
        static string[] FemalePool() => VillageLife.Core.Loc.IsEn ? FemaleEn : FemaleUk;
        static string[] FamilyPool() => VillageLife.Core.Loc.IsEn ? FamilyEn : FamilyUk;
        static string[] PlacePool() => VillageLife.Core.Loc.IsEn ? PlacesEn : PlacesUk;

        public void NextPerson(Gender g, out string first, out string family)
        {
            var pool = g == Gender.Male ? MalePool() : FemalePool();
            var famPool = FamilyPool();
            for (int attempt = 0; attempt < 200; attempt++)
            {
                first = pool[_rng.Next(pool.Length)];
                family = famPool[_rng.Next(famPool.Length)];
                if (_usedPeople.Add(first + " " + family)) return;
            }
            first = pool[_rng.Next(pool.Length)];
            int n = 2;
            do { family = famPool[_rng.Next(famPool.Length)] + " " + n++; } while (!_usedPeople.Add(first + " " + family));
        }

        /// <summary>First name for a child of the given family, unique as a full name.</summary>
        public string NextFirstName(Gender g, string family)
        {
            var pool = g == Gender.Male ? MalePool() : FemalePool();
            for (int attempt = 0; attempt < 100; attempt++)
            {
                string first = pool[_rng.Next(pool.Length)];
                if (_usedPeople.Add(first + " " + family)) return first;
            }
            int n = 2;
            string name;
            do { name = pool[_rng.Next(pool.Length)] + " " + n++; } while (!_usedPeople.Add(name + " " + family));
            return name;
        }

        public string NextPlace()
        {
            var pool = PlacePool();
            for (int attempt = 0; attempt < 50; attempt++)
            {
                string p = pool[_rng.Next(pool.Length)];
                if (_usedPlaces.Add(p)) return p;
            }
            int n = 2;
            string name;
            do { name = pool[_rng.Next(pool.Length)] + " " + n++; } while (!_usedPlaces.Add(name));
            return name;
        }
    }
}
