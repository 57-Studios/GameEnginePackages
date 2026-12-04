
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Studios57.DeformableSnow.Editor
{
    internal static class SnowFootprintTrace
    {
        private const int MaxTraceSize = 256;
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
                    EditorUtility.DisplayDialog("Trace Footprint", "Use a PNG cropped to one footprint with the toe pointing up and a transparent or contrasting background.", "OK");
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
            bool IsForeground(Color32 pixel) =>
                useAlpha ? pixel.a >= 128 : (Luminance(pixel) >= 128) == darkBackground;

            // Crop before downsampling so a small print on a large canvas keeps its edge detail.
            int left = width, right = -1, bottom = height, top = -1;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (!IsForeground(pixels[y * width + x])) continue;
                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x);
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y);
            }
            if (right < left) return false;

            int cropWidth = right - left + 1;
            int cropHeight = top - bottom + 1;
            float scale = Mathf.Min(1f, (float)MaxTraceSize / Mathf.Max(cropWidth, cropHeight));
            int columns = Mathf.Max(1, Mathf.RoundToInt(cropWidth * scale));
            int rows = Mathf.Max(1, Mathf.RoundToInt(cropHeight * scale));
            var solid = new bool[columns, rows];
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                int sourceX = left + (2 * x + 1) * cropWidth / (2 * columns);
                int sourceY = bottom + (2 * y + 1) * cropHeight / (2 * rows);
                solid[x, y] = IsForeground(pixels[sourceY * width + sourceX]);
            }

            List<Vector2> perimeter = TracePerimeter(solid, columns, rows);
            if (perimeter == null || !TrySimplify(perimeter, out outline, out Vector2 size))
                return false;
            aspect = (size.x * cropWidth / columns) / (size.y * cropHeight / rows);
            return true;
        }

        private static List<Vector2> TracePerimeter(bool[,] solid, int columns, int rows)
        {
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

            var contours = new List<(List<Vector2Int> Points, int Area)>();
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
                    if (area <= 0) continue;
                    contours.Add((contour, area));
                    if (area > largestArea)
                    {
                        largest = contour;
                        largestArea = area;
                    }
                }
            }
            if (largest == null) return null;

            // Keep a continuous silhouette exact. For tread prints, use the outside edges
            // of the substantial blocks and leave small detached specks out of the perimeter.
            contours.RemoveAll(contour => contour.Points != largest && contour.Area < Mathf.Max(6f, largestArea * .07f));
            if (contours.Count > 1)
                return JoinTreadEdges(contours, rows);
            return largest.ConvertAll(point => (Vector2)point);
        }

        private static List<Vector2> JoinTreadEdges(List<(List<Vector2Int> Points, int Area)> contours, int rows)
        {
            var minX = new float[rows + 1];
            var maxX = new float[rows + 1];
            Array.Fill(minX, float.PositiveInfinity);
            Array.Fill(maxX, float.NegativeInfinity);
            int first = rows, last = 0;
            foreach (var contour in contours)
            foreach (var point in contour.Points)
            {
                minX[point.y] = Mathf.Min(minX[point.y], point.x);
                maxX[point.y] = Mathf.Max(maxX[point.y], point.x);
                first = Mathf.Min(first, point.y);
                last = Mathf.Max(last, point.y);
            }

            float widestSpan = 0f;
            for (int y = first; y <= last; y++)
                widestSpan = Mathf.Max(widestSpan, maxX[y] - minX[y]);

            // Inside the sole, a narrow isolated tread on one side gives no evidence
            // for the opposite boundary. Keep tapered tips and bridge all interior gaps.
            float fullSpan = widestSpan * .55f;
            int firstWide = first, lastWide = last;
            while (maxX[firstWide] - minX[firstWide] < fullSpan) firstWide++;
            while (maxX[lastWide] - minX[lastWide] < fullSpan) lastWide--;

            int previous = first;
            for (int y = first + 1; y <= last; y++)
            {
                if (float.IsPositiveInfinity(minX[y]) ||
                    (y > firstWide && y < lastWide && maxX[y] - minX[y] < fullSpan))
                    continue;
                for (int gap = previous + 1; gap < y; gap++)
                {
                    float t = (float)(gap - previous) / (y - previous);
                    minX[gap] = Mathf.Lerp(minX[previous], minX[y], t);
                    maxX[gap] = Mathf.Lerp(maxX[previous], maxX[y], t);
                }
                previous = y;
            }

            // Fill small inward notches along each outside edge while keeping wider curves.
            int radius = Mathf.Max(1, Mathf.RoundToInt((last - first) * .025f));
            minX = FilterEdge(FilterEdge(minX, first, last, radius, true), first, last, radius, false);
            maxX = FilterEdge(FilterEdge(maxX, first, last, radius, false), first, last, radius, true);
            var perimeter = new List<Vector2>((last - first + 1) * 2);
            for (int y = first; y <= last; y++)
                perimeter.Add(new Vector2(SmoothEdge(minX, y, first, last), y));
            for (int y = last; y >= first; y--)
                perimeter.Add(new Vector2(SmoothEdge(maxX, y, first, last), y));
            return perimeter;
        }

        private static float[] FilterEdge(float[] edge, int first, int last, int radius, bool minimum)
        {
            var filtered = new float[edge.Length];
            for (int y = first; y <= last; y++)
            {
                float value = edge[y];
                for (int sample = Mathf.Max(first, y - radius); sample <= Mathf.Min(last, y + radius); sample++)
                    value = minimum ? Mathf.Min(value, edge[sample]) : Mathf.Max(value, edge[sample]);
                filtered[y] = value;
            }
            return filtered;
        }

        private static float SmoothEdge(float[] edge, int y, int first, int last)
            => (edge[Mathf.Max(first, y - 1)] + 2f * edge[y] + edge[Mathf.Min(last, y + 1)]) * .25f;

        private static bool TrySimplify(List<Vector2> perimeter, out Vector2[] outline, out Vector2 size)
        {
            outline = null;
            Vector2 min = perimeter[0];
            Vector2 max = perimeter[0];
            foreach (Vector2 point in perimeter)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            size = max - min;

            var ring = new List<Vector2>(perimeter.Count + 1);
            foreach (Vector2 point in perimeter)
                ring.Add((point - min) / size - Vector2.one * .5f);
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
