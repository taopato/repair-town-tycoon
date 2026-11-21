using UnityEngine;

namespace RepairTown
{
    // Painted treasure chests for the shop reveal: planked body with metal bands, rivets and a lock plate,
    // and a domed lid. Baked once per kind (free / silver / gold) with 2×2 supersampled edges.
    public static class ChestArt
    {
        // wood, silver, gold, iron, diamond (BoxRules kind ids)
        private static readonly Color[] Bases = { new Color(0.66f, 0.43f, 0.24f), new Color(0.62f, 0.70f, 0.80f), new Color(0.98f, 0.74f, 0.22f), new Color(0.44f, 0.47f, 0.52f), new Color(0.42f, 0.84f, 0.98f) };
        private static readonly Color[] Bands = { new Color(0.30f, 0.31f, 0.34f), new Color(0.22f, 0.32f, 0.46f), new Color(0.78f, 0.24f, 0.22f), new Color(0.20f, 0.21f, 0.24f), new Color(0.32f, 0.36f, 0.86f) };
        private static readonly Color[] Locks = { new Color(0.98f, 0.78f, 0.30f), new Color(0.98f, 0.78f, 0.30f), new Color(1f, 0.93f, 0.62f), new Color(0.86f, 0.52f, 0.26f), new Color(1f, 1f, 1f) };
        private static readonly Sprite[] bodies = new Sprite[5];
        private static readonly Sprite[] lids = new Sprite[5];

        public static Sprite Body(int kind)
        {
            kind = Mathf.Clamp(kind, 0, 4);
            if (bodies[kind] == null) bodies[kind] = Bake(256, 160, (x, y) => BodyColour(kind, x, y));
            return bodies[kind];
        }

        public static Sprite Lid(int kind)
        {
            kind = Mathf.Clamp(kind, 0, 4);
            if (lids[kind] == null) lids[kind] = Bake(256, 112, (x, y) => LidColour(kind, x, y));
            return lids[kind];
        }

        private static Color Mul(Color c, float k) { return new Color(Mathf.Min(1f, c.r * k), Mathf.Min(1f, c.g * k), Mathf.Min(1f, c.b * k), 1f); }

        private static bool InBand(float x) { return (x >= 36f && x <= 62f) || (x >= 194f && x <= 220f); }

        // Signed distance to a rounded rectangle (negative inside).
        private static float RoundRect(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f, hx = (x1 - x0) * 0.5f - r, hy = (y1 - y0) * 0.5f - r;
            float qx = Mathf.Abs(x - cx) - hx, qy = Mathf.Abs(y - cy) - hy;
            return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static Color? BodyColour(int k, float x, float y)
        {
            float d = RoundRect(x, y, 6f, 4f, 250f, 156f, 16f);
            if (d > 0f) return null;
            if (d > -6f) return Mul(Bases[k], 0.42f);
            Color c = Color.Lerp(Mul(Bases[k], 0.78f), Mul(Bases[k], 1.08f), y / 160f);
            if (Mathf.Abs(y - 56f) < 2f || Mathf.Abs(y - 104f) < 2f) c = Mul(Bases[k], 0.68f);
            if (InBand(x))
            {
                c = Color.Lerp(Mul(Bands[k], 0.85f), Mul(Bands[k], 1.2f), y / 160f);
                foreach (float bx in new[] { 49f, 207f })
                foreach (float by in new[] { 30f, 80f, 130f })
                    if ((x - bx) * (x - bx) + (y - by) * (y - by) < 20f) c = Mul(Bands[k], 1.7f);
            }
            if (y < 18f) c = Mul(c, 0.82f);
            if (k == 3 && !InBand(x) && (Mathf.Abs(y - 140f) < 7f || Mathf.Abs(y - 24f) < 7f))
            {
                float rx = Mathf.Repeat(x - 10f, 22f) - 11f, ry = Mathf.Abs(y - 140f) < 7f ? y - 140f : y - 24f;
                if (rx * rx + ry * ry < 18f) c = Color.Lerp(Mul(Bases[k], 1.5f), Color.white, ry > 0f ? 0.25f : 0f);
            }
            if (k == 4 && !InBand(x))
            {
                float facet = Mathf.Repeat(x * 0.8f + y, 46f);
                if (facet < 4f) c = Color.Lerp(c, Color.white, 0.45f);
                else if (facet > 30f) c = Mul(c, 0.90f);
                if (Sparkle(x, y, 82f, 120f, 9f) || Sparkle(x, y, 176f, 46f, 7f)) c = Color.white;
            }
            float plate = RoundRect(x, y, 104f, 88f, 152f, 150f, 8f);
            if (plate < 0f)
            {
                c = plate > -4f ? Mul(Locks[k], 0.55f) : Color.Lerp(Mul(Locks[k], 0.85f), Locks[k], (y - 88f) / 62f);
                bool keyhole = (x - 128f) * (x - 128f) + (y - 126f) * (y - 126f) < 49f || (Mathf.Abs(x - 128f) < 3f && y > 104f && y < 126f);
                if (keyhole) c = new Color(0.12f, 0.10f, 0.10f);
            }
            return c;
        }

        private static Color? LidColour(int k, float x, float y)
        {
            bool inBox = x >= 6f && x <= 250f && y >= 2f && y <= 58f;
            float ex = (x - 128f) / 122f, ey = (y - 58f) / 52f;
            bool inCap = y >= 58f && ex * ex + ey * ey <= 1f;
            if (!inBox && !inCap) return null;
            float edge = y >= 58f ? (1f - Mathf.Sqrt(ex * ex + ey * ey)) * 60f : Mathf.Min(x - 6f, 250f - x, y - 2f);
            if (edge < 6f || (y < 58f && Mathf.Min(x - 6f, 250f - x) < 6f) || y < 8f) return Mul(Bases[k], 0.42f);
            Color c = Color.Lerp(Mul(Bases[k], 0.82f), Mul(Bases[k], 1.15f), y / 112f);
            if (y < 18f) c = Color.Lerp(Mul(Bands[k], 0.9f), Bands[k], (y - 8f) / 10f);
            if (InBand(x)) c = Color.Lerp(Mul(Bands[k], 0.85f), Mul(Bands[k], 1.25f), y / 112f);
            if (y > 70f && y < 78f && x > 70f && x < 120f) c = Color.Lerp(c, Color.white, 0.35f);
            if (k == 4)
            {
                // A cut gem on top of the diamond chest's lid.
                float gx = Mathf.Abs(x - 128f), gy = y - 84f;
                if (gy > -16f && gy < 14f && gx < 22f - Mathf.Abs(gy + 1f) * 0.9f) c = gy > 0f ? new Color(0.88f, 0.98f, 1f) : new Color(0.55f, 0.88f, 1f);
                if (Sparkle(x, y, 196f, 88f, 8f)) c = Color.white;
            }
            if (k == 3 && !InBand(x) && Mathf.Abs(y - 40f) < 6f)
            {
                float rx = Mathf.Repeat(x - 10f, 22f) - 11f, ry = y - 40f;
                if (rx * rx + ry * ry < 16f) c = Mul(Bases[k], 1.5f);
            }
            return c;
        }

        // A four-pointed sparkle centred at (cx, cy).
        private static bool Sparkle(float x, float y, float cx, float cy, float r)
        {
            float dx = Mathf.Abs(x - cx), dy = Mathf.Abs(y - cy);
            return (dx < 1.6f && dy < r) || (dy < 1.6f && dx < r) || dx + dy < r * 0.35f;
        }

        private static Sprite Bake(int width, int height, System.Func<float, float, Color?> paint)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color sum = Color.clear;
                int hits = 0;
                for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                {
                    Color? c = paint(x + (sx + 0.5f) * 0.5f, y + (sy + 0.5f) * 0.5f);
                    if (c == null) continue;
                    sum += c.Value;
                    hits++;
                }
                if (hits == 0) { pixels[y * width + x] = new Color32(0, 0, 0, 0); continue; }
                Color avg = sum / hits;
                avg.a = hits / 4f;
                pixels[y * width + x] = avg;
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
