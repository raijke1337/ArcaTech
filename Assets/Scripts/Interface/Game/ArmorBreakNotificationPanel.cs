using DG.Tweening;
using SpankyBoy.JuiceUI.Free;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public class ArmorBreakNotificationPanel : PanelAnimator
    {
        [SerializeField] private Image outline;
        private Tween blinking;

        [SerializeField, Min(0f)] private float cycleTime = 0.5f;

        protected override void OnEnable()
        {
            if (outline != null)
            {
                Color color = outline.color;
                color.a = 1f;
                outline.color = color;
            }

            base.OnEnable();

            if (outline == null || cycleTime <= 0f)
                return;

            float halfCycle = cycleTime / 2f;
            blinking = DOTween.Sequence()
                .Append(outline.DOFade(0f, halfCycle))
                .Append(outline.DOFade(1f, halfCycle))
                .OnKill(() => blinking = null);
        }

        protected override void OnDisable()
        {
            blinking?.Kill();
            base.OnDisable();
        }
    }
}
