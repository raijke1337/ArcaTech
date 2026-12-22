using Arcatech.Stats;
using UnityEngine;

namespace Arcatech.Rendering
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EntityStatsComponent))]
    public sealed class CorruptionResonanceVisuals : MonoBehaviour, IStatUpdatesViewer
    {
        [SerializeField] private AnimationCurve resonanceByCorruption = new(
            new Keyframe(0f, 0f), new Keyframe(24f, 0f), new Keyframe(25f, 0.2f),
            new Keyframe(50f, 0.5f), new Keyframe(75f, 0.8f), new Keyframe(100f, 1f));
        [SerializeField, Min(0.01f)] private float resonanceStartDistance = 5f;
        [SerializeField, Min(0f)] private float resonanceFullDistance = 2f;

        private EntityStatsComponent stats;
        private Vector3 lastPosition;

        private void Start()
        {
            stats = GetComponent<EntityStatsComponent>();
            stats.RegisterStatsViewer(this);
        }

        private void OnEnable()
        {
            if (stats) stats.RegisterStatsViewer(this);
            PushResonanceOrigin();
        }

        private void LateUpdate()
        {
            if (transform.position != lastPosition) PushResonanceOrigin();
        }

        private void OnValidate()
        {
            resonanceStartDistance = Mathf.Max(0.01f, resonanceStartDistance);
            resonanceFullDistance = Mathf.Clamp(resonanceFullDistance, 0f, resonanceStartDistance - 0.01f);
            if (Application.isPlaying && isActiveAndEnabled) PushResonanceOrigin();
        }

        private void PushResonanceOrigin()
        {
            lastPosition = transform.position;
            Shader.SetGlobalVector(ArcaShaderIds.CrystalResonanceOrigin,
                new Vector4(lastPosition.x, lastPosition.y, lastPosition.z, resonanceStartDistance));
            Shader.SetGlobalFloat(ArcaShaderIds.CrystalResonanceNear, resonanceFullDistance);
        }

        private void OnDisable()
        {
            if (stats) stats.UnregisterStatsViewer(this);
            Shader.SetGlobalFloat(ArcaShaderIds.CrystalResonance, 0f);
            Shader.SetGlobalVector(ArcaShaderIds.CrystalResonanceOrigin, Vector4.zero);
        }

        public void HandleStatsUpdate(ResourceStatType stat, float current, float max, float delta,
            EntityStatsComponent.ExpendType changeType, BaseGameEntityComponent source, bool isImmediate = false)
        {
            if (stat == ResourceStatType.Corruption)
                Shader.SetGlobalFloat(ArcaShaderIds.CrystalResonance, Mathf.Clamp01(resonanceByCorruption.Evaluate(current)));
        }

        public void SetShieldValue(ResourceStatType shieldStat, float currentValue) { }
    }
}
