using System;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Studios57.DeformableSnow.Editor
{
    /// <summary>
    /// Everything the Setup tab needs. Kept as a plain serializable class so the window can
    /// persist it across assembly reloads and so tests can build one without a window.
    /// </summary>
    [Serializable]
    public sealed class DeformableSnowSetupSettings
    {
        /// <summary>Opaque layers eligible for snow. An empty mask allows all opaque layers.</summary>
        public LayerMask SurfaceLayers;

        /// <summary>Objects on these layers are never painted with snow. Characters and props belong here.</summary>
        public LayerMask ExclusionLayers;

        /// <summary>Draw the exclusion mask. Turn off to confirm the mask is what keeps objects clear.</summary>
        public bool UseExclusionMask = true;

        /// <summary>Run the snow composite in the Scene view as well as the Game view.</summary>
        public bool InjectInSceneView = true;

        /// <summary>Rewrite the appearance material to the shipped defaults.</summary>
        public bool ResetAppearance;

        /// <summary>Save the renderer and pipeline assets after they are changed.</summary>
        public bool SaveAssets = true;
    }

    /// <summary>
    /// Configures the URP renderer that draws Deformable Snow. The layer is a renderer
    /// feature, not a scene object, so there is nothing to place in the scene: setup finds
    /// the active URP asset, adds the feature to its default renderer, assigns the appearance
    /// material, and enables the camera depth texture the pass reads.
    ///
    /// All asset mutation lives here so the window stays presentation-only and the EditMode
    /// tests can drive the same path.
    /// </summary>
    public static class DeformableSnowSetup
    {
        private const string MaterialRelativePath = "Materials/PackedSlush.mat";
        private const string AssetsMaterialPath = "Assets/57Studios/DeformableSnow/" + MaterialRelativePath;
        private const string SurfaceShaderName = "57Studios/DeformableSnow/Layer";
        private const string UndoLabel = "Set up Deformable Snow Renderer";
        internal const string FeatureName = "Deformable Snow Layer";

        private const string RendererFeaturesProperty = "m_RendererFeatures";
        private const string RendererFeatureMapProperty = "m_RendererFeatureMap";
        private const string DefaultRendererIndexProperty = "m_DefaultRendererIndex";
        private const string AppearanceMaterialProperty = "appearanceMaterial";
        private const string SurfaceLayersProperty = "surfaceLayers";
        private const string ExclusionLayersProperty = "exclusionLayers";
        private const string UseExclusionMaskProperty = "useExclusionMask";
        private const string InjectInSceneViewProperty = "injectInSceneView";
        private const string ActiveProperty = "m_Active";

        /// <summary>Matches the shader properties written by the old Phase2Setup script.</summary>
        public static readonly Color DefaultSnowColour = new Color(0.62f, 0.68f, 0.76f, 1f);
        public static readonly Color DefaultCompressedColour = new Color(0.40f, 0.44f, 0.47f, 1f);
        public static readonly Color DefaultWetColour = new Color(0.56f, 0.64f, 0.70f, 1f);

        /// <summary>
        /// Absolute AssetDatabase path of the appearance material. Resolves through the package
        /// containing this editor assembly, so local file packages and Git packages both work.
        /// </summary>
        public static string MaterialAssetPath
        {
            get
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(DeformableSnowSetup).Assembly);
                if (package != null)
                    return package.assetPath + "/" + MaterialRelativePath;

                // Asset-package installs live under Assets/ instead of Packages/.
                return AssetsMaterialPath;
            }
        }

        private static string MaterialFolder =>
            System.IO.Path.GetDirectoryName(MaterialAssetPath)?.Replace('\\', '/');

        /// <summary>
        /// Resolves the URP asset driving the active quality level and the default renderer
        /// inside it. Returns a human-readable reason when setup cannot run.
        /// </summary>
        public static string CheckActiveRenderer(out UniversalRenderPipelineAsset pipeline,
            out ScriptableRendererData renderer)
        {
            RenderPipelineAsset active = GraphicsSettings.currentRenderPipeline;
            pipeline = active as UniversalRenderPipelineAsset;
            renderer = null;

            if (active == null)
                return "No Scriptable Render Pipeline is active. Assign a URP asset in "
                    + "Project Settings > Graphics and Quality.";
            if (pipeline == null)
                return "The active pipeline is " + active.GetType().Name
                    + ". Deformable Snow requires URP.";

            return ResolveDefaultRenderer(pipeline, out renderer);
        }

        private static string ResolveDefaultRenderer(UniversalRenderPipelineAsset pipeline,
            out ScriptableRendererData renderer)
        {
            renderer = null;
            var serialized = new SerializedObject(pipeline);
            SerializedProperty indexProperty = serialized.FindProperty(DefaultRendererIndexProperty);
            int index = indexProperty != null ? indexProperty.intValue : 0;

            var renderers = pipeline.rendererDataList;
            if (renderers.Length == 0)
                return "The active URP asset has no renderer data.";

            if (index < 0 || index >= renderers.Length)
                index = 0;

            renderer = renderers[index];
            return renderer == null
                ? "The active URP asset's default renderer is missing."
                : null;
        }

        /// <summary>True when the active renderer already owns a Deformable Snow Layer feature.</summary>
        public static bool HasFeature(ScriptableRendererData renderer) => FindFeature(renderer) != null;

        /// <summary>Copies the installed feature's settings into the Setup tab fields.</summary>
        public static void ReadFeatureSettings(DeformableSnowLayerFeature feature,
            DeformableSnowSetupSettings settings)
        {
            if (feature == null || settings == null)
                return;

            var serialized = new SerializedObject(feature);
            SerializedProperty surfaces = serialized.FindProperty(SurfaceLayersProperty);
            if (surfaces != null)
                settings.SurfaceLayers = surfaces.intValue;

            SerializedProperty layers = serialized.FindProperty(ExclusionLayersProperty);
            if (layers != null)
                settings.ExclusionLayers = layers.intValue;

            SerializedProperty useMask = serialized.FindProperty(UseExclusionMaskProperty);
            if (useMask != null)
                settings.UseExclusionMask = useMask.boolValue;

            SerializedProperty sceneView = serialized.FindProperty(InjectInSceneViewProperty);
            if (sceneView != null)
                settings.InjectInSceneView = sceneView.boolValue;
        }

        /// <summary>The snow feature on this renderer, or null when it has not been added.</summary>
        public static DeformableSnowLayerFeature FindFeature(ScriptableRendererData renderer)
        {
            if (renderer == null)
                return null;

            foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
            {
                if (feature is DeformableSnowLayerFeature snow)
                    return snow;
            }
            return null;
        }

        /// <summary>Short readout of what the Setup tab will change.</summary>
        public static string DescribeActiveRenderer()
        {
            string problem = CheckActiveRenderer(out UniversalRenderPipelineAsset pipeline,
                out ScriptableRendererData renderer);
            if (problem != null)
                return problem;

            var sb = new StringBuilder();
            sb.AppendLine("Pipeline: " + AssetDatabase.GetAssetPath(pipeline));
            sb.AppendLine("Renderer: " + AssetDatabase.GetAssetPath(renderer));
            sb.AppendLine("Feature: " + (HasFeature(renderer) ? "installed" : "not installed"));
            sb.AppendLine("Camera depth texture: " + (pipeline.supportsCameraDepthTexture ? "enabled" : "disabled"));
            sb.AppendLine("Surface shader: " + (Shader.Find(SurfaceShaderName) != null ? "available" : "missing"));
            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// Adds or updates the snow layer on the active renderer. This is the whole Setup
        /// action: no scene object, no volume, and no terrain lookup.
        /// </summary>
        public static string Run(DeformableSnowSetupSettings settings)
        {
            if (settings == null)
                settings = new DeformableSnowSetupSettings();

            string problem = CheckActiveRenderer(out UniversalRenderPipelineAsset pipeline,
                out ScriptableRendererData renderer);
            if (problem != null)
                return problem;

            Shader shader = Shader.Find(SurfaceShaderName);
            if (shader == null)
                return "The surface shader '" + SurfaceShaderName + "' is not available. Recompile first.";

            string rendererPath = AssetDatabase.GetAssetPath(renderer);
            if (!AssetDatabase.IsOpenForEdit(renderer))
                return "The active renderer is read-only: " + rendererPath + ". Check it out or unlock it first.";

            var sb = new StringBuilder();

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoLabel);
            try
            {
                Material material = EnsureMaterial(shader, settings.ResetAppearance, sb);
                if (material == null)
                    return "Could not create or load the appearance material at " + MaterialAssetPath + ".";

                if (pipeline.supportsCameraDepthTexture)
                {
                    sb.AppendLine("Camera depth texture already enabled.");
                }
                else
                {
                    Undo.RecordObject(pipeline, UndoLabel);
                    pipeline.supportsCameraDepthTexture = true;
                    EditorUtility.SetDirty(pipeline);
                    sb.AppendLine("Enabled the camera depth texture on "
                        + AssetDatabase.GetAssetPath(pipeline) + ".");
                }

                EnsureFeature(renderer, material, settings, out bool added);
                sb.AppendLine((added ? "Added " : "Updated ") + FeatureName + " on " + rendererPath + ".");

                if (settings.UseExclusionMask)
                    sb.AppendLine("Exclusion layers: " + settings.ExclusionLayers.value + ".");
                else
                    sb.AppendLine("Exclusion mask disabled.");

                if (settings.SaveAssets)
                {
                    EditorUtility.SetDirty(renderer);
                    renderer.SetDirty();
                    AssetDatabase.SaveAssets();
                    sb.AppendLine("Saved the renderer and pipeline assets.");
                }
                else
                {
                    EditorUtility.SetDirty(renderer);
                    renderer.SetDirty();
                    sb.AppendLine("Assets left dirty; save them when ready.");
                }
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                Debug.LogException(exception);
                return "Renderer setup failed and was rolled back: " + exception.Message;
            }
            Undo.CollapseUndoOperations(undoGroup);
            return sb.ToString();
        }

        /// <summary>Removes the snow layer from the active renderer. The shared material stays.</summary>
        public static string Clear(DeformableSnowSetupSettings settings = null)
        {
            string problem = CheckActiveRenderer(out UniversalRenderPipelineAsset pipeline,
                out ScriptableRendererData renderer);
            if (problem != null)
                return problem;

            if (!AssetDatabase.IsOpenForEdit(renderer))
                return "The active renderer is read-only: " + AssetDatabase.GetAssetPath(renderer) + ".";

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Clear Deformable Snow Renderer");
            bool removed = RemoveFeature(renderer);
            Undo.CollapseUndoOperations(undoGroup);

            if (!removed)
                return "No " + FeatureName + " feature on " + AssetDatabase.GetAssetPath(renderer) + ".";

            if (settings == null || settings.SaveAssets)
                AssetDatabase.SaveAssets();
            return "Removed " + FeatureName + " from " + AssetDatabase.GetAssetPath(renderer) + ".";
        }

        /// <summary>
        /// Adds the feature as a renderer sub-asset, or updates the one already present.
        /// Exposed so tests can drive a temporary renderer instead of the active project one.
        /// </summary>
        public static DeformableSnowLayerFeature EnsureFeature(ScriptableRendererData renderer,
            Material material, DeformableSnowSetupSettings settings, out bool added)
        {
            if (renderer == null)
                throw new ArgumentNullException(nameof(renderer));
            if (settings == null)
                settings = new DeformableSnowSetupSettings();

            added = false;
            DeformableSnowLayerFeature feature = FindFeature(renderer);
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<DeformableSnowLayerFeature>();
                feature.name = FeatureName;
                Undo.RegisterCreatedObjectUndo(feature, UndoLabel);

                if (EditorUtility.IsPersistent(renderer))
                    AssetDatabase.AddObjectToAsset(feature, renderer);

                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

                var serialized = new SerializedObject(renderer);
                SerializedProperty features = serialized.FindProperty(RendererFeaturesProperty);
                SerializedProperty featureMap = serialized.FindProperty(RendererFeatureMapProperty);
                if (features == null)
                    throw new InvalidOperationException("The renderer asset does not expose its renderer feature list.");

                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;

                if (featureMap != null)
                {
                    featureMap.arraySize++;
                    featureMap.GetArrayElementAtIndex(featureMap.arraySize - 1).longValue = localId;
                }

                serialized.ApplyModifiedProperties();
                added = true;
            }

            ConfigureFeature(feature, material, settings);
            EditorUtility.SetDirty(renderer);
            renderer.SetDirty();
            return feature;
        }

        /// <summary>Removes the feature and its sub-asset from the supplied renderer.</summary>
        public static bool RemoveFeature(ScriptableRendererData renderer)
        {
            if (renderer == null)
                return false;

            DeformableSnowLayerFeature feature = FindFeature(renderer);
            if (feature == null)
                return false;

            var serialized = new SerializedObject(renderer);
            SerializedProperty features = serialized.FindProperty(RendererFeaturesProperty);
            SerializedProperty featureMap = serialized.FindProperty(RendererFeatureMapProperty);
            if (features == null)
                return false;

            for (int i = 0; i < features.arraySize; i++)
            {
                if (features.GetArrayElementAtIndex(i).objectReferenceValue != feature)
                    continue;

                features.GetArrayElementAtIndex(i).objectReferenceValue = null;
                features.DeleteArrayElementAtIndex(i);
                if (featureMap != null && i < featureMap.arraySize)
                    featureMap.DeleteArrayElementAtIndex(i);
                serialized.ApplyModifiedProperties();
                break;
            }

            if (EditorUtility.IsPersistent(feature))
                Undo.DestroyObjectImmediate(feature);
            else
                UnityEngine.Object.DestroyImmediate(feature);

            EditorUtility.SetDirty(renderer);
            renderer.SetDirty();
            return true;
        }

        private static void ConfigureFeature(DeformableSnowLayerFeature feature, Material material,
            DeformableSnowSetupSettings settings)
        {
            var serialized = new SerializedObject(feature);
            Undo.RecordObject(feature, UndoLabel);

            SetObject(serialized, AppearanceMaterialProperty, material);
            SetInt(serialized, SurfaceLayersProperty, settings.SurfaceLayers.value);
            SetInt(serialized, ExclusionLayersProperty, settings.ExclusionLayers.value);
            SetBool(serialized, UseExclusionMaskProperty, settings.UseExclusionMask);
            SetBool(serialized, InjectInSceneViewProperty, settings.InjectInSceneView);
            SetBool(serialized, ActiveProperty, true);

            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(feature);
        }

        private static void SetObject(SerializedObject serialized, string propertyName, UnityEngine.Object value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null)
                property.objectReferenceValue = value;
        }

        private static void SetInt(SerializedObject serialized, string propertyName, int value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null)
                property.intValue = value;
        }

        private static void SetBool(SerializedObject serialized, string propertyName, bool value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null)
                property.boolValue = value;
        }

        private static Material EnsureMaterial(Shader shader, bool resetAppearance, StringBuilder sb)
        {
            EnsureFolder(MaterialFolder);

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialAssetPath);
            if (material == null)
            {
                try
                {
                    material = new Material(shader) { name = "PackedSlush" };
                    WriteAppearanceDefaults(material);
                    AssetDatabase.CreateAsset(material, MaterialAssetPath);
                    sb.AppendLine("Created material " + MaterialAssetPath + ".");
                    return material;
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    return null;
                }
            }

            if (material.shader != shader)
                material.shader = shader;

            if (resetAppearance)
            {
                if (!AssetDatabase.IsOpenForEdit(material))
                {
                    sb.AppendLine("Skipped appearance reset: " + MaterialAssetPath + " is read-only.");
                }
                else
                {
                    WriteAppearanceDefaults(material);
                    EditorUtility.SetDirty(material);
                    sb.AppendLine("Reset " + MaterialAssetPath + " to the default appearance.");
                }
            }
            else
            {
                sb.AppendLine("Kept the existing " + MaterialAssetPath + " values.");
            }
            return material;
        }

        private static void WriteAppearanceDefaults(Material material)
        {
            material.SetColor("_SnowColor", DefaultSnowColour);
            material.SetColor("_CompressedColor", DefaultCompressedColour);
            material.SetColor("_WetColor", DefaultWetColour);
            material.SetFloat("_SnowThickness", 0.06f);
            material.SetFloat("_MinimumThickness", 0.012f);
            material.SetFloat("_CompressedThreshold", 0.05f);
            material.SetFloat("_CompressedSoftness", 0.25f);
            material.SetFloat("_WetSpecular", 1.6f);
            material.SetFloat("_WetShininess", 64f);
            material.SetFloat("_NormalStrength", 0.7f);
            material.SetFloat("_DetailStrength", 0.35f);
            material.SetFloat("_DetailScale", 0.62f);
            // Coverage: level ground holds snow, anything steeper sheds it. Grass billboards
            // face sideways and fall below the threshold, which is what keeps them from being
            // painted as flat snow.
            material.SetFloat("_SnowAmount", 1f);
            material.SetFloat("_SlopeThreshold", 0.62f);
            material.SetFloat("_SlopeSoftness", 0.22f);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
