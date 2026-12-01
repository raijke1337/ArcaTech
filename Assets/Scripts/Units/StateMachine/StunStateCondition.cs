using UnityEngine;

namespace Arcatech.Units
{
    [CreateAssetMenu(menuName = "States/State Transition Condition/Stun state IS")]
    public class StunStateCondition : SerializedStateTransitionCondition
    {
        [SerializeField] private bool stunned;
        [SerializeField] private SerializedUnitState excludedSourceState;

        public override bool CanTransition(StateMachineContext ctx)
        {
            return ctx.StunnedState == stunned &&
                (excludedSourceState == null || ctx.CurrentState?.StateName != excludedSourceState.stateDisplayName);
        }
    }
}
