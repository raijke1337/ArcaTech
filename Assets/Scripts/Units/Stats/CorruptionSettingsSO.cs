using AYellowpaper.SerializedCollections;
using UnityEngine;

namespace Arcatech.Lewding
{
    [CreateAssetMenu(fileName = "CorruptionSettings", menuName = "Game/Corruption settings")]
    public sealed class CorruptionSettingsSO : ScriptableObject
    {
        [SerializeField, Range(1, 98)] private int stageTwoThreshold = 25;
        [SerializeField, Range(2, 99)] private int stageThreeThreshold = 50;
        [SerializeField, Range(3, 100)] private int stageFourThreshold = 75;
        [SerializeField, Min(0.1f)] private float passiveInterval = 20f;
        [SerializeField, Min(0f)] private float passiveDecrease = 1f;
        [SerializeField, Min(0.1f)] private float resonanceInterval = 3f;
        [SerializeField, Min(0f)] private float resonanceGain = 1f;

        [Space, Header("Faces")] [SerializeField]
        private SerializedDictionary<CorruptionStage, AnimationClip> facesDict = new();
        [Header("Idle poses")]
        [SerializeField] private SerializedDictionary<CorruptionStage, AnimationClip> idleClips = new();
        public float PassiveInterval => Mathf.Max(0.1f, passiveInterval);
        public float PassiveDecrease => Mathf.Max(0f, passiveDecrease);
        public float ResonanceInterval => Mathf.Max(0.1f, resonanceInterval);
        public float ResonanceGain => Mathf.Max(0f, resonanceGain);

        public CorruptionStage GetStage(float value)
        {
            if (value >= stageFourThreshold) return CorruptionStage.Four;
            if (value >= stageThreeThreshold) return CorruptionStage.Three;
            return value >= stageTwoThreshold ? CorruptionStage.Two : CorruptionStage.One;
        }

        public bool TryGetFacialExpression(CorruptionStage stage, out AnimationClip clip) => facesDict.TryGetValue(stage, out clip);
        public bool TryGetIdleClip(CorruptionStage stage, out AnimationClip clip) => idleClips.TryGetValue(stage, out clip);
        public float GetStageMinimum(CorruptionStage stage)
        {
            switch (stage)
            {
                case CorruptionStage.Two: return stageTwoThreshold;
                case CorruptionStage.Three: return stageThreeThreshold;
                case CorruptionStage.Four: return stageFourThreshold;
                default: return 0f;
            }
        }

        public float GetStageMaximum(CorruptionStage stage)
        {
            switch (stage)
            {
                case CorruptionStage.One: return stageTwoThreshold - 1f;
                case CorruptionStage.Two: return stageThreeThreshold - 1f;
                case CorruptionStage.Three: return stageFourThreshold - 1f;
                default: return 100f;
            }
        }

        private void OnValidate()
        {
            stageTwoThreshold = Mathf.Clamp(stageTwoThreshold, 1, 98);
            stageThreeThreshold = Mathf.Clamp(stageThreeThreshold, stageTwoThreshold + 1, 99);
            stageFourThreshold = Mathf.Clamp(stageFourThreshold, stageThreeThreshold + 1, 100);
        }
    }

    public enum CorruptionStage
    {
        One = 1,
        Two = 2,
        Three = 3,
        Four = 4
    }
}
