using System;
using Arcatech.Interactions;
using Arcatech.Managers;
using Arcatech.Units;
using ECM2;
using Unity.Cinemachine;
using UnityEngine;

namespace Arcatech.Items
{
    public partial class SuitDamageComponent
    {
        [Serializable]
        private class Reaction
        {
            public AnimationClip clip;
            [Range(0, 1)] public float destructionTime = 0.3f;
            [Range(0.05f, 1)] public float timeScale = 0.5f;
            public bool changeCamera = true;
            public CinemachineCamera camera;
            [Tooltip("X — доля анимации падения, Y — позиция на сплайне от 0 до 1.")]
            public AnimationCurve cameraMovement = new(
                new Keyframe(0f, 0f),
                new Keyframe(0.1f, 0f),
                new Keyframe(0.3f, 0.2f, 1.65f, 1.65f),
                new Keyframe(0.65f, 0.9f, 1.2f, 1.2f),
                new Keyframe(0.8f, 1f),
                new Keyframe(1f, 1f));
        }

        [Header("Armor reactions")]
        [SerializeField] private SerializedStateTransition toSuitDamageInterrupt;
        private SerializedUnitState ReactionState => toSuitDamageInterrupt.nextState;
        [SerializeField] private AnimationClip baseReactionClip;
        [SerializeField] private Reaction damagedReaction = new();
        [SerializeField] private Reaction destroyedReaction = new();

        private StateMachineContext _context;
        private StateTransition _transition;
        // Inspector serialization can materialize an empty inline Reaction. Only damage queues a stage.
        [NonSerialized] private SuitDamageStage _reactionStage;
        private Reaction CurrentReaction => _reactionStage switch
        {
            SuitDamageStage.Damaged => damagedReaction,
            SuitDamageStage.Destroyed => destroyedReaction,
            _ => null
        };
        private AnimatorClipOverrides _clips;
        private bool _playing;
        private bool _released;
        private HitstopPlayer _time;
        private GameInterfaceManager _reactionUI;
        private InteractionCollisionIgnore _reactionCollisions;
        private UnitState _recoveryState;
        public bool IsArmorReactionActive => _playing || _recoveryState != null;
        private CinemachineBrain _brain;
        private CinemachineCamera _camera;
        private CinemachineSplineDolly _dolly;
        private float _initialDollyPosition;
        private int _overrideId = -1;

        public void Attach(IStateAugmentorReceiver machine)
        {
            _context = machine.Context;
            _context.SuitDamageInterruptQueued = false;
            if (!toSuitDamageInterrupt || !ReactionState) return;
            var conditions = toSuitDamageInterrupt.conditions;
            if (conditions == null || !Array.Exists(conditions, c => c && c is SuitDamageInterruptCondition))
            {
                Debug.LogError("Suit damage transition requires SuitDamageInterruptCondition.", this);
                return;
            }
            _transition = toSuitDamageInterrupt.Build();
            machine.AddTransition(_transition);
        }

        public void Detach(IStateAugmentorReceiver machine)
        {
            FinishReaction();
            if (_transition != null) machine.RemoveTransition(_transition);
            _transition = null;
            _context = null;
        }

        private void QueueReaction()
        {
            if (_playing)
            {
                if (_released) _visuals?.BreakTo(Stage);
                return;
            }
            var reaction = Stage == SuitDamageStage.Destroyed ? destroyedReaction : damagedReaction;
            var animator = _context?.Animator;
            if (!isActiveAndEnabled || _transition == null || !animator || !animator.isActiveAndEnabled ||
                !baseReactionClip || !reaction.clip || !SuitDamageInterruptCondition.CanReact(_context) ||
                !animator.HasState(ReactionState.animatorLayer, Animator.StringToHash(ReactionState.animatorStateName)))
            {
                FinishReaction();
                _visuals?.BreakTo(Stage);
                return;
            }

            _reactionStage = Stage;
            TryArmTransition();
        }

        private void TryArmTransition()
        {
            var animator = _context.Animator;
            int layer = ReactionState.animatorLayer;
            // HasCompleted reads the outgoing state's time until the crossfade to idle is over.
            // Replacing its clip now would also change the last frames of the previous reaction.
            if (animator.IsInTransition(layer) && animator.GetCurrentAnimatorStateInfo(layer).shortNameHash ==
                Animator.StringToHash(ReactionState.animatorStateName)) return;

            _clips = AnimatorClipOverrides.For(animator);
            _clips.SetClip(baseReactionClip, CurrentReaction.clip);
            _clips.Apply();
            _context.SuitDamageInterruptQueued = true;
        }

        public void OnStateEntered(UnitState state, StateMachineContext context)
        {
            if (_recoveryState != null && state != _recoveryState) ReleaseReactionLocks();
            if (CurrentReaction == null) return;
            if (state != _transition.NextState)
            {
                // A higher-priority transition (death or stun) won this frame.
                FinishReaction();
                return;
            }

            _context.SuitDamageInterruptQueued = false;
            context.InterruptQueued = false;
            _playing = true;
            if (TryGetComponent<PlayerComponent>(out _))
            {
                if (TryGetComponent<CharacterMovement>(out _))
                {
                    if (!TryGetComponent(out _reactionCollisions))
                        _reactionCollisions = gameObject.AddComponent<InteractionCollisionIgnore>();
                    _reactionCollisions.BeginIgnoringEntities();
                }
                _reactionUI = GameInterfaceManager.TryGetInstance() ?? FindAnyObjectByType<GameInterfaceManager>();
                if (_reactionUI) _reactionUI.SetArmorReactionActive(true);
            }
            if (CurrentReaction.timeScale < 1)
            {
                _time = HitstopPlayer.Instance;
                _time.BeginSlowMotion(this, CurrentReaction.timeScale);
            }
            if (CurrentReaction.changeCamera) StartShot();
        }

        public void OnStateExited(UnitState state, StateMachineContext context)
        {
            if (_playing && state == _transition.NextState)
            {
                // The fall has one local transition to recovery. Global interrupts skip it.
                _recoveryState = state.Transitions is { Length: 1 } ? state.Transitions[0].NextState : null;
                FinishReaction(keepLocks: _recoveryState != null);
            }
            else if (_recoveryState != null && state == _recoveryState) ReleaseReactionLocks();
        }

        private void ReleaseReactionLocks()
        {
            if (_reactionCollisions) _reactionCollisions.EndIgnoringEntities();
            _reactionCollisions = null;
            if (_reactionUI) _reactionUI.SetArmorReactionActive(false);
            _reactionUI = null;
            _recoveryState = null;
        }

        private void LateUpdate()
        {
            if (_recoveryState != null && (_context?.CurrentState != _recoveryState ||
                !_context.Animator || !_context.Animator.isActiveAndEnabled)) ReleaseReactionLocks();
            if (CurrentReaction == null) return;
            if (!_context.Animator || !_context.Animator.isActiveAndEnabled)
            {
                FinishReaction();
                return;
            }
            if (!_playing)
            {
                if (!SuitDamageInterruptCondition.CanReact(_context)) FinishReaction();
                else if (!_context.SuitDamageInterruptQueued) TryArmTransition();
                return;
            }
            var animator = _context.Animator;
            int layer = ReactionState.animatorLayer;
            var info = animator.GetCurrentAnimatorStateInfo(layer);
            int hash = Animator.StringToHash(ReactionState.animatorStateName);
            if (info.shortNameHash != hash && animator.IsInTransition(layer))
                info = animator.GetNextAnimatorStateInfo(layer);
            // Recover if an external animation replaces the clip without an FSM exit.
            if (info.shortNameHash != hash)
            {
                FinishReaction();
                return;
            }
            float progress = info.normalizedTime;
            if (!_released && progress >= CurrentReaction.destructionTime)
            {
                _released = true;
                _visuals?.BreakTo(Stage);
            }
            if (_brain && _camera)
            {
                UpdateDolly(progress);
                float weight = Mathf.SmoothStep(0, 1, Mathf.Min(progress / 0.12f, (1 - progress) / 0.18f));
                _overrideId = _brain.SetCameraOverride(_overrideId, 100, null, _camera, weight, Time.unscaledDeltaTime);
            }
        }

        private void StartShot()
        {
            if (!CurrentReaction.camera || CinemachineBrain.ActiveBrainCount == 0) return;
            _brain = CinemachineBrain.GetActiveBrain(0);
            _camera = CurrentReaction.camera;
            if (_camera.TryGetComponent<CinemachineSplineDolly>(out var dolly) &&
                dolly.enabled && dolly.Spline && !dolly.AutomaticDolly.Enabled &&
                dolly.PositionUnits == UnityEngine.Splines.PathIndexUnit.Normalized)
            {
                _dolly = dolly;
                _initialDollyPosition = dolly.CameraPosition;
                UpdateDolly(0f);
            }
            _camera.gameObject.SetActive(true);
        }

        private void UpdateDolly(float progress)
        {
            if (!_dolly) return;
            var curve = CurrentReaction.cameraMovement;
            float t = Mathf.Clamp01(progress);
            _dolly.CameraPosition = curve != null && curve.length > 0
                ? Mathf.Clamp01(curve.Evaluate(t)) : t;
        }

        private void OnDisable() => FinishReaction();

        private void FinishReaction(bool keepLocks = false)
        {
            if (!keepLocks) ReleaseReactionLocks();
            if (CurrentReaction == null) return;
            _context.SuitDamageInterruptQueued = false;
            _playing = false;
            _reactionStage = SuitDamageStage.Intact;
            if (_brain && _overrideId >= 0) _brain.ReleaseCameraOverride(_overrideId);
            _overrideId = -1;
            if (_camera) _camera.gameObject.SetActive(false);
            if (_dolly) _dolly.CameraPosition = _initialDollyPosition;
            _dolly = null;
            _camera = null;
            _brain = null;
            if (_time) _time.EndSlowMotion(this);
            _time = null;
            if (_clips)
            {
                _clips.SetClip(baseReactionClip, null);
                _clips.Apply();
                _clips = null;
            }
            if (!_released) _visuals?.BreakTo(Stage);
            _released = false;
        }
    }
}
