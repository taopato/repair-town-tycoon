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
        private bool soakWithConstruction, soakBusHeavy;
        private bool autoIncomeTestMode;
        private long? startingGold, goldAtFiveMinutes;
        private DateTime soakClockOrigin;
        private float soakNextRefit = 60f, soakNextSample = 1f;
        private int soakNextShop, soakRefits, soakOpenings, soakStaffOnWalkway, soakDoorCrowdMax, soakRefitStaffOutside;
        private bool soakOpeningChecked;
        private readonly List<(Vector3 position, CustomerPhase phase, int shop)> soakStalls =
            new List<(Vector3 position, CustomerPhase phase, int shop)>();

        // Only construction fixtures run from simulated time. Saves and normal play keep UTC.
        private DateTime ConstructionUtcNow => soakWithConstruction
            ? soakClockOrigin.AddSeconds(queueSoakElapsed) : DateTime.UtcNow;

        private void ConfigureQueueSoak()
        {
            if (!queueSoakMode) return;
            string[] args = Environment.GetCommandLineArgs();
            soakWithConstruction = Array.IndexOf(args, "--build-during-soak") >= 0;
            soakBusHeavy = Array.IndexOf(args, "--bus-heavy") >= 0;
            soakClockOrigin = DateTime.UtcNow;
        }

        private void TickQueueSoak(float dt)
        {
            queueSoakElapsed += dt;
            if (autoIncomeTestMode)
            {
                if (!startingGold.HasValue) startingGold = save.coins;
                if (queueSoakElapsed >= 300f && !goldAtFiveMinutes.HasValue) goldAtFiveMinutes = save.coins;
                if (queueSoakElapsed >= 600f)
                {
                    bool incomePassed = goldAtFiveMinutes > startingGold && save.coins > goldAtFiveMinutes && completedJobs > 10;
                    Debug.Log((incomePassed ? "PASS" : "FAIL") + " Unity automatic income: start=" + startingGold + " goldAt300=" + goldAtFiveMinutes
                        + " goldAt600=" + save.coins + " repairIncome=" + completedJobIncome + " repairs=" + completedJobs);
                    Application.Quit(incomePassed ? 0 : 1);
                }
                return;
            }
            if (soakWithConstruction) ScheduleSoakConstruction();
            if (queueSoakElapsed >= soakNextSample)
            {
                soakNextSample += 1f;
                SampleQueueSoak();
            }
            if (queueSoakElapsed < 1800f) return;

            float longestGap = Mathf.Max(queueSoakLongestGap, queueSoakElapsed - queueSoakLastRepair);
            bool passed = completedJobs >= 60 && longestGap <= 85f
                && shops[0].queue.Count <= shops[0].queueLimit && stuckCustomerRecoveries <= 10
                && (!soakWithConstruction || soakRefits > 0);
            Debug.Log((passed ? "PASS" : "FAIL") + " Unity queue soak: seconds=" + queueSoakElapsed.ToString("F0")
                + " repairs=" + completedJobs + " repairIncome=" + completedJobIncome + " longestGap=" + longestGap.ToString("F1")
                + " lost=" + shops[0].lostCustomers + " customers=" + customers.Count + " stuckRecovered=" + stuckCustomerRecoveries
                + " stuckHotspots=" + QueueSoakHotspots() + " staffOnWalkway=" + soakStaffOnWalkway
                + " doorCrowdMax=" + soakDoorCrowdMax + " refitStaffOutside=" + soakRefitStaffOutside
                + " refits=" + soakRefits + " openings=" + soakOpenings);
            Application.Quit(passed ? 0 : 1);
        }

        private void ScheduleSoakConstruction()
        {
            if (!soakOpeningChecked && queueSoakElapsed >= 900f)
            {
                soakOpeningChecked = true;
                int index = Array.FindIndex(shops, shop => !shop.state.unlocked);
                if (index >= 0)
                {
                    shops[index].state.unlocked = true;
                    StartConstruction(index, BuildRules.Opening, BuildRules.OpeningSeconds(index));
                    soakOpenings++;
                }
            }
            if (queueSoakElapsed < soakNextRefit) return;
            soakNextRefit += 150f;
            for (int attempt = 0; attempt < shops.Length; attempt++)
            {
                int index = soakNextShop;
                soakNextShop = (soakNextShop + 1) % shops.Length;
                if (!shops[index].state.unlocked || ShopUnderConstruction(index)) continue;
                StartConstruction(index, BuildRules.LevelUp, BuildRules.LevelUpSeconds(shops[index].state.masteryLevel + 2));
                soakRefits++;
                break;
            }
        }

        private void RecordQueueSoakStall(CustomerAgent customer)
        {
            Vector3 position = customer.body.transform.position;
            soakStalls.Add((position, customer.phase, customer.shop.index));
            Debug.Log("[Soak stall] shop=" + customer.shop.index + " phase=" + customer.phase + " position=" + position.ToString("F2"));
        }

        private string QueueSoakHotspots()
        {
            var counts = new Dictionary<Vector2Int, int>();
            foreach (var stall in soakStalls)
            {
                var cell = new Vector2Int(Mathf.FloorToInt(stall.position.x / 2f) * 2, Mathf.FloorToInt(stall.position.z / 2f) * 2);
                counts.TryGetValue(cell, out int count);
                counts[cell] = count + 1;
            }
            var cells = new List<Vector2Int>(counts.Keys);
            cells.Sort((a, b) => {
                int byCount = counts[b].CompareTo(counts[a]);
                if (byCount != 0) return byCount;
                int byX = a.x.CompareTo(b.x);
                return byX != 0 ? byX : a.y.CompareTo(b.y);
            });
            var output = new List<string>(5);
            for (int i = 0; i < Math.Min(5, cells.Count); i++)
            {
                Vector2Int cell = cells[i];
                output.Add(cell.x + "," + cell.y + ":" + counts[cell]);
            }
            return output.Count == 0 ? "none" : string.Join("|", output);
        }

        private void SampleQueueSoak()
        {
            bool staffOnWalkway = false, refitStaffOutside = false;
            foreach (ShopRuntime shop in shops)
            {
                int index = shop.index;
                foreach (StationController station in shop.stations)
                {
                    if (station.workerBody == null || !station.workerBody.activeInHierarchy) continue;
                    Vector3 position = station.workerBody.transform.position;
                    staffOnWalkway |= StaffNearQueueLane(shop, station.workerBody.transform);
                    refitStaffOutside |= save.buildKind[index] == BuildRules.LevelUp && ShopUnderConstruction(index)
                        && (Mathf.Abs(position.x - shop.center.x) >= 4.75f || position.z <= DoorPoint(shop).z);
                }
                if (shop.helperWorkers != null)
                    foreach (GameObject helper in shop.helperWorkers)
                        if (helper != null) staffOnWalkway |= StaffNearQueueLane(shop, helper.transform);
                GameObject apprentice = apprenticeBodies[index];
                if (apprentice != null) staffOnWalkway |= StaffNearQueueLane(shop, apprentice.transform);
                if (builderBots[index] != null)
                    foreach (BuilderBot builder in builderBots[index]) staffOnWalkway |= StaffNearQueueLane(shop, builder.body);
                if (ustaShop == index && usta != null) staffOnWalkway |= StaffNearQueueLane(shop, usta.transform);
            }
            if (staffOnWalkway) soakStaffOnWalkway++;
            if (refitStaffOutside) soakRefitStaffOutside++;

            foreach (TownDoor door in TownDoors)
                soakDoorCrowdMax = Math.Max(soakDoorCrowdMax, DoorCrowd(door.inside));
        }

        private static bool StaffNearQueueLane(ShopRuntime shop, Transform body)
        {
            if (body == null || !body.gameObject.activeInHierarchy) return false;
            Vector3 p = body.position;
            if (Mathf.Abs(p.x - shop.center.x) <= 6.5f && Mathf.Abs(p.z - WalkwayZ(shop.center)) <= 1.2f) return true;
            if (Flat(p, DoorPoint(shop)) <= 1.2f) return true;
            foreach (TownDoor door in TownDoors)
                if (Flat(p, door.inside) <= 1.2f || Flat(p, door.outside) <= 1.2f) return true;
            return false;
        }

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
            "ambience", "weatherVeil", "occlusion", "photo", "rate", "shop", "friends", "sideGames", "guide", "menuIcon", "construction", "language", "hourglass", "resale", "manager", "restyle", "packs", "arcade", "screwRush", "wireConnect", "loginCalendar", "dial", "chestBadge", "hub", "bazaar"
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
