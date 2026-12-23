using Arcatech.Lewding;
using Arcatech.Stats;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Interactions
{
    public sealed class CorruptionInteractionCondition : InteractionCondition
    {
        private enum StationMode { Any, Standard, EnergyDonation }
        [SerializeField] private ConditionOwner owner = ConditionOwner.Interactor;
        [SerializeField] private CorruptionStage minimumStage = CorruptionStage.One;
        [SerializeField] private CorruptionStage maximumStage = CorruptionStage.Four;
        [SerializeField] private StationMode stationMode;

        public override bool IsSatisfied(BaseGameEntityComponent target, BaseGameEntityComponent interactor)
        {
            var entity = owner == ConditionOwner.Interactor ? interactor : target;
            if (!entity || !entity.TryGetComponent(out CorruptionComponent component) || component.Context == null)
                return false;

            var stage = component.Context.Stage;
            if (stage < minimumStage || stage > maximumStage) return false;
            return stationMode == StationMode.Any ||
                   component.UseEnergyDonationMode == (stationMode == StationMode.EnergyDonation);
        }

        public override void Check(InteractionContext ctx, UnityAction<InteractionState> callback)
        {
            callback.Invoke(IsSatisfied(ctx.Target, ctx.Interactor?.Entity)
                ? InteractionState.Success : InteractionState.Failure);
        }
    }
}
