using UnityEngine;
using Arcatech.Interactions;

namespace Arcatech.Lewding
{
    public enum ScenePrompt { Hidden, Gauge, TimedEscape, FreeEscape }

    public sealed class SceneControls
    {
        private SceneStage stage;
        private bool last;
        private float elapsed;
        private bool requiresRelease;
        private bool wasCharging;

        // The zone moves opposite to the marker around the configured center.
        private float ZoneWidth => Mathf.Clamp(stage.zoneWidth, .1f, .8f);
        private float ZoneCenter
        {
            get
            {
                float half = ZoneWidth * .5f;
                float center = Mathf.Clamp(stage.zoneCenter, half, 1f - half);
                float amplitude = Mathf.Min(center - half, 1f - half - center);
                // Keep some movement even when the configured center is at an edge.
                float travel = Mathf.Max(amplitude, (1f - ZoneWidth) * .25f);
                float midpoint = Mathf.Clamp(center, half + travel, 1f - half - travel);
                return midpoint + (1f - 2f * Marker) * travel;
            }
        }
        public ScenePrompt Prompt { get; private set; }
        public bool Advance { get; private set; }
        public InteractionState? ExitResult { get; private set; }
        public float Marker { get; private set; }
        public float Progress { get; private set; }
        public float Low => ZoneCenter - ZoneWidth * .5f;
        public float High => Low + ZoneWidth;
        public bool Charging { get; private set; }
        public float Speed => Charging ? stage.boost : 1;

        private bool ending;
        public void Begin(SceneStage value, bool atLimit, bool isEnding = false)
        {
            ending = isEnding;
            stage = value;
            last = atLimit;
            elapsed = Marker = Progress = 0;
            Advance = Charging = false;
            ExitResult = null;
            requiresRelease = wasCharging = false;
            Prompt = value.controls is SceneControlMode.GaugeThenEscape or SceneControlMode.GaugeThenAdvance
                ? ScenePrompt.Gauge : ScenePrompt.Hidden;
        }

        private void ShowEscape()
        {
            Prompt = last || stage.controls == SceneControlMode.LoopsThenExit
                ? ScenePrompt.FreeEscape : ScenePrompt.TimedEscape;
            Progress = 1;
        }

        public bool EndLoop(int cycles)
        {
            if (stage.controls == SceneControlMode.Automatic ||
                (ending && !last && stage.controls is SceneControlMode.LoopsThenEscape or SceneControlMode.LoopsThenExit))
                return cycles >= stage.cycles;
            if (Advance || ExitResult.HasValue) return true;
            if (Prompt == ScenePrompt.Hidden && cycles >= stage.cycles) ShowEscape();
            return false;
        }

        public void Tick(float dt, bool held, bool pressed)
        {
            Charging = false;
            if (dt <= 0 || Prompt == ScenePrompt.Hidden) return;
            if (Prompt == ScenePrompt.Gauge)
            {
                elapsed += dt;
                Marker = Mathf.PingPong(elapsed / Mathf.Max(.1f, stage.sweepSeconds), 1);
                bool inside = Marker >= Low && Marker <= High;

                // A hold can charge during one continuous overlap only.
                // Once that overlap ends, a release is required before charging again.
                if (!held) requiresRelease = false;
                else if (wasCharging && !inside) requiresRelease = true;

                Charging = held && inside && !requiresRelease;
                wasCharging = Charging;
                if (Charging) Progress += dt / Mathf.Max(.1f, stage.holdSeconds);
                Progress = Mathf.Clamp01(Progress);
                if (Progress < 1) return;
                Charging = false;
                if ((ending || stage.controls == SceneControlMode.GaugeThenAdvance) && !last) Advance = true;
                else ShowEscape();
            }
            else if (pressed)
                ExitResult = Prompt == ScenePrompt.TimedEscape ? InteractionState.Cancelled : InteractionState.Success;
            else if (Prompt == ScenePrompt.TimedEscape)
            {
                Progress -= dt / Mathf.Max(.1f, stage.escapeSeconds);
                Advance = Progress <= 0;
                Progress = Mathf.Clamp01(Progress);
            }
            if (Advance || ExitResult.HasValue) Prompt = ScenePrompt.Hidden;
        }
    }
}
