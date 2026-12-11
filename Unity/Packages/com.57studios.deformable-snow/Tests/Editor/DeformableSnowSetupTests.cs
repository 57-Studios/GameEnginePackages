using NUnit.Framework;
using Studios57.DeformableSnow;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Studios57.DeformableSnow.Editor.Tests
{
    /// <summary>
    /// Exercises the renderer setup path that the Setup tab drives. Tests create their own
    /// temporary renderer asset so they never modify the project's active renderer.
    /// </summary>
    public sealed class DeformableSnowSetupTests
    {
        private const string TestArtifactFolder = "Assets/TestArtifacts/DeformableSnow";

        private UniversalRendererData rendererData;
        private string rendererPath;
        private Material material;

        [SetUp]
        public void SetUp()
        {
            EnsureFolder(TestArtifactFolder);

            rendererPath = AssetDatabase.GenerateUniqueAssetPath(TestArtifactFolder + "/SetupTestRenderer.asset");
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, rendererPath);

            material = AssetDatabase.LoadAssetAtPath<Material>(DeformableSnowSetup.MaterialAssetPath);
            Assert.IsNotNull(material, "The package appearance material must be importable in the editor.");
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(rendererPath))
                AssetDatabase.DeleteAsset(rendererPath);
            rendererData = null;
            rendererPath = null;
            material = null;
        }

        [OneTimeTearDown]
        public void CleanupTestArtifacts()
        {
            if (AssetDatabase.IsValidFolder(TestArtifactFolder))
                AssetDatabase.DeleteAsset(TestArtifactFolder);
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

        private static SerializedProperty FeatureProperty(DeformableSnowLayerFeature feature, string name)
            => new SerializedObject(feature).FindProperty(name);

        [Test]
        public void EnsureFeature_AddsOneFeatureAndAssignsTheMaterial()
        {
            var settings = new DeformableSnowSetupSettings
            {
                ExclusionLayers = 1 << 8,
                UseExclusionMask = true,
                InjectInSceneView = false
            };

            DeformableSnowLayerFeature feature = DeformableSnowSetup.EnsureFeature(rendererData, material, settings, out bool added);

            Assert.IsTrue(added);
            Assert.IsNotNull(feature);
            Assert.IsTrue(DeformableSnowSetup.HasFeature(rendererData));
            Assert.AreSame(material, FeatureProperty(feature, "appearanceMaterial").objectReferenceValue);
            Assert.AreEqual(0, FeatureProperty(feature, "surfaceLayers").intValue);
            Assert.AreEqual(1 << 8, FeatureProperty(feature, "exclusionLayers").intValue);
            Assert.IsTrue(FeatureProperty(feature, "useExclusionMask").boolValue);
            Assert.IsFalse(FeatureProperty(feature, "injectInSceneView").boolValue);
            Assert.IsTrue(feature.isActive, "Setup must leave the feature enabled.");
        }

        [Test]
        public void EnsureFeature_IsIdempotent()
        {
            var settings = new DeformableSnowSetupSettings();

            DeformableSnowSetup.EnsureFeature(rendererData, material, settings, out bool firstAdded);
            DeformableSnowSetup.EnsureFeature(rendererData, material, settings, out bool secondAdded);

            Assert.IsTrue(firstAdded);
            Assert.IsFalse(secondAdded, "A second run must update the existing feature, not add another.");
            Assert.AreEqual(1, rendererData.rendererFeatures.Count);
        }

        [Test]
        public void EnsureFeature_UpdatesAnExistingFeature()
        {
            var first = new DeformableSnowSetupSettings
            {
                ExclusionLayers = 1 << 8,
                UseExclusionMask = true,
                InjectInSceneView = true
            };
            var second = new DeformableSnowSetupSettings
            {
                ExclusionLayers = 1 << 9,
                UseExclusionMask = false,
                InjectInSceneView = false
            };

            DeformableSnowLayerFeature feature = DeformableSnowSetup.EnsureFeature(rendererData, material, first, out _);
            DeformableSnowSetup.EnsureFeature(rendererData, material, second, out bool added);

            Assert.IsFalse(added);
            Assert.AreEqual(1 << 9, FeatureProperty(feature, "exclusionLayers").intValue);
            Assert.IsFalse(FeatureProperty(feature, "useExclusionMask").boolValue);
            Assert.IsFalse(FeatureProperty(feature, "injectInSceneView").boolValue);
        }

        [Test]
        public void ReadFeatureSettings_RestoresInstalledValues()
        {
            var installed = new DeformableSnowSetupSettings
            {
                ExclusionLayers = 1 << 8,
                UseExclusionMask = false,
                InjectInSceneView = false
            };
            DeformableSnowLayerFeature feature = DeformableSnowSetup.EnsureFeature(rendererData, material, installed, out _);

            var read = new DeformableSnowSetupSettings();
            DeformableSnowSetup.ReadFeatureSettings(feature, read);

            Assert.AreEqual(1 << 8, read.ExclusionLayers.value);
            Assert.IsFalse(read.UseExclusionMask);
            Assert.IsFalse(read.InjectInSceneView);
        }

        [Test]
        public void EnsureFeature_RoundTripsSurfaceLayersOnRepeatedSetup()
        {
            var installed = new DeformableSnowSetupSettings { SurfaceLayers = 1 << 6 };
            var feature = DeformableSnowSetup.EnsureFeature(rendererData, material, installed, out _);

            var settings = new DeformableSnowSetupSettings();
            DeformableSnowSetup.ReadFeatureSettings(feature, settings);
            Assert.AreEqual(1 << 6, settings.SurfaceLayers.value);

            settings.ExclusionLayers = 1 << 6;
            DeformableSnowSetup.EnsureFeature(rendererData, material, settings, out bool added);
            Assert.IsFalse(added);
            Assert.AreEqual(1 << 6, FeatureProperty(feature, "surfaceLayers").intValue);
            Assert.AreEqual(1 << 6, FeatureProperty(feature, "exclusionLayers").intValue);

            settings.SurfaceLayers = 1 << 3;
            DeformableSnowSetup.EnsureFeature(rendererData, material, settings, out _);
            Assert.AreEqual(1 << 3, FeatureProperty(feature, "surfaceLayers").intValue);
        }

        [Test]
        public void RemoveFeature_DeletesTheFeatureFromTheRenderer()
        {
            var settings = new DeformableSnowSetupSettings();
            DeformableSnowSetup.EnsureFeature(rendererData, material, settings, out _);
            Assert.IsTrue(DeformableSnowSetup.HasFeature(rendererData));

            bool removed = DeformableSnowSetup.RemoveFeature(rendererData);

            Assert.IsTrue(removed);
            Assert.IsFalse(DeformableSnowSetup.HasFeature(rendererData));
            Assert.AreEqual(0, rendererData.rendererFeatures.Count);

            Object[] remaining = AssetDatabase.LoadAllAssetsAtPath(rendererPath);
            Assert.IsFalse(System.Array.Exists(remaining, asset => asset is DeformableSnowLayerFeature),
                "Removing the feature must not leave an orphaned sub-asset behind.");
        }

        [Test]
        public void RemoveFeature_WhenMissing_ReturnsFalse()
        {
            bool removed = DeformableSnowSetup.RemoveFeature(rendererData);

            Assert.IsFalse(removed);
            Assert.AreEqual(0, rendererData.rendererFeatures.Count);
        }

        [Test]
        public void CheckActiveRenderer_ReportsTheProjectUrpRenderer()
        {
            string problem = DeformableSnowSetup.CheckActiveRenderer(out UniversalRenderPipelineAsset pipeline,
                out ScriptableRendererData renderer);

            Assert.IsNull(problem);
            Assert.IsNotNull(pipeline);
            Assert.IsNotNull(renderer);
            StringAssert.Contains("Universal", pipeline.GetType().Namespace);
        }
    }
}
