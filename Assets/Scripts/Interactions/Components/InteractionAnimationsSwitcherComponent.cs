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
        internal int InProgressCycles => inProgressCycles;

        internal void ApplyStartResult(BaseGameEntityComponent player)
        {
            if (onAnimationStart)
                onAnimationStart.Deserialize().ProduceResult(player, player, player.transform.position, player.transform.rotation);
        }

        public UnityEvent<InteractionState> StateAnimationExited = new();
    }
}
