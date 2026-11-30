using UnityEngine;

namespace RepairTown
{
    // Chunky game-title lettering for 3D signs: eight dark copies of a TextMesh just behind it form a thick outline.
    // The copies follow the source's text and size, so code can keep setting text/characterSize as before.
    public sealed class OutlinedText : MonoBehaviour
    {
        private static readonly Vector2[] Directions =
        {
            new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1),
            new Vector2(0.71f, 0.71f), new Vector2(-0.71f, 0.71f), new Vector2(0.71f, -0.71f), new Vector2(-0.71f, -0.71f)
        };

        private TextMesh source;
        private TextMesh[] copies;
        private string shownText;
        private float shownSize = -1f;
        private float width;

        public static void Add(TextMesh source, Color outline, float widthFraction)
        {
            OutlinedText o = source.gameObject.AddComponent<OutlinedText>();
            o.source = source;
            o.width = widthFraction;
            o.copies = new TextMesh[Directions.Length + 1];
            Material material = BehindMaterial(source.GetComponent<MeshRenderer>().sharedMaterial);
            for (int i = 0; i < o.copies.Length; i++)
            {
                GameObject copy = new GameObject(i < Directions.Length ? "Outline" : "Drop shadow", typeof(TextMesh));
                copy.transform.SetParent(source.transform, false);
                TextMesh mesh = copy.GetComponent<TextMesh>();
                mesh.font = source.font;
                mesh.fontSize = source.fontSize;
                mesh.fontStyle = source.fontStyle;
                mesh.anchor = source.anchor;
                mesh.alignment = source.alignment;
                mesh.color = i < Directions.Length ? outline : new Color(0f, 0f, 0f, 0.35f);
                copy.GetComponent<MeshRenderer>().sharedMaterial = material;
                o.copies[i] = mesh;
            }
            o.Sync();
        }

        private static readonly System.Collections.Generic.Dictionary<Material, Material> behind = new System.Collections.Generic.Dictionary<Material, Material>();

        // Same font texture, drawn one step earlier so the outline always sits under the letters.
        private static Material BehindMaterial(Material front)
        {
            if (front == null) return null;
            if (behind.TryGetValue(front, out Material m) && m != null) return m;
            m = new Material(front) { name = front.name + " outline", renderQueue = front.renderQueue - 2 };
            behind[front] = m;
            return m;
        }

        private void LateUpdate()
        {
            if (source != null && (source.text != shownText || !Mathf.Approximately(source.characterSize, shownSize))) Sync();
        }

        private void Sync()
        {
            shownText = source.text;
            shownSize = source.characterSize;
            float lineHeight = source.characterSize * source.fontSize * 0.1f;
            float offset = lineHeight * width;
            for (int i = 0; i < copies.Length; i++)
            {
                copies[i].text = source.text;
                copies[i].characterSize = source.characterSize;
                Vector2 d = i < Directions.Length ? Directions[i] : new Vector2(0f, -1.9f);
                // Children inherit the source's scale; offsets are in its local (unscaled) units, behind it.
                copies[i].transform.localPosition = new Vector3(d.x * offset, d.y * offset, 0.02f + (i < Directions.Length ? 0f : 0.01f));
            }
        }
    }
}
