using System;
using System.Collections.Generic;
using System.Linq;
using Arcatech.Actions;
using UnityEngine;

namespace Arcatech.Units
{
    public class UnitState
    {
        public override string ToString() => StateName;
        public string StateName { get; }
        internal bool SkipAnimation { get; set; }
        internal int AnimationCycles { get; set; }
        private readonly StopwatchTimer _stateTimer;
        public bool AllowsAiming { get; }
        public bool AllowsMovement { get; }
        public bool Invulnerable { get; }
        public bool IsRootMotionState { get; }
        public StateTransition[] Transitions { get; private set; }
        private ActionResult[] OnEnterState { get; }
        private ActionResult[] OnExitState { get; }
        private SerializedStateTransitionCondition[] exitConditions;
        
        readonly NormalizedActionBlock[] _normalizedActionSchedule;
        int _nextActionIndex;
        public int AnimatorLayer => _animatorLayer;
        
        private readonly int _animatorHash;
        private readonly int _animatorLayer;
        
        readonly float _crossfadeTime;
        private readonly float _finishedTime;

        /// <summary>
        /// until this time is reached, state will not exit (no transition is valid)
        /// </summary>
        private readonly float _minNormalizedTimeInState;
        public float TimeInState => _stateTimer.GetTime;
        
        public UnitState(
            string name,
            int animatorHash = 0,
            float crossfadeTime = 0.1f,
            float minNormalizedTime = 0f,
            float finishedTime = 1f,
            SerializedStateTransitionCondition[] exitConditions = null,
            int animatorLayer = 0,
            bool allowsMove = true,
            bool allowsAim = true,
            bool invulnerable = false,
            bool isRootMotionState = false,
            StateTransition[] transitions = null,
            SerializedActionResult[] onEnter = null,
            SerializedActionResult[] onExit = null,
            Dictionary <float,SerializedActionResult[]> onNormalizedTime = null)
        {
            StateName = name;
            _animatorHash = animatorHash;
            _crossfadeTime = crossfadeTime;
            _animatorLayer = animatorLayer;
            IsRootMotionState = isRootMotionState;
            if (isRootMotionState)
            {
                AllowsMovement = false;
                AllowsAiming = false;
            }
            else
            {
                AllowsMovement = allowsMove;
                AllowsAiming = allowsAim;
            }
            Invulnerable = invulnerable;
            Transitions = transitions ?? Array.Empty<StateTransition>();
            
            OnEnterState = onEnter?.Length > 0
                ? onEnter.Select(a => a.Deserialize()).ToArray()
                : Array.Empty<ActionResult>();
            
            OnExitState = onExit?.Length > 0
                ? onExit.Select(a => a.Deserialize()).ToArray()
                : Array.Empty<ActionResult>();
            this.exitConditions = exitConditions ?? Array.Empty<SerializedStateTransitionCondition>();
            _minNormalizedTimeInState = minNormalizedTime;

            if (onNormalizedTime != null && onNormalizedTime.Count > 0)
            {
                // sort by time, clamp, then build
                _normalizedActionSchedule = onNormalizedTime
                    .OrderBy(kv => kv.Key)
                    .Select(kv => new NormalizedActionBlock(
                        Mathf.Clamp01(kv.Key),
                        kv.Value?.Select(v => v.Deserialize()).ToArray() ?? Array.Empty<ActionResult>()))
                    .ToArray();
            }
            else
            {
                _normalizedActionSchedule = Array.Empty<NormalizedActionBlock>();
            }
            _stateTimer = new StopwatchTimer();
            _finishedTime = finishedTime;
        }

        internal void InternalSetTransitions(StateTransition[] transitions)
        {
            Transitions = transitions ?? Array.Empty<StateTransition>();
        }

        public void EnterState(StateMachineContext context, Animator animator)
        {
            _stateTimer.Reset();
            _stateTimer.Start();
            _nextActionIndex = 0;

            foreach (var mover in context.Movers)
            {
                mover.CanMove = AllowsMovement;
                mover.UseRootMotion = IsRootMotionState;
            }

            foreach (var aimer in context.Aimers)
                aimer.CanAim = AllowsAiming;

            foreach (var invulnerable in context.Invulnerables)
                invulnerable.Invulnerable = Invulnerable;

            if (!SkipAnimation && animator != null && _animatorHash != 0)
            {
                if (!animator.HasState(_animatorLayer, _animatorHash))
                {
                    Debug.LogWarning(
                        $"[{StateName}] Animator '{animator.runtimeAnimatorController.name}' " +
                        $"has no state hash {_animatorHash} on layer {_animatorLayer}.");
                }
                else
                {
                    animator.CrossFadeInFixedTime(
                        _animatorHash,
                        _crossfadeTime,
                        _animatorLayer);
                }
            }

            foreach (var action in OnEnterState)
            {
                action?.ProduceResult(
                    context.Owner,
                    null,
                    context.Spawn.position,
                    context.Spawn.rotation);
            }
            // У мгновенного состояния может не быть ни одного Update до выхода.
            if (SkipAnimation) UpdateState(context, animator, 0f);
        }

        public void UpdateState(StateMachineContext context, Animator animator,float delta)
        {
            _stateTimer?.Tick(delta);
            if (_normalizedActionSchedule.Length == 0) return;
            if (!TryGetAnimatorProgress(animator, out var normalized)) return;

            while (_nextActionIndex < _normalizedActionSchedule.Length &&
                   normalized >= _normalizedActionSchedule[_nextActionIndex].Time)
            {
                var actions = _normalizedActionSchedule[_nextActionIndex].Actions;
                if (context == null) return;
                if (actions == null || actions.Length == 0)
                {
                    _nextActionIndex++;
                    continue;
                }

                var owner = context.Owner;
                var pos = context.Spawn.position;
                var rot = context.Spawn.rotation;

                foreach (var action in actions)
                    action?.ProduceResult(owner, null, pos, rot);
                
                _nextActionIndex++;
            }
            
        }


        public void ExitState(StateMachineContext context, Animator animator)
        {
            _stateTimer.Stop();

            foreach (var action in OnExitState)
            {
                action?.ProduceResult(
                    context.Owner,
                    null,
                    context.Spawn.position,
                    context.Spawn.rotation);
            }
        }
        /// <summary>
        /// Returns true ONLY if this is a non-looping clip that has played to its end.
        /// Looping states (run, idle, etc.) never "finish" on their own.
        /// </summary>
        public bool HasCompleted(StateMachineContext context)
        {
            if (SkipAnimation) return true;
            if (_animatorHash == 0) return false;
            if (context.Animator == null) return false;

            var layer = _animatorLayer;

            // Use the state info that actually matches our hash.
            AnimatorStateInfo info;
            if (context.Animator.GetCurrentAnimatorStateInfo(layer).shortNameHash == _animatorHash)
            {
                info = context.Animator.GetCurrentAnimatorStateInfo(layer);
            }
            else if (context.Animator.IsInTransition(layer) &&
                     context.Animator.GetNextAnimatorStateInfo(layer).shortNameHash == _animatorHash)
            {
                info = context.Animator.GetNextAnimatorStateInfo(layer);
            }
            else
            {
                // Animator isn't on our clip -> we can't claim it finished.
                return false;
            }

            // Looping clips only finish when the exit condition is satisfied (e.g. locomotion)
            if (info.loop)
            {
                foreach (var cond in exitConditions)
                {
                    if (!cond.CanTransition(context)) return false;
                }
            }

            // Non-looping clip: finished once it reaches the end.
            return info.normalizedTime >= (AnimationCycles > 0 ? AnimationCycles : _finishedTime);
        }

        public bool CanExitState(StateMachineContext ctx)
        {
            if (_minNormalizedTimeInState <= 0f) return true;
            if (TryGetAnimatorProgress(ctx.Animator, out float normalized))
                return normalized >= _minNormalizedTimeInState;

            // Fallback: real time since enter so we don't get stuck forever.
            return _stateTimer.GetTime >= (_minNormalizedTimeInState * 0.1f);
        }
        public bool TransitionMinTimeInStateSatisfied(Animator animator, float timeNormalized)
        {
            timeNormalized = Mathf.Clamp01(timeNormalized);
            if (timeNormalized <= 0f) return true;

            if (TryGetAnimatorProgress(animator, out float normalized))
                return normalized >= timeNormalized;

            // Animator hasn’t entered this state yet, so don’t allow transitions that require time.
            return false;
        }
        
        private bool TryGetAnimatorProgress(Animator animator, out float normalized)
        {
            if (SkipAnimation)
            {
                normalized = 1f;
                return true;
            }
            normalized = 0f;
            if (animator == null) return false;

            var layer = _animatorLayer;

            // If we're in the intended state, use current info.
            var current = animator.GetCurrentAnimatorStateInfo(layer);
            if (current.shortNameHash == _animatorHash)
            {
                normalized = current.loop ? current.normalizedTime % 1f : current.normalizedTime;
                return true;
            }

            // If we're blending toward it, use next info.
            if (animator.IsInTransition(layer))
            {
                var next = animator.GetNextAnimatorStateInfo(layer);
                if (next.shortNameHash == _animatorHash)
                {
                    normalized = next.loop ? next.normalizedTime % 1f : next.normalizedTime;
                    return true;
                }
            }
            return false; // Animator isn’t on our clip yet.
        }

        readonly struct NormalizedActionBlock
        {
            public readonly float Time;
            public readonly ActionResult[] Actions;

            public NormalizedActionBlock(float time, ActionResult[] actions)
            {
                Time = time;
                Actions = actions;
            }
        }
    }
}
