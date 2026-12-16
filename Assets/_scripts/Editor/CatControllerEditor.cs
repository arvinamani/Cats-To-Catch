using UnityEditor;
using UnityEngine;

namespace LostCatsPrototype
{
    [CustomEditor(typeof(CatController)), CanEditMultipleObjects]
    sealed class CatControllerEditor : Editor
    {
        static readonly Vector3[] Axes = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        static readonly Color RangeColor = new Color(.05f, .9f, 1f);
        static readonly Color FoodColor = new Color(1f, .68f, .05f);
        SerializedProperty perception, radius, foodRadius;

        void OnEnable()
        {
            perception = serializedObject.FindProperty(nameof(CatController.perception));
            radius = perception.FindPropertyRelative(nameof(CatPerception.detectionRadius));
            foodRadius = perception.FindPropertyRelative(nameof(CatPerception.foodRadius));
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));

            EditorGUILayout.LabelField("Movement and detection", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CatController.patrolSpeed)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CatController.fleeSpeed)));
            EditorGUILayout.PropertyField(radius, new GUIContent("Player Detection Range", radius.tooltip));
            EditorGUILayout.PropertyField(foodRadius, new GUIContent("Food Attraction Range",
                "Maximum horizontal distance to a food portion. Drag the amber Scene handles to adjust. Food still needs to be safe and reachable."));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(CatController.thinkInterval)));

            perception.isExpanded = EditorGUILayout.Foldout(perception.isExpanded, "Safety distances", true);
            if (perception.isExpanded)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    EditorGUILayout.PropertyField(perception.FindPropertyRelative(nameof(CatPerception.foodSafetyDistance)));
                    EditorGUILayout.PropertyField(perception.FindPropertyRelative(nameof(CatPerception.shelterSafetyDistance)));
                }
            }

            DrawPropertiesExcluding(serializedObject, "m_Script", nameof(CatController.perception),
                nameof(CatController.patrolSpeed), nameof(CatController.fleeSpeed), nameof(CatController.thinkInterval));
            serializedObject.ApplyModifiedProperties();
        }

        static Color RingColor(CatController cat)
        {
            if (!Application.isPlaying || !cat.Motor || !cat.Motor.grid || !cat.session || !cat.session.player)
                return RangeColor;
            return cat.SeesPlayer ? Color.red : Color.green;
        }

        // Keep both outlines visible even at identical radii. Diagonal food handles
        // stay separate from the four cardinal player detection handles.
        [DrawGizmo(GizmoType.NonSelected)]
        static void DrawDebugRanges(CatController cat, GizmoType type)
        {
            if (Application.isPlaying && CatSession.DebugVisible && cat.isActiveAndEnabled)
                DrawRanges(cat, false);
        }

        void OnSceneGUI()
        {
            var cat = (CatController)target;
            DrawRanges(cat, Selection.activeGameObject == cat.gameObject);
        }

        static void DrawRanges(CatController cat, bool editable)
        {
            var center = cat.transform.position + Vector3.up * .05f;
            float detection = cat.perception.detectionRadius;
            float food = cat.perception.foodRadius;
            var detectionColor = RingColor(cat);
            using (new Handles.DrawingScope(detectionColor))
            {
                Handles.DrawWireDisc(center, Vector3.up, detection, 2f);
                if (editable) DrawHandles(cat, center, detection, Quaternion.identity, nameof(CatPerception.detectionRadius));
            }
            using (new Handles.DrawingScope(FoodColor))
            {
                if (Event.current.type == EventType.Repaint)
                {
                    for (int angle = 0; angle < 360; angle += 10)
                    {
                        var start = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.right;
                        Handles.DrawWireArc(center, Vector3.up, start, 6f, food, 2.5f);
                    }
                }
                if (editable) DrawHandles(cat, center, food, Quaternion.AngleAxis(45, Vector3.up), nameof(CatPerception.foodRadius));
            }
            if (!editable || Event.current.type != EventType.Repaint) return;

            // Keep the labels away from the draggable points and the Transform tool.
            float offset = Mathf.Max(detection, food, HandleUtility.GetHandleSize(center) * 1.15f);
            var anchor = HandleUtility.WorldToGUIPoint(center + Camera.current.transform.right * offset);
            Handles.BeginGUI();
            DrawLabel(anchor.x + 12, anchor.y - 20, detectionColor, $"Player  {detection:0.##} m");
            DrawLabel(anchor.x + 12, anchor.y, FoodColor, $"Food  {food:0.##} m");
            Handles.EndGUI();
        }

        static void DrawLabel(float x, float y, Color color, string text)
        {
            var label = new GUIContent(text);
            var style = EditorStyles.whiteMiniLabel;
            float width = style.CalcSize(label).x;
            EditorGUI.DrawRect(new Rect(x, y, width + 18, 19), new Color(.07f, .08f, .1f, .9f));
            EditorGUI.DrawRect(new Rect(x + 4, y + 6, 6, 7), color);
            GUI.Label(new Rect(x + 13, y, width + 3, 19), label, style);
        }

        static void DrawHandles(CatController cat, Vector3 center, float range, Quaternion rotation, string fieldName)
        {
            foreach (var direction in Axes)
            {
                var axis = rotation * direction;
                var point = center + axis * range;
                EditorGUI.BeginChangeCheck();
                var moved = Handles.Slider(point, axis, HandleUtility.GetHandleSize(point) * .075f,
                    Handles.DotHandleCap, .1f);
                if (!EditorGUI.EndChangeCheck()) continue;
                // The same serialized fields back the Inspector, prefab overrides and Undo.
                using (var selected = new SerializedObject(cat))
                {
                    var field = selected.FindProperty(nameof(CatController.perception)).FindPropertyRelative(fieldName);
                    field.floatValue = Mathf.Max(.1f, Vector3.Dot(moved - center, axis));
                    selected.ApplyModifiedProperties();
                }
            }
        }
    }
}
