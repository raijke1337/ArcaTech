using System;
using Arcatech.Units;
using Arcatech.Units.Combat;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;

[Serializable, GeneratePropertyBag]
[NodeDescription(
    name: "Coordinated Attack",
    story: "[Agent] holds a [Category] token from [Target] for this attack",
    category: "Flow/Combat",
    id: "4eeaddce948743aaaf3bc3f7dfa4b784")]
public partial class CoordinatedAttackModifier : Modifier
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    [SerializeReference] public BlackboardVariable<Transform> Target;
    [SerializeReference] public BlackboardVariable<AttackTokenCategory> Category = new(AttackTokenCategory.Melee);
    [SerializeReference] public BlackboardVariable<float> Range = new(0f);
    [SerializeReference] public BlackboardVariable<float> MinimumRange = new(0f);
    [SerializeReference] public BlackboardVariable<float> Timeout = new(2f);
    [SerializeReference] public BlackboardVariable<string> RecoveryState;

    private CombatParticipant _participant;
    private CombatCoordinator _coordinator;
    private NPCBehaviorWrapper _wrapper;
    private EntityStateMachineComponent _stateMachine;
    private float _deadline;
    private bool _granted;
    private bool _attacking;
    private bool _completed;
    private bool _previousHold;

    protected override Status OnStart()
    {
        _participant = null;
        _coordinator = null;
        _wrapper = null;
        _granted = _attacking = _completed = false;
        var agent = Agent?.Value;
        var target = Target?.Value;
        if (Child == null || agent == null || target == null || !agent.TryGetComponent(out _wrapper))
            return Status.Failure;

        _participant = CombatParticipant.Of(agent);
        if (!_participant.CanReceiveToken || _wrapper.ImpulseActive || TooClose(target)) return Status.Failure;
        if (Range.Value > 0f && MinimumRange.Value > 0f && !InRange(target)) return Status.Failure;
        _stateMachine = string.IsNullOrEmpty(RecoveryState?.Value)
            ? null
            : agent.GetComponent<EntityStateMachineComponent>();

        _coordinator = CombatCoordinator.FindFor(target);
        if (_coordinator == null) return BeginAttack();
        _participant.Engage(_coordinator);
        _coordinator.RequestToken(_participant, Category.Value, 1);
        _deadline = Time.time + Timeout.Value;
        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        if (_attacking)
        {
            if (Target.Value == null || !_participant.CanReceiveToken ||
                (_granted && (_coordinator == null || !_coordinator.HasToken(_participant, Category.Value))))
                return Status.Failure;
            return AttackStatus(Child.CurrentStatus);
        }

        var target = Target.Value;
        if (target == null || _coordinator == null || !_participant.CanReceiveToken || _wrapper.ImpulseActive || TooClose(target))
            return Status.Failure;

        if (!_coordinator.HasToken(_participant, Category.Value))
            return !_granted && _coordinator.IsRequestPending(_participant) && Time.time < _deadline
                ? Status.Running
                : Status.Failure;

        if (!_granted)
        {
            _granted = true;
            _deadline = Time.time + Timeout.Value;
        }

        if (InRange(target))
        {
            _coordinator.CommitToken(_participant);
            return BeginAttack();
        }

        return Time.time < _deadline ? Status.Running : Status.Failure;
    }

    private bool TooClose(Transform target) =>
        MinimumRange.Value > 0f && Vector3.Distance(_participant.transform.position, target.position) < MinimumRange.Value;

    private bool InRange(Transform target) =>
        Range.Value <= 0f || Vector3.Distance(_participant.transform.position, target.position) <= Range.Value;

    private Status BeginAttack()
    {
        _attacking = true;
        _previousHold = _wrapper.BehaviorHold;
        _wrapper.BehaviorHold = true;
        if (_wrapper.Nav != null && _wrapper.Nav.enabled && _wrapper.Nav.isOnNavMesh)
            _wrapper.Nav.ResetPath();
        return AttackStatus(StartNode(Child));
    }

    private Status AttackStatus(Status status)
    {
        _completed = status == Status.Success;
        if (_completed && _stateMachine != null &&
            (_stateMachine.PendingCommand.Type != UnitActionType.None ||
             _stateMachine.CurrentUnitState?.StateName == RecoveryState.Value))
            return Status.Running;
        return status == Status.Success || status == Status.Failure ? status : Status.Running;
    }

    protected override void OnEnd()
    {
        if (_attacking && _wrapper != null) _wrapper.BehaviorHold = _previousHold;
        if (_coordinator == null || _participant == null) return;
        _coordinator.CancelRequest(_participant);
        if (_coordinator.HasToken(_participant, Category.Value))
            _coordinator.ReleaseToken(_participant, _completed);
    }
}
