using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Studios57.DeformableSnow.Editor.Tests
{
    public sealed class SnowLayerMaskTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void LayerMasks_UseDisplacedCutoutDepthAndKeepExclusionsWhenSelectingSurfaces(bool orthographic)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("This test needs a graphics device for render texture readback.");

            const int groundLayer = 3;
            const int leafLayer = 6;
            const int groundBit = 1 << groundLayer;
            const int leafBit = 1 << leafLayer;
            var oldPipeline = GraphicsSettings.defaultRenderPipeline;
            var oldQualityPipeline = QualitySettings.renderPipeline;
            var oldTarget = RenderTexture.active;
            var root = new GameObject("Snow layer mask test") { hideFlags = HideFlags.HideAndDontSave };
            var target = new RenderTexture(128, 128, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            var folder = "Assets/SnowMaskTest-" + Guid.NewGuid().ToString("N");
            Material ground = null;
            Material cutout = null;

            try
            {
                AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, folder + "/Renderer.asset");
                var pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, folder + "/Pipeline.asset");
                pipeline.supportsCameraDepthTexture = true;
                var feature = ScriptableObject.CreateInstance<DeformableSnowLayerFeature>();
                AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
                renderer.SetDirty();
                GraphicsSettings.defaultRenderPipeline = pipeline;
                QualitySettings.renderPipeline = pipeline;

                ground = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                ground.SetColor("_BaseColor", new Color(.65f, .04f, .02f));
                Shader shader = Shader.Find("Hidden/57Studios/Tests/SnowCutout");
                Assert.IsNotNull(shader);
                cutout = new Material(shader);
                var origin = new Vector3(4000, 0, 4000);
                Quad(root.transform, ground, groundLayer, origin, 16f);
                Quad(root.transform, cutout, leafLayer, origin + Vector3.up * 0.5f, 4f);

                var view = new GameObject("Camera");
                view.transform.SetParent(root.transform);
                var camera = view.AddComponent<Camera>();
                camera.enabled = false;
                camera.transform.SetPositionAndRotation(origin + Vector3.up * 9f, Quaternion.Euler(90, 0, 0));
                camera.farClipPlane = 80f;
                camera.orthographic = orthographic;
                camera.orthographicSize = 4f;
                camera.cullingMask = groundBit | leafBit;
                camera.targetTexture = target;
                camera.GetUniversalAdditionalCameraData().requiresColorTexture = true;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                int leaf = Mathf.RoundToInt(camera.WorldToScreenPoint(origin + new Vector3(1, 0, 0)).x);
                int gap = Mathf.RoundToInt(camera.WorldToScreenPoint(origin + new Vector3(-1, 0, 0)).x);
                var sun = new GameObject("Light");
                sun.transform.SetParent(root.transform);
                sun.transform.rotation = Quaternion.Euler(70, 0, 0);
                sun.AddComponent<Light>().type = LightType.Directional;

                (Color32 Leaf, Color32 Gap) Render(int surfaces, int exclusions, bool enabled = true)
                {
                    var settings = new SerializedObject(feature);
                    settings.FindProperty("surfaceLayers").intValue = surfaces;
                    settings.FindProperty("exclusionLayers").intValue = exclusions;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    feature.Enabled = enabled;
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
                    RenderTexture.active = oldTarget;
                    return (pixels.GetPixel(leaf, 64), pixels.GetPixel(gap, 64));
                }

                Render(0, 0, false);
                var bare = Render(0, 0, false);
                var unrestricted = Render(0, 0);
                Assert.Greater(Distance(bare.Leaf, unrestricted.Leaf), 40);
                Assert.Greater(Distance(bare.Gap, unrestricted.Gap), 40);

                var selected = Render(leafBit, 0);
                Assert.Less(Distance(selected.Leaf, unrestricted.Leaf), 10, "Selected cutout receives snow.");
                Assert.Less(Distance(selected.Gap, bare.Gap), 10, "Ground through the cutout is unselected.");

                var overlap = Render(leafBit | groundBit, leafBit);
                Assert.Less(Distance(overlap.Leaf, bare.Leaf), 10, "Exclusion takes priority over selection.");
                Assert.Less(Distance(overlap.Gap, unrestricted.Gap), 10, "Ground through the cutout retains snow.");

                var excludedOnly = Render(0, leafBit);
                Assert.Less(Distance(excludedOnly.Leaf, bare.Leaf), 10);
                Assert.Less(Distance(excludedOnly.Gap, unrestricted.Gap), 10);
            }
            finally
            {
                GraphicsSettings.defaultRenderPipeline = oldPipeline;
                QualitySettings.renderPipeline = oldQualityPipeline;
                RenderTexture.active = oldTarget;
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(ground);
                Object.DestroyImmediate(cutout);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(pixels);
                AssetDatabase.DeleteAsset(folder);
            }
        }

        private static int Distance(Color32 a, Color32 b) =>
            Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        private static void Quad(Transform parent, Material material, int layer, Vector3 position, float size)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.layer = layer;
            quad.transform.SetParent(parent);
            quad.transform.SetPositionAndRotation(position, Quaternion.Euler(90, 0, 0));
            quad.transform.localScale = new Vector3(size, size, 1f);
            quad.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
