using System.Windows.Input;
using ii.AscendancyLib.Model.Sav;
using AscendancySGE.Services;

namespace AscendancySGE.ViewModels;

public sealed class SystemListItem : ViewModelBase
{
    public SystemListItem(StarSystem system, int index)
    {
        System = system;
        Index = index;
        Name = SavDocument.CleanName(system.Name);
        StarType = SavDocument.FormatStarType(system.StarType);
        PlanetCount = system.PlanetCount;
        StarLaneCount = system.StarLaneCount;
    }

    public StarSystem System { get; }
    public int Index { get; }
    public string Name { get; }
    public string StarType { get; }
    public int PlanetCount { get; }
    public int StarLaneCount { get; }
    public string Display => $"{Name}  ·  {StarType}  ·  P{PlanetCount}/L{StarLaneCount}";
}

public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _execute(parameter);
    public void RaiseCanExecuteChanged() => CommandManager.InvalidateRequerySuggested();
}

