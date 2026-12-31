using System.Collections.ObjectModel;
using CodeGenNew.Core;
using CodeGenNew.Core.Globals;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CodeGenNew.App.ViewModels;

/// <summary> One row of the Global Variables grid. </summary>
public sealed class GlobalVariableRowViewModel(GlobalVariable variable)
{
    public GlobalVariable Variable { get; } = variable;
    public string Name => Variable.Name;
    public string Columns => Variable.Columns.Count > 0 ? string.Join(", ", Variable.Columns) : $"every {Variable.Name} column";
    public string KindText => Variable.Kind switch
    {
        GlobalVariableKind.Scope => "Hidden, set on new rows, limits the rows",
        GlobalVariableKind.Stamp => "Hidden, set on new rows",
        _ => "Shown, new rows start on it"
    };
    public string Value => Variable.Value;
}

/// <summary> Backs the Global Variables screen (the grid of the chosen project's <c>GlobalVariables</c>); it lives on while the screen of one variable is shown. </summary>
public partial class GlobalVariablesViewModel : StatusMessageViewModel
{
    private readonly string _path;

    public ObservableCollection<GlobalVariableRowViewModel> Rows { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private GlobalVariableRowViewModel? _selected;

    public bool HasSelection => Selected is not null;
    public string ProjectName { get; }
    public string Heading => $"Project {ProjectName}: values the generated app (WinUI3, or API and React) knows without asking. Their values are typed in {GlobalVariablePlan.FileName} in the generated project.";

    public GlobalVariablesViewModel(string projectsDirectory, string projectName)
    {
        ProjectName = projectName;
        _path = ProjectSettings.FilePathFor(projectsDirectory, projectName);
        foreach (var variable in ProjectSettings.Load(_path).GlobalVariables)
            Rows.Add(new GlobalVariableRowViewModel(variable));
    }

    /// <summary> Puts the variable in the place of <paramref name="replaced"/>, or at the end. </summary>
    public void Put(GlobalVariable variable, GlobalVariableRowViewModel? replaced)
    {
        var row = new GlobalVariableRowViewModel(variable);
        int index = replaced is null ? -1 : Rows.IndexOf(replaced);
        if (index < 0)
            Rows.Add(row);
        else
            Rows[index] = row;
        Selected = row;
        StatusMessage = "";
    }

    public void DeleteSelected()
    {
        if (Selected is not null)
            Rows.Remove(Selected);
        Selected = null;
    }

    /// <summary> The names of the other variables, for the screen of one. </summary>
    public IReadOnlyList<string> NamesBesides(GlobalVariableRowViewModel? row) => Rows.Where(r => r != row).Select(r => r.Name).ToList();

    /// <summary> Writes the <c>GlobalVariables</c> line of the project file; every other line stays. </summary>
    public bool TrySave()
    {
        var variables = Rows.Select(r => r.Variable).ToList();
        if (GlobalVariable.Problems(variables) is [var problem, ..])
        {
            StatusMessage = problem;
            return false;
        }
        try
        {
            SignInOverrides.WriteInto(_path, (KeyValuePair<string, string>[])[new(GlobalVariable.Setting, GlobalVariable.Format(variables))]);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusMessage = $"Couldn't save the project: {ex.Message}";
            return false;
        }
    }
}

/// <summary> Backs the screen of one global variable. </summary>
public partial class GlobalVariableDetailViewModel : StatusMessageViewModel
{
    private readonly IReadOnlyList<string> _otherNames;

    [ObservableProperty]
    private string _name = "";

    [ObservableProperty]
    private string _columns = "";

    [ObservableProperty]
    private int _kindIndex;

    [ObservableProperty]
    private string _value = "";

    public GlobalVariable? Result { get; private set; }

    public GlobalVariableDetailViewModel(GlobalVariable? editing, IReadOnlyList<string> otherNames)
    {
        _otherNames = otherNames;
        if (editing is null)
            return;
        Name = editing.Name;
        Columns = string.Join(", ", editing.Columns);
        KindIndex = (int)editing.Kind;
        Value = editing.Value;
    }

    public bool TryAccept()
    {
        var variable = new GlobalVariable(Name.Trim(), Columns.Split([',', '+'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
            (GlobalVariableKind)Math.Max(0, KindIndex), Value.Trim());
        if (GlobalVariable.Problems((GlobalVariable[])[variable]) is [var problem, ..])
        {
            StatusMessage = problem;
            return false;
        }
        if (_otherNames.Contains(variable.Name, StringComparer.OrdinalIgnoreCase))
        {
            StatusMessage = $"'{variable.Name}' is listed already.";
            return false;
        }
        Result = variable;
        return true;
    }
}
