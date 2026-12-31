using Logix.Core.Models;

namespace Logix.Core.Projects;

/// <summary>Builds the shared-vertex wiring graph from the legacy connection model.</summary>
public static class WiringGraphFactory
{
    public static WiringGraph FromLegacy(BlockProject project)
    {
        ArgumentNullException.ThrowIfNull(project);

        var graph = new WiringGraph();
        var terminalIds = new Dictionary<(Guid BlockId, string PortId, bool IsOutput), Guid>();
        var junctionIds = new Dictionary<Guid, Guid>();
        var edgeKeys = new HashSet<(Guid First, Guid Second)>();

        Guid GetTerminal(Guid blockId, string portId, bool isOutput)
        {
            var key = (blockId, portId, isOutput);
            if (terminalIds.TryGetValue(key, out var existing))
                return existing;

            var id = Guid.NewGuid();
            terminalIds.Add(key, id);
            graph.Nodes.Add(new WireNode
            {
                Id = id,
                Kind = WireNodeKind.Terminal,
                BlockId = blockId,
                PortId = portId,
                IsOutput = isOutput
            });
            return id;
        }

        Guid GetJunction(Guid legacyId)
        {
            if (junctionIds.TryGetValue(legacyId, out var existing))
                return existing;

            var legacy = project.Junctions.FirstOrDefault(item => item.Id == legacyId);
            if (legacy is null)
                throw new InvalidDataException(
                    $"Legacy connection references missing junction '{legacyId}'.");

            var id = legacy.Id;
            junctionIds.Add(legacyId, id);
            graph.Nodes.Add(new WireNode
            {
                Id = id,
                Kind = legacy.IsConnectionPoint ? WireNodeKind.Junction : WireNodeKind.Bend,
                X = legacy.X,
                Y = legacy.Y
            });
            return id;
        }

        void AddSegment(Guid first, Guid second)
        {
            if (first == second)
                return;

            var key = first.CompareTo(second) <= 0 ? (first, second) : (second, first);
            if (!edgeKeys.Add(key))
                return;

            graph.Segments.Add(new WireSegment
            {
                StartNodeId = first,
                EndNodeId = second
            });
        }

        foreach (var connection in project.Connections)
        {
            var path = new List<Guid>
            {
                GetTerminal(connection.SourceBlockId, connection.SourcePort, true)
            };
            path.AddRange((connection.JunctionIds ?? []).Select(GetJunction));
            path.Add(GetTerminal(connection.TargetBlockId, connection.TargetPort, false));

            for (var index = 1; index < path.Count; index++)
                AddSegment(path[index - 1], path[index]);
        }

        return graph;
    }
}
