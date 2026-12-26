using System;
using System.Collections.Generic;
using Arcatech.Interactions;
using Arcatech.Stats;
using Arcatech.Units.Control;
using Arcatech.Usables.Effects;
using KBCore.Refs;
using UnityEngine;

namespace Arcatech.Units
{
    [RequireComponent(typeof(BaseGameEntityComponent))]
    public partial class EntityStateMachineComponent : ValidatedMonoBehaviour, IPausableComponent, IKillableComponent, IStateAugmentorReceiver,IStunnable
    {
        [SerializeField, Self] BaseGameEntityComponent gameEntity;
        [SerializeField, Child] Animator animator;
        public BaseGameEntityComponent GetMainEntity => gameEntity;
        public StateMachineContext Context => context;
        public UnitState CurrentUnitState => _currentState;
        public Animator Animator => animator;
        public int PendingPerformersCount => _pendingPerformers.Count;
        public IReadOnlyList<IStateAugmentor> ActiveAugmentors => _activeAugmentors;
        [Space, Header("States")] 
        [SerializeField] SerializedUnitState defaultState;

        private UnitState _defaultState;
        [SerializeField] public bool verboseDebugs = false;

        [SerializeField] StateMachineContext context;
        UnitState _currentState;

        readonly List<StateTransition> _addedTransitions = new();
        readonly List<(StateTransition tr, bool local)> _candidates = new();

        // --- command context -------------------------------------------------
        readonly List<IUnitCommandPerformer> _pendingPerformers = new();

        UnitCommand _pendingCommand = UnitCommand.None;

        bool HasPendingCommand =>
            _pendingCommand.Type != UnitActionType.None;
        public UnitCommand PendingCommand =>
            _pendingCommand;

        public UnitActionType PendingActionType =>
            _pendingCommand.Type;
        
        [Space, Header("Command buffering")]
        [SerializeField, Tooltip("Max seconds a command may stay buffered before it is auto-cancelled. <= 0 disables the timeout.")]
        float _commandBufferTimeout = 0.5f;
        float _pendingCommandStamp = -1f;
        // ----- augmentor system ------------------------------------------------------

        List<IStateAugmentor> _activeAugmentors = new();
        private bool _killed;

        public void RegisterAugmentor(IStateAugmentor augmentor)
        {
            if (augmentor == null || _activeAugmentors.Contains(augmentor))
            {
              //  Debug.Log($"tried to register {augmentor} and failed");
                return;
            }
            
            _activeAugmentors.Add(augmentor);
            augmentor.Attach(this);
            if (GetMainEntity.ShowingDebugs) Debug.Log($"Register {augmentor}");
        }

        public void UnregisterAugmentor(IStateAugmentor augmentor)
        {
            if (augmentor == null || !_activeAugmentors.Contains(augmentor)) return;
            augmentor.Detach(this);
            _activeAugmentors.Remove(augmentor);
            
            if (GetMainEntity.ShowingDebugs) Debug.Log($"Deregister {augmentor}");
        }
        
        // --------------------------------------
        
        
        void Start()
        {

            context = new StateMachineContext
            {
                Spawn = gameEntity.transform,
                Owner = gameEntity,
                CurrentState = null,
                Animator = animator,
                PendingCommand = UnitCommand.None
            };

            _defaultState = defaultState.Build();
            context.DefaultState = _defaultState;
            _currentState = _defaultState;
            context.CurrentState = _currentState;
            context.Owner = gameEntity;
            context.Aimers = GetComponentsInChildren<IAim>();
            context.Movers = GetComponentsInChildren<IMove>();
            context.RootMover = gameEntity.GetComponent<IMove>();
            context.Invulnerables = GetComponentsInChildren<IInvulnerability>();
            context.Stats = GetComponentInChildren<EntityStatsComponent>();
            context.Interactor = GetComponentInChildren<IInteractor>();
            
            var aug = GetComponentsInChildren<IStateAugmentor>();
            foreach (var a in aug)
            {
                RegisterAugmentor(a);
            }
            
            _currentState.EnterState(context, animator);
        }
        
        
        const int kMaxChain = 8;
        void Update()
        {
            if (Paused) return;

            _currentState?.UpdateState(context, animator, Time.deltaTime);

            if (_killed) return;
            
            int safety = 0;
            while (safety++ < kMaxChain)
            {
                if (!TransitionsInUpdate()) break;
            }
            TickCommandTimeout();

            // No valid transition was found this frame.
            // If the current state has finished, fall back to the default state.
            TryFallbackToDefault();
        }
        void TryFallbackToDefault()
        {
            if (Paused || _killed) return;
            if (_currentState == null || _defaultState == null) return;
            if (ReferenceEquals(_currentState, _defaultState)) return;

            // НЕ сбрасываемся, если есть забуференная команда — пусть она отработает.
           // if (HasPendingCommand) return;

            if (!_currentState.HasCompleted(context)) return;
            if (PickBestTransition(out _) != null) return;

            ResetToDefaultState();
        }
        void ResetToDefaultState()
        {
            if (verboseDebugs && GetMainEntity != null && GetMainEntity.ShowingDebugs)
                Debug.Log($"[{name}] No valid transition & state {context.CurrentState} finished -> reset to default '{_defaultState.StateName}'.");

            // Mirror the exit/enter flow used by CommitTransition so augmentors stay in sync.
            _currentState?.ExitState(context, animator);

            foreach (var aug in _activeAugmentors.ToArray())
                aug.OnStateExited(_currentState, context);

            _currentState = _defaultState;
            context.CurrentState = _currentState;
            _currentState.EnterState(context, animator);

            foreach (var aug in _activeAugmentors.ToArray())
                aug.OnStateEntered(_currentState, context);

            // IMPORTANT: a fallback to default is NOT a command rejection.
            // Keep any buffered command alive so it can be re-evaluated from the
            // default state next frame, instead of completing it as failure.
            if (!HasPendingCommand)
                context.ClearCommand();
            // else: leave the command buffered. Do NOT call CompletePendingCommand(false).
        }
        void TickCommandTimeout()
        {
            if (!HasPendingCommand)
                return;

            if (_commandBufferTimeout <= 0f)
                return;

            if (_pendingCommandStamp < 0f)
                return;

            if (Time.time - _pendingCommandStamp <
                _commandBufferTimeout)
            {
                return;
            }

            if (verboseDebugs &&
                GetMainEntity != null &&
                GetMainEntity.ShowingDebugs)
            {
                Debug.Log(
                    $"[{name}] Command '{_pendingCommand.Type}' " +
                    $"timed out after {_commandBufferTimeout:0.##}s " +
                    "-> cancelled.");
            }

            CompletePendingCommand(false);
        }

        bool TransitionsInUpdate()
        {
            if (Paused || _killed) return false;

            var chosen = PickBestTransition(out _);
            if (chosen == null || chosen.NextState == null) return false;

            CommitTransition(chosen);
            return true;
        }

        // ---------------------------------------------------------------------
        // command entry point
        // ---------------------------------------------------------------------
        public bool TryCommandTransition(
            UnitCommand command,
            IEnumerable<IUnitCommandPerformer> commandPerformers)
        {
            LastCommandRejectReason =
                CommandRejectReason.None;

            if (Paused ||
                _killed ||
                context.StunnedState)
            {
                LastCommandRejectReason =
                    CommandRejectReason.IncapacitatedState;

                return false;
            }

            CacheCommandContext(
                command,
                commandPerformers);

            context.SetCommand(command);

            bool committed =
                ValidateCommandTransition();

            if (!committed &&
                LastCommandRejectReason ==
                CommandRejectReason.None)
            {
                LastCommandRejectReason =
                    CommandRejectReason.NoValidTransitionYet;
            }

            return committed;
        }

        void CacheCommandContext(
            UnitCommand command,
            IEnumerable<IUnitCommandPerformer> performers)
        {
            // Если уже была другая забуференная команда,
            // она считается отклоненной.
            if (HasPendingCommand)
                CompletePendingCommand(false);

            _pendingCommand = command;

            _pendingPerformers.Clear();

            if (performers != null)
            {
                foreach (IUnitCommandPerformer performer in performers)
                {
                    if (performer == null)
                        continue;

                    if (!_pendingPerformers.Contains(performer))
                        _pendingPerformers.Add(performer);
                }
            }

            _pendingCommandStamp = Time.time;
        }

        void CompletePendingCommand(bool success)
        {
            if (!HasPendingCommand)
                return;

            UnitCommand completedCommand =
                _pendingCommand;

            foreach (IUnitCommandPerformer performer
                     in _pendingPerformers)
            {
                performer?.DoUnitCommand(
                    completedCommand,
                    success);
            }

            _pendingPerformers.Clear();

            _pendingCommand = UnitCommand.None;
            _pendingCommandStamp = -1f;

            context.ClearCommand();
        }

        bool ValidateCommandTransition()
        {
            if (_currentState == null)
            {
                LastCommandRejectReason =
                    CommandRejectReason.NoCurrentState;

                CompletePendingCommand(false);
                return false;
            }

            StateTransition chosen =
                PickBestTransition(out _);

            if (chosen == null)
            {
                LastCommandRejectReason =
                    CommandRejectReason.NoValidTransitionYet;

                return false;
            }

            CommitTransition(chosen);
            return true;
        }

        // A background action must never consume a buffered command.
        internal bool TryTransitionFromDefault(StateTransition transition)
        {
            if (Paused || _killed || HasPendingCommand || _currentState == null ||
                _currentState != _defaultState || context.HasPendingCommand ||
                context.StunnedState || context.InInteraction || context.DeadState ||
                !CanTakeTransition(transition, _currentState.CanExitState(context))) return false;

            CommitTransition(transition);
            return true;
        }

        void CommitTransition(StateTransition transition)
        {
            if (transition == null ||
                transition.NextState == null)
            {
                return;
            }

            bool consumesPending =
                HasPendingCommand &&
                context.HasPendingCommand;

            UnitCommand command =
                _pendingCommand;

            _currentState?.ExitState(
                context,
                animator);

            foreach (IStateAugmentor augmentor
                     in _activeAugmentors.ToArray())
            {
                augmentor.OnStateExited(
                    _currentState,
                    context);
            }

            if (consumesPending)
            {
                foreach (IUnitCommandPerformer performer
                         in _pendingPerformers)
                {
                    performer?.PrepareCommand(command);
                }
            }

            ProduceTransitionResults(transition);

            _currentState =
                transition.NextState;

            context.CurrentState =
                _currentState;

            _currentState.EnterState(
                context,
                animator);

            foreach (IStateAugmentor augmentor
                     in _activeAugmentors.ToArray())
            {
                augmentor.OnStateEntered(
                    _currentState,
                    context);
            }

            if (consumesPending)
            {
                CompletePendingCommand(true);
            }
            else
            {
                context.ClearCommand();
            }
            // Use должен успеть запустить предмет, пока Starting ещё является текущим состоянием.
            if (_currentState.SkipAnimation) TryFallbackToDefault();
        }
        void ProduceTransitionResults(StateTransition tr)
        {
            if (tr?.OnTransition == null) return;

            foreach (var a in tr.OnTransition)
                a?.ProduceResult(context.Owner, null, context.Spawn.position, context.Spawn.rotation);
        }

        // ---------------------------------------------------------------------
        // external helpers
        // ---------------------------------------------------------------------

        public void AddTransition(StateTransition transition)
        {
            if (transition == null || _addedTransitions.Contains(transition)) return;
            _addedTransitions.Add(transition);
        }

        public void RemoveTransition(StateTransition transition)
        {
            if (transition == null) return;
            _addedTransitions.Remove(transition);
        }

        internal bool CanStartUsableTransition(StateTransition transition, UnitCommand command)
        {
            if (Paused || _killed || context == null || context.StunnedState || _currentState == null ||
                transition == null || !_addedTransitions.Contains(transition) ||
                transition.NextState.StateName == _currentState.StateName)
                return false;

            var previous = context.PendingCommand;
            context.SetCommand(command);
            try
            {
                return CanTakeTransition(transition, _currentState.CanExitState(context));
            }
            finally
            {
                context.SetCommand(previous);
            }
        }

        private bool CanTakeTransition(StateTransition transition, bool canExit) =>
            transition.CanTransition(context) &&
            (canExit || transition.CanOverrideMinimumStateTime) &&
            _currentState.TransitionMinTimeInStateSatisfied(animator, transition.ExitNormalizedTime);
        

        // ---------------------------------------------------------------------
        // candidate / picker
        // ---------------------------------------------------------------------
        void RefreshCandidates()
        {
            _candidates.Clear();
            if (_currentState == null) return;

            bool canExit = _currentState.CanExitState(context);

            foreach (var t in _currentState.Transitions ?? Array.Empty<StateTransition>())
            {
                if (t == null || t.NextState == null) continue;
                if (!CanTakeTransition(t, canExit)) continue;
                _candidates.Add((t, true));
            }

            foreach (var g in _addedTransitions)
            {
                if (g == null || g.NextState == null) continue;
                // Skip transitions that lead into the state we're already in.
                if (g.NextState.StateName == _currentState.StateName) continue;
                if (!CanTakeTransition(g, canExit)) continue;
                _candidates.Add((g, false));
            }
#if UNITY_EDITOR
            foreach (var c in _candidates)
            {
                _debugCandidates.Insert(0, new CandidateInfo
                {
                    Source = "Local",
                    NextState = c.tr.NextState.StateName,
                    Priority = c.tr.TransitionPriority,
                    ExitNormalizedTime = c.tr.ExitNormalizedTime,
                    OverrideMinTime = c.tr.CanOverrideMinimumStateTime,
                    CanTransition = true
                });
            }
            if (_debugCandidates.Count > 8)
                _debugCandidates.RemoveAt(_debugCandidates.Count - 1);
            #endif
        }

        StateTransition PickBestTransition(out bool wasLocal)
        {
            wasLocal = false;
            RefreshCandidates();
            StateTransition bestTransition = null;
            int bestPriority = int.MinValue;
            bool bestIsLocal = false;

            for (int i = 0; i < _candidates.Count; i++)
            {
                var candidate = _candidates[i];
                int priority = candidate.tr.TransitionPriority;

                // Higher priority wins; global transitions win ties, matching the
                // previous OrderBy/ThenBy ordering while preserving list order otherwise.
                if (bestTransition != null &&
                    (priority < bestPriority ||
                     (priority == bestPriority && (candidate.local || !bestIsLocal))))
                {
                    continue;
                }

                bestTransition = candidate.tr;
                bestPriority = priority;
                bestIsLocal = candidate.local;
            }

            wasLocal = bestTransition != null && bestIsLocal;
            return bestTransition;
        }

        // ---------------------------------------------------------------------
        public bool Paused
        {
            get => _paused;
            set
            {
                if (_paused && !value && HasPendingCommand)
                {
                    // Resuming: don't count paused time against the command.
                    _pendingCommandStamp = Time.time;
                }
                _paused = value;
            }
        }
        bool _paused;
 
        
        public void SetKilled(
            IKillerComponent component,
            bool value)
        {
            _killed = value;

            if (value)
            {
                if (HasPendingCommand) CompletePendingCommand(false);
                _pendingCommand = UnitCommand.None;
                context.ClearCommand();
            }
            else
            {
                Start();
            }

        }

        public bool Stunned
        {
            get => context.StunnedState;
            set => context.StunnedState = value;
        }
    }
}
