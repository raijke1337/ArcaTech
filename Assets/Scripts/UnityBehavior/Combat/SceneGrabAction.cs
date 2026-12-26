using System;
using Arcatech.Interactions;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;

namespace Arcatech.Lewding
{
    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Scene Grab", story: "[Agent] grabs [Target]", category: "Action/Combat",
        id: "145a493ccb23442cbcb8a63a3185e21c")]
    public partial class SceneGrabAction : Unity.Behavior.Action
    {
        [SerializeReference] public BlackboardVariable<GameObject> Agent;
        [SerializeReference] public BlackboardVariable<GameObject> Target;
        private InteractableComponent interaction;
        private InteractionState result;

        protected override Status OnStart()
        {
            if (!Agent?.Value || !Target?.Value ||
                !Agent.Value.TryGetComponent(out SceneInteractionExecutor executor) ||
                !Agent.Value.TryGetComponent(out interaction)) return Status.Failure;
            result = InteractionState.Starting;
            interaction.StateChangedEvent += OnState;
            if (executor.TryGrab(Target.Value.GetComponentInParent<BaseGameEntityComponent>())) return Status.Running;
            interaction.StateChangedEvent -= OnState;
            interaction = null;
            return Status.Failure;
        }

        private void OnState(InteractionState state) => result = state;

        protected override Status OnUpdate()
        {
            if (interaction && interaction.Executing) return Status.Running;
            return result == InteractionState.Success ? Status.Success : Status.Failure;
        }

        protected override void OnEnd()
        {
            if (!interaction) return;
            interaction.StateChangedEvent -= OnState;
            if (interaction.Executing && result is InteractionState.Starting or InteractionState.InProgress)
                interaction.CancelInteraction();
            interaction = null;
        }
    }
}
