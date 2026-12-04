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
        }

        private float funnelSeconds;
        private float funnelRetryAt;
        private int funnelSentMinute = -1;
        private string funnelRun, funnelEndpoint;
        private bool funnelSending, funnelPaused, funnelTestMode;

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
            tutorial = save.guideDone ? 10 : Mathf.Clamp(save.tutorialStep, 0, 9),
            firstBench = save.firstBenchPlaySeconds >= 0,
            firstShift = save.shiftResultStars > 0
        };

        private IEnumerator RunFunnelTest()
        {
            funnelRun = Guid.NewGuid().ToString("N");
            funnelPaused = true;
            TickFirstSessionFunnel(20f);
            save.firstBenchPlaySeconds = -1;
            save.tutorialStep = 3;
            save.guideDone = false;
            FunnelSample started = FirstSessionSample(0);
            save.firstBenchPlaySeconds = 18;
            save.shiftResultStars = 2;
            save.guideDone = true;
            FunnelSample completed = FirstSessionSample(10);
            string payload = JsonUtility.ToJson(completed);
            bool passed = funnelSeconds == 0f && started.tutorial == 3 && !started.firstBench
                && completed.tutorial == 10 && completed.firstBench && completed.firstShift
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
