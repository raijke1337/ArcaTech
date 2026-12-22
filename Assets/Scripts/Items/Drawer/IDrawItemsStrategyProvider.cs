namespace Arcatech.Items
{
    public interface IDrawItemsStrategyProvider
    {
        event System.Action<IDrawItemStrategy> DrawStrategyRequested;
    }
}