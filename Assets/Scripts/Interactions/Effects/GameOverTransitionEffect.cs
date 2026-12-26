using Arcatech.Interactions;
using Arcatech.Items;
using Arcatech.Managers;
using Arcatech.SaveSystem;
using Arcatech.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arcatech.Lewding
{
    public sealed class GameOverTransitionEffect : InteractionEffect
    {
        private enum ArmorRequirement { DestroyedOrUnequipped, Any, DamagedOrWorse, DestroyedOnly, UnequippedOnly }

        [SerializeField] private SceneContainer destination;

        [Header("Transition conditions")]
        [SerializeField] private bool checkCorruption = true;
        [SerializeField] private CorruptionStage minimumCorruption = CorruptionStage.Four;
        [SerializeField, Tooltip("Damaged Or Worse включает разрушенную и отсутствующую броню.")]
        private ArmorRequirement armor = ArmorRequirement.DestroyedOrUnequipped;
        [SerializeField, Tooltip("Проверить оставшиеся жизни до захвата. Сам переход жизнь не списывает.")]
        private bool checkLives;
        [SerializeField, Min(0)] private int maximumLivesRemaining = 1;

        private bool MeetsConditions(BaseGameEntityComponent player)
        {
            if (checkCorruption && (!player.TryGetComponent(out CorruptionComponent corruption) ||
                corruption.Context == null || corruption.Context.Stage < minimumCorruption)) return false;

            if (checkLives)
            {
                var progress = LevelProgressController.TryGetInstance();
                if (!progress || progress.LivesRemaining > maximumLivesRemaining) return false;
            }

            if (armor == ArmorRequirement.Any) return true;
            if (!player.TryGetComponent(out SuitDamageComponent suit)) return false;
            bool equipped = suit.MaxHealth > 0;
            return armor switch
            {
                ArmorRequirement.DestroyedOrUnequipped => !equipped || suit.Stage == SuitDamageStage.Destroyed,
                ArmorRequirement.DamagedOrWorse => !equipped || suit.Stage != SuitDamageStage.Intact,
                ArmorRequirement.DestroyedOnly => equipped && suit.Stage == SuitDamageStage.Destroyed,
                ArmorRequirement.UnequippedOnly => !equipped,
                _ => false
            };
        }

        public override void Play(InteractionContext ctx)
        {
            var player = ctx?.Interactor?.Entity;
            if (!player || !player.CompareTag("Player") || !player.EntityAlive || !MeetsConditions(player)) return;

            var game = GameManager.Instance;
            var loader = SceneLoader.TryGetInstance();
            if (loader && loader.IsLoading)
            {
                ctx.TransitionStarted = true;
                return;
            }
            if (!destination)
            {
                Debug.LogError($"Game Over on {name}: assign Destination.", this);
                return;
            }
            if (destination.LevelType != LevelType.Scene)
            {
                Debug.LogError($"Game Over: set Level Type on {destination.name} to Scene (currently {destination.LevelType}).", destination);
                return;
            }
            int index = destination.SceneLoaderIndex;
            if (index == SceneManager.GetActiveScene().buildIndex)
            {
                Debug.LogError($"Game Over: {destination.name} points to the active scene (index {index}).", destination);
                return;
            }
            if (!game)
            {
                Debug.LogError("Game Over: GameManager is missing.", this);
                return;
            }
            var registered = DataManager.Instance.GetSceneContainer(index);
            if (registered != destination)
            {
                Debug.LogError($"Game Over: expected {destination.name} at index {index}, found {(registered ? registered.name : "no container")}. Check Resources/Levels/SceneContainers.", destination);
                return;
            }
            ctx.TransitionStarted = game.TryLoadEnding(destination);
        }
    }
}
