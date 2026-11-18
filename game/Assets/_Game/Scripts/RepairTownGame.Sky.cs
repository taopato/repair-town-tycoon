using System;
using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Time of day. The sun moves from east to west, turns golden in the evening and gives way to a blue
    // moonlight; street lamps, shop windows, office windows and headlights glow after dark. Birds cross
    // the sky by day and cloud shadows drift over the town. The default day lasts 24 minutes; Settings
    // can switch to the phone's clock.
    public sealed partial class RepairTownGame
    {
        private static Material glowTemplate;
        private static readonly Dictionary<Color32, Material> glowCache = new Dictionary<Color32, Material>();
        private static Material headlightMaterial;
        private static Material lampGlobeMaterial;
        private static Material windowGlowMaterial;
        private static Texture2D nightWindowMask;
        private Light sun;
        private GameObject lampPools;
        private float nextSkyUpdate;
        private double fixedDayFraction = -1;
        private bool? lampsShown;
        private readonly List<Transform> birds = new List<Transform>();
        private readonly List<Transform> clouds = new List<Transform>();
        private Vector3 flockStart;
        private Vector3 flockDirection;
        private float flockClock = 999f;

        private static readonly Color DaySky = new Color(0.73f, 0.85f, 0.85f);
        private static readonly Color GoldSky = new Color(0.98f, 0.76f, 0.58f);
        private static readonly Color NightSky = new Color(0.10f, 0.14f, 0.26f);

        // Emissive copy of the prototype material (NightGlowMaterial keeps the emission variant in builds).
        private static Material GlowTemplate()
        {
            if (glowTemplate == null) glowTemplate = Resources.Load<Material>("NightGlowMaterial");
            return glowTemplate;
        }

        // A material that glows in its own colour (traffic lights).
        private static Material GlowMaterial(Color color)
        {
            Color32 key = color;
            if (glowCache.TryGetValue(key, out Material cached)) return cached;
            Material template = GlowTemplate();
            if (template == null) return MaterialFor(color);
            Material material = new Material(template) { color = color };
            material.SetColor("_EmissionColor", color * 0.9f);
            glowCache.Add(key, material);
            return material;
        }

        private static Material NightMaterial(Color color)
        {
            Material template = GlowTemplate();
            Material material = template != null ? new Material(template) { color = color } : new Material(MaterialFor(color));
            material.SetColor("_EmissionColor", Color.black);
            return material;
        }

        private static Material HeadlightMaterial()
        {
            if (headlightMaterial == null) headlightMaterial = NightMaterial(new Color(0.95f, 0.95f, 0.86f));
            return headlightMaterial;
        }

        // Lit office windows: one window per texture tile, like WindowTexture.
        private static Texture2D NightWindowMask()
        {
            if (nightWindowMask != null) return nightWindowMask;
            const int size = 32;
            nightWindowMask = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "City night windows" };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool window = x >= 7 && x < 25 && y >= 9 && y < 27;
                pixels[y * size + x] = window ? new Color32(255, 214, 140, 255) : new Color32(0, 0, 0, 255);
            }
            nightWindowMask.SetPixels32(pixels);
            nightWindowMask.Apply(true);
            return nightWindowMask;
        }

        private void BuildSky()
        {
            sun = FindAnyObjectByType<Light>();
            string[] args = Environment.GetCommandLineArgs();
            int timeArg = Array.IndexOf(args, "--time");
            if (timeArg >= 0 && timeArg + 1 < args.Length && double.TryParse(args[timeArg + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double fraction))
                fixedDayFraction = fraction - Math.Floor(fraction);
            else if (smokeMode || renderMode) fixedDayFraction = 0.5; // screenshots and tests stay at noon unless asked
            if (gameCamera != null) gameCamera.clearFlags = CameraClearFlags.SolidColor;
            lampGlobeMaterial = NightMaterial(new Color(1f, 0.91f, 0.62f));
            windowGlowMaterial = NightMaterial(new Color(0.60f, 0.78f, 0.86f));
            lampPools = new GameObject("Lamp light pools");
            Material pool = NightMaterial(new Color(0.98f, 0.86f, 0.56f));
            pool.SetColor("_EmissionColor", new Color(0.42f, 0.34f, 0.18f));
            foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (renderer.name == "Streetlamp globe")
                {
                    renderer.sharedMaterial = lampGlobeMaterial;
                    Vector3 p = renderer.transform.position;
                    Cylinder("Lamp light pool", new Vector3(p.x, 0.1f, p.z), new Vector3(3.4f, 0.004f, 3.4f), Cream, lampPools.transform).GetComponent<Renderer>().sharedMaterial = pool;
                }
                else if (renderer.name == "Neighbour shop window") renderer.sharedMaterial = windowGlowMaterial;
            }
            foreach (Renderer renderer in lampPools.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            StaticBatchingUtility.Combine(lampPools);
            lampPools.SetActive(false);
            if (!smokeMode) BuildBirdsAndClouds();
            TickSky(0f, true);
        }

        private double DayFraction()
        {
            if (fixedDayFraction >= 0) return fixedDayFraction;
            return DayNightRules.DayFraction(save.dayCycleMode, DateTime.UtcNow, DateTime.Now);
        }

        private void TickSky(float dt, bool force = false)
        {
            TickBirdsAndClouds(dt);
            if (lampGlobeMaterial == null || (!force && Time.unscaledTime < nextSkyUpdate)) return;
            nextSkyUpdate = Time.unscaledTime + 0.25f;
            double t = DayFraction();
            float day = (float)DayNightRules.Daylight(t);
            currentDaylight = day;
            float gold = (float)DayNightRules.GoldenHour(t);
            if (sun != null)
            {
                // Daylight comes from the sun's side of the sky; after dark a fixed cool moonlight keeps the town readable.
                float elevation = day > 0.02f ? (float)DayNightRules.SunElevation(t) : 35f;
                float yaw = day > 0.02f ? (float)DayNightRules.SunYaw(t) + 145f : 325f;
                sun.transform.rotation = Quaternion.Euler(elevation, yaw, 0f);
                Color daylight = Color.Lerp(new Color(1f, 0.95f, 0.86f), new Color(1f, 0.70f, 0.45f), gold);
                sun.color = Color.Lerp(new Color(0.55f, 0.63f, 0.92f), daylight, day);
                sun.intensity = Mathf.Lerp(0.45f, Mathf.Lerp(1.3f, 1.1f, gold), day) * weatherShade;
                sun.shadowStrength = Mathf.Lerp(0.25f, 0.48f, day);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.30f, 0.37f, 0.58f), Color.Lerp(new Color(0.82f, 0.87f, 0.94f), new Color(0.95f, 0.80f, 0.70f), gold * 0.6f), day);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.24f, 0.28f, 0.40f), Color.Lerp(new Color(0.69f, 0.72f, 0.72f), new Color(0.85f, 0.66f, 0.52f), gold * 0.6f), day);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.16f, 0.17f, 0.22f), new Color(0.47f, 0.44f, 0.40f), day);
            float overcast = 0.85f + 0.15f * weatherShade;
            RenderSettings.ambientSkyColor *= overcast;
            RenderSettings.ambientEquatorColor *= overcast;
            if (gameCamera != null) gameCamera.backgroundColor = Color.Lerp(NightSky, Color.Lerp(DaySky, GoldSky, gold), day);
            bool lamps = DayNightRules.LampsOn(t);
            float glow = Mathf.Clamp01((0.55f - day) / 0.55f);
            lampGlobeMaterial.SetColor("_EmissionColor", new Color(1f, 0.82f, 0.45f) * glow);
            windowGlowMaterial.color = Color.Lerp(new Color(0.60f, 0.78f, 0.86f), new Color(1f, 0.86f, 0.58f), glow);
            windowGlowMaterial.SetColor("_EmissionColor", new Color(0.85f, 0.62f, 0.30f) * glow);
            HeadlightMaterial().SetColor("_EmissionColor", new Color(1f, 0.95f, 0.75f) * glow);
            SetNeonGlow(glow);
            foreach (Material city in cityMaterials.Values) city.SetColor("_EmissionColor", new Color(0.85f, 0.70f, 0.42f) * glow);
            if (lampsShown != lamps)
            {
                lampsShown = lamps;
                if (lampPools != null) lampPools.SetActive(lamps);
            }
        }

        // ---------- birds and clouds ----------

        private void BuildBirdsAndClouds()
        {
            Transform sky = new GameObject("Sky life").transform;
            Color feather = new Color(0.28f, 0.30f, 0.34f);
            for (int i = 0; i < 6; i++)
            {
                Transform bird = new GameObject("Bird").transform;
                bird.SetParent(sky);
                SoftCube("Bird body", new Vector3(0f, 0f, 0f), new Vector3(0.16f, 0.12f, 0.42f), feather, bird);
                for (int side = -1; side <= 1; side += 2)
                {
                    Transform wing = new GameObject(side < 0 ? "Left wing" : "Right wing").transform;
                    wing.SetParent(bird, false);
                    SoftCube("Bird wing", new Vector3(side * 0.26f, 0f, 0f), new Vector3(0.48f, 0.03f, 0.2f), feather, wing);
                }
                bird.gameObject.SetActive(false);
                birds.Add(bird);
            }
            // Invisible clouds that only cast soft moving shadows on the town.
            for (int i = 0; i < 5; i++)
            {
                Transform cloud = new GameObject("Cloud shadow").transform;
                cloud.SetParent(sky);
                for (int puff = 0; puff < 4; puff++)
                {
                    GameObject part = Sphere("Cloud puff", new Vector3(puff * 2.4f - 3.6f, 0f, (puff % 2) * 1.6f), new Vector3(4.2f, 1.4f, 3.6f), Color.white, cloud);
                    part.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                }
                cloud.position = new Vector3(UnityEngine.Random.Range(-40f, 70f), 30f, UnityEngine.Random.Range(-30f, 50f));
                clouds.Add(cloud);
            }
        }

        private void TickBirdsAndClouds(float dt)
        {
            if (birds.Count == 0 || cameraController == null) return;
            Vector3 focus = new Vector3(cameraController.TargetX, 0f, cameraController.TargetZ);
            foreach (Transform cloud in clouds)
            {
                cloud.position += new Vector3(1.1f, 0f, 0.5f) * dt;
                if (cloud.position.x > focus.x + 70f) cloud.position = new Vector3(focus.x - 70f, 30f, focus.z + UnityEngine.Random.Range(-40f, 40f));
            }
            double t = DayFraction();
            flockClock += dt;
            if (flockClock > 22f)
            {
                // A new flock crosses the view by day, in a V, from a random side.
                flockClock = 0f;
                bool show = DayNightRules.Daylight(t) > 0.3;
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                flockDirection = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                flockStart = focus - flockDirection * 45f + new Vector3(0f, 12f, 0f);
                foreach (Transform bird in birds) bird.gameObject.SetActive(show);
            }
            Vector3 right = new Vector3(flockDirection.z, 0f, -flockDirection.x);
            for (int i = 0; i < birds.Count; i++)
            {
                Transform bird = birds[i];
                if (!bird.gameObject.activeSelf) continue;
                int row = (i + 1) / 2;
                float sideSign = i % 2 == 0 ? 1f : -1f;
                Vector3 slot = -flockDirection * row * 1.3f + right * sideSign * row * 1.1f;
                bird.position = flockStart + flockDirection * (flockClock * 4.5f) + slot + new Vector3(0f, Mathf.Sin(flockClock * 1.3f + i) * 0.3f, 0f);
                bird.rotation = Quaternion.LookRotation(flockDirection);
                float flap = Mathf.Sin(flockClock * 12f + i) * 35f;
                bird.GetChild(1).localRotation = Quaternion.Euler(0f, 0f, flap);
                bird.GetChild(2).localRotation = Quaternion.Euler(0f, 0f, -flap);
            }
        }

        private void RefreshSkyUi()
        {
            if (!labels.TryGetValue("settingsDay", out UnityEngine.UI.Text label)) return;
            label.text = T(save.dayCycleMode == DayNightRules.ModeRealClock ? "dayClock" : "dayCycle");
            if (labels.TryGetValue("zoomOut", out UnityEngine.UI.Text zoom)) zoom.text = T("zoomOut");
        }

        private void ToggleDayCycle()
        {
            save.dayCycleMode = save.dayCycleMode == DayNightRules.ModeRealClock ? DayNightRules.ModeCycle : DayNightRules.ModeRealClock;
            Save();
            RefreshAll();
            TickSky(0f, true);
        }
    }
}
