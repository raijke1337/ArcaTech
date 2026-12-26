using UnityEngine;

namespace Arcatech.Interactions
{
    public class AutoInteractionTrigger : InteractionTrigger
    {
        
        [SerializeField,Header("Unassigned = apply to all")] Side affectedSide = Side.PlayerSide;
        [SerializeField] private InteractionEffect[] onTriggerEffects;
        [SerializeField, Tooltip("Check a BoxCollider for a player already inside after the level loads.")]
        private bool checkOccupantsOnStart;
        private bool waitingForLoad;

        protected override void Awake()
        {
            waitingForLoad = checkOccupantsOnStart;
            base.Awake();
        }

        private System.Collections.IEnumerator Start()
        {
            if (!waitingForLoad) yield break;
            yield return null;
            var loader = Arcatech.Scenes.SceneLoader.TryGetInstance();
            while (loader && loader.IsLoading) yield return null;
            waitingForLoad = false;
            if (isActiveAndEnabled && triggerTrackerComponent) triggerTrackerComponent.AreaCast(this);
        }

        internal void RearmAfterDodge()
        {
            HasTriggered = false;
            LastTriggerTime = Time.time;
        }
        
        public override void TriggerEntered(TriggerHitInfo triggerHitInfo)
        {
            if (waitingForLoad || interactableComponent == null) return;
            if (triggerOnce && HasTriggered) return;
            if (Time.time < LastTriggerTime + cooldown) return;
            if (!interactableComponent.IsAvailable) return;
            if (!triggerHitInfo.TryGetEntityTarget(out var initiator)) return;
            if (affectedSide!=Side.Unassigned && initiator.GetEntitySide != affectedSide) return;
            

            initiator.TryGetComponent(out InteractionComponent component);
            if (interactableComponent.IsScene && (!component || component.IsInteracting || !initiator.EntityAlive ||
                !interactableComponent.Entity || interactableComponent.Entity.Stunned)) return;
            var ctx = new InteractionContext
            {
                Interactor = component,
                State = InteractionState.Starting
            };
            foreach (var effect in onTriggerEffects)
            {
                if (!effect) continue;
                effect.Play(ctx);
                if (ctx.TransitionStarted)
                {
                    HasTriggered = true;
                    LastTriggerTime = Time.time;
                    return;
                }
            }
            interactableComponent.StartInteraction(ctx);
            HasTriggered = true;
            LastTriggerTime = Time.time;
        }

        public override void TriggerExited(TriggerHitInfo triggerExitInfo)
        {
            
        }
    }
}
