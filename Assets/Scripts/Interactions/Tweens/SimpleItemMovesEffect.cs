using DG.Tweening;
using UnityEngine;

namespace Arcatech.Interactions
{
    public sealed class SimpleItemMovesEffect : InteractionEffect

    {
        [SerializeField] private bool playOnEnable = true;
        [SerializeField] SerializedDOTweener tween;
        [SerializeField] private Transform target;
        Tween cached;

        [Header("Blocking override, looped Tween will cause errors.")] [SerializeField]
        private bool blockUntilCompleted = false;

        public override bool IsBlocking => blockUntilCompleted;

        public override bool IsBlockingComplete =>
            !blockUntilCompleted || cached == null || !cached.IsActive() || cached.IsComplete();

        private void PlayTween()
        {
            // The target may have moved before this effect is triggered.
            cached ??= tween.GetTween(target ? target : transform);
            if (blockUntilCompleted && cached.Loops() == -1)
            {
                Debug.LogWarning($"Tween {cached} is infinite! {this} will not block interactions");
                blockUntilCompleted = false;
            }
            cached.Play();
        }

        private void OnEnable()
        {
            if (playOnEnable)
                PlayTween();
        }

        public override void Play(InteractionContext ctx)
        {
            switch (ctx.State)
            {
                case InteractionState.Success:
                    PlayTween();
                    break;
                default:
                    throw new  System.NotImplementedException();
            }
        }
    }
}
