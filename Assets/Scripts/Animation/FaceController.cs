using UnityEngine;
using UnityEngine.Serialization;

namespace Arcatech
{
    [DisallowMultipleComponent]
    public sealed class FaceController : MonoBehaviour
    {
        [SerializeField] private Animator faceAnimator;
        [FormerlySerializedAs("startingIdle")]
        [SerializeField] private AnimationClip idle;

        internal SkinnedMeshRenderer FaceRenderer => faceAnimator ? faceAnimator.GetComponent<SkinnedMeshRenderer>() : null;

        private AnimationClip idleOverride;
        private AnimationClip background;
        private AnimationClip Idle => idleOverride ? idleOverride : idle;
        private AnimationClip Background => background ? background : Idle;
        internal AnimationClip BackgroundOverride => background;
        internal int BackgroundVersion { get; private set; }
        private float remaining;
        private int currentPriority;
        private float returnFade;

        public bool Play(AnimationClip clip, int priority = 0, float fade = .05f, float duration = 0f)
        {
            if (remaining > 0 && priority < currentPriority) return false;
            float seconds = duration > 0 ? duration : clip ? clip.length : 0;
            if (seconds <= 0 || !Show(clip, Mathf.Min(fade, seconds * .5f))) return false;
            remaining = seconds;
            currentPriority = priority;
            returnFade = fade;
            return true;
        }

        public bool SetBase(AnimationClip clip, float fade = .1f)
        {
            // The generic idle action releases the previous background expression.
            if (clip && clip == idle) return ResetFace(fade);
            if (!CanShow(clip)) return false;
            background = clip;
            BackgroundVersion++;
            if (remaining <= 0) Show(clip, fade);
            return true;
        }

        public void SetIdleOverride(AnimationClip clip, float fade = .1f)
        {
            if (idleOverride == clip) return;
            idleOverride = clip;
            if (!background && remaining <= 0) Show(Idle, fade);
        }

        // Leaving a background state must not interrupt a higher priority reaction.
        public bool ResetFace(float fade = .1f)
        {
            if (!CanShow(Idle)) return false;
            background = null;
            BackgroundVersion++;
            if (remaining <= 0) Show(Idle, fade);
            return true;
        }

        private bool CanShow(AnimationClip clip) =>
            clip && isActiveAndEnabled && faceAnimator && faceAnimator.isActiveAndEnabled &&
            faceAnimator.runtimeAnimatorController &&
            faceAnimator.HasState(0, Animator.StringToHash("Base Layer." + clip.name));

        private bool Show(AnimationClip clip, float fade)
        {
            if (!CanShow(clip)) return false;
            faceAnimator.CrossFadeInFixedTime("Base Layer." + clip.name, Mathf.Max(0, fade), 0, 0f);
            return true;
        }

        private void Update()
        {
            if (remaining <= 0 || !faceAnimator || !faceAnimator.isActiveAndEnabled) return;
            remaining -= Time.deltaTime * faceAnimator.speed;
            if (remaining <= 0) Show(Background, returnFade);
        }

        private void OnEnable()
        {
            if (idleOverride) Show(Background, 0f);
        }

        private void OnDisable()
        {
            remaining = 0;
            background = null;
            BackgroundVersion++;
        }
    }
}
