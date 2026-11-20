using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // From high above, falling particles are tiny; a light screen layer of slanted streaks (rain) or soft flakes
    // (snow) makes the weather read at once. It sits below the effects and never takes taps.
    public sealed partial class RepairTownGame
    {
        private RawImage rainVeil;
        private RawImage snowVeil;

        private void BuildWeatherVeil()
        {
            GameObject canvasObject = new GameObject("Weather veil", typeof(RectTransform), typeof(Canvas));
            Canvas veil = canvasObject.GetComponent<Canvas>();
            veil.renderMode = RenderMode.ScreenSpaceOverlay;
            veil.sortingOrder = -5; // under the game interface
            rainVeil = VeilImage("Rain veil", canvasObject.transform, StreakTexture());
            snowVeil = VeilImage("Snow veil", canvasObject.transform, FlakeTexture());
        }

        private static RawImage VeilImage(string name, Transform parent, Texture2D texture)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            RawImage image = obj.GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            image.color = new Color(1f, 1f, 1f, 0f);
            obj.SetActive(false);
            return image;
        }

        private void TickWeatherVeil()
        {
            if (rainVeil == null) return;
            float rain = weatherKind == WeatherKind.Rain ? weatherLevel : 0f;
            float snow = weatherKind == WeatherKind.Snow ? weatherLevel : 0f;
            Scroll(rainVeil, rain * 0.55f, new Vector2(0.25f, -2.2f));
            Scroll(snowVeil, snow * 0.8f, new Vector2(0.05f, -0.18f));
        }

        private static void Scroll(RawImage image, float alpha, Vector2 speed)
        {
            bool show = alpha > 0.01f;
            if (image.gameObject.activeSelf != show) image.gameObject.SetActive(show);
            if (!show) return;
            image.color = new Color(1f, 1f, 1f, alpha);
            float tilesX = Screen.width / 256f, tilesY = Screen.height / 256f;
            Rect uv = image.uvRect;
            image.uvRect = new Rect(Mathf.Repeat(uv.x + speed.x * Time.unscaledDeltaTime, 1f), Mathf.Repeat(uv.y + speed.y * Time.unscaledDeltaTime, 1f), tilesX, tilesY);
        }

        // Thin slanted light-blue streaks on a clear background, tileable.
        private static Texture2D StreakTexture()
        {
            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "Rain streaks" };
            Color32[] pixels = new Color32[size * size];
            System.Random random = new System.Random(5);
            for (int s = 0; s < 26; s++)
            {
                int x0 = random.Next(size), y0 = random.Next(size), length = 14 + random.Next(18);
                for (int i = 0; i < length; i++)
                {
                    int x = (x0 + i / 4) % size, y = (y0 + i) % size;
                    byte a = (byte)(150 * Mathf.Sin(Mathf.PI * i / length));
                    pixels[y * size + x] = new Color32(205, 225, 245, a);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        // Soft round flakes, tileable.
        private static Texture2D FlakeTexture()
        {
            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "Snow flakes" };
            Color32[] pixels = new Color32[size * size];
            System.Random random = new System.Random(9);
            for (int f = 0; f < 22; f++)
            {
                int cx = random.Next(size), cy = random.Next(size);
                float radius = 1.5f + (float)random.NextDouble() * 2.5f;
                for (int dy = -5; dy <= 5; dy++)
                for (int dx = -5; dx <= 5; dx++)
                {
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > radius + 1f) continue;
                    int x = (cx + dx + size) % size, y = (cy + dy + size) % size;
                    byte a = (byte)(230 * Mathf.Clamp01(radius + 1f - d));
                    Color32 old = pixels[y * size + x];
                    if (a > old.a) pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}
