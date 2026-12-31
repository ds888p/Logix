using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Logix.App.Commands;
using Logix.Core.Models;
using Logix.Core.Projects;
using Logix.Simulator;

namespace Logix.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly ProjectFileService _projectFileService = new();
    private readonly SimulationEngine _simulationEngine = new();
    private BlockNode? _selectedBlock;
    private string _projectName = "Untitled";
    private string _simulationStatus = "Simulation stopped";
    private string _timerPresetText = string.Empty;
    private string _timerPresetValidationMessage = string.Empty;
    private bool _isSimulationRunning;
    private IReadOnlyDictionary<(Guid BlockId, string PortId), bool> _simulationValues =
        new Dictionary<(Guid, string), bool>();

    public ObservableCollection<BlockNode> Blocks { get; } = [];
    public ObservableCollection<BlockConnection> Connections { get; } = [];
    public ObservableCollection<DigitalInputViewModel> DigitalInputs { get; } = [];

    public BlockNode? SelectedBlock
    {
        get => _selectedBlock;
        set
        {
            if (ReferenceEquals(_selectedBlock, value)) return;
            _selectedBlock = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsTimerSelected));
            TimerPresetValidationMessage = string.Empty;
            TimerPresetText = value?.Kind == BlockKind.TimerOnDelay
                ? value.PresetMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : string.Empty;
            DeleteSelectedCommand.NotifyCanExecuteChanged();
        }
    }

    public bool IsTimerSelected => SelectedBlock?.Kind == BlockKind.TimerOnDelay;

    public string TimerPresetText
    {
        get => _timerPresetText;
        set
        {
            if (_timerPresetText == value) return;
            _timerPresetText = value;
            OnPropertyChanged();

            if (SelectedBlock?.Kind != BlockKind.TimerOnDelay)
                return;

            if (int.TryParse(value, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var milliseconds) &&
                milliseconds > 0)
            {
                SelectedBlock.PresetMilliseconds = milliseconds;
                TimerPresetValidationMessage = string.Empty;
            }
            else
            {
                TimerPresetValidationMessage = "Enter a whole number greater than zero.";
            }
        }
    }

    public string TimerPresetValidationMessage
    {
        get => _timerPresetValidationMessage;
        private set
        {
            if (_timerPresetValidationMessage == value) return;
            _timerPresetValidationMessage = value;
            OnPropertyChanged();
        }
    }

    public string ProjectName
    {
        get => _projectName;
        set
        {
            if (_projectName == value) return;
            _projectName = value;
            OnPropertyChanged();
        }
    }

    public bool IsSimulationRunning
    {
        get => _isSimulationRunning;
        private set
        {
            if (_isSimulationRunning == value) return;
            _isSimulationRunning = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SimulationButtonText));
        }
    }

    public string SimulationButtonText => IsSimulationRunning ? "Stop simulation" : "Start simulation";

    public string SimulationStatus
    {
        get => _simulationStatus;
        private set
        {
            if (_simulationStatus == value) return;
            _simulationStatus = value;
            OnPropertyChanged();
        }
    }

    public IReadOnlyDictionary<(Guid BlockId, string PortId), bool> SimulationValues
    {
        get => _simulationValues;
        private set
        {
            _simulationValues = value;
            OnPropertyChanged();
        }
    }

    public RelayCommand AddBlockCommand { get; }
    public RelayCommand DeleteSelectedCommand { get; }
    public RelayCommand NewProjectCommand { get; }
    public RelayCommand ToggleSimulationCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public MainViewModel()
    {
        AddBlockCommand = new RelayCommand(AddBlock);
        DeleteSelectedCommand = new RelayCommand(_ => DeleteSelected(), _ => SelectedBlock is not null);
        NewProjectCommand = new RelayCommand(_ => NewProject());
        ToggleSimulationCommand = new RelayCommand(_ => ToggleSimulation());
        Blocks.CollectionChanged += OnBlocksChanged;
        Connections.CollectionChanged += OnConnectionsChanged;
    }

    private void OnBlocksChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        SynchronizeDigitalInputs();
        if (IsSimulationRunning) RunSimulation();
    }

    private void OnConnectionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (IsSimulationRunning) RunSimulation();
    }

    private void SynchronizeDigitalInputs()
    {
        var desired = Blocks.Where(block => block.Kind == BlockKind.Input).ToArray();
        foreach (var stale in DigitalInputs.Where(item => desired.All(block => block.Id != item.BlockId)).ToArray())
            DigitalInputs.Remove(stale);

        foreach (var block in desired)
        {
            if (DigitalInputs.Any(item => item.BlockId == block.Id)) continue;
            DigitalInputs.Add(new DigitalInputViewModel(block.Id, block.Name, OnDigitalInputChanged));
        }
    }

    private void OnDigitalInputChanged()
    {
        if (IsSimulationRunning) RunSimulation();
    }

    private void ToggleSimulation()
    {
        if (IsSimulationRunning)
        {
            IsSimulationRunning = false;
            SimulationValues = new Dictionary<(Guid, string), bool>();
            SimulationStatus = "Simulation stopped";
            return;
        }

        IsSimulationRunning = true;
        RunSimulation();
    }

    private void RunSimulation()
    {
        var project = new BlockProject
        {
            Name = ProjectName,
            Blocks = Blocks.ToList(),
            Connections = Connections.ToList()
        };
        var inputs = DigitalInputs.ToDictionary(item => item.BlockId, item => item.IsOn);
        var result = _simulationEngine.Execute(project, inputs);

        SimulationValues = result.Values;
        SimulationStatus = result.Succeeded
            ? $"Running • {result.OutputValues.Count} output(s) evaluated"
            : $"Simulation error • {string.Join(" | ", result.Errors)}";
    }

    private void AddBlock(object? parameter)
    {
        if (parameter is not string value ||
            !Enum.TryParse<BlockKind>(value, ignoreCase: true, out var kind)) return;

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
        if (SelectedBlock is null) return;
        var removedId = SelectedBlock.Id;
        Blocks.Remove(SelectedBlock);
        foreach (var connection in Connections
                     .Where(connection => connection.SourceBlockId == removedId ||
                                          connection.TargetBlockId == removedId).ToArray())
            Connections.Remove(connection);
        SelectedBlock = null;
    }

    public void NewProject()
    {
        IsSimulationRunning = false;
        Blocks.Clear();
        Connections.Clear();
        DigitalInputs.Clear();
        SimulationValues = new Dictionary<(Guid, string), bool>();
        SimulationStatus = "Simulation stopped";
        SelectedBlock = null;
        ProjectName = "Untitled";
    }

    public async Task SaveProjectAsync(string path, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(TimerPresetValidationMessage))
            throw new InvalidOperationException("The selected TON preset is invalid. Enter a positive whole number before saving.");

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
        IsSimulationRunning = false;
        var project = await _projectFileService.LoadAsync(path, cancellationToken);
        Blocks.Clear();
        foreach (var block in project.Blocks) Blocks.Add(block);
        Connections.Clear();
        foreach (var connection in project.Connections) Connections.Add(connection);
        SynchronizeDigitalInputs();
        SimulationValues = new Dictionary<(Guid, string), bool>();
        SimulationStatus = "Simulation stopped";
        SelectedBlock = null;
        ProjectName = project.Name;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class DigitalInputViewModel : INotifyPropertyChanged
{
    private readonly Action _valueChanged;
    private bool _isOn;

    public Guid BlockId { get; }
    public string Name { get; }

    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (_isOn == value) return;
            _isOn = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsOn)));
            _valueChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public DigitalInputViewModel(Guid blockId, string name, Action valueChanged)
    {
        BlockId = blockId;
        Name = name;
        _valueChanged = valueChanged;
    }
}
