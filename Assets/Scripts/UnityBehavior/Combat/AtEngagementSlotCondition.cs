using System;
using Arcatech.Units.Combat;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;

[Serializable, GeneratePropertyBag]
[Condition(name: "At Engagement Slot",
    story: "[Agent] is within [Tolerance] m of its engagement slot",
    category: "Conditions/Combat",
    id: "c3453805cbe6447ea59c417a8cc0689b")]
public partial class AtEngagementSlotCondition : Condition
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    [SerializeReference] public BlackboardVariable<float> Tolerance = new(0.45f);

    public override bool IsTrue()
    {
        var agent = Agent?.Value;
        if (agent == null || !agent.TryGetComponent(out CombatParticipant participant) ||
            !participant.HasSlot || !participant.CanMoveToSlot)
            return false;

        var offset = participant.SlotPosition - agent.transform.position;
        offset.y = 0f;
        float tolerance = Tolerance.Value;
        return offset.sqrMagnitude <= tolerance * tolerance;
    }
}
