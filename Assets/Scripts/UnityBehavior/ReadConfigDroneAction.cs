using Arcatech.Units;
using System;
using Unity.Behavior;
using UnityEngine;
using Action = Unity.Behavior.Action;
using Unity.Properties;

[Serializable, GeneratePropertyBag]
[NodeDescription(name: "Read config drone", story: "[Agent] reads configs from [Wrapper]", category: "Action/Game/GemDron", id: "2bfc561f1bc3c4d578948c4093bf4806")]
public partial class ReadConfigDroneAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    [SerializeReference] public BlackboardVariable<NPCBehaviorWrapper> Wrapper;

    [SerializeReference] public BlackboardVariable<float> RunAwayDisatance;
    [SerializeReference] public BlackboardVariable<float> RangedAttackDistance;
    [SerializeReference] public BlackboardVariable<float> RotateSpeed;

    protected override Status OnStart()
    {
        var wrapper = Wrapper?.Value;
        var cfg = wrapper != null ? wrapper.Config : null;
        if (cfg == null || RunAwayDisatance == null || RangedAttackDistance == null)
            return Status.Failure;

        RunAwayDisatance.Value = cfg.MeleeRange;
        RangedAttackDistance.Value = cfg.RangedRange;
        if (RotateSpeed != null) RotateSpeed.Value = cfg.RotateSpeed;
        return Status.Success;
    }
}

