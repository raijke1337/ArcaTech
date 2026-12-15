using Arcatech;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DestructionVisualsComponent))]
public sealed class DestructionVisualsComponentEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var mode = serializedObject.FindProperty("mode");
        EditorGUILayout.PropertyField(mode);
        switch ((DestructionMode)mode.intValue)
        {
            case DestructionMode.SplitBox:
                Draw("fragmentCount");
                Draw("cutMaterial");
                break;
            case DestructionMode.PrefabFragments:
                Draw("fragmentPrefabs");
                break;
        }
        Draw("fragmentLifetime");
        Draw("radialSpeed");
        Draw("impactSpeed");
        Draw("liftSpeed");
        Draw("spinSpeed");
        EditorGUILayout.LabelField("Collision", EditorStyles.boldLabel);
        var layer = serializedObject.FindProperty("fragmentLayer");
        var rect = EditorGUILayout.GetControlRect();
        var label = EditorGUI.BeginProperty(rect, new GUIContent(layer.displayName), layer);
        EditorGUI.BeginChangeCheck();
        int value = EditorGUI.LayerField(rect, label, layer.intValue);
        if (EditorGUI.EndChangeCheck()) layer.intValue = value;
        EditorGUI.EndProperty();
        Draw("excludeLayers");
        serializedObject.ApplyModifiedProperties();
    }

    private void Draw(string name) =>
        EditorGUILayout.PropertyField(serializedObject.FindProperty(name), true);
}
