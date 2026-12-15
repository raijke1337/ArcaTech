// Place in Editor folder
// File: ItemSOEditor.cs

using Arcatech.Items;
using Arcatech.Texts;
using Arcatech.Texts.Editor;
using Arcatech.Usables;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ItemSO), true)]
[CanEditMultipleObjects]
public class ItemSOEditor : Editor
{
    // Foldout states
    private bool showDescription = true;
    private bool showItemSettings = true;
    private bool showEquipmentSettings = true;
    private bool showUsablesSettings = true;
    private bool showSaveSettings = true;
    
    // Properties
    private SerializedProperty descriptionProp;
    private SerializedProperty maxStackProp;
    private SerializedProperty worldItemContainerPrefabProp;
    private SerializedProperty categoryProp;
    private SerializedProperty itemPrefabProp;
    private SerializedProperty slotProp;
    private SerializedProperty durabilityProp;
    private SerializedProperty stanceProp;
    private SerializedProperty statModifiersProp;
    private SerializedProperty periodicDeltasProp;
    private SerializedProperty usedActionsProp;
    
    // Cached editor for the Description ScriptableObject
    private Editor descriptionEditor;
    private Description cachedDescription;
    
    private GUIStyle boxStyle;
    
    private void OnEnable()
    {
        // Cache all properties
        descriptionProp = serializedObject.FindProperty("description");
        maxStackProp = serializedObject.FindProperty("MaxStack");
        worldItemContainerPrefabProp = serializedObject.FindProperty("worldItemContainerPrefab");
        categoryProp = serializedObject.FindProperty("Category");
        
        // EquipSO properties
        itemPrefabProp = serializedObject.FindProperty("itemPrefab");
        slotProp = serializedObject.FindProperty("slot");
        durabilityProp = serializedObject.FindProperty(nameof(EquipSO.durability));
        stanceProp = serializedObject.FindProperty("stance");
        statModifiersProp = serializedObject.FindProperty("statModifiers");
        periodicDeltasProp = serializedObject.FindProperty("periodicDeltas");
        
        // UsablesSO properties
        usedActionsProp = serializedObject.FindProperty("usedActions");
        
        // Cache description editor
        UpdateDescriptionEditor();
    }
    
    private void OnDisable()
    {
        // Clean up the cached editor
        if (descriptionEditor != null)
        {
            DestroyImmediate(descriptionEditor);
        }
    }
    
    private void UpdateDescriptionEditor()
    {
        Description newDescription = descriptionProp?.objectReferenceValue as Description;
        
        if (newDescription != cachedDescription)
        {
            cachedDescription = newDescription;
            
            if (descriptionEditor != null)
            {
                DestroyImmediate(descriptionEditor);
            }
            
            if (cachedDescription != null)
            {
                descriptionEditor = Editor.CreateEditor(cachedDescription);
            }
        }
    }
    
    private void InitStyles()
    {
        if (boxStyle == null)
        {
            boxStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(10, 10, 10, 10)
            };
        }
    }

    public override void OnInspectorGUI()
    {
        InitStyles();
        serializedObject.Update();
        
        // Header with type indicator
        DrawTypeHeader();
        
        EditorGUILayout.Space(10);
        
        // Description Section
        DrawDescriptionSection();
        
        // Item Settings Section
        DrawItemSettingsSection();

        // Save System Section
        DrawSaveSystemSection();
        
        // Equipment Section (if applicable)
        if (target is EquipSO)
        {
            DrawEquipmentSection();
        }
        
        // Usables Section (if applicable)
        if (target is UsablesSO)
        {
            DrawUsablesSection();
        }
        
        serializedObject.ApplyModifiedProperties();
    }

    private void DrawTypeHeader()
    {
        string typeName = target.GetType().Name;
        Color headerColor = GetTypeColor();
        
        EditorGUILayout.BeginHorizontal();
        
        // Colored bar
        Rect colorRect = GUILayoutUtility.GetRect(4, 24, GUILayout.Width(4));
        EditorGUI.DrawRect(colorRect, headerColor);
        
        GUIStyle headerStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14 };
        EditorGUILayout.LabelField(typeName, headerStyle);
        
        EditorGUILayout.EndHorizontal();
        
        // Separator
        Rect lineRect = GUILayoutUtility.GetRect(1, 1);
        EditorGUI.DrawRect(lineRect, new Color(0.5f, 0.5f, 0.5f, 0.5f));
    }

    private Color GetTypeColor()
    {
        if (target is UsablesSO) return new Color(0.4f, 0.8f, 0.4f);
        if (target is EquipSO) return new Color(0.4f, 0.6f, 0.9f);
        return new Color(0.9f, 0.7f, 0.3f);
    }

    private void DrawDescriptionSection()
    {
        showDescription = EditorGUILayout.Foldout(showDescription, "Description", true, EditorStyles.foldoutHeader);
        
        if (showDescription)
        {
            EditorGUILayout.Space(5);
            
            // Description object field
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(descriptionProp, new GUIContent("Description Asset"));
            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                UpdateDescriptionEditor();
            }
            
            EditorGUILayout.Space(5);
            
            // Draw the description card if we have a reference
            Description description = descriptionProp.objectReferenceValue as Description;
            
            if (description != null)
            {
                // Option 1: Read-only preview
                // DescriptionEditor.DrawDescriptionCard(description);
                
                // Option 2: Editable inline (edits the Description asset directly)
                using (new EditorGUILayout.VerticalScope(boxStyle))
                {
                    EditorGUILayout.LabelField("Edit Description", EditorStyles.boldLabel);
                    EditorGUILayout.Space(5);
                    
                    SerializedObject descSO = new SerializedObject(description);
                    DescriptionEditor.DrawEditableDescriptionCard(descSO);
                }
            }
            else
            {
                EditorGUILayout.HelpBox("Assign a Description asset to see the card preview.", MessageType.Info);
                
                // Quick create button
                if (GUILayout.Button("Create New Description Asset"))
                {
                    CreateNewDescriptionAsset();
                }
            }
            
            EditorGUILayout.Space(5);
        }
    }
    
    private void CreateNewDescriptionAsset()
    {
        // Get the path of the current item asset
        string itemPath = AssetDatabase.GetAssetPath(target);
        string directory = System.IO.Path.GetDirectoryName(itemPath);
        string itemName = target.name;
        
        // Create a new Description asset
        Description newDescription = ScriptableObject.CreateInstance<Description>();
        newDescription.Title = itemName;
        
        string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{directory}/{itemName}_Description.asset");
        AssetDatabase.CreateAsset(newDescription, assetPath);
        AssetDatabase.SaveAssets();
        
        // Assign it to the item
        descriptionProp.objectReferenceValue = newDescription;
        serializedObject.ApplyModifiedProperties();
        
        UpdateDescriptionEditor();
        
        // Ping the new asset
        EditorGUIUtility.PingObject(newDescription);
    }

    private void DrawItemSettingsSection()
    {
        EditorGUILayout.Space(5);
        showItemSettings = EditorGUILayout.Foldout(showItemSettings, "Item Settings", true, EditorStyles.foldoutHeader);
        
        if (showItemSettings)
        {
            using (new EditorGUILayout.VerticalScope(boxStyle))
            {
                if (maxStackProp != null)
                {
                    EditorGUILayout.IntSlider(maxStackProp, 1, 999, new GUIContent("Max Stack"));
                }
                
                EditorGUILayout.Space(5);
                
                if (worldItemContainerPrefabProp != null)
                {
                    EditorGUILayout.PropertyField(worldItemContainerPrefabProp, 
                        new GUIContent("World Item Prefab"));
                }
            }
        }
    }

    private void DrawSaveSystemSection()
    {
        EditorGUILayout.Space(5);
        showSaveSettings = EditorGUILayout.Foldout(showSaveSettings, "Save System", true, EditorStyles.foldoutHeader);
        if (!showSaveSettings) return;

        using (new EditorGUILayout.VerticalScope(boxStyle))
        {
            // Категория: экипировка определяется по типу ассета, у неё поле не используется.
            if (target is EquipSO)
            {
                EditorGUILayout.HelpBox(
                    "Экипировка. При прохождении уровня попадает в список доступной экипировки игрока " +
                    "(поле Category для неё не используется).",
                    MessageType.None);
            }
            else if (categoryProp != null)
            {
                EditorGUILayout.PropertyField(categoryProp, new GUIContent("Category",
                    "Как предмет переносится в мета-прогресс при прохождении уровня"));

                if (!categoryProp.hasMultipleDifferentValues)
                {
                    EditorGUILayout.HelpBox(CategoryHelp((ItemCategory)categoryProp.enumValueIndex), MessageType.None);
                }
            }

            // ID: по нему предмет хранится в сохранениях и ищется в DataManager.
            if (targets.Length == 1)
            {
                DrawIdField((ItemSO)target);
            }
        }
    }

    private static string CategoryHelp(ItemCategory category) => category switch
    {
        ItemCategory.Part =>
            "Деталь. При прохождении уровня количество прибавляется к деталям игрока (валюта Мастерской).",
        ItemCategory.CostumeBlueprint =>
            "Чертёж костюма. При прохождении уровня становится «найденным», в Мастерской его можно разблокировать за детали.",
        ItemCategory.GalleryBlueprint =>
            "Чертёж сцены галереи. При прохождении уровня становится «найденным», в Мастерской его можно разблокировать за детали.",
        _ =>
            "Только для уровня (ключи и т.п.). Хранится в чекпоинте, в мета-прогресс не переносится."
    };

    private void DrawIdField(ItemSO item)
    {
        EditorGUILayout.Space(5);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.PrefixLabel("ID");
            EditorGUILayout.SelectableLabel(string.IsNullOrEmpty(item.ID) ? "—" : item.ID,
                EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }

        if (string.IsNullOrEmpty(item.ID))
        {
            EditorGUILayout.HelpBox("У предмета нет ID: его нельзя сохранить в инвентаре.", MessageType.Error);
            if (GUILayout.Button("Generate ID")) ItemIdIndex.RegenerateId(item);
            return;
        }

        var duplicates = ItemIdIndex.GetDuplicates(item);
        if (duplicates.Count == 0) return;

        EditorGUILayout.HelpBox(
            $"Этот ID есть ещё у {duplicates.Count} ассетов (скорее всего, копия через Ctrl+D). " +
            "Сохранения и DataManager не различат такие предметы. Выдайте новый ID копии, а не оригиналу.",
            MessageType.Error);

        foreach (var other in duplicates)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.ObjectField(other, typeof(ItemSO), false);
                if (GUILayout.Button("New ID", GUILayout.Width(70)))
                {
                    ItemIdIndex.RegenerateId(other);
                    GUIUtility.ExitGUI();
                }
            }
        }

        if (GUILayout.Button("Выдать новый ID этому ассету"))
        {
            if (EditorUtility.DisplayDialog("Новый ID",
                    $"Выдать «{item.name}» новый ID? Сохранения, где он лежит под старым ID, его больше не найдут.",
                    "Выдать", "Отмена"))
            {
                ItemIdIndex.RegenerateId(item);
                GUIUtility.ExitGUI();
            }
        }
    }

    private void DrawEquipmentSection()
    {
        EditorGUILayout.Space(5);
        showEquipmentSettings = EditorGUILayout.Foldout(showEquipmentSettings, "Equipment Settings", true, EditorStyles.foldoutHeader);
        
        if (showEquipmentSettings)
        {
            using (new EditorGUILayout.VerticalScope(boxStyle))
            {
                if (itemPrefabProp != null)
                {
                    EditorGUILayout.PropertyField(itemPrefabProp, new GUIContent("Equipment Prefab"));
                }
                
                if (slotProp != null)
                {
                    EditorGUILayout.PropertyField(slotProp, new GUIContent("Equipment Slot"));
                }
                
                if (durabilityProp != null && slotProp != null && !slotProp.hasMultipleDifferentValues
                    && slotProp.intValue == (int)Arcatech.ItemSlot.Costume)
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField("Armor Durability", EditorStyles.boldLabel);
                    EditorGUILayout.PropertyField(durabilityProp.FindPropertyRelative(nameof(SuitDurability.maxHealth)));
                    EditorGUILayout.PropertyField(durabilityProp.FindPropertyRelative(nameof(SuitDurability.damagedAt)));
                    EditorGUILayout.PropertyField(durabilityProp.FindPropertyRelative(nameof(SuitDurability.destroyedAt)));
                    EditorGUILayout.Space();
                }

                if (stanceProp != null)
                {
                    EditorGUILayout.PropertyField(stanceProp, new GUIContent("Weapon Stance"));
                }
                
                EditorGUILayout.Space(10);
                
                if (statModifiersProp != null)
                {
                    EditorGUILayout.PropertyField(statModifiersProp, new GUIContent("Stat Modifiers"), true);
                }
                
                EditorGUILayout.Space(5);
                
                if (periodicDeltasProp != null)
                {
                    EditorGUILayout.PropertyField(periodicDeltasProp, new GUIContent("Periodic Deltas"), true);
                }
            }
        }
    }

    private void DrawUsablesSection()
    {
        EditorGUILayout.Space(5);
        showUsablesSettings = EditorGUILayout.Foldout(showUsablesSettings, "Usable Actions", true, EditorStyles.foldoutHeader);
        
        if (showUsablesSettings)
        {
            using (new EditorGUILayout.VerticalScope(boxStyle))
            {
                if (usedActionsProp != null)
                {
                    EditorGUILayout.PropertyField(usedActionsProp, new GUIContent("Action Mappings"), true);
                }
            }
        }
    }
}
