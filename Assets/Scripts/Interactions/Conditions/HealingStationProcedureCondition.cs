using Arcatech.Lewding;
using Arcatech.Managers;
using Arcatech.Stats;
using Arcatech.UI;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Interactions
{
    public sealed class HealingStationProcedureCondition : InteractionCondition
    {
        [SerializeField] private CorruptionStage alternativeMinimumStage = CorruptionStage.Three;

        private HealingStationChoiceWindow window;

        public override bool IsSatisfied(BaseGameEntityComponent target, BaseGameEntityComponent interactor) => true;

        public override void Check(InteractionContext ctx, UnityAction<InteractionState> callback)
        {
            ctx.HealingProcedure = HealingStationProcedure.Healing;
            var player = ctx.Interactor?.Entity;
            if (!player || !player.CompareTag("Player") || !player.TryGetComponent(out CorruptionComponent corruption) ||
                corruption.Context == null || corruption.Context.Stage < alternativeMinimumStage)
            {
                callback.Invoke(InteractionState.Success);
                return;
            }

            var alternative = corruption.UseEnergyDonationMode
                ? HealingStationProcedure.EnergyDonation : HealingStationProcedure.Discharge;
            float destination = alternative == HealingStationProcedure.EnergyDonation
                ? corruption.Context.CurrentStageMinimum : corruption.Context.Minimum;

            var manager = GameInterfaceManager.TryGetInstance();
            if (manager)
                window = manager.ShowHealingStationChoice(player, alternative, corruption.Context.Current, destination,
                    selection =>
                    {
                        window = null;
                        if (selection.HasValue) ctx.HealingProcedure = selection.Value;
                        callback.Invoke(selection.HasValue ? InteractionState.Success : InteractionState.Cancelled);
                    });

            // The ordinary treatment remains available if there is no game UI.
            if (!window) callback.Invoke(InteractionState.Success);
        }

        public override void CancelCheck(InteractionContext ctx)
        {
            if (window) window.Dismiss();
            window = null;
        }
    }
}
