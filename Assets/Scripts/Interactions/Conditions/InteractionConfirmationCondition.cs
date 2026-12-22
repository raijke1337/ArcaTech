using Arcatech.Managers;
using Arcatech.UI;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Interactions
{
    public sealed class InteractionConfirmationCondition : InteractionCondition
    {
        [SerializeField] private string prompt = "Start experiment?";
        private HealingStationChoiceWindow window;

        public override bool IsSatisfied(BaseGameEntityComponent target, BaseGameEntityComponent interactor) => true;

        public override void Check(InteractionContext ctx, UnityAction<InteractionState> callback)
        {
            var player = ctx.Interactor?.Entity;
            var manager = GameInterfaceManager.TryGetInstance();
            if (player && player.CompareTag("Player") && manager)
                window = manager.ShowInteractionConfirmation(player, prompt, confirmed =>
                {
                    window = null;
                    callback.Invoke(confirmed ? InteractionState.Success : InteractionState.Cancelled);
                });
            if (!window) callback.Invoke(InteractionState.Cancelled);
        }

        public override void CancelCheck(InteractionContext ctx)
        {
            if (window) window.Dismiss();
            window = null;
        }
    }
}
