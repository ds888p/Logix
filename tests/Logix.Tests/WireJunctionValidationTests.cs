using Xunit;
using Logix.Core.Models;
using Logix.Core.Validation;

namespace Logix.Tests;

public sealed class WireJunctionValidationTests
{
    [Fact]
    public void DuplicateJunctionIds_AreRejected()
    {
        var id = Guid.NewGuid();
        var project = new BlockProject
        {
            Junctions = [new WireJunction { Id = id, X = 10, Y = 20 },
                         new WireJunction { Id = id, X = 30, Y = 40 }]
        };

        Assert.Contains(new ProjectValidator().Validate(project), issue => issue.Code == "WIR001");
    }

    [Fact]
    public void NonFiniteJunctionCoordinates_AreRejected()
    {
        var project = new BlockProject
        {
            Junctions = [new WireJunction { X = double.NaN, Y = 20 }]
        };

        Assert.Contains(new ProjectValidator().Validate(project), issue => issue.Code == "WIR002");
    }

    [Fact]
    public void ConnectionReferencingMissingJunction_IsRejected()
    {
        var project = new BlockProject
        {
            Connections = [new BlockConnection
            {
                SourceBlockId = Guid.NewGuid(),
                TargetBlockId = Guid.NewGuid(),
                JunctionIds = [Guid.NewGuid()]
            }]
        };

        Assert.Contains(new ProjectValidator().Validate(project), issue => issue.Code == "WIR003");
    }

    [Fact]
    public void RepeatedJunctionInOneRoute_IsRejected()
    {
        var junction = new WireJunction { X = 12, Y = 24 };
        var project = new BlockProject
        {
            Junctions = [junction],
            Connections = [new BlockConnection
            {
                SourceBlockId = Guid.NewGuid(),
                TargetBlockId = Guid.NewGuid(),
                JunctionIds = [junction.Id, junction.Id]
            }]
        };

        Assert.Contains(new ProjectValidator().Validate(project), issue => issue.Code == "WIR004");
    }
}
