using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace RepairTown
{
    // iPhone Taptic feedback (Plugins/iOS/RepairTownHaptics.mm). Silent on other platforms and in the editor.
    public static class Haptics
    {
        public static bool Enabled = true;
        private static float lastPulse = -1f;
        public static bool Supported
        {
#if UNITY_IOS && !UNITY_EDITOR
            get { return true; }
#else
            get { return false; }
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void RT_HapticSelection();
        [DllImport("__Internal")] private static extern void RT_HapticImpact(int style);
        [DllImport("__Internal")] private static extern void RT_HapticSuccess();
#endif

        // A light tick for button taps.
        public static void Tap() { Run(0); }

        // A firm knock for purchases.
        public static void Purchase() { Run(1); }

        // The double "success" pattern for unlocks and celebrations.
        public static void Success() { Run(2); }

        private static void Run(int kind)
        {
            if (!Enabled || !Supported) return;
            if (Time.unscaledTime - lastPulse < 0.12f) return; // several triggers in one moment feel like one
            lastPulse = Time.unscaledTime;
#if UNITY_IOS && !UNITY_EDITOR
            try
            {
                if (kind == 0) RT_HapticSelection();
                else if (kind == 1) RT_HapticImpact(1);
                else RT_HapticSuccess();
            }
            catch (Exception) { Enabled = false; } // never let feedback break a tap
#endif
        }
    }
}
