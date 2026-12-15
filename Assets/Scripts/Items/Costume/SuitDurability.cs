using System;
using UnityEngine;

namespace Arcatech.Items
{
    [Serializable]
    public sealed class SuitDurability
    {
        [Min(2)] public int maxHealth = 100;
        [Min(1), Tooltip("Damaged at or below this HP")] public int damagedAt = 50;
        [Min(0), Tooltip("Destroyed at or below this HP")] public int destroyedAt;

        public int Max => Mathf.Max(2, maxHealth);
        public int Damaged => Mathf.Clamp(damagedAt, 1, Max - 1);
        public int Destroyed => Mathf.Clamp(destroyedAt, 0, Damaged - 1);

        public SuitDamageStage StageAt(int hp) => hp <= Destroyed ? SuitDamageStage.Destroyed
            : hp <= Damaged ? SuitDamageStage.Damaged : SuitDamageStage.Intact;

        public int HealthAt(SuitDamageStage stage) => stage switch
        {
            SuitDamageStage.Destroyed => Destroyed,
            SuitDamageStage.Damaged => Damaged,
            _ => Max
        };
    }
}
