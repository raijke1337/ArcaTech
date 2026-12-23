using System.Collections.Generic;
using Arcatech.Stats;
using Arcatech.Triggers;
using UnityEngine;

namespace Arcatech.Lewding
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TriggerTrackerComponent), typeof(BoxCollider))]
    public sealed class CrystalResonanceZone : MonoBehaviour, ITriggerNotificationReceiver
    {
        private readonly HashSet<Collider> contacts = new();
        private TriggerTrackerComponent tracker;
        private Collider zoneCollider;
        private CorruptionComponent player;

        private void Awake()
        {
            tracker = GetComponent<TriggerTrackerComponent>();
            zoneCollider = GetComponent<BoxCollider>();
        }

        private void OnEnable() => tracker.RegisterReceiver(this);

        private void OnDisable()
        {
            if (tracker) tracker.UnregisterReceiver(this);
            if (player) player.UnregisterResonanceZone(this);
            contacts.Clear();
            player = null;
        }

        public void TriggerEntered(TriggerHitInfo hit)
        {
            if (!isActiveAndEnabled || !hit.TryGetEntityTarget(out var entity) || !entity.CompareTag("Player") ||
                !entity.TryGetComponent(out CorruptionComponent corruption)) return;

            if (player != corruption)
            {
                if (player) player.UnregisterResonanceZone(this);
                contacts.Clear();
                player = corruption;
            }

            contacts.Add(hit.TargetCollider);
            player.RegisterResonanceZone(this);
        }

        public void TriggerExited(TriggerHitInfo hit)
        {
            if (!contacts.Remove(hit.TargetCollider) || contacts.Count > 0) return;
            if (player) player.UnregisterResonanceZone(this);
            player = null;
        }

        public bool HasActiveContact(CorruptionComponent component)
        {
            if (player != component || !isActiveAndEnabled || !zoneCollider || !zoneCollider.enabled) return false;
            foreach (var contact in contacts)
                if (contact && contact.enabled && contact.gameObject.activeInHierarchy) return true;
            return false;
        }
    }
}
