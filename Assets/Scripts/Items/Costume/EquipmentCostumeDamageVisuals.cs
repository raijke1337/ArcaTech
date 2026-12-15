using Arcatech.Units;
using UnityEngine;

namespace Arcatech.Items
{
    /// <summary>
    /// Часть префаба костюма: отключает назначенные куски брони (GameObject) в зависимости от стадии повреждения.
    /// Списки КУМУЛЯТИВНЫЕ: на стадии "Разрушенный" скрыты куски из списков "Повреждённый" и "Разрушенный".
    /// Регистрируется у владельца при экипировке и возвращает куски при снятии.
    /// </summary>
    public class EquipmentCostumeDamageVisuals : MonoBehaviour, IEquipmentPart
    {
        [Tooltip("Скрываются на стадии «Повреждённый» и «Разрушенный»")]
        [SerializeField] private GameObject[] hiddenWhenDamaged;

        [Tooltip("Дополнительно скрываются на стадии «Разрушенный»")]
        [SerializeField] private GameObject[] hiddenWhenDestroyed;

        private SuitDamageComponent _suit;
        private bool _equipped;

        public void OnEquip()
        {
            if (_equipped) return;

            // DisplayItem на момент экипировки неактивен, поэтому includeInactive = true
            _suit = GetComponentInParent<SuitDamageComponent>(true);
            if (_suit == null)
            {
                Debug.LogWarning($"{nameof(EquipmentCostumeDamageVisuals)}: у владельца нет SuitDamageComponent", this);
                return;
            }

            _suit.Bind(this);
            _equipped = true;
        }

        public void OnRemove()
        {
            if (!_equipped) return;
            Unsubscribe();
            Apply(SuitDamageStage.Intact); // снятый костюм не должен остаться «рваным» в инвентаре
            _equipped = false;
        }

        public void TriggerState(StateMachineNotifyType notification)
        { }

        private void OnDestroy() => Unsubscribe();

        private void Unsubscribe()
        {
            if (_suit != null) _suit.Unbind(this);
            _suit = null;
        }

        [SerializeField] private DestructionVisualsComponent destruction;
        private SuitDamageStage _shown;

        internal void BreakTo(SuitDamageStage stage)
        {
            if (_shown < SuitDamageStage.Damaged && stage >= SuitDamageStage.Damaged)
                Release(hiddenWhenDamaged);
            if (_shown < SuitDamageStage.Destroyed && stage == SuitDamageStage.Destroyed)
                Release(hiddenWhenDestroyed);
            Apply(stage);
        }

        private void Release(GameObject[] parts)
        {
            if (parts == null) return;
            foreach (var part in parts)
            {
                if (!part || !part.activeInHierarchy) continue;
                var emitter = part.GetComponent<DestructionVisualsComponent>() ?? destruction;
                if (emitter) emitter.Shatter(part, _suit.transform.position);
            }
        }

        internal void Apply(SuitDamageStage stage)
        {
            _shown = stage;
            SetActive(hiddenWhenDamaged, stage < SuitDamageStage.Damaged);
            SetActive(hiddenWhenDestroyed, stage < SuitDamageStage.Destroyed);
        }

        private static void SetActive(GameObject[] objects, bool value)
        {
            if (objects == null) return;
            foreach (var go in objects)
                if (go != null) go.SetActive(value);
        }
    }
}
