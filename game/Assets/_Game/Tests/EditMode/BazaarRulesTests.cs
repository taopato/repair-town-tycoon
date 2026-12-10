using NUnit.Framework;
using UnityEngine;

namespace RepairTown.Tests
{
    public sealed class BazaarRulesTests
    {
        private static GameSave Fresh(long coins = 100000, bool allParcels = true)
        {
            var save = new GameSave { coins = coins };
            BazaarRules.Normalize(save.bazaar);
            // Most tests build on parcel 0, away from the plaza ring.
            if (allParcels) save.bazaar.parcels = 63;
            return save;
        }

        [Test]
        public void FreshBazaarOpensTheLawnAndThePlazaParcels()
        {
            GameSave save = Fresh(allParcels: false);
            Assert.That(save.bazaar.initialized, Is.True);
            Assert.That(BazaarRules.ParcelOpen(save.bazaar, 1) && BazaarRules.ParcelOpen(save.bazaar, 2), Is.True);
            Assert.That(BazaarRules.OpenParcelCount(save.bazaar), Is.EqualTo(2));
            Assert.That(BazaarRules.ParcelForSale(save.bazaar, 0) && BazaarRules.ParcelForSale(save.bazaar, 3), Is.True);
            Assert.That(BazaarRules.ParcelForSale(save.bazaar, 4), Is.False);
        }

        [Test]
        public void TheStarterLawnHasRoomForATeaStallOnThePath()
        {
            GameSave save = Fresh(allParcels: false);
            Assert.That(BazaarRules.CanPlace(BazaarGrid.Default(), save.bazaar, BazaarKind.TeaStall, 10, 3), Is.EqualTo(PlaceResult.Ok));
        }

        [Test]
        public void GridKeepsThePathsAndTheFountain()
        {
            BazaarGrid grid = BazaarGrid.Default();
            Assert.That(grid.Kind(5, 2), Is.EqualTo(CellKind.BuiltInPath));
            Assert.That(grid.Kind(40, 0), Is.EqualTo(CellKind.BuiltInPath));
            int fx = BazaarGrid.ToCellX(BazaarGrid.PlazaX), fy = BazaarGrid.ToCellY(BazaarGrid.PlazaZ);
            Assert.That(grid.Kind(fx, fy), Is.EqualTo(CellKind.Blocked));
            Assert.That(grid.Kind(fx, fy + 5), Is.EqualTo(CellKind.BuiltInPath));
            Assert.That(BazaarGrid.CellZ(2), Is.EqualTo(22.5f).Within(0.01f));
            Assert.That(BazaarGrid.CellX(40), Is.EqualTo(22f).Within(0.01f));
        }

        [Test]
        public void TeaStallNeedsAPathInFrontAndAnOpenParcel()
        {
            BazaarGrid grid = BazaarGrid.Default();
            GameSave save = Fresh(allParcels: false);
            Assert.That(BazaarRules.CanPlace(grid, save.bazaar, BazaarKind.TeaStall, 2, 3), Is.EqualTo(PlaceResult.Locked));
            save.bazaar.parcels = 63;
            Assert.That(BazaarRules.CanPlace(grid, save.bazaar, BazaarKind.TeaStall, 2, 6), Is.EqualTo(PlaceResult.NeedsPath));
            Assert.That(BazaarRules.CanPlace(grid, save.bazaar, BazaarKind.TeaStall, 2, 2), Is.EqualTo(PlaceResult.Blocked));
            long before = save.coins;
            Assert.That(BazaarRules.Place(grid, save, BazaarKind.TeaStall, 2, 3, out PlacedBuilding stall), Is.EqualTo(PlaceResult.Ok));
            Assert.That(save.coins, Is.EqualTo(before - BazaarRules.Price(BazaarKind.TeaStall, 0)));
            Assert.That(BazaarRules.Place(grid, save, BazaarKind.Table, 2, 3, out _), Is.EqualTo(PlaceResult.Occupied));
            Assert.That(BazaarRules.Place(grid, save, BazaarKind.TeaStall, 10, 3, out _), Is.EqualTo(PlaceResult.MaxCount));
            Assert.That(BazaarRules.Connected(grid, save.bazaar, stall), Is.True);
            Assert.That(BazaarRules.AccessCells(grid, save.bazaar, stall)[0], Is.EqualTo((3, 2)));
        }

        [Test]
        public void MovingIsFreeAndRemovingRefundsHalf()
        {
            BazaarGrid grid = BazaarGrid.Default();
            GameSave save = Fresh();
            BazaarRules.Place(grid, save, BazaarKind.Bench, 2, 4, out PlacedBuilding bench);
            long coins = save.coins;
            Assert.That(BazaarRules.Move(grid, save.bazaar, bench.id, 4, 5), Is.EqualTo(PlaceResult.Ok));
            Assert.That(save.coins, Is.EqualTo(coins));
            Assert.That(BazaarRules.Move(grid, save.bazaar, bench.id, 5, 5), Is.EqualTo(PlaceResult.Ok), "may overlap its own old cells");
            Assert.That(BazaarRules.Remove(save, bench.id), Is.True);
            Assert.That(save.coins, Is.EqualTo(coins + 30));
            Assert.That(save.bazaar.buildings, Is.Empty);
        }

        [Test]
        public void PathsCostFiveAndBuiltInPathsCannotBeErased()
        {
            BazaarGrid grid = BazaarGrid.Default();
            GameSave save = Fresh(100);
            Assert.That(BazaarRules.PaintPath(grid, save, 2, 3), Is.True);
            Assert.That(save.coins, Is.EqualTo(95));
            Assert.That(BazaarRules.PaintPath(grid, save, 2, 3), Is.False);
            Assert.That(BazaarRules.PaintPath(grid, save, 2, 2), Is.False);
            Assert.That(BazaarRules.ErasePath(save, 2, 2), Is.False);
            Assert.That(BazaarRules.ErasePath(save, 2, 3), Is.True);
            Assert.That(save.coins, Is.EqualTo(97));
        }

        [Test]
        public void ADetachedStallIsReportedUntilAPathJoinsIt()
        {
            BazaarGrid grid = BazaarGrid.Default();
            GameSave save = Fresh();
            BazaarRules.PaintPath(grid, save, 3, 7);
            Assert.That(BazaarRules.Place(grid, save, BazaarKind.TeaStall, 2, 8, out PlacedBuilding stall), Is.EqualTo(PlaceResult.Ok));
            Assert.That(BazaarRules.Connected(grid, save.bazaar, stall), Is.False);
            for (int y = 3; y <= 6; y++) Assert.That(BazaarRules.PaintPath(grid, save, 3, y), Is.True);
            Assert.That(BazaarRules.Connected(grid, save.bazaar, stall), Is.True);
        }

        [Test]
        public void ParcelsAreSoldOutwardsAtRisingPrices()
        {
            GameSave save = Fresh(2400, false);
            Assert.That(BazaarRules.BuyParcel(save, 3), Is.False);
            save.coins = 2500;
            Assert.That(BazaarRules.BuyParcel(save, 3), Is.True);
            Assert.That(save.coins, Is.EqualTo(0));
            Assert.That(BazaarRules.ParcelForSale(save.bazaar, 4), Is.True);
            Assert.That(BazaarRules.ParcelPrice(save.bazaar, 0), Is.EqualTo(6000));
            Assert.That(BazaarRules.BuyParcel(save, 0), Is.False);
        }

        [Test]
        public void PathfinderFollowsPathsWithoutCuttingCorners()
        {
            BazaarGrid grid = BazaarGrid.Default();
            GameSave save = Fresh();
            var route = BazaarPathfinder.Find(grid, save.bazaar, (0, 2), (47, 2));
            Assert.That(route, Is.Not.Null);
            Assert.That(route.Count, Is.EqualTo(2), "a straight run is two points");
            Assert.That(BazaarPathfinder.Find(grid, save.bazaar, (0, 2), (5, 9)), Is.Null);
            // An L of painted cells: the corner is kept, no diagonal through the empty cell.
            BazaarRules.PaintPath(grid, save, 2, 3);
            BazaarRules.PaintPath(grid, save, 2, 4);
            BazaarRules.PaintPath(grid, save, 3, 4);
            var corner = BazaarPathfinder.Find(grid, save.bazaar, (1, 2), (3, 4));
            Assert.That(corner, Is.Not.Null);
            foreach (var cell in corner) Assert.That(BazaarRules.Walkable(grid, save.bazaar, cell.x, cell.y), Is.True);
            Assert.That(corner.Contains((2, 4)), Is.True);
        }

        [Test]
        public void TwentyRandomLayoutsAgreeWithReachability()
        {
            var random = new System.Random(43);
            for (int layout = 0; layout < 20; layout++)
            {
                BazaarGrid grid = BazaarGrid.Default();
                GameSave save = Fresh();
                for (int i = 0; i < 160; i++) BazaarRules.PaintPath(grid, save, random.Next(BazaarGrid.Width), random.Next(BazaarGrid.Height));
                bool[] reach = BazaarRules.ReachableFromGates(grid, save.bazaar);
                for (int probe = 0; probe < 40; probe++)
                {
                    int x = random.Next(BazaarGrid.Width), y = random.Next(BazaarGrid.Height);
                    if (!BazaarRules.Walkable(grid, save.bazaar, x, y)) continue;
                    var route = BazaarPathfinder.Find(grid, save.bazaar, BazaarGrid.Gates[0], (x, y));
                    Assert.That(route != null, Is.EqualTo(reach[BazaarGrid.Index(x, y)]), "layout " + layout + " cell " + x + "," + y);
                    if (route == null) continue;
                    for (int i = 1; i < route.Count; i++)
                    {
                        int dx = System.Math.Sign(route[i].x - route[i - 1].x), dy = System.Math.Sign(route[i].y - route[i - 1].y);
                        for (var at = route[i - 1]; at != route[i]; at = (at.x + dx, at.y + dy))
                            Assert.That(BazaarRules.Walkable(grid, save.bazaar, at.x, at.y), Is.True);
                    }
                }
            }
        }

        [Test]
        public void TeaPaysMoreAndBrewsFasterWithLevelsAndCharmCaps()
        {
            Assert.That(BazaarRules.TeaPrice(1, 0), Is.EqualTo(12));
            Assert.That(BazaarRules.TeaPrice(3, 0), Is.EqualTo(24));
            Assert.That(BazaarRules.TeaSeconds(1), Is.EqualTo(4f));
            Assert.That(BazaarRules.TeaSeconds(5), Is.EqualTo(2.4f).Within(0.001f));
            Assert.That(BazaarRules.UpgradeCost(2, 0), Is.EqualTo(500));
            GameSave save = Fresh();
            BazaarGrid grid = BazaarGrid.Default();
            for (int x = 0; x < 16 && BazaarRules.Charm(save.bazaar) < 40; x++)
                for (int y = 8; y < 13; y++) BazaarRules.Place(grid, save, BazaarKind.Lamp, x, y, out _);
            Assert.That(BazaarRules.ArrivalFactor(save.bazaar), Is.EqualTo(1.3).Within(0.0001));
        }

        [Test]
        public void SaveRoundTripKeepsTheBazaar()
        {
            GameSave save = Fresh();
            BazaarRules.Place(BazaarGrid.Default(), save, BazaarKind.TeaStall, 2, 3, out _);
            BazaarRules.Upgrade(save, 1);
            GameSave loaded = JsonUtility.FromJson<GameSave>(JsonUtility.ToJson(save));
            BazaarRules.Normalize(loaded.bazaar);
            Assert.That(loaded.bazaar.buildings.Count, Is.EqualTo(1));
            Assert.That(loaded.bazaar.buildings[0].level, Is.EqualTo(2));
            Assert.That(loaded.bazaar.nextId, Is.EqualTo(2));
            GameSave old = JsonUtility.FromJson<GameSave>("{\"version\":14,\"coins\":5}");
            BazaarRules.Normalize(old.bazaar);
            Assert.That(old.bazaar.parcels, Is.EqualTo(BazaarRules.StartParcels));
        }
    }
}
