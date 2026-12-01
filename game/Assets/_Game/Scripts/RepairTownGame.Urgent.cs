using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private CustomerAgent urgentCustomer;
        private GameObject urgentClock;
        private TextMesh urgentNumber;
        private Transform urgentNeedle;
        private float urgentUntil;
        private float nextUrgentAt;

        private void TickUrgent()
        {
            if (nextUrgentAt <= 0f) nextUrgentAt = Time.time + UrgentRules.NextDelay(Random.value);
            if (urgentCustomer == null)
            {
                if (Time.time < nextUrgentAt || ustaShop < 0 || AnyPanelOpen()) return;
                CustomerAgent candidate = null;
                foreach (CustomerAgent queued in shops[ustaShop].queue)
                    if (queued.phase == CustomerPhase.Queued) candidate = queued;
                if (candidate == null) { nextUrgentAt = Time.time + 5f; return; }
                BeginUrgent(candidate);
                return;
            }
            if (urgentCustomer.phase != CustomerPhase.Queued || urgentCustomer.body == null || !urgentCustomer.body.activeSelf)
            {
                EndUrgent();
                return;
            }
            if (AnyPanelOpen()) urgentUntil += Time.deltaTime;
            float remaining = urgentUntil - Time.time;
            if (urgentClock != null)
            {
                Vector3 at = urgentCustomer.body.transform.position + new Vector3(0f, 2.8f + 0.10f * Mathf.Sin(Time.time * 6f), 0f);
                urgentClock.transform.position = at;
                if (Camera.main != null) urgentClock.transform.rotation = Quaternion.LookRotation(Camera.main.transform.position - at);
                if (urgentNumber != null) urgentNumber.text = Mathf.CeilToInt(Mathf.Max(0f, remaining)).ToString();
                if (urgentNeedle != null) urgentNeedle.localRotation = Quaternion.Euler(0f, 0f, -360f * Mathf.Clamp01(remaining / UrgentRules.RescueSeconds));
            }
            if (UrgentRules.CanRescue(remaining, ustaShop == urgentCustomer.shop.index ? Flat(ustaPosition, urgentCustomer.body.transform.position) : float.MaxValue))
            {
                RescueUrgent();
                return;
            }
            if (remaining <= 0f) MissUrgent();
        }

        private void BeginUrgent(CustomerAgent customer)
        {
            urgentCustomer = customer;
            urgentUntil = Time.time + UrgentRules.RescueSeconds;
            nextUrgentAt = urgentUntil + UrgentRules.NextDelay(Random.value);
            urgentClock = GuideModel("UrgentClockRim", customer.body.transform, customer.body.transform.position + Vector3.up * 2.8f, new Color(0.13f, 0.21f, 0.30f));
            if (urgentClock == null) return;
            GameObject face = GuideModel("UrgentClockFace", urgentClock.transform, urgentClock.transform.position, new Color(1f, 0.84f, 0.28f));
            if (face != null) face.transform.localPosition = new Vector3(0f, 0f, 0.12f);
            GameObject needle = GuideModel("UrgentClockNeedle", urgentClock.transform, urgentClock.transform.position, new Color(0.88f, 0.25f, 0.20f));
            if (needle != null) { needle.transform.localPosition = new Vector3(0f, 0f, 0.18f); urgentNeedle = needle.transform; }
            GameObject textObject = new GameObject("Urgent seconds", typeof(TextMesh));
            textObject.transform.SetParent(urgentClock.transform, false);
            textObject.transform.localPosition = new Vector3(0f, -0.07f, 0.22f);
            textObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            urgentNumber = textObject.GetComponent<TextMesh>();
            urgentNumber.font = headlineFont;
            urgentNumber.fontSize = 64;
            urgentNumber.characterSize = 0.10f;
            urgentNumber.anchor = TextAnchor.MiddleCenter;
            urgentNumber.alignment = TextAlignment.Center;
            urgentNumber.color = Color.white;
            if (headlineFont != null) textObject.GetComponent<MeshRenderer>().sharedMaterial = headlineFont.material;
            OutlinedText.Add(urgentNumber, new Color(0.16f, 0.21f, 0.28f), 0.07f);
        }

        private void RescueUrgent()
        {
            CustomerAgent customer = urgentCustomer;
            ShopRuntime shop = customer.shop;
            customer.reward = UrgentRules.RescueReward(customer.reward);
            customer.urgentSaved = true;
            Queue<CustomerAgent> reordered = new Queue<CustomerAgent>();
            reordered.Enqueue(customer);
            foreach (CustomerAgent waiting in shop.queue) if (waiting != customer) reordered.Enqueue(waiting);
            shop.queue.Clear();
            foreach (CustomerAgent waiting in reordered) shop.queue.Enqueue(waiting);
            int slot = 0;
            foreach (CustomerAgent waiting in shop.queue) RouteToQueue(waiting, shop.queuePoints[slot++]);
            EmoteBubble.Show(customer.body, "emote_heart", 2f);
            Notice(save.language == "tr" ? "Acil müşteriye yetiştin! Ödül 2 kat" : "Urgent customer rescued! Double reward");
            PlaySound(rewardSound);
            Haptics.Success();
            EndUrgent();
        }

        private void MissUrgent()
        {
            CustomerAgent customer = urgentCustomer;
            ShopRuntime shop = customer.shop;
            Queue<CustomerAgent> remaining = new Queue<CustomerAgent>();
            foreach (CustomerAgent waiting in shop.queue) if (waiting != customer) remaining.Enqueue(waiting);
            shop.queue.Clear();
            int slot = 0;
            foreach (CustomerAgent waiting in remaining) { shop.queue.Enqueue(waiting); RouteToQueue(waiting, shop.queuePoints[slot++]); }
            customer.phase = CustomerPhase.Leaving;
            RouteOut(customer);
            EmoteBubble.Show(customer.body, "urgent_angry", 1.5f);
            EndUrgent();
        }

        private void EndUrgent()
        {
            if (urgentClock != null) Destroy(urgentClock);
            urgentClock = null;
            urgentNeedle = null;
            urgentNumber = null;
            urgentCustomer = null;
            nextUrgentAt = Mathf.Max(nextUrgentAt, Time.time + UrgentRules.NextDelay(Random.value));
        }
    }
}
