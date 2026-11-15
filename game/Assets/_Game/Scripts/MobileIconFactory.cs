using UnityEngine;

namespace RepairTown
{
    internal static class MobileIconFactory
    {
        private static readonly Sprite[] Icons = new Sprite[11];
        private static Sprite circle;

        public static Sprite Icon(int kind)
        {
            if (Icons[kind] != null) return Icons[kind];
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.name = "Mobile navigation icon " + kind;
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float ink = 0f;
                    if (kind == 0) // town
                    {
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(13, 31), new Vector2(32, 47), 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(32, 47), new Vector2(51, 31), 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(19, 31), new Vector2(19, 15), 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(45, 31), new Vector2(45, 15), 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(19, 15), new Vector2(45, 15), 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(28, 15), new Vector2(28, 27), 2f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(36, 15), new Vector2(36, 27), 2f));
                    }
                    else if (kind == 1) // goals
                    {
                        ink = Mathf.Max(Ring(p, 32, 32, 20, 2.4f), Ring(p, 32, 32, 11, 2.2f));
                        ink = Mathf.Max(ink, Disc(p, 32, 32, 3.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(30, 34), new Vector2(44, 48), 2f));
                    }
                    else if (kind == 2) // workers
                    {
                        ink = Mathf.Max(Disc(p, 24, 39, 7), Disc(p, 42, 39, 6));
                        ink = Mathf.Max(ink, Ellipse(p, 24, 22, 13, 9));
                        ink = Mathf.Max(ink, Ellipse(p, 43, 22, 10, 8));
                    }
                    else if (kind == 3) // rewards
                    {
                        ink = Mathf.Max(Rect(p, 18, 16, 46, 36, 2.2f), Rect(p, 15, 35, 49, 43, 2.2f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(32, 17), new Vector2(32, 43), 2.1f));
                        ink = Mathf.Max(ink, Ring(p, 25, 48, 5, 2.4f));
                        ink = Mathf.Max(ink, Ring(p, 39, 48, 5, 2.4f));
                    }
                    else if (kind == 4) // station
                    {
                        ink = Mathf.Max(ink, Rect(p, 13, 16, 51, 31, 2.6f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(18, 35), new Vector2(46, 35), 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(22, 35), new Vector2(18, 48), 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(42, 35), new Vector2(46, 48), 2.5f));
                    }
                    else if (kind == 5) // repair speed
                    {
                        ink = Mathf.Max(ink, Ring(p, 32, 32, 20, 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(32, 32), new Vector2(43, 42), 2.8f));
                        ink = Mathf.Max(ink, Disc(p, 32, 32, 3));
                    }
                    else if (kind == 6) // waiting area
                    {
                        ink = Mathf.Max(ink, Disc(p, 18, 40, 5));
                        ink = Mathf.Max(ink, Disc(p, 32, 43, 5));
                        ink = Mathf.Max(ink, Disc(p, 46, 40, 5));
                        ink = Mathf.Max(ink, Ellipse(p, 18, 23, 8, 8));
                        ink = Mathf.Max(ink, Ellipse(p, 32, 25, 8, 8));
                        ink = Mathf.Max(ink, Ellipse(p, 46, 23, 8, 8));
                    }
                    else if (kind == 7) // next workshop
                    {
                        ink = Mathf.Max(ink, Rect(p, 23, 13, 41, 51, 2.7f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(28, 42), new Vector2(36, 42), 1.8f));
                        ink = Mathf.Max(ink, Disc(p, 32, 19, 2.4f));
                    }
                    else if (kind == 8) // coin
                    {
                        ink = Mathf.Max(ink, Ring(p, 32, 32, 20, 3.5f));
                        ink = Mathf.Max(ink, Ring(p, 32, 32, 14, 1.6f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(32, 17), new Vector2(32, 47), 2.3f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(23, 39), new Vector2(40, 39), 2.3f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(24, 25), new Vector2(39, 25), 2.3f));
                    }
                    else if (kind == 9) // diamond
                    {
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(12, 39), new Vector2(22, 49), 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(22, 49), new Vector2(42, 49), 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(42, 49), new Vector2(52, 39), 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(12, 39), new Vector2(32, 14), 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(32, 14), new Vector2(52, 39), 2.5f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(12, 39), new Vector2(52, 39), 2.1f));
                    }
                    else // sound
                    {
                        ink = Mathf.Max(ink, Rect(p, 14, 27, 25, 37, 2.3f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(25, 27), new Vector2(36, 18), 2.2f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(36, 18), new Vector2(36, 46), 2.2f));
                        ink = Mathf.Max(ink, Stroke(p, new Vector2(36, 46), new Vector2(25, 37), 2.2f));
                        ink = Mathf.Max(ink, Ring(p, 34, 32, 13, 2.1f) * (p.x > 40 ? 1 : 0));
                        ink = Mathf.Max(ink, Ring(p, 34, 32, 20, 2.1f) * (p.x > 46 ? 1 : 0));
                    }
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(ink)));
                }
            }
            texture.Apply(false, true);
            Icons[kind] = Sprite.Create(texture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64);
            return Icons[kind];
        }

        public static Sprite Circle()
        {
            if (circle != null) return circle;
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.name = "Mobile navigation badge";
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                    texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(30f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32)))));
            texture.Apply(false, true);
            circle = Sprite.Create(texture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64);
            return circle;
        }

        private static float Disc(Vector2 p, float x, float y, float radius) => Mathf.Clamp01(radius + 0.5f - Vector2.Distance(p, new Vector2(x, y)));
        private static float Ring(Vector2 p, float x, float y, float radius, float width) => Mathf.Clamp01(width + 0.5f - Mathf.Abs(Vector2.Distance(p, new Vector2(x, y)) - radius));
        private static float Stroke(Vector2 p, Vector2 a, Vector2 b, float width)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Mathf.Clamp01(width + 0.5f - Vector2.Distance(p, a + ab * t));
        }
        private static float Ellipse(Vector2 p, float x, float y, float width, float height)
        {
            float distance = new Vector2((p.x - x) / width, (p.y - y) / height).magnitude;
            return Mathf.Clamp01((1f - distance) * Mathf.Min(width, height));
        }
        private static float Rect(Vector2 p, float left, float bottom, float right, float top, float width)
        {
            if (p.x < left - 1 || p.x > right + 1 || p.y < bottom - 1 || p.y > top + 1) return 0;
            float edge = Mathf.Min(Mathf.Min(Mathf.Abs(p.x - left), Mathf.Abs(p.x - right)), Mathf.Min(Mathf.Abs(p.y - bottom), Mathf.Abs(p.y - top)));
            return Mathf.Clamp01(width + 0.5f - edge);
        }
    }
}
