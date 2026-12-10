using System.Collections.Generic;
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

        private readonly struct TownDoor
        {
            public readonly Vector3 inside, outside;
            public readonly int row;
            public readonly bool enters, covered;

            public TownDoor(Vector3 inside, Vector3 outside, int row, bool enters, bool covered)
            {
                this.inside = inside;
                this.outside = outside;
                this.row = row;
                this.enters = enters;
                this.covered = covered;
            }
        }

        private static readonly List<TownDoor> TownDoors = BuildTownDoors();
        private readonly float[] doorBusyUntil = new float[TownDoors.Count];
        private const float EntranceInterval = 1.2f;

        private static List<TownDoor> BuildTownDoors()
        {
            var doors = new List<TownDoor>();
            for (int row = 0; row < 2; row++)
            {
                float z = 1.4f + row * RowSpacing;
                AddTownDoorPair(doors, row, -13.9f, z + 0.4f, z - 2.0f, 0.8f, true);
                AddTownDoorPair(doors, row, 30.1f, z + 0.4f, z - 2.0f, 0.8f, true);
                // These passage mouths are between plots; narrower than the storefronts.
                AddTownDoorPair(doors, row, 0f, z - 0.10f, z - 2.7f, 0.40f, false);
                AddTownDoorPair(doors, row, 11f, z - 0.10f, z - 2.7f, 0.40f, false);
            }
            doors.Add(new TownDoor(new Vector3(BusStopX - 0.85f, 0.12f, -3.55f),
                new Vector3(BusStopX - 1.55f, 0.12f, -4.2f), 0, true, true));
            AddTownDoorPair(doors, 1, 22f, 17.2f, 12.7f, 0.30f, false);
            return doors;
        }

        private static void AddTownDoorPair(List<TownDoor> doors, int row, float x, float insideZ, float outsideZ,
            float laneOffset, bool covered)
        {
            doors.Add(new TownDoor(new Vector3(x - laneOffset, 0.12f, insideZ), new Vector3(x - laneOffset, 0.12f, outsideZ), row, true, covered));
            doors.Add(new TownDoor(new Vector3(x + laneOffset, 0.12f, insideZ), new Vector3(x + laneOffset, 0.12f, outsideZ), row, false, covered));
        }

        private int SelectTownEntrance(ShopRuntime shop, bool respectCooldown)
        {
            int row = shop.center.z > RowSpacing ? 1 : 0;
            int closest = -1, next = -1;
            float distance = float.PositiveInfinity, nextDistance = float.PositiveInfinity;
            for (int i = 0; i < TownDoors.Count; i++)
            {
                TownDoor door = TownDoors[i];
                if (!door.enters || door.row != row) continue;
                float walk = Flat(door.inside, door.outside) + Mathf.Abs(door.outside.x - shop.center.x);
                if (walk < distance)
                {
                    next = closest;
                    nextDistance = distance;
                    closest = i;
                    distance = walk;
                }
                else if (walk < nextDistance)
                {
                    next = i;
                    nextDistance = walk;
                }
            }
            int first = doorBusyUntil[closest] <= doorBusyUntil[next] ? closest : next;
            int second = first == closest ? next : closest;
            if (respectCooldown)
            {
                if (!TownEntranceAvailable(first)) first = second;
                if (!TownEntranceAvailable(first)) return -1;
            }
            doorBusyUntil[first] = Mathf.Max(doorBusyUntil[first], Time.time) + EntranceInterval;
            return first;
        }

        private bool TownEntranceAvailable(int index)
        {
            if (doorBusyUntil[index] > Time.time) return false;
            Vector3 point = TownDoors[index].inside;
            return DoorCrowd(point) < 3;
        }

        private int DoorCrowd(Vector3 point)
        {
            int count = 0;
            foreach (CustomerAgent customer in customers)
                if (customer.body.activeInHierarchy && Flat(customer.body.transform.position, point) <= 1.5f) count++;
            foreach (Walker walker in walkers)
                if (walker.root.gameObject.activeInHierarchy && Flat(walker.root.position, point) <= 1.5f) count++;
            return count;
        }

        private static int SelectTownExit(CustomerAgent customer)
        {
            Vector3 center = customer.shop.center;
            int row = center.z > RowSpacing ? 1 : 0;
            float entryOffset = customer.entryDoor < 0 ? 0f : TownDoors[customer.entryDoor].outside.x - center.x;
            int best = -1;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < TownDoors.Count; i++)
            {
                TownDoor door = TownDoors[i];
                if (door.enters || door.row != row) continue;
                float offset = door.outside.x - center.x;
                float walk = Flat(door.inside, door.outside) + Mathf.Abs(offset);
                if (offset * entryOffset > 0f) walk += 14f;
                if (walk >= distance) continue;
                distance = walk;
                best = i;
            }
            return best;
        }

        private static bool SpaceCustomersAtTownDoor(CustomerAgent customer, CustomerAgent other, int pair)
        {
            int first = customer.phase == CustomerPhase.Arriving ? customer.entryDoor
                : customer.phase == CustomerPhase.Leaving ? customer.exitDoor : -1;
            int second = other.phase == CustomerPhase.Arriving ? other.entryDoor
                : other.phase == CustomerPhase.Leaving ? other.exitDoor : -1;
            if (first < 0 || second < 0) return false;
            Vector3 position = customer.body.transform.position;
            Vector3 otherPosition = other.body.transform.position;
            if (Flat(position, otherPosition) > 1.45f) return false;
            TownDoor door = TownDoors[first];
            TownDoor otherDoor = TownDoors[second];
            if (Flat(position, door.inside) > 1.5f && Flat(position, door.outside) > 1.5f) return false;
            if (Flat(otherPosition, otherDoor.inside) > 1.5f && Flat(otherPosition, otherDoor.outside) > 1.5f) return false;

            Vector3 forward = Flatten(customer.target - position).normalized;
            Vector3 otherForward = Flatten(other.target - otherPosition).normalized;
            if (Vector3.Dot(forward, otherForward) < -0.25f)
            {
                float push = Mathf.Min(0.08f, CrowdPush(position, otherPosition, pair).magnitude * 0.5f);
                customer.body.transform.position += Vector3.Cross(Vector3.up, forward) * push;
                other.body.transform.position += Vector3.Cross(Vector3.up, otherForward) * push;
            }
            return true;
        }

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
            if (customer.entryDoor >= 0 && customer.phase == CustomerPhase.Arriving
                && p.z > TownDoors[customer.entryDoor].outside.z - 0.3f)
            {
                Vector3 outside = TownDoors[customer.entryDoor].outside;
                customer.SetRoute(outside, OnWalkway(customer.shop, outside.x), OnWalkway(customer.shop, slot.x), slot);
            }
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
            customer.exitDoor = SelectTownExit(customer);
            TownDoor exit = TownDoors[customer.exitDoor];
            Vector3 position = customer.body.transform.position;
            float exitAisleZ = customer.shop.center.z - 1.55f;
            Vector3 aisle = new Vector3(door.x, position.y, exitAisleZ);
            Vector3 pavement = OnWalkway(customer.shop, customer.shop.center.x + 3.7f) + Vector3.back * 0.65f;
            Vector3 exitLane = new Vector3(exit.outside.x, pavement.y, pavement.z);
            customer.reservedQueuePoint = null;
            if (position.z >= door.z) customer.SetRoute(new Vector3(position.x, position.y, Mathf.Min(position.z, exitAisleZ)),
                aisle, door, door + Vector3.back * 0.7f, pavement, exitLane, exit.outside, exit.inside);
            else customer.SetRoute(new Vector3(position.x, position.y, pavement.z), exitLane, exit.outside, exit.inside);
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
