using Arcatech.Managers;
using Arcatech.MiniGames;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech.Interactions
{
    public sealed class QuickTimeEventCondition : InteractionCondition
    {
        [SerializeField] private MiniGameBase prefab;
        private UnityAction<InteractionState> _cb;
        private MiniGameBase running;
        [SerializeField] private bool invertResult = false; // used for cases where player failure starts the interaction (like enemy grabs)
        public override bool IsSatisfied(BaseGameEntityComponent target, BaseGameEntityComponent interactor)
        {
            return true;
        }

        public override void Check(InteractionContext ctx, UnityAction<InteractionState> callback)
        {
            _cb = callback;
            running = GameInterfaceManager.Instance.StartQuickTime(prefab, result =>
            {
                if (_cb != callback) return;
                running = null;
                ctx.Dodged = invertResult && result == InteractionState.Success;
                HandleGameResult(result);
            });
        }

        private void HandleGameResult(InteractionState result)
        {
            var cb = _cb;
            _cb = null;
            var newResult = result;
            if (invertResult && result != InteractionState.Cancelled)
            {
                newResult = result == InteractionState.Success?
                    InteractionState.Failure :
                    InteractionState.Success;
            }
            cb?.Invoke(newResult);
        }

        public override void CancelCheck(InteractionContext ctx)
        {
            _cb = null;
            if (running) running.CancelQuickTime();
            running = null;
        }
    }
}
