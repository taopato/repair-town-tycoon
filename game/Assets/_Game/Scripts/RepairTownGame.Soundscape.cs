using UnityEngine;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private readonly AudioSource[] musicLoops = new AudioSource[3];
        private AudioClip arrivalSound, timingSound, milestoneSound, chestSound, buttonSound, coinSound, panelSound;
        private bool soundscapePaused, audioTestMode;

        private void BuildSoundscape()
        {
            if ((smokeMode || renderMode) && !audioTestMode) return;
            string[] tracks = { "TownDay", "TownRush", "TownNight" };
            for (int i = 0; i < tracks.Length; i++)
            {
                AudioClip clip = Resources.Load<AudioClip>("Audio/" + tracks[i]);
                if (clip == null) continue;
                AudioSource source = gameObject.AddComponent<AudioSource>();
                source.clip = clip;
                source.loop = true;
                source.playOnAwake = false;
                source.volume = 0f;
                musicLoops[i] = source;
            }

            // V42: original synthesised effects (tools/GenerateSfx.py); the old tones stay as a fallback.
            arrivalSound = Resources.Load<AudioClip>("Audio/SfxDoorBell") ?? CreateTone("Workshop door bell", 880f, 740f, 0.16f);
            timingSound = Resources.Load<AudioClip>("Audio/SfxRepairDone") ?? CreateTone("Perfect repair", 520f, 1050f, 0.22f);
            milestoneSound = Resources.Load<AudioClip>("Audio/SfxMilestone") ?? CreateTone("Workshop milestone", 440f, 880f, 0.32f);
            chestSound = Resources.Load<AudioClip>("Audio/SfxChest") ?? CreateTone("Chest opening", 370f, 740f, 0.24f);
            buttonSound = Resources.Load<AudioClip>("Audio/SfxTap") ?? CreateTone("Button tap", 420f, 350f, 0.045f);
            coinSound = Resources.Load<AudioClip>("Audio/SfxCoin");
            panelSound = Resources.Load<AudioClip>("Audio/SfxWhoosh");
        }

        private bool CheckSoundscape()
        {
            bool tracks = System.Array.TrueForAll(musicLoops, audio => audio != null && audio.loop && audio.clip.length > 5f);
            GameSave restored = JsonUtility.FromJson<GameSave>(JsonUtility.ToJson(new GameSave { musicVolume = 0.3f, effectsVolume = 0.7f }));
            bool volumes = Mathf.Approximately(restored.musicVolume, 0.3f) && Mathf.Approximately(restored.effectsVolume, 0.7f);
            bool passed = tracks && volumes && arrivalSound != null && timingSound != null && chestSound != null;
            Debug.Log((passed ? "PASS" : "FAIL") + " Unity soundscape test: tracks=" + tracks + " volumes=" + volumes);
            return passed;
        }

        private void TickSoundscape()
        {
            if (musicLoops[0] == null) return;
            int waiting = 0;
            foreach (ShopRuntime shop in shops) waiting += shop.queue.Count;
            int track = currentDaylight < 0.32f ? 2 : waiting >= 5 ? 1 : 0;
            float volume = MusicOn && !soundscapePaused ? Mathf.Clamp01(save.musicVolume) * 0.35f : 0f;
            for (int i = 0; i < musicLoops.Length; i++)
            {
                AudioSource source = musicLoops[i];
                if (source == null) continue;
                source.volume = Mathf.MoveTowards(source.volume, i == track ? volume : 0f, Time.unscaledDeltaTime * 0.26f);
                if (source.volume > 0.001f && !source.isPlaying) source.Play();
                else if (source.volume <= 0.001f && source.isPlaying) source.Pause();
            }
        }

        private void PauseSoundscape(bool paused)
        {
            soundscapePaused = paused;
            if (!paused) return;
            foreach (AudioSource loop in musicLoops)
            {
                if (loop == null) continue;
                loop.volume = 0;
                loop.Pause();
            }
        }

        private void BuildAudioVolumeControls(Transform parent)
        {
            AddAudioVolumeControl(parent, -147, "musicVolume", save.musicVolume, value =>
            {
                save.musicVolume = value;
                MarkSaveDirty();
            });
            AddAudioVolumeControl(parent, 147, "effectsVolume", save.effectsVolume, value =>
            {
                save.effectsVolume = value;
                MarkSaveDirty();
            });
        }

        private static RectTransform VolumeRect(string title, Transform parent)
        {
            RectTransform rect = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            return rect;
        }

        private void AddAudioVolumeControl(Transform parent, float x, string key, float value, UnityEngine.Events.UnityAction<float> update)
        {
            ModalLabel(key, new Vector2(x, 291), new Vector2(270, 42), 23, Navy, parent);
            RectTransform root = VolumeRect(key + " slider", parent);
            root.anchoredPosition = new Vector2(x, 245);
            root.sizeDelta = new Vector2(240, 58);
            Slider slider = root.gameObject.AddComponent<Slider>();

            RectTransform track = VolumeRect("Volume track", root);
            track.sizeDelta = new Vector2(240, 15);
            Image line = track.gameObject.AddComponent<Image>();
            line.sprite = RoundedUiSprite();
            line.color = new Color(0.22f, 0.34f, 0.42f);
            line.raycastTarget = false;

            RectTransform handle = VolumeRect("Volume handle", root);
            handle.sizeDelta = new Vector2(44, 44);
            Image knob = handle.gameObject.AddComponent<Image>();
            knob.sprite = DiscSprite();
            knob.color = Teal;
            slider.handleRect = handle;
            // The slider stretches the handle to the 58-high root; -14 keeps the knob a 44x44 circle, not an ellipse.
            handle.sizeDelta = new Vector2(44, -14);
            slider.targetGraphic = knob;
            // This large transparent raycast target makes the whole track usable on a phone.
            root.gameObject.AddComponent<Image>().color = Color.clear;
            slider.SetValueWithoutNotify(Mathf.Clamp01(value));
            slider.onValueChanged.AddListener(update);
        }
    }
}
