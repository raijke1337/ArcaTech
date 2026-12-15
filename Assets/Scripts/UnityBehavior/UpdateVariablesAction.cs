using System;
using Arcatech.Items;
using Arcatech.Stats;
using Arcatech.Units;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;
using Action = Unity.Behavior.Action;

[Serializable, GeneratePropertyBag]
[NodeDescription(name: "Update variables", story: "[Agent] updates variables: [Knockdown] status, [Stamina] value, [ArmorReaction] active", category: "Action/Game/Player", id: "04d470dbebb82ec6cfa8d6b3efeef103")]
public partial class UpdateVariablesAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    [SerializeReference] public BlackboardVariable<bool> Knockdown;
    [SerializeReference] public BlackboardVariable<float> Stamina;
    [SerializeReference] public BlackboardVariable<bool> ArmorReaction;

    private SuitDamageComponent _suit;
    private EntityStatsComponent _stats;
    private EntityStateMachineComponent _stateMachine;
    private StateMachineContext _context;
    
    protected override Status OnStart()
    {
        if (_stateMachine == null || _stats == null) BindAgent();
        if (_stats == null || _stateMachine == null) return Status.Failure;
        _context = _stateMachine.Context;
        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        if (ArmorReaction != null) ArmorReaction.Value = _suit && _suit.IsArmorReactionActive;
        if (_context == null) return Status.Failure;

        Knockdown.Value = _context.StunnedState;
        if (!_stats.TryGetCurrent(ResourceStatType.Stamina, out var value)) return Status.Failure;
        Stamina.Value = value;
        return Status.Success;
    }

    protected override void OnEnd()
    {
    }

    protected override void OnDeserialize()
    {
        base.OnDeserialize();
        BindAgent();
    }

    private void BindAgent()
    {
        if (Agent == null || !Agent.Value) return;
        Agent.Value.TryGetComponent(out _suit);
        Agent.Value.TryGetComponent(out _stats);
        Agent.Value.TryGetComponent(out _stateMachine);
    }
}

