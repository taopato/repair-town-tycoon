using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Traffic: cars keep to their lane, turn into the side streets and come back from the turning bulb,
    // stop at red lights and for people on zebras, follow the vehicle ahead and give way at junctions.
    // Two buses stop at the bus stop, taxis drop passengers at the kerb and some cars park in the bays;
    // the people they bring walk off into town. Everything enters and leaves far outside the view.
    public sealed partial class RepairTownGame
    {
        private enum VehicleJob { Cruise, Bus, TaxiDrop, Park, Leave, VipDrop, Delivery }

        private sealed class Vehicle
        {
            public int id;
            public Transform root;
            public Vector3[] route;
            public int leg;
            public float speed;
            public float current;
            public Vector3 heading;
            public float halfLength = 1.6f;
            public Vehicle waitingFor;
            public bool waiting;
            public VehicleJob job;
            // Index of the route point where the vehicle stops for dwell seconds (-1: none).
            public int stopPoint = -1;
            public float dwell;
            public bool parked;
            public int bay = -1;
            public bool taxi;
            public bool canPark;
            public Walker passenger;
        }

        private readonly List<Vehicle> vehicles = new List<Vehicle>();
        private readonly Vehicle[] bayTaken = new Vehicle[ParkingBays.Length];
        private static readonly float[] CrossingProbes = { 1.2f, 2.2f, 3.2f, 4.2f };
        private static readonly float[] FollowProbes = { 1.6f, 2.8f, 4.0f };
        private static readonly float[] ThreatProbes = { 1f, 2f, 3f, 4f, 5f, 6f };
        private static readonly float[] ExitProbes = { 5f, 6f, 7f, 8f, 9f, 10f, 11f };
        private static readonly float[] BoxProbes = { 5f, 6.5f, 8f, 9.5f };
        private static readonly float[] TaxiDrops = { -15.5f, 1.0f, 14.0f };
        private Vector3[][] carRoutes;
        private Vector3[] busRoute;

        private void BuildTraffic()
        {
            if (smokeMode) return;
            // Right-hand traffic: eastbound on the south lane of the main street, westbound on the north lane;
            // on the side streets northbound on the east lane, southbound on the west lane. Every trip starts and
            // ends beyond the view: straight on, or turning left or right at one of the two crossroads.
            List<Vector3[]> routes = new List<Vector3[]>();
            for (int i = 0; i < 2; i++)
            {
                routes.Add(new[] { new Vector3(MapWestX, 0f, -8.75f), new Vector3(MapEastX, 0f, -8.75f) });
                routes.Add(new[] { new Vector3(MapEastX, 0f, -7.25f), new Vector3(MapWestX, 0f, -7.25f) });
            }
            foreach (float street in new[] { WestStreetX, EastStreetX })
            {
                float up = street + 0.8f, down = street - 0.8f;
                routes.Add(Trip(down, MapNorthZ, down, MapSouthZ));
                routes.Add(Trip(up, MapSouthZ, up, MapNorthZ));
                routes.Add(new[] { new Vector3(MapWestX, 0f, -8.75f), new Vector3(up, 0f, -8.75f), new Vector3(up, 0f, MapNorthZ) });
                routes.Add(new[] { new Vector3(MapEastX, 0f, -7.25f), new Vector3(up, 0f, -7.25f), new Vector3(up, 0f, MapNorthZ) });
                routes.Add(new[] { new Vector3(down, 0f, MapNorthZ), new Vector3(down, 0f, -7.25f), new Vector3(MapWestX, 0f, -7.25f) });
                routes.Add(new[] { new Vector3(up, 0f, MapSouthZ), new Vector3(up, 0f, -8.75f), new Vector3(MapEastX, 0f, -8.75f) });
                routes.Add(new[] { new Vector3(down, 0f, MapNorthZ), new Vector3(down, 0f, -8.75f), new Vector3(MapEastX, 0f, -8.75f) });
                routes.Add(new[] { new Vector3(up, 0f, MapSouthZ), new Vector3(up, 0f, -7.25f), new Vector3(MapWestX, 0f, -7.25f) });
                routes.Add(new[] { new Vector3(MapWestX, 0f, -8.75f), new Vector3(down, 0f, -8.75f), new Vector3(down, 0f, MapSouthZ) });
                routes.Add(new[] { new Vector3(MapEastX, 0f, -7.25f), new Vector3(down, 0f, -7.25f), new Vector3(down, 0f, MapSouthZ) });
            }
            carRoutes = routes.ToArray();
            busRoute = new[]
            {
                new Vector3(MapEastX, 0f, -7.25f), new Vector3(BusStopX, 0f, -7.25f), new Vector3(MapWestX, 0f, -7.25f),
                new Vector3(MapWestX, 0f, -8.75f), new Vector3(MapEastX, 0f, -8.75f)
            };
            Transform root = new GameObject("Traffic").transform;
            string[] models = cityTier == 0
                ? new[] { "KenneyCars/sedan", "KenneyCars/van", "KenneyCars/tractor", "KenneyCars/taxi", "KenneyCars/suv", "KenneyCars/hatchbackSports", "KenneyCars/delivery" }
                : cityTier == 1
                    ? new[] { "KenneyCars/sedan", "KenneyCars/taxi", "KenneyCars/van", "KenneyCars/ambulance", "KenneyCars/suv", "KenneyCars/delivery", "KenneyCars/hatchbackSports", "KenneyCars/taxi" }
                    : new[] { "KenneyCars/taxi", "KenneyCars/sedan", "KenneyCars/taxi", "KenneyCars/suv", "KenneyCars/taxi", "KenneyCars/hatchbackSports", "KenneyCars/delivery", "KenneyCars/taxi", "KenneyCars/van", "KenneyCars/sedan" };
            // Two buses half a loop apart.
            for (int b = 0; b < 2; b++)
            {
                Vehicle bus = new Vehicle { id = 200 + b, root = BuildBus(root), speed = 3.0f, halfLength = 2.8f };
                StartRoute(bus, busRoute, VehicleJob.Bus, 1, b == 0 ? 0 : 3, b == 0 ? 0.3f : 0.4f);
                vehicles.Add(bus);
            }
            for (int i = 0; i < models.Length; i++)
            {
                bool tractor = models[i].EndsWith("tractor");
                bool taxi = models[i].EndsWith("taxi");
                // Kenney cars face +z; the pivot is turned towards the driving direction every frame.
                GameObject car = PlaceSizedModel(models[i], "Passing car", Vector3.zero, tractor ? new Vector3(1.5f, 1.7f, 2.8f) : new Vector3(1.45f, 1.55f, 3.2f), 0f, root, true, 0.05f);
                if (car == null) continue;
                AddHeadlights(car.transform, 0.53f, 0.62f, 1.55f);
                Vehicle vehicle = new Vehicle
                {
                    id = i, root = car.transform, taxi = taxi,
                    canPark = !taxi && !tractor && !models[i].EndsWith("ambulance"),
                    speed = tractor ? 1.6f : taxi ? 3.8f : Random.Range(2.8f, 3.4f)
                };
                // Spread the cars out so none start inside another.
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    StartRoute(vehicle, carRoutes[i % carRoutes.Length], VehicleJob.Cruise, -1, 0, Random.Range(0.05f, 0.9f));
                    if (StartClear(vehicle, vehicle.root.position, 6f)) break;
                }
                vehicles.Add(vehicle);
            }
        }

        private static Vector3[] Trip(float x0, float z0, float x1, float z1)
        {
            return new[] { new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z1) };
        }

        // A rounded city bus drawn from simple parts, in the city's colour.
        private Transform BuildBus(Transform parent)
        {
            Transform bus = new GameObject("City bus").transform;
            bus.SetParent(parent);
            Color body = cityTier == 0 ? new Color(0.96f, 0.74f, 0.24f) : cityTier == 1 ? new Color(0.22f, 0.64f, 0.62f) : new Color(0.88f, 0.30f, 0.28f);
            Color glass = new Color(0.20f, 0.30f, 0.42f);
            SoftCube("Bus body", new Vector3(0f, 1.3f, 0f), new Vector3(2.3f, 2.0f, 6.4f), body, bus);
            SoftCube("Bus windows", new Vector3(0f, 1.75f, -0.15f), new Vector3(2.34f, 0.72f, 5.5f), glass, bus);
            SoftCube("Bus windscreen", new Vector3(0f, 1.6f, 3.18f), new Vector3(2.0f, 1.0f, 0.08f), glass, bus);
            SoftCube("Bus roof", new Vector3(0f, 2.36f, 0f), new Vector3(2.1f, 0.14f, 6.0f), new Color(0.96f, 0.95f, 0.92f), bus);
            SoftCube("Bus stripe", new Vector3(0f, 0.95f, 0f), new Vector3(2.34f, 0.16f, 6.3f), Color.Lerp(body, Navy, 0.45f), bus);
            SoftCube("Bus door", new Vector3(1.16f, 1.05f, 2.2f), new Vector3(0.05f, 1.5f, 0.95f), glass, bus);
            SoftCube("Bus route sign", new Vector3(0f, 2.2f, 3.2f), new Vector3(1.4f, 0.24f, 0.05f), new Color(1f, 0.82f, 0.3f), bus);
            SoftCube("Bus bumper", new Vector3(0f, 0.45f, 3.22f), new Vector3(2.2f, 0.18f, 0.1f), new Color(0.3f, 0.32f, 0.35f), bus);
            for (int w = 0; w < 4; w++)
            {
                GameObject wheel = Cylinder("Bus wheel", new Vector3(w % 2 == 0 ? -1.08f : 1.08f, 0.38f, w < 2 ? -2.1f : 2.1f), new Vector3(0.76f, 0.12f, 0.76f), new Color(0.15f, 0.16f, 0.18f), bus);
                wheel.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            }
            AddHeadlights(bus, 0.78f, 0.7f, 3.24f);
            bus.localScale = new Vector3(0.88f, 1f, 0.88f);
            return bus;
        }

        // Two small lamps at the front that glow after dark (the material switches in the day/night cycle).
        private static void AddHeadlights(Transform vehicle, float halfWidth, float height, float front)
        {
            float scale = Mathf.Max(0.0001f, vehicle.localScale.x);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject lamp = Sphere("Headlight", vehicle.position + new Vector3(side * halfWidth, height, front), Vector3.one * (0.2f / scale), new Color(0.95f, 0.95f, 0.86f), vehicle);
                lamp.GetComponent<Renderer>().sharedMaterial = HeadlightMaterial();
            }
        }

        private static void StartRoute(Vehicle vehicle, Vector3[] route, VehicleJob job, int stopPoint, int leg, float progress)
        {
            vehicle.route = route;
            vehicle.job = job;
            vehicle.stopPoint = stopPoint;
            vehicle.leg = leg;
            vehicle.dwell = 0f;
            vehicle.parked = false;
            vehicle.current = job == VehicleJob.Leave ? 0f : vehicle.speed;
            vehicle.root.position = Vector3.Lerp(route[leg], route[leg + 1], progress);
            vehicle.heading = (route[leg + 1] - route[leg]).normalized;
            if (job != VehicleJob.Leave) vehicle.root.rotation = Quaternion.LookRotation(vehicle.heading);
        }

        // The point this far ahead along the vehicle's route, so look-ahead follows turns.
        private static Vector3 PathPoint(Vehicle vehicle, float distance)
        {
            Vector3 p = vehicle.root.position;
            for (int leg = vehicle.leg + 1; leg < vehicle.route.Length; leg++)
            {
                Vector3 segment = vehicle.route[leg] - p;
                segment.y = 0f;
                float length = segment.magnitude;
                if (length >= distance) return p + segment * (distance / Mathf.Max(0.0001f, length));
                distance -= length;
                p = vehicle.route[leg];
            }
            return p;
        }

        // Extra look-ahead for vehicles longer than a car (the bus).
        private static float Reach(Vehicle vehicle) { return vehicle.halfLength - 1.25f; }

        // Closest point of the vehicle's body axis to p.
        private static Vector3 BodyPoint(Vehicle vehicle, Vector3 p)
        {
            Vector3 centre = vehicle.root.position;
            float half = Mathf.Max(0f, vehicle.halfLength - 0.6f);
            float along = Mathf.Clamp((p.x - centre.x) * vehicle.heading.x + (p.z - centre.z) * vehicle.heading.z, -half, half);
            return new Vector3(centre.x + vehicle.heading.x * along, 0f, centre.z + vehicle.heading.z * along);
        }

        private static bool BodyInside(Vehicle vehicle, Rect area)
        {
            Vector3 c = vehicle.root.position;
            float half = vehicle.halfLength - 0.1f;
            return Contains(area, c) || Contains(area, c + vehicle.heading * half) || Contains(area, c - vehicle.heading * half);
        }

        private void TickTraffic(float dt)
        {
            if (fountainSpray != null) fountainSpray.localScale = new Vector3(0.55f, 0.4f + 0.08f * Mathf.Sin(Time.time * 5f), 0.55f);
            foreach (TrafficSignal signal in crosswalkSignals) if (signal != null) ShowSignal(signal);
            if (vehicles.Count == 0) return;
            for (int c = 0; c < crosswalks.Count; c++)
            {
                Rect area = crosswalks[c];
                bool busy = false;
                foreach (Walker walker in walkers)
                {
                    // Someone standing at the kerb is not on the crossing yet.
                    if (!walker.root.gameObject.activeSelf || walker.waiting) continue;
                    // From the first step off the kerb, not only once on the stripes.
                    if (walker.committed == walker.step && walker.crossing == c) { busy = true; break; }
                    Vector3 p = walker.position;
                    if (p.x > area.xMin - 0.3f && p.x < area.xMax + 0.3f && p.z > area.yMin - 0.3f && p.z < area.yMax + 0.3f) { busy = true; break; }
                }
                crosswalkBusy[c] = busy;
            }
            // First decide who waits, then move everyone, so the order of the list does not matter.
            foreach (Vehicle vehicle in vehicles)
            {
                if (vehicle.parked || vehicle.leg + 1 >= vehicle.route.Length) continue;
                Vector3 toTarget = vehicle.route[vehicle.leg + 1] - vehicle.root.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.000001f) vehicle.heading = toTarget.normalized;
            }
            foreach (Vehicle vehicle in vehicles)
            {
                vehicle.waitingFor = null;
                vehicle.waiting = vehicle.parked || vehicle.dwell > 0f || MustWait(vehicle, out vehicle.waitingFor);
            }
            // A ring of vehicles each waiting for the next never clears by itself: its lowest id drives on.
            foreach (Vehicle vehicle in vehicles)
            {
                if (vehicle.waitingFor == null) continue;
                Vehicle next = vehicle.waitingFor;
                int lowest = vehicle.id;
                for (int n = 0; next != null && next != vehicle && n < vehicles.Count; n++)
                {
                    lowest = Mathf.Min(lowest, next.id);
                    next = next.waiting ? next.waitingFor : null;
                }
                if (next == vehicle && vehicle.id == lowest) { vehicle.waiting = false; vehicle.waitingFor = null; }
            }
            foreach (Vehicle vehicle in vehicles) MoveVehicle(vehicle, dt);
        }

        private void MoveVehicle(Vehicle vehicle, float dt)
        {
            if (vehicle.dwell > 0f) vehicle.dwell -= dt;
            if (vehicle.job == VehicleJob.Bus && vehicle.dwell > 0f && vehicle.dwell < 0.2f && SomeoneBoarding()) vehicle.dwell = 0.2f;
            if (vehicle.parked) return;
            Vector3 position = vehicle.root.position;
            Vector3 target = vehicle.route[vehicle.leg + 1];
            float distance = Vector3.Distance(new Vector3(position.x, 0f, position.z), new Vector3(target.x, 0f, target.z));
            vehicle.current = Mathf.MoveTowards(vehicle.current, vehicle.waiting ? 0f : vehicle.speed, dt * 6f);
            float step = vehicle.current * dt;
            if (step < distance)
            {
                vehicle.root.position = position + vehicle.heading * step;
                vehicle.root.rotation = Quaternion.Slerp(vehicle.root.rotation, Quaternion.LookRotation(vehicle.heading), Mathf.Min(1f, dt * 6f));
                if (vehicle.job == VehicleJob.Leave && vehicle.bay >= 0 && vehicle.leg >= 1) { bayTaken[vehicle.bay] = null; vehicle.bay = -1; }
                return;
            }
            vehicle.root.position = target;
            vehicle.leg++;
            if (vehicle.leg == vehicle.stopPoint) ArriveAtStop(vehicle);
            if (vehicle.leg < vehicle.route.Length - 1) return;
            if (vehicle.job == VehicleJob.Park) return; // parked; it leaves when its driver comes back
            NextTrip(vehicle);
        }

        private void ArriveAtStop(Vehicle vehicle)
        {
            vehicle.current = 0f;
            switch (vehicle.job)
            {
                case VehicleJob.Bus:
                    vehicle.dwell = 5f;
                    OnBusAtStop(new Vector3(BusDoorX, 0.08f, -6.05f));
                    break;
                case VehicleJob.TaxiDrop:
                    vehicle.dwell = 2.5f;
                    if (vehicle.passenger != null) WalkerLeavesVehicle(vehicle.passenger, vehicle.root.position + new Vector3(0f, 0.08f, 1.15f), true);
                    vehicle.passenger = null;
                    break;
                case VehicleJob.VipDrop:
                    VipArrives(vehicle);
                    break;
                case VehicleJob.Delivery:
                    CourierArrives(vehicle);
                    break;
                case VehicleJob.Park:
                    vehicle.parked = true;
                    if (vehicle.passenger != null) WalkerLeavesVehicle(vehicle.passenger, vehicle.root.position + new Vector3(0.2f, 0.08f, -0.95f), false);
                    break;
            }
        }

        // The route is over (out of view): pick the next trip. Taxis may bring a passenger, other cars may park.
        private void NextTrip(Vehicle vehicle)
        {
            if (vehicle.job == VehicleJob.VipDrop || vehicle.job == VehicleJob.Delivery) { Park(vehicle); return; }
            if (vehicle.job == VehicleJob.Bus) { StartRoute(vehicle, busRoute, VehicleJob.Bus, 1, 0, 0f); return; }
            if (vehicle.taxi && Random.value < 0.4f)
            {
                Walker rider = ReserveOffstageWalker();
                if (rider != null)
                {
                    float x = TaxiDrops[Random.Range(0, TaxiDrops.Length)];
                    vehicle.passenger = rider;
                    StartRoute(vehicle, new[] { new Vector3(MapEastX, 0f, -7.25f), new Vector3(x, 0f, -7.25f), new Vector3(MapWestX, 0f, -7.25f) }, VehicleJob.TaxiDrop, 1, 0, 0f);
                    if (!StartClear(vehicle, vehicle.root.position, 5f)) vehicle.root.position += new Vector3(6f, 0f, 0f);
                    return;
                }
            }
            if (vehicle.canPark && Random.value < 0.35f)
            {
                int bay = FreeBay();
                Walker driver = bay >= 0 ? ReserveOffstageWalker() : null;
                if (driver != null)
                {
                    float x = ParkingBays[bay];
                    bayTaken[bay] = vehicle;
                    vehicle.bay = bay;
                    vehicle.passenger = driver;
                    driver.car = vehicle;
                    StartRoute(vehicle, new[] { new Vector3(MapWestX, 0f, -8.75f), new Vector3(x - 3.4f, 0f, -8.75f), new Vector3(x, 0f, ParkingZ) }, VehicleJob.Park, 2, 0, 0f);
                    if (!StartClear(vehicle, vehicle.root.position, 5f)) vehicle.root.position -= new Vector3(6f, 0f, 0f);
                    return;
                }
            }
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Vector3[] next = carRoutes[Random.Range(0, carRoutes.Length)];
                StartRoute(vehicle, next, VehicleJob.Cruise, -1, 0, 0f);
                if (StartClear(vehicle, next[0], 5f)) break;
            }
        }

        // The driver is back in the car: pull out of the bay into the eastbound lane and drive off.
        private void LeaveBay(Vehicle vehicle)
        {
            if (vehicle.bay < 0) return;
            float x = ParkingBays[vehicle.bay];
            vehicle.passenger = null;
            StartRoute(vehicle, new[] { new Vector3(x, 0f, ParkingZ), new Vector3(x + 3.4f, 0f, -8.75f), new Vector3(MapEastX, 0f, -8.75f) }, VehicleJob.Leave, -1, 0, 0f);
        }

        private int FreeBay()
        {
            int start = Random.Range(0, ParkingBays.Length);
            for (int i = 0; i < ParkingBays.Length; i++)
            {
                int bay = (start + i) % ParkingBays.Length;
                if (bayTaken[bay] == null) return bay;
            }
            return -1;
        }

        // True when the vehicle has to stop: a red light or a person on (or waiting for) a crossing ahead,
        // a vehicle on its path, a junction it may not enter yet, or traffic when pulling out of a bay.
        private bool MustWait(Vehicle self, out Vehicle blocker)
        {
            blocker = null;
            Vector3 position = self.root.position;
            // The real front bumper and the distance needed to stop from this speed (braking at 6 m/s²).
            Vector3 front = position + self.heading * self.halfLength;
            float stopping = self.current * self.current / 12f + 0.3f;
            for (int c = 0; c < crosswalks.Count; c++)
            {
                Rect area = crosswalks[c];
                if (BodyInside(self, area) || !PathEnters(self, area, CrossingProbes)) continue;
                // A vehicle that is (nearly) stopped never rolls onto a crossing it should not; a moving one
                // stops for amber, red or a person waiting only when it can still stop before the stripes.
                bool canStop = self.current < 0.5f || GapTo(area, front) > stopping;
                TrafficSignal signal = crosswalkSignals[c];
                if (signal != null && PhaseOf(signal) != SignalPhase.CarGreen && canStop) return true;
                // Someone on the zebra: always stop.
                if (crosswalkBusy[c] || (signal == null && crosswalkWanted[c] && canStop)) return true;
            }
            foreach (Vehicle other in vehicles)
            {
                if (other == self) continue;
                Vector3 offset = other.root.position - position;
                if (offset.x * self.heading.x + offset.z * self.heading.z < -0.5f - other.halfLength) continue;
                if (!NearPath(self, other)) continue;
                // Two vehicles that each have the other on their path: the lower id goes first.
                if (self.id < other.id && NearPath(other, self)) continue;
                blocker = other;
                return true;
            }
            // Pulling out of a bay: wait for a gap in the eastbound lane.
            // Once it has started to pull out it keeps going; the lane traffic then waits behind it.
            if (self.job == VehicleJob.Leave && self.leg == 0 && (position - self.route[0]).sqrMagnitude < 0.09f)
                foreach (Vehicle other in vehicles)
                {
                    if (other == self || other.parked || other.heading.x < 0.7f || Mathf.Abs(other.root.position.z + 8.75f) > 0.9f) continue;
                    float dx = other.root.position.x - position.x;
                    if (dx > -12f && dx < 4f) { blocker = other; return true; }
                }
            // Side-street cars wait at their stop line (before the zebra on either side) until the crossroads is
            // clear and no main-street car is about to pass; once over the line they go.
            int sideDirection = self.heading.z < -0.7f ? -1 : self.heading.z > 0.7f ? 1 : 0;
            bool sideEntry = sideDirection != 0;
            foreach (Rect junction in junctions)
            {
                if (BodyInside(self, junction) || !PathEnters(junction, self, sideDirection)) continue;
                bool overLine = self.current > 0.5f && ((sideDirection < 0 && position.z <= junction.yMax + 3.6f) || (sideDirection > 0 && position.z >= junction.yMin - 5.15f));
                if (overLine)
                {
                    // Over its stop line it goes on, unless something inside the crossroads is right on its way.
                    float reachOver = Reach(self);
                    foreach (Vehicle other in vehicles)
                    {
                        if (other == self || other.parked || !BodyInside(other, junction)) continue;
                        for (float d = 1f; d <= 4f; d += 1f)
                        {
                            Vector3 ahead = PathPoint(self, d + reachOver), body = BodyPoint(other, ahead);
                            if ((ahead.x - body.x) * (ahead.x - body.x) + (ahead.z - body.z) * (ahead.z - body.z) < 1.5f * 1.5f) { blocker = other; return true; }
                        }
                    }
                    continue;
                }
                // Do not block the crossroads: wait here while the zebra just beyond it has someone on or at it,
                // or while a stopped vehicle sits just past its exit.
                for (int c = 0; c < crosswalks.Count; c++)
                    if ((crosswalkBusy[c] || crosswalkWanted[c]) && !BodyInside(self, crosswalks[c]) && PathEnters(self, crosswalks[c], ExitProbes)) return true;
                float reachExit = Reach(self);
                foreach (Vehicle other in vehicles)
                {
                    if (other == self || other.parked || other.current > 0.5f || BodyInside(other, junction)) continue;
                    foreach (float d in BoxProbes)
                    {
                        Vector3 ahead = PathPoint(self, d + reachExit);
                        if (Contains(junction, ahead)) continue;
                        Vector3 body = BodyPoint(other, ahead);
                        if ((ahead.x - body.x) * (ahead.x - body.x) + (ahead.z - body.z) * (ahead.z - body.z) < 1.1f * 1.1f) { blocker = other; return true; }
                    }
                }
                // Main-street cars give way to a side-street car already over its line and about to enter.
                if (!sideEntry)
                    foreach (Vehicle other in vehicles)
                    {
                        if (other == self || other.parked || Mathf.Abs(other.heading.z) < 0.7f || other.current < 0.5f || BodyInside(other, junction)) continue;
                        float reachOther = Reach(other);
                        if (Contains(junction, PathPoint(other, 1.5f + reachOther)) || Contains(junction, PathPoint(other, 3f + reachOther))) { blocker = other; return true; }
                    }
                foreach (Vehicle other in vehicles)
                {
                    if (other == self || other.parked) continue;
                    // Two cars going straight along the main street in different lanes cannot meet.
                    if (GoesStraight(self) && GoesStraight(other) && Mathf.Abs(other.root.position.z - position.z) > 1f) continue;
                    if (BodyInside(other, junction)) { blocker = other; return true; }
                    if (!sideEntry || Mathf.Abs(other.heading.x) < 0.7f) continue;
                    Vector3 offset = new Vector3(junction.center.x, 0f, junction.center.y) - other.root.position;
                    float along = offset.x * other.heading.x + offset.z * other.heading.z;
                    float lateral = Mathf.Abs(other.heading.x * offset.z - other.heading.z * offset.x);
                    if (along > -other.halfLength && along < 8f + other.halfLength && lateral < 2.2f) { blocker = other; return true; }
                }
            }
            return false;
        }

        // Running along the main street and not about to turn.
        private static bool GoesStraight(Vehicle vehicle)
        {
            return Mathf.Abs(vehicle.heading.x) > 0.7f && Mathf.Abs(PathPoint(vehicle, 3f + vehicle.halfLength).z - vehicle.root.position.z) < 0.3f;
        }

        private static bool PathEnters(Vehicle vehicle, Rect area, float[] probes)
        {
            float reach = Reach(vehicle);
            foreach (float d in probes)
                if (Contains(area, PathPoint(vehicle, d + reach))) return true;
            return false;
        }

        // Side-street cars look further ahead: southbound ones stop before the north zebra, northbound ones
        // before the far-pavement zebra and the parking strip.
        private static bool PathEnters(Rect junction, Vehicle vehicle, int sideDirection)
        {
            float reach = Reach(vehicle);
            float furthest = sideDirection < 0 ? 5.5f : sideDirection > 0 ? 7.5f : 2.5f;
            for (float d = 2.5f; d <= furthest + 0.01f; d += 1f)
                if (Contains(junction, PathPoint(vehicle, d + reach))) return true;
            return false;
        }

        // Whether other's body lies on self's path just ahead.
        private static bool NearPath(Vehicle self, Vehicle other)
        {
            float reach = Reach(self);
            foreach (float d in FollowProbes)
            {
                Vector3 p = PathPoint(self, d + reach);
                Vector3 q = BodyPoint(other, p);
                float dx = p.x - q.x, dz = p.z - q.z;
                if (dx * dx + dz * dz < 1.1f * 1.1f) return true;
            }
            return false;
        }

        // Whether a vehicle is a danger for someone about to step onto this crossing.
        private static bool Threatens(Vehicle vehicle, Rect area)
        {
            if (BodyInside(vehicle, area)) return true;
            // Parked and stopped vehicles stay put while someone crosses (they see the crossing busy).
            if (vehicle.parked || vehicle.current < 0.3f) return false;
            return PathEnters(vehicle, area, ThreatProbes);
        }

        private bool StartClear(Vehicle self, Vector3 start, float radius)
        {
            foreach (Vehicle other in vehicles)
                if (other != self && (other.root.position - start).sqrMagnitude < radius * radius) return false;
            return true;
        }
    }
}
