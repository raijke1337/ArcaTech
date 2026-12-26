using Arcatech.Interactions;
using Arcatech.Units;
using Arcatech.Managers;
using Arcatech.MiniGames;
using Arcatech.Units.Control;
using Arcatech.Items;
using Arcatech.SaveSystem;
using Arcatech.Usables.Effects;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Arcatech.Lewding
{
    public enum SceneSource { Neutral, Equipment, Trap, Enemy, GameOver }

    [RequireComponent(typeof(ContentSafetyScope))]
    [DisallowMultipleComponent]
    public sealed class SceneInteractionExecutor : InteractionExecutor, IKillerComponent
    {
        [SerializeField] private SceneDefinitionSO definition;
        [SerializeField] private Animator targetAnimator;
        [SerializeField] private SceneViewerControlsMinigame controlsPrefab;
        [SerializeField] private bool debugLogging = true;
        private void Trace(string message)
        {
            if (debugLogging) Debug.Log($"[SceneExecutor] {name} | {message}", this);
        }

        private void Warn(string message)
        {
            Debug.LogWarning($"[SceneExecutor] {name} | {message}", this);
        }

        private bool RejectGrab(string reason)
        {
            if (debugLogging) Warn($"TryGrab rejected: {reason}");
            return false;
        }

        private void FailStart(string reason, UnityAction<InteractionState> callback)
        {
            Warn($"Execute rejected: {reason}");
            callback?.Invoke(InteractionState.Failure);
        }

        private SceneViewerControlsMinigame hud;
        private GameObject standaloneCanvas;

        private Transform GetHudParent(GameInterfaceManager manager)
        {
            if (manager && manager.isActiveAndEnabled && manager.GetComponentInParent<Canvas>())
                return manager.transform;

            // Standalone endings have player input but no gameplay HUD.
            standaloneCanvas = new GameObject("Scene Controls Canvas", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler));
            var canvas = standaloneCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = standaloneCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(2560, 1440);
            scaler.matchWidthOrHeight = .5f;
            Trace("Using standalone canvas for scene controls");
            return standaloneCanvas.transform;
        }
        private InteractionContext owner;
        private SceneSession session;
        private ContentSafetyScope safety;
        private UnityAction<InteractionState> completion;
        private SceneAnimationPlayer playback;
        [SerializeField] private SceneSource source;
        internal bool HandlesArmor => source is SceneSource.Equipment or SceneSource.Trap or SceneSource.Enemy;
        [SerializeField] private bool returnToMenuAfterEnding = false;
        [SerializeField, Min(0)] private float dodgeStunSeconds = 2;
        [SerializeField, Min(0)] private float completionStunSeconds = 6;
        public string KilledBy => definition ? definition.SceneId : name;

        // Entry point for the enemy's grab contact event.
        public bool TryGrab(BaseGameEntityComponent victim)
        {
            Trace($"TryGrab: source={source}, victim={victim}");
            if (source != SceneSource.Enemy) return RejectGrab("Source is not Enemy");
            if (!isActiveAndEnabled) return RejectGrab("Executor is inactive or disabled");
            if (!victim) return RejectGrab("Victim missing");
            if (!victim.EntityAlive) return RejectGrab("Victim is dead");
            if (!victim.CompareTag("Player")) return RejectGrab("Victim tag is not Player");
            if (!victim.TryGetComponent(out InteractionComponent actor)) return RejectGrab("InteractionComponent missing on victim");
            if (actor.IsInteracting) return RejectGrab("Victim is already interacting");
            if (!TryGetComponent(out InteractableComponent interaction)) return RejectGrab("InteractableComponent missing");
            if (!interaction.CanInteract(victim)) return RejectGrab("CanInteract returned false");
            if (!interaction.Entity) return RejectGrab("Interactable entity missing");
            if (!interaction.Entity.EntityAlive) return RejectGrab("Interactable entity is dead");
            if (interaction.Entity.Stunned) return RejectGrab("Interactable entity is stunned");
            Trace("Calling StartInteraction");
            interaction.StartInteraction(new InteractionContext { Interactor = actor });
            Trace("StartInteraction returned (Execute may run later)");
            return true;
        }

        internal void ResolveOutcome(InteractionContext ctx)
        {
            bool completed = ctx.State == InteractionState.Success && ctx.Scene != null;
            if (completed && HandlesArmor && ctx.Interactor?.Entity is { } actor && actor &&
                actor.TryGetComponent(out CorruptionComponent corruption))
                corruption.Context?.RaiseMinimumStage();
            // A post-effect may already have started loading the ending.
            if (ctx.TransitionStarted) return;
            if (completed && source == SceneSource.GameOver && returnToMenuAfterEnding && GameManager.Instance)
                GameManager.Instance.OnReturnToMain();
            bool dodged = ctx.State == InteractionState.Failure && ctx.Dodged;
            if (!completed && !dodged) return;
            if (source == SceneSource.Enemy && ctx.Target && ctx.Target.TryGetComponent(out EntityStunEffectApplier stun))
            {
                float seconds = dodged ? dodgeStunSeconds : completionStunSeconds;
                if (seconds > 0) stun.ApplyStun(new EffectKey("SceneGrab", name), seconds);
            }
            if (!completed || !ctx.Scene.ArmorDepletedOnEntry) return;
            var player = ctx.Interactor?.Entity;
            if (!player || !player.EntityAlive) return;
            if (ctx.Scene.PreserveLife) LevelProgressController.Instance.ReturnFromCapture(player);
            else player.SetKilled(this, true);
        }

        public override void Execute(InteractionContext ctx, UnityAction<InteractionState> onComplete)
        {
            Trace($"Execute entered: source={source}, definition={definition}");
            var player = ctx?.Interactor?.Entity;
            var scope = ContentSafety;
            if (session != null) { FailStart("Session already exists", onComplete); return; }
            if (!isActiveAndEnabled) { FailStart("Executor inactive or disabled", onComplete); return; }
            if (!scope) { FailStart("ContentSafetyScope missing", onComplete); return; }
            if (!scope.isActiveAndEnabled) { FailStart("ContentSafetyScope inactive or disabled", onComplete); return; }
            if (!definition) { FailStart("SceneDefinitionSO missing", onComplete); return; }
            if (ctx == null) { FailStart("InteractionContext is null", onComplete); return; }
            if (!player) { FailStart("Interactor entity missing", onComplete); return; }
            bool ending = source == SceneSource.GameOver;
            var context = player.GetComponent<CorruptionComponent>()?.Context;
            if (!ending && context == null) { FailStart("CorruptionContext is null", onComplete); return; }
            var level = ending ? CorruptionStage.Four : context.Stage;
            Trace($"TryStart: scene={definition.SceneId}, corruption={level}, player={player.name}");
            if (!definition.TryStart(level, out var next))
            {
                FailStart($"TryStart returned false: scene={definition.SceneId}, corruption={level}. Check definition validity and first stage threshold.", onComplete);
                return;
            }
            Trace($"TryStart succeeded: available stages={next.AvailableCount}, paired={next.Current.target.Any}");
            var machine = player.GetComponent<EntityStateMachineComponent>();
            var body = machine?.Animator;
            if (!body) { FailStart("Player body Animator missing", onComplete); return; }
            if (!body.isActiveAndEnabled) { FailStart("Player body Animator inactive or disabled", onComplete); return; }
            if (next.Current.target.Any)
            {
                if (!targetAnimator) { FailStart("Paired scene requires Target Animator", onComplete); return; }
                if (!targetAnimator.isActiveAndEnabled) { FailStart("Target Animator inactive or disabled", onComplete); return; }
                if (targetAnimator == body) { FailStart("Target Animator equals player body Animator", onComplete); return; }
            }
            Trace($"Animators validated: body={body}, target={targetAnimator}");
            if (definition.NeedsControls(next.AvailableCount))
            {
                var manager = GameInterfaceManager.TryGetInstance();
                var prefab = controlsPrefab ? controlsPrefab :
                    Resources.Load<GameObject>("Prefabs/Interface/Minigames/SceneViewerControls Minigame")
                        ?.GetComponent<SceneViewerControlsMinigame>();
                Trace($"HUD required: manager={manager}, prefab={prefab}");
                if (!prefab) { FailStart("HUD prefab missing (Inspector and Resources fallback)", onComplete); return; }
                if (!PlayerInputGateway.Instance) { FailStart("PlayerInputGateway missing", onComplete); return; }
                Trace("Instantiating HUD");
                hud = Instantiate(prefab, GetHudParent(manager));
                Trace("Calling HUD.Open");
                hud.Open();
                Trace($"HUD.Open returned: active={hud.Active}");
            }
            owner = ctx;
            completion = onComplete;
            session = next;
            ctx.Scene = next;
            next.IsEnding = ending;
            next.PreserveLife = level == CorruptionStage.Four;
            safety = scope;
            Trace("Calling safety.Begin");
            safety.Begin(ctx, next.Current.Protected);
            Trace("Safety.Begin returned; creating animation player");
            
            SuspendStateMachine(machine);

            playback = new SceneAnimationPlayer(
                body,
                next.Current.target.Any ? targetAnimator : null
            );

            playback.Begin(next, safety, ctx.Interactor as InteractionComponent);
            
            // playback = new SceneAnimationPlayer(body, next.Current.target.Any ? targetAnimator : null);
             Trace("Calling playback.Begin");
            // playback.Begin(next, safety, ctx.Interactor as InteractionComponent);
            Trace($"Playback.Begin returned: ready={playback.Ready}");
            if (HandlesArmor && player.TryGetComponent(out SuitDamageComponent suit) && suit.MaxHealth > 0)
            {
                if (suit.Stage == SuitDamageStage.Destroyed)
                    next.ArmorDepletedOnEntry = source is SceneSource.Trap or SceneSource.Enemy;
                else
                    suit.Damage(suit.Health - (suit.Stage == SuitDamageStage.Intact
                        ? suit.DamagedHealth : suit.DestroyedHealth), false);
            }
            Trace("Execute completed initialization");
        }

        private void LateUpdate()
        {
            if (session == null) return;
            if (!safety || !safety.isActiveAndEnabled || playback == null || !playback.Ready ||
                (!ReferenceEquals(hud, null) && (!hud || !hud.Active)))
            {
                Warn($"LateUpdate interrupted: safetyExists={(bool)safety}, safetyActive={(safety && safety.isActiveAndEnabled)}, playbackReady={playback != null && playback.Ready}, hudExpected={!ReferenceEquals(hud, null)}, hudExists={(bool)hud}, hudActive={(hud && hud.Active)}");
                Stop(true);
                return;
            }

            if (hud) hud.Read(playback.Controls, Time.deltaTime);
            bool finished = playback.Tick(Time.deltaTime);
            if (finished) { Trace("Playback.Tick finished"); Stop(true); }
            else if (hud) hud.Render(playback.Controls);
        }

        public override void Cancel(InteractionContext ctx)
        {
            // The pipeline dispatches its own Cancelled effects.
            Trace($"Cancel called: ownerMatches={ctx == owner}, hasSession={session != null}");
            if (ctx == owner) Stop(false);
        }

        private void OnDisable()
        {
            Trace($"OnDisable: hasSession={session != null}");
            Stop(true);
        }

        private void Stop(bool notify)
        {
            if (session == null) return;
            var result = session.Result ?? InteractionState.Cancelled;
            Trace($"Stop: result={result}, notify={notify}");
            var callback = completion;
            completion = null;
            session = null;
            owner = null;
            
            playback?.Dispose();
            playback = null;
            if (safety) safety.End();
            safety = null;
            ResumeStateMachine();
            
            if (hud) hud.Close(result);
            else if (!ReferenceEquals(hud, null)) PlayerInputGateway.Instance?.EnableGameplayInput();
            hud = null;
            if (standaloneCanvas) Destroy(standaloneCanvas);
            standaloneCanvas = null;
            if (notify) callback?.Invoke(result);
        }
        
        #region statemachine compatibilitiy
        
        private EntityStateMachineComponent suspendedMachine;
        private bool previousPaused;
        private void SuspendStateMachine(EntityStateMachineComponent machine)
        {
            if (!machine || suspendedMachine)
                return;

            suspendedMachine = machine;
            previousPaused = machine.Paused;
            machine.Paused = true;

            Trace("FSM suspended");
        }

        private void ResumeStateMachine()
        {
            if (suspendedMachine)
            {
                suspendedMachine.Paused = previousPaused;
                Trace("FSM restored");
            }

            suspendedMachine = null;
        }
        
        
        #endregion
        
    }
}
