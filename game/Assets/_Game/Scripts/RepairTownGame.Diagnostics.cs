using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace RepairTown
{
    // Boot breadcrumbs and crash reports. Every optional start-up step records its name before it runs; if the
    // previous session died during start-up, the report (step, last error, recent log lines, device) is sent to
    // the game's server, and a step that crashed twice on this build is skipped ("safe mode") so the game opens.
    // An exception inside a step is caught and logged, so one broken system no longer stops the whole start-up.
    public sealed partial class RepairTownGame
    {
        private const string BootStepKey = "rt_boot_step";
        private const string BootBuildKey = "rt_boot_build";
        private const string LogTailKey = "rt_log_tail";
        private const string CrashCountPrefix = "rt_boot_crash_";
        private static readonly List<string> logTail = new List<string>();
        private static bool tailHooked;
        private static float nextTailSave;
        private readonly HashSet<string> skippedSteps = new HashSet<string>();
        private string crashedStep;

        // Before the world is built: read what the last session left behind and decide what to skip.
        private void BeginBootDiagnostics()
        {
            if (!tailHooked) { tailHooked = true; Application.logMessageReceived += RememberLogLine; }
            string build = Application.version + "/" + Application.buildGUID;
            if (PlayerPrefs.GetString(BootBuildKey, "") != build)
            {
                // A new build gets a clean slate.
                foreach (string step in BootSteps) PlayerPrefs.DeleteKey(CrashCountPrefix + step);
                PlayerPrefs.SetString(BootBuildKey, build);
            }
            bool crashed = PlayerPrefs.GetInt(SessionOpenKey, 0) == 1;
            string lastStep = PlayerPrefs.GetString(BootStepKey, "done");
            if (crashed)
            {
                crashedStep = lastStep;
                if (lastStep != "done" && lastStep != "play")
                    PlayerPrefs.SetInt(CrashCountPrefix + lastStep, PlayerPrefs.GetInt(CrashCountPrefix + lastStep, 0) + 1);
                SendCrashReport(lastStep, PlayerPrefs.GetString(LastErrorKey, ""), PlayerPrefs.GetString(LogTailKey, ""));
            }
            foreach (string step in BootSteps)
                if (PlayerPrefs.GetInt(CrashCountPrefix + step, 0) >= 2) { skippedSteps.Add(step); Debug.LogWarning("[Güvenli mod] " + step + " atlandı (bu sürümde iki kez çöktü)"); }
            PlayerPrefs.Save();
        }

        private static readonly string[] BootSteps =
        {
            "city", "district", "nightSigns", "farScenery", "walkers", "traffic", "visitors", "sky", "weather", "seasons",
            "ambience", "weatherVeil", "occlusion", "photo", "rate", "shop", "friends", "sideGames", "guide", "menuIcon", "construction", "language", "tills", "hourglass", "resale", "manager", "restyle", "packs", "arcade", "screwRush", "wireConnect", "loginCalendar", "dial", "chestBadge"
        };

        // Runs one optional start-up step: recorded, skipped in safe mode, and an exception does not stop start-up.
        private void BootStep(string name, Action step)
        {
            if (skippedSteps.Contains(name)) return;
            PlayerPrefs.SetString(BootStepKey, name);
            PlayerPrefs.Save();
            try { step(); }
            catch (Exception error) { Debug.LogError("[Açılış] " + name + " adımı hata verdi: " + error.Message); }
        }

        // Marks a core section that cannot be skipped, so a crash there is not blamed on the step before it.
        private static void BootMark(string name)
        {
            PlayerPrefs.SetString(BootStepKey, name);
            PlayerPrefs.Save();
        }

        private void FinishBoot()
        {
            BootMark("core:firstFrames");
            StartCoroutine(MarkPlayingSoon());
            SaveLogTail();
            Debug.Log("[Açılış] Tamamlandı" + (skippedSteps.Count > 0 ? " (güvenli mod: " + string.Join(", ", skippedSteps) + ")" : ""));
        }

        private static IEnumerator MarkPlayingSoon()
        {
            yield return new WaitForSecondsRealtime(5f);
            BootMark("play");
        }

        private static float nextErrorTailSave;

        private static void RememberLogLine(string condition, string stackTrace, LogType type)
        {
            bool tagged = condition != null && condition.StartsWith("[");
            if (!tagged && type == LogType.Log) return;
            string line = (type == LogType.Log ? "" : type + ": ") + (condition ?? "");
            if (line.Length > 110) line = line.Substring(0, 110);
            lock (logTail)
            {
                logTail.Add(line);
                if (logTail.Count > 24) logTail.RemoveAt(0);
            }
            bool error = type == LogType.Exception || type == LogType.Error;
            if (error && Time.realtimeSinceStartup < nextErrorTailSave) return;
            if (error) nextErrorTailSave = Time.realtimeSinceStartup + 1f;
            if (error || Time.realtimeSinceStartup >= nextTailSave) SaveLogTail();
        }

        private static void SaveLogTail()
        {
            nextTailSave = Time.realtimeSinceStartup + 5f;
            string joined;
            lock (logTail) joined = string.Join("\n", logTail);
            PlayerPrefs.SetString(LogTailKey, joined);
            PlayerPrefs.Save();
        }

        // Sent to the same server as the friends feature (Resources/FriendServer.txt); nothing personal is included.
        private void SendCrashReport(string step, string lastError, string tail)
        {
            TextAsset config = Resources.Load<TextAsset>("FriendServer");
            string baseUrl = config != null ? config.text.Trim() : "";
            if (!baseUrl.StartsWith("https://")) return;
            StringBuilder json = new StringBuilder(3500);
            json.Append("{\"build\":").Append(Quote(Application.version + "/" + Application.buildGUID));
            json.Append(",\"device\":").Append(Quote(SystemInfo.deviceModel));
            json.Append(",\"os\":").Append(Quote(SystemInfo.operatingSystem));
            json.Append(",\"memoryMb\":").Append(SystemInfo.systemMemorySize);
            json.Append(",\"step\":").Append(Quote(step));
            json.Append(",\"error\":").Append(Quote(Clip(lastError, 400)));
            json.Append(",\"tail\":").Append(Quote(Clip(tail, 1400))).Append('}');
            StartCoroutine(PostCrashReport(baseUrl.TrimEnd('/') + "/v1/diag", json.ToString()));
        }

        private static IEnumerator PostCrashReport(string url, string body)
        {
            using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 8;
                yield return request.SendWebRequest();
                Debug.Log("[Çökme] Rapor " + (request.result == UnityWebRequest.Result.Success ? "gönderildi" : "gönderilemedi: " + request.error));
            }
        }

        private static string Clip(string text, int max) { return string.IsNullOrEmpty(text) ? "" : text.Length > max ? text.Substring(text.Length - max) : text; }

        private static string Quote(string text)
        {
            StringBuilder s = new StringBuilder("\"");
            foreach (char c in text ?? "")
            {
                if (c == '"' || c == '\\') s.Append('\\').Append(c);
                else if (c == '\n') s.Append("\\n");
                else if (c < 32) s.Append(' ');
                else s.Append(c);
            }
            return s.Append('"').ToString();
        }
    }
}
