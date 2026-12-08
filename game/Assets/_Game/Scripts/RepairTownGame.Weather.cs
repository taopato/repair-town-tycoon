using System;
using UnityEngine;

namespace RepairTown
{
    // Rain and snow over the part of town the camera sees. In a shower people open umbrellas, the roads turn
    // glossy and the light dims; in winter months it snows instead. --weather rain|snow|clear forces it for
    // screenshots (tests and screenshots are dry unless asked).
    public sealed partial class RepairTownGame
    {
        private ParticleSystem rainFall;
        private ParticleSystem snowFall;
        private WeatherKind weatherKind = WeatherKind.Clear;
        private float weatherLevel;
        private string forcedWeather;
        private float nextUmbrellaCheck;
        // 1 in clear weather, down to 0.7 in a full shower; TickSky multiplies the light with it.
        private float weatherShade = 1f;

        private void BuildWeather()
        {
            string[] args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "--weather");
            if (flag >= 0 && flag + 1 < args.Length) forcedWeather = args[flag + 1].ToLowerInvariant();
            else if (smokeMode || renderMode) forcedWeather = "clear";
            rainFall = MakeFall("Rain", new Color(0.78f, 0.86f, 0.98f), 18f, 0.075f, ParticleSystemRenderMode.Stretch);
            // Small flakes: the untextured quads read as big white squares at 0.26 m (V37 report).
            snowFall = MakeFall("Snow", Color.white, 2.2f, 0.11f, ParticleSystemRenderMode.Billboard);
        }

        private ParticleSystem MakeFall(string name, Color color, float speed, float size, ParticleSystemRenderMode mode)
        {
            GameObject holder = new GameObject(name);
            // Emits downwards from a wide flat box above the view.
            holder.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ParticleSystem system = holder.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startSpeed = speed;
            main.startLifetime = 26f / speed + 0.3f;
            main.startSize = size;
            main.startColor = color;
            main.maxParticles = mode == ParticleSystemRenderMode.Billboard ? 4500 : 2500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(70f, 70f, 1f);
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = mode;
            if (mode == ParticleSystemRenderMode.Stretch) { renderer.velocityScale = 0.1f; renderer.lengthScale = 1f; }
            Material fall = NightMaterial(color);
            fall.SetColor("_EmissionColor", color * (mode == ParticleSystemRenderMode.Billboard ? 0.75f : 0.45f));
            renderer.sharedMaterial = fall;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (mode == ParticleSystemRenderMode.Billboard)
            {
                // Snow drifts a little sideways.
                ParticleSystem.NoiseModule noise = system.noise;
                noise.enabled = true;
                noise.strength = 0.6f;
                noise.frequency = 0.3f;
            }
            return system;
        }

        private void TickWeather(float dt)
        {
            if (rainFall == null || cameraController == null) return;
            WeatherKind kind;
            float target;
            if (forcedWeather != null)
            {
                kind = forcedWeather == "rain" ? WeatherKind.Rain : forcedWeather == "snow" ? WeatherKind.Snow : WeatherKind.Clear;
                target = kind == WeatherKind.Clear ? 0f : 1f;
            }
            else
            {
                kind = WeatherRules.Kind(DateTime.UtcNow, DateTime.Now);
                target = (float)WeatherRules.Intensity(DateTime.UtcNow);
                // Districts after the metropolis keep their own sky: steady snow on Snowy Heights, drizzle by the sea.
                int district = save != null ? CityRules.DistrictWeather(save.cityIndex) : 0;
                if (district == 2) { kind = WeatherKind.Snow; target = Mathf.Max(target, 0.7f); }
                else if (district == 1) { kind = WeatherKind.Rain; target = Mathf.Max(target, 0.35f); }
            }
            if (kind != WeatherKind.Clear) weatherKind = kind;
            weatherLevel = Mathf.MoveTowards(weatherLevel, target, dt * 0.25f);
            weatherShade = 1f - 0.3f * weatherLevel;
            TickWeatherVeil();
            TickSnowCover(dt);
            Vector3 above = new Vector3(cameraController.TargetX, 26f, cameraController.TargetZ);
            rainFall.transform.position = above;
            snowFall.transform.position = above;
            SetFall(rainFall, weatherKind == WeatherKind.Rain ? 1600f * weatherLevel : 0f);
            SetFall(snowFall, weatherKind == WeatherKind.Snow ? 220f * weatherLevel : 0f);
            // Wet roads shine.
            float wet = weatherKind == WeatherKind.Rain ? weatherLevel : 0f;
            MaterialFor(Road).SetFloat("_Smoothness", 0.5f + 0.4f * wet);
            if (Time.time < nextUmbrellaCheck) return;
            nextUmbrellaCheck = Time.time + 0.5f;
            bool umbrellas = weatherLevel > 0.3f;
            foreach (Walker walker in walkers)
                if (walker.umbrella != null && walker.umbrella.activeSelf != umbrellas) walker.umbrella.SetActive(umbrellas);
        }

        private static void SetFall(ParticleSystem system, float rate)
        {
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = rate;
            if (rate > 0f && !system.isPlaying) system.Play();
            else if (rate <= 0f && system.isPlaying && system.particleCount == 0) system.Stop();
        }

        // A small umbrella above the walker's head, in one of the shopping-bag colours; shown only in a shower.
        private static void AddUmbrella(Walker walker, Color color)
        {
            GameObject umbrella = new GameObject("Umbrella");
            umbrella.transform.SetParent(walker.root, false);
            Cylinder("Umbrella pole", walker.root.position + new Vector3(0.22f, 1.65f, 0f), new Vector3(0.03f, 0.42f, 0.03f), Navy, umbrella.transform);
            GameObject canopy = new GameObject("Umbrella canopy", typeof(MeshFilter), typeof(MeshRenderer));
            canopy.transform.SetParent(umbrella.transform, false);
            canopy.transform.position = walker.root.position + new Vector3(0.22f, 2.12f, 0f);
            canopy.transform.localScale = new Vector3(1.05f, 0.14f, 1.05f);
            canopy.GetComponent<MeshFilter>().sharedMesh = StylizedGeometry.Cone();
            canopy.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(color);
            umbrella.SetActive(false);
            walker.umbrella = umbrella;
        }
    }
}
