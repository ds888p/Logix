using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Logix.App.Commands;
using Logix.Core.Models;
using Logix.Core.Projects;
using Logix.Core.Validation;
using Logix.Simulator;
using System.Windows.Threading;

namespace Logix.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly ProjectFileService _projectFileService = new();
    private readonly ScanCycleEngine _scanCycleEngine = new();
    private readonly DispatcherTimer _simulationTimer;
    private long _lastScanTimestamp;
    private BlockNode? _selectedBlock;
    private string _projectName = "Untitled";
    private string _simulationStatus = "Simulation stopped";
    private string _timerPresetText = string.Empty;
    private string _timerPresetValidationMessage = string.Empty;
    private string _counterPresetText = string.Empty;
    private string _counterPresetValidationMessage = string.Empty;
    private string _numericValueText = string.Empty;
    private string _numericValueValidationMessage = string.Empty;
    private string _integerValueText = string.Empty;
    private string _integerValueValidationMessage = string.Empty;
    private string _tagNameText = string.Empty;
    private string _tagNameValidationMessage = string.Empty;
    private ProjectTag? _selectedTag;
    private ProjectTag? _selectedProjectTag;
    private int _blockVisualRevision;
    private string _tagValueText = string.Empty;
    private string _tagValidationMessage = string.Empty;
    private IReadOnlyDictionary<Guid, double> _numericOutputValues = new Dictionary<Guid, double>();
    private IReadOnlyDictionary<(Guid BlockId, string PortId), long> _integerValues = new Dictionary<(Guid, string), long>();
    private IReadOnlyDictionary<Guid, long> _integerOutputValues = new Dictionary<Guid, long>();
    private IReadOnlyDictionary<(Guid BlockId, string PortId), double> _numericValues = new Dictionary<(Guid, string), double>();
    private IReadOnlyDictionary<Guid, long> _counterValues = new Dictionary<Guid, long>();
    private bool _isSimulationRunning;
    private IReadOnlyDictionary<(Guid BlockId, string PortId), bool> _simulationValues =
        new Dictionary<(Guid, string), bool>();

    public ObservableCollection<BlockNode> Blocks { get; } = [];
    public ObservableCollection<BlockConnection> Connections { get; } = [];
    public ObservableCollection<WireJunction> Junctions { get; } = [];
    public ObservableCollection<DigitalInputViewModel> DigitalInputs { get; } = [];
    public ObservableCollection<RealInputViewModel> RealInputs { get; } = [];
    public ObservableCollection<IntegerInputViewModel> IntegerInputs { get; } = [];
    public ObservableCollection<ProjectTag> Tags { get; } = [];
    public IReadOnlyList<BlockDataType> TagDataTypes { get; } = Enum.GetValues<BlockDataType>();
    public IReadOnlyList<ProjectTag> AvailableProjectTags => SelectedBlock is null
        ? Array.Empty<ProjectTag>()
        : Tags.Where(tag => tag.DataType == GetRequiredTagType(SelectedBlock.Kind)).ToArray();

    public int BlockVisualRevision
    {
        get => _blockVisualRevision;
        private set { if (_blockVisualRevision == value) return; _blockVisualRevision = value; OnPropertyChanged(); }
    }

    public ProjectTag? SelectedProjectTag
    {
        get => _selectedProjectTag;
        set
        {
            if (ReferenceEquals(_selectedProjectTag, value)) return;
            _selectedProjectTag = value;
            if (SelectedBlock is not null && IsTagAccessBlock(SelectedBlock.Kind))
                SelectedBlock.ReferencedTagName = value?.Name ?? string.Empty;
            BlockVisualRevision++;
            OnPropertyChanged();
        }
    }

    public ProjectTag? SelectedTag
    {
        get => _selectedTag;
        set
        {
            if (ReferenceEquals(_selectedTag, value)) return;
            _selectedTag = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedTagDataType));
            OnPropertyChanged(nameof(SelectedTagName));
            OnPropertyChanged(nameof(SelectedTagDescription));
            TagValueText = value is null ? string.Empty : GetTagValueText(value);
            TagValidationMessage = string.Empty;
            OnPropertyChanged(nameof(AvailableProjectTags));
            RefreshSelectedProjectTag();
            DeleteSelectedTagCommand.NotifyCanExecuteChanged();
        }
    }

    public BlockDataType SelectedTagDataType
    {
        get => SelectedTag?.DataType ?? BlockDataType.Boolean;
        set
        {
            if (SelectedTag is null || SelectedTag.DataType == value) return;
            SelectedTag.DataType = value;
            OnPropertyChanged();
            TagValueText = GetTagValueText(SelectedTag);
            TagValidationMessage = string.Empty;
            OnPropertyChanged(nameof(AvailableProjectTags));
            RefreshSelectedProjectTag();
        }
    }

    public string SelectedTagName
    {
        get => SelectedTag?.Name ?? string.Empty;
        set
        {
            if (SelectedTag is null || SelectedTag.Name == value) return;
            SelectedTag.Name = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AvailableProjectTags));
            RefreshSelectedProjectTag();
            TagValidationMessage = ValidateSelectedTag();
        }
    }

    public string SelectedTagDescription
    {
        get => SelectedTag?.Description ?? string.Empty;
        set
        {
            if (SelectedTag is null || SelectedTag.Description == value) return;
            SelectedTag.Description = value;
            OnPropertyChanged();
        }
    }

    public string TagValueText
    {
        get => _tagValueText;
        set
        {
            if (_tagValueText == value) return;
            _tagValueText = value;
            OnPropertyChanged();
            if (SelectedTag is null) return;

            switch (SelectedTag.DataType)
            {
                case BlockDataType.Boolean when bool.TryParse(value, out var booleanValue):
                    SelectedTag.InitialBooleanValue = booleanValue;
                    TagValidationMessage = string.Empty;
                    break;
                case BlockDataType.Integer when long.TryParse(value, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out var integerValue):
                    SelectedTag.InitialIntegerValue = integerValue;
                    TagValidationMessage = string.Empty;
                    break;
                case BlockDataType.Real when double.TryParse(value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var realValue) && double.IsFinite(realValue):
                    SelectedTag.InitialRealValue = realValue;
                    TagValidationMessage = string.Empty;
                    break;
                default:
                    TagValidationMessage = SelectedTag.DataType switch
                    {
                        BlockDataType.Boolean => "Enter true or false.",
                        BlockDataType.Integer => "Enter a signed 64-bit integer.",
                        _ => "Enter a finite number, for example 12.5."
                    };
                    break;
            }
        }
    }

    public string TagValidationMessage
    {
        get => _tagValidationMessage;
        private set { if (_tagValidationMessage == value) return; _tagValidationMessage = value; OnPropertyChanged(); }
    }

    private static string GetTagValueText(ProjectTag tag) => tag.DataType switch
    {
        BlockDataType.Boolean => tag.InitialBooleanValue.ToString().ToLowerInvariant(),
        BlockDataType.Integer => tag.InitialIntegerValue.ToString(System.Globalization.CultureInfo.InvariantCulture),
        _ => tag.InitialRealValue.ToString("G", System.Globalization.CultureInfo.InvariantCulture)
    };

    private string ValidateSelectedTag()
    {
        if (SelectedTag is null) return string.Empty;
        var issues = new ProjectValidator().Validate(new BlockProject { Tags = Tags.ToList(), Blocks = Blocks.ToList() });
        return string.Join(" ", issues.Where(issue => issue.Code.StartsWith("TAG", StringComparison.Ordinal))
            .Select(issue => issue.Message));
    }

    private void AddTag(object? _)
    {
        var index = 1;
        while (Tags.Any(tag => string.Equals(tag.Name, $"Tag_{index}", StringComparison.OrdinalIgnoreCase))) index++;
        var tag = new ProjectTag { Name = $"Tag_{index}", DataType = BlockDataType.Boolean };
        Tags.Add(tag);
        SelectedTag = tag;
    }

    private void DeleteSelectedTag(object? _)
    {
        if (SelectedTag is null) return;
        var index = Tags.IndexOf(SelectedTag);
        Tags.Remove(SelectedTag);
        SelectedTag = Tags.Count == 0 ? null : Tags[Math.Min(index, Tags.Count - 1)];
    }

    public BlockNode? SelectedBlock
    {
        get => _selectedBlock;
        set
        {
            if (ReferenceEquals(_selectedBlock, value)) return;
            _selectedBlock = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsTimerSelected));
            OnPropertyChanged(nameof(IsCounterSelected));
            OnPropertyChanged(nameof(IsRealConstantSelected));
            OnPropertyChanged(nameof(IsIntegerConstantSelected));
            OnPropertyChanged(nameof(IsIoBlockSelected));
            OnPropertyChanged(nameof(IsTagAccessBlockSelected));
            OnPropertyChanged(nameof(AvailableProjectTags));
            TimerPresetValidationMessage = string.Empty;
            CounterPresetValidationMessage = string.Empty;
            TimerPresetText = value?.Kind == BlockKind.TimerOnDelay
                ? value.PresetMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : string.Empty;
            CounterPresetText = value?.Kind == BlockKind.Counter
                ? value.PresetCount.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : string.Empty;
            NumericValueValidationMessage = string.Empty;
            NumericValueText = value?.Kind == BlockKind.RealConstant
                ? value.NumericValue.ToString("G", System.Globalization.CultureInfo.InvariantCulture)
                : string.Empty;
            IntegerValueValidationMessage = string.Empty;
            IntegerValueText = value?.Kind == BlockKind.IntegerConstant
                ? value.IntegerValue.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : string.Empty;
            TagNameValidationMessage = string.Empty;
            TagNameText = value is not null && IsPhysicalIoBlock(value.Kind)
                ? value.TagName
                : string.Empty;
            RefreshSelectedProjectTag();
            DeleteSelectedCommand.NotifyCanExecuteChanged();
        }
    }

    public bool IsTimerSelected => SelectedBlock?.Kind == BlockKind.TimerOnDelay;

    public bool IsCounterSelected => SelectedBlock?.Kind == BlockKind.Counter;

    public bool IsRealConstantSelected => SelectedBlock?.Kind == BlockKind.RealConstant;

    public bool IsIntegerConstantSelected => SelectedBlock?.Kind == BlockKind.IntegerConstant;

    public bool IsIoBlockSelected => SelectedBlock is not null && IsPhysicalIoBlock(SelectedBlock.Kind);

    public bool IsTagAccessBlockSelected => SelectedBlock is not null && IsTagAccessBlock(SelectedBlock.Kind);

    private static bool IsTagAccessBlock(BlockKind kind) => kind is
        BlockKind.BooleanTagRead or BlockKind.BooleanTagWrite or
        BlockKind.IntegerTagRead or BlockKind.IntegerTagWrite or
        BlockKind.RealTagRead or BlockKind.RealTagWrite;

    private static BlockDataType GetRequiredTagType(BlockKind kind) => kind switch
    {
        BlockKind.BooleanTagRead or BlockKind.BooleanTagWrite => BlockDataType.Boolean,
        BlockKind.IntegerTagRead or BlockKind.IntegerTagWrite => BlockDataType.Integer,
        BlockKind.RealTagRead or BlockKind.RealTagWrite => BlockDataType.Real,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private void RefreshSelectedProjectTag()
    {
        var match = SelectedBlock is not null && IsTagAccessBlock(SelectedBlock.Kind)
            ? Tags.FirstOrDefault(tag =>
                tag.DataType == GetRequiredTagType(SelectedBlock.Kind) &&
                string.Equals(tag.Name, SelectedBlock.ReferencedTagName, StringComparison.OrdinalIgnoreCase))
            : null;
        if (!ReferenceEquals(_selectedProjectTag, match))
        {
            _selectedProjectTag = match;
            BlockVisualRevision++;
            OnPropertyChanged(nameof(SelectedProjectTag));
        }
        OnPropertyChanged(nameof(AvailableProjectTags));
    }

    public string TagNameText
    {
        get => _tagNameText;
        set
        {
            if (_tagNameText == value) return;
            _tagNameText = value;
            OnPropertyChanged();

            if (SelectedBlock is null || !IsPhysicalIoBlock(SelectedBlock.Kind))
                return;

            var normalized = value.Trim();
            if (!string.IsNullOrEmpty(normalized) &&
                (!IsValidTagName(normalized) ||
                 Blocks.Any(block => block.Id != SelectedBlock.Id &&
                     IsPhysicalIoBlock(block.Kind) &&
                     string.Equals(block.TagName, normalized, StringComparison.OrdinalIgnoreCase))))
            {
                TagNameValidationMessage = IsValidTagName(normalized)
                    ? $"Tag '{normalized}' is already in use."
                    : "Use a letter or underscore first, followed by letters, digits or underscores.";
            }
            else
            {
                SelectedBlock.TagName = normalized;
                TagNameValidationMessage = string.Empty;
            }
        }
    }

    public string TagNameValidationMessage
    {
        get => _tagNameValidationMessage;
        private set
        {
            if (_tagNameValidationMessage == value) return;
            _tagNameValidationMessage = value;
            OnPropertyChanged();
        }
    }

    private static bool IsPhysicalIoBlock(BlockKind kind) => kind is
        BlockKind.Input or BlockKind.Output or BlockKind.RealInput or
        BlockKind.RealOutput or BlockKind.IntegerInput or BlockKind.IntegerOutput;

    private static bool IsValidTagName(string name)
    {
        if (name.Length == 0 || !(char.IsLetter(name[0]) || name[0] == '_'))
            return false;
        return name.Skip(1).All(character => char.IsLetterOrDigit(character) || character == '_');
    }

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

    public string CounterPresetText
    {
        get => _counterPresetText;
        set
        {
            if (_counterPresetText == value) return;
            _counterPresetText = value;
            OnPropertyChanged();

            if (SelectedBlock?.Kind != BlockKind.Counter)
                return;

            if (int.TryParse(value, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var count) &&
                count > 0)
            {
                SelectedBlock.PresetCount = count;
                CounterPresetValidationMessage = string.Empty;
            }
            else
            {
                CounterPresetValidationMessage = "Enter a whole number greater than zero.";
            }
        }
    }

    public string NumericValueText
    {
        get => _numericValueText;
        set
        {
            if (_numericValueText == value) return;
            _numericValueText = value;
            OnPropertyChanged();

            if (SelectedBlock?.Kind != BlockKind.RealConstant)
                return;

            if (double.TryParse(value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var numericValue) &&
                double.IsFinite(numericValue))
            {
                SelectedBlock.NumericValue = numericValue;
                NumericValueValidationMessage = string.Empty;
            }
            else
            {
                NumericValueValidationMessage = "Enter a finite number (for example, 12.5).";
            }
        }
    }

    public string IntegerValueText
    {
        get => _integerValueText;
        set
        {
            if (_integerValueText == value) return;
            _integerValueText = value;
            OnPropertyChanged();

            if (SelectedBlock?.Kind != BlockKind.IntegerConstant)
                return;

            if (long.TryParse(value, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out var integerValue))
            {
                SelectedBlock.IntegerValue = integerValue;
                IntegerValueValidationMessage = string.Empty;
            }
            else
            {
                IntegerValueValidationMessage = "Enter a whole number in the signed 64-bit range.";
            }
        }
    }

    public string IntegerValueValidationMessage
    {
        get => _integerValueValidationMessage;
        private set
        {
            if (_integerValueValidationMessage == value) return;
            _integerValueValidationMessage = value;
            OnPropertyChanged();
        }
    }

    public string NumericValueValidationMessage
    {
        get => _numericValueValidationMessage;
        private set
        {
            if (_numericValueValidationMessage == value) return;
            _numericValueValidationMessage = value;
            OnPropertyChanged();
        }
    }

    public string CounterPresetValidationMessage
    {
        get => _counterPresetValidationMessage;
        private set
        {
            if (_counterPresetValidationMessage == value) return;
            _counterPresetValidationMessage = value;
            OnPropertyChanged();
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

    public IReadOnlyDictionary<(Guid BlockId, string PortId), double> NumericValues
    {
        get => _numericValues;
        private set
        {
            _numericValues = value;
            OnPropertyChanged();
        }
    }

    public IReadOnlyDictionary<Guid, double> NumericOutputValues
    {
        get => _numericOutputValues;
        private set
        {
            _numericOutputValues = value;
            OnPropertyChanged();
        }
    }

    public IReadOnlyDictionary<(Guid BlockId, string PortId), long> IntegerValues
    {
        get => _integerValues;
        private set { _integerValues = value; OnPropertyChanged(); }
    }

    public IReadOnlyDictionary<Guid, long> IntegerOutputValues
    {
        get => _integerOutputValues;
        private set { _integerOutputValues = value; OnPropertyChanged(); }
    }

    public IReadOnlyDictionary<Guid, long> CounterValues
    {
        get => _counterValues;
        private set
        {
            _counterValues = value;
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
    public RelayCommand AddTagCommand { get; }
    public RelayCommand DeleteSelectedTagCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public MainViewModel()
    {
        AddBlockCommand = new RelayCommand(AddBlock);
        DeleteSelectedCommand = new RelayCommand(_ => DeleteSelected(), _ => SelectedBlock is not null);
        NewProjectCommand = new RelayCommand(_ => NewProject());
        ToggleSimulationCommand = new RelayCommand(_ => ToggleSimulation());
        AddTagCommand = new RelayCommand(AddTag);
        DeleteSelectedTagCommand = new RelayCommand(DeleteSelectedTag, _ => SelectedTag is not null);
        _simulationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _simulationTimer.Tick += (_, _) => RunSimulation(ElapsedSinceLastScan());
        Blocks.CollectionChanged += OnBlocksChanged;
        Connections.CollectionChanged += OnConnectionsChanged;
        Tags.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(AvailableProjectTags));
            RefreshSelectedProjectTag();
        };
    }

    private void OnBlocksChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        SynchronizeDigitalInputs();
        SynchronizeNumericInputs();
        if (IsSimulationRunning) RunSimulation(ElapsedSinceLastScan());
    }

    private void OnConnectionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        PruneUnusedJunctions();
        if (IsSimulationRunning) RunSimulation(ElapsedSinceLastScan());
    }

    private void PruneUnusedJunctions()
    {
        var referenced = Connections
            .SelectMany(connection => connection.JunctionIds ?? [])
            .ToHashSet();
        foreach (var junction in Junctions.Where(junction => !referenced.Contains(junction.Id)).ToArray())
            Junctions.Remove(junction);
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

    private void SynchronizeNumericInputs()
    {
        var realBlocks = Blocks.Where(block => block.Kind == BlockKind.RealInput).ToArray();
        foreach (var stale in RealInputs.Where(item => realBlocks.All(block => block.Id != item.BlockId)).ToArray())
            RealInputs.Remove(stale);
        foreach (var block in realBlocks)
        {
            if (RealInputs.Any(item => item.BlockId == block.Id)) continue;
            RealInputs.Add(new RealInputViewModel(block.Id, block.Name, OnNumericInputChanged));
        }

        var integerBlocks = Blocks.Where(block => block.Kind == BlockKind.IntegerInput).ToArray();
        foreach (var stale in IntegerInputs.Where(item => integerBlocks.All(block => block.Id != item.BlockId)).ToArray())
            IntegerInputs.Remove(stale);
        foreach (var block in integerBlocks)
        {
            if (IntegerInputs.Any(item => item.BlockId == block.Id)) continue;
            IntegerInputs.Add(new IntegerInputViewModel(block.Id, block.Name, OnNumericInputChanged));
        }
    }

    private void OnDigitalInputChanged()
    {
        if (IsSimulationRunning) RunSimulation(ElapsedSinceLastScan());
    }

    private void OnNumericInputChanged()
    {
        if (IsSimulationRunning) RunSimulation(ElapsedSinceLastScan());
    }

    private void ToggleSimulation()
    {
        if (IsSimulationRunning)
        {
            StopSimulation();
            return;
        }

        _scanCycleEngine.Reset();
        _lastScanTimestamp = Stopwatch.GetTimestamp();
        IsSimulationRunning = true;
        RunSimulation(TimeSpan.Zero);
        if (IsSimulationRunning)
            _simulationTimer.Start();
    }

    private void StopSimulation()
    {
        _simulationTimer.Stop();
        IsSimulationRunning = false;
        _scanCycleEngine.Reset();
        SimulationValues = new Dictionary<(Guid, string), bool>();
        CounterValues = new Dictionary<Guid, long>();
        NumericOutputValues = new Dictionary<Guid, double>();
        NumericValues = new Dictionary<(Guid, string), double>();
        IntegerValues = new Dictionary<(Guid, string), long>();
        IntegerOutputValues = new Dictionary<Guid, long>();
        SimulationStatus = "Simulation stopped";
    }

    private TimeSpan ElapsedSinceLastScan()
    {
        var now = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(_lastScanTimestamp, now);
        _lastScanTimestamp = now;
        return elapsed;
    }

    private void RunSimulation(TimeSpan elapsedSincePreviousScan)
    {
        var project = new BlockProject
        {
            Name = ProjectName,
            Blocks = Blocks.ToList(),
            Connections = Connections.ToList(),
            Junctions = Junctions.ToList(),
            Tags = Tags.ToList()
        };
        var inputs = DigitalInputs.ToDictionary(item => item.BlockId, item => item.IsOn);
        var realInputs = RealInputs.ToDictionary(item => item.BlockId, item => item.Value);
        var integerInputs = IntegerInputs.ToDictionary(item => item.BlockId, item => item.Value);
        var result = _scanCycleEngine.ExecuteScan(
            project, inputs, elapsedSincePreviousScan, realInputs, integerInputs);

        SimulationValues = result.Simulation.Values;
        CounterValues = result.Simulation.CounterValues;
        NumericValues = result.Simulation.NumericValues;
        NumericOutputValues = result.Simulation.NumericOutputValues;
        IntegerValues = result.Simulation.IntegerValues;
        IntegerOutputValues = result.Simulation.IntegerOutputValues;
        if (result.Succeeded)
        {
            SimulationStatus =
                $"Running • Scan {result.CycleNumber} • {result.Simulation.OutputValues.Count} output(s) evaluated";
        }
        else
        {
            _simulationTimer.Stop();
            IsSimulationRunning = false;
            SimulationStatus = $"Simulation error • {string.Join(" | ", result.Simulation.Errors)}";
        }
    }

    private void AddBlock(object? parameter)
    {
        if (parameter is not string value ||
            !Enum.TryParse<BlockKind>(value, ignoreCase: true, out var kind)) return;

        var offset = (Blocks.Count % 6) * 24;
        var blockNumber = Blocks.Count + 1;
        var tagPrefix = kind switch
        {
            BlockKind.Input => "DI",
            BlockKind.Output => "DO",
            BlockKind.RealInput => "AI",
            BlockKind.RealOutput => "AO",
            BlockKind.IntegerInput => "II",
            BlockKind.IntegerOutput => "IO",
            _ => string.Empty
        };
        var tagIndex = 1;
        while (!string.IsNullOrEmpty(tagPrefix) &&
               Blocks.Any(existing => string.Equals(existing.TagName, $"{tagPrefix}_{tagIndex}",
                   StringComparison.OrdinalIgnoreCase)))
            tagIndex++;

        var block = new BlockNode
        {
            Kind = kind,
            Name = $"{kind} {blockNumber}",
            TagName = string.IsNullOrEmpty(tagPrefix) ? string.Empty : $"{tagPrefix}_{tagIndex}",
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
        StopSimulation();
        Blocks.Clear();
        Connections.Clear();
        Junctions.Clear();
        Tags.Clear();
        SelectedTag = null;
        DigitalInputs.Clear();
        RealInputs.Clear();
        IntegerInputs.Clear();
        SimulationValues = new Dictionary<(Guid, string), bool>();
        CounterValues = new Dictionary<Guid, long>();
        NumericValues = new Dictionary<(Guid, string), double>();
        NumericOutputValues = new Dictionary<Guid, double>();
        IntegerValues = new Dictionary<(Guid, string), long>();
        IntegerOutputValues = new Dictionary<Guid, long>();
        SimulationStatus = "Simulation stopped";
        SelectedBlock = null;
        ProjectName = "Untitled";
    }

    public async Task SaveProjectAsync(string path, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(TagValidationMessage) ||
            !string.IsNullOrEmpty(TimerPresetValidationMessage) ||
            !string.IsNullOrEmpty(CounterPresetValidationMessage) ||
            !string.IsNullOrEmpty(NumericValueValidationMessage) ||
            !string.IsNullOrEmpty(IntegerValueValidationMessage) ||
            !string.IsNullOrEmpty(TagNameValidationMessage))
            throw new InvalidOperationException("The selected block configuration is invalid. Correct it before saving.");

        var project = new BlockProject
        {
            Name = ProjectName,
            Blocks = Blocks.ToList(),
            Connections = Connections.ToList(),
            Tags = Tags.ToList()
        };
        var tagErrors = new ProjectValidator().Validate(project)
            .Where(issue => issue.Code.StartsWith("TAG", StringComparison.Ordinal))
            .ToArray();
        if (tagErrors.Length > 0)
            throw new InvalidOperationException(string.Join(Environment.NewLine, tagErrors.Select(issue => issue.Message)));

        await _projectFileService.SaveAsync(project, path, cancellationToken);
    }

    public async Task LoadProjectAsync(string path, CancellationToken cancellationToken = default)
    {
        StopSimulation();
        var project = await _projectFileService.LoadAsync(path, cancellationToken);
        Blocks.Clear();
        foreach (var block in project.Blocks) Blocks.Add(block);
        Connections.Clear();
        foreach (var connection in project.Connections) Connections.Add(connection);
        Junctions.Clear();
        foreach (var junction in project.Junctions ?? []) Junctions.Add(junction);
        Tags.Clear();
        foreach (var tag in project.Tags ?? []) Tags.Add(tag);
        SelectedTag = Tags.FirstOrDefault();
        SynchronizeDigitalInputs();
        SynchronizeNumericInputs();
        SimulationValues = new Dictionary<(Guid, string), bool>();
        CounterValues = new Dictionary<Guid, long>();
        IntegerValues = new Dictionary<(Guid, string), long>();
        IntegerOutputValues = new Dictionary<Guid, long>();
        NumericValues = new Dictionary<(Guid, string), double>();
        NumericOutputValues = new Dictionary<Guid, double>();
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

public sealed class RealInputViewModel : INotifyPropertyChanged
{
    private readonly Action _valueChanged;
    private string _valueText = "0";
    private double _value;

    public Guid BlockId { get; }
    public string Name { get; }
    public double Value => _value;

    public string ValueText
    {
        get => _valueText;
        set
        {
            if (_valueText == value) return;
            _valueText = value;
            if (double.TryParse(value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var parsed) &&
                double.IsFinite(parsed))
            {
                _value = parsed;
                OnPropertyChanged(nameof(Value));
                ValidationMessage = string.Empty;
                _valueChanged();
            }
            else
            {
                ValidationMessage = "Enter a finite number.";
            }
            OnPropertyChanged();
        }
    }

    private string _validationMessage = string.Empty;
    public string ValidationMessage
    {
        get => _validationMessage;
        private set { if (_validationMessage == value) return; _validationMessage = value; OnPropertyChanged(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public RealInputViewModel(Guid blockId, string name, Action valueChanged)
    {
        BlockId = blockId;
        Name = name;
        _valueChanged = valueChanged;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class IntegerInputViewModel : INotifyPropertyChanged
{
    private readonly Action _valueChanged;
    private string _valueText = "0";
    private long _value;

    public Guid BlockId { get; }
    public string Name { get; }
    public long Value => _value;

    public string ValueText
    {
        get => _valueText;
        set
        {
            if (_valueText == value) return;
            _valueText = value;
            if (long.TryParse(value, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out var parsed))
            {
                _value = parsed;
                OnPropertyChanged(nameof(Value));
                ValidationMessage = string.Empty;
                _valueChanged();
            }
            else
            {
                ValidationMessage = "Enter a signed 64-bit integer.";
            }
            OnPropertyChanged();
        }
    }

    private string _validationMessage = string.Empty;
    public string ValidationMessage
    {
        get => _validationMessage;
        private set { if (_validationMessage == value) return; _validationMessage = value; OnPropertyChanged(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IntegerInputViewModel(Guid blockId, string name, Action valueChanged)
    {
        BlockId = blockId;
        Name = name;
        _valueChanged = valueChanged;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
