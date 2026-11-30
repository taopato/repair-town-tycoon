using System.IO;
using UnityEngine;

namespace RepairTown
{
    // Editor only: copies warnings, errors and exceptions from Play mode to Logs/play-console.log,
    // so the console can be read from outside the Editor while testing.
    public static class EditorPlayLog
    {
#if UNITY_EDITOR
        private static string path;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Start()
        {
            path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/play-console.log"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "");
            Application.logMessageReceived -= Write;
            Application.logMessageReceived += Write;
        }

        private static void Write(string message, string stack, LogType type)
        {
            try { File.AppendAllText(path, "[" + type + "] " + message + (type == LogType.Log ? "" : "\n" + stack) + "\n"); }
            catch (IOException) { }
        }
#endif
    }
}
