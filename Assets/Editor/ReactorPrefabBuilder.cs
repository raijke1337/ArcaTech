using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class ReactorPrefabBuilder
{
    private const string ReactorFolder = "Assets/Resources/Acidlabs/Levels Pieces/Reactor";
    private const string ModelFolder = ReactorFolder + "/FBX";
    private const string PrefabFolder = ReactorFolder + "/Prefabs";
    private const string MaterialPath = ReactorFolder + "/Material/Arca_Reactor.mat";
    private const string ContextMenu = "Assets/Acidlabs/Create Prefabs from FBX";

    [MenuItem("Tools/Acidlabs/Create Reactor Prefabs")]
    public static void CreatePrefabs()
    {
        if (!AssetDatabase.IsValidFolder(ModelFolder))
            throw new DirectoryNotFoundException(ModelFolder);

        CreatePrefabsInFolder(ModelFolder);
    }

    [MenuItem(ContextMenu, false, 2000)]
    private static void CreatePrefabsFromSelection()
    {
        if (TryGetSelectedFolder(out string folder))
            CreatePrefabsInFolder(folder);
    }

    [MenuItem(ContextMenu, true)]
    private static bool CanCreatePrefabsFromSelection()
    {
        return TryGetSelectedFolder(out _);
    }

    private static bool TryGetSelectedFolder(out string folder)
    {
        string[] selectedGuids = Selection.assetGUIDs;
        folder = selectedGuids.Length == 1 ? AssetDatabase.GUIDToAssetPath(selectedGuids[0]) : string.Empty;
        return (folder == "Assets" || IsInsideFolder(folder, "Assets"))
            && AssetDatabase.IsValidFolder(folder);
    }

    private static void CreatePrefabsInFolder(string folder)
    {
        int created = 0;
        int skipped = 0;
        int failed = 0;
        Material reactorMaterial = null;
        Scene previewScene = EditorSceneManager.NewPreviewScene();
        try
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                string modelPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!modelPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                    continue;

                bool isReactorModel = IsInsideFolder(modelPath, ModelFolder);
                string sourceFolder = isReactorModel ? ModelFolder : folder;
                string destinationFolder = isReactorModel ? PrefabFolder : folder + "/Prefabs";
                string relativePath = modelPath.Substring(sourceFolder.Length + 1);
                string prefabPath = $"{destinationFolder}/{Path.ChangeExtension(relativePath, ".prefab")}";
                if (File.Exists(prefabPath))
                {
                    skipped++;
                    continue;
                }

                try
                {
                    Material material = null;
                    if (isReactorModel)
                    {
                        if (reactorMaterial == null)
                            reactorMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
                        if (reactorMaterial == null)
                            throw new InvalidOperationException($"Missing reactor material: {MaterialPath}");

                        material = reactorMaterial;
                    }

                    EnsureFolder(prefabPath.Substring(0, prefabPath.LastIndexOf('/')));
                    CreatePrefab(modelPath, prefabPath, material, previewScene);
                    created++;
                }
                catch (Exception exception)
                {
                    failed++;
                    Debug.LogError($"Could not create prefab from {modelPath}\n{exception}");
                }
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(previewScene);
        }

        Debug.Log($"FBX prefabs in {folder}: {created} created, {skipped} already exist, {failed} failed.");
        if (failed > 0 && Application.isBatchMode)
            throw new InvalidOperationException($"{failed} prefabs could not be created.");
    }

    private static bool IsInsideFolder(string path, string folder)
    {
        return path?.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        int separator = path.LastIndexOf('/');
        string parent = path.Substring(0, separator);
        EnsureFolder(parent);
        if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, path.Substring(separator + 1))))
            throw new IOException($"Could not create folder {path}");
    }

    private static void CreatePrefab(string modelPath, string prefabPath, Material material, Scene scene)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
        try
        {
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                throw new InvalidOperationException("The model has no renderers.");

            var rootTransform = instance.transform;
            Bounds bounds = default;
            bool hasBounds = false;
            foreach (Renderer renderer in renderers)
            {
                if (material != null)
                {
                    Material[] materials = renderer.sharedMaterials;
                    Array.Fill(materials, material);
                    renderer.sharedMaterials = materials;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }

                Bounds localBounds = renderer.localBounds;
                Matrix4x4 toRoot = rootTransform.worldToLocalMatrix * renderer.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3(
                        (corner & 1) == 0 ? localBounds.min.x : localBounds.max.x,
                        (corner & 2) == 0 ? localBounds.min.y : localBounds.max.y,
                        (corner & 4) == 0 ? localBounds.min.z : localBounds.max.z);
                    point = toRoot.MultiplyPoint3x4(point);

                    if (hasBounds)
                        bounds.Encapsulate(point);
                    else
                        bounds = new Bounds(point, Vector3.zero);

                    hasBounds = true;
                }
            }

            var collider = instance.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = bounds.size;

            PrefabUtility.SaveAsPrefabAsset(instance, prefabPath, out bool saved);
            if (!saved)
                throw new IOException($"Could not save {prefabPath}");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
}
