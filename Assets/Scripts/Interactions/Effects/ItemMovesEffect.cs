using Arcatech.SaveSystem;
using Arcatech.Units;
using DG.Tweening;
using UnityEngine;

namespace Arcatech.Interactions
{
    [RequireComponent(typeof(BaseGameEntityComponent))]
    public partial class ItemMovesEffect : InteractionEffect, IPausableComponent
    {
        [SerializeField] private Transform moveTargetOverride;

        private Transform MoveTarget => moveTargetOverride ? moveTargetOverride : transform;

        [SerializeField] bool runFromEnable = false;
        [SerializeField] SerializedDOTweener tween;
        Tween cached;
        bool _pause = false;
        bool toggled = false;

        public override bool ReplayOnLoad => true;

        public bool Paused
        {
            get => _pause; 
            set
            {
                if (runFromEnable)
                {
                    cached.TogglePause();
                }
                else
                {
                    if (toggled) // activated by condition
                    {
                        cached.TogglePause();
                    }
                }
            }
        }
        private void OnEnable()
        {
            cached ??= tween.GetTween(MoveTarget).Pause();
            
            if (runFromEnable)
            {
                toggled = true;
                cached.Play(); 
            }
        }


        public override void Play(InteractionContext ctx)
        {
            if (ctx.State != InteractionState.Success) return;
            if (!runFromEnable) 
                cached.Play();
            toggled = true;
        }

    }

}
