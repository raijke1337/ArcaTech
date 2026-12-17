using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Interactions
{
   // [CreateAssetMenu(fileName = "New dummy condition",menuName = "Interactions/Condition/Dummy")]
    public class DummyInteractionCondition : InteractionCondition
    {
        [SerializeField] private bool result;
        [SerializeField] private bool available;


        public override bool IsSatisfied(BaseGameEntityComponent target, BaseGameEntityComponent interactor)
        {
            return available;
        }

        public override void Check(InteractionContext ctx, UnityAction<InteractionState> callback)
        {
            callback.Invoke(result? InteractionState.Success : InteractionState.Failure);
        }
    }
}