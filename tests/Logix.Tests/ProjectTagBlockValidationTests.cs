using Xunit;
using Logix.Core.Models;
using Logix.Core.Validation;

namespace Logix.Tests;

public sealed class ProjectTagBlockValidationTests
{
    [Fact]
    public void TagRead_WithMatchingTag_IsValid()
    {
        var tag = new ProjectTag { Name = "Run", DataType = BlockDataType.Boolean };
        var project = new BlockProject
        {
            Tags = [tag],
            Blocks = [new BlockNode
            {
                Kind = BlockKind.BooleanTagRead,
                ReferencedTagName = "run"
            }]
        };

        Assert.DoesNotContain(new ProjectValidator().Validate(project),
            issue => issue.Code.StartsWith("TAG", StringComparison.Ordinal));
    }

    [Fact]
    public void TagBlock_WithoutMatchingTag_IsInvalid()
    {
        var project = new BlockProject
        {
            Blocks = [new BlockNode
            {
                Kind = BlockKind.RealTagWrite,
                ReferencedTagName = "Missing"
            }]
        };

        Assert.Contains(new ProjectValidator().Validate(project), issue => issue.Code == "TAG008");
    }

    [Fact]
    public void TagBlock_WithWrongDataType_IsInvalid()
    {
        var project = new BlockProject
        {
            Tags = [new ProjectTag { Name = "Count", DataType = BlockDataType.Integer }],
            Blocks = [new BlockNode
            {
                Kind = BlockKind.RealTagRead,
                ReferencedTagName = "Count"
            }]
        };

        Assert.Contains(new ProjectValidator().Validate(project), issue => issue.Code == "TAG009");
    }

    [Fact]
    public void MultipleWriteBlocksForOneTag_AreInvalid()
    {
        var project = new BlockProject
        {
            Tags = [new ProjectTag { Name = "Enabled", DataType = BlockDataType.Boolean }],
            Blocks =
            [
                new BlockNode { Kind = BlockKind.BooleanTagWrite, ReferencedTagName = "Enabled" },
                new BlockNode { Kind = BlockKind.BooleanTagWrite, ReferencedTagName = "enabled" }
            ]
        };

        Assert.Contains(new ProjectValidator().Validate(project), issue => issue.Code == "TAG010");
    }
}
