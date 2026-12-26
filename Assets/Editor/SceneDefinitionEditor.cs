using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Arcatech.Lewding
{
    [CustomEditor(typeof(SceneDefinitionSO))]
    public sealed class SceneDefinitionEditor : Editor
    {
        private SerializedProperty items, sceneId;
        private ReorderableList stages;
        private DefaultAsset folder, playerFolder, targetFolder, faceFolder;
        private bool overwriteFaces;
        private string facePrefix = "actionResult_Face_Reaction - ";
        private bool folderNaming = true;
        private string playerPrefix = "{scene}_", targetPrefix = "{scene}_Trap_";
        private string loopSuffix = "", enterSuffix = "_Enter", exitSuffix = "_Exit";
        private bool overwrite, advanced, selectedOnly;
        private string pattern = "{scene}_{stage}_{role}_{phase}";
        private readonly List<MatchRow> matches = new();
        private Vector2 matchScroll;
        private static readonly string[] Roles = { "player", "target" };
        private static readonly string[] Phases = { "enter", "loop", "exit" };
        private sealed class MatchRow
        {
            public int index;
            public string id, role, phase, expected;
            public AnimationClip clip, previous;
            public string status;
            public bool apply;
        }
        private void OnDisable() { DestroyPreview(); }
        private Editor previewEditor;
        private AnimationClip previewClip;
        private void DestroyPreview()
        {
            if (previewEditor) DestroyImmediate(previewEditor);
            previewEditor = null; previewClip = null;
        }
        private readonly List<string> errors = new();
        private readonly HashSet<int> invalid = new();
        private static float Line => EditorGUIUtility.singleLineHeight;
        private const float Gap = 3f;

        private void OnEnable()
        {
            sceneId = serializedObject.FindProperty("sceneId");
            faceFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>("Assets/Resources/Acidlabs/Tayla/Faces/Results");
            string root = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(target))?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(root))
            {
                folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(root);
                playerFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(root + "/Tayla");
                targetFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(root + "/Trap");
            }
            items = serializedObject.FindProperty("stages");
            stages = new ReorderableList(serializedObject, items, true, true, true, true);
            stages.onReorderCallback = _ => matches.Clear();
            stages.drawHeaderCallback = r => EditorGUI.LabelField(r, $"Stages ({items.arraySize})");
            stages.elementHeightCallback = i => Measure(items.GetArrayElementAtIndex(i));
            stages.drawElementCallback = DrawStage;
            stages.onAddCallback = list =>
            {
                items.arraySize++;
                list.index = items.arraySize - 1;
                var item = items.GetArrayElementAtIndex(list.index);
                item.boxedValue = new SceneStage();
                string root = "stage_", id = root + (list.index + 1);
                int n = list.index + 1;
                while (HasId(id)) id = root + (++n);
                item.FindPropertyRelative("id").stringValue = id;
                if (list.index > 0) item.FindPropertyRelative("minimumCorruption").intValue =
                    items.GetArrayElementAtIndex(list.index - 1).FindPropertyRelative("minimumCorruption").intValue;
                item.isExpanded = true;
                serializedObject.ApplyModifiedProperties();
                GUI.changed = true;
            };
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(sceneId);
            Validate();
            EditorGUILayout.HelpBox(errors.Count == 0 ? "No configuration errors found." :
                string.Join("\n", errors), errors.Count == 0 ? MessageType.Info : MessageType.Error);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Expand all")) SetExpanded(true);
                if (GUILayout.Button("Collapse all")) SetExpanded(false);
                using (new EditorGUI.DisabledScope(stages.index < 0 || stages.index >= items.arraySize))
                    if (GUILayout.Button("Duplicate stage")) Duplicate();
            }
            DrawStandardBuilder();
            DrawCollector();
            DrawFaceCollector();
            advanced = EditorGUILayout.ToggleLeft("Show all control tuning fields", advanced);
            stages.DoLayoutList();
            DrawPreview();
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawStandardBuilder()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Standard scene", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Creates the six-stage design template. Existing stages are never replaced. Missing clips remain empty for manual assignment.", MessageType.Info);
            using (new EditorGUI.DisabledScope(items.arraySize != 0))
                if (GUILayout.Button("Build standard scene"))
                {
                    string[] ids = { "Grab", "II_IdleGrabbed", "III_ActionTeasing", "IV_Action", "IV_ActionEnd", "IV_IdleAfterglow" };
                    var modes = new[] { SceneControlMode.Automatic, SceneControlMode.LoopsThenEscape,
                        SceneControlMode.GaugeThenEscape, SceneControlMode.GaugeThenAdvance,
                        SceneControlMode.GaugeThenAdvance, SceneControlMode.LoopsThenExit };
                    var levels = new[] { CorruptionStage.One, CorruptionStage.One, CorruptionStage.Two,
                        CorruptionStage.Three, CorruptionStage.Three, CorruptionStage.Three };
                    if (string.IsNullOrWhiteSpace(sceneId.stringValue))
                    {
                        string name = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(target));
                        sceneId.stringValue = Regex.Replace(name, "_ScenDef$", "", RegexOptions.IgnoreCase);
                    }
                    items.arraySize = ids.Length;
                    for (int i = 0; i < ids.Length; i++)
                    {
                        var item = items.GetArrayElementAtIndex(i);
                        item.boxedValue = new SceneStage();
                        item.FindPropertyRelative("id").stringValue = ids[i];
                        item.FindPropertyRelative("controls").intValue = (int)modes[i];
                        item.FindPropertyRelative("minimumCorruption").intValue = (int)levels[i];
                        item.FindPropertyRelative("content").intValue = (int)(i == 0 ? SceneContent.Safe : i < 3 ? SceneContent.Suggestive : SceneContent.Explicit);
                        if (i == 0) item.FindPropertyRelative("cycles").intValue = 1;
                        item.isExpanded = false;
                    }
                    stages.index = 0;
                    serializedObject.ApplyModifiedProperties();
                    matches.Clear();
                    if (folderNaming && playerFolder && targetFolder &&
                        AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(playerFolder)) &&
                        AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(targetFolder)))
                    {
                        selectedOnly = false;
                        Scan(AssetDatabase.GetAssetPath(folder));
                    }
                    GUI.changed = true;
                }
        }

        private void SetExpanded(bool expanded)
        {
            for (int i = 0; i < items.arraySize; i++) items.GetArrayElementAtIndex(i).isExpanded = expanded;
            GUI.changed = true;
        }

        private void Duplicate()
        {
            int source = stages.index;
            var copy = (SceneStage)items.GetArrayElementAtIndex(source).boxedValue;
            string root = copy.Id + "_copy", id = root;
            int suffix = 2;
            while (HasId(id)) id = root + suffix++;
            items.arraySize++;
            var item = items.GetArrayElementAtIndex(items.arraySize - 1);
            item.boxedValue = copy;
            item.FindPropertyRelative("id").stringValue = id;
            items.MoveArrayElement(items.arraySize - 1, source + 1);
            stages.index = source + 1;
            items.GetArrayElementAtIndex(stages.index).isExpanded = true;
            serializedObject.ApplyModifiedProperties();
            GUI.changed = true;
        }

        private bool HasId(string id)
        {
            for (int i = 0; i < items.arraySize; i++)
                if (items.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == id) return true;
            return false;
        }

        // The same layout routine measures and draws, keeping nested property heights in sync.
        private float Measure(SerializedProperty item) => LayoutStage(default, item, false, -1);
        private void DrawStage(Rect rect, int i, bool active, bool focused)
        {
            rect.xMin += 10;
            LayoutStage(rect, items.GetArrayElementAtIndex(i), true, i);
        }

        private float LayoutStage(Rect rect, SerializedProperty item, bool draw, int index)
        {
            float y = 2;
            Rect Next(float h) { var r = new Rect(rect.x, rect.y + y, rect.width, h); y += h + Gap; return r; }
            void Field(string name)
            {
                var p = item.FindPropertyRelative(name);
                var r = Next(EditorGUI.GetPropertyHeight(p, true));
                if (draw) EditorGUI.PropertyField(r, p, true);
            }
            void Section(string title)
            {
                var r = Next(Line + 4);
                if (draw) EditorGUI.LabelField(r, title, EditorStyles.boldLabel);
            }
            var header = Next(Line);
            if (draw)
            {
                var id = item.FindPropertyRelative("id").stringValue;
                var corruption = item.FindPropertyRelative("minimumCorruption");
                var mode = item.FindPropertyRelative("controls");
                string EnumLabel(SerializedProperty p) => p.enumValueIndex >= 0 && p.enumValueIndex < p.enumDisplayNames.Length ? p.enumDisplayNames[p.enumValueIndex] : "?";
                item.isExpanded = EditorGUI.Foldout(header, item.isExpanded,
                    $"{index + 1}. {(string.IsNullOrWhiteSpace(id) ? "Unnamed" : id)} | {EnumLabel(corruption)} | {EnumLabel(mode)}{(invalid.Contains(index) ? "  [!]" : "")}", true);
            }
            if (!item.isExpanded) return y + 2;
            Section("Identity");
            Field("id"); Field("minimumCorruption"); Field("content");
            Section("Animation");
            foreach (var role in Roles)
            {
                Section(ObjectNames.NicifyVariableName(role));
                foreach (var phase in Phases)
                {
                    var prop = item.FindPropertyRelative(role).FindPropertyRelative(phase);
                    var r = Next(Line);
                    if (draw) EditorGUI.PropertyField(r, prop, new GUIContent(ObjectNames.NicifyVariableName(phase)));
                }
            }
            Field("face");
            Section("Playback");
            var controlMode = (SceneControlMode)item.FindPropertyRelative("controls").intValue;
            bool gauge = controlMode == SceneControlMode.GaugeThenEscape || controlMode == SceneControlMode.GaugeThenAdvance;
            if (advanced || !gauge) Field("cycles");
            Field("speed"); Field("blendSeconds");
            var timeline = Next(38);
            if (draw) DrawTimeline(timeline, item);
            Section("Controls");
            Field("controls");
            if (advanced || controlMode == SceneControlMode.LoopsThenEscape || controlMode == SceneControlMode.GaugeThenEscape)
                Field("escapeSeconds");
            if (advanced || gauge)
            {
                Field("sweepSeconds"); Field("zoneCenter"); Field("zoneWidth"); Field("holdSeconds"); Field("boost");
            }
            return y + 2;
        }

        private static AnimationClip GetClip(SerializedProperty stage, string role, string phase) =>
            stage.FindPropertyRelative(role).FindPropertyRelative(phase).objectReferenceValue as AnimationClip;

        private void DrawTimeline(Rect r, SerializedProperty stage)
        {
            float speed = stage.FindPropertyRelative("speed").floatValue;
            int cycles = stage.FindPropertyRelative("cycles").intValue;
            if (!float.IsFinite(speed) || speed <= 0 || cycles < 1) return;
            var lengths = Phases.Select(p => { var c = GetClip(stage, "player", p); return c ? c.length / speed * (p == "loop" ? cycles : 1) : 0f; }).ToArray();
            var mode = (SceneControlMode)stage.FindPropertyRelative("controls").intValue;
            bool gauge = mode == SceneControlMode.GaugeThenEscape || mode == SceneControlMode.GaugeThenAdvance;
            if (gauge) lengths[1] /= cycles;
            float total = lengths.Sum();
            EditorGUI.LabelField(new Rect(r.x, r.y, r.width, Line), $"{(gauge ? "One loop baseline" : "Nominal duration")}: {total:0.00}s (excludes input)", EditorStyles.miniLabel);
            if (total <= 0 || !float.IsFinite(total)) return;
            float x = r.x;
            for (int i = 0; i < 3; i++)
            {
                float w = r.width * lengths[i] / total;
                if (w <= 0) continue;
                var bar = new Rect(x, r.y + Line, w, 16);
                EditorGUI.DrawRect(bar, new Color(.22f + i * .12f, .43f, .58f));
                if (w > 45) GUI.Label(bar, Phases[i], EditorStyles.whiteMiniLabel);
                x += w;
            }
        }

        private static string Normalize(string value) => Regex.Replace(value ?? "", "[^\\p{L}\\p{Nd}]", "").ToLowerInvariant();
        private string Expected(string id, string role, string phase) => folderNaming
            ? (role == "player" ? playerPrefix : targetPrefix).Replace("{scene}", sceneId.stringValue) + id +
                (phase == "loop" ? loopSuffix : phase == "enter" ? enterSuffix : exitSuffix)
            : pattern.Replace("{scene}", sceneId.stringValue).Replace("{stage}", id).Replace("{role}", role).Replace("{phase}", phase);

        private void DrawCollector()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Animation collector", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            folder = (DefaultAsset)EditorGUILayout.ObjectField("Search folder", folder, typeof(DefaultAsset), false);
            folderNaming = EditorGUILayout.ToggleLeft("Role folders / FBX action names", folderNaming);
            if (folderNaming)
            {
                playerFolder = (DefaultAsset)EditorGUILayout.ObjectField("Player folder", playerFolder, typeof(DefaultAsset), false);
                targetFolder = (DefaultAsset)EditorGUILayout.ObjectField("Target folder", targetFolder, typeof(DefaultAsset), false);
                playerPrefix = EditorGUILayout.TextField("Player prefix", playerPrefix);
                targetPrefix = EditorGUILayout.TextField("Target prefix", targetPrefix);
                enterSuffix = EditorGUILayout.TextField("Enter suffix", enterSuffix);
                loopSuffix = EditorGUILayout.TextField("Loop suffix", loopSuffix);
                exitSuffix = EditorGUILayout.TextField("Exit suffix", exitSuffix);
                if (GUILayout.Button("Find Tayla / Trap folders"))
                {
                    var root = AssetDatabase.GetAssetPath(folder);
                    playerFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(root + "/Tayla");
                    targetFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(root + "/Trap");
                }
            }
            else pattern = EditorGUILayout.TextField("Name pattern", pattern);
            overwrite = EditorGUILayout.ToggleLeft("Allow replacing assigned clips", overwrite);
            selectedOnly = EditorGUILayout.ToggleLeft("Selected stage only", selectedOnly);
            if (EditorGUI.EndChangeCheck()) matches.Clear();
            EditorGUILayout.HelpBox("Tokens: {scene}, {stage}, {role}, {phase}. Roles: player / target. Phases: enter / loop / exit. Case and separators are ignored. Searches subfolders and imported model clips.", MessageType.Info);
            string path = folder ? AssetDatabase.GetAssetPath(folder) : "";
            bool valid = folderNaming
                ? playerFolder && targetFolder && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(playerFolder)) && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(targetFolder)) && playerFolder != targetFolder && new[] { enterSuffix, loopSuffix, exitSuffix }.Select(Normalize).Distinct().Count() == 3
                : AssetDatabase.IsValidFolder(path) && pattern.Contains("{stage}") && pattern.Contains("{role}") && pattern.Contains("{phase}");
            using (new EditorGUI.DisabledScope(!valid))
                if (GUILayout.Button("Scan animations")) Scan(path);
            if (matches.Count == 0) return;
            EditorGUILayout.LabelField($"Results: {matches.Count(m => m.apply)} selected / {matches.Count} slots");
            matchScroll = EditorGUILayout.BeginScrollView(matchScroll, GUILayout.MaxHeight(260));
            foreach (var m in matches)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!m.clip)) m.apply = EditorGUILayout.Toggle(m.apply, GUILayout.Width(18));
                    EditorGUILayout.LabelField($"{m.id} / {m.role} / {m.phase}", GUILayout.MinWidth(90));
                    if (m.clip) EditorGUILayout.ObjectField(m.clip, typeof(AnimationClip), false);
                    else EditorGUILayout.LabelField(new GUIContent(m.status, m.expected), EditorStyles.miniLabel);
                }
            }
            EditorGUILayout.EndScrollView();
            using (new EditorGUI.DisabledScope(!matches.Any(m => m.apply && m.clip)))
                if (GUILayout.Button("Apply selected matches")) ApplyMatches();
        }

        private void Scan(string path)
        {
            matches.Clear();
            Dictionary<string, AnimationClip[]> Index(string root)
            {
                var paths = AssetDatabase.FindAssets("t:AnimationClip", new[] { root })
                    .Concat(AssetDatabase.FindAssets("t:Model", new[] { root }))
                    .Select(AssetDatabase.GUIDToAssetPath).Distinct();
                var entries = new List<KeyValuePair<string, AnimationClip>>();
                foreach (var assetPath in paths)
                {
                    var usable = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<AnimationClip>()
                        .Where(c => c && !c.legacy && c.length > 0 && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)).ToArray();
                    foreach (var c in usable)
                    {
                        void Add(string name) => entries.Add(new KeyValuePair<string, AnimationClip>(Normalize(name.Split('@').Last()), c));
                        Add(c.name);
                        // Filename fallback is safe only when the file contains one usable clip.
                        if (usable.Length == 1) Add(System.IO.Path.GetFileNameWithoutExtension(assetPath));
                    }
                }
                return entries.GroupBy(e => e.Key).ToDictionary(g => g.Key, g => g.Select(e => e.Value).Distinct().ToArray());
            }
            var playerClips = Index(folderNaming ? AssetDatabase.GetAssetPath(playerFolder) : path);
            var targetClips = folderNaming ? Index(AssetDatabase.GetAssetPath(targetFolder)) : playerClips;
            for (int i = 0; i < items.arraySize; i++)
            {
                if (selectedOnly && i != stages.index) continue;
                var stage = items.GetArrayElementAtIndex(i);
                string id = stage.FindPropertyRelative("id").stringValue;
                if (string.IsNullOrWhiteSpace(id)) continue;
                foreach (var role in Roles) foreach (var phase in Phases)
                {
                    var old = GetClip(stage, role, phase);
                    var m = new MatchRow { index = i, id = id, role = role, phase = phase, previous = old, expected = Expected(id, role, phase) };
                    matches.Add(m);
                    if (old && !overwrite) { m.status = "Kept existing"; continue; }
                    if (!(role == "player" ? playerClips : targetClips).TryGetValue(Normalize(m.expected), out var found)) { m.status = "Not found"; continue; }
                    if (found.Length != 1) { m.status = $"Ambiguous ({found.Length})"; continue; }
                    m.clip = found[0]; m.apply = m.clip != old;
                }
            }
        }

        private void ApplyMatches()
        {
            foreach (var m in matches.Where(m => m.apply && m.clip))
            {
                if (m.index >= items.arraySize) continue;
                var stage = items.GetArrayElementAtIndex(m.index);
                if (stage.FindPropertyRelative("id").stringValue != m.id || GetClip(stage, m.role, m.phase) != m.previous || Expected(m.id, m.role, m.phase) != m.expected) continue;
                stage.FindPropertyRelative(m.role).FindPropertyRelative(m.phase).objectReferenceValue = m.clip;
            }
            serializedObject.ApplyModifiedProperties();
            matches.Clear();
        }

        private string ExpectedFace(string id)
        {
            string name = Regex.Replace(id.Trim(), @"^(?:IV|III|II|I|[0-9]+)[_\s-]+", "", RegexOptions.IgnoreCase);
            if (Normalize(name) == "actionteasing") name = "IdleTeasing";
            return facePrefix + name;
        }

        private void DrawFaceCollector()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Face collector", EditorStyles.boldLabel);
            faceFolder = (DefaultAsset)EditorGUILayout.ObjectField("Face folder", faceFolder, typeof(DefaultAsset), false);
            facePrefix = EditorGUILayout.TextField("Face prefix", facePrefix);
            overwriteFaces = EditorGUILayout.ToggleLeft("Replace assigned faces", overwriteFaces);
            string path = AssetDatabase.GetAssetPath(faceFolder);
            if (!AssetDatabase.IsValidFolder(path)) return;
            var assets = AssetDatabase.FindAssets("t:SerializedFaceResult", new[] { path })
                .Select(AssetDatabase.GUIDToAssetPath)
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p))
                .OfType<Arcatech.Actions.SerializedFaceResult>().Where(a => a).Distinct()
                .GroupBy(a => Normalize(a.name)).ToDictionary(g => g.Key, g => g.ToArray());
            var pending = new List<(SerializedProperty property, Arcatech.Actions.SerializedFaceResult asset)>();
            for (int i = 0; i < items.arraySize; i++)
            {
                if (selectedOnly && i != stages.index) continue;
                var stage = items.GetArrayElementAtIndex(i);
                string id = stage.FindPropertyRelative("id").stringValue;
                if (string.IsNullOrWhiteSpace(id)) continue;
                var face = stage.FindPropertyRelative("face");
                string expected = ExpectedFace(id);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(id, GUILayout.MinWidth(80));
                    if (face.objectReferenceValue && !overwriteFaces)
                        EditorGUILayout.LabelField("Kept existing", EditorStyles.miniLabel);
                    else if (!assets.TryGetValue(Normalize(expected), out var found))
                        EditorGUILayout.LabelField(new GUIContent("Not found", expected), EditorStyles.miniLabel);
                    else if (found.Length != 1)
                        EditorGUILayout.LabelField($"Ambiguous ({found.Length})", EditorStyles.miniLabel);
                    else
                    {
                        using (new EditorGUI.DisabledScope(true))
                            EditorGUILayout.ObjectField(found[0], typeof(Arcatech.Actions.SerializedFaceResult), false);
                        if (face.objectReferenceValue != found[0]) pending.Add((face, found[0]));
                    }
                }
            }
            using (new EditorGUI.DisabledScope(pending.Count == 0))
                if (GUILayout.Button($"Assign matching faces ({pending.Count})"))
                {
                    foreach (var entry in pending) entry.property.objectReferenceValue = entry.asset;
                    serializedObject.ApplyModifiedProperties();
                }
        }

        private void DrawPreview()
        {
            if (stages.index < 0 || stages.index >= items.arraySize) { DestroyPreview(); return; }
            var stage = items.GetArrayElementAtIndex(stages.index);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Selected stage: clip preview", EditorStyles.boldLabel);
            foreach (var role in Roles)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PrefixLabel(ObjectNames.NicifyVariableName(role));
                    foreach (var phase in Phases)
                    {
                        var clip = GetClip(stage, role, phase);
                        using (new EditorGUI.DisabledScope(!clip))
                            if (GUILayout.Button(phase)) { DestroyPreview(); previewClip = clip; previewEditor = CreateEditor(clip); }
                    }
                }
            }
            foreach (var phase in Phases)
            {
                var a = GetClip(stage, "player", phase); var b = GetClip(stage, "target", phase);
                if (a && b && Mathf.Abs(a.length - b.length) > .05f)
                    EditorGUILayout.HelpBox($"{phase}: Target relative playback speed {b.length / a.length:0.00}x (normalized time)", MessageType.Warning);
            }
            if (previewEditor && previewClip)
            {
                EditorGUILayout.LabelField(previewClip.name);
                if (previewEditor.HasPreviewGUI())
                {
                    previewEditor.OnPreviewSettings();
                    previewEditor.OnInteractivePreviewGUI(GUILayoutUtility.GetRect(100, 220, GUILayout.ExpandWidth(true)), EditorStyles.helpBox);
                }
                else EditorGUILayout.HelpBox("Unity has no preview for this clip.", MessageType.Info);
                if (GUILayout.Button("Close preview")) DestroyPreview();
            }
        }

        private void Validate()
        {
            errors.Clear(); invalid.Clear();
            if (string.IsNullOrWhiteSpace(sceneId.stringValue)) errors.Add("Scene ID is empty.");
            if (items.arraySize == 0) errors.Add("Add at least one stage.");
            var ids = new HashSet<string>();
            int previous = (int)CorruptionStage.One;
            bool firstTarget = false;
            for (int i = 0; i < items.arraySize; i++)
            {
                var s = items.GetArrayElementAtIndex(i);
                void Error(string message) { invalid.Add(i); errors.Add($"Stage {i + 1}: {message}"); }
                var id = s.FindPropertyRelative("id").stringValue;
                if (string.IsNullOrWhiteSpace(id)) Error("Missing ID.");
                else if (!ids.Add(id)) Error("Duplicate ID: " + id);
                int level = s.FindPropertyRelative("minimumCorruption").intValue;
                if (level < previous || level > (int)CorruptionStage.Four) Error("Invalid corruption order or level.");
                previous = level;
                var p = s.FindPropertyRelative("player");
                var t = s.FindPropertyRelative("target");
                AnimationClip Clip(SerializedProperty group, string name) => group.FindPropertyRelative(name).objectReferenceValue as AnimationClip;
                bool Any(SerializedProperty group) => Clip(group,"enter") || Clip(group,"loop") || Clip(group,"exit");
                bool Usable(AnimationClip clip) => clip && !clip.legacy && clip.length > 0;
                void Check(SerializedProperty group, string label)
                {
                    if (!Usable(Clip(group,"loop"))) Error(label + " requires a valid loop clip.");
                    foreach (var name in new[] { "enter", "exit" })
                    {
                        var clip = Clip(group,name);
                        if (clip && !Usable(clip)) Error(label + " has an invalid " + name + " clip.");
                    }
                }
                Check(p,"Player");
                bool hasTarget = Any(t);
                if (i == 0) firstTarget = hasTarget;
                else if (hasTarget != firstTarget) Error("Target presence must match the first stage.");
                if (hasTarget)
                {
                    Check(t,"Target");
                    foreach (var name in new[] { "enter", "exit" })
                        if (Clip(t,name) && !Clip(p,name)) Error("Target " + name + " requires player " + name + ".");
                }
                float speed = s.FindPropertyRelative("speed").floatValue;
                float blend = s.FindPropertyRelative("blendSeconds").floatValue;
                if (s.FindPropertyRelative("cycles").intValue <= 0) Error("Cycles must be positive.");
                if (!float.IsFinite(speed) || speed <= 0) Error("Speed must be finite and positive.");
                if (!float.IsFinite(blend) || blend < 0) Error("Blend must be finite and non-negative.");
            }
        }
    }
}
