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
            private bool paid;
            private float age;

            public void AssignToStation(StationController assigned)
            {
                station = assigned;
                phase = CustomerPhase.ToStation;
                target = assigned.position + new Vector3(0f, 0.12f, -1.1f);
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
                carriedItem.localPosition = new Vector3(0.4f, 1.05f, 0f);
                carriedItem.localRotation = Quaternion.identity;
                carriedItem.localScale = Vector3.one;
                itemStatus.sharedMaterial = MaterialFor(new Color(0.30f, 0.87f, 0.54f));
                phase = CustomerPhase.Leaving;
                target = ShopEntrance(shop.index);
            }

            // True means the customer has reached the exit and can be removed.
            public bool Tick(float dt, GameSave save)
            {
                age += dt;
                if (phase != CustomerPhase.Arriving && phase != CustomerPhase.Queued &&
                    phase != CustomerPhase.ToStation && phase != CustomerPhase.Leaving) return false;

                Vector3 direction = target - body.transform.position;
                direction.y = 0f;
                float distance = direction.magnitude;
                if (distance > 0.04f)
                {
                    SetAnimation(animator, "Walk");
                    Vector3 move = direction.normalized * Mathf.Min(distance, MoveSpeed * dt);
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
                else if (phase == CustomerPhase.ToStation) BeginRepair(save);
                else if (phase == CustomerPhase.Leaving) return true;
                return false;
            }

            private void BeginRepair(GameSave save)
            {
                phase = CustomerPhase.Repairing;
                int workerIndex = shop.stations.IndexOf(station);
                int skill = workerIndex >= 0 && workerIndex < MaxStations ? shop.state.workerSkills[workerIndex] : 0;
                float renovationSpeed = shop.index == 0 ? BuildingInvestment.RepairFactor(save.applianceRenovation) : 1f;
                int helpers = Mathf.Max(0, shop.state.workers - shop.state.stations);
                station.total = repairSeconds / ((1f + shop.state.speedLevel * 0.2f + skill * 0.12f + helpers * 0.08f) * renovationSpeed);
                station.remaining = station.total;
                carriedItem.SetParent(station.itemAnchor, false);
                carriedItem.localPosition = Vector3.zero;
                carriedItem.localRotation = Quaternion.identity;
                carriedItem.localScale = Vector3.one * 1.35f;
                station.progressTrack.SetActive(true);
            }
        }
    }
}
