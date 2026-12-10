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

        private void OnEnable()
        {
            if (!target) target = transform;
            cached = tween.GetTween(transform);
            cached.Rewind();
            if (playOnEnable)  cached.Play();
        }

        public override void Play(InteractionContext ctx)
        {
            switch (ctx.State)
            {
                case InteractionState.Success:
                    cached.Play();
                    break;
                default:
                    throw new  System.NotImplementedException();
            }
        }
    }
}