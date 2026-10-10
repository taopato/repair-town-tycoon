using System;
using System.IO;
using RepairTown;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RepairTown.EditorTools
{
    public static class PrototypeBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/WorkshopPrototype.unity";
        private const string MaterialPath = "Assets/_Game/Resources/PrototypeMaterial.mat";

        [MenuItem("Repair Town/Create or Update Prototype Scene")]
        public static void CreateOrUpdate()
        {
            EnsureMaterial();
            Directory.CreateDirectory("Assets/_Game/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject root = new GameObject("Repair Town Game");
            root.AddComponent<RepairTownGame>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Repair Town prototype scene saved: " + ScenePath);
        }

        [MenuItem("Repair Town/Build Windows Test")]
        public static void BuildWindows()
        {
            EnsureScene();
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Artifacts/Windows"));
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, "RepairTown.exe");
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Windows build failed: " + report.summary.result);
            Debug.Log("Windows build ready: " + path);
        }

        [MenuItem("Repair Town/Build Android Test APK")]
        public static void BuildAndroid()
        {
            EnsureScene();
            PlayerSettings.companyName = "Taopato";
            PlayerSettings.productName = "Repair Town Prototype";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.taopato.repairtown.prototype");
            PlayerSettings.bundleVersion = "0.5.0";
            PlayerSettings.Android.bundleVersionCode = 6;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            EditorUserBuildSettings.buildAppBundle = false;
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Artifacts/Android"));
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, "RepairTown-0.5.0-arm64-dev.apk");
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.Development
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Android build failed: " + report.summary.result);
            Debug.Log("Android build ready: " + path);
        }

        private static void EnsureScene()
        {
            EnsureMaterial();
            if (!File.Exists(ScenePath)) CreateOrUpdate();
        }

        private static void EnsureMaterial()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null) return;
            Directory.CreateDirectory("Assets/_Game/Resources");
            Shader shader = Shader.Find("Standard");
            if (shader == null) throw new Exception("Built-in Standard shader was not found in the Editor.");
            Material material = new Material(shader) { name = "Prototype Material" };
            AssetDatabase.CreateAsset(material, MaterialPath);
            AssetDatabase.SaveAssets();
        }
    }
}
