using System;
using System.Collections.Generic;
using Arcatech.Audio;
using GatorDragonGames.JigglePhysics;
using JiggleSimulation = GatorDragonGames.JigglePhysics.JigglePhysics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Arcatech.Lewding
{
    public sealed class MenuCatTouching : MonoBehaviour
    {
        [Serializable]
        private sealed class Reaction
        {
            public TouchZone zone;
            public Transform squishBone;
            public Vector3 squish = new Vector3(0.06f, -0.08f, 0.06f);
            public Vector3 tilt;
            public Vector3 holdTilt;
            [Tooltip("Use the JigglePhysics contact sphere instead of directly scaling and tilting the bone.")]
            public bool useJiggleContact;
            public JiggleRig[] contactRigs = Array.Empty<JiggleRig>();
            [Min(0.01f)] public float contactRadius = 0.08f;
            [Tooltip("Maximum penetration into the jiggle chain, in world units.")]
            [Min(0f)] public float contactDepth = 0.05f;
            [Range(0, 100)] public float unlockAt;
            [Range(0, 100)] public float poseAt = 30;
            public bool purr;

            [NonSerialized] public Collider hitbox;
            [NonSerialized] public int touchCount;
            [NonSerialized] public float pressure;
            [NonSerialized] public float poseWeight;
            [NonSerialized] public Vector3 previousScale;
            [NonSerialized] public Quaternion previousRotation;
            [NonSerialized] public bool offsetApplied;
        }

        [Serializable]
        private sealed class CostumePiece
        {
            public string rendererName;
            [Range(0, 100)] public float hideAt;
            [NonSerialized] public Renderer renderer;
            [NonSerialized] public bool wasVisible;
        }

        [SerializeField, Range(0, 100)] private float maxCorruption;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Animator animator;
        [SerializeField] private SoundDefinition purrSound;
        [SerializeField, Min(0.05f)] private float holdSeconds = 0.35f;
        [SerializeField, Range(0, 100)] private float purrAt = 20;
        [SerializeField, Range(0, 100)] private float blushAt = 50;
        [SerializeField, Range(0, 100)] private float sweatAt = 75;
        [SerializeField, Min(0.02f)] private float contactPressTime = 0.18f;
        [SerializeField] private Reaction[] reactions = Array.Empty<Reaction>();
        [SerializeField] private CostumePiece[] costume = Array.Empty<CostumePiece>();

        private static readonly int CorruptionStage = Animator.StringToHash("LewdnessStage");
        private static readonly int TouchZoneParameter = Animator.StringToHash("TouchZone");
        private static readonly int TouchHeldParameter = Animator.StringToHash("TouchHeld");
        private static readonly int BlushParameter = Animator.StringToHash("Blush");
        private static readonly int SweatParameter = Animator.StringToHash("Sweat");
        private readonly List<RaycastResult> uiHits = new();
        private readonly List<Renderer> costumeRenderers = new();
        private PointerEventData pointer;
        private EventSystem pointerOwner;
        private Reaction pressed;
        private float heldFor;
        private bool holdStarted;
        private bool hasStage;
        private bool hasTouchZone;
        private bool hasTouchHeld;
        private bool hasBlush;
        private bool hasSweat;
        private int touchAnimationLayer = -1;
        private float appliedCorruption = -1;
        private float nextCostumeLookup;
        private JiggleColliderSerializable jiggleContact;
        private bool jiggleContactRegistered;
        private float contactPressure;
        private Vector3 contactAnchorLocal;
        private Vector3 initialHitLocal;
        private float contactedBoneRadius;
        private SoundHandle purrHandle;

        private void Awake()
        {
            foreach (var reaction in reactions)
                if (reaction.zone)
                    reaction.hitbox = reaction.zone.GetComponent<Collider>();

            if (animator && animator.runtimeAnimatorController)
            {
                touchAnimationLayer = animator.GetLayerIndex("Touch Reactions");
                foreach (var parameter in animator.parameters)
                {
                    hasStage |= parameter.nameHash == CorruptionStage &&
                                parameter.type == AnimatorControllerParameterType.Float;
                    hasTouchZone |= parameter.nameHash == TouchZoneParameter &&
                                    parameter.type == AnimatorControllerParameterType.Int;
                    hasTouchHeld |= parameter.nameHash == TouchHeldParameter &&
                                    parameter.type == AnimatorControllerParameterType.Bool;
                    hasBlush |= parameter.nameHash == BlushParameter &&
                                parameter.type == AnimatorControllerParameterType.Bool;
                    hasSweat |= parameter.nameHash == SweatParameter &&
                                parameter.type == AnimatorControllerParameterType.Bool;
                }
            }
        }

        private void Update()
        {
            RestoreBones();
            if (appliedCorruption != maxCorruption)
                ApplyCorruption();
            if (animator && Time.unscaledTime >= nextCostumeLookup)
                FindCostume();
            UpdateTouchAnimationWeight();

            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.isPressed || !viewCamera)
            {
                EndPress();
                return;
            }

            if (pressed == null && !mouse.leftButton.wasPressedThisFrame)
                return;

            var position = mouse.position.ReadValue();
            Reaction target = null;
            RaycastHit contactHit = default;
            if (!IsOverUI(position))
            {
                Physics.SyncTransforms();
                target = PickZone(position, out contactHit);
            }
            if (mouse.leftButton.wasPressedThisFrame)
            {
                EndPress();
                pressed = target;
                if (pressed != null)
                {
                    pressed.touchCount++;
                    Debug.Log($"[CatTouching] {pressed.zone.name} ({pressed.zone.Place}): {pressed.touchCount} touches", pressed.zone);

                    if (!pressed.useJiggleContact)
                        pressed.pressure = 1;
                    if (hasTouchZone && animator.isActiveAndEnabled)
                        animator.SetInteger(TouchZoneParameter, (int)pressed.zone.Place);
                    if (pressed.useJiggleContact)
                        UpdateJiggleContact(contactHit, position);
                }
                return;
            }

            if (target != pressed)
            {
                EndPress();
                return;
            }

            heldFor += Time.unscaledDeltaTime;
            if (pressed.useJiggleContact)
                UpdateJiggleContact(contactHit, position);
            if (!holdStarted && heldFor >= holdSeconds)
            {
                holdStarted = true;
                if (hasTouchHeld && animator.isActiveAndEnabled)
                    animator.SetBool(TouchHeldParameter, true);
                if (pressed.purr && maxCorruption >= purrAt && purrSound && purrSound.resource)
                    AudioEvents.Play(purrSound, onPlayed: handle => purrHandle = handle);
            }
        }

        private void UpdateTouchAnimationWeight()
        {
            if (touchAnimationLayer < 0 || !animator || !animator.isActiveAndEnabled)
                return;

            var targetWeight = pressed != null ? 1f : 0f;
            var currentWeight = animator.GetLayerWeight(touchAnimationLayer);
            if (!Mathf.Approximately(currentWeight, targetWeight))
                animator.SetLayerWeight(touchAnimationLayer,
                    Mathf.MoveTowards(currentWeight, targetWeight, Time.unscaledDeltaTime / 0.15f));
        }

        private void LateUpdate()
        {
            var strength = Mathf.Lerp(0.45f, 1f, maxCorruption / 100f);
            foreach (var reaction in reactions)
            {
                if (reaction.useJiggleContact)
                    continue;

                var holding = reaction == pressed && holdStarted;
                var sustain = holding ? 0.75f : 0f;
                var poseTarget = holding && maxCorruption >= reaction.poseAt ? 1f : 0f;
                reaction.pressure = Mathf.MoveTowards(reaction.pressure, sustain, 4f * Time.unscaledDeltaTime);
                reaction.poseWeight = Mathf.MoveTowards(reaction.poseWeight, poseTarget, 5f * Time.unscaledDeltaTime);
                var bone = reaction.squishBone;
                if (!bone || (reaction.pressure <= 0 && reaction.poseWeight <= 0))
                    continue;

                var weight = strength * reaction.pressure;
                reaction.previousScale = bone.localScale;
                reaction.previousRotation = bone.localRotation;
                reaction.offsetApplied = true;
                bone.localScale = Vector3.Scale(bone.localScale, Vector3.one + reaction.squish * weight);
                bone.localRotation *= Quaternion.Euler(
                    reaction.tilt * weight + reaction.holdTilt * (reaction.poseWeight * strength));
            }
        }

        private void RestoreBones()
        {
            for (var i = reactions.Length - 1; i >= 0; i--)
            {
                var reaction = reactions[i];
                if (!reaction.offsetApplied)
                    continue;

                if (reaction.squishBone)
                {
                    reaction.squishBone.localScale = reaction.previousScale;
                    reaction.squishBone.localRotation = reaction.previousRotation;
                }
                reaction.offsetApplied = false;
            }
        }

        private Reaction PickZone(Vector2 position, out RaycastHit closestHit)
        {
            var ray = viewCamera.ScreenPointToRay(position);
            var distance = viewCamera.farClipPlane;
            Reaction closest = null;
            closestHit = default;
            foreach (var reaction in reactions)
            {
                if (!reaction.hitbox || !reaction.hitbox.enabled || !reaction.zone.isActiveAndEnabled ||
                    maxCorruption < reaction.unlockAt || !reaction.hitbox.Raycast(ray, out var hit, distance))
                    continue;

                distance = hit.distance;
                closest = reaction;
                closestHit = hit;
            }
            return closest;
        }

        private void UpdateJiggleContact(RaycastHit hit, Vector2 pointerPosition)
        {
            var zoneTransform = pressed.zone.transform;
            if (!jiggleContactRegistered)
            {
                if (!TryFindContactAnchor(hit.point, out var anchor, out contactedBoneRadius))
                    return;

                contactAnchorLocal = zoneTransform.InverseTransformPoint(anchor);
                initialHitLocal = zoneTransform.InverseTransformPoint(hit.point);
            }

            if (!jiggleContact.transform)
            {
                var contactObject = new GameObject("Jiggle Pointer Contact");
                contactObject.transform.SetParent(transform, false);
                jiggleContact = new JiggleColliderSerializable
                {
                    transform = contactObject.transform,
                    collider = new JiggleCollider
                    {
                        type = JiggleCollider.JiggleColliderType.Sphere,
                        radius = 1f
                    }
                };
            }

            var contact = jiggleContact.transform;
            var radius = Mathf.Max(0.01f, pressed.contactRadius);
            contactPressure = Mathf.MoveTowards(contactPressure, 1f,
                Time.unscaledDeltaTime / Mathf.Max(0.02f, contactPressTime));
            var strength = Mathf.Lerp(0.75f, 1f, maxCorruption / 100f);
            var depth = Mathf.Min(pressed.contactDepth * strength * contactPressure,
                radius + contactedBoneRadius - 0.005f);
            var direction = viewCamera.ScreenPointToRay(pointerPosition).direction;

            // Hitboxes are approximate interaction areas. Anchor the contact to
            // the selected simulated segment at press time, so it does not chase
            // the bone as the simulation moves it away from the pointer.
            var pointerOffset = zoneTransform.InverseTransformPoint(hit.point) - initialHitLocal;
            var contactPoint = zoneTransform.TransformPoint(contactAnchorLocal + pointerOffset);
            contact.position = contactPoint - direction * (radius + contactedBoneRadius - depth);
            contact.localScale = Vector3.one * radius;

            if (!jiggleContactRegistered)
            {
                JiggleSimulation.AddJiggleCollider(jiggleContact);
                jiggleContactRegistered = true;
            }
        }

        private bool TryFindContactAnchor(Vector3 surfacePoint, out Vector3 anchor, out float boneRadius)
        {
            var nearest = float.PositiveInfinity;
            anchor = default;
            boneRadius = 0;
            foreach (var rig in pressed.contactRigs)
            {
                if (!rig || !rig.isActiveAndEnabled)
                    continue;

                var data = rig.GetJiggleRigData();
                var parameters = rig.GetInputParameters();
                if (!parameters.advancedToggle || !parameters.collisionToggle)
                    continue;

                foreach (var cachedBone in data.transformCachedData)
                {
                    var bone = cachedBone.bone;
                    if (!bone || bone == data.rootBone || !bone.parent)
                        continue;

                    var start = bone.parent.position;
                    var segment = bone.position - start;
                    if (segment.sqrMagnitude < 0.000001f)
                        continue;

                    var fraction = Mathf.Clamp01(Vector3.Dot(surfacePoint - start, segment) / segment.sqrMagnitude);
                    var point = start + segment * fraction;
                    var distance = (point - surfacePoint).sqrMagnitude;
                    if (distance >= nearest)
                        continue;

                    var scale = bone.lossyScale;
                    var radius = parameters.collisionRadius.Evaluate(cachedBone.normalizedDistanceFromRoot) *
                                 (scale.x + scale.y + scale.z) / 3f;
                    if (radius <= 0)
                        continue;

                    nearest = distance;
                    anchor = point;
                    boneRadius = radius;
                }
            }

            return !float.IsPositiveInfinity(nearest);
        }

        private void ReleaseJiggleContact()
        {
            contactPressure = 0f;
            if (!jiggleContactRegistered)
                return;

            // Registration changes are committed asynchronously by JigglePhysics.
            // Move the sphere clear of the character immediately as well.
            if (jiggleContact.transform)
                jiggleContact.transform.position = transform.position + Vector3.down * 20f;
            JiggleSimulation.RemoveJiggleCollider(jiggleContact);
            jiggleContactRegistered = false;
        }

        private bool IsOverUI(Vector2 position)
        {
            var events = EventSystem.current;
            if (!events)
                return false;

            if (pointer == null || pointerOwner != events)
            {
                pointerOwner = events;
                pointer = new PointerEventData(events);
            }

            pointer.position = position;
            uiHits.Clear();
            events.RaycastAll(pointer, uiHits);
            foreach (var hit in uiHits)
                if (hit.module is GraphicRaycaster)
                    return true;

            return false;
        }

        private void ApplyCorruption()
        {
            appliedCorruption = maxCorruption;
            EndPress();
            if (animator && animator.isActiveAndEnabled)
            {
                if (hasStage)
                    animator.SetFloat(CorruptionStage, StageFromCorruption(maxCorruption));
                if (hasBlush)
                    animator.SetBool(BlushParameter, maxCorruption >= blushAt);
                if (hasSweat)
                    animator.SetBool(SweatParameter, maxCorruption >= sweatAt);
            }

            foreach (var piece in costume)
                if (piece.renderer)
                    piece.renderer.enabled = piece.wasVisible && maxCorruption < piece.hideAt;
        }

        private static int StageFromCorruption(float corruption)
        {
            return Mathf.Clamp(Mathf.FloorToInt(corruption / 25f), 0, 3);
        }

        private void FindCostume()
        {
            nextCostumeLookup = Time.unscaledTime + 0.25f;
            var searched = false;
            foreach (var piece in costume)
            {
                if (piece.renderer || string.IsNullOrEmpty(piece.rendererName))
                    continue;

                if (!searched)
                {
                    // The inventory replaces the scene's preview armor when the menu loads.
                    animator.transform.root.GetComponentsInChildren(true, costumeRenderers);
                    searched = true;
                }

                foreach (var renderer in costumeRenderers)
                {
                    if (renderer.name != piece.rendererName)
                        continue;

                    piece.renderer = renderer;
                    piece.wasVisible = renderer.enabled;
                    renderer.enabled = piece.wasVisible && maxCorruption < piece.hideAt;
                    break;
                }
            }
            costumeRenderers.Clear();
        }

        private void EndPress()
        {
            ReleaseJiggleContact();
            if (purrHandle.IsValid)
                AudioEvents.Stop(purrHandle);
            purrHandle = default;

            if (pressed == null)
                return;

            if (animator && animator.isActiveAndEnabled)
            {
                if (hasTouchZone)
                    animator.SetInteger(TouchZoneParameter, (int)TouchZoneType.None);
                if (hasTouchHeld)
                    animator.SetBool(TouchHeldParameter, false);
            }
            pressed = null;
            heldFor = 0;
            holdStarted = false;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                EndPress();
        }

        private void OnDrawGizmosSelected()
        {
            if (!jiggleContactRegistered || !jiggleContact.transform)
                return;

            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.9f);
            Gizmos.DrawWireSphere(jiggleContact.transform.position, jiggleContact.transform.lossyScale.x);
        }

        private void OnDestroy()
        {
            EndPress();
            if (jiggleContact.transform)
                Destroy(jiggleContact.transform.gameObject);
        }

        private void OnDisable()
        {
            EndPress();
            if (touchAnimationLayer >= 0 && animator && animator.isActiveAndEnabled)
                animator.SetLayerWeight(touchAnimationLayer, 0f);
            RestoreBones();
            foreach (var reaction in reactions)
            {
                reaction.pressure = 0;
                reaction.poseWeight = 0;
            }

            foreach (var piece in costume)
            {
                if (piece.renderer)
                    piece.renderer.enabled = piece.wasVisible;
                piece.renderer = null;
            }
            nextCostumeLookup = 0;
            appliedCorruption = -1;
        }
    }
}
