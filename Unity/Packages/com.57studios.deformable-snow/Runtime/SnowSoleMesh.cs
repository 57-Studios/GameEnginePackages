using System.Collections.Generic;
using UnityEngine;

namespace Studios57.DeformableSnow
{
    internal static class SnowSoleMesh
    {
        private const float Epsilon = .000001f;

        // Used for new profiles and by the editor's reset command.
        public static Vector2[] DefaultOutline() => new Vector2[]
        {
            new(-.03f, .50f), new(.16f, .49f), new(.31f, .45f), new(.43f, .38f),
            new(.49f, .29f), new(.50f, .20f), new(.45f, .11f), new(.34f, .03f),
            new(.22f, -.04f), new(.15f, -.11f), new(.14f, -.18f), new(.20f, -.24f),
            new(.28f, -.30f), new(.33f, -.36f), new(.31f, -.42f), new(.25f, -.47f),
            new(.14f, -.50f), new(-.02f, -.50f), new(-.18f, -.48f), new(-.28f, -.44f),
            new(-.33f, -.37f), new(-.35f, -.29f), new(-.36f, -.20f), new(-.40f, -.10f),
            new(-.45f, .00f), new(-.49f, .10f), new(-.50f, .20f), new(-.47f, .30f),
            new(-.40f, .39f), new(-.28f, .46f), new(-.15f, .49f)
        };

        public static Mesh Create(Vector2[] outline)
        {
            // Left sole in the unit footprint box. +Z is the toe and +X is the inner arch.
            // The flat caps produce one continuous impression with no tread pattern.
            if (!TryTriangulate(outline, out int[] face))
            {
                outline = DefaultOutline();
                TryTriangulate(outline, out face);
            }

            int count = outline.Length;
            var vertices = new Vector3[count * 2];
            var triangles = new int[count * 6 + face.Length * 2];
            for (int i = 0; i < count; i++)
            {
                Vector2 point = outline[i];
                vertices[i] = new Vector3(point.x, -.5f, point.y);
                vertices[count + i] = new Vector3(point.x, .5f, point.y);

                int next = (i + 1) % count;
                int index = i * 6;
                triangles[index] = i;
                triangles[index + 1] = next;
                triangles[index + 2] = count + next;
                triangles[index + 3] = i;
                triangles[index + 4] = count + next;
                triangles[index + 5] = count + i;
            }
            for (int i = 0; i < face.Length; i += 3)
            {
                int index = count * 6 + i * 2;
                triangles[index] = face[i + 2];
                triangles[index + 1] = face[i + 1];
                triangles[index + 2] = face[i];
                triangles[index + 3] = count + face[i];
                triangles[index + 4] = count + face[i + 1];
                triangles[index + 5] = count + face[i + 2];
            }

            return new Mesh
            {
                name = "Snow Sole",
                hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild,
                vertices = vertices,
                triangles = triangles
            };
        }

        public static bool TryTriangulate(IReadOnlyList<Vector2> points, out int[] triangles)
        {
            triangles = null;
            if (points == null || points.Count < 3) return false;

            var ring = new List<int>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Count];
                if (!(Mathf.Abs(a.x) <= .5f && Mathf.Abs(a.y) <= .5f) || (a - b).sqrMagnitude <= Epsilon * Epsilon)
                    return false;

                int last = i == 0 ? points.Count - 1 : points.Count;
                for (int j = i + 2; j < last; j++)
                    if (Intersects(a, b, points[j], points[(j + 1) % points.Count]))
                        return false;
                ring.Add(i);
            }

            var result = new int[(points.Count - 2) * 3];
            int write = 0;
            // Clip convex corners until the whole outline is filled, including the concave arch.
            for (int i = 0; ring.Count >= 3;)
            {
                if (i == ring.Count) return false;
                int a = ring[(i + ring.Count - 1) % ring.Count];
                int b = ring[i];
                int c = ring[(i + 1) % ring.Count];
                if (IsEar(points, ring, a, b, c))
                {
                    result[write++] = a;
                    result[write++] = b;
                    result[write++] = c;
                    ring.RemoveAt(i);
                    i = 0;
                }
                else i++;
            }
            triangles = result;
            return true;
        }

        private static bool IsEar(IReadOnlyList<Vector2> points, List<int> ring, int a, int b, int c)
        {
            Vector2 start = points[a];
            Vector2 middle = points[b];
            Vector2 end = points[c];
            if (Cross(start, middle, end) >= -Epsilon) return false;
            foreach (int index in ring)
            {
                if (index == a || index == b || index == c) continue;
                Vector2 p = points[index];
                if (Cross(start, middle, p) <= Epsilon && Cross(middle, end, p) <= Epsilon &&
                    Cross(end, start, p) <= Epsilon) return false;
            }
            return true;
        }

        private static bool Intersects(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float cSide = Cross(a, b, c);
            float dSide = Cross(a, b, d);
            float aSide = Cross(c, d, a);
            float bSide = Cross(c, d, b);
            if ((cSide > Epsilon && dSide < -Epsilon || dSide > Epsilon && cSide < -Epsilon) &&
                (aSide > Epsilon && bSide < -Epsilon || bSide > Epsilon && aSide < -Epsilon))
                return true;
            return OnSegment(a, b, c, cSide) || OnSegment(a, b, d, dSide) ||
                OnSegment(c, d, a, aSide) || OnSegment(c, d, b, bSide);
        }

        private static bool OnSegment(Vector2 a, Vector2 b, Vector2 p, float side) =>
            Mathf.Abs(side) <= Epsilon && Vector2.Dot(p - a, p - b) <= Epsilon;

        private static float Cross(Vector2 a, Vector2 b, Vector2 p) =>
            (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
    }
}
