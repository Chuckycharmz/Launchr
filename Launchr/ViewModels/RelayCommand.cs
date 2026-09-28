using System.Windows.Input;

namespace Launchr.ViewModels;

public sealed class RelayCommand(Action<object?> action, Func<object?, bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => action(parameter);
    public void Notify() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}