using System.Linq;
using Arcatech.Actions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class TaylaFaceBuilder
{
    private const string Root = "Assets/Resources/Acidlabs/Tayla";
    private const string Faces = Root + "/Faces";
    private const string Clips = Faces + "/Clips";
    private const string Results = Faces + "/Results";

    [MenuItem("Tools/Arcatech/Rebuild Tayla Faces")]
    public static void Build()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Root + "/TailsBlendShapesAnimator.controller");
        var machine = controller.layers[0].stateMachine;
        var sources = AssetDatabase.FindAssets("t:AnimationClip", new[] { Faces })
            .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
            .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
            .Where(c => c.name.StartsWith("Face_")).OrderBy(c => c.name).ToArray();
        if (!sources.Any(c => c.name == "Face_Idle") || sources.Select(c => c.name).Distinct().Count() != sources.Length)
            throw new System.InvalidOperationException("Expected unique face clips including Face_Idle.");

        if (!AssetDatabase.IsValidFolder(Clips)) AssetDatabase.CreateFolder(Faces, "Clips");
        if (!AssetDatabase.IsValidFolder(Results)) AssetDatabase.CreateFolder(Faces, "Results");
        int index = machine.states.Length;
        foreach (var source in sources)
        {
            string key = source.name.Substring(5);
            bool loop = key.EndsWith(" - Idle", System.StringComparison.Ordinal)
                || key is "Idle" or "Combat Idle" or "Stealth Scan" or "Talk - Loop"
                or "Knockdown" or "Knockdown - Exhausted" or "Overheat";
            var clip = ConvertClip(source, loop);
            var state = machine.states.Select(child => child.state).FirstOrDefault(x => x.name == clip.name);
            if (!state)
            {
                state = machine.AddState(clip.name, new Vector3(320 + index % 3 * 280, 100 + index / 3 * 70));
                index++;
            }
            state.motion = clip;
            EditorUtility.SetDirty(state);
            if (key == "Idle") machine.defaultState = state;

            int priority = key switch
            {
                "AFK Yawn" => 5,
                "Attack - Light" => 20,
                "Attack - Heavy" => 25,
                "Hack Success" or "Hack Failure" or "Rare Loot" => 30,
                "Hit - Normal" => 50,
                "Hit - Heavy" => 60,
                "Armor Break" => 70,
                _ => loop ? 0 : 10
            };
            CreateResult(clip.name, clip, loop ? SerializedFaceResult.Mode.SetBase : SerializedFaceResult.Mode.OneShot, priority);
        }
        CreateResult("Face_Reset", null, SerializedFaceResult.Mode.Reset, 0);
        var blink = machine.states.Select(child => child.state).FirstOrDefault(x => x.name == "BlinkIdle");
        if (blink) machine.RemoveState(blink);
        EditorUtility.SetDirty(machine);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssetIfDirty(controller);
    }

    private static AnimationClip ConvertClip(AnimationClip source, bool loop)
    {
        string path = $"{Clips}/{source.name}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (!clip)
        {
            clip = new AnimationClip { name = source.name };
            AssetDatabase.CreateAsset(clip, path);
        }
        clip.ClearCurves();
        clip.frameRate = source.frameRate;
        var bindings = AnimationUtility.GetCurveBindings(source)
            .Where(b => b.type == typeof(SkinnedMeshRenderer) && b.path == "body" && b.propertyName.StartsWith("blendShape."))
            .ToArray();
        var curves = bindings.Select(b => AnimationUtility.GetEditorCurve(source, b)).ToArray();
        for (int i = 0; i < bindings.Length; i++) bindings[i].path = "";
        AnimationUtility.SetEditorCurves(clip, bindings, curves);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        settings.stopTime = source.length;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.SaveAssetIfDirty(clip);
        return clip;
    }

    // Keep inspector overrides on subsequent imports.
    private static void CreateResult(string name, AnimationClip clip, SerializedFaceResult.Mode mode, int priority)
    {
        string path = $"{Results}/actionResult_{name}.asset";
        if (AssetDatabase.LoadAssetAtPath<SerializedFaceResult>(path)) return;
        var result = ScriptableObject.CreateInstance<SerializedFaceResult>();
        var data = new SerializedObject(result);
        data.FindProperty("animationClip").objectReferenceValue = clip;
        data.FindProperty("mode").enumValueIndex = (int)mode;
        data.FindProperty("priority").intValue = priority;
        data.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(result, path);
    }
}
