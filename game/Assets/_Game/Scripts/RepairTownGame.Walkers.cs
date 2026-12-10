using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Townspeople with a little plan for their day. They arrive on foot from beyond the view, step off a
    // bus or out of a taxi, or park their car; then they visit one or two neighbour shops (going inside and
    // coming out with a bag) or stroll round the fountain, and leave the same natural ways: walking out of
    // view, boarding the bus or driving off. Nobody appears or vanishes in plain sight.
    public sealed partial class RepairTownGame
    {
        private enum WalkerKind { Shopper, Child, Elder, Skater }
        private enum WalkerState { Walking, InShop, WaitingBus, Offstage, Reserved }
        private enum GoalKind { Door, Plaza, BusStop, Car, Edge }
        private enum AfterPath { None, EnterShop, WaitBus, BoardBus, EnterCar, LeaveEdge, Deliver, BackToVan }
        private enum Arrival { Initial, Walk, Bus, Taxi, Car }

        private struct Goal
        {
            public GoalKind kind;
            public int node;
        }

        private sealed class Walker
        {
            public Transform root;
            public Animator animator;
            public GameObject bag;
            public WalkerKind kind;
            public float speed;
            public Vector3 position;
            public Vector3 side;
            public readonly List<Vector3> path = new List<Vector3>();
            public int step;
            public int node = -1;
            public readonly List<Goal> goals = new List<Goal>();
            public int goal;
            public AfterPath after;
            public WalkerState state;
            public float timer;
            public bool waiting;
            public bool retired;
            public Vehicle car;
            public Vector3 inside;
            public int door = -1;
            public GameObject umbrella;
            public GameObject box;
            // Path step on which this walker has started a crossing (-1: none); they finish it whatever the lights do.
            public int committed = -1;
            public int crossing = -1;
            // Own distance right of the pavement centre, last walking direction and a short overtaking window.
            public float lane;
            public Vector3 heading;
            public float passUntil;
            public int id;
            public float stillFor;
            public float pauseUntil;
        }

        private static readonly float[] WalkerLanes = { 0.42f, 0.52f, 0.62f };
        private const float FollowGap = 1.10f;

        private static readonly WalkerKind[] WalkerMix =
        {
            WalkerKind.Shopper, WalkerKind.Child, WalkerKind.Shopper, WalkerKind.Elder,
            WalkerKind.Shopper, WalkerKind.Skater, WalkerKind.Child, WalkerKind.Elder
        };
        private static readonly Color[] BagColors =
        {
            new Color(0.80f, 0.64f, 0.45f), new Color(0.93f, 0.44f, 0.33f), new Color(0.22f, 0.69f, 0.67f),
            new Color(0.96f, 0.71f, 0.22f), new Color(0.50f, 0.48f, 0.72f)
        };
        private readonly List<Walker> walkers = new List<Walker>();
        private readonly List<Vector3> walkNodes = new List<Vector3>();
        private readonly List<List<int>> walkLinks = new List<List<int>>();
        private readonly List<int> edgeNodes = new List<int>();
        private readonly List<int> doorNodes = new List<int>();
        private readonly List<Vector3> doorInsides = new List<Vector3>();
        private readonly List<int> northNodes = new List<int>();
        private readonly int[] bayNodes = new int[ParkingBays.Length];
        private readonly int[] ringNodes = new int[8];
        private int plazaNode;
        private int busNode;
        private float nextArrival;

        private int WalkNode(float x, float z)
        {
            walkNodes.Add(new Vector3(x, 0.08f, z));
            walkLinks.Add(new List<int>());
            return walkNodes.Count - 1;
        }

        private void WalkChain(params int[] nodes)
        {
            for (int i = 0; i + 1 < nodes.Length; i++) { walkLinks[nodes[i]].Add(nodes[i + 1]); walkLinks[nodes[i + 1]].Add(nodes[i]); }
        }

        // Pavement graph: both sides of the main street (joined by the signal crossings), the side streets,
        // the back lane, the park path, neighbour shop doors, the bus stop, the parking bays and the fountain loop.
        private void BuildWalkGraph()
        {
            float westW = WestStreetX - SidewalkOffset, westE = WestStreetX + SidewalkOffset;
            float eastW = EastStreetX - SidewalkOffset, eastE = EastStreetX + SidewalkOffset;
            const float doorWest = -13.9f, doorEast = 30.1f, zebraWest = -5.8f, zebraEast = 22f;
            int nWestEdge = WalkNode(MapWestX, NorthWalkZ), nWestW = WalkNode(westW, NorthWalkZ), nWestE = WalkNode(westE, NorthWalkZ);
            int nDoorW = WalkNode(doorWest, NorthWalkZ), nZebraW = WalkNode(zebraWest, NorthWalkZ), nZebraE = WalkNode(zebraEast, NorthWalkZ);
            busNode = WalkNode(BusDoorX, NorthWalkZ);
            int nDoorE = WalkNode(doorEast, NorthWalkZ), nEastW = WalkNode(eastW, NorthWalkZ), nEastE = WalkNode(eastE, NorthWalkZ);
            int nEastEdge = WalkNode(MapEastX, NorthWalkZ);
            WalkChain(nWestEdge, nWestW, nWestE, nDoorW, nZebraW, nZebraE, busNode, nDoorE, nEastW, nEastE, nEastEdge);
            northNodes.AddRange(new[] { nWestW, nWestE, nDoorW, nZebraW, nZebraE, busNode, nDoorE, nEastW, nEastE });
            // Far pavement: map edges, the crossings and one node behind every parking bay, in x order.
            List<float> southX = new List<float>(ParkingBays) { MapWestX, zebraWest, zebraEast, MapEastX, westW, westE, eastW, eastE };
            List<int> sideSouth = new List<int>();
            southX.Sort();
            List<int> south = new List<int>();
            int sZebraW = -1, sZebraE = -1;
            foreach (float x in southX)
            {
                int id = WalkNode(x, SouthWalkZ);
                south.Add(id);
                if (Mathf.Approximately(x, zebraWest)) sZebraW = id;
                if (Mathf.Approximately(x, zebraEast)) sZebraE = id;
                int bay = System.Array.IndexOf(ParkingBays, x);
                if (bay >= 0) bayNodes[bay] = id;
                if (Mathf.Approximately(x, westW) || Mathf.Approximately(x, westE) || Mathf.Approximately(x, eastW) || Mathf.Approximately(x, eastE)) sideSouth.Add(id);
            }
            WalkChain(south.ToArray());
            WalkChain(nZebraW, sZebraW);
            WalkChain(nZebraE, sZebraE);
            // Back lane between the side streets.
            int bWest = WalkNode(westE, BackWalkZ), bDoorW = WalkNode(doorWest, BackWalkZ), bDoorE = WalkNode(doorEast, BackWalkZ), bEast = WalkNode(eastW, BackWalkZ);
            WalkChain(bWest, bDoorW, bDoorE, bEast);
            // Neighbour shop doors: the node is just outside, people disappear inside under the roof.
            float frontRow = 1.4f, backRow = 1.4f + RowSpacing;
            AddDoor(nDoorW, doorWest, frontRow);
            AddDoor(nDoorE, doorEast, frontRow);
            AddDoor(bDoorW, doorWest, backRow);
            AddDoor(bDoorE, doorEast, backRow);
            // Park path along the top, joined by the four side-street pavements. In the metropolis the airport
            // stands at its east end, so there the path has no exit east.
            int pWestEdge = WalkNode(MapWestX, ParkWalkZ), pWestW = WalkNode(westW, ParkWalkZ), pWestE = WalkNode(westE, ParkWalkZ);
            plazaNode = WalkNode(PlazaCenter.x, ParkWalkZ);
            int pEastW = WalkNode(eastW, ParkWalkZ), pEastE = WalkNode(eastE, ParkWalkZ);
            WalkChain(pWestEdge, pWestW, pWestE, plazaNode, pEastW, pEastE);
            if (cityTier < 2) { int pEastEdge = WalkNode(MapEastX, ParkWalkZ); WalkChain(pEastE, pEastEdge); edgeNodes.Add(pEastEdge); }
            WalkChain(nWestW, pWestW);
            WalkChain(nWestE, bWest, pWestE);
            WalkChain(nEastW, bEast, pEastW);
            WalkChain(nEastE, pEastE);
            // The side-street pavements lead off the map to the south and the north.
            foreach (int n in sideSouth) { int end = WalkNode(walkNodes[n].x, MapSouthZ); WalkChain(n, end); edgeNodes.Add(end); }
            foreach (int n in new[] { pWestW, pWestE, pEastW, pEastE }) { int end = WalkNode(walkNodes[n].x, MapNorthZ); WalkChain(n, end); edgeNodes.Add(end); }
            edgeNodes.AddRange(new[] { nWestEdge, nEastEdge, south[0], south[south.Count - 1], pWestEdge });
            // A loop round the fountain, clear of the basin and the plaza benches.
            for (int i = 0; i < ringNodes.Length; i++)
            {
                float angle = -Mathf.PI * 0.5f + i * Mathf.PI / 4f;
                ringNodes[i] = WalkNode(PlazaCenter.x + Mathf.Cos(angle) * 2.2f, PlazaCenter.z + Mathf.Sin(angle) * 2.2f);
            }
            for (int i = 0; i < ringNodes.Length; i++) WalkChain(ringNodes[i], ringNodes[(i + 1) % ringNodes.Length]);
            WalkChain(plazaNode, ringNodes[0]);
        }

        private void AddDoor(int pavementNode, float x, float rowZ)
        {
            int door = WalkNode(x, rowZ - 2.0f);
            WalkChain(pavementNode, door);
            doorNodes.Add(door);
            doorInsides.Add(new Vector3(x, 0.08f, rowZ + 0.4f));
        }

        private void BuildWalkers()
        {
            BuildWalkGraph();
            int count = cityTier == 0 ? 15 : cityTier == 1 ? 18 : 20;
            Transform holder = new GameObject("City walkers").transform;
            for (int i = 0; i < count; i++)
            {
                WalkerKind kind = WalkerMix[i % WalkerMix.Length];
                Walker walker = new Walker
                {
                    kind = kind,
                    speed = (kind == WalkerKind.Skater ? 2.6f : kind == WalkerKind.Child ? 1.7f : kind == WalkerKind.Elder ? 0.8f : 1.3f) * Random.Range(0.9f, 1.1f)
                };
                walker.lane = WalkerLanes[i % WalkerLanes.Length];
                walker.id = i;
                walker.root = new GameObject("Passer-by " + kind).transform;
                walker.root.SetParent(holder);
                GameObject person = CreatePerson("Passer-by", Vector3.zero, BagColors[(i + 2) % BagColors.Length], walker.root, out _, out _, out _, out _);
                walker.animator = person.GetComponentInChildren<Animator>();
                // Slow walkers take slow steps instead of sliding; quick ones step faster.
                if (walker.animator != null) walker.animator.speed = Mathf.Clamp(walker.speed / 1.3f, 0.75f, 1.35f);
                if (kind == WalkerKind.Skater)
                {
                    SoftCube("Skateboard deck", new Vector3(0f, 0.1f, 0f), new Vector3(0.26f, 0.05f, 0.82f), Coral, walker.root);
                    for (int wheel = 0; wheel < 4; wheel++)
                        Sphere("Skateboard wheel", new Vector3(wheel % 2 == 0 ? -0.1f : 0.1f, 0.04f, wheel < 2 ? -0.28f : 0.28f), new Vector3(0.07f, 0.07f, 0.07f), Navy, walker.root);
                    person.transform.position = new Vector3(0f, 0.12f, 0f);
                }
                else
                {
                    Color bag = BagColors[i % BagColors.Length];
                    walker.bag = new GameObject("Shopping bag holder");
                    walker.bag.transform.SetParent(walker.root, false);
                    SoftCube("Shopping bag", new Vector3(0.34f, 0.55f, 0f), new Vector3(0.24f, 0.30f, 0.13f), bag, walker.bag.transform);
                    SoftCube("Shopping bag handle", new Vector3(0.34f, 0.75f, 0f), new Vector3(0.16f, 0.08f, 0.02f), Color.Lerp(bag, Navy, 0.4f), walker.bag.transform);
                    walker.bag.SetActive(Random.value < 0.35f);
                    AddUmbrella(walker, BagColors[(i + 1) % BagColors.Length]);
                }
                if (kind == WalkerKind.Child) walker.root.localScale = Vector3.one * 0.72f;
                walkers.Add(walker);
                // Two thirds start somewhere in town (the scene is just loading), the rest arrive later.
                if (i % 3 == 2) { walker.state = WalkerState.Offstage; walker.root.gameObject.SetActive(false); continue; }
                int start;
                do start = Random.Range(0, walkNodes.Count); while (edgeNodes.Contains(start) || doorNodes.Contains(start));
                Appear(walker, walkNodes[start]);
                walker.node = start;
                Plan(walker, Arrival.Initial);
            }
        }

        private void Appear(Walker walker, Vector3 at)
        {
            walker.position = at;
            walker.side = Vector3.zero;
            walker.root.position = at;
            walker.root.gameObject.SetActive(true);
            walker.state = WalkerState.Walking;
            walker.waiting = false;
            walker.committed = -1;
        }

        private void Disappear(Walker walker, WalkerState state)
        {
            walker.root.gameObject.SetActive(false);
            walker.state = state;
            walker.path.Clear();
        }

        // A short visit: one or two shops or the fountain, then home the natural way.
        private void Plan(Walker walker, Arrival arrival)
        {
            walker.goals.Clear();
            int visits = Random.value < 0.4f ? 2 : 1;
            for (int v = 0; v < visits; v++)
            {
                if (Random.value < 0.28f) walker.goals.Add(new Goal { kind = GoalKind.Plaza, node = plazaNode });
                else walker.goals.Add(new Goal { kind = GoalKind.Door, node = doorNodes[Random.Range(0, doorNodes.Count)] });
            }
            if (arrival == Arrival.Car && walker.car != null) walker.goals.Add(new Goal { kind = GoalKind.Car, node = bayNodes[walker.car.bay] });
            else if (vehicles.Count > 0 && Random.value < 0.4f) walker.goals.Add(new Goal { kind = GoalKind.BusStop, node = busNode });
            else walker.goals.Add(new Goal { kind = GoalKind.Edge, node = edgeNodes[Random.Range(0, edgeNodes.Count)] });
            walker.goal = 0;
            PlanLeg(walker);
        }

        private void PlanLeg(Walker walker)
        {
            walker.path.Clear();
            walker.step = 0;
            walker.committed = -1;
            walker.after = AfterPath.None;
            if (walker.goal >= walker.goals.Count) walker.goals.Add(new Goal { kind = GoalKind.Edge, node = edgeNodes[Random.Range(0, edgeNodes.Count)] });
            Goal goal = walker.goals[walker.goal];
            AppendRoute(walker, walker.node, goal.node);
            walker.node = goal.node;
            switch (goal.kind)
            {
                case GoalKind.Door:
                    walker.door = doorNodes.IndexOf(goal.node);
                    walker.inside = doorInsides[walker.door];
                    walker.path.Add(walker.inside);
                    walker.after = AfterPath.EnterShop;
                    break;
                case GoalKind.Plaza:
                    // Once round the fountain.
                    for (int i = 0; i <= ringNodes.Length; i++) walker.path.Add(walkNodes[ringNodes[i % ringNodes.Length]]);
                    walker.path.Add(walkNodes[plazaNode]);
                    break;
                case GoalKind.BusStop:
                    walker.path.Add(FreeBusPlace(walker));
                    walker.after = AfterPath.WaitBus;
                    break;
                case GoalKind.Car:
                    walker.path.Add(walker.car.root.position + new Vector3(0.2f, 0.08f, -0.95f));
                    walker.after = AfterPath.EnterCar;
                    break;
                case GoalKind.Edge:
                    walker.after = AfterPath.LeaveEdge;
                    break;
            }
        }

        // Breadth-first route through the pavement graph; appends node positions after `from`.
        private void AppendRoute(Walker walker, int from, int to)
        {
            if (from < 0 || from == to) { if (to >= 0 && from < 0) walker.path.Add(walkNodes[to]); return; }
            int[] previous = new int[walkNodes.Count];
            for (int i = 0; i < previous.Length; i++) previous[i] = -1;
            Queue<int> open = new Queue<int>();
            open.Enqueue(from);
            previous[from] = from;
            while (open.Count > 0)
            {
                int n = open.Dequeue();
                if (n == to) break;
                foreach (int m in walkLinks[n])
                    if (previous[m] < 0) { previous[m] = n; open.Enqueue(m); }
            }
            if (previous[to] < 0) return;
            int start = walker.path.Count;
            for (int n = to; n != from; n = previous[n]) walker.path.Insert(start, walkNodes[n]);
        }

        // Out of a vehicle onto the pavement: taxi passengers step onto the north kerb, drivers walk to their bay.
        private void WalkerLeavesVehicle(Walker walker, Vector3 at, bool northKerb)
        {
            Appear(walker, at);
            walker.path.Clear();
            walker.step = 0;
            if (northKerb)
            {
                int nearest = northNodes[0];
                foreach (int n in northNodes) if (Mathf.Abs(walkNodes[n].x - at.x) < Mathf.Abs(walkNodes[nearest].x - at.x)) nearest = n;
                walker.path.Add(new Vector3(at.x, 0.08f, NorthWalkZ));
                walker.node = nearest;
                walker.path.Add(walkNodes[nearest]);
                PlanWithLeadIn(walker, Arrival.Taxi);
            }
            else
            {
                walker.node = bayNodes[walker.car.bay];
                walker.path.Add(walkNodes[walker.node]);
                PlanWithLeadIn(walker, Arrival.Car);
            }
        }

        // Keeps the walk to the pavement already in the path, then adds the planned route after it.
        private void PlanWithLeadIn(Walker walker, Arrival arrival)
        {
            List<Vector3> leadIn = new List<Vector3>(walker.path);
            Plan(walker, arrival);
            walker.path.InsertRange(0, leadIn);
        }

        // The bus has stopped: people waiting board it, and a few passengers get off.
        private void OnBusAtStop(Vector3 door)
        {
            foreach (Walker walker in walkers)
            {
                if (walker.state != WalkerState.WaitingBus) continue;
                walker.state = WalkerState.Walking;
                walker.path.Clear();
                walker.step = 0;
                walker.committed = -1;
                walker.path.Add(door);
                walker.after = AfterPath.BoardBus;
            }
            int alight = Random.Range(1, 4) * (soakBusHeavy ? 2 : 1);
            for (int i = 0; i < alight; i++)
            {
                Walker rider = ReserveOffstageWalker();
                if (rider == null) break;
                Appear(rider, door + new Vector3(i * 0.45f, 0f, 0f));
                rider.path.Clear();
                rider.step = 0;
                rider.path.Add(walkNodes[busNode]);
                rider.node = busNode;
                PlanWithLeadIn(rider, Arrival.Bus);
            }
        }

        private bool SomeoneBoarding()
        {
            foreach (Walker walker in walkers) if (walker.state == WalkerState.Walking && walker.after == AfterPath.BoardBus) return true;
            return false;
        }

        private Walker ReserveOffstageWalker()
        {
            int start = Random.Range(0, Mathf.Max(1, walkers.Count));
            for (int i = 0; i < walkers.Count; i++)
            {
                Walker walker = walkers[(start + i) % walkers.Count];
                if (walker.state != WalkerState.Offstage || walker.retired) continue;
                walker.state = WalkerState.Reserved;
                if (walker.bag != null) walker.bag.SetActive(false);
                return walker;
            }
            return null;
        }

        private void TickWalkers(float dt)
        {
            for (int c = 0; c < crosswalkWanted.Count; c++) crosswalkWanted[c] = false;
            // Someone walks in from beyond the view every few seconds while the town is quiet.
            if (Time.time >= nextArrival)
            {
                nextArrival = Time.time + Random.Range(2.5f, 5f);
                int active = 0;
                foreach (Walker w in walkers) if (w.state != WalkerState.Offstage && w.state != WalkerState.Reserved) active++;
                if (active < walkers.Count * 0.65f)
                {
                    Walker walker = ReserveOffstageWalker();
                    if (walker != null)
                    {
                        int edge = edgeNodes[Random.Range(0, edgeNodes.Count)];
                        Appear(walker, walkNodes[edge]);
                        walker.node = edge;
                        Plan(walker, Arrival.Walk);
                    }
                }
            }
            foreach (Walker walker in walkers)
            {
                switch (walker.state)
                {
                    case WalkerState.Offstage:
                    case WalkerState.Reserved:
                        continue;
                    case WalkerState.InShop:
                        walker.timer -= dt;
                        if (walker.timer > 0f) continue;
                        // Out of the shop with a bag, on to the next stop.
                        Appear(walker, walker.inside);
                        if (walker.bag != null) walker.bag.SetActive(true);
                        walker.path.Clear();
                        walker.step = 0;
                        walker.path.Add(walkNodes[doorNodes[walker.door]]);
                        walker.after = AfterPath.None;
                        walker.goal++;
                        walker.timer = -1f;
                        continue;
                    case WalkerState.WaitingBus:
                        SetAnimation(walker.animator, "Idle");
                        walker.root.rotation = Quaternion.Slerp(walker.root.rotation, Quaternion.LookRotation(Vector3.back), Mathf.Min(1f, dt * 4f));
                        continue;
                }
                StepWalker(walker, dt);
            }
            ResolveCrowdSpacing();
        }

        private void StepWalker(Walker walker, float dt)
        {
            if (walker.step >= walker.path.Count) { PathDone(walker); return; }
            if (Time.time < walker.pauseUntil) { SetAnimation(walker.animator, "Idle"); return; }
            Vector3 target = walker.path[walker.step];
            Vector3 toTarget = target - walker.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            Vector3 direction = distance > 0.001f ? toTarget / distance : walker.root.forward;
            walker.waiting = walker.committed != walker.step && CrossingUnsafe(walker.position, target);
            if (!walker.waiting && walker.committed != walker.step)
            {
                int crossing = CrossingAt(walker.position, target);
                if (crossing >= 0) { walker.committed = walker.step; walker.crossing = crossing; }
            }
            bool moved = false;
            if (!walker.waiting)
            {
                float move = Mathf.Min(walker.speed * dt, FollowLimit(walker, direction, dt));
                if (move > 0f)
                {
                    moved = true;
                    if (move >= distance) { walker.position = target; walker.step++; walker.committed = -1; MaybePause(walker); }
                    else walker.position += direction * move;
                }
            }
            walker.heading = direction;
            // Keep right on the shop-front pavement too. Opposing walkers previously shared its centre line.
            bool onGraph = walker.after == AfterPath.None || walker.step < walker.path.Count - 1;
            float offset = Time.time < walker.passUntil ? walker.lane - 0.55f : walker.lane;
            Vector3 right = !onGraph ? Vector3.zero : new Vector3(direction.z, 0f, -direction.x) * offset;
            walker.side = Vector3.Lerp(walker.side, right, Mathf.Min(1f, dt * 4f));
            walker.root.position = walker.position + walker.side;
            if (direction.sqrMagnitude > 0.5f)
                walker.root.rotation = Quaternion.Slerp(walker.root.rotation, Quaternion.LookRotation(direction), Mathf.Min(1f, dt * 8f));
            // Short stops while following keep the walk cycle, so the clip does not restart every frame.
            walker.stillFor = moved ? 0f : walker.stillFor + dt;
            SetAnimation(walker.animator, walker.stillFor > 0.3f || walker.kind == WalkerKind.Skater ? "Idle" : "Walk");
        }

        // How far this walker may go this frame without walking into someone ahead going the same way:
        // it stops behind people waiting at a crossing, slows to a slower walker's pace, and after a moment
        // passes on the left where the pavement allows.
        private float FollowLimit(Walker walker, Vector3 direction, float dt)
        {
            float limit = float.MaxValue;
            foreach (Walker other in walkers)
            {
                if (other == walker || other.state != WalkerState.Walking || !other.root.gameObject.activeSelf) continue;
                Vector3 gap = other.root.position - walker.root.position;
                gap.y = 0f;
                float ahead = Vector3.Dot(gap, direction);
                if (ahead <= 0.05f || ahead > FollowGap) continue;
                float across = Mathf.Abs(gap.x * direction.z - gap.z * direction.x);
                if (across > 0.60f) continue;
                if (Vector3.Dot(other.heading, direction) < 0.3f) continue; // coming the other way or crossing it: keep-right handles it
                // Both see the other ahead (paths meeting at an angle): the lower id goes first, like the cars.
                float back = Vector3.Dot(-gap, other.heading);
                if (back > 0.05f && back <= FollowGap && walker.id < other.id) continue;
                if (other.waiting || ahead < 0.70f) limit = 0f;
                else limit = Mathf.Min(limit, other.speed * dt);
                if (!other.waiting && walker.speed > other.speed * 1.2f && Time.time >= walker.passUntil) walker.passUntil = Time.time + 1.6f;
            }
            return limit;
        }

        // A visual spacing pass after all routes have advanced. Walkers keep their graph position and
        // carry the small correction in `side`; customers use the corrected position for their next step.
        // Queued customers and bus passengers keep their assigned spots while moving people pass around them.
        private void ResolveCrowdSpacing()
        {
            for (int pass = 0; pass < 6; pass++)
            {
                for (int i = 0; i < walkers.Count; i++)
                {
                    Walker walker = walkers[i];
                    if (walker.state != WalkerState.Walking || !walker.root.gameObject.activeSelf) continue;
                    for (int j = 0; j < walkers.Count; j++)
                    {
                        Walker other = walkers[j];
                        if (other == walker || !other.root.gameObject.activeSelf ||
                            (other.state != WalkerState.Walking && other.state != WalkerState.WaitingBus) ||
                            (other.state == WalkerState.Walking && j <= i)) continue;
                        Vector3 push = CrowdPush(walker.root.position, other.root.position, walker.id + other.id);
                        if (push == Vector3.zero) continue;
                        bool otherMoves = other.state == WalkerState.Walking;
                        ApplyWalkerPush(walker, otherMoves ? push * 0.5f : push);
                        if (otherMoves) ApplyWalkerPush(other, -push * 0.5f);
                    }
                    for (int j = 0; j < customers.Count; j++)
                    {
                        CustomerAgent customer = customers[j];
                        if (customer.phase == CustomerPhase.Repairing || !customer.body.activeSelf || customer.Ghost) continue;
                        Vector3 push = CrowdPush(walker.root.position, customer.body.transform.position, walker.id + j);
                        if (push == Vector3.zero) continue;
                        bool customerMoves = customer.phase != CustomerPhase.Queued &&
                            customer.phase != CustomerPhase.ToStation && customer.phase != CustomerPhase.Leaving;
                        ApplyWalkerPush(walker, customerMoves ? push * 0.5f : push);
                        if (customerMoves) customer.body.transform.position -= push * 0.5f;
                    }
                }
                for (int i = 0; i < walkers.Count; i++)
                {
                    Walker passenger = walkers[i];
                    if (passenger.state != WalkerState.WaitingBus || !passenger.root.gameObject.activeSelf) continue;
                    for (int j = 0; j < customers.Count; j++)
                    {
                        CustomerAgent customer = customers[j];
                        if (customer.phase == CustomerPhase.Repairing || !customer.body.activeSelf || customer.Ghost) continue;
                        Vector3 push = CrowdPush(customer.body.transform.position, passenger.root.position, passenger.id + j);
                        if (push != Vector3.zero && customer.phase != CustomerPhase.ToStation &&
                            customer.phase != CustomerPhase.Leaving) customer.body.transform.position += push;
                    }
                }
                for (int i = 0; i < customers.Count; i++)
                {
                    CustomerAgent customer = customers[i];
                    if (customer.phase == CustomerPhase.Repairing || !customer.body.activeSelf || customer.Ghost) continue;
                    for (int j = i + 1; j < customers.Count; j++)
                    {
                        CustomerAgent other = customers[j];
                        if (other.phase == CustomerPhase.Repairing || !other.body.activeSelf || other.Ghost) continue;
                        if (SpaceCustomersAtTownDoor(customer, other, i + j)) continue;
                        bool bothQueued = customer.phase == CustomerPhase.Queued && other.phase == CustomerPhase.Queued;
                        // Two people both walking to a bench or out of the door follow the same lanes; pushing them
                        // apart only makes the one behind walk backwards. They pass like real people do.
                        bool bothWalkingPurposefully = (customer.phase == CustomerPhase.ToStation || customer.phase == CustomerPhase.Leaving)
                            && (other.phase == CustomerPhase.ToStation || other.phase == CustomerPhase.Leaving);
                        if (bothWalkingPurposefully) continue;
                        Vector3 push = CrowdPush(customer.body.transform.position, other.body.transform.position, i + j, bothQueued ? 1.65f : 1.45f);
                        if (push == Vector3.zero) continue;
                        // A customer heading for the bench or the exit is never pushed back by someone waiting in line,
                        // otherwise a full queue walls the bench off and nobody gets served. The waiting one steps aside
                        // and walks back to its slot afterwards.
                        bool customerPriority = customer.phase == CustomerPhase.ToStation || customer.phase == CustomerPhase.Leaving;
                        bool otherPriority = other.phase == CustomerPhase.ToStation || other.phase == CustomerPhase.Leaving;
                        if (customerPriority && !otherPriority)
                        {
                            other.body.transform.position -= push;
                        }
                        else if (otherPriority && !customerPriority)
                        {
                            customer.body.transform.position += push;
                        }
                        else if (customer.phase == CustomerPhase.Queued && other.phase != CustomerPhase.Queued)
                        {
                            if (other.phase == CustomerPhase.ToStation || other.phase == CustomerPhase.Leaving) customer.body.transform.position += push;
                            else other.body.transform.position -= push;
                        }
                        else if (other.phase == CustomerPhase.Queued && customer.phase != CustomerPhase.Queued)
                        {
                            if (customer.phase == CustomerPhase.ToStation || customer.phase == CustomerPhase.Leaving) other.body.transform.position -= push;
                            else customer.body.transform.position += push;
                        }
                        else
                        {
                            // Both queue members can be moving to newly assigned slots; neither is an immovable obstacle.
                            customer.body.transform.position += push * 0.5f;
                            other.body.transform.position -= push * 0.5f;
                        }
                    }
                }
            }
        }

        private static void ApplyWalkerPush(Walker walker, Vector3 push)
        {
            walker.side += push;
            walker.root.position += push;
        }

        private static Vector3 CrowdPush(Vector3 a, Vector3 b, int seed, float personalSpace = 1.45f)
        {
            Vector3 delta = a - b;
            if (Mathf.Abs(delta.y) > 0.9f) return Vector3.zero;
            delta.y = 0f;
            float distanceSquared = delta.sqrMagnitude;
            if (distanceSquared >= personalSpace * personalSpace) return Vector3.zero;
            if (distanceSquared < 0.0001f) delta = (seed & 1) == 0 ? Vector3.right : Vector3.forward;
            float distance = Mathf.Sqrt(distanceSquared);
            return delta.normalized * Mathf.Min(0.35f, personalSpace - distance);
        }

        // Now and then someone stops for a moment on the way (a look in a window, a glance at a phone).
        private static void MaybePause(Walker walker)
        {
            if (walker.kind == WalkerKind.Skater || walker.after != AfterPath.None || walker.step >= walker.path.Count - 1 || Random.value > 0.07f) return;
            walker.pauseUntil = Time.time + Random.Range(1.4f, 3.2f);
        }

        // Six places at the bus stop in two rows; a new passenger takes the first one nobody stands on or walks to.
        private Vector3 FreeBusPlace(Walker walker)
        {
            for (int place = 0; place < 6; place++)
            {
                Vector3 spot = new Vector3(BusStopX - 1.2f + (place % 3) * 0.9f, 0.08f, place < 3 ? -4.3f : -3.6f);
                bool taken = false;
                foreach (Walker other in walkers)
                {
                    if (other == walker || (other.state != WalkerState.WaitingBus && other.after != AfterPath.WaitBus)) continue;
                    Vector3 end = other.state == WalkerState.WaitingBus || other.path.Count == 0 ? other.position : other.path[other.path.Count - 1];
                    if ((end - spot).sqrMagnitude < 0.09f) { taken = true; break; }
                }
                if (!taken) return spot;
            }
            return new Vector3(BusStopX - 1.6f + Random.Range(0f, 3.2f), 0.08f, -3.3f);
        }

        private void PathDone(Walker walker)
        {
            switch (walker.after)
            {
                case AfterPath.EnterShop:
                    Disappear(walker, WalkerState.InShop);
                    walker.timer = Random.Range(5f, 12f);
                    return;
                case AfterPath.WaitBus:
                    walker.state = WalkerState.WaitingBus;
                    return;
                case AfterPath.BoardBus:
                case AfterPath.LeaveEdge:
                    Disappear(walker, WalkerState.Offstage);
                    return;
                case AfterPath.Deliver:
                    CourierDelivered(walker);
                    return;
                case AfterPath.BackToVan:
                    CourierBack(walker);
                    return;
                case AfterPath.EnterCar:
                    Vehicle car = walker.car;
                    walker.car = null;
                    Disappear(walker, WalkerState.Offstage);
                    if (car != null) LeaveBay(car);
                    return;
            }
            // Arrived at a plaza loop end or back outside a shop: the next goal (InShop already advanced it).
            if (walker.timer < 0f) walker.timer = 0f;
            else walker.goal++;
            PlanLeg(walker);
        }

        private int CrossingAt(Vector3 position, Vector3 target)
        {
            Vector3 middle = (position + target) * 0.5f;
            for (int c = 0; c < crosswalks.Count; c++) if (Contains(crosswalks[c], middle)) return c;
            return -1;
        }

        // A walker about to step onto a zebra waits for the green man at lights, or for cars to stop or pass
        // elsewhere (and asks cars that can still stop in time to do so). Once on the zebra they keep going.
        private bool CrossingUnsafe(Vector3 position, Vector3 target)
        {
            Vector3 middle = (position + target) * 0.5f;
            for (int c = 0; c < crosswalks.Count; c++)
            {
                Rect area = crosswalks[c];
                if (!Contains(area, middle) || Contains(area, position)) continue;
                TrafficSignal signal = crosswalkSignals[c];
                if (signal != null)
                {
                    if (PhaseOf(signal) != SignalPhase.Walk || WalkTimeLeft(signal) < 2f) return true;
                    foreach (Vehicle vehicle in vehicles)
                        if (BodyInside(vehicle, area) || (vehicle.current >= 0.3f && !vehicle.parked && PathEnters(vehicle, area, ThreatProbes))) return true;
                    return false;
                }
                foreach (Vehicle vehicle in vehicles)
                    if (Threatens(vehicle, area)) { crosswalkWanted[c] = true; return true; }
                return false;
            }
            return false;
        }
    }
}
