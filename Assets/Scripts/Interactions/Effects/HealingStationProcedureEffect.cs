using Arcatech.Actions;
using Arcatech.Lewding;
using Arcatech.Stats;
using UnityEngine;

namespace Arcatech.Interactions
{
    public sealed class HealingStationProcedureEffect : InteractionEffect
    {
        [SerializeField] private SerializedActionResult dischargeResult;
        [SerializeField] private SerializedActionResult energyDonationResult;

        private ActionResult discharge;
        private ActionResult donation;

        private void Awake()
        {
            discharge = dischargeResult ? dischargeResult.Deserialize() : null;
            donation = energyDonationResult ? energyDonationResult.Deserialize() : null;
        }

        public override void Play(InteractionContext ctx)
        {
            if (ctx.State != InteractionState.Success || ctx.HealingProcedure == HealingStationProcedure.Healing) return;
            var player = ctx.Interactor?.Entity;
            if (!player || !player.EntityAlive || !player.TryGetComponent(out CorruptionComponent corruption)) return;

            bool donor = ctx.HealingProcedure == HealingStationProcedure.EnergyDonation;
            if (corruption.UseEnergyDonationMode != donor) return;
            var result = donor ? donation : discharge;
            result?.ProduceResult(ctx.Target, player, transform.position, transform.rotation);
        }
    }
}
