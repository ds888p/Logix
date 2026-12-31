using Logix.Core.Models;
using Logix.Core.Projects;
using Xunit;

namespace Logix.Tests;

public sealed class ProjectFileServiceTests
{
    [Fact]
    public async Task Save_and_load_preserves_project_tags_and_typed_initial_values()
    {
        var service = new ProjectFileService();
        var path = Path.Combine(Path.GetTempPath(), $"logix-{Guid.NewGuid():N}.json");
        var project = new BlockProject
        {
            Name = "Tag persistence",
            Tags =
            [
                new ProjectTag
                {
                    Name = "RunCommand",
                    DataType = BlockDataType.Boolean,
                    InitialBooleanValue = true,
                    Description = "Run request"
                },
                new ProjectTag
                {
                    Name = "BatchCount",
                    DataType = BlockDataType.Integer,
                    InitialIntegerValue = 123456789012,
                    Description = "Produced batches"
                },
                new ProjectTag
                {
                    Name = "Temperature",
                    DataType = BlockDataType.Real,
                    InitialRealValue = 21.75,
                    Description = "Tank temperature"
                }
            ]
        };

        try
        {
            await service.SaveAsync(project, path);
            var loaded = await service.LoadAsync(path);

            Assert.Equal(3, loaded.Tags.Count);
            Assert.Equal("RunCommand", loaded.Tags[0].Name);
            Assert.True(loaded.Tags[0].InitialBooleanValue);
            Assert.Equal("BatchCount", loaded.Tags[1].Name);
            Assert.Equal(123456789012, loaded.Tags[1].InitialIntegerValue);
            Assert.Equal("Temperature", loaded.Tags[2].Name);
            Assert.Equal(21.75, loaded.Tags[2].InitialRealValue);
            Assert.Equal("Tank temperature", loaded.Tags[2].Description);
            Assert.Equal(project.Tags.Select(tag => tag.Id), loaded.Tags.Select(tag => tag.Id));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
