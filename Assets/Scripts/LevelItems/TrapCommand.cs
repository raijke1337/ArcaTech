using System;
using UnityEngine;

namespace Arcatech.Interactions
{
    public enum TrapCommandType
    {
        Enable,
        Disable,
        PlaySequence,
        PlayStartupSequence
    }

    [Serializable]
    public sealed class TrapCommand
    {
        [SerializeField] private TrapCommandType type;
        [SerializeField, Min(0f)]
        [Tooltip("Time limit in gameplay seconds. The trap returns to its persistent mode when it expires. Zero leaves the command without a time limit.")]
        private float duration;
        [SerializeField, Tooltip("Steps used by Play Sequence.")]
        private TrapSequenceStep[] sequence = Array.Empty<TrapSequenceStep>();
        [SerializeField, Tooltip("Repeat Play Sequence. Without a time limit, it runs until another command replaces it.")]
        private bool loop;

        public TrapCommandType Type => type;
        public float Duration => duration;
        public TrapSequenceStep[] Sequence => sequence;
        public bool Loop => loop;

        public TrapCommand(TrapCommandType type, float duration = 0f, TrapSequenceStep[] sequence = null, bool loop = false)
        {
            this.type = type;
            this.duration = duration;
            this.sequence = sequence ?? Array.Empty<TrapSequenceStep>();
            this.loop = loop;
        }
    }

    [Serializable]
    public sealed class TrapSequenceStep
    {
        [Min(0), Tooltip("Duration in gameplay seconds. Zero skips the step.")]
        public int duration = 1;
        public bool enabled = true;
    }
}
