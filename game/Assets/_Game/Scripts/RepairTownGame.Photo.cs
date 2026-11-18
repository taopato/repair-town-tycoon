using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    // Photo mode (Settings > Photo): the game interface disappears, the camera still pans and zooms, and the
    // shutter saves a PNG with a small "company name · Repair Town" ribbon in the corner. With the NativeShare
    // package and the RT_SHARE define the phone's share sheet opens; without it the photo is saved in the
    // game's folder and a note says so.
    public sealed partial class RepairTownGame
    {
        private GameObject photoOverlay;
        private GameObject photoButtons;
        private Image photoFlash;
        private Text photoStatus;
        private Text photoBrand;
        private bool photoMode;
        private float photoFlashUntil;

        private void BuildPhotoMode()
        {
            GameObject canvasObject = new GameObject("Photo UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas photoCanvas = canvasObject.GetComponent<Canvas>();
            photoCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            photoCanvas.sortingOrder = 50;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            CanvasScaler main = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = main.uiScaleMode;
            scaler.referenceResolution = main.referenceResolution;
            scaler.matchWidthOrHeight = main.matchWidthOrHeight;
            photoOverlay = canvasObject;
            Transform root = canvasObject.transform;
            // Ribbon that ends up in the picture.
            RectTransform ribbon = UiImage("Photo ribbon", root, Vector2.zero, new Vector2(520f, 70f), RibbonSprite(), new Color(0.10f, 0.18f, 0.25f, 0.82f));
            ribbon.anchorMin = ribbon.anchorMax = ribbon.pivot = new Vector2(0f, 0f);
            ribbon.anchoredPosition = new Vector2(24f, 24f);
            photoBrand = PhotoText(ribbon, Vector2.zero, new Vector2(500f, 60f), 26, Color.white);
            photoButtons = new GameObject("Photo buttons", typeof(RectTransform));
            RectTransform buttonsRect = photoButtons.GetComponent<RectTransform>();
            buttonsRect.SetParent(root, false);
            buttonsRect.anchorMin = Vector2.zero; buttonsRect.anchorMax = Vector2.one; buttonsRect.offsetMin = buttonsRect.offsetMax = Vector2.zero;
            Button shutter = PhotoButton("Shutter", buttonsRect, new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(150f, 150f), Color.white, TakePhoto);
            UiImage("Shutter ring", shutter.transform, Vector2.zero, new Vector2(118f, 118f), MobileIconFactory.Circle(), new Color(0.93f, 0.44f, 0.33f));
            Button close = PhotoButton("Close photo", buttonsRect, new Vector2(1f, 1f), new Vector2(-70f, -70f), new Vector2(96f, 96f), new Color(0.10f, 0.18f, 0.25f, 0.9f), ExitPhotoMode);
            PhotoText(close.GetComponent<RectTransform>(), Vector2.zero, new Vector2(90f, 90f), 46, Color.white).text = "×";
            photoStatus = PhotoText(buttonsRect, new Vector2(0f, 270f), new Vector2(700f, 60f), 26, Color.white);
            photoStatus.rectTransform.anchorMin = photoStatus.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            photoStatus.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.6f);
            photoFlash = UiImage("Photo flash", root, Vector2.zero, Vector2.zero, null, new Color(1f, 1f, 1f, 0f)).GetComponent<Image>();
            RectTransform flashRect = photoFlash.rectTransform;
            flashRect.anchorMin = Vector2.zero; flashRect.anchorMax = Vector2.one; flashRect.offsetMin = flashRect.offsetMax = Vector2.zero;
            canvasObject.SetActive(false);
        }

        private Text PhotoText(RectTransform parent, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            GameObject obj = new GameObject("Photo text", typeof(RectTransform), typeof(Text));
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Text text = obj.GetComponent<Text>();
            text.font = headlineFont;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private static Button PhotoButton(string name, RectTransform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color, UnityEngine.Events.UnityAction action)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            obj.GetComponent<Image>().sprite = MobileIconFactory.Circle();
            obj.GetComponent<Image>().color = color;
            obj.GetComponent<Button>().onClick.AddListener(action);
            obj.AddComponent<ButtonPressFeedback>();
            return obj.GetComponent<Button>();
        }

        private void EnterPhotoMode()
        {
            if (photoOverlay == null) return;
            // Settings pauses the game; closing it the normal way restores time and keeps name edits.
            if (settingsPanel != null && settingsPanel.activeSelf) ToggleSettings();
            photoMode = true;
            canvas.enabled = false;
            if (effectsRoot != null) effectsRoot.GetComponent<Canvas>().enabled = false;
            string company = string.IsNullOrEmpty(save.companyName) ? "" : save.companyName + "  ·  ";
            photoBrand.text = company + T("title");
            photoStatus.text = T("photoHint");
            photoOverlay.SetActive(true);
        }

        private void ExitPhotoMode()
        {
            photoMode = false;
            canvas.enabled = true;
            if (effectsRoot != null) effectsRoot.GetComponent<Canvas>().enabled = true;
            photoOverlay.SetActive(false);
        }

        private void TakePhoto()
        {
            StartCoroutine(CapturePhoto());
        }

        private IEnumerator CapturePhoto()
        {
            photoButtons.SetActive(false);
            yield return new WaitForEndOfFrame();
            string path = null;
            try
            {
                Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
                byte[] png = shot.EncodeToPNG();
                Destroy(shot);
                path = Path.Combine(Application.persistentDataPath, "RepairTown_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                File.WriteAllBytes(path, png);
            }
            catch (Exception error) { Debug.LogError("[Fotoğraf] Kaydedilemedi: " + error.Message); }
            photoButtons.SetActive(true);
            photoFlashUntil = Time.unscaledTime + 0.35f;
            PlaySound(rewardSound);
            if (path == null) { photoStatus.text = T("photoFailed"); yield break; }
#if RT_SHARE
            new NativeShare().AddFile(path).SetSubject(T("title")).SetText(T("photoShareText")).Share();
            photoStatus.text = T("photoShared");
#else
            photoStatus.text = T("photoSaved");
#endif
        }

        private void TickPhoto()
        {
            if (photoFlash == null || !photoMode) return;
            float left = photoFlashUntil - Time.unscaledTime;
            photoFlash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(left / 0.35f) * 0.85f);
        }
    }
}
