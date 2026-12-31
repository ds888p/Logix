using Logix.Core.Models;

namespace Logix.Simulator;

/// <summary>
/// Mutable execution state belonging to one block instance. It is intentionally
/// separate from BlockNode so runtime data is never written into project files.
/// </summary>
public abstract class BlockRuntimeState
{
}

/// <summary>State reserved for IEC-style on-delay timer execution.</summary>
public sealed class OnDelayTimerRuntimeState : BlockRuntimeState
{
    public TimeSpan AccumulatedTime { get; internal set; }

    public bool PreviousInput { get; internal set; }

    public bool Output { get; internal set; }
}

/// <summary>State reserved for edge-triggered counter execution.</summary>
public sealed class CounterRuntimeState : BlockRuntimeState
{
    public long Count { get; internal set; }

    public bool PreviousInput { get; internal set; }

    public bool Output { get; internal set; }
}

/// <summary>
/// Stores mutable state by stable block ID. State survives scans while the block
/// remains in the project, but can be cleared independently or as a whole.
/// </summary>
public sealed class BlockRuntimeStateStore
{
    private readonly Dictionary<Guid, BlockRuntimeState> _states = [];

    public int Count => _states.Count;

    public TState GetOrCreate<TState>(Guid blockId, Func<TState> factory)
        where TState : BlockRuntimeState
    {
        if (blockId == Guid.Empty)
            throw new ArgumentException("Block ID cannot be empty.", nameof(blockId));

        ArgumentNullException.ThrowIfNull(factory);

        if (_states.TryGetValue(blockId, out var existing))
        {
            if (existing is TState typed)
                return typed;

            throw new InvalidOperationException(
                $"Block '{blockId}' already has runtime state of type '{existing.GetType().Name}'.");
        }

        var created = factory() ?? throw new InvalidOperationException("Runtime state factory returned null.");
        _states.Add(blockId, created);
        return created;
    }

    public bool TryGet<TState>(Guid blockId, out TState? state)
        where TState : BlockRuntimeState
    {
        if (_states.TryGetValue(blockId, out var existing) && existing is TState typed)
        {
            state = typed;
            return true;
        }

        state = null;
        return false;
    }

    public bool Remove(Guid blockId) => _states.Remove(blockId);

    public void RemoveBlocksNotIn(BlockProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var activeIds = project.Blocks.Select(block => block.Id).ToHashSet();

        foreach (var blockId in _states.Keys.Where(id => !activeIds.Contains(id)).ToArray())
            _states.Remove(blockId);
    }

    public void Clear() => _states.Clear();
}
