using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace RepairTown.Tests
{
    public sealed class CustomizeRulesTests
    {
        [Test]
        public void Layout_SwapKeepsEveryPlotTaken()
        {
            int[] layout = (int[])CustomizeRules.DefaultLayout.Clone();
            Assert.IsTrue(CustomizeRules.IsValidLayout(layout));
            Assert.AreEqual(0, CustomizeRules.BusinessAt(layout, 0));
            Assert.IsTrue(CustomizeRules.SwapPlots(layout, 0, 5));
            Assert.AreEqual(5, layout[0]);
            Assert.AreEqual(0, layout[5]);
            Assert.IsTrue(CustomizeRules.IsValidLayout(layout));
            Assert.IsFalse(CustomizeRules.SwapPlots(layout, 2, 2));
            Assert.IsFalse(CustomizeRules.IsValidLayout(new[] { 0, 0, 1, 2, 3, 4 }));
            Assert.IsFalse(CustomizeRules.IsValidLayout(new[] { 0, 1, 2 }));
        }

        [Test]
        public void Style_OwnedOptionsAndCharmBonus()
        {
            ShopStyleSave style = new ShopStyleSave();
            Assert.AreEqual(1d, CustomizeRules.ArrivalFactor(style), 1e-9);
            Assert.IsTrue(CustomizeRules.Owns(style, CustomizeRules.Roof, 0));
            Assert.IsFalse(CustomizeRules.Owns(style, CustomizeRules.Roof, 2));
            CustomizeRules.Grant(style, CustomizeRules.Roof, 2);
            Assert.IsTrue(CustomizeRules.Owns(style, CustomizeRules.Roof, 2));
            style.choice[CustomizeRules.Roof] = 2;
            style.choice[CustomizeRules.Wall] = 3; // not owned: normalisation drops it
            CustomizeRules.NormalizeStyle(style);
            Assert.AreEqual(0, style.choice[CustomizeRules.Wall]);
            Assert.AreEqual(1.04d, CustomizeRules.ArrivalFactor(style), 1e-9);
            for (int category = 0; category < CustomizeRules.CategoryCount; category++)
            {
                CustomizeRules.Grant(style, category, 1);
                style.choice[category] = 1;
            }
            Assert.AreEqual(1d + CustomizeRules.MaxBonus, CustomizeRules.ArrivalFactor(style), 1e-9);
            Assert.AreEqual(20, CustomizeRules.CharmPercent(style));
        }

        [Test]
        public void Prices_GoldScalesWithShopAndPremiumIsDiamonds()
        {
            int[] cheap = { 100 }, dear = { 1000 };
            Assert.AreEqual(0, CustomizeRules.GoldPrice(cheap, CustomizeRules.Floor, 0));
            Assert.Less(CustomizeRules.GoldPrice(cheap, CustomizeRules.Floor, 1), CustomizeRules.GoldPrice(dear, CustomizeRules.Floor, 1));
            Assert.Less(CustomizeRules.GoldPrice(cheap, CustomizeRules.Plants, 1), CustomizeRules.GoldPrice(cheap, CustomizeRules.Plants, 2));
            for (int category = CustomizeRules.Plants; category < CustomizeRules.CategoryCount; category++)
            {
                Assert.IsTrue(CustomizeRules.IsDiamondItem(category, 3));
                Assert.AreEqual(0, CustomizeRules.GoldPrice(cheap, category, 3));
            }
            Assert.IsFalse(CustomizeRules.IsDiamondItem(CustomizeRules.Wall, 7));
        }

        [Test]
        public void Save_OldSaveGetsDefaultLayoutAndStyles()
        {
            string path = Path.Combine(Path.GetTempPath(), "repair-town-customize-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                GameSave old = new GameSave { plotOf = null, shopStyles = null };
                File.WriteAllText(path, JsonUtility.ToJson(old));
                GameSave loaded = SaveSystem.Load(path, 3, 5, 7);
                Assert.IsNotNull(loaded);
                CollectionAssert.AreEqual(CustomizeRules.DefaultLayout, loaded.plotOf);
                Assert.AreEqual(CustomizeRules.WorkshopCount, loaded.shopStyles.Length);
                foreach (ShopStyleSave style in loaded.shopStyles) Assert.AreEqual(CustomizeRules.CategoryCount, style.choice.Length);

                loaded.plotOf = new[] { 5, 1, 3, 4, 2, 0 };
                CustomizeRules.Grant(loaded.shopStyles[1], CustomizeRules.Floor, 2);
                loaded.shopStyles[1].choice[CustomizeRules.Floor] = 2;
                SaveSystem.Save(path, loaded);
                GameSave again = SaveSystem.Load(path, 3, 5, 7);
                CollectionAssert.AreEqual(new[] { 5, 1, 3, 4, 2, 0 }, again.plotOf);
                Assert.AreEqual(2, again.shopStyles[1].choice[CustomizeRules.Floor]);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
            }
        }
    }
}
