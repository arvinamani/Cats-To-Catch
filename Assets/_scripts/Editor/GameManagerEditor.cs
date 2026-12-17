using UnityEditor;
using UnityEngine;

namespace LostCatsPrototype
{
    [CustomEditor(typeof(GameManager))]
    sealed class GameManagerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "cats");
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Cat registration", EditorStyles.boldLabel);
            if (Application.isPlaying)
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("cats"), true);
            }
            else
                EditorGUILayout.HelpBox("Active cats in this scene register automatically in Play Mode. Duplicate a cat, then assign its Patrol Points and Hiding Spots on Cat Controller.", MessageType.Info);
        }
    }
}
