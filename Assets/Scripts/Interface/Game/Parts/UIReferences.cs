using System.Collections.Generic;

namespace Arcatech.UI
{
    public static class UIReferences
    {
        public static readonly IReadOnlyDictionary<UnitActionType, string> ActionPaths =
            new Dictionary<UnitActionType, string>
            {
                { UnitActionType.Melee, "Game/MeleeWeaponAtk" },
                { UnitActionType.MeleeSkill, "Game/SpecialMelee" },
                { UnitActionType.Ranged, "Game/RangedWeaponAtk" },
                { UnitActionType.RangedSkill, "Game/SpecialRanged" },
                { UnitActionType.ShieldSkill, "Game/SpecialBattery" },
                { UnitActionType.DodgeSkill, "Game/Evasion" },
                { UnitActionType.Jump, "Game/Jump" },
                { UnitActionType.Use, "Game/Interact" },
                { UnitActionType.Movement, "Game/MoveDirection" }
            };


        public static readonly List<UnitActionType> ShownUsableTypes =
            new List<UnitActionType>()
            {
                UnitActionType.MeleeSkill,
                UnitActionType.RangedSkill,
                UnitActionType.ShieldSkill,
                UnitActionType.DodgeSkill
            };
    }
}
