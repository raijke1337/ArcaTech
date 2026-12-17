using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Interactions
{
    /// <summary>
    /// this interface is for checking if interaction can be performed
    /// </summary>
    public abstract class InteractionCondition : MonoBehaviour
    {
        protected enum ConditionOwner
        {
            Target = 0,
            Interactor = 1
        }

        [SerializeField] private List<InteractionEffect> denyEffects;
        [SerializeField, Tooltip("Учитывать IsSatisfied при выборе цели и показе подсказки.")]
        private bool affectsAvailability;

        public bool AffectsAvailability => affectsAvailability;

        /// <summary>Проверка при наведении и выборе цели. Должна быть без побочных эффектов.</summary>
        public abstract bool IsSatisfied(BaseGameEntityComponent target, BaseGameEntityComponent interactor);

        /// <summary>
        /// Запускает проверку условия. Callback ОБЯЗАН быть вызван ровно один раз —
        /// либо синхронно внутри метода, либо позже (например, после завершения QTE).
        /// </summary>
        public abstract void Check(InteractionContext ctx, UnityAction<InteractionState> callback);

        /// <summary>
        /// Вызывается пайплайном, если взаимодействие было отменено, пока проверка этого
        /// условия ещё не вернула результат. Переопределите, если проверка запускает что-то,
        /// что нужно остановить (мини-игру, таймер и т.п.).
        /// </summary>
        public virtual void CancelCheck(InteractionContext ctx) { }

        public void PlayDenyEffects(InteractionContext ctx)
        {
            foreach (var e in denyEffects) e.Play(ctx);
        }
    }
}
