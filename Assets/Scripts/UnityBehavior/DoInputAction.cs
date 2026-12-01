using System;
using Arcatech.Units;
using Arcatech.Units.Combat;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;
using Action = Unity.Behavior.Action;

[Serializable, GeneratePropertyBag]
[NodeDescription(name: "Queue input action", story: "[Wrapper] uses [inputAction]", category: "Action/Game", id: "ad61333688a7a94462659bcbe4546dfd")]
public partial class QueueAction : Action
{
    [SerializeReference] public BlackboardVariable<NPCBehaviorWrapper> Wrapper;
    [SerializeReference] public BlackboardVariable<UnitActionType> InputAction;
    [SerializeReference] public BlackboardVariable<bool> RequireAttackToken = new(false);
    [SerializeReference] public BlackboardVariable<Transform> AttackTarget;

    protected override Status OnStart()
    {
        var wrapper = Wrapper?.Value;
        if (wrapper == null || InputAction == null) return Status.Failure;

        // The coordinator can revoke a token in the same frame the preceding Wait ends.
        if (RequireAttackToken?.Value == true)
        {
            var target = AttackTarget?.Value;
            if (target == null) return Status.Failure;
            var coordinator = CombatCoordinator.FindFor(target);
            if (coordinator != null &&
                (!wrapper.TryGetComponent(out CombatParticipant participant) ||
                 !participant.CanReceiveToken || !coordinator.IsCommitted(participant)))
                return Status.Failure;
        }
        
        if (!wrapper.ActionAvailable(InputAction.Value)) return Status.Failure;
        return wrapper.RequestAction(InputAction.Value) ? Status.Success : Status.Failure;
    }

}

