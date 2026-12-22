using Arcatech.Usables.Effects;
using UnityEngine;

namespace Arcatech.Items
{
    [CreateAssetMenu(fileName = "equipment_plugin_", menuName = "Items/Corruption Plugin")]
    public sealed class CorruptionPluginSO : EquipSO
    {
        [Header("Corruption rules")]
        [Range(0, 100)] public float minimumCorruption;
        [Range(1, 100)] public float maximumCorruption = 100f;
        public bool disablePassiveDecrease;
        [Min(0f)] public float additionalPassiveDecrease;

        [Header("Damaged armor (while moving)")]
        [Min(0f)] public float damagedArmorGain;
        [Min(0.1f)] public float damagedArmorInterval = 5f;

        [Header("Finisher")]
        public AppliedModifierEffect finisherBonus;

        [Header("Healing Station")]
        public bool useEnergyDonationMode;

        private void OnValidate()
        {
            slot = ItemSlot.Plugin;
            maximumCorruption = Mathf.Max(minimumCorruption, maximumCorruption);
        }
    }
}
