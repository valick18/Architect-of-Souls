using System.Collections.Generic;

namespace VillageLife.Villagers
{
    /// <summary>Generates world-unique villager and settlement names.</summary>
    public sealed class NameGenerator
    {
        static readonly string[] Male = { "Андрій", "Богдан", "Василь", "Григорій", "Дмитро", "Євген", "Іван", "Олег", "Тарас", "Микола", "Петро", "Остап", "Ярослав", "Максим", "Роман", "Степан", "Юрій", "Святослав", "Назар", "Матвій", "Орест", "Захар", "Мирон", "Лука" };
        static readonly string[] Female = { "Оксана", "Олена", "Марія", "Ганна", "Ірина", "Катерина", "Соломія", "Леся", "Дарина", "Зоряна", "Наталія", "Христина", "Мирослава", "Софія", "Яна", "Уляна", "Віра", "Надія", "Любов", "Злата", "Мар'яна", "Ольга", "Тетяна", "Василина" };
        static readonly string[] Family = { "Коваленко", "Шевченко", "Бондаренко", "Ткаченко", "Кравчук", "Мельник", "Поліщук", "Савчук", "Гончаренко", "Лисенко", "Руденко", "Марченко", "Петренко", "Клименко", "Олійник", "Бойко", "Ковальчук", "Мороз", "Сидоренко", "Павленко", "Вовк", "Гнатюк", "Дорошенко", "Ничипорук" };
        static readonly string[] Places =
        {
            "Вербівка", "Калинівка", "Соснівка", "Березівка", "Липове", "Яблунівка", "Зелений Гай", "Тихий Берег",
            "Сонячне", "Вишневе", "Дубове", "Ясенівка", "Кринички", "Витоки", "Світлодар", "Заріччя",
            "Поділля", "Малинівка", "Озерне", "Степове", "Гірське", "Лугівка", "Річкове", "Лісове",
            "Квітневе", "Журавлівка", "Соколівка", "Орлівка", "Лебедин", "Ластівка", "Черешневе", "Горіхове",
            "Тополеве", "Кленове", "Вільхівка", "Романівка", "Богданівка", "Іванівка", "Миколаївка", "Тарасівка",
            "Зоряне", "Веселка", "Світанок", "Затишне", "Приморське", "Затока", "Гавань", "Пристань",
            "Берегове", "Хвильове", "Кам'янка", "Піщане", "Глиняне", "Золотий Луг", "Тиха Долина", "Білий Яр"
        };

        readonly HashSet<string> _usedPeople = new HashSet<string>();
        readonly HashSet<string> _usedPlaces = new HashSet<string>();
        readonly System.Random _rng;

        public NameGenerator(int seed) { _rng = new System.Random(seed); }

        public void Reserve(string fullName) => _usedPeople.Add(fullName);
        public void ReservePlace(string name) => _usedPlaces.Add(name);

        public void NextPerson(Gender g, out string first, out string family)
        {
            var pool = g == Gender.Male ? Male : Female;
            for (int attempt = 0; attempt < 200; attempt++)
            {
                first = VillageLife.Core.Loc.Tr(pool[_rng.Next(pool.Length)]);
                family = VillageLife.Core.Loc.Tr(Family[_rng.Next(Family.Length)]);
                if (_usedPeople.Add(first + " " + family)) return;
            }
            first = VillageLife.Core.Loc.Tr(pool[_rng.Next(pool.Length)]);
            int n = 2;
            do { family = VillageLife.Core.Loc.Tr(Family[_rng.Next(Family.Length)]) + " " + n++; } while (!_usedPeople.Add(first + " " + family));
        }

        /// <summary>First name for a child of the given family, unique as a full name.</summary>
        public string NextFirstName(Gender g, string family)
        {
            var pool = g == Gender.Male ? Male : Female;
            for (int attempt = 0; attempt < 100; attempt++)
            {
                string first = VillageLife.Core.Loc.Tr(pool[_rng.Next(pool.Length)]);
                if (_usedPeople.Add(first + " " + family)) return first;
            }
            int n = 2;
            string name;
            do { name = VillageLife.Core.Loc.Tr(pool[_rng.Next(pool.Length)]) + " " + n++; } while (!_usedPeople.Add(name + " " + family));
            return name;
        }

        public string NextPlace()
        {
            for (int attempt = 0; attempt < 50; attempt++)
            {
                string p = VillageLife.Core.Loc.Tr(Places[_rng.Next(Places.Length)]);
                if (_usedPlaces.Add(p)) return p;
            }
            int n = 2;
            string name;
            do { name = VillageLife.Core.Loc.Tr(Places[_rng.Next(Places.Length)]) + "-" + n++; } while (!_usedPlaces.Add(name));
            return name;
        }
    }
}
