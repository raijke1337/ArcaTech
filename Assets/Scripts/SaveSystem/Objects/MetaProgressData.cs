using System;
using System.Collections.Generic;
using System.Linq;

namespace Arcatech.SaveSystem
{
    /// <summary>
    /// Прогресс игрока в прохождении игры. Обновляется при завершении уровня
    /// и при выходе после смерти (инкремент финальной сцены). Всё, что игрок
    /// нашёл на уровне, попадает сюда ТОЛЬКО при прохождении уровня -
    /// до этого оно живёт в чекпоинте (LevelProgressData) и в Мастерской не видно.
    /// </summary>
    [Serializable]
    public class MetaProgressData : VersionedSaveData
    {
        /// <summary>Детали - валюта для разблокировки чертежей в Мастерской.</summary>
        public int partsCount;
        public int crystalDustCount;

        /// <summary>Highest Corruption reached on completed levels.</summary>
        public float maxCorruptionReached;

        /// <summary>Вся экипировка (ID EquipSO), которая есть у игрока.</summary>
        public HashSet<string> unlockedWeapons = new();

        /// <summary>Экипировка, назначенная в интерфейсе «Персонаж» перед уровнем.
        /// С ней Тэйла выходит на уровень. Пусто - берётся пресет игрока по умолчанию.</summary>
        public List<string> equippedLoadout = new();

        /// <summary>Стартовый комплект и содержимое рюкзака для новых заходов на уровень.</summary>
        public SavedEntityInventory startingInventory;

        /// <summary>ID костюма (EquipSO), выбранного в Мастерской. Пусто - костюм не выбирался,
        /// остаётся костюм из пресета. EntityInventoryComponent (use save system) надевает его
        /// поверх стартовой экипировки - и в главном меню, и на старте уровня.</summary>
        public string equippedCostumeID;
        public Dictionary<string, int> costumeHealthByID = new();

        // Чертёж: найден на уровне -> разблокирован в Мастерской за детали.
        public HashSet<string> foundCostumeBlueprints = new();
        public HashSet<string> unlockedCostumeBlueprints = new();
        public HashSet<string> foundGalleryBlueprints = new();
        public HashSet<string> unlockedGalleryBlueprints = new();

        /// <summary>0..1 - прогресс сцены окончания игры.</summary>
        public float endingSceneProgress;

        public List<LevelMetaRecord> levelRecords = new();

        public bool HasAnyProgress =>
            levelRecords.Any(r => r.isCompleted) || partsCount > 0 || crystalDustCount > 0 ||
            (startingInventory == null
                ? unlockedWeapons.Count > 0
                : unlockedWeapons.Except(startingInventory.EntityEquipmentIDs ?? new List<string>())
                    .Except(startingInventory.EntityItemIDs ?? Array.Empty<string>()).Any());

        public LevelMetaRecord GetOrCreateLevelRecord(string levelID)
        {
            var record = levelRecords.FirstOrDefault(r => r.levelID == levelID);
            if (record == null)
            {
                record = new LevelMetaRecord { levelID = levelID };
                levelRecords.Add(record);
            }

            return record;
        }

        public bool TryGetLevelRecord(string levelID, out LevelMetaRecord record)
        {
            record = levelRecords.FirstOrDefault(r => r.levelID == levelID);
            return record != null;
        }

        /// <summary>Разблокировка найденного чертежа в Мастерской. Списывает оба ресурса.
        /// После успешного вызова нужно SaveManager.SaveMetaProgress().</summary>
        public bool TryUnlockBlueprint(string blueprintID, int partsCost, int crystalDustCost = 0)
        {
            if (partsCost < 0 || crystalDustCost < 0 || partsCount < partsCost || crystalDustCount < crystalDustCost) return false;

            if (foundCostumeBlueprints.Remove(blueprintID))
            {
                unlockedCostumeBlueprints.Add(blueprintID);
            }
            else if (foundGalleryBlueprints.Remove(blueprintID))
            {
                unlockedGalleryBlueprints.Add(blueprintID);
            }
            else
            {
                return false; // не найден или уже разблокирован
            }

            partsCount -= partsCost;
            crystalDustCount -= crystalDustCost;
            return true;
        }
    }
}
