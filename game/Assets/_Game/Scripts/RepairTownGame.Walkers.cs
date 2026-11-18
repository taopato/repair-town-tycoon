using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Passers-by that make the street feel lived in: shoppers with bags, children, older people,
    // cyclists on the kerb and skateboarders. They never enter the player's shops.
    public sealed partial class RepairTownGame
    {
        private enum WalkerKind { Shopper, Child, Elder, Cyclist, Skater }

        private sealed class Walker
        {
            public Transform root;
            public Animator animator;
            public WalkerKind kind;
            public float speed;
            public float direction;
            public float minX;
            public float maxX;
            public Vector3 baseScale;
        }

        // Lanes keep clear of the customers' line (pavement z -4.9 / 9.1), benches and lamp posts.
        private const float FrontPavementZ = -5.3f;
        private const float KerbZ = -6.9f;
        private const float BackLaneZ = 8.2f;
        private static readonly WalkerKind[] WalkerMix =
        {
            WalkerKind.Shopper, WalkerKind.Child, WalkerKind.Shopper, WalkerKind.Elder,
            WalkerKind.Cyclist, WalkerKind.Shopper, WalkerKind.Skater, WalkerKind.Child
        };
        private static readonly Color[] BagColors =
        {
            new Color(0.80f, 0.64f, 0.45f), new Color(0.93f, 0.44f, 0.33f), new Color(0.22f, 0.69f, 0.67f),
            new Color(0.96f, 0.71f, 0.22f), new Color(0.50f, 0.48f, 0.72f)
        };
        private readonly List<Walker> walkers = new List<Walker>();

        private void BuildWalkers()
        {
            int count = cityTier == 0 ? 8 : cityTier == 1 ? 12 : 16;
            Transform holder = new GameObject("City walkers").transform;
            for (int i = 0; i < count; i++)
            {
                WalkerKind kind = WalkerMix[i % WalkerMix.Length];
                bool backLane = kind != WalkerKind.Cyclist && i % 3 == 2;
                float laneZ = kind == WalkerKind.Cyclist ? KerbZ : backLane ? BackLaneZ : FrontPavementZ;
                Walker walker = new Walker
                {
                    kind = kind,
                    minX = backLane ? -17f : -44f,
                    maxX = backLane ? 28f : 56f,
                    direction = i % 2 == 0 ? 1f : -1f,
                    speed = kind == WalkerKind.Cyclist ? 4f : kind == WalkerKind.Skater ? 3f : kind == WalkerKind.Child ? 1.8f : kind == WalkerKind.Elder ? 0.8f : 1.3f
                };
                walker.speed *= UnityEngine.Random.Range(0.9f, 1.1f);
                Vector3 start = new Vector3(UnityEngine.Random.Range(walker.minX, walker.maxX), 0.08f, laneZ);
                walker.root = new GameObject("Passer-by " + kind).transform;
                walker.root.SetParent(holder);
                walker.root.position = start;
                Color shirt = BagColors[(i + 2) % BagColors.Length];
                GameObject person = CreatePerson("Passer-by", start, shirt, walker.root, out _, out _, out _, out _);
                walker.animator = person.GetComponentInChildren<Animator>();
                if (kind == WalkerKind.Cyclist)
                {
                    // The bicycle model is long along x; turned 90 degrees it points along the walker's forward axis.
                    PlaceSizedModel("OriginalModels/BicycleCity", "Passer-by bicycle", start + new Vector3(0f, 0.6f, 0f), new Vector3(1.65f, 1.2f, 0.55f), 90f, walker.root, true, 0.02f);
                    person.transform.position = start + new Vector3(0f, 0.45f, -0.1f);
                }
                else if (kind == WalkerKind.Skater)
                {
                    SoftCube("Skateboard deck", start + new Vector3(0f, 0.1f, 0f), new Vector3(0.26f, 0.05f, 0.82f), new Color(0.93f, 0.44f, 0.33f), walker.root);
                    for (int wheel = 0; wheel < 4; wheel++)
                        Sphere("Skateboard wheel", start + new Vector3(wheel % 2 == 0 ? -0.1f : 0.1f, 0.04f, wheel < 2 ? -0.28f : 0.28f), new Vector3(0.07f, 0.07f, 0.07f), Navy, walker.root);
                    person.transform.position = start + new Vector3(0f, 0.12f, 0f);
                }
                else if (kind == WalkerKind.Shopper || (kind == WalkerKind.Elder && i % 2 == 1))
                {
                    Color bag = BagColors[i % BagColors.Length];
                    SoftCube("Shopping bag", start + new Vector3(0.34f, 0.55f, 0f), new Vector3(0.24f, 0.30f, 0.13f), bag, walker.root);
                    SoftCube("Shopping bag handle", start + new Vector3(0.34f, 0.75f, 0f), new Vector3(0.16f, 0.08f, 0.02f), Color.Lerp(bag, Navy, 0.4f), walker.root);
                }
                if (kind == WalkerKind.Child) walker.root.localScale = Vector3.one * 0.72f;
                walker.baseScale = walker.root.localScale;
                walker.root.rotation = Quaternion.LookRotation(new Vector3(walker.direction, 0f, 0f));
                walkers.Add(walker);
            }
        }

        private void TickWalkers(float dt)
        {
            foreach (Walker walker in walkers)
            {
                if (!walker.root.gameObject.activeSelf) continue;
                Vector3 p = walker.root.position;
                p.x += walker.direction * walker.speed * dt;
                if (p.x > walker.maxX || p.x < walker.minX)
                {
                    // Off one end, back in at the other: the street never runs empty.
                    p.x = walker.direction > 0f ? walker.minX : walker.maxX;
                }
                walker.root.position = p;
                float edge = Mathf.Min(p.x - walker.minX, walker.maxX - p.x);
                walker.root.localScale = walker.baseScale * Mathf.Clamp(edge / 1.5f, 0.05f, 1f);
                SetAnimation(walker.animator, walker.kind == WalkerKind.Skater ? "Idle" : "Walk");
            }
        }
    }
}
