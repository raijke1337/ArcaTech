using System;
using Arcatech.Actions;
using Arcatech.Units;
using UnityEngine;

namespace Arcatech
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(DestructibleEntity))]
    public sealed class DestructionActionResults : MonoBehaviour
    {
        public enum ResultTarget { Attacker, DestroyedObject, Player }

        [Serializable]
        public struct ResultEntry
        {
            public SerializedActionResult action;
            public ResultTarget target;
        }

        [SerializeField] private ResultEntry[] results = Array.Empty<ResultEntry>();

        private DestructibleEntity destructible;
        private BaseGameEntityComponent entity;

        private void Awake()
        {
            destructible = GetComponent<DestructibleEntity>();
            entity = GetComponent<BaseGameEntityComponent>();
        }

        private void OnEnable() => destructible.Shattered += Execute;

        private void OnDisable()
        {
            if (destructible) destructible.Shattered -= Execute;
        }

        private void Execute(BaseGameEntityComponent attacker)
        {
            foreach (var entry in results)
            {
                if (!entry.action) continue;

                var target = ResolveTarget(entry.target, attacker);
                if (entry.target == ResultTarget.Player && !target) continue;

                try
                {
                    entry.action.Deserialize().ProduceResult(entity, target, transform.position, transform.rotation);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }

        private BaseGameEntityComponent ResolveTarget(ResultTarget target, BaseGameEntityComponent attacker)
        {
            switch (target)
            {
                case ResultTarget.DestroyedObject: return entity;
                case ResultTarget.Player:
                    var player = FindAnyObjectByType<PlayerComponent>();
                    return player && player.Entity && player.Entity.EntityAlive ? player.Entity : null;
                default: return attacker ? attacker : entity;
            }
        }
    }
}
