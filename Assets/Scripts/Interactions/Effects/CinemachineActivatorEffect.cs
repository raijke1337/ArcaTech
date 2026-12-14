using System.Collections;
using Arcatech.SaveSystem;
using Unity.Cinemachine;
using UnityEngine;

namespace Arcatech.Interactions
{
    public class CinemachineActivatorEffect : InteractionEffect
    {
        [SerializeField] private CinemachineCamera cameraToActivate;
        
        [SerializeField] InteractionState enableState;
        [SerializeField] InteractionState disableState;
        public override void Play(InteractionContext ctx)
        {
            if (ctx.State == enableState) cameraToActivate.enabled = true;
            if (ctx.State == disableState) cameraToActivate.enabled = false;
        }

    }
}