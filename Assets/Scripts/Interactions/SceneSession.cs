using Arcatech.Interactions;

namespace Arcatech.Lewding
{
    public sealed class SceneSession
    {
        private readonly SceneStage[] stages;
        public int Index { get; private set; }
        public int AvailableCount { get; }
        public SceneStage Current => stages[Index];
        public bool IsLastStage => Index == AvailableCount - 1;
        public bool ArmorDepletedOnEntry { get; internal set; }
        public bool PreserveLife { get; internal set; }
        public bool IsEnding { get; internal set; }
        public InteractionState? Result { get; private set; }

        internal SceneSession(SceneStage[] stages, int count)
        {
            this.stages = stages;
            AvailableCount = count;
        }

        public void Advance(InteractionState? exit = null)
        {
            if (Result.HasValue) return;
            if (exit.HasValue) Result = exit;
            else if (IsLastStage) Result = InteractionState.Success;
            else Index++;
        }
    }
}
