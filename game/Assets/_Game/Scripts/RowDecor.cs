using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Turns an upgrade row's caption ("Faster repairs 3/10  50 gold\nShorter repair time…") into a card:
    // the title and benefit stay on the left, the price moves into a pill on the right with a coin or diamond
    // icon, and "3/10" becomes a progress bar under the title. The game keeps writing plain captions; this only
    // reformats them when they change, so every panel that uses upgrade rows gets the same look.
    [DefaultExecutionOrder(1000)]
    public sealed class RowDecor : MonoBehaviour
    {
        private static readonly Regex Price = new Regex(@"^(.*?)\s{2,}(?:—\s+)?(\d[\d.,]*)\s+(altın|gold|coins|elmas|diamonds|diamond)\s*$", RegexOptions.Compiled);
        private static readonly Regex Level = new Regex(@"(\d+)\s*/\s*(\d+)", RegexOptions.Compiled);
        private Text caption;
        private Button button;
        private RectTransform pill;
        private Text pillText;
        private Image pillIcon;
        private Image pillBack;
        private RectTransform barBack;
        private RectTransform barFill;
        private string lastRaw;
        private string lastShown;
        private bool lastInteractable;
        private Sprite coin;
        private Sprite diamond;

        public void Init(Text label, Sprite coinSprite, Sprite diamondSprite, Sprite pillSprite, Color accent)
        {
            caption = label;
            button = GetComponent<Button>();
            coin = coinSprite;
            diamond = diamondSprite;
            pill = NewRect("Price pill", transform, new Vector2(1f, 0.5f), new Vector2(-14f, 5f), new Vector2(128f, 48f), new Vector2(1f, 0.5f));
            pillBack = pill.gameObject.AddComponent<Image>();
            pillBack.sprite = pillSprite;
            pillBack.type = Image.Type.Sliced;
            pillBack.color = accent;
            pillBack.raycastTarget = false;
            RectTransform icon = NewRect("Price icon", pill, new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(38f, 38f), new Vector2(0f, 0.5f));
            pillIcon = icon.gameObject.AddComponent<Image>();
            pillIcon.raycastTarget = false;
            RectTransform text = NewRect("Price", pill, new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(76f, 44f), new Vector2(0f, 0.5f));
            pillText = text.gameObject.AddComponent<Text>();
            pillText.font = caption.font;
            pillText.fontSize = 25;
            pillText.resizeTextForBestFit = true;
            pillText.resizeTextMinSize = 14;
            pillText.resizeTextMaxSize = 25;
            pillText.alignment = TextAnchor.MiddleCenter;
            pillText.color = Color.white;
            pillText.raycastTarget = false;
            // Under the price pill, so it never runs through the caption.
            barBack = NewRect("Level bar", transform, new Vector2(1f, 0f), new Vector2(-14f, 7f), new Vector2(128f, 7f), new Vector2(1f, 0f));
            Image back = barBack.gameObject.AddComponent<Image>();
            back.sprite = pillSprite; back.type = Image.Type.Sliced; back.color = new Color(0f, 0f, 0f, 0.12f); back.raycastTarget = false;
            barFill = NewRect("Level fill", barBack, new Vector2(0f, 0f), Vector2.zero, new Vector2(0f, 7f), new Vector2(0f, 0f));
            Image fill = barFill.gameObject.AddComponent<Image>();
            fill.sprite = pillSprite; fill.type = Image.Type.Sliced; fill.color = accent; fill.raycastTarget = false;
            pill.gameObject.SetActive(false);
            barBack.gameObject.SetActive(false);
            // Wide rows: title at a fixed size, benefit smaller underneath, wrapped instead of shrunk.
            // Narrow rows (the half-width settings rows) keep best fit so they never spill.
            bool wide = ((RectTransform)transform).sizeDelta.x >= 400f;
            caption.resizeTextForBestFit = !wide;
            caption.resizeTextMinSize = 16;
            if (wide) caption.fontSize = 24;
            caption.supportRichText = true;
            caption.horizontalOverflow = HorizontalWrapMode.Wrap;
            caption.verticalOverflow = VerticalWrapMode.Overflow;
            caption.lineSpacing = 0.95f;
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private void LateUpdate()
        {
            if (caption == null) return;
            bool interactable = button == null || button.interactable;
            if (caption.text == lastShown && interactable == lastInteractable) return;
            if (caption.text != lastShown) lastRaw = caption.text;
            lastInteractable = interactable;
            string raw = lastRaw ?? "";
            int newline = raw.IndexOf('\n');
            string first = newline >= 0 ? raw.Substring(0, newline) : raw;
            string rest = newline >= 0 ? raw.Substring(newline) : "";
            Match price = Price.Match(first);
            string title = price.Success ? price.Groups[1].Value : first;
            bool complete = !price.Success && title.Contains("MAX");
            pill.gameObject.SetActive(price.Success || complete);
            pillIcon.enabled = price.Success;
            if (price.Success)
            {
                string unit = price.Groups[3].Value;
                bool gem = unit.StartsWith("elmas") || unit.StartsWith("diamond");
                pillIcon.sprite = gem ? diamond : coin;
                pillIcon.color = gem ? new Color(0.62f, 0.92f, 1f) : Color.white;
                pillText.text = price.Groups[2].Value;
                pillBack.color = new Color(pillBack.color.r, pillBack.color.g, pillBack.color.b, interactable ? 1f : 0.45f);
            }
            else if (complete)
            {
                pillText.text = "MAX";
                pillBack.color = new Color(0.20f, 0.55f, 0.42f, 1f);
            }
            Match level = Level.Match(title);
            int current = 0, most = 0;
            bool showBar = price.Success && level.Success && int.TryParse(level.Groups[1].Value, out current) && int.TryParse(level.Groups[2].Value, out most) && most > 0;
            barBack.gameObject.SetActive(showBar);
            // The caption shows the next level; the bar shows what is already done.
            if (showBar) barFill.sizeDelta = new Vector2(128f * Mathf.Clamp01((current - 1f) / most), 7f);
            RectTransform captionRect = caption.rectTransform;
            captionRect.offsetMax = new Vector2(price.Success || complete ? -152f : -18f, -4f);
            captionRect.offsetMin = new Vector2(100f, 4f);
            string benefit = rest.Trim().Replace("<", "‹");
            title = title.Replace("<", "‹");
            lastShown = benefit.Length > 0 ? title + "\n<size=23>" + benefit.Replace("\n", " ") + "</size>" : title;
            caption.text = lastShown;
        }
    }
}
