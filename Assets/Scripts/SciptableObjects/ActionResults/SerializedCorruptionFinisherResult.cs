using Arcatech.Lewding;
using Arcatech.Stats;
using UnityEngine;

namespace Arcatech.Actions
{
    [CreateAssetMenu(fileName = "actionResult_CorruptionFinisher", menuName = "Actions/Action Result/Stats/Plugin finisher bonus")]
    public sealed class SerializedCorruptionFinisherResult : SerializedActionResult
    {
        public override ActionResult Deserialize() => new FinisherResult();

        private sealed class FinisherResult : ActionResult
        {
            public override bool ProduceResult(BaseGameEntityComponent user, BaseGameEntityComponent target,
                Vector3 place, Quaternion placeRot) =>
                target && target.TryGetComponent(out CorruptionComponent corruption) && corruption.ApplyFinisherBonus();
        }
    }
}
