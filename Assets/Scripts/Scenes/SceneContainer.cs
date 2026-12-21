using Arcatech.Effects;
using System;
using System.Collections.Generic;
using Arcatech.SaveSystem;
using Arcatech.Texts;
using UnityEngine;

namespace Arcatech.Scenes
{
    [CreateAssetMenu(fileName = "New level", menuName = "Game/Level")]
    public class SceneContainer : ScriptableObjectID
    {
        public int SceneLoaderIndex;
        public LevelType LevelType;
        public Description Description;
        public Sprite LevelMapPreview;
        public bool IsUnlockedByDefault;

        [Tooltip("Use the level's mission list. An empty override disables missions.")]
        public bool OverrideMissions;
        public LevelMissionSO[] Missions = Array.Empty<LevelMissionSO>();

        public SceneContainer[] LevelsUnlockedOnCompletion = Array.Empty<SceneContainer>();
        [HideInInspector] public SceneContainer NextLevel;

        public IEnumerable<SceneContainer> GetNextLevels()
        {
            if (LevelsUnlockedOnCompletion is { Length: > 0 })
            {
                foreach (var level in LevelsUnlockedOnCompletion)
                    if (level) yield return level;
            }
            else if (NextLevel)
            {
                yield return NextLevel;
            }
        }
    }
}
