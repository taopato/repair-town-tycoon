using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Night lighting: soft warm pools under the street lamps (fading sprites, not flat discs), one warm light
    // inside each open workshop and glowing shop signs. All fade with the same glow value as the lamps.
    public sealed partial class RepairTownGame
    {
        private readonly List<Light> shopNightLights = new List<Light>();
        private Material signGlowMaterial;
        private static Sprite lightPoolSprite;

        private void BuildNightLights()
        {
            Transform pools = lampPools != null ? lampPools.transform : new GameObject("Lamp light pools").transform;
            foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (renderer.name != "Streetlamp globe") continue;
                Vector3 globe = renderer.transform.position;
                GameObject pool = new GameObject("Lamp light pool", typeof(SpriteRenderer));
                pool.transform.SetParent(pools, false);
                pool.transform.position = new Vector3(globe.x, globe.y - 2.38f, globe.z);
                pool.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                SpriteRenderer sprite = pool.GetComponent<SpriteRenderer>();
                sprite.sprite = LightPoolSprite();
                sprite.color = new Color(1f, 0.80f, 0.45f, 0.5f);
                sprite.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Shop signs light up after dark (their own material, so other cream parts stay as they are).
            signGlowMaterial = NightMaterial(Cream);
            foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (renderer.name == "Roof sign face" || renderer.name == "Lot sign face") renderer.sharedMaterial = signGlowMaterial;
            // One warm light per workshop, inside its building so a locked lot stays dark.
            foreach (ShopRuntime shop in shops)
            {
                GameObject holder = new GameObject("Workshop night light", typeof(Light));
                holder.transform.SetParent(shop.building.transform, false);
                holder.transform.position = shop.center + new Vector3(0f, 2.6f, 1.0f);
                Light light = holder.GetComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.82f, 0.58f);
                light.range = 8.5f;
                light.intensity = 0f;
                light.shadows = LightShadows.None;
                light.enabled = false;
                shopNightLights.Add(light);
            }
        }

        private void TickNightLights(float glow)
        {
            if (signGlowMaterial != null) signGlowMaterial.SetColor("_EmissionColor", new Color(0.95f, 0.85f, 0.62f) * (0.75f * glow));
            bool on = glow > 0.02f;
            foreach (Light light in shopNightLights)
            {
                if (light == null) continue;
                if (light.enabled != on) light.enabled = on;
                light.intensity = 2.4f * glow;
            }
        }

        // White disc fading smoothly to transparent at the edge; tinted warm by the renderer. 6 m across.
        private static Sprite LightPoolSprite()
        {
            if (lightPoolSprite != null) return lightPoolSprite;
            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            lightPoolSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size / 6f);
            return lightPoolSprite;
        }
    }
}
