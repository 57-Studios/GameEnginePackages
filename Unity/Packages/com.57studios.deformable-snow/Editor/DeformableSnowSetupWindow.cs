using System.Collections.Generic;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Studios57.DeformableSnow.Editor
{
    /// <summary>
    /// Authoring for the DeformableSnow renderer feature: add it to the active URP renderer,
    /// assign the appearance material, and tune the shared material, without editing project
    /// assets by hand.
    ///
    /// The snow layer is screen-space, so setup owns no scene object. Volumes are optional and
    /// are added separately when a scene needs footprints.
    /// </summary>
    public sealed class DeformableSnowSetupWindow : EditorWindow
    {
        private static readonly string[] TabNames = { "Setup", "Appearance", "Characters" };

        [SerializeField] private int tab;
        [SerializeField] private DeformableSnowSetupSettings settings = new DeformableSnowSetupSettings();
        [SerializeField] private List<DeformableSnowCharacterSettings> characters = new List<DeformableSnowCharacterSettings>();

        private Vector2 scroll;
        private string status;
        private MessageType statusType = MessageType.None;

        private Material material;
        private Color snowColour;
        private Color compressedColour;
        private Color wetColour;
        private float snowThickness;
        private float minimumThickness;
        private float compressedThreshold;
        private float compressedSoftness;
        private float wetSpecular;
        private float wetShininess;
        private float normalStrength;
        private float snowAmount;
        private float slopeThreshold;
        private float slopeSoftness;
        private float detailStrength;
        private float detailScale;
        private bool appearanceDirty;
        private string appearanceStatus;

        private string characterReport;
        private MessageType characterReportType;

        [MenuItem("57Studios/Deformable Snow Setup")]
        public static void Open() => GetWindow<DeformableSnowSetupWindow>("Deformable Snow Setup");

        private void OnEnable()
        {
            if (settings == null)
                settings = new DeformableSnowSetupSettings();
            LoadFeatureSettings();
            LoadAppearance();
        }

        private void LoadFeatureSettings()
        {
            if (DeformableSnowSetup.CheckActiveRenderer(out _, out var renderer) != null)
                return;

            DeformableSnowLayerFeature feature = DeformableSnowSetup.FindFeature(renderer);
            if (feature != null)
                DeformableSnowSetup.ReadFeatureSettings(feature, settings);
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField("57Studios Deformable Snow", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            tab = GUILayout.Toolbar(tab, TabNames);
            EditorGUILayout.Space();

            switch (tab)
            {
                case 1: DrawAppearance(); break;
                case 2: DrawCharacters(); break;
                default: DrawSetup(); break;
            }

            EditorGUILayout.EndScrollView();
        }

        private static LayerMask DrawLayerMask(GUIContent label, LayerMask layers)
        {
            int selected = EditorGUILayout.MaskField(label,
                UnityEditorInternal.InternalEditorUtility.LayerMaskToConcatenatedLayersMask(layers),
                UnityEditorInternal.InternalEditorUtility.layers);
            return UnityEditorInternal.InternalEditorUtility.ConcatenatedLayersMaskToLayerMask(selected);
        }

        private void DrawSetup()
        {
            EditorGUILayout.LabelField("Renderer", EditorStyles.boldLabel);
            string problem = DeformableSnowSetup.CheckActiveRenderer(out var pipeline, out var renderer);
            bool hasRenderer = pipeline != null && renderer != null;

            if (problem != null)
            {
                EditorGUILayout.HelpBox(problem, MessageType.Warning);
            }
            else
            {
                EditorGUILayout.LabelField("Pipeline", AssetDatabase.GetAssetPath(pipeline));
                EditorGUILayout.LabelField("Renderer", AssetDatabase.GetAssetPath(renderer));
                EditorGUILayout.LabelField("Camera Depth Texture",
                    pipeline.supportsCameraDepthTexture ? "Enabled" : "Will be enabled by setup");

                bool installed = DeformableSnowSetup.HasFeature(renderer);
                DeformableSnowLayerFeature feature = DeformableSnowSetup.FindFeature(renderer);
                string featureState = !installed
                    ? "Deformable Snow Layer is not installed on the active renderer. Setup adds it, assigns the appearance material, and enables the depth texture."
                    : feature.isActive
                        ? "Deformable Snow Layer is installed and active on the active renderer. Setup updates its settings; it does not create scene objects."
                        : "Deformable Snow Layer is installed but inactive. Press Update Renderer Setup to enable it.";
                EditorGUILayout.HelpBox(featureState, installed && feature.isActive ? MessageType.Info : MessageType.None);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Feature Settings", EditorStyles.boldLabel);
            settings.SurfaceLayers = DrawLayerMask(new GUIContent("Surface Layers",
                "Limit snow to these opaque layers. Nothing allows all opaque layers."), settings.SurfaceLayers);
            settings.UseExclusionMask = EditorGUILayout.Toggle(new GUIContent("Use Exclusion Mask",
                    "Draw a mask that keeps objects on the selected layers clear of snow."),
                settings.UseExclusionMask);

            using (new EditorGUI.DisabledScope(!settings.UseExclusionMask))
                settings.ExclusionLayers = DrawLayerMask(new GUIContent("Exclusion Layers",
                    "Keep snow off these layers, even when they are selected under Surface Layers."), settings.ExclusionLayers);

            int characterLayers = LayerMask.GetMask("Player", "Enemy", "FPS Object", "FPSObject", "BodyPart");
            using (new EditorGUI.DisabledScope(characterLayers == 0))
                if (GUILayout.Button(new GUIContent("Add Character Layers",
                    "Add the Player, Enemy, FPS Object and BodyPart layers defined in this project.")))
                {
                    settings.UseExclusionMask = true;
                    settings.ExclusionLayers = settings.ExclusionLayers.value | characterLayers;
                }

            if (settings.UseExclusionMask && (settings.ExclusionLayers.value & 1) != 0)
                EditorGUILayout.HelpBox("Default is excluded. Move character renderers onto dedicated layers if you also want snow on scenery that uses Default.", MessageType.Warning);

            settings.InjectInSceneView = EditorGUILayout.Toggle(new GUIContent("Draw in Scene View",
                    "Run the snow composite in the Scene view as well as the Game view."),
                settings.InjectInSceneView);

            EditorGUILayout.HelpBox("The exclusion mask is what keeps characters and props from being painted white. "
                + "Leave it empty when the scene has nothing that needs to stay clear.", MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Appearance", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Material", DeformableSnowSetup.MaterialAssetPath, EditorStyles.wordWrappedLabel);
            settings.ResetAppearance = EditorGUILayout.Toggle(new GUIContent("Reset Appearance",
                    "Rewrite the shared material to the shipped defaults before assigning it."),
                settings.ResetAppearance);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Assets", EditorStyles.boldLabel);
            settings.SaveAssets = EditorGUILayout.Toggle(new GUIContent("Save renderer assets",
                    "Save the renderer and pipeline assets after setup. Turn off to review the changes before saving."),
                settings.SaveAssets);

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(!hasRenderer || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                bool installed = hasRenderer && DeformableSnowSetup.HasFeature(renderer);
                if (GUILayout.Button(installed ? "Update Renderer Setup" : "Set Up Renderer", GUILayout.Height(30)))
                {
                    string report = DeformableSnowSetup.Run(settings);
                    SetStatus(report, problem == null ? MessageType.Info : MessageType.Warning);
                    LoadAppearance();
                }
            }

            using (new EditorGUI.DisabledScope(!hasRenderer || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Remove Deformable Snow Layer", GUILayout.Height(22)))
                    SetStatus(DeformableSnowSetup.Clear(settings), MessageType.Info);
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("Volumes are separate. Add a Deformable Snow Volume to a scene, "
                + "or enable Add Following Snow Volume on a character prefab, when you want footprints.",
                MessageType.None);

            if (!string.IsNullOrEmpty(status))
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox(status, statusType);
            }
        }

        private void DrawCharacters()
        {
            EditorGUILayout.HelpBox("Assign a character prefab and pick its foot bones. Trace a PNG for a collider-free sole, or leave Sole Profile empty to create box footprints.",
                MessageType.Info);

            for (int i = 0; i < characters.Count; i++)
            {
                var character = characters[i];
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        string label = character.Prefab != null ? character.Prefab.name : "Character " + (i + 1);
                        character.Expanded = EditorGUILayout.Foldout(character.Expanded, label, true);
                        if (GUILayout.Button("Remove", GUILayout.Width(68)))
                        {
                            characters.RemoveAt(i);
                            break;
                        }
                    }

                    if (character.Expanded)
                        DrawCharacter(character);
                }
            }

            if (GUILayout.Button("Add Character"))
                characters.Add(new DeformableSnowCharacterSettings());

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(characters.Count == 0 || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Add Footprints to Prefabs", GUILayout.Height(30)))
                {
                    bool applied = DeformableSnowCharacterSetup.Apply(characters, out characterReport);
                    characterReportType = applied ? MessageType.Info : MessageType.Warning;
                }
            }
            if (!string.IsNullOrEmpty(characterReport))
                EditorGUILayout.HelpBox(characterReport, characterReportType);
        }

        private void DrawCharacter(DeformableSnowCharacterSettings character)
        {
            var prefab = (GameObject)EditorGUILayout.ObjectField("Character Prefab", character.Prefab, typeof(GameObject), false);
            if (prefab != character.Prefab)
            {
                character.Prefab = prefab;
                for (int i = 0; i < character.FootBones.Count; i++)
                    character.FootBones[i] = null;
            }

            string error = DeformableSnowCharacterSetup.CheckPrefab(prefab, out _);
            if (error != null && prefab != null)
                EditorGUILayout.HelpBox(error, MessageType.Warning);

            character.SoleProfile = (SnowSoleProfile)EditorGUILayout.ObjectField("Sole Profile",
                character.SoleProfile, typeof(SnowSoleProfile), false);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Create Sole from PNG…"))
                {
                    var profile = SnowFootprintTrace.CreateProfile();
                    if (profile != null)
                    {
                        character.SoleProfile = profile;
                        SnowFootprintEditor.Open(profile);
                    }
                }
                using (new EditorGUI.DisabledScope(character.SoleProfile == null))
                    if (GUILayout.Button("Edit Sole…"))
                        SnowFootprintEditor.Open(character.SoleProfile);
            }
            if (character.SoleProfile != null)
                character.UpdateExistingFootprints = EditorGUILayout.ToggleLeft("Update Existing Footprints",
                    character.UpdateExistingFootprints);

            character.AddFollower = EditorGUILayout.ToggleLeft(new GUIContent("Add Following Snow Volume",
                "Enable for a player who should leave tracks while moving between terrains and roads."), character.AddFollower);
            EditorGUILayout.LabelField("Foot Bones", EditorStyles.boldLabel);
            while (character.MirrorSole.Count < character.FootBones.Count)
                character.MirrorSole.Add(character.MirrorSole.Count == 1);
            for (int i = 0; i < character.FootBones.Count; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PrefixLabel("Foot " + (i + 1));
                    Transform bone = character.FootBones[i];
                    var label = new GUIContent(bone != null ? bone.name : "Select Bone",
                        bone != null && prefab != null ? AnimationUtility.CalculateTransformPath(bone, prefab.transform) : "");
                    using (new EditorGUI.DisabledScope(error != null))
                    {
                        if (GUILayout.Button(label, EditorStyles.popup))
                        {
                            int slot = i;
                            var picker = new FootBonePicker(prefab.transform, selected =>
                            {
                                if (character.Prefab == prefab && slot < character.FootBones.Count)
                                    character.FootBones[slot] = selected;
                                Repaint();
                            });
                            picker.Show(GUILayoutUtility.GetLastRect());
                        }
                    }
                    if (character.SoleProfile != null)
                        character.MirrorSole[i] = GUILayout.Toggle(character.MirrorSole[i], "Mirror", GUILayout.Width(60));
                    if (GUILayout.Button("−", GUILayout.Width(24)))
                    {
                        character.FootBones.RemoveAt(i);
                        character.MirrorSole.RemoveAt(i);
                        break;
                    }
                }
            }
            if (GUILayout.Button("Add Foot Bone"))
                character.FootBones.Add(null);
        }

        private sealed class FootBonePicker : AdvancedDropdown
        {
            private sealed class BoneItem : AdvancedDropdownItem
            {
                public Transform Bone { get; }

                public BoneItem(string label, Transform bone) : base(label) => Bone = bone;
            }

            private readonly Transform root;
            private readonly System.Action<Transform> select;

            public FootBonePicker(Transform root, System.Action<Transform> select) : base(new AdvancedDropdownState())
            {
                this.root = root;
                this.select = select;
                minimumSize = new Vector2(420f, 280f);
            }

            protected override AdvancedDropdownItem BuildRoot()
            {
                var items = new AdvancedDropdownItem("Select Foot Bone");
                items.AddChild(new BoneItem("None", null));
                int id = 1;
                foreach (Transform bone in root.GetComponentsInChildren<Transform>(true))
                {
                    if (bone == root || (bone.TryGetComponent<DeformableSnowDeformer>(out var deformer) &&
                        (deformer.Footprint != null || deformer.SoleProfile != null)))
                        continue;
                    string path = AnimationUtility.CalculateTransformPath(bone.parent, root);
                    string label = path.Length > 0 ? bone.name + "  (" + path + ")" : bone.name;
                    items.AddChild(new BoneItem(label, bone) { id = id++ });
                }
                return items;
            }

            protected override void ItemSelected(AdvancedDropdownItem item) => select(((BoneItem)item).Bone);
        }

        private void DrawAppearance()
        {
            if (material == null)
            {
                EditorGUILayout.HelpBox("No material found at " + MaterialPathHint()
                    + ". Run Setup first, or create the material asset.", MessageType.Warning);
                if (GUILayout.Button("Reload")) LoadAppearance();
                return;
            }

            EditorGUILayout.LabelField("Material", material.name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Asset", AssetDatabase.GetAssetPath(material));
            EditorGUILayout.Space();

            snowColour = EditorGUILayout.ColorField("Snow Colour", snowColour);
            compressedColour = EditorGUILayout.ColorField("Compressed Colour", compressedColour);
            wetColour = EditorGUILayout.ColorField("Wet Tint", wetColour);
            EditorGUILayout.Space();

            snowThickness = EditorGUILayout.FloatField("Snow Thickness (m)", snowThickness);
            minimumThickness = EditorGUILayout.FloatField("Compressed Thickness (m)", minimumThickness);
            compressedThreshold = EditorGUILayout.Slider("Compressed Threshold", compressedThreshold, 0f, 1f);
            compressedSoftness = EditorGUILayout.Slider("Compressed Softness", compressedSoftness, 0.01f, 1f);
            wetSpecular = EditorGUILayout.FloatField("Wet Specular", wetSpecular);
            wetShininess = EditorGUILayout.FloatField("Wet Shininess", wetShininess);
            normalStrength = EditorGUILayout.FloatField("Normal Strength", normalStrength);
            EditorGUILayout.Space();

            EditorGUILayout.LabelField("Coverage", EditorStyles.boldLabel);
            snowAmount = EditorGUILayout.Slider("Snow Amount", snowAmount, 0f, 1f);
            slopeThreshold = EditorGUILayout.Slider("Slope Threshold", slopeThreshold, 0f, 1f);
            slopeSoftness = EditorGUILayout.Slider("Slope Softness", slopeSoftness, 0.01f, 1f);
            EditorGUILayout.HelpBox("Slope Threshold is the minimum up-facing component that keeps snow. "
                + "Raise it to shed snow from gentle slopes; lower it to cover more of the terrain.",
                MessageType.None);

            EditorGUILayout.Space();
            detailStrength = EditorGUILayout.FloatField("Detail Strength", detailStrength);
            detailScale = EditorGUILayout.FloatField("Detail Scale (1/m)", detailScale);

            appearanceDirty = GUI.changed;
            EditorGUILayout.Space();

            using (new EditorGUI.DisabledScope(!appearanceDirty))
            {
                if (GUILayout.Button("Apply to Material", GUILayout.Height(28)))
                {
                    ApplyAppearance();
                    appearanceStatus = "Applied to " + AssetDatabase.GetAssetPath(material) + ".";
                }
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Reload from Material")) LoadAppearance();
            if (GUILayout.Button("Open Material"))
            {
                Selection.activeObject = material;
                EditorGUIUtility.PingObject(material);
            }
            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button("Reset to Defaults"))
            {
                snowColour = DeformableSnowSetup.DefaultSnowColour;
                compressedColour = DeformableSnowSetup.DefaultCompressedColour;
                wetColour = DeformableSnowSetup.DefaultWetColour;
                snowThickness = 0.06f;
                minimumThickness = 0.012f;
                compressedThreshold = 0.05f;
                compressedSoftness = 0.25f;
                wetSpecular = 1.6f;
                wetShininess = 64f;
                normalStrength = 0.7f;
                snowAmount = 1f;
                slopeThreshold = 0.62f;
                slopeSoftness = 0.22f;
                detailStrength = 0.35f;
                detailScale = 0.62f;
                appearanceDirty = true;
            }

            if (!string.IsNullOrEmpty(appearanceStatus))
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox(appearanceStatus, MessageType.None);
            }
        }

        private static string MaterialPathHint()
        {
            return DeformableSnowSetup.MaterialAssetPath;
        }

        private void LoadAppearance()
        {
            material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPathHint());
            if (material == null)
                return;

            snowColour = material.GetColor("_SnowColor");
            compressedColour = material.GetColor("_CompressedColor");
            wetColour = material.GetColor("_WetColor");
            snowThickness = material.GetFloat("_SnowThickness");
            minimumThickness = material.GetFloat("_MinimumThickness");
            compressedThreshold = material.GetFloat("_CompressedThreshold");
            compressedSoftness = material.GetFloat("_CompressedSoftness");
            wetSpecular = material.GetFloat("_WetSpecular");
            wetShininess = material.GetFloat("_WetShininess");
            normalStrength = material.GetFloat("_NormalStrength");
            snowAmount = material.GetFloat("_SnowAmount");
            slopeThreshold = material.GetFloat("_SlopeThreshold");
            slopeSoftness = material.GetFloat("_SlopeSoftness");
            detailStrength = material.GetFloat("_DetailStrength");
            detailScale = material.GetFloat("_DetailScale");
            appearanceDirty = false;
            appearanceStatus = null;
        }

        private void ApplyAppearance()
        {
            if (material == null)
                return;

            material.SetColor("_SnowColor", snowColour);
            material.SetColor("_CompressedColor", compressedColour);
            material.SetColor("_WetColor", wetColour);
            material.SetFloat("_SnowThickness", snowThickness);
            material.SetFloat("_MinimumThickness", minimumThickness);
            material.SetFloat("_CompressedThreshold", compressedThreshold);
            material.SetFloat("_CompressedSoftness", compressedSoftness);
            material.SetFloat("_WetSpecular", wetSpecular);
            material.SetFloat("_WetShininess", wetShininess);
            material.SetFloat("_NormalStrength", normalStrength);
            material.SetFloat("_SnowAmount", snowAmount);
            material.SetFloat("_SlopeThreshold", slopeThreshold);
            material.SetFloat("_SlopeSoftness", slopeSoftness);
            material.SetFloat("_DetailStrength", detailStrength);
            material.SetFloat("_DetailScale", detailScale);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            appearanceDirty = false;
        }

        private void SetStatus(string message, MessageType type)
        {
            status = message;
            statusType = type;
            Repaint();
        }
    }
}
