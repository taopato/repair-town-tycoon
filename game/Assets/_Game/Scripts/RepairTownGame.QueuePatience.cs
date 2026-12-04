using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private RectTransform patienceBadge;
        private Image patienceArc;
        private Text patienceSecondsText;

        private static float PatienceSeconds(ShopRuntime shop) => 60f + 12f * shop.state.queueLevel;

        private void BuildQueuePatience()
        {
            patienceBadge = UiPart("Queue patience", safeRoot, Vector2.zero, new Vector2(62, 62), DiscSprite(), Navy);
            patienceBadge.GetComponent<Image>().raycastTarget = false;
            RectTransform ring = UiPart("Patience remaining", patienceBadge, Vector2.zero, new Vector2(57, 57), RingSprite(), Teal);
            patienceArc = ring.GetComponent<Image>();
            patienceArc.raycastTarget = false;
            patienceArc.type = Image.Type.Filled;
            patienceArc.fillMethod = Image.FillMethod.Radial360;
            patienceSecondsText = UiText("Patience seconds", patienceBadge, Vector2.zero, new Vector2(45, 45), 25, Color.white);
            patienceBadge.gameObject.SetActive(false);
        }

        private void TickQueuePatience()
        {
            if (patienceBadge == null) return;
            ShopRuntime shop = shops[selectedShop];
            CustomerAgent waiting = null;
            if (cameraController.ZoomedIn && selectedResaleStore < 0 && !AnyPanelOpen())
            {
                foreach (CustomerAgent customer in shop.queue)
                {
                    if (customer.phase != CustomerPhase.Queued || customer == urgentCustomer) continue;
                    if (waiting == null || customer.queuedSeconds > waiting.queuedSeconds) waiting = customer;
                }
            }
            if (waiting == null) { patienceBadge.gameObject.SetActive(false); return; }

            Vector3 screen = gameCamera.WorldToScreenPoint(waiting.body.transform.position + Vector3.up * 2.05f);
            if (screen.z <= 0 || !Screen.safeArea.Contains(screen))
            {
                patienceBadge.gameObject.SetActive(false);
                return;
            }

            patienceBadge.gameObject.SetActive(true);
            patienceBadge.position = new Vector3(screen.x, screen.y, patienceBadge.position.z);
            float remaining = Mathf.Max(0f, PatienceSeconds(shop) - waiting.queuedSeconds);
            float fraction = remaining / PatienceSeconds(shop);
            patienceArc.fillAmount = fraction;
            patienceArc.color = fraction > 0.5f ? Teal : fraction > 0.22f ? Gold : Coral;
            patienceSecondsText.text = Mathf.CeilToInt(remaining).ToString();
        }
    }
}
