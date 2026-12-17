using Arcatech.Items;
using Arcatech.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Interactions
{
   // [CreateAssetMenu(fileName = "condition_hasItem_",menuName = "Interactions/Condition/Item in inventory")]
    public class ItemInInventoryInteractionCondition : InteractionCondition
    {
        [SerializeField, UnityEngine.Range(0, 10)] private int itemsConsumed = 0;
        [SerializeField] ItemSO itemNeeded;
        [SerializeField] private ConditionOwner inventoryOwner = ConditionOwner.Interactor;

        private void OnValidate()
        {
            Assert.IsNotNull(itemNeeded);
        }

        bool Check(InteractionContext context)
        {
            var owner = inventoryOwner == ConditionOwner.Interactor ? context.Interactor?.Entity : context.Target;
            if (owner && owner.TryGetComponent(out EntityInventoryComponent inventory))
            {
                return inventory.TryUseItem(itemNeeded,itemsConsumed);
            }
            return false;
        }

        public override bool IsSatisfied(BaseGameEntityComponent target, BaseGameEntityComponent interactor)
        {
            var owner = inventoryOwner == ConditionOwner.Interactor ? interactor : target;
            if (owner && owner.TryGetComponent(out EntityInventoryComponent inventory))
            {
                return inventory.HasItem(itemNeeded,itemsConsumed);
            }
            return false;
        }

        public override void Check(InteractionContext ctx, UnityAction<InteractionState> callback)
        {
            callback.Invoke(Check(ctx) ? InteractionState.Success : InteractionState.Failure);
        }
        
    }
}