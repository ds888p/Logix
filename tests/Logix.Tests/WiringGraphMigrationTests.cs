using System.Text;
using Logix.Core.Models;
using Logix.Core.Projects;
using Logix.Core.Validation;
using Xunit;

namespace Logix.Tests;

public sealed class WiringGraphMigrationTests
{
    [Fact]
    public void LegacyConnections_MigrateIntoSharedJunctionTopology()
    {
        var sourceId = Guid.NewGuid();
        var firstTargetId = Guid.NewGuid();
        var secondTargetId = Guid.NewGuid();
        var junctionId = Guid.NewGuid();
        var project = new BlockProject
        {
            Junctions = [new WireJunction { Id = junctionId, X = 120, Y = 84 }],
            Connections =
            [
                new BlockConnection
                {
                    SourceBlockId = sourceId,
                    TargetBlockId = firstTargetId,
                    JunctionIds = [junctionId]
                },
                new BlockConnection
                {
                    SourceBlockId = sourceId,
                    TargetBlockId = secondTargetId,
                    JunctionIds = [junctionId]
                }
            ]
        };

        var graph = WiringGraphFactory.FromLegacy(project);

        var junction = Assert.Single(graph.Nodes, node =>
            node.Kind == WireNodeKind.Junction && node.Id == junctionId);
        Assert.Equal(120, junction.X);
        Assert.Equal(84, junction.Y);
        Assert.Equal(3, graph.Segments.Count);

        var sourceTerminal = Assert.Single(graph.Nodes, node =>
            node.Kind == WireNodeKind.Terminal &&
            node.BlockId == sourceId && node.IsOutput);
        Assert.Equal(1, graph.Segments.Count(segment =>
            segment.StartNodeId == sourceTerminal.Id || segment.EndNodeId == sourceTerminal.Id));

        Assert.Equal(3, graph.Segments.Count(segment =>
            segment.StartNodeId == junction.Id || segment.EndNodeId == junction.Id));
    }

    [Fact]
    public void LegacyBendPoints_RemainElectricallyTransparent()
    {
        var bend = new WireJunction
        {
            X = 36,
            Y = 48,
            IsConnectionPoint = false
        };
        var project = new BlockProject
        {
            Junctions = [bend],
            Connections =
            [
                new BlockConnection
                {
                    SourceBlockId = Guid.NewGuid(),
                    TargetBlockId = Guid.NewGuid(),
                    JunctionIds = [bend.Id]
                }
            ]
        };

        var graph = WiringGraphFactory.FromLegacy(project);

        Assert.Contains(graph.Nodes, node =>
            node.Id == bend.Id && node.Kind == WireNodeKind.Bend);
    }

    [Fact]
    public async Task LoadingSchemaOneProject_MigratesAndUpgradesSchema()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var junctionId = Guid.NewGuid();
        var path = Path.Combine(Path.GetTempPath(), $"logix-legacy-{Guid.NewGuid():N}.json");
        var json = $$"""
        {
          "schemaVersion": 1,
          "name": "Legacy wiring",
          "blocks": [],
          "connections": [{
            "sourceBlockId": "{{sourceId}}",
            "sourcePort": "out",
            "targetBlockId": "{{targetId}}",
            "targetPort": "in",
            "junctionIds": ["{{junctionId}}"]
          }],
          "junctions": [{ "id": "{{junctionId}}", "x": 48, "y": 72 }],
          "tags": []
        }
        """;

        try
        {
            await File.WriteAllTextAsync(path, json, Encoding.UTF8);
            var loaded = await new ProjectFileService().LoadAsync(path);

            Assert.Equal(BlockProject.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.Equal(3, loaded.Wiring.Nodes.Count);
            Assert.Equal(2, loaded.Wiring.Segments.Count);
            Assert.Contains(loaded.Wiring.Nodes, node =>
                node.Kind == WireNodeKind.Junction && node.Id == junctionId);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void Validator_RejectsSegmentsWithMissingNodes()
    {
        var project = new BlockProject
        {
            Wiring = new WiringGraph
            {
                Segments =
                [
                    new WireSegment
                    {
                        StartNodeId = Guid.NewGuid(),
                        EndNodeId = Guid.NewGuid()
                    }
                ]
            }
        };

        Assert.Contains(new ProjectValidator().Validate(project), issue => issue.Code == "WIR008");
    }
}
