namespace Arcatech.SaveSystem
{
    /// <summary>Интерфейс объекта прогресса на сцене. Идентифицируется через
    /// BaseGameEntityComponent.GetID (см. SavedProgressItemBase).</summary>
    public interface ISavedProgressItem
    {
        string SavedItemID { get; }
        string Name { get; }
        ProgressItemKind Kind { get; }
        ProgressItemState ReadItemState { get; }
        void ApplySaveState(ProgressItemState state, ILevelProgressContext ctx);
    }
}