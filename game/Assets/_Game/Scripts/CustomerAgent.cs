using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private enum CustomerPhase { Arriving, Queued, ToStation, Repairing, Leaving }

        // The customer's route and carried item stay together; the game owns the coin ledger.
        private sealed class CustomerAgent
        {
            public GameObject body;
            public Transform carriedItem;
            public Renderer itemStatus;
            public ItemKind itemKind;
            public long reward;
            public float repairSeconds;
            public Transform leftArm;
            public Transform rightArm;
            public Transform leftLeg;
            public Transform rightLeg;
            public Animator animator;
            public Vector3 target;
            public ShopRuntime shop;
            public StationController station;
            public CustomerPhase phase;
            public float queuedSeconds;
            public bool greeted;
            public Vector3? reservedQueuePoint;
            public float yieldedSeconds;
            public bool waitEmoteShown;
            public bool vip;
            public bool lucky;
            public bool urgentSaved;
            public int entryDoor = -1, exitDoor = -1;
            public Vector3 baseScale = Vector3.one;
            // Watchdog: where the customer last made real progress, and for how long it has not.
            public Vector3 progressPoint;
            public float stuckSeconds;
            // While set, crowd spacing leaves this customer alone so a jam unknots itself by walking through.
            public float ghostUntil;
            public bool Ghost => ghostUntil > Time.time;
            private readonly Queue<Vector3> route = new Queue<Vector3>();
            private bool paid;
            private float age;

            // Walks the points in order; arrival logic runs only after the last one.
            public void SetRoute(params Vector3[] points)
            {
                route.Clear();
                for (int i = 1; i < points.Length; i++) route.Enqueue(points[i]);
                target = points[0];
            }

            // Recovery for a walk that stopped making progress: jump to the end of the route so the
            // normal arrival logic (queue, bench or exit) runs on the next tick.
            public int RouteCount => route.Count;
            private const float WaypointReach = 0.3f;

            public void SnapToRouteEnd()
            {
                Vector3 end = target;
                while (route.Count > 0) end = route.Dequeue();
                target = end;
                body.transform.position = end;
                progressPoint = end;
                stuckSeconds = 0f;
            }

            public void PlaceAt(Vector3 point)
            {
                route.Clear();
                target = point;
                body.transform.position = point;
                body.transform.localScale = baseScale;
            }

            public void AssignToStation(StationController assigned)
            {
                station = assigned;
                phase = CustomerPhase.ToStation;
                RouteToStation(this, assigned.position + new Vector3(0f, 0.12f, -1.1f));
            }

            public bool TryMarkPaid()
            {
                if (paid) return false;
                paid = true;
                return true;
            }

            public void CompleteRepair()
            {
                carriedItem.SetParent(body.transform, false);
                HoldItem(carriedItem, itemKind);
                SetItemScreen(carriedItem, true);
                itemStatus.sharedMaterial = MaterialFor(new Color(0.30f, 0.87f, 0.54f));
                SetBrokenSmoke(carriedItem, false);
                phase = CustomerPhase.Leaving;
                RouteOut(this);
            }

            // True means the customer has reached the exit and can be removed.
            public bool Tick(float dt, GameSave save, float repairTurbo, bool waitAtWaypoint)
            {
                age += dt;
                if (phase == CustomerPhase.Arriving && entryDoor >= 0 && !TownDoors[entryDoor].covered && age <= 0.65f + dt)
                    body.transform.localScale = baseScale * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.65f));
                if (phase == CustomerPhase.Leaving && exitDoor >= 0 && !TownDoors[exitDoor].covered && route.Count == 0)
                    body.transform.localScale = baseScale * Mathf.Clamp01(Flat(body.transform.position, target));
                if (phase != CustomerPhase.Arriving && phase != CustomerPhase.Queued &&
                    phase != CustomerPhase.ToStation && phase != CustomerPhase.Leaving) return false;

                Vector3 direction = target - body.transform.position;
                direction.y = 0f;
                float distance = direction.magnitude;
                // Waypoints on the way and the exit are shared by several shops; the crowd push keeps two
                // walkers a little apart there, so they count as reached from a short distance. Only the
                // final queue slot and the bench need to be hit exactly.
                if (distance <= WaypointReach && route.Count > 0)
                {
                    target = route.Dequeue();
                    direction = target - body.transform.position;
                    direction.y = 0f;
                    distance = direction.magnitude;
                }
                if (distance > (route.Count == 0 && phase == CustomerPhase.Leaving ? WaypointReach : 0.04f))
                {
                    if (waitAtWaypoint)
                    {
                        SetAnimation(animator, "Idle");
                        leftLeg.localRotation = Quaternion.identity;
                        rightLeg.localRotation = Quaternion.identity;
                        leftArm.localRotation = Quaternion.identity;
                        return false;
                    }
                    SetAnimation(animator, "Walk");
                    Vector3 move = direction.normalized * Mathf.Min(distance, MoveSpeed * dt * (greeted && phase != CustomerPhase.Leaving ? 1.3f : 1f));
                    body.transform.position += move;
                    body.transform.rotation = Quaternion.Slerp(body.transform.rotation, Quaternion.LookRotation(direction), Mathf.Min(1f, dt * 8f));
                    float swing = Mathf.Sin(age * 11f) * 22f;
                    leftLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
                    rightLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                    leftArm.localRotation = Quaternion.Euler(-swing * 0.5f, 0f, 0f);
                    return false;
                }

                SetAnimation(animator, "Idle");
                leftLeg.localRotation = Quaternion.identity;
                rightLeg.localRotation = Quaternion.identity;
                leftArm.localRotation = Quaternion.identity;
                if (phase == CustomerPhase.Arriving) phase = CustomerPhase.Queued;
                else if (phase == CustomerPhase.ToStation) BeginRepair(save, repairTurbo);
                else if (phase == CustomerPhase.Leaving) return true;
                return false;
            }

            private void BeginRepair(GameSave save, float repairTurbo)
            {
                phase = CustomerPhase.Repairing;
                int workerIndex = shop.stations.IndexOf(station);
                int skill = workerIndex >= 0 && workerIndex < MaxStations ? shop.state.workerSkills[workerIndex] : 0;
                float renovationSpeed = shop.index == 0 ? BuildingInvestment.RepairFactor(save.applianceRenovation) : 1f;
                station.total = repairSeconds / (EconomyRules.RepairSpeedFactor(shop.state, skill) * renovationSpeed * repairTurbo);
                station.remaining = station.total;
                station.activePromptUntil = Time.time + 2.8f;
                station.followUpTapped = false;
                station.activePromptShown = false;
                station.activeBoosted = false;
                station.activeTip = false;
                station.activeTipTier = 0;
                carriedItem.SetParent(station.itemAnchor, false);
                PlaceOnBench(carriedItem, itemKind);
                station.progressTrack.SetActive(true);
            }
        }
    }
}
