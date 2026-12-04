using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Company badge art: 6 shapes, 8 emblems and 10 colours drawn from signed distance fields.
    public static class LogoArt
    {
        public const int ShapeCount = 12;
        public const int EmblemCount = 24;
        // Emblem order keeps old saves close: 0 workbench->crossed tools, 1 gauge->bolt, 2 house, 3 phone, 4 coin->gear, 5 diamond->wrench.
        public const int CrossedTools = 0, Bolt = 1, House = 2, Phone = 3, Gear = 4, Wrench = 5, Television = 6, Wheel = 7;

        // The first six are the original logo colours; navy, crimson, rose and charcoal were added.
        public static readonly Color[] Colors =
        {
            new Color(0.93f, 0.44f, 0.33f), new Color(0.20f, 0.66f, 0.66f), new Color(0.38f, 0.58f, 0.77f), new Color(0.50f, 0.48f, 0.72f), new Color(0.96f, 0.71f, 0.22f),
            new Color(0.30f, 0.62f, 0.42f), new Color(0.17f, 0.29f, 0.50f), new Color(0.80f, 0.22f, 0.28f), new Color(0.90f, 0.45f, 0.62f), new Color(0.29f, 0.33f, 0.39f)
        };

        private static readonly Color Gold = new Color(1f, 0.82f, 0.34f);
        private const float Outline = 0.09f, RimOuter = 0.13f, RimInner = 0.175f, ShadowDrop = 0.06f;
        private static readonly float[] EmblemScale = { 0.56f, 0.50f, 0.58f, 0.52f, 0.52f, 0.46f, 0.48f, 0.52f, 0.47f, 0.48f, 0.49f, 0.50f };
        private static readonly float[] EmblemOffset = { 0f, 0.05f, 0f, 0f, 0f, 0.16f, 0f, 0f, 0f, 0.05f, 0f, 0f };
        private const int ShapeSize = 192, EmblemSize = 128, RingSize = 96;

        private static readonly Sprite[] baseSprites = new Sprite[ShapeCount], faceSprites = new Sprite[ShapeCount], rimSprites = new Sprite[ShapeCount];
        private static readonly Sprite[] ringSprites = new Sprite[ShapeCount], emblemSprites = new Sprite[EmblemCount];
        private static Sprite ribbonSprite;

        private static readonly float[] Ribbon = { -0.98f, -0.30f, -0.84f, -0.48f, -0.98f, -0.66f, 0.98f, -0.66f, 0.84f, -0.48f, 0.98f, -0.30f };
        private static readonly float[] Shield = ShieldPolygon();
        private static readonly float[] Hexagon = RegularPolygon(6, 0.90f, Mathf.PI / 2f);
        private static readonly float[] Star = StarPolygon();
        private static readonly float[] DiamondBadge = RegularPolygon(4, 0.90f, Mathf.PI * 0.5f);
        private static readonly float[] OctagonBadge = RegularPolygon(8, 0.90f, Mathf.PI / 8f);
        private static readonly float[] PentagonBadge = RegularPolygon(5, 0.90f, Mathf.PI * 0.5f);
        private static readonly float[] Crown = { -0.92f,-0.58f, -0.83f,0.55f, -0.38f,0.18f, 0f,0.77f, 0.38f,0.18f, 0.83f,0.55f, 0.92f,-0.58f };
        private static readonly float[] ScrewdriverTip = { 0.72f, 0.085f, 0.94f, 0.03f, 0.94f, -0.03f, 0.72f, -0.085f };
        private static readonly float[] BoltShape = { 0.30f, 0.96f, -0.58f, -0.06f, -0.06f, -0.06f, -0.30f, -0.96f, 0.58f, 0.10f, 0.06f, 0.10f };
        private static readonly float[] GearTooth = { 0.48f, 0.20f, 0.88f, 0.13f, 0.88f, -0.13f, 0.48f, -0.20f };
        private static readonly float[] Roof = { -0.96f, 0.06f, 0.96f, 0.06f, 0f, 0.90f };

        public static Color MainColor(int colour) => Colors[Mathf.Clamp(colour, 0, Colors.Length - 1)];

        // Darker outer band of the badge.
        public static Color EdgeColor(int colour)
        {
            Color c = MainColor(colour);
            return new Color(c.r * 0.62f, c.g * 0.62f, c.b * 0.66f);
        }

        // Gold rim on dark badges, white on light ones.
        public static Color RimColor(int colour)
        {
            Color c = MainColor(colour);
            return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b < 0.42f ? Gold : Color.white;
        }

        public static Sprite Base(int shape) { BuildShape(ref shape); return baseSprites[shape]; }
        public static Sprite Face(int shape) { BuildShape(ref shape); return faceSprites[shape]; }
        public static Sprite Rim(int shape) { BuildShape(ref shape); return rimSprites[shape]; }

        // Thick outline of a shape, used as the selection ring in the logo maker.
        public static Sprite SelectRing(int shape)
        {
            shape = Mathf.Clamp(shape, 0, ShapeCount - 1);
            if (ringSprites[shape] != null) return ringSprites[shape];
            float px = 2f / RingSize;
            ringSprites[shape] = MakeSprite(RingSize, (u, v) =>
            {
                float d = ShapeDistance(shape, u, v);
                return new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Min(0.5f - d / px, 0.5f + (d + 0.14f) / px)));
            });
            return ringSprites[shape];
        }

        public static Sprite Emblem(int emblem)
        {
            emblem = Mathf.Clamp(emblem, 0, EmblemCount - 1);
            if (emblemSprites[emblem] != null) return emblemSprites[emblem];
            float px = 2f / EmblemSize;
            emblemSprites[emblem] = MakeSprite(EmblemSize, (u, v) => new Color(1f, 1f, 1f, Coverage(EmblemDistance(emblem, u, v), px)));
            return emblemSprites[emblem];
        }

        // Banner with notched tails; sliced so the name label can stretch.
        public static Sprite RibbonLabel()
        {
            if (ribbonSprite != null) return ribbonSprite;
            const int width = 256, height = 64;
            float[] shape = { 2f, 60f, 254f, 60f, 230f, 32f, 254f, 4f, 2f, 4f, 26f, 32f };
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Logo ribbon" };
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float d = PolygonDistance(x + 0.5f, y + 0.5f, shape);
                float shade = x < 44 || x >= width - 44 ? 0.78f : 0.92f + 0.08f * y / height;
                byte v = (byte)(255f * shade);
                pixels[y * width + x] = new Color32(v, v, v, (byte)(255f * Mathf.Clamp01(0.5f - d)));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            ribbonSprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(46f, 0f, 46f, 0f));
            return ribbonSprite;
        }

        // Builds edge, face, rim and emblem layers that fill the parent; returns them for Paint.
        public static Image[] Compose(RectTransform parent, float size)
        {
            Image[] parts = new Image[4];
            string[] names = { "Logo edge", "Logo face", "Logo rim", "Logo emblem" };
            for (int i = 0; i < parts.Length; i++)
            {
                GameObject layer = new GameObject(names[i], typeof(RectTransform), typeof(Image));
                layer.transform.SetParent(parent, false);
                RectTransform rect = layer.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                parts[i] = layer.GetComponent<Image>();
                parts[i].raycastTarget = false;
            }
            Shadow drop = parts[0].gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0.04f, 0.10f, 0.15f, 0.35f);
            drop.effectDistance = new Vector2(0f, -Mathf.Max(1.5f, size * 0.04f));
            Shadow emblemShadow = parts[3].gameObject.AddComponent<Shadow>();
            emblemShadow.effectColor = new Color(0f, 0f, 0f, 0.30f);
            emblemShadow.effectDistance = new Vector2(0f, -Mathf.Max(1f, size * ShadowDrop * 0.5f));
            return parts;
        }

        public static void Paint(Image[] parts, int shape, int colour, int emblem, int accent = 0)
        {
            if (parts == null || parts[0] == null) return;
            shape = Mathf.Clamp(shape, 0, ShapeCount - 1);
            parts[0].sprite = Base(shape);
            parts[0].color = EdgeColor(colour);
            parts[1].sprite = Face(shape);
            parts[1].color = MainColor(colour);
            parts[2].sprite = Rim(shape);
            Color rim = RimColor(colour);
            parts[2].color = new Color(rim.r, rim.g, rim.b, 0.85f);
            parts[3].sprite = Emblem(emblem);
            parts[3].color = EmblemTint(accent);
            float half = EmblemScale[shape] * 0.5f, centre = 0.5f + EmblemOffset[shape] * 0.5f;
            RectTransform rect = parts[3].rectTransform;
            Vector2 min = new Vector2(0.5f - half, centre - half);
            if (rect.anchorMin == min) return;
            rect.anchorMin = min;
            rect.anchorMax = new Vector2(0.5f + half, centre + half);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // Bakes the whole badge into one transparent texture (for 3D signs and materials).
        public static Texture2D RenderToTexture(int shape, int colour, int emblem, int size, int accent = 0)
        {
            shape = Mathf.Clamp(shape, 0, ShapeCount - 1);
            emblem = Mathf.Clamp(emblem, 0, EmblemCount - 1);
            size = Mathf.Max(8, size);
            Color main = MainColor(colour), edge = EdgeColor(colour), rim = RimColor(colour);
            float px = 2f / size, scale = EmblemScale[shape], offset = EmblemOffset[shape];
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Company logo" };
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) * px - 1f, v = (y + 0.5f) * px - 1f;
                float d = ShapeDistance(shape, u, v);
                Color c = Over(Color.clear, edge, Coverage(d, px));
                c = Over(c, main * FaceShade(shape, u, v), Coverage(d + Outline, px));
                c = Over(c, rim, 0.85f * RimBand(d, px));
                c = Over(c, Color.black, 0.30f * Coverage(EmblemDistance(emblem, u / scale, (v + ShadowDrop - offset) / scale) * scale, px));
                c = Over(c, EmblemTint(accent), Coverage(EmblemDistance(emblem, u / scale, (v - offset) / scale) * scale, px));
                pixels[y * size + x] = c;
            }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        private static Color EmblemTint(int accent) => accent <= 0 ? Color.white : Color.Lerp(MainColor(accent - 1), Color.white, 0.20f);

        private static Color Over(Color under, Color top, float alpha)
        {
            if (alpha <= 0f) return under;
            float a = alpha + under.a * (1f - alpha);
            Color mixed = (top * alpha + under * under.a * (1f - alpha)) / a;
            mixed.a = a;
            return mixed;
        }

        private static void BuildShape(ref int shape)
        {
            shape = Mathf.Clamp(shape, 0, ShapeCount - 1);
            if (baseSprites[shape] != null) return;
            float px = 2f / ShapeSize;
            Color32[] fill = new Color32[ShapeSize * ShapeSize], face = new Color32[fill.Length], rim = new Color32[fill.Length];
            for (int y = 0; y < ShapeSize; y++)
            for (int x = 0; x < ShapeSize; x++)
            {
                float u = (x + 0.5f) * px - 1f, v = (y + 0.5f) * px - 1f, d = ShapeDistance(shape, u, v);
                byte shade = (byte)(255f * FaceShade(shape, u, v));
                fill[y * ShapeSize + x] = new Color32(255, 255, 255, (byte)(255f * Coverage(d, px)));
                face[y * ShapeSize + x] = new Color32(shade, shade, shade, (byte)(255f * Coverage(d + Outline, px)));
                rim[y * ShapeSize + x] = new Color32(255, 255, 255, (byte)(255f * RimBand(d, px)));
            }
            baseSprites[shape] = SpriteFrom(ShapeSize, fill);
            faceSprites[shape] = SpriteFrom(ShapeSize, face);
            rimSprites[shape] = SpriteFrom(ShapeSize, rim);
        }

        private static Sprite MakeSprite(int size, System.Func<float, float, Color> pixel)
        {
            Color32[] pixels = new Color32[size * size];
            float px = 2f / size;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = pixel((x + 0.5f) * px - 1f, (y + 0.5f) * px - 1f);
            return SpriteFrom(size, pixels);
        }

        private static Sprite SpriteFrom(int size, Color32[] pixels)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Logo art" };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static float Coverage(float distance, float pixel) => Mathf.Clamp01(0.5f - distance / pixel);
        private static float RimBand(float d, float pixel) => Mathf.Clamp01(Mathf.Min(0.5f + (d + RimInner) / pixel, 0.5f - (d + RimOuter) / pixel));

        // Face gets darker towards the bottom; the banner ribbon is darker still with a seam where it crosses the disc.
        private static float FaceShade(int shape, float x, float y)
        {
            float shade = 0.84f + 0.16f * Mathf.Clamp01((y + 1f) * 0.5f);
            if (shape != 5) return shade;
            float ribbon = PolygonDistance(x, y, Ribbon);
            if (ribbon < 0f) shade *= 0.84f;
            if (Mathf.Abs(ribbon) < 0.03f && Circle(x, y, 0f, 0.10f, 0.84f) < -Outline) shade *= 0.62f;
            return shade;
        }

        private static float ShapeDistance(int shape, float x, float y)
        {
            switch (shape)
            {
                case 1: return PolygonDistance(x, y, Shield) - 0.06f;
                case 2: return Box(x, y, 0f, 0f, 0.90f, 0.90f, 0.26f);
                case 3: return PolygonDistance(x, y, Hexagon) - 0.07f;
                case 4: return PolygonDistance(x, y, Star) - 0.04f;
                case 5: return Mathf.Min(Circle(x, y, 0f, 0.10f, 0.84f), PolygonDistance(x, y, Ribbon) - 0.02f);
                case 6: return PolygonDistance(x, y, DiamondBadge) - 0.05f;
                case 7: return PolygonDistance(x, y, OctagonBadge) - 0.04f;
                case 8: return Box(x, y, 0f, 0f, 0.92f, 0.68f, 0.30f);
                case 9: return PolygonDistance(x, y, PentagonBadge) - 0.05f;
                case 10: return Box(x, y, 0f, 0f, 0.68f, 0.92f, 0.30f);
                case 11: return Mathf.Sqrt(x * x + 1.6f * y * y) - 0.93f;
                default: return Circle(x, y, 0f, 0f, 0.94f);
            }
        }

        private static float EmblemDistance(int emblem, float x, float y)
        {
            switch (emblem)
            {
                case CrossedTools:
                {
                    Vector2 w = Rotate(x, y, 45f) / 1.1f, s = Rotate(x, y, 135f) / 1.1f;
                    float wrench = WrenchFrame(w.x, w.y) * 1.1f, screwdriver = ScrewdriverFrame(s.x, s.y) * 1.1f;
                    return Mathf.Min(Mathf.Max(wrench, -(screwdriver - 0.07f)), screwdriver);
                }
                case Bolt: return PolygonDistance(x, y, BoltShape) - 0.03f;
                case House:
                {
                    float roof = PolygonDistance(x, y, Roof) - 0.04f;
                    float d = Mathf.Min(roof, Box(x, y, 0.55f, 0.56f, 0.11f, 0.22f, 0.02f));
                    float body = Mathf.Max(Box(x, y, 0f, -0.50f, 0.68f, 0.42f, 0.06f), -(roof - 0.10f));
                    body = Mathf.Max(body, -Box(x, y, 0f, -0.66f, 0.17f, 0.32f, 0.06f));
                    body = Mathf.Max(body, -Box(x, y, -0.41f, -0.36f, 0.13f, 0.13f, 0.03f));
                    body = Mathf.Max(body, -Box(x, y, 0.41f, -0.36f, 0.13f, 0.13f, 0.03f));
                    return Mathf.Min(d, body);
                }
                case Phone:
                {
                    float d = Box(x, y, 0f, 0f, 0.52f, 0.94f, 0.18f);
                    d = Mathf.Max(d, -Box(x, y, 0f, 0.05f, 0.39f, 0.64f, 0.05f));
                    d = Mathf.Max(d, -Circle(x, y, 0f, -0.78f, 0.085f));
                    d = Mathf.Max(d, -Segment(x, y, -0.12f, 0.81f, 0.12f, 0.81f, 0.035f));
                    float crack = Mathf.Min(Segment(x, y, 0.16f, 0.62f, -0.06f, 0.30f, 0.035f), Mathf.Min(Segment(x, y, -0.06f, 0.30f, 0.14f, 0.06f, 0.035f), Segment(x, y, 0.14f, 0.06f, -0.10f, -0.26f, 0.035f)));
                    return Mathf.Min(d, crack);
                }
                case Gear:
                {
                    Vector2 p = Polar(x, y, 8);
                    float r = Mathf.Sqrt(x * x + y * y);
                    float d = Mathf.Min(r - 0.62f, PolygonDistance(p.x, p.y, GearTooth) - 0.04f);
                    return Mathf.Max(d, -(r - 0.26f));
                }
                case Wrench:
                {
                    Vector2 w = Rotate(x, y, 45f) / 1.22f;
                    return WrenchFrame(w.x, w.y) * 1.22f;
                }
                case Television:
                {
                    float d = Mathf.Max(Box(x, y, 0f, -0.10f, 0.90f, 0.58f, 0.16f), -Box(x, y, 0f, -0.10f, 0.71f, 0.41f, 0.10f));
                    d = Mathf.Min(d, Mathf.Min(Segment(x, y, 0f, 0.50f, -0.36f, 0.92f, 0.055f), Segment(x, y, 0f, 0.50f, 0.36f, 0.92f, 0.055f)));
                    return Mathf.Min(d, Mathf.Min(Segment(x, y, -0.52f, -0.70f, -0.62f, -0.90f, 0.065f), Segment(x, y, 0.52f, -0.70f, 0.62f, -0.90f, 0.065f)));
                }
                case 8: return PolygonDistance(x, y, Star);
                case 9: return PolygonDistance(x, y, Crown);
                case 10: return PolygonDistance(x, y, Shield);
                case 11: return Mathf.Min(Segment(x, y, 0f, -0.80f, 0f, 0.80f, 0.13f), Segment(x, y, -0.80f, 0f, 0.80f, 0f, 0.13f));
                case 12: return Mathf.Min(Segment(x, y, -0.72f, 0.0f, 0.72f, 0f, 0.18f), Box(x, y, 0.6f, -0.27f, 0.25f, 0.3f, 0.05f));
                case 13: return Mathf.Min(Box(x, y, 0f, -0.38f, 0.78f, 0.34f, 0.11f), Box(x, y, 0f, 0.15f, 0.46f, 0.4f, 0.10f));
                case 14: return Mathf.Min(Box(x, y, 0f, 0.15f, 0.82f, 0.40f, 0.10f), Segment(x, y, 0f, -0.68f, 0f, -0.22f, 0.14f));
                case 15: return Mathf.Max(Box(x, y, 0f, -0.10f, 0.86f, 0.50f, 0.15f), -Box(x, y, 0f, -0.10f, 0.64f, 0.29f, 0.08f));
                case 16: return Mathf.Min(Circle(x, y, -0.38f, -0.35f, 0.31f), Circle(x, y, 0.38f, -0.35f, 0.31f));
                case 17: return Mathf.Min(Segment(x, y, -0.65f, -0.52f, 0.63f, 0.55f, 0.11f), Circle(x, y, 0.58f, 0.52f, 0.29f));
                case 18: return Mathf.Min(Box(x, y, 0f, -0.22f, 0.48f, 0.63f, 0.09f), Box(x, y, 0f, 0.54f, 0.25f, 0.16f, 0.04f));
                case 19: return Mathf.Min(Box(x, y, 0f, 0.1f, 0.53f, 0.43f, 0.13f), Segment(x, y, 0f, -0.18f, 0f, -0.88f, 0.11f));
                case 20: return Mathf.Max(Circle(x, y, 0f, 0f, 0.79f), -Circle(x, y, 0.37f, 0.23f, 0.70f));
                case 21: return Mathf.Min(Box(x, y, 0f, -0.14f, 0.76f, 0.46f, 0.11f), Mathf.Abs(Circle(x, y, 0f, 0.42f, 0.39f)) - 0.11f);
                case 22: return Mathf.Min(Segment(x, y, -0.68f, -0.08f, -0.25f, -0.51f, 0.11f), Segment(x, y, -0.25f, -0.51f, 0.69f, 0.55f, 0.11f));
                case 23: return Mathf.Min(PolygonDistance(x, y, DiamondBadge) + 0.11f, Circle(x, y, 0f, 0f, 0.17f));
                default:
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    Vector2 p = Polar(x, y, 8);
                    return Mathf.Min(Mathf.Abs(r - 0.80f) - 0.13f, Mathf.Min(r - 0.17f, Segment(p.x, p.y, 0f, 0f, 0.72f, 0f, 0.05f)));
                }
            }
        }

        // Wrench lying along +x: open jaw on the right, ring on the left.
        private static float WrenchFrame(float x, float y)
        {
            float d = Mathf.Min(Segment(x, y, -0.62f, 0f, 0.40f, 0f, 0.13f), Mathf.Min(Circle(x, y, 0.62f, 0f, 0.33f), Circle(x, y, -0.70f, 0f, 0.22f)));
            d = Mathf.Max(d, -Box(x, y, 0.90f, 0f, 0.26f, 0.115f, 0f));
            d = Mathf.Max(d, -Circle(x, y, 0.66f, 0f, 0.115f));
            return Mathf.Max(d, -Circle(x, y, -0.70f, 0f, 0.09f));
        }

        // Screwdriver lying along +x: handle on the left, tip on the right.
        private static float ScrewdriverFrame(float x, float y)
        {
            float d = Box(x, y, -0.60f, 0f, 0.32f, 0.18f, 0.12f);
            d = Mathf.Min(d, Box(x, y, -0.22f, 0f, 0.07f, 0.12f, 0.02f));
            d = Mathf.Min(d, Box(x, y, 0.28f, 0f, 0.46f, 0.07f, 0f));
            return Mathf.Min(d, PolygonDistance(x, y, ScrewdriverTip));
        }

        private static Vector2 Rotate(float x, float y, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(x * c + y * s, -x * s + y * c);
        }

        // Folds a point into the first of count equal angular sectors.
        private static Vector2 Polar(float x, float y, int count)
        {
            float step = Mathf.PI * 2f / count;
            return Rotate(x, y, Mathf.Round(Mathf.Atan2(y, x) / step) * step * Mathf.Rad2Deg);
        }

        private static float Circle(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

        private static float Box(float x, float y, float cx, float cy, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(x - cx) - hx + r, qy = Mathf.Abs(y - cy) - hy + r;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static float Segment(float x, float y, float ax, float ay, float bx, float by, float r)
        {
            float pax = x - ax, pay = y - ay, bax = bx - ax, bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
            float dx = pax - bax * h, dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        // Signed distance to a polygon given as x,y pairs; negative inside.
        private static float PolygonDistance(float x, float y, float[] v)
        {
            float d = (x - v[0]) * (x - v[0]) + (y - v[1]) * (y - v[1]), sign = 1f;
            int n = v.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i, i++)
            {
                float ix = v[i * 2], iy = v[i * 2 + 1], ex = v[j * 2] - ix, ey = v[j * 2 + 1] - iy, wx = x - ix, wy = y - iy;
                float t = Mathf.Clamp01((wx * ex + wy * ey) / (ex * ex + ey * ey));
                float bx = wx - ex * t, by = wy - ey * t;
                d = Mathf.Min(d, bx * bx + by * by);
                bool c1 = y >= iy, c2 = y < v[j * 2 + 1], c3 = ex * wy > ey * wx;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) sign = -sign;
            }
            return sign * Mathf.Sqrt(d);
        }

        private static float[] ShieldPolygon()
        {
            float[] points = new float[4 + 29 * 2];
            points[0] = -0.82f; points[1] = 0.86f; points[2] = 0.82f; points[3] = 0.86f;
            int k = 4;
            for (int i = 0; i <= 14; i++) k = ShieldCurve(points, k, i / 14f, 1f);
            for (int i = 13; i >= 0; i--) k = ShieldCurve(points, k, i / 14f, -1f);
            return points;
        }

        // Quadratic curve from the shoulder down to the shield tip.
        private static int ShieldCurve(float[] points, int k, float t, float side)
        {
            float a = 1f - t;
            points[k] = side * (a * a * 0.82f + 2f * a * t * 0.80f);
            points[k + 1] = a * a * 0.18f + 2f * a * t * -0.52f + t * t * -0.90f;
            return k + 2;
        }

        private static float[] RegularPolygon(int count, float radius, float start)
        {
            float[] points = new float[count * 2];
            for (int i = 0; i < count; i++)
            {
                float a = start + i * Mathf.PI * 2f / count;
                points[i * 2] = Mathf.Cos(a) * radius; points[i * 2 + 1] = Mathf.Sin(a) * radius;
            }
            return points;
        }

        // Serrated seal: 20 teeth.
        private static float[] StarPolygon()
        {
            float[] points = new float[80];
            for (int i = 0; i < 40; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI / 20f, r = i % 2 == 0 ? 0.92f : 0.80f;
                points[i * 2] = Mathf.Cos(a) * r; points[i * 2 + 1] = Mathf.Sin(a) * r;
            }
            return points;
        }
    }
}
