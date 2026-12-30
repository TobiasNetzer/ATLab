using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Records;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.ViewModels;

/// <summary>
/// A script being edited on the Scripting tab, with its commands and variables. The edits are a copy: test steps use
/// the script as it was last saved.
/// </summary>
public partial class ScriptViewModel : ViewModelBase
{
    private readonly IScriptRepository _repository;

    // The script as in its file, also used by the test steps
    private CustomScript _saved;

    // The variables with their name in the file, to find the ones that are renamed or removed when saving
    private Dictionary<CustomVariable, string> _savedNames = new();

    // The variables with their last valid name
    private readonly Dictionary<CustomVariable, string> _validNames = new();

    private string _name;
    private string? _description;

    [ObservableProperty]
    private bool _isDirty;

    public ObservableCollection<ScriptCommandViewModel> Commands { get; } = new();
    public ObservableCollection<CustomVariable> Variables { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedCommand))]
    private int _selectedCommandIndex;

    // Command whose response check is shown below the command list
    public ScriptCommandViewModel? SelectedCommand =>
        SelectedCommandIndex >= 0 && SelectedCommandIndex < Commands.Count ? Commands[SelectedCommandIndex] : null;

    [ObservableProperty]
    private int _selectedVariableIndex;
    
    public string Id => _saved.Id;

    /// <summary>The variables with their default values as last saved.</summary>
    public IReadOnlyList<CustomVariable> SavedVariables => _saved.Variables;

    public string Name
    {
        get => _name;
        set
        {
            if (_name != value)
            {
                _name = value;
                IsDirty = true;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayName));
            }
        }
    }

    public string? Description
    {
        get => _description;
        set
        {
            if (_description != value)
            {
                _description = value;
                IsDirty = true;
                OnPropertyChanged();
            }
        }
    }

    public string DisplayName => IsDirty ? $"{Name}*" : Name;

    public ScriptViewModel(IScriptRepository repository, CustomScript script, bool isNew = false)
    {
        _repository = repository;
        _saved = script;
        _name = script.Name;
        _description = script.Description;

        Commands.CollectionChanged += Commands_CollectionChanged;
        Variables.CollectionChanged += Variables_CollectionChanged;

        foreach (var command in script.Commands)
            Commands.Add(new ScriptCommandViewModel(new ScriptCommand(command), this));

        foreach (var variable in script.Variables)
            Variables.Add(variable.Clone());

        _savedNames = Variables.ToDictionary(v => v, v => v.Name);
        IsDirty = isNew;
    }

    public void ClearEvaluateExcept(ScriptCommandViewModel selected)
    {
        foreach (var cmd in Commands)
        {
            if (cmd != selected && cmd.IsEvaluate)
                cmd.IsEvaluate = false;
        }
    }

    partial void OnIsDirtyChanged(bool value)
    {
        OnPropertyChanged(nameof(DisplayName));
    }
    
    /// <summary>The script as currently edited, including unsaved changes, for the script runner.</summary>
    public CustomScript CreateSnapshot() => new()
    {
        Id = Id,
        Name = Name,
        Description = Description,
        Commands = Commands.Select(c => new ScriptCommand(c.GetModel())).ToList(),
        Variables = Variables.Select(v => v.Clone()).ToList()
    };

    /// <summary>
    /// Writes the script to its file. Returns how its variables have changed since the last save, so the steps that
    /// use the script can follow.
    /// </summary>
    public async Task<ScriptVariableChanges> SaveAsync()
    {
        var script = CreateSnapshot();
        var names = Variables.ToDictionary(v => v, v => v.Name);

        var renamed = new Dictionary<string, string>();
        var removed = new HashSet<string>();
        foreach (var (variable, savedName) in _savedNames.Where(v => v.Value.Length > 0))
        {
            if (!names.TryGetValue(variable, out var name))
                removed.Add(savedName);
            else if (name != savedName)
                renamed.TryAdd(savedName, name);
        }

        // A variable that was removed and added again keeps the values of the steps
        removed.ExceptWith(names.Where(v => !_savedNames.ContainsKey(v.Key)).Select(v => v.Value));

        IsDirty = false;
        try
        {
            await _repository.SaveAsync(script);
        }
        catch
        {
            IsDirty = true;
            throw;
        }

        _saved = script;
        _savedNames = names;
        return new ScriptVariableChanges(renamed, removed);
    }

    private void CommandChanged(object? sender, PropertyChangedEventArgs e) => IsDirty = true;

    private void VariableChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CustomVariable.Name) && sender is CustomVariable variable)
        {
            var previous = _validNames[variable];
            if (variable.Name == previous)
                return;

            // Steps and commands know a variable by its name: an empty or used one goes back to the previous one
            if (variable.Name.Length == 0 || Variables.Any(v => !ReferenceEquals(v, variable) && v.Name == variable.Name))
            {
                variable.Name = previous;
                return;
            }

            _validNames[variable] = variable.Name;
        }

        IsDirty = true;
    }

    private void Commands_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null)
        {
            foreach (ScriptCommandViewModel old in e.OldItems)
                old.GetModel().PropertyChanged -= CommandChanged;
        }

        if (e.NewItems != null)
        {
            foreach (ScriptCommandViewModel added in e.NewItems)
                added.GetModel().PropertyChanged += CommandChanged;
        }

        OnPropertyChanged(nameof(SelectedCommand));
        IsDirty = true;
    }

    private void Variables_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null)
        {
            foreach (CustomVariable old in e.OldItems)
                old.PropertyChanged -= VariableChanged;
        }

        if (e.NewItems != null)
        {
            foreach (CustomVariable added in e.NewItems)
            {
                _validNames[added] = added.Name;
                added.PropertyChanged += VariableChanged;
            }
        }

        IsDirty = true;
    }

    [RelayCommand]
    private void AddCommand()
    {
        var index = SelectedCommandIndex < 0 ? 0 : SelectedCommandIndex + 1;
        if (index > Commands.Count) index = Commands.Count;

        var newCommand = new ScriptCommand();

        Commands.Insert(index, new ScriptCommandViewModel(newCommand, this));
        SelectedCommandIndex = index;
    }

    [RelayCommand]
    private void RemoveCommand()
    {
        if (SelectedCommandIndex < 0 || SelectedCommandIndex >= Commands.Count)
            return;
        
        Commands.RemoveAt(SelectedCommandIndex);
    }

    [RelayCommand]
    private void AddVariable()
    {
        var index = SelectedVariableIndex < 0 ? 0 : SelectedVariableIndex + 1;
        if (index > Variables.Count) index = Variables.Count;

        var number = 1;
        while (Variables.Any(v => v.Name == $"Var{number}"))
            number++;

        Variables.Insert(index, new CustomVariable { Name = $"Var{number}" });
        SelectedVariableIndex = index;
    }

    [RelayCommand]
    private void RemoveVariable()
    {
        if (SelectedVariableIndex < 0 || SelectedVariableIndex >= Variables.Count)
            return;
        
        Variables.RemoveAt(SelectedVariableIndex);
    }
}