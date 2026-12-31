using System.Text.Json;
using System.Text.Json.Serialization;
using Logix.Core.Models;

namespace Logix.Core.Projects;

/// <summary>
/// Reads and writes versioned Logix project files.
/// This service has no dependency on WPF or the desktop application.
/// </summary>
public sealed class ProjectFileService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public async Task SaveAsync(BlockProject project, string path, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        project.Connections ??= [];
        project.Junctions ??= [];
        project.Tags ??= [];

        // During the compatibility phase the legacy logical connections remain
        // editable by the existing canvas, so rebuild their graph projection on save.
        project.Wiring = WiringGraphFactory.FromLegacy(project);
        project.SchemaVersion = BlockProject.CurrentSchemaVersion;

        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, project, SerializerOptions, cancellationToken);
    }

    public async Task<BlockProject> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        await using var stream = File.OpenRead(path);
        var project = await JsonSerializer.DeserializeAsync<BlockProject>(
            stream, SerializerOptions, cancellationToken);

        if (project is null)
            throw new InvalidDataException("The project file is empty or invalid.");

        if (project.SchemaVersion is not 1 and not BlockProject.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Unsupported project schema version {project.SchemaVersion}. " +
                $"This version of Logix supports schemas 1 and {BlockProject.CurrentSchemaVersion}.");
        }

        project.Blocks ??= [];
        project.Connections ??= [];
        project.Junctions ??= [];
        project.Tags ??= [];

        if (project.SchemaVersion == 1 ||
            (project.Wiring is null ||
             (project.Wiring.Nodes.Count == 0 && project.Wiring.Segments.Count == 0 &&
              project.Connections.Count > 0)))
        {
            project.Wiring = WiringGraphFactory.FromLegacy(project);
            project.SchemaVersion = BlockProject.CurrentSchemaVersion;
        }
        else
        {
            project.Wiring ??= new WiringGraph();
        }

        return project;
    }
}
