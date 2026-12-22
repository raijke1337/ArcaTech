using UnityEngine;

namespace Arcatech.Interactions
{
    public enum HealingStationProcedure
    {
        Healing,
        Discharge,
        EnergyDonation
    }

    public class InteractionContext
    {
        public IInteractor Interactor;
        public BaseGameEntityComponent Target;
        public InteractionState State;
        public HealingStationProcedure HealingProcedure;

        /// <summary>
        /// can use in case pooling is implemented
        /// </summary>
        public void Reset()
        {
            Interactor = null;
            Target = null;
            State = InteractionState.Idle;
            HealingProcedure = HealingStationProcedure.Healing;
        }
    }
}
