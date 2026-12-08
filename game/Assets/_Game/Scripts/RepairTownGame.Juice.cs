using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Feedback that makes progress feel good: coins fly from a finished repair into the coin counter,
    // confetti on a new workshop or decoration, modals open with a pop, and speed upgrades show
    // on every bench (tool case, diagnostic screen, pro work lamp) while the workers move faster.
    public sealed partial class RepairTownGame
    {
        private const int FlyingCoinCount = 9;
        private const int ConfettiCount = 28;
        private const float CoinFlightSeconds = 0.6f;
        private static readonly Color[] ConfettiColors =
        {
            new Color(0.93f, 0.44f, 0.33f), new Color(0.22f, 0.69f, 0.67f), new Color(1f, 0.80f, 0.25f),
            new Color(0.50f, 0.48f, 0.72f), new Color(0.98f, 0.55f, 0.59f), Color.white
        };
        private RectTransform effectsRoot;
        private readonly RectTransform[] flyingCoins = new RectTransform[FlyingCoinCount];
        private readonly Vector3[] coinFrom = new Vector3[FlyingCoinCount];
        private readonly float[] coinStart = new float[FlyingCoinCount];
        private readonly RectTransform[] confetti = new RectTransform[ConfettiCount];
        private readonly Vector2[] confettiVelocity = new Vector2[ConfettiCount];
        private readonly float[] confettiSpin = new float[ConfettiCount];
        private float confettiStart;
        private bool confettiLive;
        private float nextCoinFlight;
        private float coinPulseUntil;
        private int nextFlyingCoin;
        private static Sprite coinSprite;

        private bool EffectsEnabled { get { return effectsRoot != null && !smokeMode && !renderMode; } }
        private bool ModalCoversEffects
        {
            get
            {
                return Visible(settingsPanel) || Visible(profilePanel) || Visible(goalsPanel) ||
                       Visible(upgradesPanel) || Visible(workerPanel) || Visible(rewardsPanel) ||
                       Visible(cityPanel) || Visible(investmentPanel) || Visible(storePanel) ||
                       Visible(offlinePanel) || Visible(companyPanel) || Visible(miniGamePanel) ||
                       Visible(campaignPanel) || Visible(moveCityPanel) || Visible(cityCelebrationPanel) ||
                       Visible(ratePanel) || Visible(shopPanel) || Visible(chestPanel) || Visible(friendsPanel) || ArcadePanelOpen();
            }
        }

        private static bool Visible(GameObject panel) { return panel != null && panel.activeInHierarchy; }

        // Its own overlay canvas without a raycaster: effects never block taps and never rebuild the main UI.
        private void BuildEffects()
        {
            GameObject canvasObject = new GameObject("Effects UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas effectsCanvas = canvasObject.GetComponent<Canvas>();
            effectsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            effectsCanvas.sortingOrder = 40;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            CanvasScaler main = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = main.uiScaleMode;
            scaler.referenceResolution = main.referenceResolution;
            scaler.matchWidthOrHeight = main.matchWidthOrHeight;
            effectsRoot = canvasObject.GetComponent<RectTransform>();
            for (int i = 0; i < FlyingCoinCount; i++)
            {
                flyingCoins[i] = EffectImage("Flying coin", CoinSprite(), Color.white, new Vector2(34f, 34f));
                coinStart[i] = -10f;
            }
            for (int i = 0; i < ConfettiCount; i++)
                confetti[i] = EffectImage("Confetti", null, ConfettiColors[i % ConfettiColors.Length], new Vector2(i % 3 == 0 ? 10f : 14f, i % 3 == 0 ? 22f : 9f));
            foreach (GameObject panel in new[] { upgradesPanel, profilePanel, goalsPanel, workerPanel, rewardsPanel, cityPanel, investmentPanel, storePanel, offlinePanel, companyPanel, miniGamePanel, campaignPanel, moveCityPanel })
                if (panel != null && panel.GetComponent<PanelPop>() == null) panel.AddComponent<PanelPop>();
        }

        private RectTransform EffectImage(string name, Sprite sprite, Color color, Vector2 size)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(effectsRoot, false);
            rect.sizeDelta = size;
            Image image = obj.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            obj.SetActive(false);
            return rect;
        }

        // Gold coin: bright rim with a darker lower edge, an inner ring, an embossed star and a small curved shine.
        private static Sprite CoinSprite()
        {
            if (coinSprite != null) return coinSprite;
            const int size = 96;
            const float r = 46f, cx = 48f, cy = 48f;
            Vector2[] star = new Vector2[10];
            for (int i = 0; i < star.Length; i++)
            {
                float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float radius = i % 2 == 0 ? r * 0.40f : r * 0.17f;
                star[i] = new Vector2(cx + Mathf.Cos(angle) * radius, cy - 1f + Mathf.Sin(angle) * radius);
            }
            Color rim = new Color(1f, 0.86f, 0.40f), rimShade = new Color(0.86f, 0.55f, 0.10f), face = new Color(0.98f, 0.71f, 0.17f);
            Color ring = new Color(0.82f, 0.52f, 0.09f), emblem = new Color(1f, 0.90f, 0.52f), emblemShadow = new Color(0.78f, 0.47f, 0.08f);
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color sum = Color.clear;
                for (int sy = 0; sy < 3; sy++)
                for (int sx = 0; sx < 3; sx++)
                {
                    float px = x + (sx + 0.5f) / 3f, py = y + (sy + 0.5f) / 3f;
                    float dx = px - cx, dy = py - cy, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > r) continue;
                    Color c;
                    if (d > r * 0.82f) c = Color.Lerp(rimShade, rim, Mathf.Clamp01(0.5f + dy / r)); // lit from above
                    else if (d > r * 0.72f) c = ring;
                    else
                    {
                        c = Color.Lerp(face, rim, Mathf.Clamp01(dy / r * 0.6f));
                        if (InPolygon(star, px - 1.5f, py + 1.5f)) c = emblemShadow;
                        if (InPolygon(star, px, py)) c = emblem;
                        float a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                        if (d > r * 0.52f && d < r * 0.64f && a > 105f && a < 160f) c = Color.Lerp(c, Color.white, 0.6f);
                    }
                    sum += c;
                }
                sum /= 9f;
                pixels[y * size + x] = sum;
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            coinSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return coinSprite;
        }

        // Three coins leave the bench and land in the coin counter; at most every 0.25 s so busy shops stay calm.
        private void FlyCoins(Vector3 worldPosition)
        {
            if (!EffectsEnabled || ModalCoversEffects || coinText == null || gameCamera == null || Time.unscaledTime < nextCoinFlight) return;
            Vector3 screen = gameCamera.WorldToScreenPoint(worldPosition);
            if (screen.z < 0f || screen.x < 0f || screen.y < 0f || screen.x > Screen.width || screen.y > Screen.height) return;
            nextCoinFlight = Time.unscaledTime + 0.25f;
            PlaySound(coinSound);
            for (int k = 0; k < 3; k++)
            {
                int i = nextFlyingCoin;
                nextFlyingCoin = (nextFlyingCoin + 1) % FlyingCoinCount;
                coinFrom[i] = screen + new Vector3((k - 1) * 22f, k * 10f, 0f);
                coinStart[i] = Time.unscaledTime + k * 0.07f;
                flyingCoins[i].position = coinFrom[i];
                flyingCoins[i].gameObject.SetActive(false);
            }
        }

        private void Celebrate()
        {
            Haptics.Success();
            if (!EffectsEnabled) return;
            confettiStart = Time.unscaledTime;
            confettiLive = true;
            Vector3 origin = new Vector3(Screen.width * 0.5f, Screen.height * 0.55f, 0f);
            float unit = Screen.height / 900f;
            for (int i = 0; i < ConfettiCount; i++)
            {
                float angle = Random.Range(20f, 160f) * Mathf.Deg2Rad;
                float speed = Random.Range(380f, 820f) * unit;
                confettiVelocity[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                confettiSpin[i] = Random.Range(-540f, 540f);
                confetti[i].position = origin;
                confetti[i].gameObject.SetActive(true);
            }
        }

        private void TickEffects(float dt)
        {
            if (effectsRoot == null) return;
            float now = Time.unscaledTime;
            if (ModalCoversEffects)
            {
                foreach (RectTransform coin in flyingCoins)
                    if (coin != null) coin.gameObject.SetActive(false);
                if (coinText != null) coinText.transform.localScale = Vector3.one;
                nextCoinFlight = now + CoinFlightSeconds;
            }
            else if (coinText != null)
            {
                Vector3 target = coinText.rectTransform.position;
                for (int i = 0; i < FlyingCoinCount; i++)
                {
                    float t = (now - coinStart[i]) / CoinFlightSeconds;
                    bool flying = t >= 0f && t < 1f;
                    if (flyingCoins[i].gameObject.activeSelf != flying)
                    {
                        flyingCoins[i].gameObject.SetActive(flying);
                        if (!flying && t >= 1f && t < 1.5f) coinPulseUntil = now + 0.22f;
                    }
                    if (!flying) continue;
                    float ease = t * t * (3f - 2f * t);
                    Vector3 p = Vector3.Lerp(coinFrom[i], target, ease);
                    p.y += Mathf.Sin(t * Mathf.PI) * Screen.height * 0.08f;
                    flyingCoins[i].position = p;
                    flyingCoins[i].localScale = Vector3.one * Mathf.Lerp(1.1f, 0.7f, t);
                }
                float pulse = coinPulseUntil > now ? 1f + 0.2f * Mathf.Sin((coinPulseUntil - now) / 0.22f * Mathf.PI) : 1f;
                if (Mathf.Abs(coinText.transform.localScale.x - pulse) > 0.001f) coinText.transform.localScale = Vector3.one * pulse;
            }
            if (!confettiLive) return;
            if (now - confettiStart > 1.6f)
            {
                foreach (RectTransform piece in confetti) piece.gameObject.SetActive(false);
                confettiLive = false;
                return;
            }
            float gravity = 1400f * Screen.height / 900f;
            for (int i = 0; i < ConfettiCount; i++)
            {
                confettiVelocity[i].y -= gravity * dt;
                confettiVelocity[i].x *= 1f - Mathf.Min(1f, dt * 0.8f);
                confetti[i].position += (Vector3)(confettiVelocity[i] * dt);
                confetti[i].Rotate(0f, 0f, confettiSpin[i] * dt);
            }
        }

        // ---------- visible speed upgrades ----------

        private static readonly int[] SpeedKitLevels = { 3, 6, 9 };

        // Bench top: 0.94 on the appliance desk, 0.84 on the phone and computer benches; the bicycle stand uses its trolley.
        private void BuildSpeedKit(ShopRuntime shop, StationController station, Transform stationRoot)
        {
            Vector3 p = station.position;
            bool bike = shop.index == 3;
            float top = shop.index == 0 ? 0.94f : 0.84f;
            Transform kit = new GameObject("Speed kit").transform;
            kit.SetParent(stationRoot, false);
            // Level 3: coral tool case with a handle.
            Transform tools = new GameObject("Speed kit 1").transform;
            tools.SetParent(kit, false);
            Vector3 caseAt = bike ? p + new Vector3(0.85f, 0.82f, 0.30f) : p + new Vector3(0.82f, top, -0.25f);
            SoftCube("Tool case", caseAt + new Vector3(0f, 0.1f, 0f), new Vector3(0.38f, 0.2f, 0.22f), Coral, tools);
            SoftCube("Tool case lid line", caseAt + new Vector3(0f, 0.14f, -0.112f), new Vector3(0.36f, 0.02f, 0.01f), Color.Lerp(Coral, Navy, 0.45f), tools);
            SoftCube("Tool case handle", caseAt + new Vector3(0f, 0.23f, 0f), new Vector3(0.16f, 0.04f, 0.04f), Navy, tools);
            // Level 6: diagnostic screen (an air tank on the bicycle stand).
            Transform screen = new GameObject("Speed kit 2").transform;
            screen.SetParent(kit, false);
            if (bike)
            {
                Cylinder("Air tank", p + new Vector3(-1.0f, 0.6f, 0.45f), new Vector3(0.26f, 0.26f, 0.26f), new Color(0.22f, 0.69f, 0.67f), screen);
                Sphere("Air tank gauge", p + new Vector3(-1.0f, 0.9f, 0.45f), new Vector3(0.12f, 0.12f, 0.12f), Cream, screen);
            }
            else PlaceSizedModel("KenneyFurniture/computerScreen", "Diagnostic screen", p + new Vector3(0.7f, top, 0.42f), new Vector3(0.42f, 0.32f, 0.15f), 0f, screen, true, top);
            // Level 9: teal anti-static work mat under the item, easy to see from above (a rubber mat on the bicycle stand).
            Transform mat = new GameObject("Speed kit 3").transform;
            mat.SetParent(kit, false);
            float matY = bike ? 0.35f : top + 0.01f;
            Vector3 matSize = bike ? new Vector3(2.05f, 0.02f, 1.0f) : new Vector3(1.2f, 0.02f, 0.75f);
            Vector3 matAt = p + new Vector3(bike ? 0f : -0.05f, matY, bike ? 0f : -0.05f);
            SoftCube("Pro work mat", matAt, matSize, Teal, mat);
            SoftCube("Pro work mat edge", matAt + new Vector3(0f, 0.012f, -matSize.z * 0.5f + 0.05f), new Vector3(matSize.x - 0.1f, 0.006f, 0.03f), Cream, mat);
            SoftCube("Pro work mat edge", matAt + new Vector3(0f, 0.012f, matSize.z * 0.5f - 0.05f), new Vector3(matSize.x - 0.1f, 0.006f, 0.03f), Cream, mat);
        }

        private void RefreshSpeedVisuals(ShopRuntime shop)
        {
            int level = shop.state.speedLevel;
            for (int n = 0; n < shop.stations.Count; n++)
            {
                Transform root = shop.building.transform.Find(shop.titleKey + " station " + (n + 1));
                Transform kit = root != null ? root.Find("Speed kit") : null;
                if (kit != null)
                    for (int k = 0; k < SpeedKitLevels.Length && k < kit.childCount; k++)
                        kit.GetChild(k).gameObject.SetActive(level >= SpeedKitLevels[k]);
                Animator animator = shop.stations[n].workerAnimator;
                if (animator != null) animator.speed = 1f + 0.06f * level;
            }
        }
    }
}
