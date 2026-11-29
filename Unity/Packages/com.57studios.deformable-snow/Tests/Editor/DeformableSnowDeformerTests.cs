using System.Collections.Generic;
using NUnit.Framework;
using Studios57.DeformableSnow;
using UnityEngine;

namespace Studios57.DeformableSnow.Editor.Tests
{
    /// <summary>
    /// The deformer accepts any collider as a footprint; capture resolves the shape per
    /// collider type. These tests protect the API surface rather than the GPU capture.
    /// </summary>
    public sealed class DeformableSnowDeformerTests
    {
        private readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in created)
            {
                if (go != null)
                    Object.DestroyImmediate(go);
            }
            created.Clear();
        }

        private GameObject Create(string name)
        {
            var go = new GameObject(name);
            created.Add(go);
            return go;
        }

        private void AssertAccepts<T>() where T : Collider
        {
            GameObject go = Create(typeof(T).Name);
            var shape = go.AddComponent<T>();
            var deformer = go.AddComponent<DeformableSnowDeformer>();

            deformer.SetFootprint(shape);

            Assert.AreSame(shape, deformer.Footprint);
        }

        [Test]
        public void SetFootprint_AcceptsBoxCollider() => AssertAccepts<BoxCollider>();

        [Test]
        public void SetFootprint_AcceptsSphereCollider() => AssertAccepts<SphereCollider>();

        [Test]
        public void SetFootprint_AcceptsCapsuleCollider() => AssertAccepts<CapsuleCollider>();

        [Test]
        public void SetFootprint_AcceptsMeshCollider() => AssertAccepts<MeshCollider>();

        [Test]
        public void SetFootprint_AcceptsCharacterController() => AssertAccepts<CharacterController>();

        [Test]
        public void SetFootprint_Null_ResumesRendererCapture()
        {
            GameObject go = Create("Deformer");
            var deformer = go.AddComponent<DeformableSnowDeformer>();
            var shape = go.AddComponent<SphereCollider>();

            GameObject child = Create("Renderer");
            child.transform.SetParent(go.transform, false);
            child.AddComponent<MeshRenderer>();

            deformer.SetFootprint(shape);
            Assert.IsEmpty(deformer.Renderers, "An assigned footprint must take precedence over renderers.");

            deformer.SetFootprint(null);

            Assert.IsNull(deformer.Footprint);
            Assert.AreEqual(1, deformer.Renderers.Count, "Clearing the footprint must resume renderer capture.");
        }
    }
}
