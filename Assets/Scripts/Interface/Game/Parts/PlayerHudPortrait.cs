using System.Collections.Generic;
using Arcatech.Items;
using Arcatech.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Arcatech.UI
{
    // A render-only copy of the current character pose, including equipped armor.
    [DefaultExecutionOrder(1000)]
    public sealed class PlayerHudPortrait : MonoBehaviour
    {
        private const float FrameInterval = 1f / 24f;
        private static readonly int GlitchIntensity = Shader.PropertyToID("_Intensity");
        private static readonly Vector3 StudioOffset = Vector3.up * 6000f;
        private readonly Dictionary<Renderer, PortraitMesh> meshes = new();
        private readonly List<Renderer> removedMeshes = new();
        private MaterialPropertyBlock properties;
        private BaseGameEntityComponent player;
        private Animator animator;
        private Transform head;
        private Transform chest;
        private RawImage display;
        private RenderTexture texture, interferenceTexture;
        private Material interferenceMaterial;
        private float interferenceStart, interferenceDuration, interferenceStrength;
        private Camera portraitCamera;
        private Light fill;
        private GameObject studio;
        private float nextFrame, nextDiscovery;
        private int portraitLayer;
        private bool safetySilhouette;

        private sealed class PortraitMesh
        {
            public Mesh BakedMesh;
            public MeshFilter SourceFilter;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
        }

        public void Initialize(RawImage image) => display = image;

        public void Bind(BaseGameEntityComponent target)
        {
            Release();
            player = target;
            if (!player || !display) return;
            foreach (var candidate in player.GetComponentsInChildren<Animator>(true))
            {
                if (!candidate.isHuman) continue;
                animator = candidate;
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                if (head) break;
            }
            portraitLayer = LayerMask.NameToLayer("PortraitLayer");
            if (!head || portraitLayer < 0) return;

            properties ??= new MaterialPropertyBlock();
            studio = new GameObject("HUD Portrait Studio");
            texture = new RenderTexture(384, 384, 24, RenderTextureFormat.ARGB32)
            {
                name = "HUD Live Portrait",
                filterMode = FilterMode.Bilinear
            };
            texture.Create();
            display.texture = texture;
            display.enabled = true;
            var cameraObject = new GameObject("Portrait Camera");
            cameraObject.transform.SetParent(studio.transform);
            portraitCamera = cameraObject.AddComponent<Camera>();
            portraitCamera.enabled = false;
            portraitCamera.targetTexture = texture;
            portraitCamera.clearFlags = CameraClearFlags.SolidColor;
            portraitCamera.backgroundColor = new Color32(15, 20, 31, 255);
            portraitCamera.cullingMask = 1 << portraitLayer;
            portraitCamera.orthographic = true;
            portraitCamera.nearClipPlane = 0.05f;
            portraitCamera.farClipPlane = 6f;
            portraitCamera.allowHDR = false;
            var data = portraitCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.volumeLayerMask = 0;
            var lightObject = new GameObject("Portrait Fill");
            lightObject.transform.SetParent(studio.transform);
            fill = lightObject.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.intensity = 5f;
            fill.range = 5f;
            fill.cullingMask = 1 << portraitLayer;
            fill.shadows = LightShadows.None;
            nextFrame = nextDiscovery = 0f;
        }

        public void TriggerInterference(float damageFraction)
        {
            if (!texture || !display || !isActiveAndEnabled || damageFraction <= 0f) return;
            if (!interferenceMaterial)
            {
                var preset = Resources.Load<Material>("Material/UI/m_UIGlitch");
                if (!preset) return;
                interferenceMaterial = new Material(preset) { name = "HUD Portrait Interference" };
                interferenceMaterial.SetFloat("_ChromaticAberration", 9f);
                interferenceMaterial.SetFloat("_BlockCount", 18f);
                interferenceMaterial.SetFloat("_ScanlineJitter", 0.65f);
                interferenceTexture = new RenderTexture(texture.width, texture.height, 0, texture.format)
                {
                    name = "HUD Portrait Noise",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                interferenceTexture.Create();
            }

            float strength = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(damageFraction * 4f));
            interferenceStrength = Mathf.Max(strength, CurrentInterference());
            interferenceStart = Time.unscaledTime;
            interferenceDuration = Mathf.Lerp(0.3f, 0.5f, interferenceStrength);
            UpdateInterference();
        }

        private float CurrentInterference()
        {
            if (interferenceDuration <= 0f) return 0f;
            float remaining = Mathf.Clamp01(1f - (Time.unscaledTime - interferenceStart) / interferenceDuration);
            return interferenceStrength * remaining;
        }

        private void UpdateInterference()
        {
            if (!interferenceMaterial || !texture) return;
            float intensity = CurrentInterference();
            if (intensity <= 0f)
            {
                if (display.texture != texture) display.texture = texture;
                return;
            }

            interferenceMaterial.SetFloat(GlitchIntensity, intensity);
            var previous = RenderTexture.active;
            Graphics.Blit(texture, interferenceTexture, interferenceMaterial);
            RenderTexture.active = previous;
            if (display.texture != interferenceTexture) display.texture = interferenceTexture;
        }

        private void LateUpdate()
        {
            if (!portraitCamera) return;
            portraitCamera.enabled = false;
            if (!player || !head)
            {
                Release();
                return;
            }
            bool protectedNow = player.TryGetComponent(out ContentSafetyVisuals visuals) &&
                                visuals.isActiveAndEnabled && visuals.IsActive;
            if (protectedNow != safetySilhouette)
            {
                safetySilhouette = protectedNow;
                nextFrame = nextDiscovery = 0f;
                if (protectedNow)
                {
                    // The portrait is rendered at 24 FPS. Discard its old image before the next protected frame.
                    interferenceDuration = interferenceStrength = 0f;
                    display.texture = texture;
                    var previous = RenderTexture.active;
                    RenderTexture.active = texture;
                    GL.Clear(true, true, portraitCamera.backgroundColor);
                    RenderTexture.active = previous;
                }
            }
            UpdateInterference();
            if (Time.unscaledTime < nextFrame) return;
            nextFrame = Time.unscaledTime + FrameInterval;
            if (Time.unscaledTime >= nextDiscovery)
            {
                DiscoverMeshes();
                nextDiscovery = Time.unscaledTime + 0.25f;
            }

            foreach (var pair in meshes)
            {
                var source = pair.Key;
                var copy = pair.Value;
                var skin = source as SkinnedMeshRenderer;
                Mesh sourceMesh = skin ? skin.sharedMesh : copy.SourceFilter ? copy.SourceFilter.sharedMesh : null;
                bool visible = source && source.enabled && source.gameObject.activeInHierarchy && !source.forceRenderingOff && sourceMesh;
                copy.Renderer.enabled = visible;
                if (!visible) continue;
                if (skin) skin.BakeMesh(copy.BakedMesh);
                else copy.Filter.sharedMesh = sourceMesh;
                copy.Renderer.transform.SetPositionAndRotation(source.transform.position + StudioOffset, source.transform.rotation);
                copy.Renderer.transform.localScale = source.transform.lossyScale;
                var materials = source.sharedMaterials;
                copy.Renderer.sharedMaterials = materials;
                source.GetPropertyBlock(properties);
                copy.Renderer.SetPropertyBlock(properties);
                for (int i = 0; i < materials.Length; i++)
                {
                    source.GetPropertyBlock(properties, i);
                    copy.Renderer.SetPropertyBlock(properties, i);
                }
            }

            float headToChest = chest ? Vector3.Distance(head.position, chest.position) : 0.38f;
            float size = Mathf.Max(0.35f, headToChest * 1.55f);
            Vector3 center = head.position + StudioOffset + Vector3.up * (headToChest * 0.08f);
            Vector3 direction = Quaternion.AngleAxis(12f, Vector3.up) * player.transform.forward;
            portraitCamera.orthographicSize = size;
            portraitCamera.transform.SetPositionAndRotation(center + direction * 2.4f, Quaternion.LookRotation(-direction, Vector3.up));
            fill.transform.position = center + direction * 1.4f + Vector3.up * 0.7f;
            portraitCamera.enabled = true;
        }

        private void DiscoverMeshes()
        {
            removedMeshes.Clear();
            foreach (var pair in meshes)
            {
                if (pair.Key && pair.Key.transform.IsChildOf(player.transform)) continue;
                Destroy(pair.Value.Renderer.gameObject);
                if (pair.Value.BakedMesh) Destroy(pair.Value.BakedMesh);
                removedMeshes.Add(pair.Key);
            }
            foreach (var source in removedMeshes) meshes.Remove(source);

            foreach (var source in player.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (meshes.ContainsKey(source) || !source.sharedMesh) continue;
                var mesh = new Mesh { name = source.name + " Portrait Pose" };
                mesh.MarkDynamic();
                CreatePortraitMesh(source, mesh, null);
            }
            // Weapons may use rigid meshes rather than a skinned renderer. Only copy equipment
            // geometry here, so gameplay debug markers, particles and unrelated props stay out.
            foreach (var source in player.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (meshes.ContainsKey(source) || !source.GetComponentInParent<EquipmentComponent>(true)) continue;
                if (!source.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                CreatePortraitMesh(source, null, filter);
            }
        }

        private void CreatePortraitMesh(Renderer source, Mesh bakedMesh, MeshFilter sourceFilter)
        {
            var copy = new GameObject(source.name) { layer = portraitLayer };
            copy.transform.SetParent(studio.transform);
            var filter = copy.AddComponent<MeshFilter>();
            filter.sharedMesh = bakedMesh ? bakedMesh : sourceFilter.sharedMesh;
            var renderer = copy.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            meshes.Add(source, new PortraitMesh
            {
                BakedMesh = bakedMesh,
                SourceFilter = sourceFilter,
                Filter = filter,
                Renderer = renderer
            });
        }

        private void OnDisable() => Release();
        private void OnDestroy() => Release();

        private void Release()
        {
            if (display)
            {
                display.texture = null;
                display.enabled = false;
            }
            if (portraitCamera) portraitCamera.enabled = false;
            if (studio) Destroy(studio);
            foreach (var copy in meshes.Values)
                if (copy.BakedMesh) Destroy(copy.BakedMesh);
            meshes.Clear();
            if (texture)
            {
                texture.Release();
                Destroy(texture);
            }
            texture = null;
            if (interferenceTexture)
            {
                interferenceTexture.Release();
                Destroy(interferenceTexture);
            }
            if (interferenceMaterial) Destroy(interferenceMaterial);
            interferenceMaterial = null;
            interferenceTexture = null;
            interferenceDuration = interferenceStrength = 0f;
            safetySilhouette = false;
            studio = null;
            portraitCamera = null;
            fill = null;
            player = null;
            animator = null;
            head = chest = null;
        }
    }
}
