using UnityEngine;

namespace Arcatech.Actions
{
    [CreateAssetMenu(fileName = "actionResult_Face_", menuName = "Actions/Action Result/Animation/Face")]
    public sealed class SerializedFaceResult : SerializedActionResult
    {
        public enum Recipient { User, Target }
        public enum Mode { OneShot, SetBase, Reset }

        [SerializeField] private Recipient recipient;
        [SerializeField] private Mode mode;
        [SerializeField] private AnimationClip animationClip;
        [SerializeField] private int priority;
        [SerializeField, Min(0)] private float crossfade = .05f;
        [SerializeField, Min(0), Tooltip("OneShot duration in seconds. Zero uses the clip length.")]
        private float duration;

        public override ActionResult Deserialize() => new FaceResult(this);

        // internal bool ApplyTo(FaceController face) => mode switch
        // {
        //     Mode.SetBase => face.SetBase(animationClip, crossfade),
        //     Mode.Reset => face.ResetFace(crossfade),
        //     _ => face.Play(animationClip, priority, crossfade, duration)
        // };
        
        internal bool ApplyTo(FaceController face)
        {
            Debug.Log(
                $"[SceneFace] ApplyTo: " +
                $"asset={name}, " +
                $"mode={mode}, " +
                $"recipient={recipient}, " +
                $"clip={animationClip}, " +
                $"controller={face}",
                this
            );
            Debug.Log(
                $"[SceneFace] Frame={Time.frameCount}, " +
                $"Asset={name}\n" +
                $"{System.Environment.StackTrace}",
                this
            );
            bool result = mode switch
            {
                Mode.SetBase => face.SetBase(animationClip, crossfade),
                Mode.Reset => face.ResetFace(crossfade),
                _ => face.Play(animationClip, priority, crossfade, duration)
            };

            Debug.Log($"[SceneFace] Result={result}", this);

            return result;
        }

        private sealed class FaceResult : ActionResult
        {
            private readonly SerializedFaceResult settings;

            public FaceResult(SerializedFaceResult settings) => this.settings = settings;

            public override bool ProduceResult(BaseGameEntityComponent user, BaseGameEntityComponent target,
                Vector3 place, Quaternion placeRot)
            {
                var entity = settings.recipient == Recipient.User ? user : target;
                if (!entity || !entity.TryGetComponent(out FaceController face)) return false;
                return settings.ApplyTo(face);
            }
        }
    }
}
