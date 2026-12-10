using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // V42 world polish:
    // - every billboard and bus-stop ad panel is tappable and opens the advertising (campaign) window;
    // - snow settles: grass, pavements, roofs and hedges whiten slowly while it snows and thaw afterwards.
    public sealed partial class RepairTownGame
    {
        private float adTapFlashUntil;
        private Renderer adTapFlashFace;
        private Color adTapFlashColor;

        // A tap on an ad face (or its frame, a little larger) opens the campaigns; true when it took the tap.
        private bool TryOpenAdBoard(Vector2 screenPosition)
        {
            if (!FeatureEnabled(Feature.Campaigns) || adSurfaces == null || adSurfaces.Count == 0 || campaignPanel == null || gameCamera == null) return false;
            Ray ray = gameCamera.ScreenPointToRay(screenPosition);
            AdSurface best = null;
            float bestDistance = float.MaxValue;
            foreach (AdSurface surface in adSurfaces)
            {
                if (surface.face == null || !surface.face.gameObject.activeInHierarchy) continue;
                Bounds bounds = surface.face.bounds;
                bounds.Expand(new Vector3(0.35f, 0.35f, 0.6f));
                if (!bounds.IntersectRay(ray, out float distance) || distance >= bestDistance) continue;
                best = surface;
                bestDistance = distance;
            }
            if (best == null) return false;
            // The ground under the tap must not be nearer than the board (a shop roof in front wins).
            Plane ground = new Plane(Vector3.up, Vector3.zero);
            if (ground.Raycast(ray, out float groundDistance) && groundDistance + 0.5f < bestDistance) return false;
            FlashAdBoard(best);
            Haptics.Purchase();
            OpenCampaignPanel();
            bool tr = save.language == "tr";
            Notice(tr ? "Bu panoya kendi reklamını ver: bir kampanya seç" : "Put your own ad on this board: pick a campaign");
            return true;
        }

        private void FlashAdBoard(AdSurface surface)
        {
            if (adTapFlashFace != null) adTapFlashFace.material.color = adTapFlashColor;
            adTapFlashFace = surface.face;
            adTapFlashColor = surface.face.sharedMaterial.color;
            adTapFlashUntil = Time.unscaledTime + 0.35f;
        }

        private void TickAdBoardFlash()
        {
            if (adTapFlashFace == null) return;
            float left = adTapFlashUntil - Time.unscaledTime;
            if (left <= 0f)
            {
                // Back to the shared material so later campaign repaints keep working.
                RefreshAdSurfaces(true);
                adTapFlashFace = null;
                return;
            }
            adTapFlashFace.material.color = Color.Lerp(adTapFlashColor, Color.white, Mathf.PingPong(left * 6f, 1f) * 0.6f);
        }

        // ---------- settling snow ----------

        private static readonly Regex SnowSurfaceName = new Regex(
            "(ground|grass|lawn|verge|park|garden|green|plot|pavement|sidewalk|walkway|plaza|paving|roof|crown|canopy|hedge|bush|leaf|field|playground|kerb)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SnowSkipName = new Regex("(trunk|light|lamp|sign|stop line|marking|crossing|logo|ad face|star)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Color SnowWhite = new Color(0.93f, 0.95f, 0.99f);
        private readonly List<Material> snowMaterials = new List<Material>();
        private readonly List<Color> snowBaseColors = new List<Color>();
        private bool snowCoverBuilt;
        private float snowCover;
        private float appliedSnowCover = -1f;

        private void BuildSnowCover()
        {
            snowCoverBuilt = true;
            HashSet<Material> seen = new HashSet<Material>();
            // Only the game's own colour materials (MaterialFor); imported assets must stay untouched in the Editor.
            HashSet<Material> own = new HashSet<Material>(materialCache.Values);
            foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (renderer is ParticleSystemRenderer || renderer.GetComponentInParent<Canvas>() != null) continue;
                string name = renderer.gameObject.name;
                if (!SnowSurfaceName.IsMatch(name) || SnowSkipName.IsMatch(name)) continue;
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null || !own.Contains(material) || !seen.Add(material)) continue;
                    snowMaterials.Add(material);
                    snowBaseColors.Add(material.color);
                }
            }
        }

        private void TickSnowCover(float dt)
        {
            float target = weatherKind == WeatherKind.Snow ? weatherLevel : 0f;
            if (!snowCoverBuilt && target <= 0.01f && snowCover <= 0.001f) return;
            if (!snowCoverBuilt) BuildSnowCover();
            // Snow settles over about a minute and thaws a little faster; forced screenshots show it at once.
            snowCover = forcedWeather != null ? target : Mathf.MoveTowards(snowCover, target, dt * (target > snowCover ? 0.018f : 0.03f));
            if (Mathf.Abs(snowCover - appliedSnowCover) < 0.01f) return;
            appliedSnowCover = snowCover;
            float amount = Mathf.SmoothStep(0f, 0.78f, snowCover);
            for (int i = 0; i < snowMaterials.Count; i++)
            {
                if (snowMaterials[i] == null) continue;
                snowMaterials[i].color = Color.Lerp(snowBaseColors[i], SnowWhite, amount);
            }
        }
    
        // ---------- text fit audit (screenshots) ----------

        private static readonly Regex RichTag = new Regex("<[^>]+>", RegexOptions.Compiled);

        // After every screenshot: every visible UI text must show all of its characters inside its box and stay
        // at a readable size. Logs "TEXTFIT FAIL <shot> <object>: <text>" lines that the capture script collects.
        private void AuditTextFit(string shot)
        {
            if (canvas == null) return;
            if (!canvas.isActiveAndEnabled) { Debug.Log("PASS text fit " + shot + ": UI hidden"); return; }
            Canvas.ForceUpdateCanvases();
            float scale = Mathf.Max(0.01f, canvas.scaleFactor);
            int checkedCount = 0, failures = 0;
            foreach (Text text in canvas.GetComponentsInChildren<Text>(false))
            {
                if (!text.enabled || text.color.a < 0.05f || string.IsNullOrWhiteSpace(text.text)) continue;
                if (text.canvasRenderer != null && text.canvasRenderer.GetAlpha() < 0.05f) continue;
                if (!text.canvas.isActiveAndEnabled) continue;
                float groupAlpha = 1f;
                foreach (CanvasGroup group in text.GetComponentsInParent<CanvasGroup>()) groupAlpha *= group.alpha;
                if (groupAlpha < 0.05f) continue;
                checkedCount++;
                string visible = text.supportRichText ? RichTag.Replace(text.text, "") : text.text;
                int expected = 0;
                foreach (char c in visible) if (!char.IsWhiteSpace(c)) expected++;
                TextGenerator generator = text.cachedTextGenerator;
                int shown = 0;
                if (generator.characterCountVisible > 0)
                {
                    int limit = Mathf.Min(generator.characterCountVisible, visible.Length);
                    for (int i = 0; i < limit; i++) if (!char.IsWhiteSpace(visible[i])) shown++;
                }
                Rect rect = text.rectTransform.rect;
                string problem = null;
                if (shown < expected) problem = "cut " + shown + "/" + expected;
                else if (text.horizontalOverflow == HorizontalWrapMode.Overflow && text.preferredWidth > rect.width + 6f)
                    problem = "wide " + Mathf.RoundToInt(text.preferredWidth) + ">" + Mathf.RoundToInt(rect.width);
                else if (text.verticalOverflow == VerticalWrapMode.Overflow && !text.resizeTextForBestFit && text.preferredHeight > rect.height + 6f)
                    problem = "tall " + Mathf.RoundToInt(text.preferredHeight) + ">" + Mathf.RoundToInt(rect.height);
                else if (text.resizeTextForBestFit && generator.fontSizeUsedForBestFit > 0 && generator.fontSizeUsedForBestFit / scale < 16f)
                    problem = "tiny " + Mathf.RoundToInt(generator.fontSizeUsedForBestFit / scale);
                if (problem == null) continue;
                failures++;
                Debug.Log("TEXTFIT FAIL " + shot + " " + text.transform.parent?.name + "/" + text.name + " [" + problem + "]: " + visible.Replace("\n", " | "));
            }
            Debug.Log((failures == 0 ? "PASS" : "FAIL") + " text fit " + shot + ": checked=" + checkedCount + " problems=" + failures);
        }
    }
}
