using System;
using Arcatech.Units;
using Unity.Behavior;
using UnityEngine;
using Action = Unity.Behavior.Action;
using Unity.Properties;

[Serializable, GeneratePropertyBag]
[NodeDescription(name: "Read Enemy Combat Config", story: "[Agent] loads combat settings", category: "Action/Combat", id: "988f27fc0e62e37947b1ab6d2475505b")]
public partial class ReadVariablesAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    [SerializeReference] public BlackboardVariable<NPCBehaviorWrapper> Wrapper;
    [SerializeReference] public BlackboardVariable<float> MeleeRange;
    [SerializeReference] public BlackboardVariable<float> RangedRange;
    [SerializeReference] public BlackboardVariable<float> BehaviorUpdateInterval;
    [SerializeReference] public BlackboardVariable<float> RotateSpeed;

    protected override Status OnStart()
    {
        var agent = Agent?.Value;
        if (agent == null || !agent.TryGetComponent<NPCBehaviorWrapper>(out var wrapper))
            return Status.Failure;

        var config = wrapper.Config;
        if (config == null) return Status.Failure;

        if (Wrapper != null) Wrapper.Value = wrapper;
        if (MeleeRange != null) MeleeRange.Value = config.MeleeRange;
        if (RangedRange != null) RangedRange.Value = config.RangedRange;
        if (BehaviorUpdateInterval != null) BehaviorUpdateInterval.Value = config.BehaviorUpdateInterval;
        if (RotateSpeed != null) RotateSpeed.Value = config.RotateSpeed;
        return Status.Success;
    }
}

