using System;
using System.Collections;
using Arcatech.Triggers;
using Arcatech.Units;
using UnityEngine;

namespace Arcatech.Interactions
{
    public sealed class TrapControllerComponent : MonoBehaviour, IPausableComponent
    {
        [SerializeField] private TriggerTrackerComponent activationArea;
        [SerializeField] private GameObject[] toggledObjects = Array.Empty<GameObject>();

        [Header("Startup Sequence")]
        [SerializeField, Tooltip("Repeats from startup. Leave empty to keep the initial trap state.")]
        private TrapSequenceStep[] startupSequence = Array.Empty<TrapSequenceStep>();
        [SerializeField, Min(0f)]
        [Tooltip("Seconds to show the danger zone within the inactive phase before activation. Zero disables the warning.")]
        private float attackWarningDuration;

        private sealed class Playback
        {
            public readonly int Version;
            public readonly float Duration;
            public double StartedAt;
            public double LastUpdate;
            public double Elapsed;

            public Playback(int version, float duration)
            {
                Version = version;
                Duration = duration;
                StartedAt = LastUpdate = Time.timeAsDouble;
            }
        }

        private TrapCommand _persistentCommand;
        private Coroutine _coroutine;
        private TriggerTrackerComponent _warningArea;
        private int _version;
        private bool _hasControlledTrap;
        private bool _initialAreaActive;
        private bool[] _initialObjectStates;

        public bool Paused { get; set; }

        private void Awake()
        {
            _initialAreaActive = activationArea != null && activationArea.Active;
            _initialObjectStates = new bool[toggledObjects.Length];
            for (int i = 0; i < toggledObjects.Length; i++)
                _initialObjectStates[i] = toggledObjects[i] != null && toggledObjects[i].activeSelf;
        }

        private void OnEnable() => RestorePersistentMode();

        private void OnDisable()
        {
            StopPlayback();
            if (_hasControlledTrap)
                SetTrapActive(false);
        }

        public void Execute(TrapCommand command)
        {
            if (command == null || !isActiveAndEnabled)
                return;

            float duration = float.IsFinite(command.Duration) && command.Duration > 0f
                ? command.Duration
                : float.PositiveInfinity;
            var sequence = command.Type switch
            {
                TrapCommandType.PlaySequence => command.Sequence,
                TrapCommandType.PlayStartupSequence => startupSequence,
                _ => null
            };
            bool loop = command.Type == TrapCommandType.PlayStartupSequence || command.Loop;

            if (!HasTimedSteps(sequence))
            {
                if (command.Type == TrapCommandType.PlaySequence)
                {
                    Debug.LogWarning("Trap sequence needs at least one step with a positive duration.", this);
                    return;
                }

                sequence = null;
            }

            if (float.IsPositiveInfinity(duration) && (sequence == null || loop))
                _persistentCommand = command;

            StartPlayback(sequence, loop, command.Type != TrapCommandType.Disable, duration);
        }

        private void RestorePersistentMode()
        {
            if (_persistentCommand != null)
                Execute(_persistentCommand);
            else if (HasTimedSteps(startupSequence))
                StartPlayback(startupSequence, loop: true, active: true, duration: float.PositiveInfinity);
            else if (_hasControlledTrap)
                SetTrapActive(_initialAreaActive, _initialObjectStates);
        }

        private void StartPlayback(TrapSequenceStep[] sequence, bool loop, bool active, float duration)
        {
            StopPlayback();
            int version = _version;
            _hasControlledTrap = true;

            if (sequence == null)
            {
                SetTrapActive(active);
                if (version != _version || float.IsPositiveInfinity(duration))
                    return;
            }

            var playback = new Playback(version, duration);
            var coroutine = StartCoroutine(sequence == null
                ? WaitForDuration(playback)
                : PlaySequence(playback, sequence, loop));
            if (version == _version)
                _coroutine = coroutine;
        }

        private IEnumerator WaitForDuration(Playback playback)
        {
            while (UpdatePlaybackTime(playback))
                yield return null;

            CompletePlayback(playback);
        }

        private void CompletePlayback(Playback playback)
        {
            if (playback.Version != _version)
                return;

            _coroutine = null;
            HideAttackWarning();
            RestorePersistentMode();
        }

        private IEnumerator PlaySequence(Playback playback, TrapSequenceStep[] sequence, bool loop)
        {
            float warningDuration = activationArea != null && float.IsFinite(attackWarningDuration)
                ? Mathf.Max(0f, attackWarningDuration)
                : 0f;
            double stepEnd = 0d;

            do
            {
                bool playedStep = false;
                for (int i = 0; i < sequence.Length; i++)
                {
                    var step = sequence[i];
                    if (step == null || step.duration <= 0)
                        continue;

                    while (Paused && UpdatePlaybackTime(playback))
                        yield return null;

                    if (!UpdatePlaybackTime(playback))
                    {
                        CompletePlayback(playback);
                        yield break;
                    }

                    playedStep = true;
                    double stepStart = stepEnd;
                    stepEnd += step.duration;
                    // Keep the original boundaries and skip any phase a long frame has already crossed.
                    if (playback.Elapsed >= stepEnd)
                        continue;

                    bool stepEnabled = step.enabled;
                    double warningAt = double.PositiveInfinity;
                    if (stepEnabled)
                    {
                        HideAttackWarning();
                    }
                    else if (warningDuration > 0f)
                    {
                        double activationAt = stepStart + GetTimeUntilActivation(sequence, i, loop);
                        if (activationAt < playback.Duration)
                            warningAt = activationAt - warningDuration;
                    }

                    SetTrapActive(stepEnabled);
                    while (UpdatePlaybackTime(playback) && playback.Elapsed < stepEnd)
                    {
                        if (!Paused && playback.Elapsed >= warningAt && _warningArea == null && activationArea != null)
                        {
                            _warningArea = activationArea;
                            _warningArea.ShowAttackWarning(immediate: true);
                        }

                        yield return null;
                    }
                }

                if (!playedStep)
                    break;
            } while (loop && UpdatePlaybackTime(playback));

            CompletePlayback(playback);
        }

        private bool UpdatePlaybackTime(Playback playback)
        {
            if (playback.Version != _version)
                return false;

            double now = Time.timeAsDouble;
            if (Paused)
                playback.StartedAt += now - playback.LastUpdate;
            playback.LastUpdate = now;
            playback.Elapsed = now - playback.StartedAt;
            return playback.Elapsed < playback.Duration;
        }

        private static bool HasTimedSteps(TrapSequenceStep[] sequence)
        {
            return sequence != null && Array.Exists(sequence, step => step != null && step.duration > 0);
        }

        private static double GetTimeUntilActivation(TrapSequenceStep[] sequence, int startIndex, bool loop)
        {
            double duration = 0d;
            int count = loop ? sequence.Length : sequence.Length - startIndex;
            for (int offset = 0; offset < count; offset++)
            {
                var step = sequence[(startIndex + offset) % sequence.Length];
                if (step == null || step.duration <= 0)
                    continue;
                if (step.enabled)
                    return duration;

                duration += step.duration;
            }

            return double.PositiveInfinity;
        }

        private void StopPlayback()
        {
            ++_version;
            var coroutine = _coroutine;
            _coroutine = null;
            if (coroutine != null)
                StopCoroutine(coroutine);
            HideAttackWarning();
        }

        private void HideAttackWarning()
        {
            if (_warningArea != null)
                _warningArea.HideAttackWarning(immediate: true);
            _warningArea = null;
        }

        private void SetTrapActive(bool active, bool[] objectStates = null)
        {
            int version = _version;
            if (activationArea != null)
                activationArea.Active = active;

            for (int i = 0; i < toggledObjects.Length; i++)
            {
                var obj = toggledObjects[i];
                bool objectActive = objectStates == null ? active : objectStates[i];
                // Keep the controller active so it can run the next step.
                if (obj == null || obj.activeSelf == objectActive || transform.IsChildOf(obj.transform))
                    continue;

                obj.SetActive(objectActive);
                if (version != _version)
                    return;
            }

            if (active && activationArea != null && activationArea.SupportsAreaCast)
                activationArea.AreaCast();
        }
    }
}
