using AYellowpaper.SerializedCollections;
using Arcatech.Actions;
using UnityEngine;

namespace Arcatech.Interactions
{
    [CreateAssetMenu(fileName = "interaction_", menuName = "Interactions/Animation profile")]
    public sealed class InteractionAnimationProfileSO : ScriptableObject
    {
        [SerializeField, Tooltip("Нет записи — базовый клип. Запись с None — пропустить анимацию.")]
        private SerializedDictionary<InteractionState, AnimationClip> clips = new();

        [SerializeField, Tooltip("Мимика персонажа, выполняющего взаимодействие. Не зависит от Clips. Пустая запись не меняет лицо.")]
        private SerializedDictionary<InteractionState, SerializedFaceResult> faces = new();

        public SerializedFaceResult GetFace(InteractionState state) =>
            faces.TryGetValue(state, out var face) ? face : null;

        public AnimationClip GetClip(InteractionState state) =>
            clips.TryGetValue(state, out var clip) ? clip : null;

        public bool SkipsAnimation(InteractionState state) =>
            clips.TryGetValue(state, out var clip) && clip == null;
    }
}
