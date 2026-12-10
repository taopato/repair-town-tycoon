using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        [Serializable]
        private sealed class FunnelSample
        {
            public string run;
            public int minute;
            public int tutorial;
            public bool firstBench;
            public bool firstShift;
            // Play second at which each opening next step was completed (-1: not yet). The server ignores it for now.
            public int[] stepDoneAt;
        }

        private const int OpeningStepCount = 10;
        private float funnelSeconds;
        private float funnelRetryAt;
        private int funnelSentMinute = -1;
        private string funnelRun, funnelEndpoint;
        private bool funnelSending, funnelPaused, funnelTestMode, ftueTestMode;
        private readonly int[] stepDoneAt = { -1, -1, -1, -1, -1, -1, -1, -1, -1, -1 };
        private int stepShownIndex = -1;

        // next_step_shown / next_step_done: called whenever the card shows a new step.
        private void RecordNextStep(NextStep step)
        {
            int index = NextStepRules.Index(save);
            if (index == stepShownIndex) return;
            int seconds = (int)Math.Min(int.MaxValue, save.playSeconds);
            if (stepShownIndex >= 0)
                for (int done = stepShownIndex; done < Math.Min(index, OpeningStepCount); done++)
                {
                    if (stepDoneAt[done] >= 0) continue;
                    stepDoneAt[done] = seconds;
                    Debug.Log("[Adım] next_step_done index=" + done + " seconds=" + seconds);
                }
            stepShownIndex = index;
            Debug.Log("[Adım] next_step_shown index=" + index + " kind=" + step.kind + " seconds=" + seconds);
        }

        private void BeginFirstSessionFunnel()
        {
            if (!Application.isMobilePlatform || save.firstOpenDay > 0 || save.playSeconds > 0) return;
            TextAsset settings = Resources.Load<TextAsset>("FriendServer");
            string server = settings == null ? "" : settings.text.Trim().TrimEnd('/');
            if (!Uri.TryCreate(server, UriKind.Absolute, out Uri address) || address.Scheme != Uri.UriSchemeHttps) return;
            funnelEndpoint = server + "/v1/funnel";
            funnelRun = Guid.NewGuid().ToString("N");
        }

        private void TickFirstSessionFunnel(float dt)
        {
            if (funnelRun == null || funnelPaused) return;
            funnelSeconds = Mathf.Min(600f, funnelSeconds + dt);
            int minute = Mathf.FloorToInt(funnelSeconds / 60f);
            if (funnelSending || minute <= funnelSentMinute || Time.realtimeSinceStartup < funnelRetryAt) return;
            StartCoroutine(SendFirstSessionSample(FirstSessionSample(minute)));
        }

        private FunnelSample FirstSessionSample(int minute) => new FunnelSample
        {
            run = funnelRun,
            minute = minute,
            // The server's "tutorial" field (0-10) now carries the next-step chain position.
            tutorial = Mathf.Clamp(NextStepRules.Index(save), 0, OpeningStepCount),
            firstBench = save.firstBenchPlaySeconds >= 0,
            firstShift = save.shiftResultStars > 0,
            stepDoneAt = (int[])stepDoneAt.Clone()
        };

        private IEnumerator RunFunnelTest()
        {
            funnelRun = Guid.NewGuid().ToString("N");
            funnelPaused = true;
            TickFirstSessionFunnel(20f);
            save.firstBenchPlaySeconds = -1;
            save.applianceJobs = 3;
            save.appliances.stations = 2;
            save.appliances.speedLevel = 1;
            FunnelSample started = FirstSessionSample(0);
            save.firstBenchPlaySeconds = 18;
            save.shiftResultStars = 2;
            save.appliances.masteryLevel = 1;
            save.appliances.queueLevel = 1;
            FunnelSample completed = FirstSessionSample(10);
            string payload = JsonUtility.ToJson(completed);
            bool passed = funnelSeconds == 0f && started.tutorial == 3 && !started.firstBench
                && completed.tutorial == 5 && completed.firstBench && completed.firstShift
                && completed.stepDoneAt.Length == OpeningStepCount && payload.Contains("\"stepDoneAt\"")
                && payload.Contains("\"run\"") && !payload.Contains("name") && !payload.Contains("token");
            string folder = System.IO.Path.Combine(Environment.CurrentDirectory, "Artifacts", "Screenshots");
            System.IO.Directory.CreateDirectory(folder);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = gameCamera;
            canvas.planeDistance = 1f;
            yield return new WaitForEndOfFrame();
            passed &= CaptureFrame(System.IO.Path.Combine(folder, "v37-funnel-check.png"));
            Debug.Log((passed ? "PASS" : "FAIL") + " funnel-test: pause, milestone shape and portrait frame");
            Application.Quit(passed ? 0 : 1);
        }

        // --ftue-test: a fresh save played at real speed for five minutes. Once a second the bot reads the next-step
        // card and presses its button when the step is affordable; it never taps benches or opens other menus.
        private IEnumerator RunFtueTest()
        {
            const float Duration = 300f;
            yield return null;
            Time.timeScale = 1f;
            SeedOpeningQueue();
            cameraController.ZoomToShop(shops[0].center);
            cameraController.Snap();
            float startedAt = Time.realtimeSinceStartup, lastDone = 0f, longestGap = 0f;
            float firstUpgrade = -1f, secondShop = -1f, secondShopOpen = -1f;
            int done = 0, presses = 0;
            long lastSignature = FtueProgressSignature();
            var table = new StringBuilder();
            NextStep previous = CurrentNextStep();
            while (true)
            {
                yield return new WaitForSecondsRealtime(1f);
                float elapsed = Time.realtimeSinceStartup - startedAt;
                save.playSeconds = (long)elapsed;
                if (elapsed >= Duration) break;
                if (moveCityPanel != null && moveCityPanel.activeSelf) moveCityPanel.SetActive(false);
                UpdateStepCard();
                NextStep current = CurrentNextStep(), bought = previous;
                if (current.kind != StepKind.WaitRepairs && current.kind != StepKind.MoveCity
                    && nextStepAction.gameObject.activeInHierarchy && nextStepAction.interactable)
                {
                    bought = current;
                    nextStepAction.onClick.Invoke();
                    presses++;
                    current = CurrentNextStep();
                }
                long signature = FtueProgressSignature();
                if (signature > lastSignature)
                {
                    lastSignature = signature;
                    done++;
                    float gap = elapsed - lastDone;
                    longestGap = Mathf.Max(longestGap, gap);
                    lastDone = elapsed;
                    if (firstUpgrade < 0f && bought.kind != StepKind.WaitRepairs) firstUpgrade = elapsed;
                    if (secondShop < 0f && bought.kind == StepKind.OpenShop && bought.shop == 1) secondShop = elapsed;
                    table.Append("\n  ").Append(done).Append(". ").Append(bought.kind).Append(" shop=").Append(bought.shop)
                        .Append(" target=").Append(bought.target).Append(" cost=").Append(bought.cost)
                        .Append(" t=").Append(elapsed.ToString("F0")).Append("s gap=").Append(gap.ToString("F0")).Append('s');
                }
                if (secondShopOpen < 0f && save.phones.unlocked && !ShopUnderConstruction(1)) secondShopOpen = elapsed;
                previous = current;
            }
            float tail = Duration - lastDone;
            longestGap = Mathf.Max(longestGap, tail);
            bool passed = firstUpgrade >= 0f && firstUpgrade < 60f && secondShop >= 0f && secondShop < 300f
                && done >= 6 && longestGap <= 90f;
            Debug.Log("FTUE steps:" + table + "\n  waiting at end: " + previous.kind + " shop=" + previous.shop
                + " cost=" + previous.cost + " coins=" + save.coins + " for " + tail.ToString("F0") + "s"
                + " card=" + nextStepCard.gameObject.activeInHierarchy + " button=" + nextStepAction.interactable
                + " panel=" + AnyPanelOpen() + " customize=" + CustomizePanelOpen() + " guide=" + TutorialActive + " shift=" + ShiftRunning);
            string folder = System.IO.Path.Combine(Environment.CurrentDirectory, "Artifacts", "Screenshots");
            System.IO.Directory.CreateDirectory(folder);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = gameCamera;
            canvas.planeDistance = 1f;
            yield return new WaitForEndOfFrame();
            CaptureFrame(System.IO.Path.Combine(folder, "v43-b5-ftue-end.png"));
            Debug.Log((passed ? "PASS" : "FAIL") + " Unity first five minutes: firstUpgrade=" + firstUpgrade.ToString("F0")
                + "s secondShopBought=" + secondShop.ToString("F0") + "s secondShopOpen=" + secondShopOpen.ToString("F0")
                + "s steps=" + done + " longestGap=" + longestGap.ToString("F0") + "s presses=" + presses
                + " repairs=" + completedJobs + " coins=" + save.coins);
            Application.Quit(passed ? 0 : 1);
        }

        // Grows by one for every bench, speed, queue, refit, helper or shop the player has bought.
        private long FtueProgressSignature()
        {
            long sum = save.applianceJobs >= 3 ? 1 : 0;
            foreach (ShopSave shop in new[] { save.appliances, save.phones, save.computers, save.bicycles })
                sum += shop.stations + shop.speedLevel + shop.queueLevel + shop.masteryLevel + shop.workers + (shop.unlocked ? 1 : 0);
            return sum + (save.city.electronics.unlocked ? 1 : 0) + (save.city.furnishings.unlocked ? 1 : 0);
        }

        private IEnumerator SendFirstSessionSample(FunnelSample sample)
        {
            funnelSending = true;
            using (UnityWebRequest request = new UnityWebRequest(funnelEndpoint, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(sample)));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 8;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success) funnelSentMinute = sample.minute;
                else if (request.responseCode == 404 || request.responseCode == 403) funnelRun = null;
                else funnelRetryAt = Time.realtimeSinceStartup + 60f;
            }
            if (funnelSentMinute >= 10) funnelRun = null;
            funnelSending = false;
        }
    }
}
