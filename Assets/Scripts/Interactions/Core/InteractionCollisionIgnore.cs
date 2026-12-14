using System.Collections.Generic;
using ECM2;
using UnityEngine;

namespace Arcatech.Interactions
{
    [DisallowMultipleComponent]
    internal sealed class InteractionCollisionIgnore : MonoBehaviour
    {
        private sealed class IgnoredCollider
        {
            public Collider Collider;
            public int ActiveInteractions;
            public bool IgnoreCapsuleContact;
        }

        private readonly List<IgnoredCollider> _ignored = new();
        private CharacterMovement _movement;

        private void Awake() => _movement = GetComponent<CharacterMovement>();

        public void BeginIgnoring(Collider collider)
        {
            foreach (var entry in _ignored)
            {
                if (entry.Collider != collider) continue;

                entry.ActiveInteractions++;
                return;
            }

            var capsule = _movement.collider;
            bool ignoreCapsuleContact = capsule && capsule.enabled && collider.enabled &&
                capsule.gameObject.activeInHierarchy && collider.gameObject.activeInHierarchy &&
                !Physics.GetIgnoreCollision(capsule, collider);

            _movement.IgnoreCollision(collider);
            if (ignoreCapsuleContact)
                _movement.CapsuleIgnoreCollision(collider);

            _ignored.Add(new IgnoredCollider
            {
                Collider = collider,
                ActiveInteractions = 1,
                IgnoreCapsuleContact = ignoreCapsuleContact
            });
        }

        public void EndInteraction(Collider collider)
        {
            foreach (var entry in _ignored)
            {
                if (!ReferenceEquals(entry.Collider, collider)) continue;

                entry.ActiveInteractions--;
                return;
            }
        }

        private void LateUpdate()
        {
            var capsule = _movement.collider;
            for (int i = _ignored.Count - 1; i >= 0; i--)
            {
                var entry = _ignored[i];
                var other = entry.Collider;
                if (other && (entry.ActiveInteractions > 0 || Overlaps(capsule, other))) continue;

                Restore(entry);
                _ignored.RemoveAt(i);
            }
        }

        private static bool Overlaps(Collider capsule, Collider other)
        {
            if (!capsule) return false;

            return Physics.ComputePenetration(
                capsule, capsule.transform.position, capsule.transform.rotation,
                other, other.transform.position, other.transform.rotation,
                out _, out _);
        }

        private void Restore(IgnoredCollider entry)
        {
            if (!_movement || !entry.Collider) return;

            _movement.IgnoreCollision(entry.Collider, false);
            var capsule = _movement.collider;
            if (entry.IgnoreCapsuleContact && capsule && capsule.gameObject.activeInHierarchy &&
                entry.Collider.gameObject.activeInHierarchy)
                _movement.CapsuleIgnoreCollision(entry.Collider, false);
        }

        private void OnDestroy()
        {
            foreach (var entry in _ignored)
                Restore(entry);
        }
    }
}
