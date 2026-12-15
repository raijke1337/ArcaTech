using Arcatech.Items;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(SuitDamageComponent))]
public sealed class SuitDamageComponentEditor : Editor
{
    private int _points = 10;

    public override bool RequiresConstantRepaint() => Application.isPlaying;

    public override void OnInspectorGUI()
    {
        var suit = (SuitDamageComponent)target;
        EditorGUILayout.LabelField("Armor Tests", EditorStyles.boldLabel);
        bool live = Application.IsPlaying(suit.gameObject) && suit.isActiveAndEnabled;
        if (!live)
            EditorGUILayout.HelpBox("В Play Mode выберите активного игрока в Hierarchy.", MessageType.Info);
        else if (suit.MaxHealth == 0)
            EditorGUILayout.HelpBox("Костюм не экипирован.", MessageType.Warning);
        else
            EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(), (float)suit.Health / suit.MaxHealth,
                $"{suit.Health} / {suit.MaxHealth} HP   ·   {suit.Stage}");

        using (new EditorGUI.DisabledScope(!live || suit.MaxHealth == 0 || suit.ReactionInProgress))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Test Damaged", "Восстановить броню и повредить до первой стадии.")))
                    suit.TestReaction(false);
                if (GUILayout.Button(new GUIContent("Test Destroyed", "Установить первую стадию и разрушить броню.")))
                    suit.TestReaction(true);
            }
            _points = Mathf.Max(1, EditorGUILayout.IntField("Points", _points));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Damage")) suit.Damage(_points);
                if (GUILayout.Button("Repair")) suit.Repair(_points);
                if (GUILayout.Button("Full Repair")) suit.FullRepair();
            }
        }
        EditorGUILayout.Space();
        DrawDefaultInspector();
    }
}
