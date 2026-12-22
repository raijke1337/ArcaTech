using System;
using UnityEngine;

namespace Arcatech.Units.Control
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EntityStateMachineComponent), typeof(EntityInventoryDrawerComponent))]
    public sealed class PlayerCombatStateComponent : MonoBehaviour, IUnitCommandPerformer,
        IKillableComponent, IStateAugmentor
    {
        [SerializeField, Min(0)] private float combatTimeout = 30f;
        [SerializeField, Range(0f, 1f)] private float releaseTime = 0.6f;
        [SerializeField] private DrawItemsStrategy sheathedStrategy;

        public bool IsInCombat { get; private set; }
        public event Action<bool> CombatStateChanged;

        private EntityStateMachineComponent _machine;
        private EntityInventoryDrawerComponent _drawer;
        private StateTransition _sheathe;
        private float _remaining;
        private bool _pending;
        private const string StateName = "SheatheWeapon";
        private static readonly int StateHash = Animator.StringToHash(StateName);

        private void Awake()
        {
            _machine = GetComponent<EntityStateMachineComponent>();
            _drawer = GetComponent<EntityInventoryDrawerComponent>();
            var state = new UnitState(StateName, StateHash, allowsAim: false);
            _sheathe = new StateTransition(state, null, 0f, null, 0, false);
        }

        public void PrepareCommand(UnitCommand command) { }

        public void DoUnitCommand(UnitCommand command, bool wasSuccessful)
        {
            if (!wasSuccessful || command.Type is not (UnitActionType.Melee or UnitActionType.Ranged
                or UnitActionType.MeleeSkill or UnitActionType.RangedSkill)) return;

            _pending = false;
            _remaining = combatTimeout;
            SetCombat(true);
        }

        private void SetCombat(bool active)
        {
            if (IsInCombat == active) return;
            IsInCombat = active;
            CombatStateChanged?.Invoke(active);
        }

        public void SetKilled(IKillerComponent component, bool value) => ResetCombat();

        private void OnDisable() => ResetCombat();

        private void ResetCombat()
        {
            _pending = false;
            SetCombat(false);
        }

        public void Attach(IStateAugmentorReceiver machine) { }
        public void Detach(IStateAugmentorReceiver machine) { }
        public void OnStateEntered(UnitState state, StateMachineContext context) { }

        public void OnStateExited(UnitState state, StateMachineContext context)
        {
            // Fallback to idle can run before LateUpdate on the last frame of the clip.
            if (state == _sheathe.NextState && _pending && state.HasCompleted(context))
                ReleaseWeapon();
        }

        private void ReleaseWeapon()
        {
            _pending = false;
            if (_drawer.HeldStance != null)
                _drawer.OverrideDrawStrategy(sheathedStrategy);
        }

        private void LateUpdate()
        {
            if (!_machine.isActiveAndEnabled || _machine.Paused || Time.deltaTime <= 0f) return;
            if (IsInCombat)
            {
                _remaining -= Time.deltaTime;
                if (_remaining > 0f) return;
                _pending = _drawer.HeldStance != null;
                SetCombat(false);
            }

            if (!_pending) return;
            if (_drawer.HeldStance == null)
            {
                _pending = false;
                return;
            }

            var animator = _machine.Animator;
            if (_machine.CurrentUnitState == _sheathe.NextState)
            {
                if (!_sheathe.NextState.TransitionMinTimeInStateSatisfied(animator, releaseTime)) return;
                ReleaseWeapon();
                return;
            }

            var context = _machine.Context;
            if (context == null || context.CurrentState != context.DefaultState ||
                context.PrimaryMover is { IsGrounded: false }) return;

            if (!animator || !animator.HasState(0, StateHash))
            {
                _pending = false;
                Debug.LogWarning($"[{name}] Missing animator state {StateName}", this);
                return;
            }
            _machine.TryTransitionFromDefault(_sheathe);
        }
    }
}
