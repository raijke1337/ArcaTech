using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Interactions
{
    public class StatusInteractionCondition : InteractionCondition
    {
        [SerializeField] private ConditionOwner statusOwner = ConditionOwner.Target;
        [SerializeField] private bool entityIsStunned = true;

        public override bool IsSatisfied(BaseGameEntityComponent target, BaseGameEntityComponent interactor)
        {
            var owner = statusOwner == ConditionOwner.Interactor ? interactor : target;
            return owner && owner.Stunned == entityIsStunned;
        }

        public override void Check(InteractionContext ctx, UnityAction<InteractionState> callback)
        {
            callback.Invoke(IsSatisfied(ctx.Target, ctx.Interactor?.Entity) ? InteractionState.Success : InteractionState.Failure);
        }

    }
}
