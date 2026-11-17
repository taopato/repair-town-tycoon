using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Speech balloon above a character (Kenney Emotes, Style 3). One reusable balloon per character.
    public sealed class EmoteBubble : MonoBehaviour
    {
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private SpriteRenderer balloon;
        private float shownAt;
        private float hideAt;

        public static void Show(GameObject character, string emote, float seconds)
        {
            Sprite sprite = Load(emote);
            if (sprite == null || character == null) return;
            EmoteBubble bubble = character.GetComponent<EmoteBubble>();
            if (bubble == null) bubble = character.AddComponent<EmoteBubble>();
            bubble.balloon.sprite = sprite;
            bubble.balloon.gameObject.SetActive(true);
            bubble.shownAt = Time.time;
            bubble.hideAt = Time.time + seconds;
        }

        public static void Hide(GameObject character)
        {
            EmoteBubble bubble = character != null ? character.GetComponent<EmoteBubble>() : null;
            if (bubble != null) bubble.balloon.gameObject.SetActive(false);
        }

        private static Sprite Load(string emote)
        {
            if (!Sprites.TryGetValue(emote, out Sprite sprite))
            {
                sprite = Resources.Load<Sprite>("Emotes/" + emote);
                Sprites.Add(emote, sprite);
            }
            return sprite;
        }

        private void Awake()
        {
            GameObject child = new GameObject("Emote balloon", typeof(SpriteRenderer));
            child.transform.SetParent(transform, false);
            child.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            child.transform.localScale = Vector3.one * 2.2f;
            balloon = child.GetComponent<SpriteRenderer>();
            balloon.sortingOrder = 10;
            child.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!balloon.gameObject.activeSelf) return;
            if (Time.time >= hideAt) { balloon.gameObject.SetActive(false); return; }
            Camera view = Camera.main;
            if (view != null) balloon.transform.rotation = view.transform.rotation;
            float age = Time.time - shownAt;
            float pop = age < 0.18f ? Mathf.Lerp(0.4f, 1.1f, age / 0.18f) : Mathf.Lerp(1.1f, 1f, Mathf.Clamp01((age - 0.18f) / 0.12f));
            balloon.transform.localScale = Vector3.one * 2.2f * pop;
            balloon.transform.localPosition = new Vector3(0f, 2.35f + Mathf.Sin(age * 4f) * 0.05f, 0f);
        }
    }
}
