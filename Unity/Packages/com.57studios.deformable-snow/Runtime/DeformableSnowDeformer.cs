using System.Collections.Generic;
using UnityEngine;

namespace Studios57.DeformableSnow
{
    /// <summary>
    /// Marks a shape as allowed to press into snow. The volume captures the configured
    /// sole profile, collider shape, or the enabled renderers below this object.
    /// Put this only on the parts that should leave prints (feet, props), never on a whole
    /// character, or the ankle slab will record the torso as well.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DeformableSnowDeformer : MonoBehaviour
    {
        [Tooltip("Collider capture shape used when no sole profile is assigned. Its physics state does not affect the footprint.")]
        [SerializeField] private Collider footprint;
        [Tooltip("Silhouette used for capture in place of the collider or renderers.")]
        [SerializeField] private SnowSoleProfile soleProfile;
        [SerializeField] private Vector3 soleCenter;
        [SerializeField] private Vector3 soleSize = new Vector3(0.14f, 0.07f, 0.30f);
        [SerializeField] private bool mirrorSole;
        private readonly List<Renderer> renderers = new List<Renderer>();

        public SnowSoleProfile SoleProfile => soleProfile;
        public Collider Footprint => footprint;
        public IReadOnlyList<Renderer> Renderers => renderers;

        public void SetFootprint(Collider shape)
        {
            footprint = shape;
            soleProfile = null;
            Refresh();
        }

        /// <summary>Assigns a sole and its size and center in the deformer’s local space.</summary>
        public void SetSole(SnowSoleProfile profile, Vector3 center, Vector3 size, bool mirrored)
        {
            soleCenter = center;
            soleSize = size;
            SetSoleProfile(profile, mirrored);
        }

        /// <summary>Changes the outline and mirroring while preserving the local size and center.</summary>
        public void SetSoleProfile(SnowSoleProfile profile, bool mirrored)
        {
            soleProfile = profile;
            mirrorSole = mirrored;
            Refresh();
        }

        internal Matrix4x4 SoleMatrix => transform.localToWorldMatrix * Matrix4x4.TRS(
            soleCenter, Quaternion.identity, new Vector3(mirrorSole ? -soleSize.x : soleSize.x, soleSize.y, soleSize.z));

        private void OnEnable()
        {
            Refresh();
            DeformableSnowSystem.Register(this);
        }

        private void OnDisable()
        {
            DeformableSnowSystem.Unregister(this);
            renderers.Clear();
        }

        /// <summary>Rebuild the renderer list for a deformer that uses its hierarchy as the capture shape.</summary>
        public void Refresh()
        {
            renderers.Clear();
            if (soleProfile != null || footprint != null)
                return;

            GetComponentsInChildren(true, renderers);
            for (int i = renderers.Count - 1; i >= 0; i--)
            {
                if (renderers[i] == null)
                    renderers.RemoveAt(i);
            }
        }
    }
}
