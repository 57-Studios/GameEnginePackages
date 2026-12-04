using System.Collections.Generic;
using UnityEngine;

namespace Studios57.DeformableSnow
{
    /// <summary>Shared left sole outline, mirrored at capture time for the right foot.</summary>
    public sealed class SnowSoleProfile : ScriptableObject
    {
        [SerializeField, HideInInspector] private Vector2[] outline = SnowSoleMesh.DefaultOutline();
        [SerializeField, HideInInspector] private float aspect = DefaultAspect;
        private Mesh mesh;
        private bool meshDirty = true;

        public const float DefaultAspect = .14f / .30f;
        public float Aspect => aspect > 0f ? aspect : DefaultAspect;

        public static Vector2[] DefaultOutline() => SnowSoleMesh.DefaultOutline();

        /// <summary>Fills an outline that fits the footprint box and has no crossed edges.</summary>
        public static bool TryTriangulate(IReadOnlyList<Vector2> points, out int[] triangles) =>
            SnowSoleMesh.TryTriangulate(points, out triangles);

        internal Mesh GetMesh()
        {
            if (mesh != null && !meshDirty) return mesh;

            ReleaseMesh();
            mesh = SnowSoleMesh.Create(outline);
            meshDirty = false;
            return mesh;
        }

        private void OnValidate() => meshDirty = true;

        private void OnDisable() => ReleaseMesh();

        private void ReleaseMesh()
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
            mesh = null;
        }
    }
}
