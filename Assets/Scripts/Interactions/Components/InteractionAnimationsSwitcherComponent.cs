using Arcatech.Items;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Interactions
{
    public class InteractionAnimationsSwitcherComponent : MonoBehaviour
    {
        [SerializeField] private InteractionAnimationProfileSO profile;
        public InteractionAnimationProfileSO Profile => profile;

        [SerializeField, Min(0)] private int inProgressCycles;
        [SerializeField] private Arcatech.Actions.SerializedActionResult onAnimationStart;
        [SerializeField, Min(0)] private int armorDamageOnStart;
        internal int InProgressCycles => inProgressCycles;

        internal void ApplyStartResult(BaseGameEntityComponent player)
        {
            if (armorDamageOnStart > 0 && player.TryGetComponent<SuitDamageComponent>(out var suit))
                suit.Damage(armorDamageOnStart, playAnimation: false);

            if (onAnimationStart)
                onAnimationStart.Deserialize().ProduceResult(player, player, player.transform.position, player.transform.rotation);
        }

        public UnityEvent<InteractionState> StateAnimationExited = new();
    }
}
