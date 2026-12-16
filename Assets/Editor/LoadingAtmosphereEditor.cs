using UnityEditor;
using UnityEditor.UI;

[CustomEditor(typeof(LoadingAtmosphere))]
public sealed class LoadingAtmosphereEditor : GraphicEditor
{
    private static readonly string[] Fields = { "particleCount", "particleTint", "sunlight", "sunPosition", "sunRadius", "riseSpeed", "seed" };
    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();
        serializedObject.Update();
        foreach (string field in Fields) EditorGUILayout.PropertyField(serializedObject.FindProperty(field));
        serializedObject.ApplyModifiedProperties();
    }
}
