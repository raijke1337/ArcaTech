using Arcatech.Items;
using KBCore.Refs;
using UnityEngine;

namespace Arcatech.Units.Control
{
    /// <summary>
    /// Подменяет клипы idle и бега под оружие в руках через AnimatorOverrideController.
    /// Стейты и переходы машины состояний не меняются: подменяются только клипы внутри них.
    /// Стойку сообщает EntityInventoryDrawerComponent (HeldStanceChanged).
    /// </summary>
    public class StanceClipSwitcher : ValidatedMonoBehaviour
    {
        [SerializeField, Child] private Animator animator;
        [SerializeField, Self] private EntityInventoryDrawerComponent drawer;
        [SerializeField] private StanceSlotMap slotMap;

        private AnimatorClipOverrides _overrides;
        private WeaponStanceSO _current;
        private AnimationClip _unarmedIdle;
        private bool _initialized;

        public WeaponStanceSO CurrentStance => _current;

        private void Awake() => Initialize();

        private void OnEnable()
        {
            Initialize();
            if (drawer == null) return;

            drawer.HeldStanceChanged += SetStance;
            SetStance(drawer.HeldStance);   // событие могло прийти раньше подписки
        }

        private void Start()
        {
            if (drawer != null && !drawer.HandPlacesConfigured)
            {
                Debug.LogWarning(
                    $"[{name}] у EntityInventoryDrawerComponent не заполнен handPlaces: стойка меняться не будет.", this);
            }
        }

        private void OnDisable()
        {
            if (drawer != null) drawer.HeldStanceChanged -= SetStance;
        }

        private void Initialize()
        {
            if (_initialized) return;

            if (animator == null || slotMap == null)
            {
                Debug.LogWarning($"[{name}] не заданы animator или slotMap.", this);
                return;
            }

            _overrides = AnimatorClipOverrides.For(animator);
            _initialized = _overrides != null;
        }

        /// <summary>
        /// null - стойка без оружия (оригинальные клипы).
        /// </summary>
        public void SetStance(WeaponStanceSO stance)
        {
            Initialize();
            if (!_initialized || stance == _current) return;
            _current = stance;

            foreach (var entry in slotMap.Entries)
            {
                // The weapon leaves the hand mid-clip. Keep this slot until the next armed stance.
                if (entry.slot == StanceSlot.Sheathe && stance == null) continue;
                AnimationClip replacement = null;
                if (stance != null) stance.TryGetClip(entry.slot, out replacement);
                if (entry.slot == StanceSlot.Idle && !replacement) replacement = _unarmedIdle;
                _overrides.SetClip(entry.baseClip, replacement);
            }
            _overrides.Apply();
        }

        public void SetUnarmedIdle(AnimationClip clip)
        {
            if (_unarmedIdle == clip) return;
            _unarmedIdle = clip;
            Initialize();
            if (!_initialized || !slotMap.TryGetBaseClip(StanceSlot.Idle, out var original)) return;
            if (_current != null && _current.TryGetClip(StanceSlot.Idle, out _)) return;
            _overrides.SetClip(original, _unarmedIdle);
            _overrides.Apply();
        }
    }
}
