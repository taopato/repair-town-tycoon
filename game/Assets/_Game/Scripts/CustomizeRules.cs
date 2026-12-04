using System;

namespace RepairTown
{
    // Look of one workshop: an option per category (0 = original look) and, per category,
    // a bit mask of the options already bought, so switching back to an owned option is free.
    [Serializable]
    public sealed class ShopStyleSave
    {
        public int[] choice = new int[CustomizeRules.CategoryCount];
        public int[] owned = new int[CustomizeRules.CategoryCount];
        public int theme;
        public int accent;
        public int themesOwned;
        public bool themesMigrated;
    }

    // v24 player customisation: where every business stands in the bazaar, and how each workshop looks inside.
    public static class CustomizeRules
    {
        public const int PlotCount = 6;
        public const int BusinessCount = 6; // 4 workshops, then the 2 resale stores
        public const int WorkshopCount = 4;
        public const int CategoryCount = 6;
        public const int ThemeCount = 4;
        public const int AccentCount = 4;
        private static readonly int[] ThemeReputation = { 0, 5, 12, 25 };
        private static readonly int[] ThemeMastery = { 0, 1, 2, 4 };
        public const int Wall = 0, Floor = 1, Plants = 2, WallArt = 3, Lights = 4, Roof = 5;

        // Plot p: column p % 3 (west, middle, east), row p / 3 (0 = main street, 1 = back lane).
        // Business -> plot, matching the town before v24.
        public static readonly int[] DefaultLayout = { 0, 1, 3, 4, 2, 5 };
        public static readonly int[] OptionCounts = { 8, 5, 4, 4, 4, 4 };

        // Gold price as a multiple of the workshop's first bench price; 0 = free or paid with diamonds.
        private static readonly double[][] GoldFactors =
        {
            new[] { 0, 0.4, 0.4, 0.4, 0.5, 0.5, 0.6, 0.8 },
            new[] { 0, 1.0, 1.5, 2.2, 3.2 },
            new[] { 0, 1.0, 2.5, 0 },
            new[] { 0, 1.2, 3.0, 0 },
            new[] { 0, 1.5, 3.5, 0 },
            new[] { 0, 2.0, 4.5, 0 }
        };

        private static readonly int[][] DiamondPrices =
        {
            new[] { 0, 0, 0, 0, 0, 0, 0, 0 },
            new[] { 0, 0, 0, 0, 0 },
            new[] { 0, 0, 0, 20 },
            new[] { 0, 0, 0, 25 },
            new[] { 0, 0, 0, 30 },
            new[] { 0, 0, 0, 40 }
        };

        public const double CosmeticBonus = 0.02; // wall paint, floor
        public const double ItemBonus = 0.04;     // plants, wall art, lights, roof
        public const double MaxBonus = 2 * CosmeticBonus + 4 * ItemBonus;

        public static void Normalize(GameSave save)
        {
            if (save == null) return;
            if (!IsValidLayout(save.plotOf)) save.plotOf = (int[])DefaultLayout.Clone();
            if (save.shopStyles == null || save.shopStyles.Length != WorkshopCount)
            {
                ShopStyleSave[] styles = new ShopStyleSave[WorkshopCount];
                for (int i = 0; i < WorkshopCount; i++)
                    styles[i] = save.shopStyles != null && i < save.shopStyles.Length ? save.shopStyles[i] : null;
                save.shopStyles = styles;
            }
            for (int i = 0; i < WorkshopCount; i++)
            {
                if (save.shopStyles[i] == null) save.shopStyles[i] = new ShopStyleSave();
                NormalizeStyle(save.shopStyles[i]);
                NormalizeThemes(save.shopStyles[i]);
            }
        }

        public static void NormalizeStyle(ShopStyleSave style)
        {
            if (style.choice == null || style.choice.Length != CategoryCount) style.choice = Resize(style.choice);
            if (style.owned == null || style.owned.Length != CategoryCount) style.owned = Resize(style.owned);
            for (int category = 0; category < CategoryCount; category++)
            {
                int c = style.choice[category];
                if (c < 0 || c >= OptionCounts[category] || !Owns(style, category, c)) style.choice[category] = 0;
                style.owned[category] &= (1 << OptionCounts[category]) - 1;
            }
        }

        public static bool HasTheme(ShopStyleSave style, int theme)
        {
            return theme >= 0 && theme < ThemeCount && (theme == 0 || (style.themesOwned & (1 << theme)) != 0);
        }

        public static void NormalizeThemes(ShopStyleSave style)
        {
            if (!style.themesMigrated)
            {
                bool hadDecor = Array.Exists(style.owned, selection => (selection & ~1) != 0);
                if (hadDecor)
                {
                    style.themesOwned |= 1 << 1;
                    style.theme = 1;
                }
                style.themesMigrated = true;
            }
            style.themesOwned &= (1 << ThemeCount) - 1;
            if (!HasTheme(style, style.theme)) style.theme = 0;
            if (style.accent < 0 || style.accent >= AccentCount) style.accent = 0;
        }

        public static int RequiredReputation(int theme) => ThemeReputation[theme];

        public static int RequiredMastery(int theme) => ThemeMastery[theme];

        public static bool ThemeUnlocked(int theme, int mastery, long reputation) =>
            reputation >= RequiredReputation(theme) || mastery >= RequiredMastery(theme);

        public static long ThemeGold(int theme, int firstBenchPrice) =>
            theme == 0 ? 0 : Math.Max(30, firstBenchPrice * (theme + 1L) * 5L / 2L);

        public static int ThemeDiamonds(int theme) => theme == 0 ? 0 : 8 * theme + 4;

        public static int ThemeTier(int mastery) => mastery >= 4 ? 3 : mastery >= 1 ? 2 : 1;

        public static int ThemeCharm(int theme, int mastery) => theme == 0 ? 0 : ThemeTier(mastery) * 6;

        private static int[] Resize(int[] values)
        {
            int[] result = new int[CategoryCount];
            if (values != null) Array.Copy(values, result, Math.Min(values.Length, CategoryCount));
            return result;
        }

        public static bool IsValidLayout(int[] layout)
        {
            if (layout == null || layout.Length != BusinessCount) return false;
            bool[] used = new bool[PlotCount];
            foreach (int plot in layout)
            {
                if (plot < 0 || plot >= PlotCount || used[plot]) return false;
                used[plot] = true;
            }
            return true;
        }

        public static int BusinessAt(int[] layout, int plot)
        {
            for (int business = 0; business < layout.Length; business++)
                if (layout[business] == plot) return business;
            return -1;
        }

        // Swaps whatever stands on the two plots; every plot is always taken.
        public static bool SwapPlots(int[] layout, int plotA, int plotB)
        {
            if (!IsValidLayout(layout) || plotA == plotB) return false;
            int a = BusinessAt(layout, plotA), b = BusinessAt(layout, plotB);
            if (a < 0 || b < 0) return false;
            layout[a] = plotB;
            layout[b] = plotA;
            return true;
        }

        public static bool SameLayout(int[] a, int[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public static bool Owns(ShopStyleSave style, int category, int option)
        {
            if (option == 0) return true;
            if (style == null || style.owned == null || category < 0 || category >= style.owned.Length) return false;
            return (style.owned[category] & (1 << option)) != 0;
        }

        public static bool IsDiamondItem(int category, int option) { return DiamondPrice(category, option) > 0; }

        public static int DiamondPrice(int category, int option)
        {
            if (category < 0 || category >= CategoryCount || option < 0 || option >= OptionCounts[category]) return 0;
            return DiamondPrices[category][option];
        }

        public static long GoldPrice(int[] stationCosts, int category, int option)
        {
            if (category < 0 || category >= CategoryCount || option <= 0 || option >= OptionCounts[category]) return 0;
            if (IsDiamondItem(category, option)) return 0;
            long basePrice = stationCosts != null && stationCosts.Length > 0 ? Math.Max(1, stationCosts[0]) : 100;
            long price = (long)Math.Round(basePrice * GoldFactors[category][option]);
            // Round to a tidy shop price (multiples of 10 / 50).
            return price >= 1000 ? (price + 25) / 50 * 50 : Math.Max(10, (price + 5) / 10 * 10);
        }

        public static void Grant(ShopStyleSave style, int category, int option)
        {
            if (option <= 0 || option >= OptionCounts[category]) return;
            style.owned[category] |= 1 << option;
        }

        // More customers come to a shop that looks cared for: up to +20 %.
        public static double ArrivalFactor(ShopStyleSave style)
        {
            if (style == null || style.choice == null || style.choice.Length != CategoryCount) return 1d;
            double bonus = 0;
            for (int category = 0; category < CategoryCount; category++)
                if (style.choice[category] > 0) bonus += category <= Floor ? CosmeticBonus : ItemBonus;
            return 1d + Math.Min(bonus, MaxBonus);
        }

        public static int CharmPercent(ShopStyleSave style) { return (int)Math.Round((ArrivalFactor(style) - 1d) * 100d); }
    }
}
