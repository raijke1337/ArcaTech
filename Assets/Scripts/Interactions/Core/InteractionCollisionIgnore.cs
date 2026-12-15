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
            public CharacterMovement OtherMovement;
        }

        private readonly List<IgnoredCollider> _ignored = new();
        private CharacterMovement _movement;
        private readonly HashSet<Collider> _entityContacts = new();
        private Collider[] _nearby;
        private bool _ignoringEntities;

        private void Awake() => _movement = GetComponent<CharacterMovement>();

        public void BeginIgnoringEntities()
        {
            _ignoringEntities = true;
            TrackNearbyEntities();
        }

        public void EndIgnoringEntities()
        {
            _ignoringEntities = false;
            foreach (var other in _entityContacts) EndInteraction(other);
            _entityContacts.Clear();
        }

        private void FixedUpdate()
        {
            if (_ignoringEntities) TrackNearbyEntities();
        }

        private void TrackNearbyEntities()
        {
            // Look ahead beyond the capsule so approaching actors are filtered before contact.
            var capsule = _movement.collider;
            if (!capsule) return;
            var bounds = capsule.bounds;
            _nearby ??= new Collider[16];
            int count;
            var physics = gameObject.scene.GetPhysicsScene();
            while ((count = physics.OverlapSphere(bounds.center, bounds.extents.magnitude + 2f,
                       _nearby, Physics.AllLayers, QueryTriggerInteraction.Ignore)) == _nearby.Length)
                System.Array.Resize(ref _nearby, _nearby.Length * 2);

            for (int i = 0; i < count; i++)
            {
                var other = _nearby[i];
                _nearby[i] = null;
                if (other.transform.IsChildOf(transform) || _entityContacts.Contains(other)) continue;
                var entity = other.GetComponentInParent<BaseGameEntityComponent>();
                if (!entity || entity.transform == transform) continue;
                _entityContacts.Add(other);
                BeginIgnoring(other);
            }
        }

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
            // ECM2 also sweeps the other character independently of PhysX contact pairs.
            var otherMovement = collider.GetComponentInParent<CharacterMovement>();
            if (otherMovement && otherMovement != _movement && otherMovement.collider == collider)
                otherMovement.IgnoreCollision(capsule);
            else
                otherMovement = null;
            if (ignoreCapsuleContact)
                _movement.CapsuleIgnoreCollision(collider);

            _ignored.Add(new IgnoredCollider
            {
                Collider = collider,
                OtherMovement = otherMovement,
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
            if (entry.OtherMovement && capsule) entry.OtherMovement.IgnoreCollision(capsule, false);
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
