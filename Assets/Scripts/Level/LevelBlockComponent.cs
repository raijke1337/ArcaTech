using System.Collections.Generic;
using System.Linq;
using Arcatech.Cameras;
using Arcatech.SaveSystem;
using Arcatech.Triggers;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Levels
{
    public class LevelBlockComponent : MonoBehaviour, ITriggerNotificationReceiver, ISavedProgressItem
    {
        [Header("References")]
        [SerializeField] private Transform boundsParent;
        [SerializeField] private Material fogMaterial;
        [SerializeField, Range(0.02f, 1f)] private float exploredFogFade = 0.05f;
        [SerializeField, Range(0.02f, 1f)] private float unexploredFogFade = 0.4f;
        [SerializeField, Min(0.01f)] private float fogFadeDuration = 0.2f;
        [SerializeField] private CamerasController.CameraViewType roomView;

        [Header("Room")]
        [SerializeField] private List<TriggerTrackerComponent> roomTriggers = new();
        [SerializeField] private List<LevelBlockComponent> neighbors = new();

        public IReadOnlyList<LevelBlockComponent> Neighbors => neighbors;
        public UnityAction<LevelBlockComponent, bool> RoomHasPlayerEvent = delegate { };

        private readonly HashSet<(ITriggerNotificationProvider Source, Collider Collider)> _playerContacts = new();
        private readonly List<MeshRenderer> _fogVolumes = new();
        private bool _explored;
        private bool _started;
        private ProgressItemState _savedState;
        private bool _fogFading;
        private float _currentFogFade;
        private float _fadeFrom;
        private float _fadeTo;
        private float _fadeTime;
        private static readonly int FadeAmountId = Shader.PropertyToID("_FadeAmount");
        private static readonly HashSet<LevelBlockComponent> FogBlocks = new();
        private static readonly Bounds FogLocalBounds = new(Vector3.zero, Vector3.one);
        private MaterialPropertyBlock _fogProperties;

        private static Mesh _cubeMesh;

        private void OnEnable()
        {
            _fogProperties ??= new MaterialPropertyBlock();
            LevelProgressController.Instance.Register(this);

            if (boundsParent == null)
            {
                Debug.LogWarning($"{nameof(LevelBlockComponent)} on {name} has no bounds parent.", this);
                return;
            }

            if (fogMaterial == null)
                fogMaterial = Resources.Load<Material>("Material/ARCA_FogOfWar");

            roomTriggers = boundsParent.GetComponentsInChildren<TriggerTrackerComponent>(true).ToList();
            foreach (var trigger in roomTriggers)
            {
                trigger.RegisterReceiver(this);
                trigger.Active = true;

                if (trigger.TryGetComponent(out BoxCollider boxCollider))
                    CreateFogVolume(boxCollider);
                else
                    Debug.LogWarning($"Fog of war supports BoxCollider bounds only. Unsupported bounds: {trigger.name}.", trigger);
            }

            ApplyFogState();
            if (_started) ScanRoomTriggers();
        }

        private void Start()
        {
            _started = true;
            ScanRoomTriggers();
        }

        private void ScanRoomTriggers()
        {
            foreach (var trigger in roomTriggers)
                trigger.AreaCast(this);
        }

        private void Update()
        {
            if (!_fogFading) return;

            _fadeTime += Time.deltaTime;
            var progress = Mathf.Clamp01(_fadeTime / Mathf.Max(0.01f, fogFadeDuration));
            _fogFading = progress < 1f;
            ApplyFogVisuals(Mathf.Lerp(_fadeFrom, _fadeTo, progress), _fogFading || _playerContacts.Count == 0);
        }

        private void OnDisable()
        {
            _fogFading = false;
            _playerContacts.Clear();
            FogBlocks.Remove(this);
            LevelProgressController.TryGetInstance()?.Unregister(this);

            foreach (var trigger in roomTriggers)
                if (trigger != null)
                    trigger.UnregisterReceiver(this);

            foreach (var volume in _fogVolumes)
                if (volume != null)
                {
                    volume.gameObject.SetActive(false);
                    Destroy(volume.gameObject);
                }
            _fogVolumes.Clear();
        }

        internal static float LimitTooltipRay(Ray ray, float maxDistance)
        {
            foreach (var block in FogBlocks)
            {
                foreach (var volume in block._fogVolumes)
                {
                    if (volume == null || !volume.enabled || !volume.gameObject.activeInHierarchy) continue;

                    var worldToLocal = volume.transform.worldToLocalMatrix;
                    var localOrigin = worldToLocal.MultiplyPoint3x4(ray.origin);
                    var localDirection = worldToLocal.MultiplyVector(ray.direction);
                    var localUnitsPerWorldUnit = localDirection.magnitude;
                    if (localUnitsPerWorldUnit <= 0f) continue;
                    if (FogLocalBounds.Contains(localOrigin)) return 0f;

                    // Считаем пересечение с кубом тумана в его локальных координатах.
                    var localRay = new Ray(localOrigin, localDirection / localUnitsPerWorldUnit);
                    if (FogLocalBounds.IntersectRay(localRay, out float localDistance))
                        maxDistance = Mathf.Min(maxDistance, localDistance / localUnitsPerWorldUnit);
                }
            }

            return maxDistance;
        }

        private void ApplyFogState(bool animate = false)
        {
            var hasPlayer = _playerContacts.Count > 0;
            var targetFade = hasPlayer ? 1f : (_explored ? exploredFogFade : unexploredFogFade);

            if (!_explored && !hasPlayer && isActiveAndEnabled && _fogVolumes.Count > 0)
                FogBlocks.Add(this);
            else
                FogBlocks.Remove(this);

            if (_fogFading && _fadeTo == targetFade) return;

            if (animate && _fogVolumes.Count > 0 && _currentFogFade != targetFade)
            {
                _fadeFrom = _currentFogFade;
                _fadeTo = targetFade;
                _fadeTime = 0f;
                _fogFading = true;
                ApplyFogVisuals(_currentFogFade, true);
                return;
            }

            _fogFading = false;
            ApplyFogVisuals(targetFade, !hasPlayer);
        }

        private void ApplyFogVisuals(float fade, bool visible)
        {
            _currentFogFade = fade;
            foreach (var renderer in _fogVolumes)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(_fogProperties);
                _fogProperties.SetFloat(FadeAmountId, fade);
                renderer.SetPropertyBlock(_fogProperties);
                renderer.enabled = visible;
            }
        }

        private void CreateFogVolume(BoxCollider bounds)
        {
            if (fogMaterial == null)
            {
                Debug.LogWarning("Fog material was not assigned and Resources/Material/ARCA_FogOfWar was not found.", this);
                return;
            }

            var volume = new GameObject($"Fog of War ({bounds.name})");
            volume.transform.SetParent(bounds.transform, false);
            volume.transform.localPosition = bounds.center;
            volume.transform.localRotation = Quaternion.identity;
            volume.transform.localScale = bounds.size;

            var filter = volume.AddComponent<MeshFilter>();
            filter.sharedMesh = CubeMesh;

            var renderer = volume.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = fogMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            _fogVolumes.Add(renderer);
        }

        private static Mesh CubeMesh
        {
            get
            {
                if (_cubeMesh != null)
                    return _cubeMesh;

                var temporary = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _cubeMesh = temporary.GetComponent<MeshFilter>().sharedMesh;
                temporary.SetActive(false);
                Destroy(temporary);
                return _cubeMesh;
            }
        }

        public void TriggerEntered(TriggerHitInfo triggerHitInfo)
        {
            if (!triggerHitInfo.TryGetEntityTarget(out var entity) || !entity.CompareTag("Player"))
                return;

            if (_playerContacts.Add((triggerHitInfo.Source, triggerHitInfo.TargetCollider)) && _playerContacts.Count == 1)
            {
                if (!_explored)
                {
                    _explored = true;
                    _savedState = ProgressItemState.Completed;
                    LevelProgressController.Instance.SavedItemAnnounce(this);
                }

                ApplyFogState(animate: true);
                RoomHasPlayerEvent.Invoke(this, true);
                CamerasController.Instance.SetView(roomView);
            }
        }

        public void TriggerExited(TriggerHitInfo triggerExitInfo)
        {
            if (_playerContacts.Remove((triggerExitInfo.Source, triggerExitInfo.TargetCollider)) && _playerContacts.Count == 0)
            {
                ApplyFogState(animate: true);
                RoomHasPlayerEvent.Invoke(this, false);
            }
        }
        [SerializeField, ReadOnlyText] private string savedItemID;
        public string SavedItemID => string.IsNullOrWhiteSpace(savedItemID) ? name : savedItemID;
        public string Name => name;
        public ProgressItemKind Kind => ProgressItemKind.Room;
        public ProgressItemState ReadItemState => _savedState;
        public void ApplySaveState(ProgressItemState state, ILevelProgressContext ctx)
        {
            _savedState = state;
            _explored = state == ProgressItemState.Completed || _playerContacts.Count > 0;
            if (_explored) _savedState = ProgressItemState.Completed;
            ApplyFogState();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(savedItemID))
                savedItemID = System.Guid.NewGuid().ToString("N");
        }

        public void ResetGuid()
        {
            savedItemID = System.Guid.NewGuid().ToString("N");
        }
#endif
    }
}
