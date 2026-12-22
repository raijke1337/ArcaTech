using System.Collections.Generic;
using Arcatech.Stats;
using UnityEngine;
namespace Arcatech.Items
{

    public class Equipment : Item, IEquipmentStatsProvider,IEquippable
    {
        internal int? SuitHealth;
        internal SuitDurability Durability => ((EquipSO)Config).durability;
        public CorruptionPluginSO CorruptionPlugin => Config as CorruptionPluginSO;

        public Equipment (EquipSO cfg, BaseGameEntityComponent ow) : base (cfg,ow)
        {
            mods = new List<StatModifier>(cfg.statModifiers);
            deltas = new List<PeriodicDelta>(cfg.periodicDeltas);
            Slot =  cfg.slot;
            Stance = cfg.stance;
            DisplayItem = GameObject.Instantiate(cfg.itemPrefab,ow.transform);
            DisplayItem.gameObject.SetActive(false);
        }          
        
        public void SetItemParent(Transform pos)
        {       
            if (!DisplayItem.isActiveAndEnabled) DisplayItem.gameObject.SetActive(true);
            DisplayItem.transform.SetParent(pos.transform,false);
        }

        public EquipmentComponent DisplayItem { get; protected set; }

        /// <summary>Стойка (клипы idle и бега), пока предмет в руках. Может быть null.</summary>
        public WeaponStanceSO Stance { get; protected set; }

        private IEnumerable<StatModifier> mods;
        private IEnumerable<PeriodicDelta> deltas;
        public IEnumerable<StatModifier> GetPersistentModifiers() => mods;
        public IEnumerable<PeriodicDelta> GetPeriodicDeltas() => deltas;
        public BaseGameEntityComponent Source => Owner;

        /// <summary>
        /// called when the item is removed completely
        /// </summary>
        public virtual void OnRemove()
        {
            DisplayItem.OnRemove();
            if (Slot == ItemSlot.Costume && Owner.TryGetComponent<SuitDamageComponent>(out var suit))
                suit.Unequip(this);
        }

        public virtual void OnEquip()
        {
            if (Slot == ItemSlot.Costume && Owner.TryGetComponent<SuitDamageComponent>(out var suit))
                suit.Equip(this);
            DisplayItem.OnEquip();
        }

    }

}
