namespace Praedra.Core.SpaceBattle;

/// <summary>A commander that can say what it is up to: its plans in order, the last one runs. For the log, the runner and the card after a battle, never for its enemy.</summary>
public interface IPlansAloud
{
    string Story { get; }
}
