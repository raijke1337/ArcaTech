using System.Collections.Generic;
using Arcatech.Stats;
using UnityEngine;

namespace Arcatech.Rendering
{
    public enum ContentSafetyColor { ArcCyan, ArcMagenta }

    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public sealed class ContentSafetyVisuals : MonoBehaviour
    {
        [SerializeField] private ContentSafetyColor color;
        [SerializeField] private Material materialOverride;
        [Tooltip("By default all mesh renderers beneath this object are covered. Use these roots to limit the scope.")]
        [SerializeField] private Transform[] visualRoots;

        private readonly HashSet<object> owners = new();
        private readonly Dictionary<Renderer, Material[]> originals = new();
        private readonly List<Renderer> discovered = new();
        private readonly List<Renderer> rootRenderers = new();
        private readonly List<Renderer> removed = new();
        private readonly List<Material> slots = new();
        private Material silhouette;

        public bool IsActive => owners.Count > 0;

        public static bool IsSilhouetteMaterial(Material material) =>
            material && material.shader && material.shader.name == "ARCA/ContentSafetySilhouette";

        internal void Acquire(object owner)
        {
            if (!owners.Add(owner)) return;
            if (isActiveAndEnabled) Refresh();
        }

        internal void Release(object owner)
        {
            if (owners.Remove(owner) && owners.Count == 0) Restore();
        }

        private void OnEnable()
        {
            if (IsActive) Refresh();
        }

        private void LateUpdate()
        {
            if (IsActive) Refresh();
        }

        private void OnDisable() => Restore();

        private void Refresh()
        {
            if (!IsSilhouetteMaterial(silhouette))
            {
                silhouette = IsSilhouetteMaterial(materialOverride) ? materialOverride : Resources.Load<Material>(
                    color == ContentSafetyColor.ArcMagenta ? "Material/ContentSafetyArcMagenta" : "Material/ContentSafetyArcCyan");
                if (!IsSilhouetteMaterial(silhouette))
                {
                    Debug.LogError("Content Safety requires a valid silhouette material.", this);
                    return;
                }
            }

            discovered.Clear();
            if (visualRoots is { Length: > 0 })
            {
                foreach (var root in visualRoots)
                {
                    if (!root) continue;
                    root.GetComponentsInChildren(true, rootRenderers);
                    discovered.AddRange(rootRenderers);
                }
            }
            else GetComponentsInChildren(true, discovered);

            removed.Clear();
            foreach (var entry in originals)
            {
                if (entry.Key && discovered.Contains(entry.Key)) continue;
                RestoreRenderer(entry.Key, entry.Value);
                removed.Add(entry.Key);
            }
            foreach (var renderer in removed) originals.Remove(renderer);

            foreach (var renderer in discovered)
            {
                if (!renderer || renderer is not (MeshRenderer or SkinnedMeshRenderer)) continue;
                renderer.GetSharedMaterials(slots);
                if (slots.Count == 0) continue;

                originals.TryGetValue(renderer, out var previous);
                if (previous != null && previous.Length == slots.Count && slots.TrueForAll(IsCurrentSilhouette))
                    continue;

                // A damage flash may already have replaced the source materials. Capture its underlying slots.
                var source = DamageFeedbackComponent.GetFragmentMaterials(renderer);
                for (int i = 0; i < source.Length; i++)
                {
                    if (source[i] == silhouette && previous != null && i < previous.Length)
                        source[i] = previous[i];
                    slots[i] = silhouette;
                }
                originals[renderer] = source;
                renderer.SetSharedMaterials(slots);
            }
        }

        private bool IsCurrentSilhouette(Material material) => material == silhouette;

        private void Restore()
        {
            foreach (var entry in originals) RestoreRenderer(entry.Key, entry.Value);
            originals.Clear();
            silhouette = null;
        }

        private void RestoreRenderer(Renderer renderer, Material[] original)
        {
            if (!renderer) return;
            renderer.GetSharedMaterials(slots);
            bool changed = false;
            for (int i = 0; i < Mathf.Min(slots.Count, original.Length); i++)
            {
                if (slots[i] != silhouette) continue;
                slots[i] = original[i];
                changed = true;
            }
            if (changed) renderer.SetSharedMaterials(slots);
        }

#if UNITY_EDITOR
        [ContextMenu("Preview Silhouette (Play Mode)")]
        private void PreviewSilhouette()
        {
            if (Application.isPlaying) Acquire(this);
        }

        [ContextMenu("End Silhouette Preview")]
        private void EndPreview() => Release(this);
#endif
    }
}
