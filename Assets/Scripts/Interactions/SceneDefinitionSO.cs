using System;
using UnityEngine;

namespace Arcatech.Lewding
{
    public enum SceneContent { Safe, Suggestive, Explicit }
    public enum SceneControlMode { Automatic, LoopsThenEscape, GaugeThenEscape, GaugeThenAdvance, LoopsThenExit }

    [Serializable]
    public sealed class SceneStage
    {
        [SerializeField] private string id;
        [SerializeField] private CorruptionStage minimumCorruption = CorruptionStage.One;
        [SerializeField] private SceneContent content = SceneContent.Suggestive;
        public SceneClips player = new();
        public SceneClips target = new();
        public Actions.SerializedFaceResult face;
        [Min(1)] public int cycles = 3;
        [Min(.01f)] public float speed = 1f;
        [Min(0)] public float blendSeconds = .1f;
        public SceneControlMode controls;
        [Min(.1f)] public float escapeSeconds = 2f;
        [Min(.1f)] public float sweepSeconds = 1.25f;
        [Range(.1f, .9f)] public float zoneCenter = .6f;
        [Range(.1f, .8f)] public float zoneWidth = .3f;
        [Min(.1f)] public float holdSeconds = 1.5f;
        [Range(1, 2)] public float boost = 1.15f;

        public string Id => id;
        public CorruptionStage MinimumCorruption => minimumCorruption;
        public bool Protected => content != SceneContent.Safe;
        internal bool Valid => player != null && player.Valid && target != null &&
            (!target.Any || (target.Valid && (!target.enter || player.enter) && (!target.exit || player.exit))) &&
            cycles > 0 && speed > 0 && float.IsFinite(speed) && blendSeconds >= 0 && float.IsFinite(blendSeconds);
    }

    [Serializable]
    public sealed class SceneClips
    {
        public AnimationClip enter, loop, exit;
        internal bool Any => enter || loop || exit;
        internal bool Valid => Usable(loop) && (!enter || Usable(enter)) && (!exit || Usable(exit));
        private static bool Usable(AnimationClip clip) => clip && !clip.legacy && clip.length > 0;
    }

    [CreateAssetMenu(menuName = "Game/Interactions/Scene Definition")]
    public sealed class SceneDefinitionSO : ScriptableObject
    {
        [SerializeField] private string sceneId;
        [SerializeField] private SceneStage[] stages = Array.Empty<SceneStage>();
        public string SceneId => sceneId;
        internal bool NeedsControls(int count)
        {
            for (int i = 0; i < count; i++)
                if (stages[i].controls != SceneControlMode.Automatic) return true;
            return false;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (stages == null) return;
            for (int i = 0; i < stages.Length; i++)
            {
                var stage = stages[i];
                // Unity can zero-initialize inline objects when growing a serialized array.
                if (stage == null || (string.IsNullOrEmpty(stage.Id) && stage.speed == 0 &&
                    stage.cycles <= 1 && stage.blendSeconds == 0 && !stage.face &&
                    stage.player?.Any != true && stage.target?.Any != true))
                    stages[i] = new SceneStage();
            }
        }
#endif

        public bool TryStart(CorruptionStage level, out SceneSession session)
        {
            session = null;
            if (string.IsNullOrWhiteSpace(sceneId) || stages == null) return false;
            int count = 0;
            var previous = CorruptionStage.One;
            for (int i = 0; i < stages.Length; i++)
            {
                var stage = stages[i];
                if (stage == null || string.IsNullOrWhiteSpace(stage.Id) ||
                    stage.MinimumCorruption < previous || stage.MinimumCorruption > CorruptionStage.Four ||
                    !stage.Valid || (i > 0 && stage.target.Any != stages[0].target.Any)) return false;
                for (int j = 0; j < i; j++)
                    if (stages[j].Id == stage.Id) return false;
                previous = stage.MinimumCorruption;
                if (previous <= level) count++;
            }
            if (count == 0) return false;
            session = new SceneSession(stages, count);
            return true;
        }
    }
}
