using Arcatech.Stats;
using Arcatech.Usables.Effects;
using UnityEngine;

namespace Arcatech.Lewding
{
    public enum CorruptionChangeSource
    {
        Effect,
        CrystalResonance,
        CrystalDestruction,
        Overcharge,
        DamagedArmor,
        PassiveDecrease,
        Equipment,
        Restore,
        Manual,
        Station
    }

    public sealed class CorruptionContext
    {
        private readonly EntityStatsComponent stats;
        private readonly CorruptionSettingsSO settings;
        private float pluginMinimum;
        private float pluginMaximum = 100f;
        internal CorruptionChangeSource? ActiveChangeSource { get; private set; }

        public CorruptionContext(EntityStatsComponent stats, CorruptionSettingsSO settings)
        {
            this.stats = stats;
            this.settings = settings;
            BaseMinimum = Minimum;
            BaseMaximum = Maximum;
        }

        public float Current => stats.TryGetCurrent(ResourceStatType.Corruption, out float value) ? value : 0f;
        public CorruptionStage Stage => settings.GetStage(Current);
        public float Minimum => stats.TryGetCurrentBounds(ResourceStatType.Corruption, out float min, out _) ? min : 0f;
        public float Maximum => stats.TryGetCurrentBounds(ResourceStatType.Corruption, out _, out float max) ? max : 0f;
        public float BaseMinimum { get; private set; }
        public float BaseMaximum { get; private set; }
        public float CurrentStageMinimum => Mathf.Max(Minimum, settings.GetStageMinimum(Stage));
        public float PassiveMinimum => Stage >= CorruptionStage.Three
            ? CurrentStageMinimum
            : Minimum;

        public bool SetCurrent(float value, CorruptionChangeSource source = CorruptionChangeSource.Manual)
        {
            var previous = ActiveChangeSource;
            ActiveChangeSource = source;
            try { return stats.TrySetCurrent(ResourceStatType.Corruption, value); }
            finally { ActiveChangeSource = previous; }
        }

        public bool RaiseMinimumStage(CorruptionChangeSource source = CorruptionChangeSource.Effect)
        {
            var stage = settings.GetStage(BaseMinimum);
            if (stage == CorruptionStage.Four || BaseMinimum >= BaseMaximum) return true;
            float next = Mathf.Min(settings.GetStageMinimum(stage + 1), BaseMaximum);
            return ApplyBounds(next, BaseMaximum, pluginMinimum, pluginMaximum, source: source);
        }

        public bool SetBounds(float minimum, float maximum) =>
            ApplyBounds(minimum, maximum, pluginMinimum, pluginMaximum);

        internal bool SetPluginBounds(float minimum, float maximum) =>
            ApplyBounds(BaseMinimum, BaseMaximum, minimum, maximum);

        internal bool Restore(float current, float minimum, float maximum) =>
            ApplyBounds(minimum, maximum, pluginMinimum, pluginMaximum, current, CorruptionChangeSource.Restore);

        private bool ApplyBounds(float minimum, float maximum, float equipmentMinimum, float equipmentMaximum,
            float? current = null, CorruptionChangeSource source = CorruptionChangeSource.Equipment)
        {
            if (!ValidBounds(minimum, maximum) || !ValidBounds(equipmentMinimum, equipmentMaximum)) return false;

            float effectiveMax = Mathf.Min(maximum, equipmentMaximum);
            float effectiveMin = Mathf.Min(Mathf.Max(minimum, equipmentMinimum), effectiveMax);
            var previous = ActiveChangeSource;
            ActiveChangeSource = source;
            try
            {
                if (!stats.TrySetCurrentBounds(ResourceStatType.Corruption, effectiveMin, effectiveMax, current)) return false;
            }
            finally { ActiveChangeSource = previous; }

            BaseMinimum = minimum;
            BaseMaximum = maximum;
            pluginMinimum = equipmentMinimum;
            pluginMaximum = equipmentMaximum;
            return true;
        }

        private static bool ValidBounds(float minimum, float maximum) =>
            minimum >= 0f && maximum > 0f && minimum <= maximum && maximum <= 100f;

        public bool Change(float amount, float sourceMinimum = 0f, float sourceMaximum = 100f,
            CorruptionChangeSource source = CorruptionChangeSource.Effect)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount) || sourceMinimum > sourceMaximum) return false;

            if (amount > 0f) amount *= stats.GetModifierMultiplier(ModifierParam.CorruptionGain);

            float current = Current;
            float next = amount >= 0f
                ? Mathf.Min(current + amount, Mathf.Max(current, sourceMaximum))
                : Mathf.Max(current + amount, Mathf.Min(current, sourceMinimum));
            return SetCurrent(next, source);
        }

        public bool ChangeWithinStage(float amount, CorruptionChangeSource source = CorruptionChangeSource.Effect) =>
            Change(amount, settings.GetStageMinimum(Stage), settings.GetStageMaximum(Stage), source);

        public bool ChangeUpToStage(float amount, CorruptionStage maximumStage,
            CorruptionChangeSource source = CorruptionChangeSource.Effect) =>
            Change(amount, sourceMaximum: settings.GetStageMaximum(maximumStage), source: source);

        public bool PassiveTick(float additionalDecrease = 0f) =>
            Change(-Mathf.Max(0f, settings.PassiveDecrease + additionalDecrease), PassiveMinimum,
                source: CorruptionChangeSource.PassiveDecrease);
    }
}
