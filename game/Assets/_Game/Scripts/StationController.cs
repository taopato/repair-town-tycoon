using UnityEngine;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private sealed class StationController
        {
            public Vector3 position;
            public GameObject workerBody;
            public Transform workerArm;
            public Animator workerAnimator;
            public Transform itemAnchor;
            public Vector3 anchorRest;
            public GameObject progressTrack;
            public Transform progressFill;
            public GameObject repairEffect;
            public GameObject[] coinBurst;
            public Renderer[] repairSparks;
            public bool effectSuccess;
            public float successUntil;
            public CustomerAgent customer;
            public float remaining;
            public float total;
            public float activePromptUntil;
            public bool activePromptShown;
            public bool followUpTapped;
            public bool activeBoosted;
            public bool activeTip;
            public int activeTipTier;

            public bool TryAssign(CustomerAgent next)
            {
                if (customer != null || next == null || next.station != null) return false;
                customer = next;
                next.AssignToStation(this);
                return true;
            }

            public void UpdateVisuals(float dt, out bool repairing, out bool successVisible)
            {
                repairing = customer != null && customer.phase == CustomerPhase.Repairing;
                if (workerArm != null)
                    workerArm.localRotation = repairing ? Quaternion.Euler(Mathf.Sin(Time.time * 9f) * 30f, 0f, 0f) : Quaternion.identity;
                SetAnimation(workerAnimator, repairing ? "Repair" : "Idle");
                if (itemAnchor != null)
                {
                    // The item on the bench hops and turns a little while it is being fixed.
                    float t = Time.time;
                    itemAnchor.localPosition = repairing ? anchorRest + new Vector3(0f, 0.05f * Mathf.Abs(Mathf.Sin(t * 5f)), 0f) : anchorRest;
                    itemAnchor.localRotation = repairing ? Quaternion.Euler(0f, Mathf.Sin(t * 1.6f) * 18f, Mathf.Sin(t * 9f) * 3f) : Quaternion.identity;
                }
                bool visibleEffect = repairing || Time.time < successUntil;
                successVisible = !repairing && visibleEffect;
                float goldProgress = 1f - (successUntil - Time.time) / 1.15f;
                for (int gold = 0; gold < coinBurst.Length; gold++)
                {
                    bool showGold = effectSuccess && goldProgress >= 0f && goldProgress < 1f;
                    coinBurst[gold].SetActive(showGold);
                    if (!showGold) continue;
                    float angle = gold * Mathf.PI * 2f / coinBurst.Length;
                    coinBurst[gold].transform.position = position + new Vector3(Mathf.Cos(angle) * goldProgress * 0.9f,
                        1.3f + 1.8f * goldProgress - 1.6f * goldProgress * goldProgress, Mathf.Sin(angle) * goldProgress * 0.7f);
                }
                if (repairEffect.activeSelf != visibleEffect) repairEffect.SetActive(visibleEffect);
                if (!visibleEffect) return;
                if (repairing && effectSuccess)
                {
                    foreach (Renderer spark in repairSparks) spark.sharedMaterial = MaterialFor(new Color(1f, 0.73f, 0.25f));
                    effectSuccess = false;
                }
                repairEffect.transform.Rotate(0f, dt * 240f, 0f);
                repairEffect.transform.localScale = Vector3.one * (0.92f + 0.12f * Mathf.Sin(Time.time * 11f));
            }

            public bool AdvanceRepair(float dt)
            {
                if (customer == null || customer.phase != CustomerPhase.Repairing) return false;
                remaining -= dt;
                float progress = Mathf.Clamp01(1f - remaining / total);
                progressFill.localScale = new Vector3(Mathf.Max(0.08f, 1.32f * progress), 0.09f, 0.16f);
                progressFill.localPosition = position + new Vector3(-0.66f + 0.66f * progress, 1.56f, -0.02f);
                return remaining <= 0f;
            }

            public void FinishRepair(CustomerAgent finished)
            {
                if (customer != finished) throw new System.InvalidOperationException("Station customer changed during repair");
                foreach (Renderer spark in repairSparks) spark.sharedMaterial = MaterialFor(new Color(0.30f, 0.87f, 0.54f));
                effectSuccess = true;
                successUntil = Time.time + 1.15f;
                progressTrack.SetActive(false);
                progressFill.GetComponent<Renderer>().sharedMaterial = MaterialFor(Teal);
                activePromptUntil = 0f;
                activePromptShown = false;
                followUpTapped = false;
                activeBoosted = false;
                activeTip = false;
                activeTipTier = 0;
                customer = null;
            }
        }
    }
}
