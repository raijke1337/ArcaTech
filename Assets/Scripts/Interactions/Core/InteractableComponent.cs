using System;
using System.Collections;
using System.Collections.Generic;
using Arcatech.SaveSystem;
using Arcatech.Units.Control;
using ECM2;
using KBCore.Refs;
using UnityEngine;

namespace Arcatech.Interactions
{
    /// <summary>
    /// item to be interacted with
    /// </summary>
    [RequireComponent(typeof(BaseGameEntityComponent))]
    public class InteractableComponent : ValidatedMonoBehaviour
    {
        [SerializeField, Self] private BaseGameEntityComponent entity;
        public BaseGameEntityComponent Entity => entity;

        [Header("Pipeline")] [SerializeField,Self]
        protected InteractionTrigger trigger;

        [SerializeField] private List<InteractionCondition> conditions;
        [SerializeField] private List<InteractionEffect> preExecuteEffects;
        [SerializeField] private InteractionExecutor executor;
        internal InteractionAnimationsSwitcherComponent AnimationSwitcher =>
            executor != null && executor.TryGetComponent(out InteractionAnimationsSwitcherComponent switcher)
                ? switcher
                : GetComponent<InteractionAnimationsSwitcherComponent>();
        [SerializeField] private List<InteractionEffect> duringExecuteEffects;

        [Header("Post Effects")] [SerializeField]
        private List<InteractionEffect> successEffects;

        [SerializeField] private List<InteractionEffect> failureEffects;
        [SerializeField] private List<InteractionEffect> cancelEffects;

        [SerializeField] private bool destroyAfterSuccess;
        
        [Header("Alignment")]
        [SerializeField] private Transform interactorAlignTransform;
        [SerializeField] private bool alignInteractor = false;
        [SerializeField] private bool disableInteractorCollisionDuringPlay = true;
        [Tooltip("Solid collider ignored by ECM2. Defaults to the collider on this GameObject.")]
        [SerializeField] private Collider interactorCollisionToIgnore;


        private bool _colliderWasTrigger;
        private Collider _alignedCollider;
        private MovementControllerWithAiming alignedController;
        private InteractionCollisionIgnore _collisionIgnore;
        private Collider _ignoredCollider;
        private InteractionCondition _currentCondition;
        private bool _isExecuting;
        private InteractionContext _currentCtx;
        private int _executionId; // защита от stale callbacks

        private bool _listening = false; // activated after load level condition
        public bool IsAvailable => isActiveAndEnabled && !_isExecuting && _listening && executor != null;
        internal bool IsScene => executor is Arcatech.Lewding.SceneInteractionExecutor;
        internal bool Executing => _isExecuting;
        public bool CanInteract(BaseGameEntityComponent interactor)
        {
            if (!isActiveAndEnabled || !IsAvailable) return false;
            if (conditions == null) return true;
            foreach (var condition in conditions)
                if (condition != null && condition.AffectsAvailability && !condition.IsSatisfied(entity, interactor))
                    return false;
            return true;
        }

        [SerializeField] private bool affectsInteractorState = true;

        internal event Action<InteractableComponent> Disabled;
        
        private void OnDisable()
        {
            if (_isExecuting)
                CancelInteraction();
            else
                RestoreInteractorCollision();
            Disabled?.Invoke(this);
        }

        private void Start()
        {
            _listening = true; // PLACEHOLDER
        }

        public void StartInteraction(InteractionContext ctx)
        {
            if (!IsAvailable) return;

            if (!ctx.Target && !ctx.Interactor.Entity) return;

            // Инвалидируем старый execution и блокируем новый
            _executionId++;
            StopAllCoroutines();
            _isExecuting = true;

            if (affectsInteractorState && ctx.Interactor is InteractionComponent interactor)
                interactor.BeginInteraction(this);
            StartCoroutine(RunPipeline(ctx));
        }

        private IEnumerator RunPipeline(InteractionContext ctx)
        {

            _currentCtx = ctx;
            ctx.Dodged = false;
            ctx.SceneHandlesArmor = executor is Arcatech.Lewding.SceneInteractionExecutor sceneExecutor && sceneExecutor.HandlesArmor;
            ctx.Scene = null;
            ctx.Target = entity;
            int myExecutionId = _executionId;
            // ─── 1. Conditions ───
            int conditionCount = conditions?.Count ?? 0;
            for (int i = 0; i < conditionCount; i++)
            {
                var condition = conditions[i];
                if (condition == null) continue;

                _currentCondition = condition;

                bool conditionDone = false;
                InteractionState conditionResult = InteractionState.Failure;


                condition.Check(ctx, result =>
                {
                    if (myExecutionId != _executionId) return; // pipeline уже инвалидирован (Cancel/новый Start)
                    conditionResult = result;
                    conditionDone = true;
                });

                yield return new WaitUntil(() => conditionDone || myExecutionId != _executionId);

                // Пайплайн отменили, пока ждали результат условия — выходим молча,
                // CancelInteraction уже сделал всё нужное (в т.ч. condition.CancelCheck).
                if (myExecutionId != _executionId) yield break;

                _currentCondition = null;

                if (conditionResult == InteractionState.Cancelled)
                {
                    _isExecuting = false;
                    ApplyPostEffects(InteractionState.Cancelled);
                    _currentCtx = null;
                    yield break;
                }

                if (conditionResult != InteractionState.Success)
                {
                    ctx.State = InteractionState.Failure;
                    condition.PlayDenyEffects(ctx);
                    yield return ExecuteBlockingEffects(null, ctx, InteractionState.Failure);
                    _isExecuting = false;
                    ApplyPostEffects(InteractionState.Failure);
                    yield break;
                }
            }
            // ─── 1.5. Alignment (один раз, ДО pre-effects, чтобы анимация стартовала в правильной позе) ───
            AlignInteractor(ctx);

            // ─── 2. Pre-Execute ───
            // Теперь State = Starting гарантированно уйдёт в InteractionComponent
            yield return ExecuteBlockingEffects(preExecuteEffects, ctx, InteractionState.Starting);

            // ─── 3. Executor ───
            ctx.State = InteractionState.InProgress;
            UpdateStateInInteractor(ctx.State);

            foreach (var e in duringExecuteEffects)
                e?.Play(ctx);

            bool executorDone = false;
            InteractionState result = InteractionState.Failure;
            
            executor.Execute(ctx, r =>
            {
                if (myExecutionId != _executionId) return; // игнорируем устаревший колбэк
                result = r;
                executorDone = true;
            });

            yield return new WaitUntil(() => executorDone);

            OnExecutorFinished(result);
        }

        /// <summary>
        /// Запускает эффекты и ждёт блокирующие. Не аллоцирует List.
        /// </summary>
        private IEnumerator ExecuteBlockingEffects(List<InteractionEffect> effects, InteractionContext ctx,
            InteractionState stageState)
        {
            ctx.State = stageState;
            UpdateStateInInteractor(stageState);

            if (effects == null || effects.Count == 0) yield break;

            int blockerCount = 0;
            for (int i = 0; i < effects.Count; i++)
            {
                var e = effects[i];
                if (e == null) continue;
                e.Play(ctx);
                if (e.IsBlocking) blockerCount++;
            }

            if (blockerCount == 0) yield break;

            while (true)
            {
                int remaining = 0;
                for (int i = 0; i < effects.Count; i++)
                {
                    var e = effects[i];
                    if (e != null && e.IsBlocking && !e.IsBlockingComplete)
                        remaining++;
                }

                if (remaining == 0) break;
                yield return null;
            }
        }

        public void CancelInteraction()
        {
            if (!_isExecuting) return;
            _isExecuting = false;

            StopAllCoroutines();

            // Если отмена пришла во время ожидания результата condition — даём ему шанс прибраться
            _currentCondition?.CancelCheck(_currentCtx);
            _currentCondition = null;

            // Оповещаем эффекты, чтобы сняли блокировки
            if (preExecuteEffects != null)
                foreach (var e in preExecuteEffects)
                    e?.OnCancelled();
            if (duringExecuteEffects != null)
                foreach (var e in duringExecuteEffects)
                    e?.OnCancelled();

            executor?.Cancel(_currentCtx);

            if (_currentCtx != null)
            {
                _currentCtx.State = InteractionState.Cancelled;
                ApplyPostEffects(InteractionState.Cancelled);
            }

            _executionId++; // инвалидируем текущий pipeline
            _currentCtx = null;
        }

        private void OnExecutorFinished(InteractionState state)
        {
            _isExecuting = false;
            ApplyPostEffects(state);
            _currentCtx = null;
        }

        private void ApplyPostEffects(InteractionState state)
        {
            var list = state switch
            {
                InteractionState.Success => successEffects,
                InteractionState.Failure => failureEffects,
                InteractionState.Cancelled => cancelEffects,
                _ => null
            };

            if (_currentCtx != null)
            {
                _currentCtx.State = state;
                if (list != null)
                {
                    foreach (var e in list)
                        e?.Play(_currentCtx);
                }

                if (state == InteractionState.Success)
                {
                    AliveInteractor(_currentCtx)?.UnregisterInteractive(this);
                }
            }

            UpdateStateInInteractor(state);

            // После терминального статуса явно сбрасываем интерактор в Idle (через задержку в InteractionComponent)
            if (state is InteractionState.Success or InteractionState.Failure or InteractionState.Cancelled)
            {
                RestoreInteractorCollision();
                var interactor = AliveInteractor(_currentCtx);
                interactor?.ResetToIdle();
                if (_currentCtx != null && executor is Arcatech.Lewding.SceneInteractionExecutor scene)
                {
                    if (_currentCtx.Dodged && trigger is AutoInteractionTrigger auto) auto.RearmAfterDodge();
                    scene.ResolveOutcome(_currentCtx);
                }
            }

            // Выключаем объект последним: подписчики StateChangedEvent (например, объекты
            // прогресса системы сохранений) должны успеть получить Success до OnDisable.
            if (state == InteractionState.Success && destroyAfterSuccess)
                gameObject.SetActive(false);
        }

        private void UpdateStateInInteractor(InteractionState state)
        {
            if (affectsInteractorState)
                AliveInteractor(_currentCtx)?.SetInteractionState(state);
            StateChangedEvent?.Invoke(state);
        }

        /// <summary>Интерактор контекста или null, если он не задан либо уже уничтожен Unity
        /// (например, при выгрузке сцены). Обычный `?.` уничтоженный UnityEngine.Object не отсекает.</summary>
        private static IInteractor AliveInteractor(InteractionContext ctx)
        {
            var interactor = ctx?.Interactor;
            if (interactor is UnityEngine.Object obj && obj == null) return null;
            return interactor;
        }

        public Action<InteractionState> StateChangedEvent;

        public void ForceState(ProgressItemState state)
        {
            // Если состояние уже завершено или отменено, ничего делать не нужно
            if (state != ProgressItemState.Completed) return;

            // Создаем фиктивный контекст для проигрывания эффектов.
            // Важно: Interactor может быть null при загрузке, если игрок далеко, 
            // но эффекты должны уметь это обрабатывать или мы передаем заглушку.
            var ctx = new InteractionContext
            {
                Target = entity,
                State = InteractionState.Starting
            };

            // 1. Pre-Execute Effects
            // Выполняем только те, что помечены для воспроизведения при загрузке
            if (preExecuteEffects != null)
            {
                foreach (var effect in preExecuteEffects)
                {
                    if (effect != null && effect.ReplayOnLoad)
                    {
                        effect.Play(ctx);
                    }
                }
            }

            // 2. Executor пропускаем полностью (избегаем мини-игр и логики выполнения)

            // 3. During Execute Effects
            if (duringExecuteEffects != null)
            {
                foreach (var effect in duringExecuteEffects)
                {
                    if (effect != null && effect.ReplayOnLoad)
                    {
                        effect.Play(ctx);
                    }
                }
            }

            // 4. Success Effects (так как ForceState обычно вызывается для Completed состояния в прогрессе)
            // Если логика игры подразумевает, что ForceState(Completed) означает успешное завершение в прошлом
            if (state == ProgressItemState.Completed) 
            {
                ctx.State = InteractionState.Success;
                
                if (successEffects != null)
                {
                    foreach (var effect in successEffects)
                    {
                        if (effect != null && effect.ReplayOnLoad)
                        {
                            effect.Play(ctx);
                        }
                    }
                }
                
                // Если объект должен был уничтожиться после успеха, делаем это сейчас
                if (destroyAfterSuccess)
                {
                    gameObject.SetActive(false);
                }
            }
            
            // Сбрасываем флаг исполнения, чтобы объект снова стал интерактивным (если это задумано дизайном)
            // Или оставляем _isExecuting = false, так как мы не запускали корутину
            _isExecuting = false;
        }

        #region Align

        private void AlignInteractor(InteractionContext ctx)
        {
            if (!alignInteractor || interactorAlignTransform == null) return;
            if (ctx?.Interactor?.Entity == null) return;

            var interactorEntity = ctx.Interactor.Entity;
            if (executor is Arcatech.Lewding.SceneInteractionExecutor &&
                interactorEntity.TryGetComponent(out alignedController))
                alignedController.SceneFacing = interactorAlignTransform;
            if (disableInteractorCollisionDuringPlay)
            {
                if (interactorEntity.TryGetComponent(out CharacterMovement movement))
                {
                    IgnoreStationCollider(movement);
                    movement.SetPositionAndRotation(interactorAlignTransform.position, interactorAlignTransform.rotation);
                    return;
                }

                if (interactorEntity.TryGetComponent(out Collider col))
                {
                    _alignedCollider = col;
                    _colliderWasTrigger = col.isTrigger;
                    col.isTrigger = true;
                }
            }

            interactorEntity.transform.SetPositionAndRotation(
                interactorAlignTransform.position,
                interactorAlignTransform.rotation);
        }

        private void IgnoreStationCollider(CharacterMovement movement)
        {
            var stationCollider = interactorCollisionToIgnore != null
                ? interactorCollisionToIgnore
                : GetComponent<Collider>();
            if (stationCollider == null || stationCollider.isTrigger) return;

            if (!movement.TryGetComponent(out _collisionIgnore))
                _collisionIgnore = movement.gameObject.AddComponent<InteractionCollisionIgnore>();

            _ignoredCollider = stationCollider;
            _collisionIgnore.BeginIgnoring(stationCollider);
        }

        private void RestoreInteractorCollision()
        {
            if (alignedController && alignedController.SceneFacing == interactorAlignTransform)
                alignedController.SceneFacing = null;
            alignedController = null;

            if (_collisionIgnore != null)
                _collisionIgnore.EndInteraction(_ignoredCollider);

            _collisionIgnore = null;
            _ignoredCollider = null;

            if (_alignedCollider != null)
            {
                _alignedCollider.isTrigger = _colliderWasTrigger;
                _alignedCollider = null;
            }
        }

        #endregion
    }
}
