using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Street network around the workshop block: two side streets with junctions and zebra crossings,
    // a pavement on both sides of the main street, a plaza with a fountain, and traffic that keeps
    // to its lane, turns into side streets, follows the car ahead and stops for people on crossings.
    public sealed partial class RepairTownGame
    {
        private const float WestStreetX = -24.5f;
        private const float EastStreetX = 35.5f;
        private const float SideStreetWidth = 3.3f;
        private const float SidewalkOffset = 2.45f;
        private const float SidewalkWidth = 1.6f;
        private const float StreetNorthEnd = 21.9f;
        private const float NorthWalkZ = -5.3f;
        private const float SouthWalkZ = -10.45f;
        private const float BackWalkZ = 8.2f;
        private const float ParkWalkZ = 22.6f;
        private const float MapWestX = -48f;
        private const float MapEastX = 81f;
        private static readonly Vector3 PlazaCenter = new Vector3(5.5f, 0f, 26f);
        private static readonly Color Pavement = new Color(0.91f, 0.82f, 0.66f);

        private readonly List<Rect> crosswalks = new List<Rect>();
        // Busy: someone is on the zebra. Wanted: someone waits at the kerb, so cars that can still stop in time do.
        private readonly List<bool> crosswalkBusy = new List<bool>();
        private readonly List<bool> crosswalkWanted = new List<bool>();
        private readonly List<Rect> junctions = new List<Rect>();
        private readonly List<Vehicle> vehicles = new List<Vehicle>();
        private static readonly float[] CrossingProbes = { 1.2f, 2.2f, 3.2f, 4.2f };
        private static readonly float[] FollowProbes = { 1.6f, 2.8f, 4.0f };
        private static readonly float[] ThreatProbes = { 1f, 2f, 3f, 4f, 5f, 6f };
        private Vector3[][] carRoutes;
        private Transform fountainSpray;

        private sealed class Vehicle
        {
            public int id;
            public Transform root;
            public Vector3[] route;
            public int leg;
            public float speed;
            public float current;
            public Vector3 heading;
            public Vehicle waitingFor;
            public bool waiting;
            public bool bicycle;
            public Animator rider;
            public Vector3 baseScale = Vector3.one;
        }

        // Flat street pieces go under the static ground root; the fountain spray stays live.
        private void BuildStreetNetwork(Transform ground)
        {
            foreach (float street in new[] { WestStreetX, EastStreetX })
            {
                float length = StreetNorthEnd + 9.65f;
                // Sits a little above the main street so its markings never flicker at the junction.
                Cube("Side street", new Vector3(street, 0.045f, (StreetNorthEnd - 9.65f) * 0.5f), new Vector3(SideStreetWidth, 0.07f, length), Road, ground);
                for (float z = -2f; z < StreetNorthEnd - 1.5f; z += 4f)
                    Cube("Side street marking", new Vector3(street, 0.087f, z), new Vector3(0.07f, 0.01f, 1.8f), Cream, ground);
                for (int side = -1; side <= 1; side += 2)
                    Cube("Side sidewalk", new Vector3(street + side * SidewalkOffset, 0.02f, (StreetNorthEnd - 3.1f) * 0.5f), new Vector3(SidewalkWidth, 0.08f, StreetNorthEnd + 3.1f), Pavement, ground);
                // Zebra across the side street on the front pavement line.
                for (int stripe = 0; stripe < 4; stripe++)
                    Cube("Side zebra", new Vector3(street, 0.088f, -6.0f + stripe * 0.48f), new Vector3(2.9f, 0.012f, 0.3f), Cream, ground);
                crosswalks.Add(new Rect(street - SideStreetWidth * 0.5f, -6.3f, SideStreetWidth, 2.0f));
                junctions.Add(new Rect(street - SideStreetWidth * 0.5f - 0.3f, -9.65f, SideStreetWidth + 0.6f, 3.3f));
            }
            // A second zebra across the main street, between the electronics store and the east neighbour.
            for (int stripe = 0; stripe < 3; stripe++)
                Cube("Workshop pedestrian crossing", new Vector3(21.2f + stripe * 0.8f, 0.065f, -7.95f), new Vector3(0.5f, 0.012f, 2.8f), Cream, ground);
            crosswalks.Add(new Rect(20.8f, -9.65f, 2.4f, 3.3f));
            crosswalks.Add(new Rect(-9.0f, -9.65f, 6.4f, 3.3f));
            for (int c = 0; c < crosswalks.Count; c++) { crosswalkBusy.Add(false); crosswalkWanted.Add(false); }

            // Plaza with a fountain in the park, reached from the park path.
            Color stone = new Color(0.80f, 0.78f, 0.72f), water = new Color(0.45f, 0.72f, 0.86f);
            Cylinder("Plaza border", PlazaCenter + new Vector3(0f, 0.028f, 0f), new Vector3(7.8f, 0.012f, 7.8f), Color.Lerp(Pavement, Road, 0.25f), ground);
            Cylinder("Plaza paving", PlazaCenter + new Vector3(0f, 0.036f, 0f), new Vector3(7.2f, 0.012f, 7.2f), Pavement, ground);
            Cylinder("Fountain basin", PlazaCenter + new Vector3(0f, 0.25f, 0f), new Vector3(3.2f, 0.25f, 3.2f), stone, ground);
            Cylinder("Fountain water", PlazaCenter + new Vector3(0f, 0.49f, 0f), new Vector3(2.9f, 0.02f, 2.9f), water, ground);
            Cylinder("Fountain pillar", PlazaCenter + new Vector3(0f, 0.95f, 0f), new Vector3(0.4f, 0.45f, 0.4f), stone, ground);
            Cylinder("Fountain bowl", PlazaCenter + new Vector3(0f, 1.42f, 0f), new Vector3(1.3f, 0.08f, 1.3f), stone, ground);
            Transform live = new GameObject("Plaza live").transform;
            fountainSpray = Sphere("Fountain spray", PlazaCenter + new Vector3(0f, 1.65f, 0f), new Vector3(0.55f, 0.4f, 0.55f), water, live).transform;
            // Benches face the fountain (bench fronts face -z at yaw 0).
            PlaceSizedModel("KenneyFurniture/bench", "Plaza bench", PlazaCenter + new Vector3(0f, 0.44f, 2.9f), new Vector3(1.35f, 0.83f, 0.62f), 0f, live);
            PlaceSizedModel("KenneyFurniture/bench", "Plaza bench", PlazaCenter + new Vector3(2.9f, 0.44f, 0f), new Vector3(1.35f, 0.83f, 0.62f), 90f, live);
            PlaceSizedModel("KenneyFurniture/bench", "Plaza bench", PlazaCenter + new Vector3(-2.9f, 0.44f, 0f), new Vector3(1.35f, 0.83f, 0.62f), -90f, live);
            string[] flowers = { "KenneyNature/flower_redA", "KenneyNature/flower_yellowA", "KenneyNature/flower_purpleA", "KenneyNature/flower_yellowB" };
            for (int i = 0; i < 8; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI / 4f;
                Vector3 p = PlazaCenter + new Vector3(Mathf.Cos(angle) * 4.2f, 0f, Mathf.Sin(angle) * 4.2f);
                if (p.z < PlazaCenter.z - 3f) continue; // keep the entrance from the park path open
                PlaceSizedModel(flowers[i % flowers.Length], "Plaza flowers", p, new Vector3(0.7f, 0.5f, 0.7f), i * 45f, live, true, 0.02f);
            }
        }

        private static bool NearPlaza(Vector3 p)
        {
            return Mathf.Abs(p.x - PlazaCenter.x) < 4.6f && p.z > 21f;
        }

        private static bool OnSideStreet(float x, float halfWidth)
        {
            return Mathf.Abs(x - WestStreetX) < halfWidth || Mathf.Abs(x - EastStreetX) < halfWidth;
        }

        // Wooden picket fence round a locked lot with an open gate at the front; batched into a few draw calls.
        private static void BuildLotFence(ShopRuntime shop, Transform lot)
        {
            Transform fence = new GameObject("Lot fence").transform;
            fence.SetParent(lot, false);
            Vector3 c = shop.center;
            Color wood = new Color(0.86f, 0.74f, 0.55f), rail = new Color(0.70f, 0.55f, 0.38f);
            const float halfX = 4.85f, front = -2.85f, back = 4.55f, gate = 1.3f;
            Vector3 alongX = new Vector3(0.12f, 0.84f, 0.05f), alongZ = new Vector3(0.05f, 0.84f, 0.12f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = gate; x <= halfX + 0.01f; x += 0.42f)
                    SoftCube("Fence picket", c + new Vector3(side * x, 0.42f, front), alongX, wood, fence);
                SoftCube("Fence rail", c + new Vector3(side * (gate + halfX) * 0.5f, 0.55f, front - 0.04f), new Vector3(halfX - gate + 0.1f, 0.07f, 0.04f), rail, fence);
                for (float z = front + 0.42f; z <= back + 0.01f; z += 0.42f)
                    SoftCube("Fence picket", c + new Vector3(side * halfX, 0.42f, z), alongZ, wood, fence);
                SoftCube("Fence rail", c + new Vector3(side * (halfX + 0.04f), 0.55f, (front + back) * 0.5f), new Vector3(0.04f, 0.07f, back - front), rail, fence);
            }
            for (float x = -halfX + 0.42f; x < halfX - 0.2f; x += 0.42f)
                SoftCube("Fence picket", c + new Vector3(x, 0.42f, back), alongX, wood, fence);
            SoftCube("Fence rail", c + new Vector3(0f, 0.55f, back + 0.04f), new Vector3(halfX * 2f, 0.07f, 0.04f), rail, fence);
            StaticBatchingUtility.Combine(fence.gameObject);
        }

        // ---------- traffic ----------

        private void BuildTraffic()
        {
            if (smokeMode) return;
            float westIn = WestStreetX + 0.8f, westOut = WestStreetX - 0.8f, eastIn = EastStreetX + 0.8f, eastOut = EastStreetX - 0.8f;
            // Right-hand traffic: eastbound on the south lane, westbound on the north lane;
            // northbound side-street traffic on the east lane of each side street.
            carRoutes = new[]
            {
                new[] { new Vector3(MapWestX, 0f, -8.75f), new Vector3(MapEastX, 0f, -8.75f) },
                new[] { new Vector3(MapEastX, 0f, -7.25f), new Vector3(MapWestX, 0f, -7.25f) },
                new[] { new Vector3(MapWestX, 0f, -8.75f), new Vector3(eastIn, 0f, -8.75f), new Vector3(eastIn, 0f, StreetNorthEnd - 0.4f) },
                new[] { new Vector3(westOut, 0f, StreetNorthEnd - 0.4f), new Vector3(westOut, 0f, -7.25f), new Vector3(MapWestX, 0f, -7.25f) },
                new[] { new Vector3(eastOut, 0f, StreetNorthEnd - 0.4f), new Vector3(eastOut, 0f, -7.25f), new Vector3(MapWestX, 0f, -7.25f) },
                new[] { new Vector3(MapEastX, 0f, -7.25f), new Vector3(westIn, 0f, -7.25f), new Vector3(westIn, 0f, StreetNorthEnd - 0.4f) },
            };
            Transform root = new GameObject("Traffic").transform;
            string[] models = cityTier == 0
                ? new[] { "KenneyCars/sedan", "KenneyCars/van", "KenneyCars/tractor", "KenneyCars/delivery", "KenneyCars/suv", "KenneyCars/hatchbackSports" }
                : cityTier == 1
                    ? new[] { "KenneyCars/sedan", "KenneyCars/taxi", "KenneyCars/van", "KenneyCars/ambulance", "KenneyCars/suv", "KenneyCars/delivery", "KenneyCars/hatchbackSports", "KenneyCars/sedan" }
                    : new[] { "KenneyCars/taxi", "KenneyCars/sedan", "KenneyCars/taxi", "KenneyCars/suv", "KenneyCars/taxi", "KenneyCars/hatchbackSports", "KenneyCars/delivery", "KenneyCars/taxi", "KenneyCars/van", "KenneyCars/sedan" };
            for (int i = 0; i < models.Length; i++)
            {
                bool tractor = models[i].EndsWith("tractor");
                // Kenney cars face +z; the pivot is turned towards the driving direction every frame.
                GameObject car = PlaceSizedModel(models[i], "Passing car", Vector3.zero, tractor ? new Vector3(1.6f, 1.8f, 2.4f) : new Vector3(1.4f, 1.3f, 2.5f), 0f, root, true, 0.05f);
                if (car == null) continue;
                Vehicle vehicle = new Vehicle { id = i, root = car.transform, baseScale = car.transform.localScale, speed = tractor ? 1.6f : models[i].EndsWith("taxi") ? 3.8f : Random.Range(2.8f, 3.4f) };
                // Spread the cars out so none start inside another.
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    StartRoute(vehicle, carRoutes[i % carRoutes.Length], Random.Range(0.05f, 0.9f));
                    if (StartClear(vehicle, vehicle.root.position, 6f)) break;
                }
                vehicles.Add(vehicle);
            }
            // Two cyclists ride along the kerbs in opposite directions.
            for (int i = 0; i < 2; i++)
            {
                Transform bike = new GameObject("Cyclist").transform;
                bike.SetParent(root);
                PlaceSizedModel("OriginalModels/BicycleCity", "Cyclist bicycle", new Vector3(0f, 0.6f, 0f), new Vector3(1.65f, 1.2f, 0.55f), 90f, bike, true, 0.02f);
                GameObject rider = CreatePerson("Passer-by", new Vector3(0f, 0.45f, -0.1f), BagColors[i + 1], bike, out _, out _, out _, out _);
                Vehicle cyclist = new Vehicle { id = 100 + i, root = bike, speed = 3.4f, bicycle = true, rider = rider.GetComponentInChildren<Animator>() };
                Vector3[] lane = i == 0
                    ? new[] { new Vector3(MapWestX, 0f, -9.35f), new Vector3(MapEastX, 0f, -9.35f) }
                    : new[] { new Vector3(MapEastX, 0f, -6.65f), new Vector3(MapWestX, 0f, -6.65f) };
                StartRoute(cyclist, lane, Random.Range(0.1f, 0.9f));
                vehicles.Add(cyclist);
            }
        }

        // Places a vehicle on a route; progress > 0 starts it part-way along the first leg.
        private static void StartRoute(Vehicle vehicle, Vector3[] route, float progress)
        {
            vehicle.route = route;
            vehicle.leg = 0;
            vehicle.current = vehicle.speed;
            vehicle.root.position = Vector3.Lerp(route[0], route[1], progress);
            vehicle.heading = (route[1] - route[0]).normalized;
            vehicle.root.rotation = Quaternion.LookRotation(vehicle.heading);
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

        private void TickTraffic(float dt)
        {
            if (fountainSpray != null) fountainSpray.localScale = new Vector3(0.55f, 0.4f + 0.08f * Mathf.Sin(Time.time * 5f), 0.55f);
            if (vehicles.Count == 0) return;
            for (int c = 0; c < crosswalks.Count; c++)
            {
                Rect area = crosswalks[c];
                bool busy = false;
                foreach (Walker walker in walkers)
                {
                    if (!walker.root.gameObject.activeSelf) continue;
                    Vector3 p = walker.position;
                    if (p.x > area.xMin - 0.3f && p.x < area.xMax + 0.3f && p.z > area.yMin - 0.3f && p.z < area.yMax + 0.3f) { busy = true; break; }
                }
                crosswalkBusy[c] = busy;
            }
            // First decide who waits, then move everyone, so the order of the list does not matter.
            foreach (Vehicle vehicle in vehicles)
            {
                Vector3 toTarget = vehicle.route[vehicle.leg + 1] - vehicle.root.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.000001f) vehicle.heading = toTarget.normalized;
            }
            foreach (Vehicle vehicle in vehicles)
                vehicle.waiting = MustWait(vehicle, out vehicle.waitingFor);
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
            foreach (Vehicle vehicle in vehicles)
            {
                Vector3 position = vehicle.root.position;
                Vector3 target = vehicle.route[vehicle.leg + 1];
                float distance = Vector3.Distance(new Vector3(position.x, 0f, position.z), new Vector3(target.x, 0f, target.z));
                vehicle.current = Mathf.MoveTowards(vehicle.current, vehicle.waiting ? 0f : vehicle.speed, dt * 6f);
                float step = vehicle.current * dt;
                if (step >= distance)
                {
                    vehicle.root.position = target;
                    vehicle.leg++;
                    if (vehicle.leg >= vehicle.route.Length - 1)
                    {
                        // Route done: start a fresh route (cars may now turn somewhere else) whose start is clear.
                        Vector3[] next = vehicle.route;
                        if (!vehicle.bicycle)
                            for (int attempt = 0; attempt < 4; attempt++)
                            {
                                next = carRoutes[Random.Range(0, carRoutes.Length)];
                                if (StartClear(vehicle, next[0], 5f)) break;
                            }
                        StartRoute(vehicle, next, 0f);
                    }
                    continue;
                }
                vehicle.root.position = position + vehicle.heading * step;
                vehicle.root.rotation = Quaternion.Slerp(vehicle.root.rotation, Quaternion.LookRotation(vehicle.heading), Mathf.Min(1f, dt * 6f));
                // Grow in at the start of a route and shrink at its end instead of popping.
                float fromStart = (vehicle.root.position - vehicle.route[0]).magnitude;
                float toEnd = (vehicle.route[vehicle.route.Length - 1] - vehicle.root.position).magnitude;
                vehicle.root.localScale = vehicle.baseScale * Mathf.Clamp01(Mathf.Min(fromStart, toEnd) / 2f + 0.05f);
                if (vehicle.rider != null) SetAnimation(vehicle.rider, vehicle.current > 0.2f ? "Walk" : "Idle");
            }
        }

        // True when the vehicle has to stop: a person on (or waiting for) a crossing ahead, a vehicle on its
        // path, or a junction it may not enter yet. blocker is the vehicle it waits for, if any.
        private bool MustWait(Vehicle self, out Vehicle blocker)
        {
            blocker = null;
            Vector3 position = self.root.position;
            for (int c = 0; c < crosswalks.Count; c++)
            {
                Rect area = crosswalks[c];
                if (!(crosswalkBusy[c] || crosswalkWanted[c]) || Contains(area, position) || !PathEnters(self, area, CrossingProbes)) continue;
                // Someone on the zebra: always stop. Someone at the kerb: stop only if there is room to stop before it.
                if (crosswalkBusy[c] || GapTo(area, position) > 2.6f) return true;
            }
            foreach (Vehicle other in vehicles)
            {
                if (other == self) continue;
                Vector3 offset = other.root.position - position;
                if (offset.x * self.heading.x + offset.z * self.heading.z < -0.5f) continue;
                float gap = self.bicycle || other.bicycle ? 0.8f : 1.1f;
                if (!NearPath(self, other.root.position, gap)) continue;
                // Two vehicles that each have the other on their path: the lower id goes first.
                if (self.id < other.id && NearPath(other, position, gap)) continue;
                blocker = other;
                return true;
            }
            // Side-street cars wait at a stop line before the zebra until the junction is clear
            // and no main-street car is about to pass; once over the line they go.
            bool sideEntry = self.heading.z < -0.7f;
            foreach (Rect junction in junctions)
            {
                if (Contains(junction, position) || !PathEnters(junction, self, sideEntry)) continue;
                if (sideEntry && position.z <= junction.yMax + 3.1f) continue;
                foreach (Vehicle other in vehicles)
                {
                    if (other == self) continue;
                    if (Contains(junction, other.root.position)) { blocker = other; return true; }
                    if (!sideEntry || Mathf.Abs(other.heading.x) < 0.7f || other.root.localScale.x < other.baseScale.x * 0.5f) continue;
                    Vector3 offset = new Vector3(junction.center.x, 0f, junction.center.y) - other.root.position;
                    float along = offset.x * other.heading.x + offset.z * other.heading.z;
                    float lateral = Mathf.Abs(other.heading.x * offset.z - other.heading.z * offset.x);
                    if (along > 0f && along < 8f && lateral < 2.2f) { blocker = other; return true; }
                }
            }
            return false;
        }

        private static bool PathEnters(Vehicle vehicle, Rect area, float[] probes)
        {
            foreach (float d in probes)
                if (Contains(area, PathPoint(vehicle, d))) return true;
            return false;
        }

        private static bool PathEnters(Rect junction, Vehicle vehicle, bool sideEntry)
        {
            if (Contains(junction, PathPoint(vehicle, 2.5f))) return true;
            return sideEntry && (Contains(junction, PathPoint(vehicle, 3.5f)) || Contains(junction, PathPoint(vehicle, 4.5f)));
        }

        private static bool NearPath(Vehicle vehicle, Vector3 point, float gap)
        {
            foreach (float d in FollowProbes)
            {
                Vector3 p = PathPoint(vehicle, d) - point;
                p.y = 0f;
                if (p.sqrMagnitude < gap * gap) return true;
            }
            return false;
        }

        // Whether a vehicle is a danger for someone about to step onto this crossing.
        private static bool Threatens(Vehicle vehicle, Rect area)
        {
            if (Contains(area, vehicle.root.position)) return true;
            if (vehicle.root.localScale.x < vehicle.baseScale.x * 0.5f) return false;
            // A stopped car only counts when its front is already on the zebra.
            if (vehicle.current < 0.3f) return GapTo(area, vehicle.root.position) < 1.3f;
            return PathEnters(vehicle, area, ThreatProbes);
        }

        private static float GapTo(Rect area, Vector3 point)
        {
            float dx = Mathf.Max(area.xMin - point.x, 0f, point.x - area.xMax);
            float dz = Mathf.Max(area.yMin - point.z, 0f, point.z - area.yMax);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private bool StartClear(Vehicle self, Vector3 start, float radius)
        {
            foreach (Vehicle other in vehicles)
                if (other != self && (other.root.position - start).sqrMagnitude < radius * radius) return false;
            return true;
        }

        private static bool Contains(Rect area, Vector3 point)
        {
            return point.x >= area.xMin && point.x <= area.xMax && point.z >= area.yMin && point.z <= area.yMax;
        }
    }
}
