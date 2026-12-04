using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Studios57.DeformableSnow.Editor.Tests
{
    public sealed class SnowFootprintTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void TracePreservesAConcaveSoleAndIgnoresDetachedPixels(bool alpha)
        {
            const int width = 20;
            const int height = 32;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                bool sole = x >= 3 && x < 16 && y >= 3 && y < 28 && (y < 11 || y >= 19 || x < 9);
                bool foreground = sole || (x == 18 && y == 30);
                pixels[y * width + x] = alpha
                    ? new Color32(0, 0, 0, foreground ? (byte)255 : (byte)0)
                    : new Color32(foreground ? (byte)0 : (byte)255, foreground ? (byte)0 : (byte)255,
                        foreground ? (byte)0 : (byte)255, 255);
            }

            Assert.IsTrue(SnowFootprintTrace.TryTrace(pixels, width, height, out var outline, out float aspect));
            Assert.That(aspect, Is.EqualTo(13f / 25f).Within(.001f));
            Assert.IsTrue(SnowSoleProfile.TryTriangulate(outline, out var triangles));

            float area = 0f;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector2 a = outline[triangles[i + 1]] - outline[triangles[i]];
                Vector2 b = outline[triangles[i + 2]] - outline[triangles[i]];
                area += Mathf.Abs(a.x * b.y - a.y * b.x) * .5f;
            }
            Assert.That(area, Is.EqualTo((13f * 25 - 7 * 8) / (13f * 25)).Within(.01f));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TraceJoinsSeparatedTreadsAcrossTheHeelGap(bool alpha)
        {
            const int width = 256;
            const int height = 300;
            var pixels = new Color32[width * height];
            var paper = alpha ? new Color32(0, 0, 0, 0) : new Color32(255, 255, 255, 255);
            var ink = new Color32(0, 0, 0, 255);
            System.Array.Fill(pixels, paper);

            // Four rows of separate toe blocks, and two narrower rows at the heel.
            for (int row = 0; row < 4; row++)
            for (int column = 0; column < 3; column++)
            for (int y = 154 + row * 14; y < 162 + row * 14; y++)
            for (int x = 96 + column * 14; x < 106 + column * 14; x++)
                pixels[y * width + x] = ink;

            for (int row = 0; row < 2; row++)
            for (int column = 0; column < 2; column++)
            for (int y = 91 + row * 13; y < 100 + row * 13; y++)
            for (int x = 102 + column * 16; x < 112 + column * 16; x++)
                pixels[y * width + x] = ink;

            // A single block in the bridge must not pull both sides of the outline inward.
            for (int y = 130; y < 138; y++)
            for (int x = 123; x < 131; x++)
                pixels[y * width + x] = ink;

            pixels[8 * width + 8] = ink;
            Assert.IsTrue(SnowFootprintTrace.TryTrace(pixels, width, height, out var outline, out float aspect));
            Assert.That(aspect, Is.EqualTo(38f / 113f).Within(.015f));
            Assert.IsTrue(SnowSoleProfile.TryTriangulate(outline, out var triangles));
            Assert.That(triangles.Length, Is.GreaterThanOrEqualTo(12));

            Assert.IsTrue(ContainsTrianglePoint(outline, triangles, new Vector2(0f, -.12f)),
                "The blank gap between heel and toe must be inside the traced perimeter.");
            Assert.IsFalse(ContainsTrianglePoint(outline, triangles, new Vector2(.48f, -.4f)),
                "The perimeter should narrow around the heel.");
        }

        private static bool ContainsTrianglePoint(Vector2[] outline, int[] triangles, Vector2 point)
        {
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector2 a = outline[triangles[i]];
                Vector2 b = outline[triangles[i + 1]];
                Vector2 c = outline[triangles[i + 2]];
                if (Side(a, b, point) <= 0f && Side(b, c, point) <= 0f && Side(c, a, point) <= 0f)
                    return true;
            }
            return false;
        }

        private static float Side(Vector2 a, Vector2 b, Vector2 p)
            => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

        [Test]
        public void TraceRejectsAnEmptyMask()
        {
            Assert.IsFalse(SnowFootprintTrace.TryTrace(new Color32[64], 8, 8, out _, out _));
        }

        [Test]
        public void CharacterSetupCreatesColliderFreeSolesAndUpgradesExistingProbesInPlace()
        {
            string folderName = "SnowFootprintTests-" + System.Guid.NewGuid().ToString("N");
            string folder = "Assets/" + folderName;
            AssetDatabase.CreateFolder("Assets", folderName);
            var root = new GameObject("Character");
            try
            {
                var left = new GameObject("Left");
                left.transform.SetParent(root.transform);
                var right = new GameObject("Right");
                right.transform.SetParent(root.transform);
                var legacyProbe = new GameObject("Snow Footprint - Left");
                legacyProbe.transform.SetParent(left.transform);
                var legacyBox = legacyProbe.AddComponent<BoxCollider>();
                legacyBox.center = new Vector3(0f, -.12f, .065f);
                legacyBox.size = new Vector3(.17f, .09f, .31f);
                legacyBox.enabled = false;
                legacyProbe.AddComponent<DeformableSnowDeformer>().SetFootprint(legacyBox);

                var profile = ScriptableObject.CreateInstance<SnowSoleProfile>();
                AssetDatabase.CreateAsset(profile, folder + "/Sole.asset");
                string prefabPath = folder + "/Character.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                var settings = new DeformableSnowCharacterSettings
                {
                    Prefab = prefab,
                    FootBones = { [0] = prefab.transform.GetChild(0), [1] = prefab.transform.GetChild(1) },
                    SoleProfile = profile
                };

                Assert.IsTrue(DeformableSnowCharacterSetup.Apply(new[] { settings }, out var report), report);
                var probes = prefab.GetComponentsInChildren<DeformableSnowDeformer>();
                Assert.That(probes.Length, Is.EqualTo(2));
                Assert.IsNull(probes[0].SoleProfile);
                Assert.AreSame(profile, probes[1].SoleProfile);
                Assert.IsNull(probes[1].GetComponent<Collider>());
                Assert.IsTrue(new SerializedObject(probes[1]).FindProperty("mirrorSole").boolValue);

                settings.UpdateExistingFootprints = true;
                Assert.IsTrue(DeformableSnowCharacterSetup.Apply(new[] { settings }, out report), report);
                probes = prefab.GetComponentsInChildren<DeformableSnowDeformer>();
                Assert.That(probes.Length, Is.EqualTo(2));
                Assert.AreSame(profile, probes[0].SoleProfile);
                Assert.IsFalse(probes[0].GetComponent<Collider>().enabled);
                using var serialized = new SerializedObject(probes[0]);
                Assert.That(serialized.FindProperty("soleCenter").vector3Value, Is.EqualTo(legacyBox.center));
                Assert.That(serialized.FindProperty("soleSize").vector3Value, Is.EqualTo(legacyBox.size));
            }
            finally
            {
                Object.DestroyImmediate(root);
                AssetDatabase.DeleteAsset(folder);
            }
        }
    }
}
