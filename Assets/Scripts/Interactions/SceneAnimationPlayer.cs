using System;
using Arcatech.Interactions;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Arcatech.Lewding
{
    public sealed class SceneAnimationPlayer : IDisposable
    {
        private enum Phase { Enter, Loop, Exit }
        private PlayableGraph graph;
        private readonly Track body, partner;
        private SceneSession session;
        private ContentSafetyScope safety;
        private InteractionComponent interactor;
        private Phase phase;
        private int loops;
        private double time, duration, blend;
        private bool protectedPose;
        public SceneControls Controls { get; } = new();
        public bool Ready => graph.IsValid() && body.Ready && (partner == null || partner.Ready);

        public SceneAnimationPlayer(Animator player, Animator target)
        {
            graph = PlayableGraph.Create("Interaction scene");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            body = new Track(graph, player);
            if (target) partner = new Track(graph, target);
        }

        public void Begin(SceneSession value, ContentSafetyScope scope, InteractionComponent actor)
        {
            session = value;
            safety = scope;
            interactor = actor;
            StartStage();
            graph.Play();
            Sample();
        }

        private void StartStage()
        {
            var stage = session.Current;
            if (stage.Protected && safety) safety.SetSceneActive(true);
            protectedPose |= stage.Protected;
            //if (interactor) interactor.ApplySceneFace(stage.face);
            Debug.Log(
                $"[SceneFace] Stage={stage.Id}, " +
                $"Index={session.Index}, " +
                $"Face={stage.face}, " +
                $"Interactor={interactor}"
            );

            if (interactor)
                interactor.ApplySceneFace(stage.face);
            loops = 0;
            StartPhase(stage.player.enter ? Phase.Enter : Phase.Loop);
        }

        private void StartPhase(Phase next)
        {
            phase = next;
            if (next == Phase.Loop) Controls.Begin(session.Current, session.IsLastStage, session.IsEnding);
            time = 0;
            var stage = session.Current;
            duration = body.Switch(graph, stage.player, next) / (double)stage.speed;
            partner?.Switch(graph, stage.target, next);
            blend = Math.Min(stage.blendSeconds, duration * .5);
        }

        // Consume overshoot in real seconds, including across stages with different speeds.
        public bool Tick(float seconds)
        {
            double remaining = seconds * Controls.Speed;
            while (!session.Result.HasValue && time + remaining >= duration)
            {
                remaining -= duration - time;
                time = duration;
                Sample();
                if (phase == Phase.Enter) StartPhase(Phase.Loop);
                else if (phase == Phase.Loop && !Controls.EndLoop(++loops))
                {
                    time = 0;
                    blend = 0;
                }
                else if (phase == Phase.Loop && session.Current.player.exit) StartPhase(Phase.Exit);
                else
                {
                    session.Advance(Controls.ExitResult);
                    if (!session.Result.HasValue) StartStage();
                }
            }
            if (session.Result.HasValue) return true;
            time += remaining;
            Sample();
            return false;
        }

        private void Sample()
        {
            float weight = blend <= 0 ? 1 : Mathf.SmoothStep(0, 1, (float)(time / blend));
            body.Sample(time / duration, weight);
            partner?.Sample(time / duration, weight);
            graph.Evaluate(0);
            if (protectedPose && !session.Current.Protected && weight >= 1)
            {
                protectedPose = false;
                if (safety) safety.SetSceneActive(false);
            }
        }

        public void Dispose()
        {
            if (!graph.IsValid()) return;
            graph.Stop();
            graph.Destroy();
            body.Restore();
            partner?.Restore();
        }

        private sealed class Track
        {
            private readonly Animator animator;
            private readonly AnimationMixerPlayable mixer;
            private AnimationClipPlayable current;
            private int slot;
            private bool hold;
            private readonly AnimatorCullingMode culling;
            private readonly (Transform bone, Vector3 position, Quaternion rotation, Vector3 scale)[] rest;
            public bool Ready => animator && animator.isActiveAndEnabled;

            public Track(PlayableGraph graph, Animator animator)
            {
                this.animator = animator;
                if (!animator.runtimeAnimatorController)
                    rest = Array.ConvertAll(animator.GetComponentsInChildren<Transform>(true),
                        t => (t, t.localPosition, t.localRotation, t.localScale));
                culling = animator.cullingMode;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                mixer = AnimationMixerPlayable.Create(graph, 2);
                AnimationPlayableOutput.Create(graph, animator.name, animator).SetSourcePlayable(mixer);
            }

            public float Switch(PlayableGraph graph, SceneClips clips, Phase phase)
            {
                var clip = phase == Phase.Enter ? clips.enter : phase == Phase.Exit ? clips.exit : clips.loop;
                hold = !clip;
                if (hold) clip = clips.loop;
                slot = 1 - slot;
                var obsolete = mixer.GetInput(slot);
                if (obsolete.IsValid())
                {
                    graph.Disconnect(mixer, slot);
                    graph.DestroyPlayable(obsolete);
                }
                current = AnimationClipPlayable.Create(graph, clip);
                current.SetSpeed(0);
                graph.Connect(current, 0, mixer, slot);
                return clip.length;
            }

            public void Sample(double progress, float weight)
            {
                if (!mixer.GetInput(1 - slot).IsValid()) weight = 1;
                mixer.SetInputWeight(slot, weight);
                mixer.SetInputWeight(1 - slot, 1 - weight);
                current.SetTime(hold ? 0 : progress * current.GetAnimationClip().length);
            }

            public void Restore()
            {
                if (!animator) return;
                if (Ready && animator.runtimeAnimatorController) animator.Update(0);
                else if (rest != null)
                    foreach (var pose in rest)
                    {
                        if (!pose.bone) continue;
                        pose.bone.SetLocalPositionAndRotation(pose.position, pose.rotation);
                        pose.bone.localScale = pose.scale;
                    }
                animator.cullingMode = culling;
            }
        }
    }
}
