using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Passers-by that make the town feel lived in: shoppers with bags, children, older people and
    // skateboarders. They walk a pavement network (both sides of the main street, the side streets,
    // the back lane, the park path and a loop round the fountain), wait for cars at zebra crossings,
    // go into neighbour shops and come out with a bag. They never enter the player's shops.
    public sealed partial class RepairTownGame
    {
        private enum WalkerKind { Shopper, Child, Elder, Skater }

        private sealed class Walker
        {
            public Transform root;
            public Animator animator;
            public GameObject bag;
            public WalkerKind kind;
            public float speed;
            public Vector3 baseScale;
            public Vector3 position;
            public Vector3 side;
            public int from;
            public int to;
            public bool waiting;
        }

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
        private readonly List<int> walkSinks = new List<int>();
        private readonly HashSet<int> doorSinks = new HashSet<int>();

        private int WalkNode(float x, float z, bool sink = false, bool door = false)
        {
            walkNodes.Add(new Vector3(x, 0.08f, z));
            walkLinks.Add(new List<int>());
            int id = walkNodes.Count - 1;
            if (sink) walkSinks.Add(id);
            if (door) doorSinks.Add(id);
            return id;
        }

        private void WalkLink(int a, int b)
        {
            walkLinks[a].Add(b);
            walkLinks[b].Add(a);
        }

        private void WalkChain(params int[] nodes)
        {
            for (int i = 0; i + 1 < nodes.Length; i++) WalkLink(nodes[i], nodes[i + 1]);
        }

        // Pavement graph. Sinks are where walkers appear and disappear: the map edges and neighbour shop doors.
        private void BuildWalkGraph()
        {
            float westW = WestStreetX - SidewalkOffset, westE = WestStreetX + SidewalkOffset;
            float eastW = EastStreetX - SidewalkOffset, eastE = EastStreetX + SidewalkOffset;
            const float doorWest = -13.9f, doorEast = 30.1f, zebraWest = -5.8f, zebraEast = 22f;
            // Front pavement, crossing both side streets on their zebras.
            int nWestEdge = WalkNode(MapWestX, NorthWalkZ, true);
            int nWestW = WalkNode(westW, NorthWalkZ), nWestE = WalkNode(westE, NorthWalkZ);
            int nDoorW = WalkNode(doorWest, NorthWalkZ), nZebraW = WalkNode(zebraWest, NorthWalkZ);
            int nZebraE = WalkNode(zebraEast, NorthWalkZ), nDoorE = WalkNode(doorEast, NorthWalkZ);
            int nEastW = WalkNode(eastW, NorthWalkZ), nEastE = WalkNode(eastE, NorthWalkZ);
            int nEastEdge = WalkNode(MapEastX, NorthWalkZ, true);
            WalkChain(nWestEdge, nWestW, nWestE, nDoorW, nZebraW, nZebraE, nDoorE, nEastW, nEastE, nEastEdge);
            // South pavement, reached over the two main-street zebras.
            int sWestEdge = WalkNode(MapWestX, SouthWalkZ, true), sZebraW = WalkNode(zebraWest, SouthWalkZ);
            int sZebraE = WalkNode(zebraEast, SouthWalkZ), sEastEdge = WalkNode(MapEastX, SouthWalkZ, true);
            WalkChain(sWestEdge, sZebraW, sZebraE, sEastEdge);
            WalkLink(nZebraW, sZebraW);
            WalkLink(nZebraE, sZebraE);
            // Neighbour shop doors on the front street.
            WalkLink(nDoorW, WalkNode(doorWest, -0.2f, true, true));
            WalkLink(nDoorE, WalkNode(doorEast, -0.2f, true, true));
            // Back lane between the side streets, with the back-row neighbour doors.
            int bWest = WalkNode(westE, BackWalkZ), bDoorW = WalkNode(doorWest, BackWalkZ);
            int bDoorE = WalkNode(doorEast, BackWalkZ), bEast = WalkNode(eastW, BackWalkZ);
            WalkChain(bWest, bDoorW, bDoorE, bEast);
            WalkLink(bDoorW, WalkNode(doorWest, 1.4f + RowSpacing - 1.6f, true, true));
            WalkLink(bDoorE, WalkNode(doorEast, 1.4f + RowSpacing - 1.6f, true, true));
            // Park path along the top, joined by the four side-street pavements.
            int pWestEdge = WalkNode(MapWestX, ParkWalkZ, true), pWestW = WalkNode(westW, ParkWalkZ), pWestE = WalkNode(westE, ParkWalkZ);
            int pPlaza = WalkNode(PlazaCenter.x, ParkWalkZ);
            // In the metropolis the airport terminal stands on the far end of the park path, so walkers leave before it.
            float parkEastEnd = cityTier >= 2 ? 44f : MapEastX;
            int pEastW = WalkNode(eastW, ParkWalkZ), pEastE = WalkNode(eastE, ParkWalkZ), pEastEdge = WalkNode(parkEastEnd, ParkWalkZ, true);
            WalkChain(pWestEdge, pWestW, pWestE, pPlaza, pEastW, pEastE, pEastEdge);
            WalkLink(nWestW, pWestW);
            WalkChain(nWestE, bWest, pWestE);
            WalkChain(nEastW, bEast, pEastW);
            WalkLink(nEastE, pEastE);
            // A loop round the fountain, clear of the basin and the plaza benches.
            int[] ring = new int[8];
            for (int i = 0; i < ring.Length; i++)
            {
                float angle = -Mathf.PI * 0.5f + i * Mathf.PI / 4f;
                ring[i] = WalkNode(PlazaCenter.x + Mathf.Cos(angle) * 2.2f, PlazaCenter.z + Mathf.Sin(angle) * 2.2f);
            }
            for (int i = 0; i < ring.Length; i++) WalkLink(ring[i], ring[(i + 1) % ring.Length]);
            WalkLink(pPlaza, ring[0]);
        }

        private void BuildWalkers()
        {
            BuildWalkGraph();
            int count = cityTier == 0 ? 10 : cityTier == 1 ? 14 : 18;
            Transform holder = new GameObject("City walkers").transform;
            for (int i = 0; i < count; i++)
            {
                WalkerKind kind = WalkerMix[i % WalkerMix.Length];
                Walker walker = new Walker
                {
                    kind = kind,
                    speed = kind == WalkerKind.Skater ? 2.6f : kind == WalkerKind.Child ? 1.7f : kind == WalkerKind.Elder ? 0.8f : 1.3f
                };
                walker.speed *= Random.Range(0.9f, 1.1f);
                walker.root = new GameObject("Passer-by " + kind).transform;
                walker.root.SetParent(holder);
                Color shirt = BagColors[(i + 2) % BagColors.Length];
                GameObject person = CreatePerson("Passer-by", Vector3.zero, shirt, walker.root, out _, out _, out _, out _);
                walker.animator = person.GetComponentInChildren<Animator>();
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
                }
                if (kind == WalkerKind.Child) walker.root.localScale = Vector3.one * 0.72f;
                walker.baseScale = walker.root.localScale;
                // Start part-way along a random pavement so the town is busy from the first frame.
                int from = Random.Range(0, walkNodes.Count);
                List<int> links = walkLinks[from];
                walker.from = from;
                walker.to = links[Random.Range(0, links.Count)];
                walker.position = Vector3.Lerp(walkNodes[walker.from], walkNodes[walker.to], Random.Range(0.1f, 0.9f));
                if (walker.bag != null) walker.bag.SetActive(kind == WalkerKind.Shopper);
                walker.root.position = walker.position;
                walkers.Add(walker);
            }
        }

        // Back in at a random sink (map edge or neighbour door). Coming out of a shop means carrying a bag.
        private void RespawnWalker(Walker walker)
        {
            int sink = walkSinks[Random.Range(0, walkSinks.Count)];
            walker.from = sink;
            walker.to = walkLinks[sink][0];
            walker.position = walkNodes[sink];
            if (walker.bag != null) walker.bag.SetActive(doorSinks.Contains(sink) || (walker.kind == WalkerKind.Shopper && Random.value < 0.5f));
        }

        private void TickWalkers(float dt)
        {
            for (int c = 0; c < crosswalkWanted.Count; c++) crosswalkWanted[c] = false;
            foreach (Walker walker in walkers)
            {
                if (!walker.root.gameObject.activeSelf) continue;
                Vector3 target = walkNodes[walker.to];
                Vector3 toTarget = target - walker.position;
                float distance = toTarget.magnitude;
                Vector3 direction = distance > 0.001f ? toTarget / distance : walker.root.forward;
                walker.waiting = CrossingUnsafe(walker.position, target);
                if (!walker.waiting)
                {
                    float step = walker.speed * dt;
                    if (step >= distance)
                    {
                        walker.position = target;
                        List<int> links = walkLinks[walker.to];
                        if (walkSinks.Contains(walker.to)) { RespawnWalker(walker); continue; }
                        // Pick any next pavement except straight back, unless it is a dead end.
                        int next = links[Random.Range(0, links.Count)];
                        if (next == walker.from && links.Count > 1)
                            next = links[(links.IndexOf(next) + 1 + Random.Range(0, links.Count - 1)) % links.Count];
                        walker.from = walker.to;
                        walker.to = next;
                    }
                    else walker.position += direction * step;
                }
                // Keep right of the pavement centre so people walking the other way pass each other. The front
                // pavement is only one person wide between the customers' line and the benches, so it stays centred.
                bool frontPavement = Mathf.Abs(walker.position.z - NorthWalkZ) < 0.05f && Mathf.Abs(direction.z) < 0.1f;
                Vector3 right = frontPavement ? Vector3.zero : new Vector3(direction.z, 0f, -direction.x) * 0.3f;
                walker.side = Vector3.Lerp(walker.side, right, Mathf.Min(1f, dt * 4f));
                walker.root.position = walker.position + walker.side;
                if (direction.sqrMagnitude > 0.5f)
                    walker.root.rotation = Quaternion.Slerp(walker.root.rotation, Quaternion.LookRotation(direction), Mathf.Min(1f, dt * 8f));
                // Grow out of / shrink into a sink instead of popping in and out.
                float edge = 1.5f;
                if (walkSinks.Contains(walker.from)) edge = Mathf.Min(edge, (walker.position - walkNodes[walker.from]).magnitude);
                if (walkSinks.Contains(walker.to)) edge = Mathf.Min(edge, (walkNodes[walker.to] - walker.position).magnitude);
                walker.root.localScale = walker.baseScale * Mathf.Clamp(edge / 1.5f, 0.05f, 1f);
                SetAnimation(walker.animator, walker.waiting || walker.kind == WalkerKind.Skater ? "Idle" : "Walk");
            }
        }

        // A walker about to step onto a zebra waits while a car will drive over it, and asks cars that can
        // still stop in time to do so. Once on the zebra the walker keeps going.
        private bool CrossingUnsafe(Vector3 position, Vector3 target)
        {
            if (vehicles.Count == 0) return false;
            Vector3 middle = (position + target) * 0.5f;
            for (int c = 0; c < crosswalks.Count; c++)
            {
                Rect area = crosswalks[c];
                if (!Contains(area, middle) || Contains(area, position)) continue;
                foreach (Vehicle vehicle in vehicles)
                    if (Threatens(vehicle, area)) { crosswalkWanted[c] = true; return true; }
                return false;
            }
            return false;
        }
    }
}
