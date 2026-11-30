using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Oval enamel signs read as part of the town instead of floating rectangular UI cards.
    public sealed partial class RepairTownGame
    {
        private static readonly Dictionary<string, Sprite> plateSprites = new Dictionary<string, Sprite>();

        // Puts a banner board of the given size (metres) in the sign's plane, with a soft shadow behind it.
        private static void SignPlate(string name, Transform root, Vector2 size, Color accent, Transform parent)
        {
            SignPlate(name, root, size, accent, parent, Vector3.zero);
        }

        private static void SignPlate(string name, Transform root, Vector2 size, Color accent, Transform parent, Vector3 offset)
        {
            Sprite sprite = PlateSprite(size, accent);
            PlateRenderer(name + " shadow", root, offset + new Vector3(0.06f, -0.12f, 0.08f), sprite, new Color(0f, 0f, 0f, 0.3f), parent);
            PlateRenderer(name, root, offset, sprite, Color.white, parent);
        }

        // Cream ribbon with a dark rim, for the company name over the top edge of a sign.
        private static void BannerPlate(string name, Transform root, Vector2 size, Vector3 offset, Transform parent)
        {
            PlateRenderer(name, root, offset, BannerSprite(size, new Color(1f, 0.96f, 0.84f), true), Color.white, parent);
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

        private static Sprite PlateSprite(Vector2 size, Color accent) { return BannerSprite(size, accent, false); }

        // A chunky mobile-game banner: dark rim, a darker lip along the bottom (it reads as a thick 3D board),
        // a face that is lighter at the top, a glossy band and a thin bright line under the top edge.
        private static Sprite BannerSprite(Vector2 size, Color accent, bool light)
        {
            string key = size.x.ToString("F2") + "x" + size.y.ToString("F2") + "|" + ColorUtility.ToHtmlStringRGB(accent) + (light ? "L" : "");
            if (plateSprites.TryGetValue(key, out Sprite cached)) return cached;
            const int width = 768;
            int height = Mathf.Max(64, Mathf.RoundToInt(width * size.y / size.x));
            float radius = height * 0.42f;
            float rim = height * 0.075f;
            float lip = height * (light ? 0.08f : 0.13f);
            Color outline = new Color(0.07f, 0.10f, 0.16f);
            Color top = light ? accent : Color.Lerp(accent, Color.white, 0.30f);
            Color bottom = light ? Color.Lerp(accent, new Color(0.85f, 0.72f, 0.50f), 0.6f) : Color.Lerp(accent, Color.black, 0.08f);
            Color lipColor = Color.Lerp(light ? bottom : accent, Color.black, 0.42f);
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color sum = Color.clear;
                for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                {
                    float px = x + 0.25f + sx * 0.5f, py = y + 0.25f + sy * 0.5f;
                    float outer = RoundRectDistance(px, py, 0f, 0f, width, height, radius);
                    if (outer > 0f) continue;
                    Color c = outline;
                    float body = RoundRectDistance(px, py, rim, rim, width - rim, height - rim, radius - rim);
                    if (body <= 0f)
                    {
                        float face = RoundRectDistance(px, py, rim, rim + lip, width - rim, height - rim, radius - rim);
                        if (face > 0f) c = lipColor;
                        else
                        {
                            float v = (py - rim - lip) / Mathf.Max(1f, height - 2f * rim - lip); // 0 bottom .. 1 top
                            c = Color.Lerp(bottom, top, v);
                            if (v > 0.55f && RoundRectDistance(px, py, rim * 2.2f, rim, width - rim * 2.2f, height - rim * 1.9f, radius - rim * 1.6f) <= 0f)
                                c = Color.Lerp(c, Color.white, 0.18f);
                            if (face > -rim * 0.45f && v > 0.5f) c = Color.Lerp(c, Color.white, 0.45f);
                        }
                    }
                    sum += c;
                }
                sum /= 4f;
                pixels[y * width + x] = sum;
            }
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), width / size.x);
            plateSprites[key] = sprite;
            return sprite;
        }

        // Signed distance to a rounded rectangle (negative inside), in pixels.
        private static float RoundRectDistance(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            r = Mathf.Max(0f, Mathf.Min(r, Mathf.Min(x1 - x0, y1 - y0) * 0.5f));
            float cx = Mathf.Clamp(x, x0 + r, x1 - r), cy = Mathf.Clamp(y, y0 + r, y1 - r);
            float dx = x - cx, dy = y - cy;
            float outside = Mathf.Sqrt(dx * dx + dy * dy) - r;
            if (x > x0 + r && x < x1 - r && y > y0 && y < y1) return Mathf.Max(y0 - y, y - y1);
            if (y > y0 + r && y < y1 - r && x > x0 && x < x1) return Mathf.Max(x0 - x, x - x1);
            return outside;
        }

        // Approximate signed distance to an ellipse, in pixels (negative inside).
        private static float OvalDistance(float x, float y, float width, float height)
        {
            float nx = (x - width * 0.5f) / (width * 0.5f - 2f);
            float ny = (y - height * 0.5f) / (height * 0.5f - 2f);
            return (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * height * 0.5f;
        }
    }
}
