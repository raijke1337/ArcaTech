using Arcatech.Stats;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Interactions
{
    public class StatsInteractionCondition : InteractionCondition
    {
        private enum StatsOwner
        {
            Target = 0,
            Interactor = 1
        }

        [SerializeField, Tooltip("Interactor stats are checked when the interaction starts.")]
        private StatsOwner statsOwner = StatsOwner.Target;
        [SerializeField] private ConditionGroup condtForTarget;

        public override bool IsSatisfied(BaseGameEntityComponent target, BaseGameEntityComponent interactor)
        {
            // The stats condition group is evaluated when the interaction starts.
            return statsOwner == StatsOwner.Interactor ||
                   (target && target.TryGetComponent(out EntityStatsComponent _));
        }

        public override void Check(InteractionContext ctx, UnityAction<InteractionState> callback)
        {
            var entity = statsOwner == StatsOwner.Interactor ? ctx.Interactor?.Entity : ctx.Target;
            bool passed = entity && entity.TryGetComponent(out EntityStatsComponent stats) &&
                          stats.CheckStatsConditionGroup(condtForTarget);
            callback.Invoke(passed ? InteractionState.Success : InteractionState.Failure);
        }
    }
}
