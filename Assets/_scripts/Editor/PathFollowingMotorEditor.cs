using UnityEditor;

namespace LostCatsPrototype
{
    [CustomEditor(typeof(PathFollowingMotor)), CanEditMultipleObjects]
    sealed class PathFollowingMotorEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            // A mixed selection must not write a speed override onto a cat prefab.
            foreach (PathFollowingMotor motor in targets)
            {
                if (!motor.TryGetComponent<CatController>(out _)) continue;
                serializedObject.Update();
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
                DrawPropertiesExcluding(serializedObject, "m_Script", nameof(PathFollowingMotor.speed));
                serializedObject.ApplyModifiedProperties();
                return;
            }
            DrawDefaultInspector();
        }
    }
}
