using AYellowpaper.SerializedCollections;
using UnityEngine;

namespace Arcatech.Interactions
{
    public sealed class SendTrapCommandEffect : InteractionEffect
    {
        [SerializeField] private TrapControllerComponent trap;
        [SerializeField] private SerializedDictionary<InteractionState, TrapCommand> commands = new();

        public override void Play(InteractionContext ctx)
        {
            if (ctx == null || !isActiveAndEnabled)
                return;

            if (trap == null)
            {
                Debug.LogWarning($"{nameof(SendTrapCommandEffect)} has no target trap.", this);
                return;
            }

            if (commands == null || !commands.TryGetValue(ctx.State, out var command) || command == null)
            {
                Debug.LogWarning($"{nameof(SendTrapCommandEffect)} has no command for interaction state '{ctx.State}'.", this);
                return;
            }

            trap.Execute(command);
        }
    }
}
