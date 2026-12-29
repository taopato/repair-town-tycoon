using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
#if RT_NOTIFY && UNITY_ANDROID
using Unity.Notifications.Android;
#elif RT_NOTIFY && UNITY_IOS
using Unity.Notifications.iOS;
#endif

namespace RepairTown
{
    // Finishing touches for the store build:
    // - ambient sound: birds by day, crickets at night, rain in a shower, a soft distant-traffic hum (all generated);
    // - screen-space ambient occlusion only on strong phones (it draws the scene twice);
    // - a one-time "enjoying the game?" prompt that opens the store review;
    // - local reminders (with the Mobile Notifications package and RT_NOTIFY) when the crew has earned gold offline;
    // - test flags --visitors-now and --force-tv so screenshots can show the VIP, the courier and a carried TV.
    public sealed partial class RepairTownGame
    {
        private AudioSource birdsLoop, cricketsLoop, rainLoop, trafficLoop;
        private float nextAmbience;
        private GameObject ratePanel, menuIcon;
        private float nextRateCheck;
        private static bool forceTelevision;
        private static Sprite sunIcon, cameraIcon, starIcon, shareIcon;

        // ---------- graphics ----------

        // Strong phones keep SSAO; everything else (and the low graphics mode) turns it off.
        private void ChooseAmbientOcclusion()
        {
            if (Application.isEditor) return;
            bool strong = SystemInfo.systemMemorySize >= 6000 && SystemInfo.processorCount >= 8 && SystemInfo.graphicsMemorySize >= 2000;
            bool low = save.lowGraphicsUntilUtcTicks > DateTime.UtcNow.Ticks;
            SetAmbientOcclusion(Application.isMobilePlatform ? strong && !low : !low);
        }

        private static void SetAmbientOcclusion(bool on)
        {
            if (Application.isEditor) return; // the renderer asset would keep the change
            try
            {
                if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
                FieldInfo field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);
                if (!(field?.GetValue(urp) is ScriptableRendererData[] renderers)) return;
                foreach (ScriptableRendererData data in renderers)
                {
                    if (data == null) continue;
                    foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                        if (feature != null && feature.GetType().Name == "ScreenSpaceAmbientOcclusion") feature.SetActive(on);
                }
                Debug.Log("[Grafik] SSAO " + (on ? "açık" : "kapalı"));
            }
            catch (Exception error) { Debug.LogWarning("[Grafik] SSAO ayarlanamadı: " + error.Message); }
        }

        // ---------- ambient sound ----------

        private void BuildAmbience()
        {
            if (smokeMode) return;
            Transform root = new GameObject("Ambience").transform;
            birdsLoop = Loop("Birds", BirdsClip(), root);
            cricketsLoop = Loop("Crickets", CricketsClip(), root);
            rainLoop = Loop("Rain sound", NoiseClip("Rain noise", 3f, 0.35f, false), root);
            trafficLoop = Loop("Distant traffic", NoiseClip("Traffic hum", 4f, 0.04f, true), root);
        }

        private static AudioSource Loop(string name, AudioClip clip, Transform parent)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent);
            AudioSource source = holder.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = 0f;
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            return source;
        }

        private void TickAmbience(float dt)
        {
            if (birdsLoop == null || Time.unscaledTime < nextAmbience) return;
            nextAmbience = Time.unscaledTime + 0.25f;
            bool sound = EffectsOn && !soundscapePaused;
            float gain = Mathf.Clamp01(save.effectsVolume);
            float rain = weatherKind == WeatherKind.Rain ? weatherLevel : 0f;
            SetLoop(birdsLoop, sound ? gain * 0.16f * currentDaylight * (1f - rain) : 0f);
            SetLoop(cricketsLoop, sound ? gain * 0.10f * Mathf.Clamp01(1f - currentDaylight * 2f) : 0f);
            SetLoop(rainLoop, sound ? gain * 0.22f * rain : 0f);
            SetLoop(trafficLoop, sound && vehicles.Count > 0 ? gain * 0.05f : 0f);
        }

        private static void SetLoop(AudioSource source, float volume)
        {
            source.volume = Mathf.MoveTowards(source.volume, volume, 0.05f);
            if (source.volume > 0.001f && !source.isPlaying) source.Play();
            else if (source.volume <= 0.001f && source.isPlaying) source.Pause();
        }

        // Six seconds with a few quick two-to-four note chirps, like sparrows.
        private static AudioClip BirdsClip()
        {
            const int rate = 22050;
            float[] samples = new float[rate * 6];
            System.Random random = new System.Random(11);
            for (int chirp = 0; chirp < 7; chirp++)
            {
                int start = random.Next(0, samples.Length - rate / 2);
                int notes = 2 + random.Next(3);
                float baseHz = 2600f + random.Next(1400);
                for (int n = 0; n < notes; n++)
                {
                    int noteStart = start + n * rate / 14;
                    int length = rate / 18;
                    float phase = 0f;
                    for (int i = 0; i < length && noteStart + i < samples.Length; i++)
                    {
                        float t = i / (float)length;
                        phase += 2f * Mathf.PI * (baseHz + 900f * t + n * 120f) / rate;
                        samples[noteStart + i] += Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * t) * 0.35f;
                    }
                }
            }
            return MakeClip("Birds", samples, rate);
        }

        // Four seconds of soft three-pulse cricket trills.
        private static AudioClip CricketsClip()
        {
            const int rate = 22050;
            float[] samples = new float[rate * 4];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = i / (float)rate;
                float inTrill = time % 0.55f;
                float pulse = inTrill < 0.16f ? Mathf.Max(0f, Mathf.Sin(Mathf.PI * (inTrill % 0.053f) / 0.053f)) : 0f;
                samples[i] = Mathf.Sin(2f * Mathf.PI * 4600f * time) * pulse * 0.18f;
            }
            return MakeClip("Crickets", samples, rate);
        }

        // Smoothed noise: light and hissy for rain, deep and slow ("brown") for distant traffic.
        private static AudioClip NoiseClip(string name, float seconds, float level, bool deep)
        {
            const int rate = 22050;
            float[] samples = new float[Mathf.CeilToInt(rate * seconds)];
            System.Random random = new System.Random(name.Length * 7919);
            float last = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float white = (float)random.NextDouble() * 2f - 1f;
                last = deep ? Mathf.Clamp(last + white * 0.02f, -1f, 1f) * 0.998f : Mathf.Lerp(last, white, 0.35f);
                samples[i] = last * level * (deep ? 6f : 1f);
            }
            // Fade the seam so the loop does not click.
            int fade = rate / 20;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                samples[i] *= k;
                samples[samples.Length - 1 - i] *= k;
            }
            return MakeClip(name, samples, rate);
        }

        private static AudioClip MakeClip(string name, float[] samples, int rate)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // ---------- review prompt ----------

        private void BuildRatePanel()
        {
            ratePanel = ModalCard("Rate the game", new Vector2(680f, 560f), out Transform card);
            Image cardImage = card.GetComponent<Image>();
            cardImage.sprite = CardSprite();
            AddShadow(card.gameObject, new Vector2(0f, -12f), new Color(0.02f, 0.05f, 0.09f, 0.45f));
            AddModalHeader(card, new Vector2(0f, 222f), new Vector2(620f, 92f));
            foreach (Transform child in card) if (child.name == "Modal header") { Image header = child.GetComponent<Image>(); header.sprite = RibbonSprite(); header.color = new Color(0.93f, 0.56f, 0.20f); }
            ModalLabel("rateTitle", new Vector2(0f, 222f), new Vector2(580f, 60f), 36, Color.white, card);
            for (int star = 0; star < 5; star++)
                StarImage(card, new Vector2(-150f + star * 75f, 110f), 66f, new Color(1f, 0.74f, 0.18f));
            ModalLabel("rateBody", new Vector2(0f, 10f), new Vector2(580f, 100f), 25, Navy, card);
            MakeButton("rateYes", "", new Vector2(0f, -105f), new Vector2(520f, 84f), RateNow, false, new Color(0.93f, 0.56f, 0.20f), false, card);
            MakeButton("rateLater", "", new Vector2(0f, -200f), new Vector2(520f, 66f), RateLater, false, new Color(0.38f, 0.45f, 0.52f), false, card);
            ratePanel.AddComponent<PanelPop>();
            nextRateCheck = Time.unscaledTime + 10f;
        }

        private void RefreshRateUi()
        {
            if (ratePanel == null) return;
            labels["rateTitle"].text = T("rateTitle");
            labels["rateBody"].text = T("rateBody");
            labels["rateYes"].text = T("rateYes");
            labels["rateLater"].text = T("rateLater");
        }

        private void TickRatePrompt()
        {
            if (ratePanel == null || smokeMode || renderMode || Time.unscaledTime < nextRateCheck) return;
            nextRateCheck = Time.unscaledTime + 3f;
            bool due = (save.ratePrompt == 0 && save.computers.unlocked && save.playSeconds > 1200)
                || (save.ratePrompt == 1 && DateTime.UtcNow.Ticks > save.ratePromptAfterUtcTicks);
            if (!due || photoMode || ratePanel.activeSelf || ExitPanelOpen() || MonetizationPanelOpen() || upgradesPanel.activeSelf || settingsPanel.activeSelf || workerPanel.activeSelf
                || goalsPanel.activeSelf || rewardsPanel.activeSelf || cityPanel.activeSelf || investmentPanel.activeSelf || cityCelebrationPanel.activeSelf) return;
            RefreshRateUi();
            ratePanel.SetActive(true);
        }

        private void RateNow()
        {
            save.ratePrompt = 2;
            ratePanel.SetActive(false);
            Save();
            OpenStoreReviewPage();
        }

        private void RateLater()
        {
            // Asked once more three days later, then never again.
            save.ratePrompt = save.ratePrompt == 0 ? 1 : 3;
            save.ratePromptAfterUtcTicks = DateTime.UtcNow.AddDays(3).Ticks;
            ratePanel.SetActive(false);
            Save();
        }

        // ---------- return reminders ----------

        private UnityEngine.UI.Button queueAdButton;
        private readonly float[] queueRushUntil = new float[4];

        private void RecordReturnDay()
        {
            int day = (int)(DateTime.UtcNow.Date.Ticks / TimeSpan.TicksPerDay);
            if (save.firstOpenDay <= 0) save.firstOpenDay = day;
            int age = day - save.firstOpenDay;
            if (age == 1 || age == 3 || age == 7) save.returnDayMask |= 1 << age;
            MarkSaveDirty();
        }

        // Starter pack / remove_ads owners get every ad reward at once, without watching the ad.
        private bool RewardReady => save != null && save.removeAds || AdService.RewardedReady;

        private void ShowTrackedRewardedAd(Action<bool> completed)
        {
            if (save.removeAds)
            {
                Debug.Log("[Ads] Ad-free rewards: granted without an ad");
                completed(true);
                return;
            }
            if (!AdService.RewardedReady) { completed(false); return; }
            save.rewardedAdOffers++;
            MarkSaveDirty();
            AdService.ShowRewarded(earned =>
            {
                if (earned) { save.rewardedAdCompletions++; MarkSaveDirty(); }
                completed(earned);
            });
        }

        private void BuildReturnOffers(Transform card)
        {
            MakeButton("shiftReminder", "", new Vector2(-144f, -200f), new Vector2(276f, 52f),
                EnableShiftReminders, false, Navy, false, card);
            MakeButton("shiftAd", "", new Vector2(144f, -200f), new Vector2(276f, 52f),
                ClaimShiftAdBoost, false, Gold, false, card);

            queueAdButton = MakeButton("rushQueueAd", "", Vector2.zero, new Vector2(241f, 62f),
                SpeedQueueWithRewardedAd, false, Teal);
            SetUiRect((RectTransform)queueAdButton.transform, Vector2.right, Vector2.right,
                new Vector2(-260f, bottomCardTop + 195f), new Vector2(241f, 62f));
            queueAdButton.gameObject.SetActive(false);
        }

        private void RefreshReturnOffers()
        {
            bool tr = save.language == "tr";
            buttons["shiftReminder"].gameObject.SetActive(Application.isMobilePlatform && save.shiftNumber == 1 && !save.reminderAsked);
            labels["shiftReminder"].text = tr ? "Vardiyayı hatırlat" : "Remind me of shifts";
            bool boosterAvailable = RewardReady && !MonetizationRules.BoostActive(save, DateTime.UtcNow);
            buttons["shiftAd"].gameObject.SetActive(boosterAvailable);
            labels["shiftAd"].text = tr ? "Reklam · 4 sa 2×" : "Ad · 4 h 2×";
        }

        private void GrantReturnAdBoost()
        {
            long until = DateTime.UtcNow.AddHours(4).Ticks;
            save.boostUntilUtcTicks = Math.Max(save.boostUntilUtcTicks, until);
        }

        private void ClaimShiftAdBoost()
        {
            if (MonetizationRules.BoostActive(save, DateTime.UtcNow)) return;
            ShowTrackedRewardedAd(earned =>
            {
                if (!earned) return;
                GrantReturnAdBoost();
                PlaySound(rewardSound);
                Save();
                RefreshAll();
                RefreshReturnOffers();
            });
        }

        private bool QueueReadyForAd(int index)
        {
            ShopRuntime shop = shops[index];
            return shop.state.unlocked && !ShopUnderConstruction(index)
                && shop.queue.Count >= Mathf.Max(3, Mathf.Min(shop.queueLimit, shop.queuePoints.Count))
                && Time.time >= queueRushUntil[index];
        }

        private void RefreshQueueAd()
        {
            if (queueAdButton == null || Time.frameCount % 10 != 0) return;
            bool visible = !TutorialActive && !AnyPanelOpen() && selectedResaleStore < 0
                && cameraController.ZoomedIn && RewardReady && QueueReadyForAd(selectedShop);
            if (queueAdButton.gameObject.activeSelf != visible) queueAdButton.gameObject.SetActive(visible);
            if (visible) labels["rushQueueAd"].text = save.language == "tr" ? "Reklamla sırayı hızlandır" : "Speed up queue with ad";
        }

        private void SpeedQueueWithRewardedAd()
        {
            int index = selectedShop;
            if (!QueueReadyForAd(index)) return;
            ShowTrackedRewardedAd(earned =>
            {
                if (!earned) { Notice(T("adNoReward")); return; }
                queueRushUntil[index] = Time.time + 30f;
                Notice(save.language == "tr" ? "Sıra 30 sn hızlı ilerleyecek" : "Queue moves faster for 30 s");
                PlaySound(rewardSound);
                RefreshAll();
            });
        }

        private void EnableShiftReminders()
        {
            if (save.reminderAsked) return;
#if RT_NOTIFY && (UNITY_ANDROID || UNITY_IOS)
            save.reminderAsked = true;
            Save();
            StartCoroutine(RequestShiftReminderPermission());
            RefreshReturnOffers();
#endif
        }

#if RT_NOTIFY && (UNITY_ANDROID || UNITY_IOS)
        private System.Collections.IEnumerator RequestShiftReminderPermission()
        {
#if UNITY_ANDROID
            PermissionRequest request = new PermissionRequest();
            while (request.Status == PermissionStatus.RequestPending) yield return null;
            save.reminderOptIn = request.Status == PermissionStatus.Allowed;
#else
            using (var request = new AuthorizationRequest(AuthorizationOption.Alert | AuthorizationOption.Sound, false))
            {
                while (!request.IsFinished) yield return null;
                save.reminderOptIn = request.Granted;
            }
#endif
            Save();
        }
#endif

        private void ScheduleReminders(bool leaving)
        {
            if (!save.reminderOptIn) return;
#if RT_NOTIFY && UNITY_ANDROID
            try
            {
                AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel("repairtown_main", T("notifyChannel"), T("notifyChannel"), Importance.Default));
                AndroidNotificationCenter.CancelAllNotifications();
                if (!leaving) return;
                AndroidNotificationCenter.SendNotification(new AndroidNotification(T("title"), save.language == "tr" ? "Yeni vardiyan hazır." : "Your next shift is ready.", DateTime.Now.AddHours(3)), "repairtown_main");
                AndroidNotificationCenter.SendNotification(new AndroidNotification(T("title"), T("notifyDaily"), DateTime.Now.AddHours(22)), "repairtown_main");
            }
            catch (Exception error) { Debug.LogWarning("[Bildirim] " + error.Message); }
#elif RT_NOTIFY && UNITY_IOS
            try
            {
                iOSNotificationCenter.RemoveAllScheduledNotifications();
                iOSNotificationCenter.RemoveAllDeliveredNotifications();
                if (!leaving) return;
                iOSNotificationCenter.ScheduleNotification(new iOSNotification { Identifier = "rt_gold", Title = T("title"), Body = save.language == "tr" ? "Yeni vardiyan hazır." : "Your next shift is ready.", ShowInForeground = false, Trigger = new iOSNotificationTimeIntervalTrigger { TimeInterval = TimeSpan.FromHours(3), Repeats = false } });
                iOSNotificationCenter.ScheduleNotification(new iOSNotification { Identifier = "rt_daily", Title = T("title"), Body = T("notifyDaily"), ShowInForeground = false, Trigger = new iOSNotificationTimeIntervalTrigger { TimeInterval = TimeSpan.FromHours(22), Repeats = false } });
            }
            catch (Exception error) { Debug.LogWarning("[Bildirim] " + error.Message); }
#endif
        }

        // ---------- icons and test flags ----------

        private void ReplaceRowIcon(string key, Sprite icon)
        {
            if (!buttons.TryGetValue(key, out Button row)) return;
            Transform symbol = row.transform.Find("Upgrade icon badge/Upgrade icon");
            if (symbol != null) symbol.GetComponent<Image>().sprite = icon;
        }

        // White sun and camera glyphs (64 px) for the settings rows.
        private static Sprite SunIcon()
        {
            if (sunIcon != null) return sunIcon;
            sunIcon = GlyphSprite((x, y) =>
            {
                float dx = x - 31.5f, dy = y - 31.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
                float ray = Mathf.Abs(Mathf.Sin(Mathf.Atan2(dy, dx) * 4f));
                return r < 12f || (r > 17f && r < 27f && ray > 0.85f);
            });
            return sunIcon;
        }

        private static Sprite CameraIcon()
        {
            if (cameraIcon != null) return cameraIcon;
            cameraIcon = GlyphSprite((x, y) =>
            {
                bool body = x >= 8 && x <= 56 && y >= 14 && y <= 46;
                bool top = x >= 22 && x <= 38 && y > 46 && y <= 52;
                float dx = x - 32f, dy = y - 30f, r = Mathf.Sqrt(dx * dx + dy * dy);
                bool lensHole = r < 11f && r > 6f;
                return (body || top) && !lensHole;
            });
            return cameraIcon;
        }

        // Three dots joined by two lines: the usual Android share mark.
        private static Sprite ShareIcon()
        {
            if (shareIcon != null) return shareIcon;
            Vector2 left = new Vector2(17f, 32f), top = new Vector2(46f, 49f), bottom = new Vector2(46f, 15f);
            shareIcon = GlyphSprite((x, y) =>
            {
                Vector2 p = new Vector2(x, y);
                return (p - left).magnitude < 9f || (p - top).magnitude < 9f || (p - bottom).magnitude < 9f
                    || SegmentDistance(p, left, top) < 3f || SegmentDistance(p, left, bottom) < 3f;
            });
            return shareIcon;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            return (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)).magnitude;
        }

        // Three-bar menu icon on the portrait settings button (the fonts have no ☰ glyph).
        private void AddMenuIcon()
        {
            if (!buttons.TryGetValue("settings", out Button settings)) return;
            GameObject obj = new GameObject("Menu icon", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(settings.transform, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 2f);
            rect.sizeDelta = new Vector2(30f, 30f);
            Image image = obj.GetComponent<Image>();
            image.sprite = GlyphSprite((x, y) => x >= 9 && x <= 54 && ((y >= 13 && y <= 21) || (y >= 28 && y <= 36) || (y >= 43 && y <= 51)));
            image.raycastTarget = false;
            menuIcon = obj;
            menuIcon.SetActive(UsePortraitLayout);
        }

        // The UI fonts have no ★ glyph, so stars are drawn as a soft-edged sprite.
        private static Image StarImage(Transform parent, Vector2 position, float size, Color color)
        {
            GameObject obj = new GameObject("Star", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(size, size);
            Image image = obj.GetComponent<Image>();
            image.sprite = StarSprite();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Sprite StarSprite()
        {
            if (starIcon != null) return starIcon;
            const int size = 96;
            Vector2[] points = new Vector2[10];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float radius = i % 2 == 0 ? 45f : 19f;
                points[i] = new Vector2(48f + Mathf.Cos(angle) * radius, 50f + Mathf.Sin(angle) * radius);
            }
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // 4×4 samples per pixel give smooth edges.
                int hits = 0;
                for (int sy = 0; sy < 4; sy++)
                for (int sx = 0; sx < 4; sx++)
                    if (InPolygon(points, x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f)) hits++;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(hits * 255 / 16));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            starIcon = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return starIcon;
        }

        private static bool InPolygon(Vector2[] polygon, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                if ((polygon[i].y > y) != (polygon[j].y > y) && x < (polygon[j].x - polygon[i].x) * (y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x)
                    inside = !inside;
            return inside;
        }

        private static Sprite GlyphSprite(Func<int, int, bool> inside)
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = inside(x, y) ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private void ReadFinishFlags()
        {
            string[] args = Environment.GetCommandLineArgs();
            forceTelevision = Array.IndexOf(args, "--force-tv") >= 0;
            if (Array.IndexOf(args, "--visitors-now") >= 0) { nextCityEventAt = Time.time + 6f; cityEventIndex = 1; }
        }

        private static ItemKind MaybeTelevision(int shopIndex, ItemKind picked)
        {
            if (!forceTelevision || shopIndex != 0) return picked;
            float roll = UnityEngine.Random.value;
            return roll < 0.34f ? ItemKind.TelevisionModern : roll < 0.67f ? ItemKind.TelevisionVintage : ItemKind.TelevisionAntenna;
        }
    }
}
