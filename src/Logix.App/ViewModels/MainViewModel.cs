using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Logix.App.Commands;
using Logix.Core.Models;
using Logix.Core.Projects;

namespace Logix.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly ProjectFileService _projectFileService = new();
    private BlockNode? _selectedBlock;
    private string _projectName = "Untitled";

    public ObservableCollection<BlockNode> Blocks { get; } = [];
    public ObservableCollection<BlockConnection> Connections { get; } = [];

    public BlockNode? SelectedBlock
    {
        get => _selectedBlock;
        set
        {
            if (ReferenceEquals(_selectedBlock, value))
                return;

            _selectedBlock = value;
            OnPropertyChanged();
            DeleteSelectedCommand.NotifyCanExecuteChanged();
        }
    }

    public string ProjectName
    {
        get => _projectName;
        set
        {
            if (_projectName == value)
                return;

            _projectName = value;
            OnPropertyChanged();
        }
    }

    public RelayCommand AddBlockCommand { get; }
    public RelayCommand DeleteSelectedCommand { get; }
    public RelayCommand NewProjectCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public MainViewModel()
    {
        AddBlockCommand = new RelayCommand(AddBlock);
        DeleteSelectedCommand = new RelayCommand(
            _ => DeleteSelected(),
            _ => SelectedBlock is not null);
        NewProjectCommand = new RelayCommand(_ => NewProject());
    }

    private void AddBlock(object? parameter)
    {
        if (parameter is not string value ||
            !Enum.TryParse<BlockKind>(value, ignoreCase: true, out var kind))
            return;

        var offset = (Blocks.Count % 6) * 24;
        var block = new BlockNode
        {
            Kind = kind,
            Name = $"{kind} {Blocks.Count + 1}",
            X = 100 + offset,
            Y = 100 + offset
        };

        Blocks.Add(block);
        SelectedBlock = block;
    }

    private void DeleteSelected()
    {
        if (SelectedBlock is null)
            return;

        var removedId = SelectedBlock.Id;
        Blocks.Remove(SelectedBlock);

        foreach (var connection in Connections
                     .Where(connection => connection.SourceBlockId == removedId ||
                                          connection.TargetBlockId == removedId)
                     .ToArray())
        {
            Connections.Remove(connection);
        }

        SelectedBlock = null;
    }

    public void NewProject()
    {
        Blocks.Clear();
        Connections.Clear();
        SelectedBlock = null;
        ProjectName = "Untitled";
    }

    public async Task SaveProjectAsync(string path, CancellationToken cancellationToken = default)
    {
        var project = new BlockProject
        {
            Name = ProjectName,
            Blocks = Blocks.ToList(),
            Connections = Connections.ToList()
        };

        await _projectFileService.SaveAsync(project, path, cancellationToken);
    }

    public async Task LoadProjectAsync(string path, CancellationToken cancellationToken = default)
    {
        var project = await _projectFileService.LoadAsync(path, cancellationToken);

        Blocks.Clear();
        foreach (var block in project.Blocks)
            Blocks.Add(block);

        Connections.Clear();
        foreach (var connection in project.Connections)
            Connections.Add(connection);

        SelectedBlock = null;
        ProjectName = project.Name;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
