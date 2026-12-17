using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Interactions
{
    /// <summary>
    /// Checks if selected entities are all dead or null
    /// </summary>
    public sealed class EntitiesDeadCondition : InteractionCondition
    {
        [SerializeField] private BaseGameEntityComponent[] entitites;
        public override bool IsSatisfied(BaseGameEntityComponent target, BaseGameEntityComponent interactor)
        {
            if (entitites.Length == 0) return true;
            bool satisfied = true;

            foreach (var entity in entitites)
            {
                if (entity && entity.EntityAlive) satisfied = false;
                break;
            }
            return satisfied;
        }

        public override void Check(InteractionContext ctx, UnityAction<InteractionState> callback)
        {
            if (entitites.Length == 0) callback.Invoke(InteractionState.Success);
            bool satisfied = true;

            foreach (var entity in entitites)
            {
                if (entity && entity.EntityAlive) satisfied = false;
                break;
            }
            callback.Invoke(satisfied? InteractionState.Success: InteractionState.Failure);
        }
    }
}