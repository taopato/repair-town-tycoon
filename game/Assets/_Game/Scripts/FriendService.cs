using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Networking;

namespace RepairTown
{
    [Serializable] public sealed class FriendInfo { public string playerId = ""; public string name = ""; public string city = ""; public string lastSeenUtc = ""; public bool canGiftToday; }
    [Serializable] public sealed class FriendListResult { public string code = ""; public List<FriendInfo> friends = new List<FriendInfo>(); public List<FriendInfo> blocked = new List<FriendInfo>(); public int sentToday; public bool bonusEarnedToday; public int bonusThreshold = 3; public int pendingGifts; }
    [Serializable] public sealed class FriendGiftResult { public int sentToday; public bool bonusEarned; public int bonusThreshold = 3; }
    [Serializable] public sealed class FriendClaimResult { public int count; public int remaining; }
    [Serializable] public sealed class FriendAddResult { public string playerId = ""; public string name = ""; public string city = ""; }
    [Serializable] internal sealed class FriendRegisterResult { public string playerId = ""; public string code = ""; public string token = ""; }
    [Serializable] public sealed class ConveyorFriendScore { public string name = ""; public int score; }
    [Serializable] public sealed class ConveyorLeaderboard { public List<ConveyorFriendScore> scores = new List<ConveyorFriendScore>(); }
    [Serializable] internal sealed class ConveyorScoreRequest { public string token; public int score; }
    [Serializable] internal sealed class FriendDeletionResult { public bool ok; }
    [Serializable] public sealed class FriendErrorResult { public string error = ""; }
    [Serializable] internal sealed class FriendRegisterRequest { public string deviceId; }
    [Serializable] internal sealed class FriendReportRequest { public string token; public string playerId; public string reason; }
    [Serializable] internal sealed class FriendCodeRequest { public string token; public string code; }
    [Serializable] internal sealed class FriendPlayerRequest { public string token; public string playerId; }
    [Serializable] internal sealed class FriendClaimRequest { public string token; public int max; }

    // Arkadaş sunucusu istemcisi; adres Resources/FriendServer.txt içinde, boşsa özellik kapalı.
    public sealed class FriendService
    {
        private const int TimeoutSeconds = 8;
        private readonly MonoBehaviour host;
        private readonly Func<GameSave> saveSource;
        private readonly Action persist;
        private readonly string baseUrl;
        private bool registering;
        private bool deleting;
        private const string DeviceKey = "rt_friend_device";

        public FriendService(MonoBehaviour host, Func<GameSave> saveSource, Action persist)
        {
            this.host = host;
            this.saveSource = saveSource;
            this.persist = persist;
            TextAsset file = Resources.Load<TextAsset>("FriendServer");
            string url = file == null ? "" : file.text.Trim().TrimEnd('/');
            bool allowed = url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
#if UNITY_EDITOR
            allowed |= url.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
#endif
            baseUrl = allowed ? url : "";
            if (url.Length > 0 && !allowed) Debug.LogWarning("[Arkadaş] Sunucu adresi https ile başlamalı; özellik kapalı.");
        }

        public string DeletionPageUrl => Configured ? baseUrl + "/delete-account" : "";
        public string CommunityRulesUrl => Configured ? baseUrl + "/community-rules" : "";
        public string DeletionCode
        {
            get
            {
                if (!Registered) return "";
                using (SHA256 hash = SHA256.Create())
                    return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes("rt-delete:" + Token)))
                        .Replace("-", "").ToLowerInvariant();
            }
        }

        public void DeleteAccount(Action<bool> done)
        {
            if (!Configured || !Registered || Busy || deleting) { done(false); return; }
            deleting = true;
            host.StartCoroutine(Send("POST", "/v1/account/delete", Encoding.UTF8.GetBytes("{\"confirm\":true}"), (ok, data, error) =>
            {
                deleting = false;
                bool deleted = (ok && (Parse<FriendDeletionResult>(data)?.ok == true)) || error == "bad_token";
                if (deleted) ClearIdentity();
                done(deleted);
            }));
        }

        private void ClearIdentity()
        {
            GameSave save = saveSource();
            save.friendToken = "";
            save.friendCode = "";
            save.friendPlayerId = "";
            // A new account is only created when the player explicitly requests it.
            PlayerPrefs.SetString(DeviceKey, Guid.NewGuid().ToString("N"));
            PlayerPrefs.Save();
            persist();
        }

        public bool Configured { get { return baseUrl.Length > 0; } }
        public bool Busy { get { return inFlight > 0; } }
        private int inFlight;
        public bool Registered { get { return Token.Length > 0; } }
        public string Code { get { return saveSource().friendCode ?? ""; } }
        private string Token { get { return saveSource().friendToken ?? ""; } }

        // Oyuncu Arkadaşlar hesabı oluşturmayı seçtiğinde cihaz kimliğiyle kaydolur.
        public void EnsureReady(Action<bool, string> done)
        {
            if (!Configured || deleting) { done(false, deleting ? "busy" : "not_configured"); return; }
            if (Registered) { done(true, null); return; }
            if (registering) { done(false, "busy"); return; }
            registering = true;
            FriendRegisterRequest request = new FriendRegisterRequest { deviceId = DeviceId() };
            Post<FriendRegisterResult>("/v1/register", request, (ok, result, error) =>
            {
                registering = false;
                if (!ok || result == null || string.IsNullOrEmpty(result.token)) { done(false, error ?? "network"); return; }
                GameSave current = saveSource();
                current.friendToken = result.token;
                current.friendCode = result.code ?? "";
                current.friendPlayerId = result.playerId ?? "";
                persist();
                EnsureReady(done);
            });
        }

        // Cihaz kimliği yoksa bir kez üretilip PlayerPrefs'te tutulur.
        private static string DeviceId()
        {
            string id = PlayerPrefs.GetString(DeviceKey, "");
            if (id.Length >= 8) return id;
            id = SystemInfo.deviceUniqueIdentifier;
            if (!string.IsNullOrEmpty(id) && id.Length >= 8 && id != SystemInfo.unsupportedIdentifier) return id;
            id = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(DeviceKey, id);
            PlayerPrefs.Save();
            return id;
        }

        public void LoadFriends(Action<bool, FriendListResult, string> done)
        {
            Get("/v1/friends", (ok, text, error) =>
            {
                FriendListResult result = ok ? Parse<FriendListResult>(text) : null;
                if (result != null && !string.IsNullOrEmpty(result.code) && result.code != Code) { saveSource().friendCode = result.code; persist(); }
                done(result != null, result, result != null ? null : error ?? "bad_response");
            });
        }

        public void AddFriend(string code, Action<bool, FriendAddResult, string> done)
        {
            Post("/v1/friends/add", new FriendCodeRequest { token = Token, code = code }, done);
        }

        public void RemoveFriend(string playerId, Action<bool, FriendErrorResult, string> done)
        {
            Post("/v1/friends/remove", new FriendPlayerRequest { token = Token, playerId = playerId }, done);
        }

        public void BlockFriend(string playerId, Action<bool, FriendErrorResult, string> done)
        {
            Post("/v1/friends/block", new FriendPlayerRequest { token = Token, playerId = playerId }, done);
        }

        public void UnblockFriend(string playerId, Action<bool, FriendErrorResult, string> done)
        {
            Post("/v1/friends/unblock", new FriendPlayerRequest { token = Token, playerId = playerId }, done);
        }

        public void ReportFriend(string playerId, Action<bool, FriendErrorResult, string> done)
        {
            Post("/v1/friends/report", new FriendReportRequest
                { token = Token, playerId = playerId, reason = "unwanted_interaction" }, done);
        }

        public void SendGift(string playerId, Action<bool, FriendGiftResult, string> done)
        {
            Post("/v1/gifts/send", new FriendPlayerRequest { token = Token, playerId = playerId }, done);
        }

        public void ClaimGifts(int max, Action<bool, FriendClaimResult, string> done)
        {
            Post("/v1/gifts/claim", new FriendClaimRequest { token = Token, max = max }, done);
        }

        public void LoadConveyorLeaderboard(int best, Action<bool, ConveyorLeaderboard, string> done)
        {
            Post("/v1/conveyor/leaderboard", new ConveyorScoreRequest { token = Token, score = best }, done);
        }

        private void Post<T>(string path, object body, Action<bool, T, string> done) where T : class
        {
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(body));
            host.StartCoroutine(Send("POST", path, bytes, (ok, text, error) =>
            {
                T result = ok ? Parse<T>(text) : null;
                done(result != null, result, result != null ? null : error ?? "bad_response");
            }));
        }

        private void Get(string path, Action<bool, string, string> done)
        {
            host.StartCoroutine(Send("GET", path, null, done));
        }

        private IEnumerator Send(string method, string path, byte[] body, Action<bool, string, string> done)
        {
            string requestToken = Token;
            inFlight++;
            bool ok;
            string text;
            string error = null;
            using (UnityWebRequest request = new UnityWebRequest(baseUrl + path, method))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                if (body != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(body);
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                if ((method == "GET" || path == "/v1/account/delete") && requestToken.Length > 0)
                    request.SetRequestHeader("Authorization", "Bearer " + requestToken);
                request.timeout = TimeoutSeconds;
                yield return request.SendWebRequest();
                ok = request.result == UnityWebRequest.Result.Success;
                text = request.downloadHandler != null ? request.downloadHandler.text : "";
                if (!ok)
                {
                    FriendErrorResult parsed = request.result == UnityWebRequest.Result.ProtocolError ? Parse<FriendErrorResult>(text) : null;
                    error = parsed != null && !string.IsNullOrEmpty(parsed.error) ? parsed.error : "network";
                    Debug.LogWarning("[Arkadaş] İstek başarısız: " + method + " " + path + " (" + request.responseCode + ", " + error + ")");
                }
            }
            inFlight--;
            if (error == "bad_token" && path != "/v1/account/delete" && Token == requestToken && Registered)
                ClearIdentity();
            try { done(ok, text, error); }
            catch (Exception exception) { Debug.LogWarning("[Arkadaş] Yanıt işlenemedi: " + exception.Message); }
        }

        private static T Parse<T>(string text) where T : class
        {
            if (string.IsNullOrEmpty(text)) return null;
            try { return JsonUtility.FromJson<T>(text); }
            catch (Exception exception) { Debug.LogWarning("[Arkadaş] Yanıt çözülemedi: " + exception.Message); return null; }
        }
    }
}
