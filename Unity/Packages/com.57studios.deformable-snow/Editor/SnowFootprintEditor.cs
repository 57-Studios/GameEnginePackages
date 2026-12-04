using UnityEditor;
using UnityEngine;

namespace Studios57.DeformableSnow.Editor
{
    /// <summary>Edits a sole profile with a mirrored preview and an explicit save step.</summary>
    public sealed class SnowFootprintEditor : EditorWindow
    {
        private const float HitRadius = 10f;
        private static readonly Color Fill = new(.57f, .72f, .83f);
        private static readonly Color Edge = new(.19f, .35f, .46f);
        private static readonly Color Selection = new(.95f, .68f, .24f);

        [SerializeField] private Vector2[] draft;
        [SerializeField] private float draftAspect = SnowSoleProfile.DefaultAspect;
        [SerializeField] private SnowSoleProfile profile;
        private int selected = -1;
        private int dragControl;
        private bool dragRecorded;
        private Vector2 dragOffset;
        private string feedback;
        private Vector2[] previewedDraft;
        private int[] previewTriangles;

        internal static void Open(SnowSoleProfile asset)
        {
            var window = GetWindow<SnowFootprintEditor>("Snow Footprint");
            window.minSize = new Vector2(465f, 440f);
            if (window.profile != asset && window.profile != null && window.draft != null &&
                window.HasUnappliedChanges() && !EditorUtility.DisplayDialog("Unsaved Footprint",
                    "Discard the outline edits and open the selected profile?", "Discard", "Cancel"))
                return;
            if (window.profile != asset || window.draft == null)
            {
                window.profile = asset;
                window.draft = window.ReadSavedDraft();
                window.draftAspect = asset.Aspect;
                window.selected = -1;
                window.feedback = null;
            }
            window.Show();
        }

        private void OnEnable()
        {
            if (profile != null && !SnowSoleProfile.TryTriangulate(draft, out _))
            {
                draft = ReadSavedDraft();
                draftAspect = profile.Aspect;
            }
            Undo.undoRedoPerformed += RefreshAfterUndo;
        }

        private void OnDisable()
        {
            ReleaseDrag();
            Undo.undoRedoPerformed -= RefreshAfterUndo;
        }

        private void OnLostFocus() => ReleaseDrag();

        private void RefreshAfterUndo()
        {
            previewedDraft = null;
            feedback = null;
            Repaint();
        }

        private void OnGUI()
        {
            if (profile == null)
            {
                EditorGUILayout.HelpBox("Open a sole profile from the Characters tab in Deformable Snow Setup.", MessageType.Error);
                return;
            }
            if (draft == null) draft = ReadSavedDraft();
            if (selected >= draft.Length) selected = -1;
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField(profile.name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Drag the dots to reshape the sole. Double-click an edge to add a dot.", EditorStyles.wordWrappedLabel);

            Rect canvas = EditorGUILayout.GetControlRect(false, Mathf.Max(240f, position.height - 170f));
            float width = (canvas.width - 8f) * .5f;
            var left = new Rect(canvas.x, canvas.y, width, canvas.height);
            var right = new Rect(left.xMax + 8f, left.y, width, canvas.height);
            if (Event.current.type == EventType.Repaint && previewedDraft != draft)
            {
                SnowSoleProfile.TryTriangulate(draft, out previewTriangles);
                previewedDraft = draft;
            }
            Rect bounds = DrawSole(left, "Left sole", false);
            DrawSole(right, "Right sole · Mirrored", true);
            HandleOutlineInput(left, bounds);

            EditorGUILayout.Space(5);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(selected < 0 || draft.Length <= 3))
                    if (GUILayout.Button("Remove selected dot")) RemoveSelected();
                if (GUILayout.Button("Reset to original") &&
                    SetDraft(SnowSoleProfile.DefaultOutline(), "Reset sole outline"))
                    draftAspect = SnowSoleProfile.DefaultAspect;
            }
            if (GUILayout.Button("Trace PNG…") && SnowFootprintTrace.TryChoosePng(out _, out var points, out float aspect) &&
                SetDraft(points, "Trace PNG outline"))
                draftAspect = aspect;

            bool dirty = HasUnappliedChanges();
            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(!dirty))
            {
                if (GUILayout.Button("Revert to saved") && SetDraft(ReadSavedDraft(), "Revert sole outline"))
                    draftAspect = profile.Aspect;
                using (new EditorGUI.DisabledScope(!AssetDatabase.IsOpenForEdit(profile)))
                    if (GUILayout.Button("Save Profile")) Apply();
            }
            EditorGUILayout.LabelField(feedback ?? (dirty ? "Unapplied changes" : "Saved to the sole profile"), EditorStyles.miniLabel);
        }

        private Rect DrawSole(Rect panel, string label, bool mirrored)
        {
            float height = Mathf.Min(panel.height - 47f, (panel.width - 30f) / draftAspect);
            float width = height * draftAspect;
            var box = new Rect(panel.center.x - width * .5f, panel.center.y + 7f - height * .5f, width, height);
            if (Event.current.type != EventType.Repaint) return box;

            var background = EditorGUIUtility.isProSkin ? new Color(.15f, .17f, .19f) : new Color(.83f, .87f, .90f);
            EditorGUI.DrawRect(panel, background);
            GUI.Label(new Rect(panel.x, panel.y + 6f, panel.width, 18f), label,
                new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter });
            var points = new Vector3[draft.Length + 1];
            for (int i = 0; i < draft.Length; i++)
            {
                Vector2 local = draft[i];
                if (mirrored) local.x = -local.x;
                points[i] = ToCanvas(box, local);
            }
            points[draft.Length] = points[0];

            Handles.BeginGUI();
            Handles.color = Fill;
            if (previewTriangles != null)
                for (int i = 0; i < previewTriangles.Length; i += 3)
                    Handles.DrawAAConvexPolygon(points[previewTriangles[i]], points[previewTriangles[i + 1]], points[previewTriangles[i + 2]]);
            Handles.color = Edge;
            Handles.DrawAAPolyLine(2.5f, points);
            if (!mirrored)
                for (int i = 0; i < draft.Length; i++)
                {
                    Handles.color = i == selected ? Selection : Color.white;
                    Handles.DrawSolidDisc(points[i], Vector3.forward, i == selected ? 5f : 3.2f);
                }
            Handles.color = Color.white;
            Handles.EndGUI();
            return box;
        }

        private void HandleOutlineInput(Rect panel, Rect box)
        {
            int control = GUIUtility.GetControlID(FocusType.Keyboard, panel);
            Event e = Event.current;
            switch (e.GetTypeForControl(control))
            {
                case EventType.MouseDown when e.button == 0 && panel.Contains(e.mousePosition):
                    GUIUtility.keyboardControl = control;
                    feedback = null;
                    selected = HitPoint(box, e.mousePosition, e.clickCount == 2 ? 4f : HitRadius);
                    if (selected >= 0)
                    {
                        dragOffset = ToCanvas(box, draft[selected]) - e.mousePosition;
                        dragControl = GUIUtility.hotControl = control;
                        dragRecorded = false;
                    }
                    else if (e.clickCount == 2)
                        InsertOnEdge(box, e.mousePosition);
                    e.Use();
                    Repaint();
                    break;

                case EventType.MouseDrag when GUIUtility.hotControl == control && dragControl == control:
                    MoveSelected(FromCanvas(box, e.mousePosition + dragOffset));
                    e.Use();
                    Repaint();
                    break;

                case EventType.MouseUp when GUIUtility.hotControl == control && dragControl == control:
                    ReleaseDrag();
                    e.Use();
                    break;

                case EventType.KeyDown when GUIUtility.keyboardControl == control &&
                    (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace):
                    if (selected >= 0 && draft.Length > 3) RemoveSelected();
                    e.Use();
                    break;
            }
        }

        private int HitPoint(Rect box, Vector2 mouse, float radius)
        {
            int closest = -1;
            float distance = radius * radius;
            for (int i = 0; i < draft.Length; i++)
            {
                float candidate = (ToCanvas(box, draft[i]) - mouse).sqrMagnitude;
                if (candidate >= distance) continue;
                closest = i;
                distance = candidate;
            }
            return closest;
        }

        private void MoveSelected(Vector2 point)
        {
            if (selected < 0 || draft[selected] == point) return;
            var proposed = (Vector2[])draft.Clone();
            proposed[selected] = point;
            if (!SnowSoleProfile.TryTriangulate(proposed, out _))
            {
                feedback = "Keep the edge from crossing itself.";
                return;
            }
            if (!dragRecorded) Undo.RegisterCompleteObjectUndo(this, "Move sole outline dot");
            dragRecorded = true;
            draft = proposed;
            feedback = null;
        }

        private void InsertOnEdge(Rect box, Vector2 mouse)
        {
            int after = -1;
            Vector2 point = default;
            float nearest = HitRadius * HitRadius;
            for (int i = 0; i < draft.Length; i++)
            {
                Vector2 a = ToCanvas(box, draft[i]);
                Vector2 edge = ToCanvas(box, draft[(i + 1) % draft.Length]) - a;
                float t = Mathf.Clamp01(Vector2.Dot(mouse - a, edge) / edge.sqrMagnitude);
                Vector2 projected = a + t * edge;
                float distance = (mouse - projected).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                after = i;
                point = FromCanvas(box, projected);
            }
            if (after < 0) return;
            var proposed = new System.Collections.Generic.List<Vector2>(draft);
            proposed.Insert(after + 1, point);
            if (SetDraft(proposed.ToArray(), "Add sole outline dot")) selected = after + 1;
        }

        private void RemoveSelected()
        {
            var proposed = new System.Collections.Generic.List<Vector2>(draft);
            proposed.RemoveAt(selected);
            SetDraft(proposed.ToArray(), "Remove sole outline dot");
        }

        private bool SetDraft(Vector2[] points, string undoName)
        {
            if (!SnowSoleProfile.TryTriangulate(points, out _))
            {
                feedback = "That change would cross two edges.";
                return false;
            }
            Undo.RegisterCompleteObjectUndo(this, undoName);
            draft = points;
            selected = -1;
            feedback = null;
            return true;
        }

        private void ReleaseDrag()
        {
            if (dragControl != 0 && GUIUtility.hotControl == dragControl) GUIUtility.hotControl = 0;
            dragControl = 0;
        }

        private static Vector2 ToCanvas(Rect box, Vector2 p) =>
            new(box.center.x + p.x * box.width, box.center.y - p.y * box.height);

        private static Vector2 FromCanvas(Rect box, Vector2 p) => new(
            Mathf.Clamp((p.x - box.center.x) / box.width, -.5f, .5f),
            Mathf.Clamp((box.center.y - p.y) / box.height, -.5f, .5f));

        private static Vector2[] ReadOutline(SnowSoleProfile asset)
        {
            using var serialized = new SerializedObject(asset);
            var outline = serialized.FindProperty("outline");
            var points = new Vector2[outline.arraySize];
            for (int i = 0; i < points.Length; i++) points[i] = outline.GetArrayElementAtIndex(i).vector2Value;
            return points;
        }

        private bool HasUnappliedChanges()
        {
            var saved = ReadOutline(profile);
            if (saved.Length != draft.Length || draftAspect != profile.Aspect) return true;
            for (int i = 0; i < saved.Length; i++)
                if (saved[i] != draft[i]) return true;
            return false;
        }

        private Vector2[] ReadSavedDraft()
        {
            var points = ReadOutline(profile);
            return SnowSoleProfile.TryTriangulate(points, out _) ? points : SnowSoleProfile.DefaultOutline();
        }

        internal static void WriteOutline(SnowSoleProfile asset, Vector2[] points, float aspect)
        {
            using var serialized = new SerializedObject(asset);
            var outline = serialized.FindProperty("outline");
            serialized.FindProperty("aspect").floatValue = aspect;
            outline.arraySize = points.Length;
            for (int i = 0; i < points.Length; i++)
                outline.GetArrayElementAtIndex(i).vector2Value = points[i];
            serialized.ApplyModifiedProperties();
        }

        private void Apply()
        {
            if (!SnowSoleProfile.TryTriangulate(draft, out _)) return;
            Undo.SetCurrentGroupName("Save snow footprint");
            WriteOutline(profile, draft, draftAspect);
            AssetDatabase.SaveAssetIfDirty(profile);
            feedback = "Saved to the sole profile";
        }
    }
}
