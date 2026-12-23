using Arcatech.Actions;
using Arcatech.Stats;
using ArcaTech.Usables.Effects;
using UnityEngine;

namespace Arcatech.Lewding
{
    [CreateAssetMenu(fileName = "actionResult_Corruption_", menuName = "Actions/Action Result/Stats/Corruption")]
    public sealed class SerializedCorruptionChangeResult : SerializedActionResult
    {
        public enum Operation { Change, ReduceToMinimum, ReduceToStageMinimum, RaiseMinimumStage }
        public enum StageLimit { None, CurrentStage, MaximumStage }

        [SerializeField] private TargetingType targeting = TargetingType.ApplyToSource;
        [SerializeField] private Operation operation = Operation.Change;
        [SerializeField] private float amount = 10f;
        [SerializeField] private StageLimit stageLimit;
        [SerializeField] private CorruptionStage maximumStage = CorruptionStage.Two;
        [SerializeField] private CorruptionChangeSource source = CorruptionChangeSource.Effect;

        public override ActionResult Deserialize() => new CorruptionChangeResult(this);

        private bool Apply(CorruptionContext context)
        {
            if (operation == Operation.RaiseMinimumStage) return context.RaiseMinimumStage(source);
            if (operation == Operation.ReduceToMinimum) return context.SetCurrent(context.Minimum, source);
            if (operation == Operation.ReduceToStageMinimum) return context.SetCurrent(context.CurrentStageMinimum, source);

            switch (stageLimit)
            {
                case StageLimit.CurrentStage: return context.ChangeWithinStage(amount, source);
                case StageLimit.MaximumStage: return context.ChangeUpToStage(amount, maximumStage, source);
                default: return context.Change(amount, source: source);
            }
        }

        private sealed class CorruptionChangeResult : ActionResult
        {
            private readonly SerializedCorruptionChangeResult config;
            private readonly EffectTargetSelector selector = new();

            public CorruptionChangeResult(SerializedCorruptionChangeResult config) => this.config = config;

            public override bool ProduceResult(BaseGameEntityComponent user, BaseGameEntityComponent target,
                Vector3 place, Quaternion placeRot)
            {
                if (!selector.TryPickTarget(config.targeting, user, target, out var entity) ||
                    !entity.TryGetComponent(out CorruptionComponent component) || component.Context == null)
                    return false;

                return config.Apply(component.Context);
            }
        }
    }
}
