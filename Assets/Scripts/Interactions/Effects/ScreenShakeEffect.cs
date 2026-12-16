using ArcaTech.UI;
using UnityEngine;

namespace Arcatech.Interactions
{
    public sealed class ScreenShakeEffect : InteractionEffect
    {
        [SerializeField, Min(0f)] private float amplitudeMultiplier = 0.4f;
        [SerializeField, Min(0f)] private float duration = 0.2f;

        public override void Play(InteractionContext ctx)
        {
            if (amplitudeMultiplier > 0f)
                GlitchController.Instance.ShakeOnly(amplitudeMultiplier, duration);
        }
    }
}
