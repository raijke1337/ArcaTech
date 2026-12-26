using Arcatech.Items;
using UnityEngine;

namespace Arcatech.Interactions
{
    public sealed class SuitDamageInteractionEffect : InteractionEffect
    {
        [SerializeField, Min(1)] private int points = 1;
        [SerializeField, Tooltip("При смене стадии брони проиграть полную реакцию после взаимодействия.")]
        private bool playAnimation = true;

        public override void Play(InteractionContext ctx)
        {
            if (ctx?.SceneHandlesArmor == true) return;
            var entity = ctx?.Interactor?.Entity;
            if (entity && entity.TryGetComponent<SuitDamageComponent>(out var suit))
                suit.Damage(Mathf.Max(1, points), playAnimation);
        }
    }
}
