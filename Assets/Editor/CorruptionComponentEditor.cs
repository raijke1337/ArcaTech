using Arcatech.Stats;
using Arcatech.SaveSystem;
using Arcatech.Items;
using Arcatech.Units;
using Arcatech;
using Arcatech.Lewding;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(CorruptionComponent))]
public sealed class CorruptionComponentEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var component = (CorruptionComponent)target;
        var context = component.Context;
        if (!Application.isPlaying || context == null)
        {
            EditorGUILayout.HelpBox("Enter Play Mode to inspect and change the live Corruption stat.", MessageType.Info);
            return;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Runtime", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Stage", context.Stage.ToString());
        EditorGUILayout.LabelField("Bounds", $"{context.Minimum:0.##} – {context.Maximum:0.##}");
        EditorGUILayout.LabelField("Passive minimum", context.PassiveMinimum.ToString("0.##"));
        EditorGUILayout.LabelField("Max reached", component.MaxReached.ToString("0.##"));
        EditorGUILayout.LabelField("Plugin", component.ActivePlugin ? component.ActivePlugin.name : "None");
        EditorGUILayout.LabelField("Passive decrease", component.PassiveDecreaseActive ? component.EffectivePassiveDecrease.ToString("0.##") : "Disabled");
        if (component.PassiveDecreaseActive)
            EditorGUILayout.LabelField("Passive tick in", $"{component.PassiveSecondsUntilTick:0.0} s");
        if (component.ActivePlugin && component.ActivePlugin.damagedArmorGain > 0f)
            EditorGUILayout.LabelField("Damaged armor tick in", $"{component.DamagedArmorSecondsUntilTick:0.0} s");
        EditorGUILayout.LabelField("Resonance zones", component.ActiveResonanceZones.ToString());
        if (component.ActiveResonanceZones > 0)
            EditorGUILayout.LabelField("Resonance tick in", $"{component.ResonanceSecondsUntilTick:0.0} s");

        var checkpoint = LevelProgressController.TryGetInstance()?.CheckpointCorruption;
        if (checkpoint.HasValue)
        {
            EditorGUILayout.LabelField("Checkpoint current", checkpoint.Value.current.ToString("0.##"));
            EditorGUILayout.LabelField("Checkpoint peak", checkpoint.Value.maxReached.ToString("0.##"));
        }
        var saveManager = SaveManager.TryGetInstance();
        if (saveManager != null)
            EditorGUILayout.LabelField("Global peak", saveManager.MetaProgress.maxCorruptionReached.ToString("0.##"));
        EditorGUI.BeginChangeCheck();
        float value = EditorGUILayout.Slider("Current", context.Current, 0, 100);
        if (EditorGUI.EndChangeCheck()) context.SetCurrent(value);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("-10")) context.Change(-10);
            if (GUILayout.Button("+10")) context.Change(10);
            if (GUILayout.Button("Passive tick")) component.TryPassiveTick();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Plugin testing", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Equip Inhibitor")) EquipPlugin(component, "Inhibitor");
            if (GUILayout.Button("Equip Catalyst")) EquipPlugin(component, "Catalyst");
        }
        using (new EditorGUI.DisabledScope(!component.ActivePlugin))
            if (GUILayout.Button("Test finisher bonus")) component.ApplyFinisherBonus();
        Repaint();
    }

    private static void EquipPlugin(CorruptionComponent component, string pluginName)
    {
        var plugin = AssetDatabase.LoadAssetAtPath<CorruptionPluginSO>(
            $"Assets/Resources/Items/Equipments/Plugins/{pluginName}/equipment_plugin_{pluginName}.asset");
        if (!plugin || component.ActivePlugin == plugin ||
            !component.TryGetComponent(out EntityInventoryComponent inventory) ||
            !component.TryGetComponent(out BaseGameEntityComponent owner)) return;
        inventory.PickUpItem(plugin.BuildItem(owner));
    }
}
