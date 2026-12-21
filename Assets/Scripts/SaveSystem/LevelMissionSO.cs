using Arcatech.Texts;
using UnityEngine;

namespace Arcatech.SaveSystem
{
    [CreateAssetMenu(fileName = "mission_", menuName = "Game/Level Mission")]
    public class LevelMissionSO : ScriptableObject
    {
        private enum Condition
        {
            DefeatAllEnemies,
            CollectAllItems,
            LoseNoLives
        }

        [SerializeField] private Description description;
        [SerializeField] private Condition condition;

        public Description Description => description;

        public virtual bool IsCompleted(in LevelResult context) => condition switch
        {
            Condition.DefeatAllEnemies => context.enemiesTotal > 0 && context.enemiesKilled == context.enemiesTotal,
            Condition.CollectAllItems => context.itemsTotal > 0 && context.itemsCollected == context.itemsTotal,
            Condition.LoseNoLives => context.livesRemaining == context.maxLives,
            _ => false
        };
    }
}
