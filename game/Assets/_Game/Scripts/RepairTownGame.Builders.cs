using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RepairTown
{
    // Builders who actually work: each one hammers at a spot inside (dust puffs), walks out through the door to the
    // material pile, picks up a crate or planks and carries it back. When a shop closes for building, the customers
    // leave (the one at the bench is served first), the helpers wait outside with our technicians.
    public sealed partial class RepairTownGame
    {
        private sealed class BuilderBot
        {
            public Transform body;
            public Animator animator;
            public Vector3 spot;
            public Vector3 door;
            public Vector3 pile;
            public Quaternion workFacing;
            public Transform load;
            public Transform hammer;
            public int state;          // 0 working, 1 to the door (out), 2 to the pile, 3 picking up, 4 to the door (in), 5 to the spot
            public float timer;
            public float stride;
        }

        private readonly List<BuilderBot>[] builderBots = new List<BuilderBot>[4];
        private readonly Transform[][] dustPuffs = new Transform[4][];
        private readonly float[][] dustBorn = new float[4][];
        private readonly bool[] evacuated = new bool[4];
        private const float BuilderSpeed = 1.7f;

        // Replaces the three statues with working builders and a material pile in front of the shop.
        private GameObject BuildWorkingCrew(ShopRuntime shop)
        {
            GameObject crew = new GameObject("Construction crew " + shop.index);
            Vector3 c = shop.center;
            Vector3 door = DoorPoint(shop) + new Vector3(0f, -0.04f, 0f);
            Vector3 pile = c + new Vector3(3.9f, 0.08f, DoorOffset - 1.8f);
            // Planks, crates and a paint bucket.
            Color wood = new Color(0.78f, 0.58f, 0.34f), crate = new Color(0.66f, 0.46f, 0.26f);
            for (int i = 0; i < 3; i++) Cube("Pile plank", pile + new Vector3(0.6f, 0.08f + i * 0.12f, 0.2f), new Vector3(1.6f, 0.1f, 0.34f), Color.Lerp(wood, crate, i * 0.3f), crew.transform);
            Cube("Pile crate", pile + new Vector3(-0.5f, 0.28f, -0.1f), new Vector3(0.55f, 0.55f, 0.55f), crate, crew.transform);
            Cube("Pile crate", pile + new Vector3(-0.45f, 0.78f, -0.05f), new Vector3(0.42f, 0.42f, 0.42f), wood, crew.transform);
            Cylinder("Paint bucket", pile + new Vector3(0.2f, 0.2f, -0.55f), new Vector3(0.28f, 0.2f, 0.28f), new Color(0.30f, 0.62f, 0.85f), crew.transform);
            Cube("Site sign", pile + new Vector3(-1.2f, 0.55f, 0.4f), new Vector3(0.7f, 0.5f, 0.06f), new Color(0.98f, 0.72f, 0.18f), crew.transform);

            Vector3[] spots = { c + new Vector3(-2.6f, 0.08f, 0.7f), c + new Vector3(0.2f, 0.08f, 1.9f), c + new Vector3(2.6f, 0.08f, 0.4f) };
            float[] turns = { 140f, 200f, 220f };
            List<BuilderBot> bots = new List<BuilderBot>();
            for (int i = 0; i < spots.Length; i++)
            {
                GameObject builder = CreatePerson("Builder", spots[i], new Color(0.98f, 0.66f, 0.20f), crew.transform, out _, out _, out _, out _);
                builder.transform.rotation = Quaternion.Euler(0f, turns[i], 0f);
                Bounds bounds = new Bounds(builder.transform.position, Vector3.zero);
                foreach (Renderer part in builder.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(part.bounds);
                Sphere("Builder hard hat", new Vector3(bounds.center.x, bounds.max.y - 0.04f, bounds.center.z), new Vector3(bounds.size.x * 0.62f, 0.2f, bounds.size.x * 0.62f), new Color(1f, 0.82f, 0.10f), builder.transform);
                // Carried load (hidden until picked up) and a hammer held out in front.
                Transform load = Cube("Builder load", builder.transform.position + builder.transform.rotation * new Vector3(0f, 1.0f, 0.42f), new Vector3(0.5f, 0.34f, 0.4f), i == 1 ? wood : crate, builder.transform).transform;
                load.gameObject.SetActive(false);
                Transform hammer = new GameObject("Builder hammer").transform;
                hammer.SetParent(builder.transform, false);
                hammer.localPosition = new Vector3(0.28f, 0.95f, 0.38f);
                Cube("Hammer handle", hammer.position + new Vector3(0f, 0.16f, 0f), new Vector3(0.06f, 0.34f, 0.06f), new Color(0.55f, 0.36f, 0.20f), hammer);
                Cube("Hammer head", hammer.position + new Vector3(0f, 0.34f, 0f), new Vector3(0.22f, 0.1f, 0.1f), new Color(0.40f, 0.42f, 0.46f), hammer);
                bots.Add(new BuilderBot
                {
                    body = builder.transform,
                    animator = builder.GetComponentInChildren<Animator>(),
                    spot = spots[i], door = door, pile = pile,
                    workFacing = Quaternion.Euler(0f, turns[i], 0f),
                    load = load, hammer = hammer,
                    state = 0,
                    timer = 1.2f + i * 1.3f,
                    stride = i * 0.7f,
                });
            }
            builderBots[shop.index] = bots;
            // Dust puffs, reused.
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
            bot.timer -= dt;
            switch (bot.state)
            {
                case 0:
                    SetAnimation(bot.animator, "Repair");
                    bot.body.rotation = Quaternion.Slerp(bot.body.rotation, bot.workFacing, Mathf.Min(1f, dt * 6f));
                    float swing = Mathf.Sin(Time.time * 9f + bot.stride * 3f);
                    bot.hammer.localRotation = Quaternion.Euler(-35f + swing * 55f, 0f, 0f);
                    if (swing > 0.97f) Puff(shopIndex, bot.body.position + bot.body.rotation * new Vector3(0f, 0.3f, 0.7f));
                    if (bot.timer <= 0f) { bot.state = 1; bot.hammer.gameObject.SetActive(false); }
                    break;
                case 1: if (WalkTo(bot, bot.door, dt)) bot.state = 2; break;
                case 2: if (WalkTo(bot, bot.pile + new Vector3(Mathf.Sin(bot.stride * 5f) * 0.6f, 0f, -0.9f), dt)) { bot.state = 3; bot.timer = 0.7f; } break;
                case 3:
                    SetAnimation(bot.animator, "Repair");
                    if (bot.timer <= 0f) { bot.load.gameObject.SetActive(true); bot.state = 4; }
                    break;
                case 4: if (WalkTo(bot, bot.door, dt)) bot.state = 5; break;
                case 5:
                    if (WalkTo(bot, bot.spot, dt))
                    {
                        bot.load.gameObject.SetActive(false);
                        bot.hammer.gameObject.SetActive(true);
                        Puff(shopIndex, bot.body.position + bot.body.rotation * new Vector3(0f, 0.2f, 0.6f));
                        bot.state = 0;
                        bot.timer = Random.Range(2.6f, 4.8f);
                    }
                    break;
            }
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
