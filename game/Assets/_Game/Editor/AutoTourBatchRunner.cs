using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RepairTown.EditorTools
{
    // Runs the existing Play-mode tour in an isolated Unity project from CI/CLI.
    [InitializeOnLoad]
    public static class AutoTourBatchRunner
    {
        private const string StageKey = "RepairTown.AutoTour.Stage";
        private const string PassKey = "RepairTown.AutoTour.Pass";
        private const string StartedKey = "RepairTown.AutoTour.Started";
        private static readonly string Flag = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/autotour.txt"));

        static AutoTourBatchRunner()
        {
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Tick;
        }

        public static void Usta() { Run("usta"); }
        public static void Input() { Run("input"); }
        public static void Signs() { Run("signs"); }
        public static void Guide() { Run("guide"); }
        public static void Pads() { Run("pads"); }
        public static void Urgent() { Run("urgent"); }
        public static void Combo() { Run("combo"); }
        public static void Crowd() { Run("crowd"); }
        public static void Active() { Run("active"); }

        private static void Run(string stage)
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use the isolated batch Editor for auto tours.");
            SessionState.SetString(StageKey, stage);
            SessionState.SetBool(PassKey, false);
            SessionState.SetFloat(StartedKey, (float)EditorApplication.timeSinceStartup);
            Directory.CreateDirectory(Path.GetDirectoryName(Flag));
            File.WriteAllText(Flag, stage);
            EditorSceneManager.OpenScene(PrototypeBuilder.ScenePath);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            string stage = SessionState.GetString(StageKey, "");
            if (stage == "usta" && condition.StartsWith("PASS Usta tour:", StringComparison.Ordinal))
                SessionState.SetBool(PassKey, true);
            if (stage == "input" && condition.StartsWith("PASS input tour:", StringComparison.Ordinal))
                SessionState.SetBool(PassKey, true);
            if (stage == "guide" && condition.StartsWith("PASS guide tour:", StringComparison.Ordinal))
                SessionState.SetBool(PassKey, true);
            if (stage == "pads" && condition.StartsWith("PASS pads tour:", StringComparison.Ordinal))
                SessionState.SetBool(PassKey, true);
            if (stage == "urgent" && condition.StartsWith("PASS urgent tour:", StringComparison.Ordinal))
                SessionState.SetBool(PassKey, true);
            if (stage == "combo" && condition.StartsWith("PASS combo tour:", StringComparison.Ordinal))
                SessionState.SetBool(PassKey, true);
            if (stage == "crowd" && condition.StartsWith("PASS crowd tour:", StringComparison.Ordinal))
                SessionState.SetBool(PassKey, true);
            if (stage == "active" && condition.StartsWith("PASS active repair tour:", StringComparison.Ordinal))
                SessionState.SetBool(PassKey, true);
        }

        private static void Tick()
        {
            string stage = SessionState.GetString(StageKey, "");
            if (stage.Length == 0) return;
            float elapsed = (float)EditorApplication.timeSinceStartup - SessionState.GetFloat(StartedKey, 0f);
            bool done = !File.Exists(Flag) && elapsed > 2f;
            if (!done && elapsed < 130f) return;
            bool pass = done && ((stage != "usta" && stage != "input" && stage != "guide" && stage != "pads" && stage != "urgent" && stage != "combo" && stage != "crowd" && stage != "active") || SessionState.GetBool(PassKey, false));
            Debug.Log((pass ? "PASS" : "FAIL") + " batch autotour " + stage + " elapsed=" + elapsed.ToString("F1"));
            SessionState.EraseString(StageKey);
            EditorApplication.Exit(pass ? 0 : 1);
        }
    }
}
