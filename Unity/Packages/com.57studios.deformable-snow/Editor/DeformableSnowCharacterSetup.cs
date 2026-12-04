using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Studios57.DeformableSnow.Editor
{
    [Serializable]
    internal sealed class DeformableSnowCharacterSettings
    {
        public GameObject Prefab;
        public List<Transform> FootBones = new List<Transform> { null, null };
        public SnowSoleProfile SoleProfile;
        public bool UpdateExistingFootprints;
        public List<bool> MirrorSole = new List<bool> { false, true };
        public bool AddFollower;
        public bool Expanded = true;
    }

    internal static class DeformableSnowCharacterSetup
    {
        private const string FootprintPrefix = "Snow Footprint - ";
        private static readonly Vector3 DefaultSize = new Vector3(0.14f, 0.07f, 0.30f);
        private static readonly Vector3 DefaultOffset = new Vector3(0f, -0.07f, 0.06f);

        internal static string CheckPrefab(GameObject prefab, out string path)
        {
            path = AssetDatabase.GetAssetPath(prefab);
            if (prefab == null)
                return "Assign a character prefab.";
            if (PrefabUtility.GetPrefabAssetType(prefab) == PrefabAssetType.Model)
                return "Create a prefab variant of the imported model and assign the variant.";
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) || !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
                || AssetDatabase.LoadAssetAtPath<GameObject>(path) != prefab)
                return "Assign the root of a prefab asset from this project's Assets folder.";
            if (PrefabStageUtility.GetCurrentPrefabStage()?.assetPath == path)
                return "Exit Prefab Mode for " + prefab.name + " before applying footprints.";
            return null;
        }

        internal static bool Apply(IReadOnlyList<DeformableSnowCharacterSettings> characters, out string report)
        {
            var targets = new Dictionary<string, (List<int[]> BonePaths, DeformableSnowCharacterSettings Settings)>();
            for (int i = 0; i < characters.Count; i++)
            {
                DeformableSnowCharacterSettings character = characters[i];
                string error = CheckPrefab(character.Prefab, out string path);
                if (error != null)
                {
                    report = $"Character {i + 1}. {error}";
                    return false;
                }
                if (targets.ContainsKey(path))
                {
                    report = character.Prefab.name + " is assigned more than once. Put its feet in the same character slot.";
                    return false;
                }
                if (!AssetDatabase.IsOpenForEdit(path))
                {
                    report = "The prefab is read-only: " + path;
                    return false;
                }
                if (character.FootBones.Count == 0)
                {
                    report = "Add at least one foot bone for " + character.Prefab.name + ".";
                    return false;
                }

                Transform root = character.Prefab.transform;
                var selectedBones = new HashSet<Transform>();
                var paths = new List<int[]>();
                foreach (Transform bone in character.FootBones)
                {
                    if (bone == null || bone == root || !bone.IsChildOf(root) || !selectedBones.Add(bone))
                    {
                        report = "Choose a distinct child bone for each foot slot on " + character.Prefab.name + ".";
                        return false;
                    }
                    paths.Add(GetBonePath(bone, root));
                }
                targets.Add(path, (paths, character));
            }

            if (targets.Count == 0)
            {
                report = "Add at least one character prefab.";
                return false;
            }

            bool success = true;
            var summary = new StringBuilder();
            foreach (var target in targets)
            {
                try
                {
                    var (paths, settings) = target.Value;
                    var (added, updated, followerAdded) = AddFootprints(target.Key, paths, settings);
                    summary.AppendLine($"{target.Key} — {added} added, {updated} updated, {paths.Count - added - updated} preserved."
                        + (followerAdded ? " Added a following snow volume." : ""));
                }
                catch (Exception exception)
                {
                    success = false;
                    summary.AppendLine(target.Key + " — " + exception.Message);
                }
            }
            report = summary.ToString();
            return success;
        }

        private static int[] GetBonePath(Transform bone, Transform root)
        {
            var indices = new Stack<int>();
            for (Transform step = bone; step != root; step = step.parent)
                indices.Push(step.GetSiblingIndex());
            return indices.ToArray();
        }

        private static (int Added, int Updated, bool FollowerAdded) AddFootprints(string path,
            List<int[]> bonePaths, DeformableSnowCharacterSettings settings)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var names = new HashSet<string>();
                foreach (Transform transform in contents.GetComponentsInChildren<Transform>(true))
                    names.Add(transform.name);

                int added = 0;
                int updated = 0;
                for (int slot = 0; slot < bonePaths.Count; slot++)
                {
                    Transform bone = contents.transform;
                    foreach (int index in bonePaths[slot])
                        bone = bone.GetChild(index);
                    bool mirrored = slot < settings.MirrorSole.Count ? settings.MirrorSole[slot] : slot == 1;
                    var existing = FindExistingFootprint(bone);
                    if (existing == null)
                    {
                        AddFootprint(bone, contents.transform.rotation, names, settings.SoleProfile, mirrored);
                        added++;
                    }
                    else if (settings.UpdateExistingFootprints && settings.SoleProfile != null)
                    {
                        SetSole(existing, settings.SoleProfile, mirrored, contents.transform.rotation);
                        updated++;
                    }
                }

                bool followerAdded = settings.AddFollower && !contents.TryGetComponent<DeformableSnowFollower>(out _);
                if (followerAdded)
                    contents.AddComponent<DeformableSnowFollower>();

                if (added > 0 || updated > 0 || followerAdded)
                {
                    PrefabUtility.SaveAsPrefabAsset(contents, path, out bool saved);
                    if (!saved)
                        throw new InvalidOperationException("Unity could not save the prefab.");
                }
                return (added, updated, followerAdded);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static DeformableSnowDeformer FindExistingFootprint(Transform bone)
        {
            foreach (Transform child in bone)
            {
                if (child.TryGetComponent(out DeformableSnowDeformer deformer) &&
                    (deformer.SoleProfile != null || (deformer.Footprint != null && deformer.Footprint.transform == child)))
                    return deformer;
            }
            return null;
        }

        private static void AddFootprint(Transform bone, Quaternion characterRotation, HashSet<string> names,
            SnowSoleProfile profile, bool mirrored)
        {
            string stem = FootprintPrefix + bone.name;
            string name = stem;
            for (int suffix = 2; !names.Add(name); suffix++)
                name = stem + " " + suffix;

            var probe = new GameObject(name);
            probe.transform.SetParent(bone, false);
            probe.transform.rotation = characterRotation;
            var deformer = probe.AddComponent<DeformableSnowDeformer>();
            if (profile != null)
            {
                SetSole(deformer, profile, mirrored, characterRotation);
                return;
            }

            var box = probe.AddComponent<BoxCollider>();
            box.enabled = false;
            box.center = DefaultCenter(probe.transform, characterRotation);
            box.size = LocalSize(probe.transform);
            deformer.SetFootprint(box);
        }

        private static void SetSole(DeformableSnowDeformer deformer, SnowSoleProfile profile,
            bool mirrored, Quaternion characterRotation)
        {
            if (deformer.SoleProfile != null)
            {
                deformer.SetSoleProfile(profile, mirrored);
                return;
            }

            Transform probe = deformer.transform;
            Vector3 center = DefaultCenter(probe, characterRotation);
            Vector3 size = LocalSize(probe);
            size.x *= profile.Aspect / SnowSoleProfile.DefaultAspect;
            if (deformer.Footprint is BoxCollider box && box.transform == probe)
            {
                center = box.center;
                size = box.size;
            }
            else if (deformer.Footprint is SphereCollider sphere && sphere.transform == probe)
                center = sphere.center;

            deformer.SetSole(profile, center, size, mirrored);
        }

        private static Vector3 DefaultCenter(Transform probe, Quaternion characterRotation)
            => probe.InverseTransformVector(characterRotation * DefaultOffset);

        private static Vector3 LocalSize(Transform probe) => new Vector3(
            DefaultSize.x / AxisScale(probe, Vector3.right),
            DefaultSize.y / AxisScale(probe, Vector3.up),
            DefaultSize.z / AxisScale(probe, Vector3.forward));

        private static float AxisScale(Transform transform, Vector3 axis)
            => Mathf.Max(0.0001f, transform.TransformVector(axis).magnitude);
    }
}
