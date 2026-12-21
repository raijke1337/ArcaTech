using Arcatech.Units;
using UnityEngine;

namespace Arcatech.Items
{
    public sealed class EquipmentSoleOffset : MonoBehaviour, IEquipmentPart
    {
        [SerializeField, Min(0f)] private float soleThickness = 0.03f;

        private Transform model;
        private float appliedHeight;

        public void OnEquip()
        {
            if (model != null)
                return;

            var owner = GetComponentInParent<EntityStateMachineComponent>(true);
            if (owner == null || owner.Animator == null || owner.Animator.transform == owner.transform)
            {
                Debug.LogWarning("EquipmentSoleOffset: не найдена отдельная модель персонажа.", this);
                return;
            }

            model = owner.Animator.transform;
            appliedHeight = soleThickness;
            model.localPosition += Vector3.up * appliedHeight;
        }

        public void OnRemove()
        {
            if (model != null)
                model.localPosition -= Vector3.up * appliedHeight;

            model = null;
        }

        private void OnDestroy() => OnRemove();

        public void TriggerState(StateMachineNotifyType notification) { }
    }
}
