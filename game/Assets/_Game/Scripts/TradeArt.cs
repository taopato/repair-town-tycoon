using UnityEngine;

namespace RepairTown
{
    // Round trade badges for the shop signs and panels: the shop colour, a darker rim and the white trade symbol.
    public static class TradeArt
    {
        private static readonly Sprite[] badges = new Sprite[TradeGlyphs.Television + 1];
        private const int Size = 128;

        public static Sprite Badge(int kind, Color color)
        {
            kind = Mathf.Clamp(kind, 0, badges.Length - 1);
            if (badges[kind] != null) return badges[kind];
            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.name = "Trade badge " + kind;
            Color rim = Color.Lerp(color, new Color(0.08f, 0.14f, 0.20f), 0.35f);
            Color32[] pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int disc = 0, inner = 0, ink = 0;
                for (int sy = 0; sy < 4; sy++)
                for (int sx = 0; sx < 4; sx++)
                {
                    float px = x + (sx + 0.5f) / 4f, py = y + (sy + 0.5f) / 4f;
                    float dx = px - 64f, dy = py - 64f, d2 = dx * dx + dy * dy;
                    if (d2 <= 63f * 63f) disc++;
                    if (d2 <= 57f * 57f) inner++;
                    if (TradeGlyphs.Inside(kind, 64f + (px - 64f) * 1.12f, 64f + (py - 64f) * 1.12f)) ink++;
                }
                float a = disc / 16f, i = inner / 16f, w = ink / 16f;
                // Soft light from the top on the face.
                Color face = Color.Lerp(color, Color.white, Mathf.Clamp01((y - 64f) / 64f) * 0.18f);
                Color c = Color.Lerp(rim, face, i);
                c = Color.Lerp(c, Color.white, w * i);
                c.a = a;
                pixels[y * Size + x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            badges[kind] = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size / 1.5f);
            return badges[kind];
        }
    }
}
