using System.Collections.ObjectModel;
using System.Linq;
using ATLab.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ATLab.ViewModels;

/// <summary>Adds and removes the runtime variables of the project.</summary>
public partial class RuntimeVariableEditorViewModel : ViewModelBase
{
    private readonly ProjectModel _projectModel;
    
    public ObservableCollection<CustomVariable> RuntimeVariables => _projectModel.RuntimeVariables;

    [ObservableProperty]
    private CustomVariable? _selectedVariable;

    public RuntimeVariableEditorViewModel(ProjectModel projectModel)
    {
        _projectModel = projectModel;
    }
    
    [RelayCommand]
    private void AddVariable()
    {
        var number = 1;
        while (RuntimeVariables.Any(v => v.Name == $"Var{number}"))
            number++;

        var newVar = new CustomVariable { Name = $"Var{number}" };

        RuntimeVariables.Add(newVar);
        SelectedVariable = newVar;
    }

    [RelayCommand]
    private void RemoveVariable()
    {
        if (SelectedVariable is null)
            return;

        RuntimeVariables.Remove(SelectedVariable);
        SelectedVariable = null;
    }
}