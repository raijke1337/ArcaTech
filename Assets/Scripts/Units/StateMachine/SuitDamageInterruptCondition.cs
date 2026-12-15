using Arcatech.Interactions;
using UnityEngine;

namespace Arcatech.Units
{
    [CreateAssetMenu(menuName = "States/State Transition Condition/Suit damage interrupt")]
    public sealed class SuitDamageInterruptCondition : SerializedStateTransitionCondition
    {
        public override bool CanTransition(StateMachineContext ctx) =>
            ctx.SuitDamageInterruptQueued && CanReact(ctx);

        public static bool CanReact(StateMachineContext ctx) =>
            !ctx.DeadState && !ctx.StunnedState && !ctx.OverchargeTriggerPending &&
            !ctx.InInteraction && ctx.Interactor is not InteractionComponent { IsInteracting: true };
    }
}
