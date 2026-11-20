using System;
using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Crash diagnostics and isolation. A session flag shows on the next launch whether the previous one ended
    // without a pause or quit (a crash or a kill), together with the last error. Decorative systems (city, people,
    // traffic, sky, weather, visitors, seasons, effects) run through SafeTick: an exception there is logged once and
    // that system stops, instead of repeating every frame and stopping the workshops' economy after it. On a
    // low-memory warning unused assets are freed and the lighter graphics mode switches on.
    public sealed partial class RepairTownGame
    {
        private const string SessionOpenKey = "rt_session_open";
        private const string LastErrorKey = "rt_last_error";
        private readonly HashSet<string> stoppedSystems = new HashSet<string>();
        private static float nextErrorSave;
        private static RepairTownGame current;
        private static bool safetyHooked;
        private static bool sessionChecked;

        private void InitSafety()
        {
            current = this;
            if (!safetyHooked)
            {
                safetyHooked = true;
                Application.logMessageReceived += RememberError;
                Application.lowMemory += OnLowMemory;
            }
            if (sessionChecked) return;
            sessionChecked = true;
            if (PlayerPrefs.GetInt(SessionOpenKey, 0) == 1)
                Debug.LogWarning("[Çökme] Önceki oturum beklenmedik kapandı. Son hata: " + PlayerPrefs.GetString(LastErrorKey, "(yok)"));
            MarkSession(true);
        }

        private static void MarkSession(bool open)
        {
            PlayerPrefs.SetInt(SessionOpenKey, open ? 1 : 0);
            PlayerPrefs.Save();
        }

        private static void RememberError(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error) return;
            if (Time.realtimeSinceStartup < nextErrorSave) return;
            nextErrorSave = Time.realtimeSinceStartup + 10f;
            string stack = stackTrace ?? "";
            int cut = stack.IndexOf('\n', Math.Min(stack.Length, 200));
            string entry = DateTime.UtcNow.ToString("u") + " " + condition + " | " + (cut > 0 ? stack.Substring(0, cut) : stack);
            PlayerPrefs.SetString(LastErrorKey, entry.Length > 600 ? entry.Substring(0, 600) : entry);
            PlayerPrefs.Save();
        }

        private static void OnLowMemory()
        {
            Debug.LogWarning("[Bellek] Sistem bellek uyarısı; kullanılmayan varlıklar boşaltılıyor, düşük grafik açılıyor.");
            Resources.UnloadUnusedAssets();
            GC.Collect();
            RepairTownGame game = current;
            if (game != null && game.save != null && game.save.lowGraphicsUntilUtcTicks <= DateTime.UtcNow.Ticks)
            {
                game.save.lowGraphicsUntilUtcTicks = DateTime.UtcNow.AddDays(1).Ticks;
                game.ApplyGraphicsQuality();
                game.MarkSaveDirty();
            }
        }

        // Runs one decorative system; a failure stops only that system.
        private void SafeTick(string system, Action<float> tick, float dt)
        {
            if (stoppedSystems.Contains(system)) return;
            try { tick(dt); }
            catch (Exception error)
            {
                stoppedSystems.Add(system);
                Debug.LogError("[Hata] " + system + " durduruldu: " + error);
            }
        }

        private Action<float> tickCity, tickWalkers, tickTraffic, tickSky, tickWeather, tickVisitors, tickSeasons, tickEffects, tickModals, tickAmbience;

        // Cached delegates, so the per-frame calls allocate nothing.
        private void CacheTicks()
        {
            tickCity = TickCity;
            tickWalkers = TickWalkers;
            tickTraffic = TickTraffic;
            tickSky = dt => TickSky(dt);
            tickWeather = TickWeather;
            tickVisitors = TickVisitors;
            tickSeasons = TickSeasons;
            tickEffects = TickEffects;
            tickModals = TickModals;
            tickAmbience = TickAmbience;
        }
    }
}
