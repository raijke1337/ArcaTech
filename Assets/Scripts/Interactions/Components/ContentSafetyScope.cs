using System.Collections.Generic;
using Arcatech.Rendering;
using Arcatech.SaveSystem;
using UnityEngine;

namespace Arcatech.Interactions
{
    /// <summary>Lifetime of the Content Safety effect for one interaction executor.</summary>
    [DisallowMultipleComponent]
    public sealed class ContentSafetyScope : MonoBehaviour
    {
        [SerializeField] private bool includeInteractor = true;
        [SerializeField] private bool includeTarget = true;
        [SerializeField] private ContentSafetyVisuals[] additionalParticipants;

        private readonly HashSet<ContentSafetyVisuals> participants = new();
        private SaveManager settings;
        private InteractionExecutor executor;
        private bool sceneActive;

        public void Begin(InteractionContext context, bool protectedPhase = true)
        {
            End();
            if (!isActiveAndEnabled) return;
            executor = GetComponent<InteractionExecutor>();

            if (includeInteractor) AddEntity(context?.Interactor?.Entity);
            if (includeTarget) AddEntity(context?.Target);
            if (additionalParticipants != null)
                foreach (var participant in additionalParticipants)
                    if (participant) participants.Add(participant);

            settings = SaveManager.Instance;
            settings.StreamerModeChanged += OnStreamerModeChanged;
            SetSceneActive(protectedPhase);
        }

        /// <summary>Use when an executor switches between safe and protected phases.</summary>
        public void SetSceneActive(bool active)
        {
            sceneActive = active;
            OnStreamerModeChanged(settings && settings.StreamerMode);
        }

        private void AddEntity(BaseGameEntityComponent entity)
        {
            if (!entity) return;
            if (!entity.TryGetComponent(out ContentSafetyVisuals visuals))
                visuals = entity.gameObject.AddComponent<ContentSafetyVisuals>();
            participants.Add(visuals);
        }

        private void OnStreamerModeChanged(bool enabled)
        {
            foreach (var participant in participants)
            {
                if (!participant) continue;
                if (enabled && sceneActive) participant.Acquire(this);
                else participant.Release(this);
            }
        }

        public void End()
        {
            if (settings) settings.StreamerModeChanged -= OnStreamerModeChanged;
            settings = null;
            executor = null;
            SetSceneActive(false);
            participants.Clear();
        }

        private void LateUpdate()
        {
            if (!ReferenceEquals(executor, null) && (!executor || !executor.isActiveAndEnabled)) End();
        }

        private void OnDisable() => End();
    }
}
