
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Studios57.DeformableSnow.Editor
{
    internal static class SnowFootprintTrace
    {
        private const int MaxTraceSize = 128;
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };

        internal static SnowSoleProfile CreateProfile()
        {
            if (!TryChoosePng(out var name, out var outline, out float aspect))
                return null;

            string path = EditorUtility.SaveFilePanelInProject("Save Snow Sole Profile", name + " Sole", "asset",
                "Choose where to save the traced footprint.");
            if (string.IsNullOrEmpty(path))
                return null;
            if (File.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                EditorUtility.DisplayDialog("Save Snow Sole Profile", "Choose a new asset name, or edit the existing profile.", "OK");
                return null;
            }

            var profile = ScriptableObject.CreateInstance<SnowSoleProfile>();
            SnowFootprintEditor.WriteOutline(profile, outline, aspect);
            AssetDatabase.CreateAsset(profile, path);
            AssetDatabase.SaveAssetIfDirty(profile);
            return profile;
        }

        internal static bool TryChoosePng(out string name, out Vector2[] outline, out float aspect)
        {
            name = null;
            outline = null;
            aspect = SnowSoleProfile.DefaultAspect;
            string path = EditorUtility.OpenFilePanel("Choose a Footprint PNG", Application.dataPath, "png");
            if (string.IsNullOrEmpty(path))
                return false;

            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(image, File.ReadAllBytes(path)) ||
                    !TryTrace(image.GetPixels32(), image.width, image.height, out outline, out aspect))
                {
                    EditorUtility.DisplayDialog("Trace Footprint", "Use a PNG with a connected sole pointing up on a transparent or contrasting background.", "OK");
                    return false;
                }
                name = Path.GetFileNameWithoutExtension(path);
                return true;
            }
            catch (IOException exception)
            {
                EditorUtility.DisplayDialog("Trace Footprint", exception.Message, "OK");
                return false;
            }
            catch (UnauthorizedAccessException exception)
            {
                EditorUtility.DisplayDialog("Trace Footprint", exception.Message, "OK");
                return false;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        internal static bool TryTrace(Color32[] pixels, int width, int height, out Vector2[] outline, out float aspect)
        {
            outline = null;
            aspect = SnowSoleProfile.DefaultAspect;
            if (pixels == null || width <= 0 || height <= 0 || (long)width * height != pixels.Length)
                return false;
            bool useAlpha = Array.Exists(pixels, pixel => pixel.a < 128);
            bool darkBackground = (Luminance(pixels[0]) + Luminance(pixels[width - 1]) +
                Luminance(pixels[pixels.Length - width]) + Luminance(pixels[pixels.Length - 1])) / 4 < 128;
            // Sample on a bounded grid so contour extraction and simplification stay responsive.
            float scale = Mathf.Min(1f, (float)MaxTraceSize / Mathf.Max(width, height));
            int columns = Mathf.Max(1, Mathf.RoundToInt(width * scale));
            int rows = Mathf.Max(1, Mathf.RoundToInt(height * scale));
            var solid = new bool[columns, rows];
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                int sourceX = (2 * x + 1) * width / (2 * columns);
                int sourceY = (2 * y + 1) * height / (2 * rows);
                Color32 pixel = pixels[sourceY * width + sourceX];
                solid[x, y] = useAlpha ? pixel.a >= 128 : (Luminance(pixel) >= 128) == darkBackground;
            }

            // Clockwise edges keep the solid pixel on the right. Interior edges cancel by omission.
            var edges = new Dictionary<Vector2Int, int>();
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                if (!solid[x, y]) continue;
                if (x == 0 || !solid[x - 1, y]) AddEdge(edges, new Vector2Int(x, y), 0);
                if (y == rows - 1 || !solid[x, y + 1]) AddEdge(edges, new Vector2Int(x, y + 1), 1);
                if (x == columns - 1 || !solid[x + 1, y]) AddEdge(edges, new Vector2Int(x + 1, y + 1), 2);
                if (y == 0 || !solid[x, y - 1]) AddEdge(edges, new Vector2Int(x + 1, y), 3);
            }

            List<Vector2Int> largest = null;
            int largestArea = 0;
            var starts = new List<Vector2Int>(edges.Keys);
            foreach (var start in starts)
            {
                while (edges.TryGetValue(start, out int mask))
                {
                    int direction = 0;
                    while ((mask & (1 << direction)) == 0) direction++;
                    var contour = new List<Vector2Int>();
                    int area = WalkContour(edges, start, direction, contour);
                    if (area > largestArea)
                    {
                        largest = contour;
                        largestArea = area;
                    }
                }
            }

            if (largest == null)
                return false;
            Vector2 min = largest[0];
            Vector2 max = largest[0];
            foreach (Vector2 point in largest)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            var ring = new List<Vector2>(largest.Count + 1);
            foreach (Vector2 point in largest)
                ring.Add((point - min) / (max - min) - Vector2.one * .5f);
            ring.Add(ring[0]);

            var simplified = new List<int>();
            for (float tolerance = .012f; tolerance >= .001f; tolerance *= .5f)
            {
                LineUtility.Simplify(ring, tolerance, simplified);
                if (simplified.Count < 4)
                    continue;
                var candidate = new Vector2[simplified.Count - 1];
                for (int i = 0; i < candidate.Length; i++)
                    candidate[i] = ring[simplified[i]];
                if (SnowSoleProfile.TryTriangulate(candidate, out _))
                {
                    outline = candidate;
                    aspect = ((max.x - min.x) * width / columns) / ((max.y - min.y) * height / rows);
                    return true;
                }
            }
            return false;
        }

        private static void AddEdge(Dictionary<Vector2Int, int> edges, Vector2Int point, int direction)
        {
            edges.TryGetValue(point, out int mask);
            edges[point] = mask | (1 << direction);
        }

        private static int WalkContour(Dictionary<Vector2Int, int> edges, Vector2Int start, int direction,
            List<Vector2Int> contour)
        {
            int area = 0;
            Vector2Int point = start;
            do
            {
                contour.Add(point);
                int remaining = edges[point] & ~(1 << direction);
                if (remaining == 0) edges.Remove(point);
                else edges[point] = remaining;

                Vector2Int next = point + Directions[direction];
                area += next.x * point.y - point.x * next.y;
                point = next;
                if (point == start)
                    return area;
                if (!edges.TryGetValue(point, out int choices))
                    return 0;

                // Keep diagonal pixels on separate contours by taking the right turn first.
                int nextDirection = (direction + 1) % 4;
                while ((choices & (1 << nextDirection)) == 0)
                    nextDirection = (nextDirection + 3) % 4;
                direction = nextDirection;
            } while (true);
        }

        private static int Luminance(Color32 pixel) => (54 * pixel.r + 183 * pixel.g + 19 * pixel.b) / 256;
    }
}
