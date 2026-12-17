using UnityEditor;
using UnityEngine;

namespace LostCatsPrototype
{
    [CustomEditor(typeof(NavigationGrid))]
    sealed class NavigationGridEditor : Editor
    {
        NavigationGrid Grid => (NavigationGrid)target;
        readonly string[] layers = new string[32];

        void OnEnable()
        {
            Grid.ResolveManager();
            Grid.ResolveMotors();
            // The standard LayerField hides unnamed layers, including this project's layer 8.
            for (int i = 0; i < layers.Length; i++)
            {
                string name = LayerMask.LayerToName(i);
                layers[i] = $"{i}  {(name.Length == 0 ? "Unnamed" : name)}";
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var grid = Grid;
            var fit = serializedObject.FindProperty("autoFitGround");
            EditorGUILayout.PropertyField(fit);
            if (fit.boolValue)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("groundOverride"));
                if (!grid.groundOverride)
                    using (new EditorGUI.DisabledScope(true))
                        EditorGUILayout.ObjectField("Game Manager Ground", grid.Ground, typeof(Collider), true);
            }
            var floor = grid.Ground;
            bool valid = floor && floor.enabled && floor.gameObject.activeInHierarchy;
            if (fit.boolValue && !valid)
                EditorGUILayout.HelpBox("No active ground collider. Using Manual Size and this Transform.", MessageType.Warning);
            if (!fit.boolValue || !valid)
                EditorGUILayout.PropertyField(serializedObject.FindProperty("size"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("cellSize"));
            var bounds = grid.GetCoverage(out var cells);
            EditorGUILayout.LabelField("Grid cells (X × Z)", $"{cells.x} × {cells.y}");
            EditorGUILayout.LabelField("World X", $"{bounds.min.x:0.##} to {bounds.max.x:0.##}");
            EditorGUILayout.LabelField("World Z", $"{bounds.min.z:0.##} to {bounds.max.z:0.##}");
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("detectTownFloors"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("additionalFloors"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("maxFloorHeight"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("maxStep"));
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Agent clearance", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("safetyMargin"));
            var agent = grid.AgentSize(out bool hasMotors);
            if (hasMotors)
                EditorGUILayout.LabelField("Scan radius × height", $"{agent.x:0.###} × {agent.y:0.###} m");
            else
                EditorGUILayout.PropertyField(serializedObject.FindProperty("clearance"));
            var layer = serializedObject.FindProperty("wallLayer");
            layer.intValue = EditorGUILayout.Popup("Wall Layer", layer.intValue, layers);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("obstacleMask"), new GUIContent("Additional Layers"));
            if (!grid.HasObstacle(bounds.center + Vector3.up * .85f, bounds.extents + Vector3.up * .83f))
                EditorGUILayout.HelpBox("No obstacles detected inside the grid. Check the layers if you have walls.", MessageType.Info);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("drawCells"));
            serializedObject.ApplyModifiedProperties();
            if (Application.isPlaying && GUILayout.Button("Rescan Obstacles")) grid.Rebuild();
        }

        void OnSceneGUI()
        {
            var bounds = Grid.GetCoverage(out _);
            using (new Handles.DrawingScope(Color.cyan))
                Handles.DrawWireCube(bounds.center + Vector3.up * .04f, bounds.size);
        }
    }
}
