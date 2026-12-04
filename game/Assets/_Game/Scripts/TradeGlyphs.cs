using System;

namespace RepairTown
{
    // The trade symbol of each workshop on a 128×128 grid (y up): washing machine, phone, laptop, bicycle.
    // Plain maths so the shapes can be previewed outside Unity; TradeArt turns them into badge sprites.
    public static class TradeGlyphs
    {
        public const int Appliance = 0, Phone = 1, Laptop = 2, Bicycle = 3, Television = 4;

        // True where the white symbol is drawn.
        public static bool Inside(int kind, float x, float y)
        {
            switch (kind)
            {
                case Appliance: return Washer(x, y);
                case Phone: return PhoneShape(x, y);
                case Laptop: return LaptopShape(x, y);
                case Television:
                    return (RoundRect(x, y, 22f, 34f, 106f, 96f, 10f)
                        && !RoundRect(x, y, 31f, 43f, 97f, 87f, 5f))
                        || Seg(x, y, 64f, 34f, 64f, 23f, 3f)
                        || Seg(x, y, 46f, 22f, 82f, 22f, 4f);
                default: return Bike(x, y);
            }
        }

        private static bool Washer(float x, float y)
        {
            bool body = RoundRect(x, y, 30f, 18f, 98f, 108f, 9f);
            bool panelLine = y >= 84f && y <= 88f && x >= 30f && x <= 98f;
            bool knob = Disc(x, y, 84f, 97f, 4.5f);
            bool light = Disc(x, y, 72f, 97f, 3f);
            float d = Dist(x, y, 64f, 52f);
            bool doorRing = d >= 20f && d <= 26f;
            bool glassShine = Seg(x, y, 54f, 44f, 62f, 62f, 2.6f);
            return body && !panelLine && !knob && !light && !doorRing && !glassShine;
        }

        private static bool PhoneShape(float x, float y)
        {
            bool body = RoundRect(x, y, 40f, 10f, 88f, 118f, 10f);
            bool screen = RoundRect(x, y, 46f, 26f, 82f, 102f, 3f);
            bool button = Disc(x, y, 64f, 18f, 4.5f);
            bool speaker = RoundRect(x, y, 56f, 107f, 72f, 111f, 2f);
            // A small wrench on the screen.
            bool wrenchHead = Disc(x, y, 58f, 74f, 8f) && !Disc(x, y, 54f, 79f, 4.5f);
            bool wrenchHandle = Seg(x, y, 58f, 74f, 72f, 50f, 3.6f);
            bool tool = wrenchHead || wrenchHandle;
            return (body && !screen && !button && !speaker) || (screen && tool);
        }

        private static bool LaptopShape(float x, float y)
        {
            bool lid = RoundRect(x, y, 28f, 46f, 100f, 106f, 6f);
            bool screen = RoundRect(x, y, 35f, 53f, 93f, 99f, 2f);
            bool baseDeck = Trapezoid(x, y, 30f, 98f, 16f, 112f, 30f, 42f);
            bool notch = x >= 56f && x <= 72f && y >= 38f && y <= 42f;
            // A lightning bolt on the screen: power fixed.
            bool bolt = InTri(x, y, 66f, 94f, 52f, 72f, 64f, 72f) || InTri(x, y, 62f, 78f, 76f, 78f, 60f, 56f);
            return (lid && !screen) || (baseDeck && !notch) || (screen && bolt);
        }

        private static bool Bike(float x, float y)
        {
            bool rear = Ring(x, y, 34f, 44f, 19f, 5f);
            bool front = Ring(x, y, 94f, 44f, 19f, 5f);
            bool hubs = Disc(x, y, 34f, 44f, 4f) || Disc(x, y, 94f, 44f, 4f);
            const float w = 3.4f;
            bool frame = Seg(x, y, 34f, 44f, 58f, 44f, w) || Seg(x, y, 58f, 44f, 80f, 72f, w) || Seg(x, y, 50f, 72f, 80f, 72f, w)
                || Seg(x, y, 34f, 44f, 50f, 72f, w) || Seg(x, y, 50f, 72f, 58f, 44f, w) || Seg(x, y, 94f, 44f, 80f, 72f, w);
            bool seat = Seg(x, y, 50f, 72f, 46f, 84f, w) || RoundRect(x, y, 36f, 83f, 56f, 89f, 3f);
            bool bars = Seg(x, y, 80f, 72f, 84f, 88f, w) || Seg(x, y, 78f, 90f, 92f, 90f, w);
            bool crank = Ring(x, y, 58f, 44f, 6f, 2.8f);
            return rear || front || hubs || frame || seat || bars || crank;
        }

        // ---------- helpers ----------

        private static float Dist(float x, float y, float cx, float cy) { float dx = x - cx, dy = y - cy; return (float)Math.Sqrt(dx * dx + dy * dy); }
        private static bool Disc(float x, float y, float cx, float cy, float r) { return Dist(x, y, cx, cy) <= r; }
        private static bool Ring(float x, float y, float cx, float cy, float r, float width) { float d = Dist(x, y, cx, cy); return d <= r + width * 0.5f && d >= r - width * 0.5f; }

        private static bool RoundRect(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            if (x < x0 || x > x1 || y < y0 || y > y1) return false;
            float cx = Math.Max(x0 + r, Math.Min(x, x1 - r));
            float cy = Math.Max(y0 + r, Math.Min(y, y1 - r));
            return Dist(x, y, cx, cy) <= r;
        }

        private static bool Seg(float x, float y, float ax, float ay, float bx, float by, float halfWidth)
        {
            float vx = bx - ax, vy = by - ay;
            float t = Math.Max(0f, Math.Min(1f, ((x - ax) * vx + (y - ay) * vy) / (vx * vx + vy * vy)));
            return Dist(x, y, ax + vx * t, ay + vy * t) <= halfWidth;
        }

        // Wider at the bottom (y0) than at the top (y1).
        private static bool Trapezoid(float x, float y, float topLeft, float topRight, float bottomLeft, float bottomRight, float y0, float y1)
        {
            if (y < y0 || y > y1) return false;
            float t = (y - y0) / (y1 - y0);
            float left = bottomLeft + (topLeft - bottomLeft) * t, right = bottomRight + (topRight - bottomRight) * t;
            return x >= left && x <= right;
        }

        private static bool InTri(float x, float y, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d1 = (x - bx) * (ay - by) - (ax - bx) * (y - by);
            float d2 = (x - cx) * (by - cy) - (bx - cx) * (y - cy);
            float d3 = (x - ax) * (cy - ay) - (cx - ax) * (y - ay);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }
    }
}
