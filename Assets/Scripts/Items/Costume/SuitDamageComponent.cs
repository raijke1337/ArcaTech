using System;
using System.Collections.Generic;
using Arcatech.Units;
using Arcatech.Usables.Effects;
using KBCore.Refs;
using UnityEngine;

namespace Arcatech.Items
{
    public enum SuitDamageStage
    {
        Intact = 0,    // Целый
        Damaged = 1,   // Повреждённый
        Destroyed = 2  // Разрушенный
    }

    /// <summary>
    /// Хранит стадию повреждения костюма персонажа (диздок NSFW-механики, "Повреждение костюма").
    /// Визуал обновляется отдельно в момент отрыва деталей.
    /// Эффекты стадий накладываются через обычный пайплайн эффектов (EffectFactory -> EntityEffectController).
    /// Источники повреждений (провал QTE, телеграфированные атаки) вызывают Damage(); ремонтные станции — Repair().
    /// </summary>
    [RequireComponent(typeof(EffectsReceiverComponent))]
    public partial class SuitDamageComponent : ValidatedMonoBehaviour, IKillableComponent, IStateAugmentor
    {
        [SerializeField, Self] private BaseGameEntityComponent entity;
        [SerializeField, Self] private EffectsReceiverComponent receiver;

        [SerializeField] private SuitDamageStage startingStage = SuitDamageStage.Intact;

        [Header("Эффекты стадий (заменяют друг друга, не суммируются)")]
        [Tooltip("Эффекты должны быть с infiniteDuration = true, иначе истекут сами по таймеру.")]
        [SerializeField] private BaseAppliedEffect[] intactEffects;
        [SerializeField] private BaseAppliedEffect[] damagedEffects;
        [SerializeField] private BaseAppliedEffect[] destroyedEffects;

        private readonly EffectFactory _factory = new();
        private readonly List<ActiveEffectInstance> _live = new();

        private SuitDamageStage _stage;
        private bool _started;
        private bool _reapplyPending;

        public SuitDamageStage Stage => _stage;

        /// <summary> (предыдущая стадия, новая стадия) </summary>
        public event Action<SuitDamageStage, SuitDamageStage> StageChanged = delegate { };

        private Equipment _equipment;
        private EquipmentCostumeDamageVisuals _visuals;
        private static readonly SuitDurability Defaults = new();
        private SuitDurability Durability => _equipment?.Durability ?? Defaults;
        public int MaxHealth => _equipment == null ? 0 : Durability.Max;
        public int Health => _equipment?.SuitHealth ?? 0;
        public int DamagedHealth => Durability.Damaged;
        public int DestroyedHealth => Durability.Destroyed;
        public Sprite SuitIcon => _equipment?.Description?.Picture;
        internal string CostumeID => _equipment?.ID;
        internal int RecoveryHealth => Stage == SuitDamageStage.Destroyed ? Durability.Damaged : Health;
        internal void RestoreHealth(int health) => ChangeHealth(health, false);
        public event Action<int, int> HealthChanged;
        public event Action<int, int> DamageTaken;

        internal void Equip(Equipment equipment)
        {
            FinishReaction();
            _equipment = equipment;
            equipment.SuitHealth = Mathf.Clamp(equipment.SuitHealth ?? Durability.HealthAt(startingStage), 0, MaxHealth);
            SetStageInternal(Durability.StageAt(Health));
            HealthChanged?.Invoke(Health, MaxHealth);
        }

        internal void Unequip(Equipment equipment)
        {
            if (_equipment != equipment) return;
            FinishReaction();
            _equipment = null;
            SetStageInternal(SuitDamageStage.Intact);
            HealthChanged?.Invoke(0, 0);
        }

        internal void Bind(EquipmentCostumeDamageVisuals visuals)
        {
            _visuals = visuals;
            visuals.Apply(Stage);
        }

        internal void Unbind(EquipmentCostumeDamageVisuals visuals)
        {
            if (_visuals == visuals) _visuals = null;
        }

        private void Awake()
        {
            if (_equipment == null) _stage = startingStage;
        }

        private void Start()
        {
            _started = true;
            ApplyStageEffects(_stage);
        }

        private void Update()
        {
            // после воскрешения контроллер эффектов мог быть очищен — накладываем эффекты стадии заново
            if (!_reapplyPending) return;
            _reapplyPending = false;
            ApplyStageEffects(_stage);
        }

        private void OnDestroy()
        {
            ClearLiveEffects();
        }

        public bool Damage(int points) => Damage(points, true);
        public bool Damage(int points, bool playAnimation) =>
            ChangeHealth(Health - Mathf.Max(0, points), true, playAnimation);
        public bool Repair(int points) => ChangeHealth(Health + Mathf.Clamp(points, 0, MaxHealth - Health), false);
        public bool FullRepair() => Repair(MaxHealth);
#if UNITY_EDITOR
        public bool ReactionInProgress => CurrentReaction != null;

        public void TestReaction(bool destroy)
        {
            if (!Application.IsPlaying(gameObject) || !isActiveAndEnabled || _equipment == null || ReactionInProgress) return;
            SetStage(destroy ? SuitDamageStage.Damaged : SuitDamageStage.Intact);
            Damage(Health - (destroy ? Durability.Destroyed : Durability.Damaged));
        }
#endif
        public bool RestoreBetweenLevels() => Stage == SuitDamageStage.Destroyed && SetStage(SuitDamageStage.Damaged);
        public bool SetStage(SuitDamageStage stage) => ChangeHealth(Durability.HealthAt(stage), false);

        private bool ChangeHealth(int value, bool damage, bool playAnimation = false)
        {
            if (_equipment == null) return false;
            int previous = Health;
            value = Mathf.Clamp(value, 0, MaxHealth);
            if (previous == value) return false;
            _equipment.SuitHealth = value;
            Debug.Log($"[Armor] {_equipment.ID}: {previous} -> {value}/{MaxHealth} HP", this);
            var next = Durability.StageAt(value);
            if (next != Stage)
            {
                SetStageInternal(next);
                if (damage && playAnimation) QueueReaction();
                else if (damage) _visuals?.BreakTo(Stage);
                else
                {
                    FinishReaction();
                    _visuals?.Apply(Stage);
                }
            }
            HealthChanged?.Invoke(value, MaxHealth);
            if (damage && previous > value) DamageTaken?.Invoke(previous - value, MaxHealth);
            return true;
        }

        private void SetStageInternal(SuitDamageStage stage)
        {
            var previous = _stage;
            if (previous == stage) return;
            _stage = stage;
            if (_started) ApplyStageEffects(stage);
            StageChanged.Invoke(previous, stage);
        }

        private BaseAppliedEffect[] EffectsFor(SuitDamageStage stage) => stage switch
        {
            SuitDamageStage.Intact => intactEffects,
            SuitDamageStage.Damaged => damagedEffects,
            SuitDamageStage.Destroyed => destroyedEffects,
            _ => null
        };

        private void ApplyStageEffects(SuitDamageStage stage)
        {
            ClearLiveEffects();

            var defs = EffectsFor(stage);
            if (defs == null || defs.Length == 0) return;

            var controller = receiver.Controller;
            var pos = transform.position;
            foreach (var def in defs)
            {
                if (def == null) continue;
                var instance = _factory.Create(def, entity);
                controller.AddEffect(instance, entity, receiver, pos, Quaternion.identity);
                _live.Add(instance); // если стакер отклонил эффект, RemoveEffect его просто проигнорирует
            }
        }

        private void ClearLiveEffects()
        {
            if (_live.Count == 0) return;
            var controller = receiver != null ? receiver.Controller : null;
            if (controller != null)
                foreach (var instance in _live)
                    controller.RemoveEffect(instance);
            _live.Clear();
        }

        // Смерть очищает контроллер эффектов сама; при воскрешении порядок вызовов компонентов не определён,
        // поэтому перенакладываем эффекты в следующем Update.
        public void SetKilled(IKillerComponent component, bool value)
        {
            if (value)
            {
                FinishReaction();
                _live.Clear();
            }
            else
                _reapplyPending = true;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            Validate(intactEffects, nameof(intactEffects));
            Validate(damagedEffects, nameof(damagedEffects));
            Validate(destroyedEffects, nameof(destroyedEffects));
        }

        private void Validate(BaseAppliedEffect[] defs, string label)
        {
            if (defs == null) return;
            foreach (var d in defs)
                if (d != null && !d.infiniteDuration)
                    Debug.LogWarning($"{nameof(SuitDamageComponent)}: эффект '{d.name}' ({label}) не бесконечный — " +
                                     "он истечёт по таймеру, не дожидаясь смены стадии.", this);
        }
    }
}
