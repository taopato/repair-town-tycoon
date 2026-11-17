using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RepairTown.EditorTools
{
    public static class UrpSetup
    {
        private const string Folder = "Assets/_Game/Rendering";
        private const string RendererPath = Folder + "/RepairTownRenderer.asset";
        private const string PipelinePath = Folder + "/RepairTownURP.asset";
        private const string VolumePath = "Assets/_Game/Resources/RepairTownVolume.asset";
        private const string MaterialPath = "Assets/_Game/Resources/PrototypeMaterial.mat";

        [MenuItem("Repair Town/Configure URP")]
        public static void Configure()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
            }
            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            pipeline.supportsHDR = false;
            pipeline.msaaSampleCount = 1;
            pipeline.renderScale = 1f;
            pipeline.mainLightShadowmapResolution = 1024;
            pipeline.shadowDistance = 25f;
            pipeline.shadowCascadeCount = 1;
            SerializedObject serializedPipeline = new SerializedObject(pipeline);
            serializedPipeline.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            serializedPipeline.FindProperty("m_SoftShadowsSupported").boolValue = true;
            serializedPipeline.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumePath);
            }
            if (!profile.TryGet(out ColorAdjustments color)) color = profile.Add<ColorAdjustments>(true);
            if (AssetDatabase.GetAssetPath(color) != VolumePath) AssetDatabase.AddObjectToAsset(color, profile);
            color.postExposure.Override(0.08f);
            color.saturation.Override(4f);
            EditorUtility.SetDirty(profile);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;

            Material prototype = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (prototype == null || shader == null) throw new InvalidOperationException("URP Lit or PrototypeMaterial missing");
            Color tint = prototype.color;
            prototype.shader = shader;
            prototype.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(prototype);
            AssetDatabase.SaveAssets();
            Debug.Log("Repair Town URP configured with " + pipeline.name);
        }
    }
}
