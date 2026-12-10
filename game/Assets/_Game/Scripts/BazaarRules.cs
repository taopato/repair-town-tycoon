using System;
using System.Collections.Generic;

namespace RepairTown
{
    // V43-C Açık Çarşı: the park strip behind the back lane, on a 1 m grid the player builds on.
    [Serializable]
    public sealed class PlacedBuilding
    {
        public int type;
        public int id;
        public int x;
        public int y;
        public int level = 1;
    }

    [Serializable]
    public sealed class BazaarSave
    {
        // JsonUtility fills a missing object with defaults, so a fresh bazaar is told apart by this flag.
        public bool initialized;
        public List<PlacedBuilding> buildings = new List<PlacedBuilding>();
        public List<int> pathCells = new List<int>();
        public int parcels;
        public int nextId = 1;
        public long foodEarned;
        public int foodSales;
        public bool hintShown;
    }

    public enum BazaarKind { TeaStall, Table, Bench, Tree, Flowers, Planter, Lamp }

    public enum PlaceResult { Ok, OutOfBounds, Locked, Blocked, Occupied, NeedsPath, NoGold, MaxCount }

    public struct BazaarItem
    {
        public BazaarKind kind;
        public int width;
        public int depth;
        public long price;
        public int charm;
        public int maxCount;
        public string key;
    }

    public enum CellKind { Free, BuiltInPath, Blocked }

    // Fixed layout of the strip: the park path, the plaza ring and the passage are paths nobody can erase;
    // the fountain and the street lamps are in the way.
    public sealed class BazaarGrid
    {
        public const int Width = 48, Height = 13;
        public const float OriginX = -18.5f, OriginZ = 20f;
        public const int ParcelWidth = 8, ParcelCount = 6;
        public const float PlazaX = 5.5f, PlazaZ = 26f;
        public static readonly (int x, int y)[] Gates = { (0, 2), (47, 2), (40, 0) };

        private readonly CellKind[] cells = new CellKind[Width * Height];

        public static BazaarGrid Default()
        {
            var grid = new BazaarGrid();
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                double dx = CellX(x) - PlazaX, dz = CellZ(y) - PlazaZ;
                double distance = Math.Sqrt(dx * dx + dz * dz);
                if (distance < 4.4) grid.cells[Index(x, y)] = CellKind.Blocked;
                else if (distance < 6.9) grid.cells[Index(x, y)] = CellKind.BuiltInPath;
            }
            // The park path runs along the basin's south rim, the passage comes up from the back lane.
            for (int x = 0; x < Width; x++) grid.cells[Index(x, 2)] = CellKind.BuiltInPath;
            for (int y = 0; y <= 2; y++) grid.cells[Index(40, y)] = CellKind.BuiltInPath;
            return grid;
        }

        public static int Index(int x, int y) { return y * Width + x; }
        public static bool Inside(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height; }
        public static float CellX(int x) { return OriginX + x + 0.5f; }
        public static float CellZ(int y) { return OriginZ + y + 0.5f; }
        public static int ToCellX(float worldX) { return (int)Math.Floor(worldX - OriginX); }
        public static int ToCellY(float worldZ) { return (int)Math.Floor(worldZ - OriginZ); }
        public static int ParcelOf(int x) { return Math.Max(0, Math.Min(ParcelCount - 1, x / ParcelWidth)); }

        public CellKind Kind(int x, int y) { return Inside(x, y) ? cells[Index(x, y)] : CellKind.Blocked; }

        public void Block(int x, int y)
        {
            if (Inside(x, y) && cells[Index(x, y)] == CellKind.Free) cells[Index(x, y)] = CellKind.Blocked;
        }
    }

    public static class BazaarRules
    {
        // The open lawn west of the plaza and the plaza's west half; the fountain ring is ready-made paving.
        public const int StartParcels = (1 << 1) | (1 << 2);
        public const int MaxLevel = 5;
        public const int MaxVisitors = 10;
        public const long PathPrice = 5;
        private static readonly long[] ParcelPrices = { 2500, 6000, 14000, 30000 };

        public static readonly BazaarItem[] Catalog =
        {
            new BazaarItem { kind = BazaarKind.TeaStall, width = 3, depth = 2, price = 300, charm = 0, maxCount = 1, key = "foodTea" },
            new BazaarItem { kind = BazaarKind.Table, width = 2, depth = 2, price = 90, charm = 1, maxCount = 8, key = "foodTable" },
            new BazaarItem { kind = BazaarKind.Bench, width = 2, depth = 1, price = 60, charm = 2, maxCount = 12, key = "decorBench" },
            new BazaarItem { kind = BazaarKind.Tree, width = 1, depth = 1, price = 40, charm = 1, maxCount = 20, key = "decorTree" },
            new BazaarItem { kind = BazaarKind.Flowers, width = 1, depth = 1, price = 30, charm = 1, maxCount = 20, key = "decorFlowers" },
            new BazaarItem { kind = BazaarKind.Planter, width = 1, depth = 1, price = 50, charm = 2, maxCount = 16, key = "decorPlanter" },
            new BazaarItem { kind = BazaarKind.Lamp, width = 1, depth = 1, price = 80, charm = 3, maxCount = 10, key = "decorLamp" }
        };

        public static BazaarItem Item(BazaarKind kind) { return Catalog[(int)kind]; }

        public static void Normalize(BazaarSave bazaar)
        {
            if (bazaar.buildings == null) bazaar.buildings = new List<PlacedBuilding>();
            if (bazaar.pathCells == null) bazaar.pathCells = new List<int>();
            if (!bazaar.initialized)
            {
                bazaar.initialized = true;
                bazaar.parcels = StartParcels;
                bazaar.nextId = 1;
                bazaar.buildings.Clear();
                bazaar.pathCells.Clear();
            }
            bazaar.parcels = (bazaar.parcels | StartParcels) & ((1 << BazaarGrid.ParcelCount) - 1);
            bazaar.buildings.RemoveAll(b => b == null || b.type < 0 || b.type >= Catalog.Length);
            int maxId = 0;
            foreach (PlacedBuilding building in bazaar.buildings)
            {
                building.level = Math.Max(1, Math.Min(MaxLevel, building.level));
                maxId = Math.Max(maxId, building.id);
            }
            bazaar.nextId = Math.Max(bazaar.nextId, maxId + 1);
            bazaar.pathCells.RemoveAll(cell => cell < 0 || cell >= BazaarGrid.Width * BazaarGrid.Height);
            bazaar.foodEarned = Math.Max(0, bazaar.foodEarned);
            bazaar.foodSales = Math.Max(0, bazaar.foodSales);
        }

        // ---------- parcels ----------

        public static bool ParcelOpen(BazaarSave bazaar, int parcel) { return (bazaar.parcels & (1 << parcel)) != 0; }
        public static bool CellOpen(BazaarSave bazaar, int x) { return ParcelOpen(bazaar, BazaarGrid.ParcelOf(x)); }

        public static int OpenParcelCount(BazaarSave bazaar)
        {
            int count = 0;
            for (int p = 0; p < BazaarGrid.ParcelCount; p++) if (ParcelOpen(bazaar, p)) count++;
            return count;
        }

        // Only a parcel next to an open one is for sale, so the bazaar grows outwards from the plaza.
        public static bool ParcelForSale(BazaarSave bazaar, int parcel)
        {
            if (parcel < 0 || parcel >= BazaarGrid.ParcelCount || ParcelOpen(bazaar, parcel)) return false;
            return (parcel > 0 && ParcelOpen(bazaar, parcel - 1)) || (parcel < BazaarGrid.ParcelCount - 1 && ParcelOpen(bazaar, parcel + 1));
        }

        public static long ParcelPrice(BazaarSave bazaar, int cityIndex)
        {
            int bought = Math.Max(0, OpenParcelCount(bazaar) - 2);
            return CityRules.ScaleCost(ParcelPrices[Math.Min(bought, ParcelPrices.Length - 1)], cityIndex);
        }

        public static bool BuyParcel(GameSave save, int parcel)
        {
            if (!ParcelForSale(save.bazaar, parcel)) return false;
            long price = ParcelPrice(save.bazaar, save.cityIndex);
            if (save.coins < price) return false;
            save.coins -= price;
            save.bazaar.parcels |= 1 << parcel;
            return true;
        }

        // ---------- cells ----------

        public static bool IsPath(BazaarGrid grid, BazaarSave bazaar, int x, int y)
        {
            if (!BazaarGrid.Inside(x, y)) return false;
            return grid.Kind(x, y) == CellKind.BuiltInPath || bazaar.pathCells.Contains(BazaarGrid.Index(x, y));
        }

        public static PlacedBuilding At(BazaarSave bazaar, int x, int y, int ignoreId = 0)
        {
            foreach (PlacedBuilding building in bazaar.buildings)
            {
                if (building.id == ignoreId) continue;
                BazaarItem item = Catalog[building.type];
                if (x >= building.x && x < building.x + item.width && y >= building.y && y < building.y + item.depth) return building;
            }
            return null;
        }

        public static PlacedBuilding Find(BazaarSave bazaar, int id)
        {
            foreach (PlacedBuilding building in bazaar.buildings) if (building.id == id) return building;
            return null;
        }

        public static int Count(BazaarSave bazaar, BazaarKind kind)
        {
            int count = 0;
            foreach (PlacedBuilding building in bazaar.buildings) if (building.type == (int)kind) count++;
            return count;
        }

        public static PlaceResult CanPlace(BazaarGrid grid, BazaarSave bazaar, BazaarKind kind, int x, int y, int ignoreId = 0)
        {
            BazaarItem item = Item(kind);
            for (int dy = 0; dy < item.depth; dy++)
            for (int dx = 0; dx < item.width; dx++)
            {
                int cx = x + dx, cy = y + dy;
                if (!BazaarGrid.Inside(cx, cy)) return PlaceResult.OutOfBounds;
                if (!CellOpen(bazaar, cx)) return PlaceResult.Locked;
                if (grid.Kind(cx, cy) != CellKind.Free) return PlaceResult.Blocked;
                if (bazaar.pathCells.Contains(BazaarGrid.Index(cx, cy)) || At(bazaar, cx, cy, ignoreId) != null) return PlaceResult.Occupied;
            }
            if (NeedsAccess(kind) && AccessCells(grid, bazaar, kind, x, y).Count == 0) return PlaceResult.NeedsPath;
            return PlaceResult.Ok;
        }

        public static bool NeedsAccess(BazaarKind kind) { return kind == BazaarKind.TeaStall || kind == BazaarKind.Table; }

        // Path cells a visitor stands on to use the building: the row in front (south) of a stall,
        // any side of a table.
        public static List<(int x, int y)> AccessCells(BazaarGrid grid, BazaarSave bazaar, BazaarKind kind, int x, int y)
        {
            BazaarItem item = Item(kind);
            var cells = new List<(int x, int y)>();
            if (kind == BazaarKind.TeaStall)
            {
                int middle = x + item.width / 2;
                for (int offset = 0; offset < item.width; offset++)
                {
                    int cx = middle + (offset % 2 == 0 ? offset / 2 : -(offset + 1) / 2);
                    if (cx >= x && cx < x + item.width && IsPath(grid, bazaar, cx, y - 1)) cells.Add((cx, y - 1));
                }
                return cells;
            }
            for (int dx = 0; dx < item.width; dx++)
            {
                if (IsPath(grid, bazaar, x + dx, y - 1)) cells.Add((x + dx, y - 1));
                if (IsPath(grid, bazaar, x + dx, y + item.depth)) cells.Add((x + dx, y + item.depth));
            }
            for (int dy = 0; dy < item.depth; dy++)
            {
                if (IsPath(grid, bazaar, x - 1, y + dy)) cells.Add((x - 1, y + dy));
                if (IsPath(grid, bazaar, x + item.width, y + dy)) cells.Add((x + item.width, y + dy));
            }
            return cells;
        }

        public static List<(int x, int y)> AccessCells(BazaarGrid grid, BazaarSave bazaar, PlacedBuilding building)
        {
            return AccessCells(grid, bazaar, (BazaarKind)building.type, building.x, building.y);
        }

        public static long Price(BazaarKind kind, int cityIndex) { return CityRules.ScaleCost(Item(kind).price, cityIndex); }

        public static PlaceResult Place(BazaarGrid grid, GameSave save, BazaarKind kind, int x, int y, out PlacedBuilding placed)
        {
            placed = null;
            BazaarSave bazaar = save.bazaar;
            if (Count(bazaar, kind) >= Item(kind).maxCount) return PlaceResult.MaxCount;
            PlaceResult result = CanPlace(grid, bazaar, kind, x, y);
            if (result != PlaceResult.Ok) return result;
            long price = Price(kind, save.cityIndex);
            if (save.coins < price) return PlaceResult.NoGold;
            save.coins -= price;
            placed = new PlacedBuilding { type = (int)kind, id = bazaar.nextId++, x = x, y = y, level = 1 };
            bazaar.buildings.Add(placed);
            return PlaceResult.Ok;
        }

        // Moving is free (design decision 2).
        public static PlaceResult Move(BazaarGrid grid, BazaarSave bazaar, int id, int x, int y)
        {
            PlacedBuilding building = Find(bazaar, id);
            if (building == null) return PlaceResult.Blocked;
            PlaceResult result = CanPlace(grid, bazaar, (BazaarKind)building.type, x, y, id);
            if (result != PlaceResult.Ok) return result;
            building.x = x;
            building.y = y;
            return PlaceResult.Ok;
        }

        public static long Refund(PlacedBuilding building, int cityIndex) { return Price((BazaarKind)building.type, cityIndex) / 2; }

        public static bool Remove(GameSave save, int id)
        {
            PlacedBuilding building = Find(save.bazaar, id);
            if (building == null) return false;
            save.bazaar.buildings.Remove(building);
            save.coins += Refund(building, save.cityIndex);
            return true;
        }

        public static bool CanPaintPath(BazaarGrid grid, BazaarSave bazaar, int x, int y)
        {
            return BazaarGrid.Inside(x, y) && CellOpen(bazaar, x) && grid.Kind(x, y) == CellKind.Free
                && !bazaar.pathCells.Contains(BazaarGrid.Index(x, y)) && At(bazaar, x, y) == null;
        }

        public static bool PaintPath(BazaarGrid grid, GameSave save, int x, int y)
        {
            if (!CanPaintPath(grid, save.bazaar, x, y)) return false;
            long price = CityRules.ScaleCost(PathPrice, save.cityIndex);
            if (save.coins < price) return false;
            save.coins -= price;
            save.bazaar.pathCells.Add(BazaarGrid.Index(x, y));
            return true;
        }

        // Built-in paths stay; an erased tile gives half its price back.
        public static bool ErasePath(GameSave save, int x, int y)
        {
            if (!BazaarGrid.Inside(x, y) || !save.bazaar.pathCells.Remove(BazaarGrid.Index(x, y))) return false;
            save.coins += CityRules.ScaleCost(PathPrice, save.cityIndex) / 2;
            return true;
        }

        // ---------- economy ----------

        public static int Charm(BazaarSave bazaar)
        {
            int charm = 0;
            foreach (PlacedBuilding building in bazaar.buildings) charm += Catalog[building.type].charm;
            return charm;
        }

        // Charm draws people to the whole town: up to +30% arrivals.
        public static double ArrivalFactor(BazaarSave bazaar) { return 1.0 + Math.Min(0.3, Charm(bazaar) * 0.01); }

        public static long TeaPrice(int level, int cityIndex) { return CityRules.ScaleReward(12 + 6 * (Math.Max(1, level) - 1), cityIndex); }
        public static float TeaSeconds(int level) { return Math.Max(2f, 4f - 0.4f * (Math.Max(1, level) - 1)); }
        public static long UpgradeCost(int level, int cityIndex) { return CityRules.ScaleCost(250L << Math.Max(0, Math.Min(20, level - 1)), cityIndex); }

        public static bool Upgrade(GameSave save, int id)
        {
            PlacedBuilding building = Find(save.bazaar, id);
            if (building == null || building.type != (int)BazaarKind.TeaStall || building.level >= MaxLevel) return false;
            long cost = UpgradeCost(building.level, save.cityIndex);
            if (save.coins < cost) return false;
            save.coins -= cost;
            building.level++;
            return true;
        }

        public static void RecordSale(GameSave save, long amount)
        {
            PlayerProfileStats.CreditCoins(save, amount);
            save.bazaar.foodEarned = amount > long.MaxValue - save.bazaar.foodEarned ? long.MaxValue : save.bazaar.foodEarned + amount;
            save.bazaar.foodSales++;
        }

        // ---------- reachability ----------

        public static bool Walkable(BazaarGrid grid, BazaarSave bazaar, int x, int y) { return IsPath(grid, bazaar, x, y); }

        public static bool[] ReachableFromGates(BazaarGrid grid, BazaarSave bazaar)
        {
            var seen = new bool[BazaarGrid.Width * BazaarGrid.Height];
            var open = new Queue<(int x, int y)>();
            foreach (var gate in BazaarGrid.Gates)
                if (Walkable(grid, bazaar, gate.x, gate.y)) { seen[BazaarGrid.Index(gate.x, gate.y)] = true; open.Enqueue(gate); }
            while (open.Count > 0)
            {
                var cell = open.Dequeue();
                foreach (var step in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = cell.x + step.Item1, ny = cell.y + step.Item2;
                    if (!BazaarGrid.Inside(nx, ny) || seen[BazaarGrid.Index(nx, ny)] || !Walkable(grid, bazaar, nx, ny)) continue;
                    seen[BazaarGrid.Index(nx, ny)] = true;
                    open.Enqueue((nx, ny));
                }
            }
            return seen;
        }

        public static bool Connected(BazaarGrid grid, BazaarSave bazaar, PlacedBuilding building, bool[] reachable = null)
        {
            if (!NeedsAccess((BazaarKind)building.type)) return true;
            reachable = reachable ?? ReachableFromGates(grid, bazaar);
            foreach (var cell in AccessCells(grid, bazaar, building))
                if (reachable[BazaarGrid.Index(cell.x, cell.y)]) return true;
            return false;
        }
    }

    // A* over path cells, 8 directions without cutting corners; straight runs are merged.
    public static class BazaarPathfinder
    {
        public static List<(int x, int y)> Find(BazaarGrid grid, BazaarSave bazaar, (int x, int y) from, (int x, int y) to)
        {
            int size = BazaarGrid.Width * BazaarGrid.Height;
            if (!BazaarGrid.Inside(from.x, from.y) || !BazaarGrid.Inside(to.x, to.y)) return null;
            if (!BazaarRules.Walkable(grid, bazaar, from.x, from.y) || !BazaarRules.Walkable(grid, bazaar, to.x, to.y)) return null;
            var cost = new float[size];
            var parent = new int[size];
            var closed = new bool[size];
            for (int i = 0; i < size; i++) { cost[i] = float.MaxValue; parent[i] = -1; }
            int start = BazaarGrid.Index(from.x, from.y), goal = BazaarGrid.Index(to.x, to.y);
            cost[start] = 0f;
            var open = new List<int> { start };
            while (open.Count > 0)
            {
                int best = 0;
                float bestScore = float.MaxValue;
                for (int i = 0; i < open.Count; i++)
                {
                    float score = cost[open[i]] + Heuristic(open[i], goal);
                    if (score < bestScore) { bestScore = score; best = i; }
                }
                int current = open[best];
                open.RemoveAt(best);
                if (current == goal) return Simplify(Trace(parent, goal));
                if (closed[current]) continue;
                closed[current] = true;
                int cx = current % BazaarGrid.Width, cy = current / BazaarGrid.Width;
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = cx + dx, ny = cy + dy;
                    if (!BazaarRules.Walkable(grid, bazaar, nx, ny)) continue;
                    if (dx != 0 && dy != 0 && (!BazaarRules.Walkable(grid, bazaar, cx + dx, cy) || !BazaarRules.Walkable(grid, bazaar, cx, cy + dy))) continue;
                    int next = BazaarGrid.Index(nx, ny);
                    if (closed[next]) continue;
                    float step = cost[current] + (dx != 0 && dy != 0 ? 1.41f : 1f);
                    if (step >= cost[next]) continue;
                    cost[next] = step;
                    parent[next] = current;
                    open.Add(next);
                }
            }
            return null;
        }

        private static float Heuristic(int a, int b)
        {
            int dx = Math.Abs(a % BazaarGrid.Width - b % BazaarGrid.Width), dy = Math.Abs(a / BazaarGrid.Width - b / BazaarGrid.Width);
            return Math.Max(dx, dy) + 0.41f * Math.Min(dx, dy);
        }

        private static List<(int x, int y)> Trace(int[] parent, int goal)
        {
            var cells = new List<(int x, int y)>();
            for (int at = goal; at >= 0; at = parent[at]) cells.Add((at % BazaarGrid.Width, at / BazaarGrid.Width));
            cells.Reverse();
            return cells;
        }

        private static List<(int x, int y)> Simplify(List<(int x, int y)> cells)
        {
            if (cells.Count < 3) return cells;
            var result = new List<(int x, int y)> { cells[0] };
            for (int i = 1; i < cells.Count - 1; i++)
            {
                int ax = cells[i].x - cells[i - 1].x, ay = cells[i].y - cells[i - 1].y;
                int bx = cells[i + 1].x - cells[i].x, by = cells[i + 1].y - cells[i].y;
                if (ax != bx || ay != by) result.Add(cells[i]);
            }
            result.Add(cells[cells.Count - 1]);
            return result;
        }
    }
}
