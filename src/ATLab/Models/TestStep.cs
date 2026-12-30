using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Text.Json.Serialization;
using ATLab.Converters;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Services;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ATLab.Models;

/// <summary>
/// One test step with limits, delay, relay states, evaluation source settings and pass/fail actions. Changes of
/// nested settings are reported as property changes of the step.
/// </summary>
public partial class TestStep : ObservableObject
{
    public TestStep()
    {
        Id = Guid.NewGuid().ToString("N");
        HookEvents();
    }
    
    [JsonConstructor]
    public TestStep(string id)
    {
        Id = id;
        HookEvents();
    }
    
    [property: JsonPropertyOrder(1)]
    public string Id { get; }

    [ObservableProperty]
    [property: JsonPropertyOrder(2)]
    private int _number = 1;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(3)]
    private string _name = string.Empty;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(4)]
    private string _nominalValueExpression = "0";

    [ObservableProperty]
    [property: JsonPropertyOrder(5)]
    private string _lowerLimitExpression = "0";

    [ObservableProperty]
    [property: JsonPropertyOrder(6)]
    private string _upperLimitExpression = "0";
    
    [ObservableProperty]
    [property: JsonIgnore]
    private double _nominalValue;
    
    [ObservableProperty]
    [property: JsonIgnore]
    private double _lowerLimit;
    
    [ObservableProperty]
    [property: JsonIgnore]
    private double _upperLimit;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(7)]
    private string _unit = string.Empty;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(8)]
    private string _delayExpression = "0";
    
    [ObservableProperty]
    [property: JsonIgnore]
    private int _delay;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(9)]
    private TestEvaluationSource _evaluationSource;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(10)]
    private bool _isCustomResponseMask;

    [ObservableProperty]
    [property: JsonPropertyOrder(11)]
    private string _comment = string.Empty;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(12)]
    private bool _isShowComment;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(13)]
    private string _customMessageBoxImagePath = string.Empty;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(14)]
    private bool _isIgnoreStep;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(15)]
    private bool _isExcludeFromExport;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(16)]
    private bool _isAssignResultToVariable;

    // User Input only: the variable gets the text as entered instead of the measured value
    [ObservableProperty]
    private bool _isAssignEnteredText;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(17)]
    private string _variableName = string.Empty;

    [ObservableProperty]
    [property: JsonPropertyOrder(18)]
    private PassFailAction _onPass = new();
    
    [ObservableProperty]
    [property: JsonPropertyOrder(19)]
    private PassFailAction _onFail = new();
    
    [ObservableProperty]
    [property: JsonPropertyOrder(20)]
    private string _targetDeviceId = string.Empty;

    [ObservableProperty]
    [property: JsonPropertyOrder(21)]
    private string _scriptId = string.Empty;

    [ObservableProperty]
    [property: JsonPropertyOrder(22)]
    private ObservableCollection<CustomVariable> _scriptVariables = new();
    
    [ObservableProperty]
    [property: JsonPropertyOrder(23)]
    private ScriptCommand _command = new() { IsEvaluate = true }; // for single non-script commands, evaluate is always true
    
    [ObservableProperty]
    [property: JsonPropertyOrder(24)]
    private TestInterfaceConfig _interfaceConfig = new();
    
    [ObservableProperty]
    [property: JsonPropertyOrder(25)]
    private ExternalProgram _externalProgram = new();
    
    [ObservableProperty]
    [property: JsonPropertyOrder(26)]
    private string _expression = string.Empty;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(27)]
    private string _filePath = string.Empty;
    
    [ObservableProperty]
    [property: JsonPropertyOrder(28)]
    private ResponseMask  _responseMask = new();

    [ObservableProperty]
    [property: JsonPropertyOrder(29)]
    private RelayMatrix _matrixState = new ();

    [ObservableProperty]
    [property: JsonIgnore]
    private RelayGroup _liveStimState = new(0);

    [ObservableProperty]
    [property: JsonIgnore]
    private RelayGroup _liveExtStimState = new(0);

    [property: JsonPropertyOrder(30)]
    public RelayGroupDto? StimState { get; set; }
    
    [property: JsonPropertyOrder(31)]
    public RelayGroupDto? ExtStimState { get; set; }

    [ObservableProperty]
    [property: JsonConverter(typeof(ColorJsonConverter))]
    [property: JsonPropertyOrder(32)]
    private Color _stepColor;

    [ObservableProperty]
    [property: JsonPropertyOrder(33)]
    private BoundaryScanStepConfig _boundaryScan = new();

    [ObservableProperty]
    [property: JsonPropertyOrder(34)]
    private BoundaryScanBusStepConfig _boundaryScanBus = new();

    [ObservableProperty]
    [property: JsonPropertyOrder(35)]
    private ScopeStepConfig _scope = new();

    [ObservableProperty]
    [property: JsonPropertyOrder(36)]
    private MultimeterStepConfig _multimeter = new();

    // Applied to the measured value ({sys.Value}) before it is evaluated, empty = value stays as measured. Separate from
    // Expression, which may still hold the text of an earlier Expression source
    [ObservableProperty]
    [property: JsonPropertyOrder(37)]
    private string _resultExpression = string.Empty;
    
    [JsonIgnore]
    public IBrush StepBrush => new SolidColorBrush(StepColor);
    
    partial void OnStepColorChanged(Color value)
    {
        OnPropertyChanged(nameof(StepBrush));
    }

    private void HookEvents()
    {
        ResponseMask.IsEnabled = IsCustomResponseMask;
        ScriptVariables.CollectionChanged += ScriptVariables_CollectionChanged;
        MatrixState.PropertyChanged += Child_PropertyChanged;
        OnPass.PropertyChanged += Child_PropertyChanged;
        OnFail.PropertyChanged += Child_PropertyChanged;
        Command.PropertyChanged += Child_PropertyChanged;
        InterfaceConfig.PropertyChanged += Child_PropertyChanged;
        ExternalProgram.PropertyChanged += Child_PropertyChanged;
        ResponseMask.PropertyChanged += Child_PropertyChanged;
        LiveStimState.PropertyChanged += Child_PropertyChanged;
        LiveExtStimState.PropertyChanged += Child_PropertyChanged;
        BoundaryScan.PropertyChanged += Child_PropertyChanged;
        BoundaryScanBus.PropertyChanged += Child_PropertyChanged;
        Scope.PropertyChanged += Child_PropertyChanged;
        Multimeter.PropertyChanged += Child_PropertyChanged;
    }

    partial void OnOnPassChanged(PassFailAction? oldValue, PassFailAction newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
    }
    
    partial void OnOnFailChanged(PassFailAction? oldValue, PassFailAction newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
    }

    partial void OnCommandChanged(ScriptCommand? oldValue, ScriptCommand newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
    }
    
    partial void OnInterfaceConfigChanged(TestInterfaceConfig? oldValue, TestInterfaceConfig newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
    }
    
    partial void OnExternalProgramChanged(ExternalProgram? oldValue, ExternalProgram newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
    }
    
    partial void OnResponseMaskChanged(ResponseMask? oldValue, ResponseMask newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
        newValue.IsEnabled = IsCustomResponseMask;
    }

    partial void OnIsCustomResponseMaskChanged(bool value) => ResponseMask.IsEnabled = value;

    partial void OnBoundaryScanChanged(BoundaryScanStepConfig? oldValue, BoundaryScanStepConfig newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
    }

    partial void OnBoundaryScanBusChanged(BoundaryScanBusStepConfig? oldValue, BoundaryScanBusStepConfig newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
    }

    partial void OnScopeChanged(ScopeStepConfig? oldValue, ScopeStepConfig newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
    }

    partial void OnMultimeterChanged(MultimeterStepConfig? oldValue, MultimeterStepConfig newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
    }

    partial void OnMatrixStateChanged(RelayMatrix? oldValue, RelayMatrix newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
    }

    partial void OnLiveStimStateChanged(RelayGroup? oldValue, RelayGroup newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
    }

    partial void OnLiveExtStimStateChanged(RelayGroup? oldValue, RelayGroup newValue)
    {
        if (oldValue != null) oldValue.PropertyChanged -= Child_PropertyChanged;
        newValue.PropertyChanged += Child_PropertyChanged;
    }

    partial void OnScriptVariablesChanged(ObservableCollection<CustomVariable>? oldValue, ObservableCollection<CustomVariable> newValue)
    {
        if (oldValue != null)
        {
            oldValue.CollectionChanged -= ScriptVariables_CollectionChanged;
            foreach (var item in oldValue) item.PropertyChanged -= Child_PropertyChanged;
        }
        
        newValue.CollectionChanged += ScriptVariables_CollectionChanged;
        foreach (var item in newValue) item.PropertyChanged += Child_PropertyChanged;
        
    }

    private void ScriptVariables_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null)
        {
            foreach (CustomVariable item in e.OldItems) item.PropertyChanged -= Child_PropertyChanged;
        }

        if (e.NewItems != null)
        {
            foreach (CustomVariable item in e.NewItems) item.PropertyChanged += Child_PropertyChanged;
        }

        OnPropertyChanged(nameof(ScriptVariables));
    }

    private void Child_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (ReferenceEquals(sender, OnPass)) OnPropertyChanged(nameof(OnPass));
        else if (ReferenceEquals(sender, OnFail)) OnPropertyChanged(nameof(OnFail));
        else if (ReferenceEquals(sender, ExternalProgram)) OnPropertyChanged(nameof(ExternalProgram));
        else if (ReferenceEquals(sender, InterfaceConfig)) OnPropertyChanged(nameof(InterfaceConfig));
        else if (ReferenceEquals(sender, Command)) OnPropertyChanged(nameof(Command));
        else if (ReferenceEquals(sender, MatrixState)) OnPropertyChanged(nameof(MatrixState));
        else if (ReferenceEquals(sender, LiveStimState)) OnPropertyChanged(nameof(LiveStimState));
        else if (ReferenceEquals(sender, LiveExtStimState)) OnPropertyChanged(nameof(LiveExtStimState));
        else if (ReferenceEquals(sender, BoundaryScan)) OnPropertyChanged(nameof(BoundaryScan));
        else if (ReferenceEquals(sender, BoundaryScanBus)) OnPropertyChanged(nameof(BoundaryScanBus));
        else if (ReferenceEquals(sender, Scope)) OnPropertyChanged(nameof(Scope));
        else if (ReferenceEquals(sender, Multimeter)) OnPropertyChanged(nameof(Multimeter));
        else if (ReferenceEquals(sender, ResponseMask))
        {
            // The mask also holds the last response for the preview, which is no change of the step
            if (e.PropertyName is nameof(Models.ResponseMask.Mask) or nameof(Models.ResponseMask.Length)
                or nameof(Models.ResponseMask.Skip) or nameof(Models.ResponseMask.ResponseDisplayMode))
                OnPropertyChanged(nameof(ResponseMask));
        }
        else if (sender is CustomVariable) OnPropertyChanged(nameof(ScriptVariables));
    }

    public void UpdateDtos(PathService? pathService = null)
    {
        StimState = LiveStimState.ToDto();
        ExtStimState = LiveExtStimState.ToDto();

        if (pathService != null)
        {
            CustomMessageBoxImagePath = pathService.ToRelative(CustomMessageBoxImagePath);
            FilePath = pathService.ToRelative(FilePath);
        }
    }
    
    public void RestoreAfterLoad(PathService pathService)
    {
        CustomMessageBoxImagePath = pathService.ToAbsolute(CustomMessageBoxImagePath);
        FilePath = pathService.ToAbsolute(FilePath);
    }
    
    public void InitializeRuntimeState(IHardwareInfo hardwareInfo)
    {
        LiveStimState = new RelayGroup(hardwareInfo.StimChannelCount);
        LiveStimState.ApplyDto(StimState ?? new RelayGroupDto());

        LiveExtStimState = new RelayGroup(hardwareInfo.ExtStimChannelCount);
        LiveExtStimState.ApplyDto(ExtStimState ?? new RelayGroupDto());
    }
    
    public TestStep Clone(bool preserveId = false)
    {
        var clone = new TestStep(preserveId ? Id : Guid.NewGuid().ToString("N"))
        {
            Number = Number,
            Name = Name,
            NominalValueExpression = NominalValueExpression,
            NominalValue = NominalValue,
            LowerLimitExpression = LowerLimitExpression,
            LowerLimit = LowerLimit,
            UpperLimitExpression = UpperLimitExpression,
            UpperLimit = UpperLimit,
            Unit = Unit,
            DelayExpression = DelayExpression,
            Delay = Delay,
            EvaluationSource = EvaluationSource,
            IsCustomResponseMask = IsCustomResponseMask,
            Comment = Comment,
            IsShowComment = IsShowComment,
            CustomMessageBoxImagePath = CustomMessageBoxImagePath,
            IsIgnoreStep = IsIgnoreStep,
            IsExcludeFromExport = IsExcludeFromExport,
            IsAssignResultToVariable = IsAssignResultToVariable,
            IsAssignEnteredText = IsAssignEnteredText,
            VariableName = VariableName,
            OnPass = new PassFailAction(OnPass),
            OnFail = new PassFailAction(OnFail),
            TargetDeviceId = TargetDeviceId,
            ScriptId = ScriptId,
            Command = new ScriptCommand(Command),
            InterfaceConfig = new TestInterfaceConfig(InterfaceConfig),
            ExternalProgram = new ExternalProgram(ExternalProgram),
            Expression = Expression,
            ResultExpression = ResultExpression,
            FilePath = FilePath,
            ResponseMask = new ResponseMask(ResponseMask),
            MatrixState = new RelayMatrix(MatrixState),
            StimState = StimState != null ? new RelayGroupDto(StimState) : null,
            ExtStimState = ExtStimState != null ? new RelayGroupDto(ExtStimState) : null,
            LiveStimState = new RelayGroup(LiveStimState),
            LiveExtStimState = new RelayGroup(LiveExtStimState),
            StepColor = StepColor,
            BoundaryScan = new BoundaryScanStepConfig(BoundaryScan),
            BoundaryScanBus = new BoundaryScanBusStepConfig(BoundaryScanBus),
            Scope = new ScopeStepConfig(Scope),
            Multimeter = new MultimeterStepConfig(Multimeter)
        };
        
        clone.ScriptVariables = new ObservableCollection<CustomVariable>(
            ScriptVariables.Select(v => v.Clone())
        );

        return clone;
    }

}