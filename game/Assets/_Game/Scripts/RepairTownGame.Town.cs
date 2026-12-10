using UnityEngine;

namespace RepairTown
{
    // Town layout: two rows of workshops (front street and back lane), all facing south (-z),
    // and the walking routes that keep customers on pavements and through doors.
    public sealed partial class RepairTownGame
    {
        public const float RowSpacing = 14f;
        // Customers walk this far in front of a shop centre (on its pavement).
        private const float WalkwayOffset = -6.3f;
        // Just inside the open shop front.
        private const float DoorOffset = -2.3f;
        // Aisle between the front counter and the customer side of the benches.
        private const float AisleOffset = -0.4f;

        // Row A (street): appliances, phones, electronics resale. Row B (back lane): computers, bicycles, furnishings resale.
        // v24: the player decides which business stands on which of the six plots (Çarşı Düzeni).
        private static int[] plotLayout = (int[])CustomizeRules.DefaultLayout.Clone();
        private static readonly float[] PlotColumnX = { -5.5f, 5.5f, 16.5f };

        private static Vector3 PlotCenter(int plot)
        {
            plot = Mathf.Clamp(plot, 0, CustomizeRules.PlotCount - 1);
            return new Vector3(PlotColumnX[plot % 3], 0f, plot < 3 ? 1.4f : 1.4f + RowSpacing);
        }

        private static Vector3 ShopCenter(int index)
        {
            return PlotCenter(plotLayout[Mathf.Clamp(index, 0, 3)]);
        }

        private static Vector3 ResaleCenter(int index)
        {
            return PlotCenter(plotLayout[4 + Mathf.Clamp(index, 0, 1)]);
        }

        private static float WalkwayZ(Vector3 center) { return center.z + WalkwayOffset; }

        private static Vector3 DoorPoint(ShopRuntime shop) { return shop.center + new Vector3(0f, 0.12f, DoorOffset); }

        // Customers step out of a neighbour shop on their row (the west one is nearer for the west workshops)
        // and leave into one, so nobody pops up on the pavement. Inside points are hidden under the neighbour's roof.
        private static readonly float[] NeighbourDoorX = { -13.9f, 30.1f };

        private static float PickNeighbourDoor(ShopRuntime shop)
        {
            return UnityEngine.Random.value < (shop.center.x < 0f ? 0.75f : 0.5f) ? NeighbourDoorX[0] : NeighbourDoorX[1];
        }

        private static Vector3 DoorInsidePoint(ShopRuntime shop, float x) { return new Vector3(x, 0.12f, shop.center.z + 0.4f); }

        private static Vector3 DoorOutsidePoint(ShopRuntime shop, float x) { return new Vector3(x, 0.12f, shop.center.z - 2.0f); }

        private static Vector3 ShopEntrance(ShopRuntime shop) { return DoorInsidePoint(shop, PickNeighbourDoor(shop)); }

        private static Vector3 ShopExit(ShopRuntime shop) { return DoorInsidePoint(shop, PickNeighbourDoor(shop)); }

        private static Vector3 OnWalkway(ShopRuntime shop, float x) { return new Vector3(x, 0.12f, WalkwayZ(shop.center)); }

        // True while the customer is still on (or next to) the pavement, so routes first walk along it.
        private static bool NearWalkway(ShopRuntime shop, Vector3 position) { return position.z < WalkwayZ(shop.center) + 1f; }

        private static void RouteToQueue(CustomerAgent customer, Vector3 slot)
        {
            if (customer.reservedQueuePoint == slot) return;
            customer.reservedQueuePoint = slot;
            Vector3 p = customer.body.transform.position;
            bool besideShop = Mathf.Abs(p.x - customer.shop.center.x) > 4.7f;
            // Still in (or at) a neighbour's doorway: out of the door first, then along the pavement.
            if (besideShop && p.z > customer.shop.center.z - 2.1f)
                customer.SetRoute(DoorOutsidePoint(customer.shop, p.x), OnWalkway(customer.shop, p.x), OnWalkway(customer.shop, slot.x), slot);
            else if (besideShop)
                customer.SetRoute(OnWalkway(customer.shop, p.x), OnWalkway(customer.shop, slot.x), slot);
            else if (NearWalkway(customer.shop, p))
                customer.SetRoute(OnWalkway(customer.shop, slot.x), slot);
            else customer.SetRoute(slot);
        }

        private static void RouteToStation(CustomerAgent customer, Vector3 spot)
        {
            Vector3 door = DoorPoint(customer.shop) + Vector3.left * 1.2f;
            Vector3 outside = new Vector3(door.x, door.y, customer.body.transform.position.z);
            float aisleZ = customer.shop.center.z + AisleOffset - 0.18f;
            customer.SetRoute(outside, door, new Vector3(door.x, door.y, aisleZ),
                new Vector3(spot.x, door.y, aisleZ), spot);
            customer.reservedQueuePoint = null;
        }

        private static void RouteOut(CustomerAgent customer)
        {
            Vector3 door = DoorPoint(customer.shop) + Vector3.right * 1.2f;
            Vector3 exit = ShopExit(customer.shop);
            Vector3 position = customer.body.transform.position;
            float exitAisleZ = customer.shop.center.z - 1.55f;
            Vector3 aisle = new Vector3(door.x, position.y, exitAisleZ);
            Vector3 pavement = OnWalkway(customer.shop, customer.shop.center.x + 3.7f) + Vector3.back * 0.65f;
            Vector3 exitLane = new Vector3(exit.x, pavement.y, pavement.z);
            customer.reservedQueuePoint = null;
            if (position.z >= door.z) customer.SetRoute(new Vector3(position.x, position.y, Mathf.Min(position.z, exitAisleZ)),
                aisle, door, door + Vector3.back * 0.7f, pavement, exitLane, DoorOutsidePoint(customer.shop, exit.x), exit);
            else customer.SetRoute(new Vector3(position.x, position.y, pavement.z), exitLane, DoorOutsidePoint(customer.shop, exit.x), exit);
        }

        // Second-row pavement, verge and lamps; the park now sits behind the second row.
        private void BuildBackLane(Transform ground)
        {
            float laneZ = 1.4f + RowSpacing - 6.1f;
            Cube("Back lane", new Vector3(5.5f, 0.02f, laneZ), new Vector3(56.7f, 0.08f, 3.25f), CityPaving(), ground);
            for (int i = -16; i <= 24; i++)
                Cube("Paving joint", new Vector3(i * 1.4f, 0.067f, laneZ), new Vector3(0.025f, 0.008f, 3.2f), Color.Lerp(CityPaving(), Navy, 0.19f), ground);
            Cube("Lane verge", new Vector3(5.5f, 0.025f, 7.0f), new Vector3(53.5f, 0.025f, 1.6f), new Color(0.68f, 0.76f, 0.55f), ground);
            for (int i = 0; i <= 2; i++)
            {
                Vector3 lamp = new Vector3(-11f + i * 11f, 0f, laneZ - 1.75f);
                Cylinder("Streetlamp post", lamp + new Vector3(0, 1.25f, 0), new Vector3(0.08f, 1.25f, 0.08f), Navy);
                Sphere("Streetlamp globe", lamp + new Vector3(0, 2.55f, 0), new Vector3(0.48f, 0.48f, 0.48f), new Color(1f, 0.91f, 0.62f));
            }
        }

        // Nearest workshop or resale store to the camera focus; resale stores come after the four workshops.
        private int NearestPlaceToCamera()
        {
            Vector2 focus = new Vector2(cameraController.TargetX, cameraController.TargetZ - CameraController.ShopFocusOffset);
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < shops.Length + resaleBuildings.Length; i++)
            {
                Vector3 c = i < shops.Length ? shops[i].center : ResaleCenter(i - shops.Length);
                float distance = (new Vector2(c.x, c.z) - focus).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = i; }
            }
            return best;
        }

        // --route-test: walks one customer per shop through a full visit and fails if the path
        // enters a side wall or the front counter, or crosses the shop front outside the doorway.
        private void RunRouteTest()
        {
            try
            {
                bool passed = true;
                string detail = "";
                foreach (ShopRuntime shop in shops)
                {
                    shop.state.unlocked = true;
                    shop.building.SetActive(true);
                    shop.lockedCover.SetActive(false);
                    Spawn(shop);
                    CustomerAgent customer = customers[customers.Count - 1];
                    StationController bench = shop.stations[shop.state.stations - 1];
                    Vector3 c = shop.center;
                    float frontZ = c.z - 2.6f;
                    Vector3 previous = customer.body.transform.position;
                    bool done = false;
                    for (int step = 0; step < 6000 && !done; step++)
                    {
                        if (customer.phase == CustomerPhase.Queued && bench.customer == null)
                        {
                            shop.queue.Dequeue();
                            bench.TryAssign(customer);
                        }
                        if (customer.phase == CustomerPhase.Repairing)
                        {
                            bench.FinishRepair(customer);
                            customer.CompleteRepair();
                        }
                        done = customer.Tick(0.05f, save, RepairTurboFactor(), false);
                        Vector3 p = customer.body.transform.position;
                        float dx = Mathf.Abs(p.x - c.x);
                        bool inSideWall = dx > 4.25f && dx < 4.65f && p.z > c.z - 1.25f && p.z < c.z + 4.45f;
                        bool inCounter = p.x > c.x - 4.14f && p.x < c.x - 3.26f && p.z > c.z - 1.74f && p.z < c.z - 0.46f;
                        bool crossedFront = (previous.z - frontZ) * (p.z - frontZ) < 0f && Mathf.Abs(p.x - c.x) > 1.5f && Mathf.Abs(p.x - c.x) < 4.8f;
                        if (inSideWall || inCounter || crossedFront)
                        {
                            passed = false;
                            detail += " shop" + shop.index + (inSideWall ? ":wall" : inCounter ? ":counter" : ":front") + "@" + p.x.ToString("0.0") + "," + p.z.ToString("0.0");
                            break;
                        }
                        previous = p;
                    }
                    if (!done) { passed = false; detail += " shop" + shop.index + ":unfinished(" + customer.phase + ")"; }
                }
                Debug.Log((passed ? "PASS" : "FAIL") + " Unity route test:" + (detail.Length == 0 ? " all shops walk through the door" : detail));
                Application.Quit(passed ? 0 : 1);
            }
            catch (System.Exception error) { Debug.LogError("FAIL Unity route test: " + error); Application.Quit(1); }
        }

        private bool CameraFocusedOn(Vector3 center)
        {
            return Mathf.Approximately(cameraController.TargetX, center.x) && Mathf.Approximately(cameraController.TargetZ, center.z + CameraController.ShopFocusOffset);
        }
    }
}
