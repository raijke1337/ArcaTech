using Arcatech.Stats;
using Arcatech.Units;
using UnityEngine;

namespace Arcatech.Lewding
{
    [CreateAssetMenu(menuName = "States/State Transition Condition/Corruption Stage")]
    public sealed class CorruptionStageCondition : SerializedStateTransitionCondition
    {
        [SerializeField] private CorruptionStage minimumStage = CorruptionStage.One;
        [SerializeField] private CorruptionStage maximumStage = CorruptionStage.Four;

        public override bool CanTransition(StateMachineContext ctx)
        {
            return ctx?.Corruption != null && ctx.Corruption.Stage >= minimumStage &&
                   ctx.Corruption.Stage <= maximumStage;
        }
    }
}
