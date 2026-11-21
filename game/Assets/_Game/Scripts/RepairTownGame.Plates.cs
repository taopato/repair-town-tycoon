using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Shop and lot signs as rounded plates (like the UI windows) instead of thin boxes with sharp corners:
    // a coloured frame, a cream face with a soft light at the top, a thin inner line, and a soft shadow behind.
    public sealed partial class RepairTownGame
    {
        private static readonly Dictionary<string, Sprite> plateSprites = new Dictionary<string, Sprite>();

        // Puts a plate of the given size (metres) in the sign's plane, with its shadow just behind it.
        private static void SignPlate(string name, Transform root, Vector2 size, Color accent, Transform parent)
        {
            Sprite sprite = PlateSprite(size, accent);
            PlateRenderer(name + " shadow", root, new Vector3(0.07f, -0.12f, 0.08f), sprite, new Color(0f, 0f, 0f, 0.28f), parent);
            PlateRenderer(name, root, Vector3.zero, sprite, Color.white, parent);
        }

        private static void PlateRenderer(string name, Transform root, Vector3 local, Sprite sprite, Color tint, Transform parent)
        {
            GameObject plate = new GameObject(name, typeof(SpriteRenderer));
            plate.transform.SetParent(parent, false);
            plate.transform.position = root.TransformPoint(local);
            plate.transform.rotation = root.rotation;
            SpriteRenderer renderer = plate.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = tint;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Sprite PlateSprite(Vector2 size, Color accent)
        {
            string key = size.x.ToString("F2") + "x" + size.y.ToString("F2") + "|" + ColorUtility.ToHtmlStringRGB(accent);
            if (plateSprites.TryGetValue(key, out Sprite cached)) return cached;
            const int width = 512;
            int height = Mathf.Max(64, Mathf.RoundToInt(width * size.y / size.x));
            float radius = height * 0.30f, frame = height * 0.10f, line = height * 0.025f;
            Color face = new Color(0.98f, 0.96f, 0.89f);
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float d = RoundedDistance(x + 0.5f, y + 0.5f, width, height, radius);
                float alpha = Mathf.Clamp01(0.5f - d);
                if (alpha <= 0f) { pixels[y * width + x] = new Color32(0, 0, 0, 0); continue; }
                float v = y / (float)height;
                Color c;
                if (d > -frame)
                {
                    // Frame: lighter at the top, darker at the bottom, with a thin shine along its top edge.
                    c = Color.Lerp(Color.Lerp(accent, Color.black, 0.18f), Color.Lerp(accent, Color.white, 0.22f), v);
                    if (d > -2.2f && v > 0.5f) c = Color.Lerp(c, Color.white, 0.35f);
                }
                else
                {
                    c = Color.Lerp(Color.Lerp(face, new Color(0.88f, 0.84f, 0.74f), 0.35f), face, Mathf.Clamp01(v * 1.6f));
                    if (d > -frame - line) c = Color.Lerp(c, accent, 0.35f);
                }
                c.a = alpha;
                pixels[y * width + x] = c;
            }
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), width / size.x);
            plateSprites[key] = sprite;
            return sprite;
        }

        // Signed distance to a rounded rectangle filling width × height (negative inside), in pixels.
        private static float RoundedDistance(float x, float y, float width, float height, float radius)
        {
            float qx = Mathf.Abs(x - width * 0.5f) - (width * 0.5f - radius);
            float qy = Mathf.Abs(y - height * 0.5f) - (height * 0.5f - radius);
            return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }
    }
}
