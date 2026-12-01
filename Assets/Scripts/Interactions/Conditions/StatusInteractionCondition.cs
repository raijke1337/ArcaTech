using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Interactions
{
    public class StatusInteractionCondition : InteractionCondition
    {
        [SerializeField] private bool entityIsStunned = true;

        public override bool IsSatisfied(BaseGameEntityComponent target) =>
            target != null && target.Stunned == entityIsStunned;

        public override void Check(InteractionContext ctx, UnityAction<InteractionState> callback)
        {
            callback.Invoke(IsSatisfied(ctx.Target) ? InteractionState.Success : InteractionState.Failure);
        }

    }
}
