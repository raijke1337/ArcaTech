using System;
using System.Collections.Generic;
using Arcatech.Stats;
using UnityEngine;

namespace Arcatech.Items
{
    /// <summary>
    /// equipSO has an item that is equipped.
    /// it might have a skill, or not
    /// </summary>
    [Serializable, CreateAssetMenu(fileName = "equipment_", menuName = "Items/Equipment")]
    public class EquipSO : ItemSO
    {
        [SerializeField] public EquipmentComponent itemPrefab;
        public ItemSlot slot;

        [Header("Costume only")]
        public SuitDurability durability = new();

        [Header("Animation")]
        [Tooltip("Стойка (клипы idle и бега), пока предмет в руках. Пусто - стойку не меняет.")]
        public WeaponStanceSO stance;


        public List <StatModifier> statModifiers = new();
        public List <PeriodicDelta> periodicDeltas = new();
        
        public override Item BuildItem(BaseGameEntityComponent owner)
        {
            return new Equipment(this, owner);
        }
        
        
    }


}
