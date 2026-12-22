using Arcatech.Items;
using Arcatech.Interactions;
using Arcatech.SaveSystem;
using Arcatech.Stats;
using Arcatech.Units;
using Arcatech.Usables.Effects;
using UnityEngine;
using UnityEngine.Events;

namespace Arcatech
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider), typeof(EffectsReceiverComponent), typeof(DestructionVisualsComponent))]
    public sealed class DestructibleEntity : SavedProgressItemBase, IStatReceiver, IKillerComponent
    {
        [SerializeField, Min(1)] private int hitsToBreak = 3;
        [SerializeField, Min(0f)] private float minDamagePerHit = 13f;
        [SerializeField] private bool playerAttacksOnly;
        [SerializeField, Tooltip("Disable this interaction after success while keeping the object breakable.")]
        private InteractableComponent consumeOnSuccess;

        [Header("Inventory Reward")]
        [SerializeField] private ItemSO rewardItem;
        [SerializeField, Min(1)] private int rewardCount = 1;

        private DestructionVisualsComponent _visuals;
        private BoxCollider _box;
        private EntityEffectController _effectController;
        private float? _hitDamage;
        private int _remainingHits;

        public bool Invulnerable
        {
            get => Entity.Invulnerable;
            set => Entity.Invulnerable = value;
        }

        public string KilledBy => nameof(DestructibleEntity);
        public override ProgressItemKind Kind => consumeOnSuccess ? ProgressItemKind.Collectible : ProgressItemKind.Destructible;
        public event System.Action<BaseGameEntityComponent> Shattered;

        private void Awake()
        {
            _visuals = GetComponent<DestructionVisualsComponent>();
            _box = GetComponent<BoxCollider>();
            _effectController = GetComponent<EntityEffectController>();
            _remainingHits = Mathf.Max(1, hitsToBreak);
            Entity.AnnounceDead ??= new UnityEvent<BaseGameEntityComponent>();
            Entity.AnnounceDead.AddListener(OnEntityDeath);
            if (consumeOnSuccess) consumeOnSuccess.StateChangedEvent += OnInteraction;
        }

        private void OnInteraction(InteractionState state)
        {
            if (state != InteractionState.Success || ReadItemState == ProgressItemState.Completed) return;
            consumeOnSuccess.enabled = false;
            Announce(ProgressItemState.Used);
        }

        private void OnDestroy()
        {
            if (consumeOnSuccess) consumeOnSuccess.StateChangedEvent -= OnInteraction;
            if (Entity != null) Entity.AnnounceDead.RemoveListener(OnEntityDeath);
        }

        protected override void OnApplySaveState(ProgressItemState state, ILevelProgressContext ctx)
        {
            if (state == ProgressItemState.Completed) Destroy(gameObject);
            else if (state == ProgressItemState.Used && consumeOnSuccess) consumeOnSuccess.enabled = false;
        }

        // Only deltas applied while the weapon is processing this contact count toward a hit.
        internal float? BeginHit()
        {
            float? previousDamage = _hitDamage;
            _hitDamage = 0f;
            return previousDamage;
        }

        internal float EndHit(float? previousDamage)
        {
            float damage = _hitDamage.GetValueOrDefault();
            _hitDamage = previousDamage;
            return damage;
        }

        public bool ApplyInstantDelta(StatDelta delta, BaseGameEntityComponent source, EffectKey key, bool isImmediate = true)
        {
            if (!_hitDamage.HasValue || _remainingHits == 0 || !isActiveAndEnabled || Invulnerable ||
                delta.stat != ResourceStatType.Health || delta.target != StatTarget.Current || !(delta.amount < 0f))
                return false;

            _hitDamage -= delta.amount;
            return true;
        }

        internal void CompleteHit(float damage, TriggerHitInfo hit, BaseGameEntityComponent attacker)
        {
            if (playerAttacksOnly && (!attacker || !attacker.TryGetComponent<PlayerComponent>(out _))) return;
            if (_remainingHits == 0 || !Entity.EntityAlive || !isActiveAndEnabled ||
                !(damage > 0f && damage >= minDamagePerHit)) return;

            if (--_remainingHits > 0) return;

            var direction = hit.TryGetEntityTarget(out var hitEntity) && hitEntity == Entity
                ? hit.ImpactDirection
                : _box.bounds.center - hit.Position;
            try
            {
                Shatter(direction, attacker);
            }
            finally
            {
                if (Entity.EntityAlive) Entity.SetKilled(this, true);
            }
        }

        private void OnEntityDeath(BaseGameEntityComponent entity)
        {
            if (entity.EntityAlive) return;

            if (ReadItemState != ProgressItemState.Completed) Announce(ProgressItemState.Completed);
            if (isActiveAndEnabled && _remainingHits > 0)
                Shatter(Vector3.zero, Entity);
        }

        private void Shatter(Vector3 impactDirection, BaseGameEntityComponent attacker)
        {
            _remainingHits = 0;
            _visuals.Shatter(impactDirection);

            foreach (var renderer in GetComponentsInChildren<Renderer>())
                if (renderer is MeshRenderer or SkinnedMeshRenderer) renderer.enabled = false;
            foreach (var collider in GetComponentsInChildren<Collider>())
                collider.enabled = false;
            _effectController.SetKilled(this, true);
            GiveReward();
            Shattered?.Invoke(attacker != null ? attacker : Entity);
        }

        private void GiveReward()
        {
            if (rewardItem == null) return;

            var player = FindAnyObjectByType<PlayerComponent>();
            if (player == null || player.Entity == null ||
                !player.Entity.TryGetComponent(out EntityInventoryComponent inventory))
            {
                Debug.LogWarning($"{name}: cannot grant {rewardItem.name}, player inventory unavailable.", this);
                return;
            }

            inventory.PickUpItem(rewardItem.BuildItem(player.Entity), Mathf.Max(1, rewardCount));
        }
    }
}
