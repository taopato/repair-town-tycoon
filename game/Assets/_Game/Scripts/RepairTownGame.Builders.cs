using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RepairTown
{
    // Builders with one job each, so the site reads at a glance: a carrier walks out of the door to the material
    // pile and brings crates in (they stack up inside), a hammerer works at two spots in turn (dust puffs), and a
    // painter rolls paint up and down a wall. Nobody wanders. When a shop closes for building, the customers
    // leave (the one at the bench is served first), the helpers wait outside with our technicians.
    public sealed partial class RepairTownGame
    {
        private sealed class BuilderBot
        {
            public Transform body;
            public Animator animator;
            public int role;               // 0 carrier, 1 hammerer, 2 painter
            public Vector3[] spots;        // carrier: drop point, pile; others: two work spots
            public Quaternion[] facings;
            public int at;                 // index of the spot the builder is at or walking to
            public readonly Queue<Vector3> path = new Queue<Vector3>();
            public Transform load;
            public Transform tool;
            public Vector3 toolRest;
            public float timer;
            public float stride;
            public Vector3 door, outside;
        }

        private readonly List<BuilderBot>[] builderBots = new List<BuilderBot>[4];
        private readonly Transform[][] dustPuffs = new Transform[4][];
        private readonly float[][] dustBorn = new float[4][];
        private readonly Transform[][] crateStacks = new Transform[4][];
        private readonly int[] cratesInside = new int[4];
        private readonly bool[] evacuated = new bool[4];
        private const float BuilderSpeed = 1.6f;
        private bool helmetTestMode;

        private System.Collections.IEnumerator RunHelmetTest()
        {
            canvas.gameObject.SetActive(false);
            string folder = System.IO.Path.Combine(Environment.CurrentDirectory, "Artifacts", "Screenshots", "v37-helmets");
            System.IO.Directory.CreateDirectory(folder);
            save.phones.unlocked = true;
            StartConstruction(1, BuildRules.Opening, 90);
            GameObject builder = builderBots[1][0].body.gameObject;
            GameObject mechanic = CreatePerson("Repair worker", Vector3.zero, Teal, null, out _, out _, out _, out _, 2);
            constructionCrew.SetActive(true);
            BuilderHelmetFollower[] tested = buildCrews[1].GetComponentsInChildren<BuilderHelmetFollower>();
            BuilderHelmetFollower[] refit = constructionCrew.GetComponentsInChildren<BuilderHelmetFollower>();
            bool passed = tested.Length == 3 && refit.Length == 2 && Screen.height > Screen.width;
            for (int frame = 0; frame < 45; frame++)
            {
                yield return new WaitForEndOfFrame();
                foreach (BuilderHelmetFollower hat in tested) passed &= CheckBuilderHat(hat, frame == 0);
                foreach (BuilderHelmetFollower hat in refit) passed &= CheckBuilderHat(hat, frame == 0);
            }

            Transform stage = new GameObject("Helmet test staging area").transform;
            stage.position = new Vector3(0f, 72f, 0f);
            builder.transform.SetParent(stage, false);
            builder.transform.localPosition = new Vector3(-0.70f, 0f, 0f);
            builder.transform.localRotation = Quaternion.identity;
            mechanic.transform.SetParent(stage, false);
            mechanic.transform.localPosition = new Vector3(0.70f, 0f, 0f);
            builderBots[1].RemoveAt(0);

            string[] poses = { "Idle", "Walk", "Repair" };
            float[] yaw = { 175f, 126f, 227f };
            for (int i = 0; i < poses.Length; i++)
            {
                SetAnimation(builder.GetComponentInChildren<Animator>(), poses[i]);
                SetAnimation(mechanic.GetComponentInChildren<Animator>(), poses[i]);
                yield return new WaitForSeconds(0.24f);
                yield return new WaitForEndOfFrame();
                Quaternion angle = Quaternion.Euler(15f, yaw[i], 0f);
                Vector3 target = stage.position + Vector3.up * 1.18f;
                Vector3 right = angle * Vector3.right;
                builder.transform.position = stage.position - right * 0.72f;
                mechanic.transform.position = stage.position + right * 0.72f;
                builder.GetComponentInChildren<BuilderHelmetFollower>().SnapToHead();
                gameCamera.orthographic = true;
                gameCamera.orthographicSize = 1.85f;
                gameCamera.transform.SetPositionAndRotation(target - angle * Vector3.forward * 7f, angle);
                passed &= CaptureFrame(System.IO.Path.Combine(folder, (i + 1) + "-" + poses[i].ToLowerInvariant() + ".png"));
            }

            Debug.Log((passed ? "PASS" : "FAIL") + " helmet-test: " + tested.Length + " builders, " + refit.Length + " refit workers, 45 pose checks, three portrait frames");
            Application.Quit(passed ? 0 : 1);
        }

        private static bool CheckBuilderHat(BuilderHelmetFollower hat, bool report)
        {
            float headHeight = hat.transform.position.y - hat.transform.parent.position.y;
            var hatMesh = hat.GetComponentInChildren<MeshRenderer>();
            if (report && hatMesh != null)
                Debug.Log("Hard hat at " + headHeight.ToString("F2") + " m, shell " + hatMesh.bounds.size + ", surface=" + hatMesh.sharedMaterial.GetFloat("_Surface") + ", queue=" + hatMesh.sharedMaterial.renderQueue);
            if (headHeight < 1.25f || headHeight > 2.25f) return false;
            // The hat must sit on a bare-headed workwear model, never on top of another hat (V37 police-cap bug).
            Transform body = hat.transform.parent;
            while (body.parent != null && !body.name.StartsWith("Builder", StringComparison.Ordinal)) body = body.parent;
            bool bareHead = false;
            foreach (Transform part in body.GetComponentsInChildren<Transform>(true))
                foreach (string model in MiniWorkerNames)
                    if (part.name.StartsWith(model, StringComparison.Ordinal)) bareHead = true;
            if (report) Debug.Log("Builder model bare-headed: " + bareHead);
            if (!bareHead) return false;
            if (hatMesh == null || hatMesh.bounds.size.y < 0.19f || hatMesh.bounds.size.x < 0.52f) return false;
            Material material = hatMesh.sharedMaterial;
            return material.shader.name == "Universal Render Pipeline/Lit"
                && material.renderQueue < 2500 && material.GetFloat("_Surface") == 0f
                && material.GetFloat("_ZWrite") == 1f && Mathf.Approximately(material.color.a, 1f)
                && hatMesh.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On;
        }

        private GameObject BuildWorkingCrew(ShopRuntime shop)
        {
            GameObject crew = new GameObject("Construction crew " + shop.index);
            Vector3 c = shop.center;
            Vector3 door = DoorPoint(shop) + new Vector3(0f, -0.04f, 0f);
            Vector3 outside = door + new Vector3(0f, 0f, -1.1f);
            Vector3 pile = c + new Vector3(3.9f, 0.08f, DoorOffset - 1.8f);
            Color wood = new Color(0.78f, 0.58f, 0.34f), crate = new Color(0.66f, 0.46f, 0.26f);
            for (int i = 0; i < 3; i++) Cube("Pile plank", pile + new Vector3(0.6f, 0.08f + i * 0.12f, 0.2f), new Vector3(1.6f, 0.1f, 0.34f), Color.Lerp(wood, crate, i * 0.3f), crew.transform);
            Cube("Pile crate", pile + new Vector3(-0.5f, 0.28f, -0.1f), new Vector3(0.55f, 0.55f, 0.55f), crate, crew.transform);
            Cube("Pile crate", pile + new Vector3(-0.45f, 0.78f, -0.05f), new Vector3(0.42f, 0.42f, 0.42f), wood, crew.transform);
            Cylinder("Paint bucket", pile + new Vector3(0.2f, 0.2f, -0.55f), new Vector3(0.28f, 0.2f, 0.28f), new Color(0.30f, 0.62f, 0.85f), crew.transform);
            Cube("Site sign", pile + new Vector3(-1.2f, 0.55f, 0.4f), new Vector3(0.7f, 0.5f, 0.06f), new Color(0.98f, 0.72f, 0.18f), crew.transform);

            // Crates brought in stack up just inside the door.
            Vector3 drop = door + new Vector3(-1.3f, 0f, 1.3f);
            crateStacks[shop.index] = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                crateStacks[shop.index][i] = Cube("Brought crate", drop + new Vector3(-0.55f + (i % 2) * 0.05f, 0.24f + i * 0.42f, 0.35f), new Vector3(0.48f, 0.4f, 0.42f), i == 1 ? wood : crate, crew.transform).transform;
                crateStacks[shop.index][i].gameObject.SetActive(false);
            }
            cratesInside[shop.index] = 0;

            Vector3[][] spots =
            {
                new[] { drop, pile + new Vector3(-0.2f, 0f, -0.9f) },
                new[] { c + new Vector3(-2.6f, 0.08f, 0.7f), c + new Vector3(-1.0f, 0.08f, 1.9f) },
                new[] { c + new Vector3(2.6f, 0.08f, 0.4f), c + new Vector3(1.2f, 0.08f, 1.9f) },
            };
            float[][] turns = { new[] { 300f, 30f }, new[] { 270f, 0f }, new[] { 90f, 0f } };
            List<BuilderBot> bots = new List<BuilderBot>();
            for (int i = 0; i < spots.Length; i++)
            {
                GameObject builder = CreatePerson("Builder", spots[i][0], new Color(0.98f, 0.66f, 0.20f), crew.transform, out _, out _, out _, out _);
                builder.transform.rotation = Quaternion.Euler(0f, turns[i][0], 0f);
                AttachBuilderHelmet(builder);
                Transform load = Cube("Builder load", builder.transform.position + builder.transform.rotation * new Vector3(0f, 1.0f, 0.42f), new Vector3(0.5f, 0.34f, 0.4f), crate, builder.transform).transform;
                load.gameObject.SetActive(false);
                Transform tool = new GameObject(i == 2 ? "Paint roller" : "Builder hammer").transform;
                tool.SetParent(builder.transform, false);
                tool.localPosition = new Vector3(0.28f, 0.95f, 0.38f);
                if (i == 2)
                {
                    Cube("Roller handle", tool.position + new Vector3(0f, 0.18f, 0f), new Vector3(0.05f, 0.36f, 0.05f), new Color(0.40f, 0.42f, 0.46f), tool);
                    Cylinder("Roller", tool.position + new Vector3(0f, 0.38f, 0.04f), new Vector3(0.12f, 0.16f, 0.12f), new Color(0.30f, 0.62f, 0.85f), tool).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
                else if (i == 1)
                {
                    Cube("Hammer handle", tool.position + new Vector3(0f, 0.16f, 0f), new Vector3(0.06f, 0.34f, 0.06f), new Color(0.55f, 0.36f, 0.20f), tool);
                    Cube("Hammer head", tool.position + new Vector3(0f, 0.34f, 0f), new Vector3(0.22f, 0.1f, 0.1f), new Color(0.40f, 0.42f, 0.46f), tool);
                }
                tool.gameObject.SetActive(i != 0);
                bots.Add(new BuilderBot
                {
                    body = builder.transform,
                    animator = builder.GetComponentInChildren<Animator>(),
                    role = i,
                    spots = spots[i],
                    facings = new[] { Quaternion.Euler(0f, turns[i][0], 0f), Quaternion.Euler(0f, turns[i][1], 0f) },
                    at = 0,
                    load = load,
                    tool = tool,
                    toolRest = tool.localPosition,
                    timer = 0.8f + i * 1.1f,
                    stride = i * 0.7f,
                    door = door,
                    outside = outside,
                });
            }
            builderBots[shop.index] = bots;
            dustPuffs[shop.index] = new Transform[6];
            dustBorn[shop.index] = new float[6];
            for (int i = 0; i < 6; i++)
            {
                dustPuffs[shop.index][i] = Sphere("Dust puff", c, Vector3.one * 0.3f, new Color(0.88f, 0.84f, 0.76f), crew.transform).transform;
                dustPuffs[shop.index][i].gameObject.SetActive(false);
                dustBorn[shop.index][i] = -10f;
            }
            crew.SetActive(false);
            return crew;
        }

        private static void AttachBuilderHelmet(GameObject builder)
        {
            Animator animator = builder.GetComponentInChildren<Animator>();
            if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head == null)
            {
                foreach (Transform candidate in builder.GetComponentsInChildren<Transform>())
                {
                    if (string.Equals(candidate.name, "head", StringComparison.OrdinalIgnoreCase))
                    {
                        head = candidate;
                        break;
                    }
                }
            }

            GameObject asset = Resources.Load<GameObject>("BuilderArt/Hardhat");
            if (asset == null) throw new InvalidOperationException("Missing BuilderArt/Hardhat model");
            GameObject helmet = Instantiate(asset, builder.transform, false);
            helmet.name = "Builder hard hat";
            foreach (MeshRenderer renderer in helmet.GetComponentsInChildren<MeshRenderer>(true))
                renderer.sharedMaterial = MaterialFor(new Color(1f, 0.76f, 0.04f));

            // CreatePerson fits every model to 1.8 m. Skinned renderer bounds encompass
            // more than the scalp on these rigs, so fit the brim in the normalized body
            // frame before storing that point in the animated head's local space.
            Vector3 brim = builder.transform.TransformPoint(new Vector3(0f, 1.79f, 0f));
            MeshFilter shell = helmet.GetComponentInChildren<MeshFilter>(true);
            float importedWidth = shell.sharedMesh.bounds.size.x * Mathf.Abs(shell.transform.lossyScale.x);
            float scale = 1.03f / Mathf.Max(0.001f, importedWidth);
            helmet.AddComponent<BuilderHelmetFollower>().Initialize(head != null ? head : builder.transform, brim, builder.transform.rotation, scale);
        }

        private void TickBuilders(float dt)
        {
            for (int s = 0; s < builderBots.Length && s < shops.Length; s++)
            {
                List<BuilderBot> bots = builderBots[s];
                if (bots == null || buildCrews[s] == null || !buildCrews[s].activeSelf) continue;
                foreach (BuilderBot bot in bots) TickBuilder(s, bot, dt);
                TickDust(s);
            }
        }

        private void TickBuilder(int shopIndex, BuilderBot bot, float dt)
        {
            if (bot.path.Count > 0)
            {
                if (bot.role != 0) bot.tool.gameObject.SetActive(false);
                if (WalkTo(bot, bot.path.Peek(), dt)) bot.path.Dequeue();
                if (bot.path.Count == 0) ArriveBuilder(shopIndex, bot);
                return;
            }
            bot.timer -= dt;
            SetAnimation(bot.animator, "Repair");
            bot.body.rotation = Quaternion.Slerp(bot.body.rotation, bot.facings[bot.at], Mathf.Min(1f, dt * 6f));
            if (bot.role == 1)
            {
                float swing = Mathf.Sin(Time.time * 9f + bot.stride * 3f);
                bot.tool.localRotation = Quaternion.Euler(-35f + swing * 55f, 0f, 0f);
                if (swing > 0.97f) Puff(shopIndex, bot.body.position + bot.body.rotation * new Vector3(0f, 0.3f, 0.7f));
            }
            else if (bot.role == 2)
            {
                bot.tool.localPosition = bot.toolRest + new Vector3(0f, Mathf.Sin(Time.time * 3.2f + bot.stride) * 0.35f, 0.06f);
                bot.tool.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            }
            if (bot.timer <= 0f) PlanBuilderMove(bot);
        }

        // Carrier: inside -> door -> pile and back with a crate. Others: to their other work spot.
        private static void PlanBuilderMove(BuilderBot bot)
        {
            bot.path.Clear();
            if (bot.role == 0)
            {
                bool toPile = bot.at == 0;
                bot.at = toPile ? 1 : 0;
                if (toPile) { bot.path.Enqueue(bot.door); bot.path.Enqueue(bot.outside); bot.path.Enqueue(bot.spots[1]); }
                else { bot.path.Enqueue(bot.outside); bot.path.Enqueue(bot.door); bot.path.Enqueue(bot.spots[0]); }
                return;
            }
            bot.at = 1 - bot.at;
            bot.path.Enqueue(bot.spots[bot.at]);
        }

        private void ArriveBuilder(int shopIndex, BuilderBot bot)
        {
            if (bot.role == 0)
            {
                if (bot.at == 1) { bot.load.gameObject.SetActive(true); bot.timer = 0.7f; return; }
                bot.load.gameObject.SetActive(false);
                Transform[] stack = crateStacks[shopIndex];
                if (stack != null)
                {
                    cratesInside[shopIndex] = cratesInside[shopIndex] >= stack.Length ? 0 : cratesInside[shopIndex] + 1;
                    for (int i = 0; i < stack.Length; i++) stack[i].gameObject.SetActive(i < cratesInside[shopIndex]);
                }
                Puff(shopIndex, bot.body.position + bot.body.rotation * new Vector3(0f, 0.2f, 0.6f));
                bot.timer = 0.9f;
                return;
            }
            bot.tool.gameObject.SetActive(true);
            bot.timer = Random.Range(4f, 7f);
        }

        // Moves towards a point; true on arrival.
        private static bool WalkTo(BuilderBot bot, Vector3 target, float dt)
        {
            Vector3 to = target - bot.body.position;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance < 0.06f) return true;
            SetAnimation(bot.animator, "Walk");
            bot.body.position += to.normalized * Mathf.Min(distance, BuilderSpeed * dt);
            bot.body.rotation = Quaternion.Slerp(bot.body.rotation, Quaternion.LookRotation(to), Mathf.Min(1f, dt * 8f));
            return false;
        }

        private void Puff(int shopIndex, Vector3 at)
        {
            Transform[] puffs = dustPuffs[shopIndex];
            if (puffs == null) return;
            int oldest = 0;
            for (int i = 1; i < puffs.Length; i++) if (dustBorn[shopIndex][i] < dustBorn[shopIndex][oldest]) oldest = i;
            if (Time.time - dustBorn[shopIndex][oldest] < 0.25f) return;
            dustBorn[shopIndex][oldest] = Time.time;
            puffs[oldest].position = at;
            puffs[oldest].gameObject.SetActive(true);
        }

        private void TickDust(int shopIndex)
        {
            Transform[] puffs = dustPuffs[shopIndex];
            if (puffs == null) return;
            for (int i = 0; i < puffs.Length; i++)
            {
                if (!puffs[i].gameObject.activeSelf) continue;
                float age = Time.time - dustBorn[shopIndex][i];
                if (age > 0.8f) { puffs[i].gameObject.SetActive(false); continue; }
                float k = age / 0.8f;
                puffs[i].localScale = Vector3.one * (0.18f + 0.5f * k) * (1f - k * k);
                puffs[i].position += Vector3.up * Time.deltaTime * 0.6f;
            }
        }

        // When a shop closes for building: the job on each bench is finished and paid, the queue walks away, and
        // the spare helpers step outside. Runs once per build.
        private void EvacuateShop(int index)
        {
            if (evacuated[index]) return;
            evacuated[index] = true;
            ShopRuntime shop = shops[index];
            while (shop.queue.Count > 0)
            {
                CustomerAgent waiting = shop.queue.Dequeue();
                waiting.phase = CustomerPhase.Leaving;
                RouteOut(waiting);
            }
            for (int i = 0; i < shop.stations.Count; i++)
            {
                StationController station = shop.stations[i];
                CustomerAgent customer = station.customer;
                if (customer == null) continue;
                if (customer.TryMarkPaid())
                {
                    long reward = (long)Math.Round(customer.reward * CampaignRules.IncomeMultiplier(save, DateTime.UtcNow) * NightShiftRules.IncomeFactor(shop.state.nightShift, currentDaylight));
                    PayIntoShop(shop, reward, station.position);
                }
                customer.CompleteRepair();
                station.FinishRepair(customer);
            }
            if (shop.helperWorkers != null)
                foreach (GameObject helper in shop.helperWorkers) helper.SetActive(false);
            RequestRefresh();
        }

        private void EndEvacuation(int index)
        {
            if (!evacuated[index]) return;
            evacuated[index] = false;
            RefreshHelperWorkers(shops[index]);
        }
    }
}
