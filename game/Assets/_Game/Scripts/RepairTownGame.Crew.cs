using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Extra crew (workers beyond the benches) walk the shop aisle and work beside whichever bench is busy;
    // every worker has a name the player can change.
    public sealed partial class RepairTownGame
    {
        private static readonly string[] DefaultWorkerNames =
        {
            "Ahmet", "Elif", "Mehmet", "Zeynep", "Mustafa", "Ayşe", "Emre", "Fatma", "Burak", "Selin",
            "Can", "Deniz", "Kerem", "Ece", "Murat", "Derya", "Hakan", "Gizem", "Ali", "Merve"
        };
        private readonly List<int> busyBenches = new List<int>();
        private InputField workerNameInput;

        private sealed class HelperAgent
        {
            public GameObject body;
            public Animator animator;
            public Vector3 home;
            // -1: at (or walking to) home; >= 0: helping that bench.
            public int station = -1;
            public readonly Queue<Vector3> route = new Queue<Vector3>();
            public Vector3 target;
            public Vector3 faceTowards;
            public bool moving;
        }

        private void UpdateHelpers(ShopRuntime shop, float dt)
        {
            if (shop.helpers == null || !shop.state.unlocked) return;
            busyBenches.Clear();
            for (int i = 0; i < shop.state.stations && i < shop.stations.Count; i++)
            {
                CustomerAgent customer = shop.stations[i].customer;
                if (customer != null && customer.phase == CustomerPhase.Repairing) busyBenches.Add(i);
            }
            for (int h = 0; h < shop.helpers.Length; h++)
            {
                HelperAgent helper = shop.helpers[h];
                if (helper == null || !helper.body.activeInHierarchy) continue;
                int wanted = h < busyBenches.Count ? busyBenches[h] : -1;
                if (wanted != helper.station) PlanHelper(shop, helper, h, wanted);
                StepHelper(helper, dt);
            }
        }

        // Benches are sorted, so helper 0 takes the lower bench; the chosen sides never put two helpers in one gap.
        private static void PlanHelper(ShopRuntime shop, HelperAgent helper, int helperIndex, int station)
        {
            helper.station = station;
            Vector3 position = helper.body.transform.position;
            float aisleZ = shop.center.z + AisleOffset;
            Vector3 destination;
            if (station >= 0)
            {
                Vector3 bench = shop.stations[station].position;
                float side = station == 0 ? 1f : station == 2 ? -1f : (helperIndex == 0 ? -1f : 1f);
                destination = new Vector3(bench.x + side * 1.35f, position.y, bench.z);
                helper.faceTowards = new Vector3(bench.x, position.y, bench.z);
            }
            else
            {
                destination = helper.home;
                helper.faceTowards = DoorPoint(shop);
            }
            helper.route.Clear();
            if (Mathf.Abs(position.z - aisleZ) > 0.15f) helper.route.Enqueue(new Vector3(position.x, position.y, aisleZ));
            helper.route.Enqueue(new Vector3(destination.x, position.y, aisleZ));
            helper.route.Enqueue(destination);
            helper.target = helper.route.Dequeue();
            helper.moving = true;
        }

        private static void StepHelper(HelperAgent helper, float dt)
        {
            // SetAnimation restarts a finished clip, so calling it every frame keeps the work loop going.
            if (!helper.moving) { SetAnimation(helper.animator, helper.station >= 0 ? "Repair" : "Idle"); return; }
            Transform body = helper.body.transform;
            Vector3 direction = helper.target - body.position;
            direction.y = 0f;
            float distance = direction.magnitude;
            if (distance <= 0.04f)
            {
                if (helper.route.Count > 0) { helper.target = helper.route.Dequeue(); return; }
                helper.moving = false;
                Vector3 look = helper.faceTowards - body.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.001f) body.rotation = Quaternion.LookRotation(look);
                SetAnimation(helper.animator, helper.station >= 0 ? "Repair" : "Idle");
                return;
            }
            SetAnimation(helper.animator, "Walk");
            body.position += direction.normalized * Mathf.Min(distance, MoveSpeed * 0.9f * dt);
            body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(direction), Mathf.Min(1f, dt * 10f));
        }

        private string WorkerName(int shopIndex, int worker)
        {
            int index = shopIndex * MaxWorkers + worker;
            if (index < save.workerNames.Count && !string.IsNullOrEmpty(save.workerNames[index])) return save.workerNames[index];
            return DefaultWorkerNames[index % DefaultWorkerNames.Length];
        }

        private void RenameSelectedWorker(string value)
        {
            int index = selectedShop * MaxWorkers + selectedWorker;
            while (save.workerNames.Count <= index) save.workerNames.Add("");
            save.workerNames[index] = SanitizeName(value);
            Save();
            RefreshAll();
        }

        private void AddWorkerNameInput(Transform card)
        {
            workerNameInput = MakeNameInput("Worker name", new Vector2(0f, 200f), card);
            workerNameInput.onEndEdit.RemoveAllListeners();
            workerNameInput.onEndEdit.AddListener(RenameSelectedWorker);
        }
    }
}
