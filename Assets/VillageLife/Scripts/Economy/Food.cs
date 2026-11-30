using UnityEngine;
using VillageLife.Core;

namespace VillageLife.Economy
{
    /// <summary>
    /// Stage 18: every kind of food the villages grow, make, store, eat and trade. Saves store the kind as an int
    /// (Stockpile.Goods index), so new kinds are only ever appended.
    /// </summary>
    public enum FoodKind
    {
        Wheat, Rice, Flour, Bread, Potato, Carrot, Cabbage, Beet, Onion, Fruit, Berries, Meat, Fish, Milk, Cheese, Eggs, Honey,
        SmokedMeat, SmokedFish, DriedFruit, Jam, Butter,
        // Stage 21
        Grapes, Wine,
        // Stage 27: gathered in the wild and grown in gardens (appended: saves store the kind as an int)
        Mushrooms, Nuts, Herbs, Cherries, Plums, Pears
    }

    public enum FoodGroup { Grain, Vegetables, Fruit, Animal, Prepared }

    public static class FoodInfo
    {
        public const int Count = 30;

        static readonly string[] Names =
        {
            "Пшениця", "Рис", "Борошно", "Хліб", "Картопля", "Морква", "Капуста", "Буряк", "Цибуля", "Фрукти", "Ягоди", "М'ясо",
            "Риба", "Молоко", "Сир", "Яйця", "Мед", "Копчене м'ясо", "Копчена риба", "Сухофрукти", "Варення", "Масло", "Виноград", "Вино",
            "Гриби", "Горіхи", "Лікарські трави", "Вишні", "Сливи", "Груші"
        };

        /// <summary>Nourishment of one unit (berries = 1). 0 = cannot be eaten as it is (wheat, flour).</summary>
        static readonly float[] Value = { 0f, 1.2f, 0f, 1.8f, 1.3f, 0.9f, 1f, 1f, 0.6f, 1f, 1f, 1.6f, 1.6f, 1f, 1.7f, 1.2f, 1.4f, 1.8f, 1.8f, 1.3f, 1.4f, 1.2f, 1.0f, 0.8f, 1.1f, 1.5f, 0.4f, 0.9f, 1.0f, 1.0f };

        /// <summary>Share lost per day in storage (granary and pottery slow it down).</summary>
        static readonly float[] Spoil = { 0.003f, 0.003f, 0.004f, 0.06f, 0.008f, 0.015f, 0.02f, 0.01f, 0.006f, 0.04f, 0.06f, 0.08f, 0.08f, 0.12f, 0.01f, 0.05f, 0f, 0.008f, 0.008f, 0.004f, 0.002f, 0.03f, 0.05f, 0f, 0.07f, 0.004f, 0.01f, 0.06f, 0.05f, 0.04f };

        /// <summary>Base market price in coins per unit.</summary>
        static readonly float[] Price = { 1f, 1.3f, 1.8f, 3f, 1f, 1f, 1.1f, 1f, 1.1f, 1.6f, 1.2f, 2.2f, 2f, 1.3f, 3.2f, 1.5f, 4f, 3.4f, 3.2f, 2.6f, 3.4f, 3f, 1.8f, 5.5f, 1.6f, 2.4f, 2.8f, 1.8f, 1.7f, 1.7f };

        static readonly FoodGroup[] Groups =
        {
            FoodGroup.Grain, FoodGroup.Grain, FoodGroup.Grain, FoodGroup.Prepared, FoodGroup.Vegetables, FoodGroup.Vegetables, FoodGroup.Vegetables,
            FoodGroup.Vegetables, FoodGroup.Vegetables, FoodGroup.Fruit, FoodGroup.Fruit, FoodGroup.Animal, FoodGroup.Animal, FoodGroup.Animal,
            FoodGroup.Prepared, FoodGroup.Animal, FoodGroup.Prepared, FoodGroup.Prepared, FoodGroup.Prepared, FoodGroup.Prepared, FoodGroup.Prepared, FoodGroup.Prepared,
            FoodGroup.Fruit, FoodGroup.Prepared,
            FoodGroup.Vegetables, FoodGroup.Fruit, FoodGroup.Vegetables, FoodGroup.Fruit, FoodGroup.Fruit, FoodGroup.Fruit
        };

        static readonly string[] GroupNames = { "Зерно й борошно", "Овочі", "Фрукти та ягоди", "Від тварин", "Готові продукти" };

        public static string Name(FoodKind k) => Names[(int)k];
        public static float Nourishment(FoodKind k) => Value[(int)k];
        public static bool Edible(FoodKind k) => Value[(int)k] > 0f;
        public static float SpoilPerDay(FoodKind k) => Spoil[(int)k];
        public static float BasePrice(FoodKind k) => Price[(int)k];
        public static FoodGroup Group(FoodKind k) => Groups[(int)k];
        public static string GroupName(FoodGroup g) => GroupNames[(int)g];
        public static string Icon(FoodKind k) => "food_" + k.ToString().ToLowerInvariant();
        /// <summary>Lasts through the winter (grain, roots, smoked, dried, preserved, honey, cheese).</summary>
        public static bool Keeps(FoodKind k) => Spoil[(int)k] <= 0.01f;
    }

    /// <summary>Stage 18: what a field can grow. The product goes into Stockpile.Goods; flowers feed the bees.</summary>
    public enum CropKind { Wheat, Rice, Potato, Carrot, Cabbage, Beet, Onion, Flowers,
        // Stage 21
        Grapes }

    public static class CropInfo
    {
        public const int Count = 9;
        static readonly string[] Names = { "Пшениця", "Рис", "Картопля", "Морква", "Капуста", "Буряк", "Цибуля", "Квіти", "Виноград" };
        static readonly string[] FieldNames = { "Пшеничне поле", "Рисове поле", "Картопляне поле", "Морквяне поле", "Капустяне поле", "Бурякове поле", "Цибулеве поле", "Квіткове поле", "Виноградник" };
        /// <summary>Days from sowing to harvest.</summary>
        static readonly float[] Days = { 9f, 10f, 8f, 6f, 7f, 8f, 6f, 5f, 12f };
        /// <summary>Stage 76A: 4-season farming yield (×2.3 for 1 annual autumn harvest that feeds through winter).</summary>
        static readonly float[] Yield = { 92f, 88f, 78f, 60f, 60f, 64f, 52f, 0f, 70f };

        public static string Name(CropKind c) => Names[(int)c];
        public static string FieldName(CropKind c) => FieldNames[(int)c];
        public static float GrowDays(CropKind c) => Days[(int)c];
        public static float BaseYield(CropKind c) => Yield[(int)c];
        public static string Icon(CropKind c) => c == CropKind.Flowers ? "flowers" : c == CropKind.Grapes ? "food_grapes" : "food_" + c.ToString().ToLowerInvariant();

        public static FoodKind Product(CropKind c)
        {
            switch (c)
            {
                case CropKind.Rice: return FoodKind.Rice;
                case CropKind.Potato: return FoodKind.Potato;
                case CropKind.Carrot: return FoodKind.Carrot;
                case CropKind.Cabbage: return FoodKind.Cabbage;
                case CropKind.Beet: return FoodKind.Beet;
                case CropKind.Onion: return FoodKind.Onion;
                case CropKind.Grapes: return FoodKind.Grapes;
            }
            return FoodKind.Wheat;
        }

        /// <summary>Sowing is possible in spring and summer (winter crops of wheat also in autumn).</summary>
        public static bool CanSow(CropKind c, Season s)
        {
            if (s == Season.Winter) return false;
            if (s == Season.Autumn) return c == CropKind.Wheat || c == CropKind.Cabbage || c == CropKind.Onion;
            return true;
        }

        /// <summary>Climate fit 0..1.5 (rice wants heat and water, cabbage and potatoes like it cool, nothing grows in snow).</summary>
        public static float Climate(CropKind c, float tempC, float moisture)
        {
            if (tempC < -2f) return 0f;
            switch (c)
            {
                case CropKind.Rice: return tempC > 16f && moisture > 0.45f ? 1.4f : tempC > 12f ? 0.5f : 0.1f;
                case CropKind.Potato:
                case CropKind.Cabbage:
                case CropKind.Beet: return tempC < 22f ? 1.2f : 0.8f;
                case CropKind.Wheat: return moisture < 0.75f ? 1.2f : 0.9f;
                case CropKind.Flowers: return tempC > 4f ? 1.1f : 0.5f;
                case CropKind.Grapes: return tempC > 14f && moisture < 0.7f ? 1.4f : tempC > 9f ? 0.7f : 0.15f;   // sunny warm slopes
            }
            return 1f;
        }
    }
}
