using System;
using System.Windows.Input;

namespace OpTicX.App.Infrastructure
{
    public class RelayCommand : ICommand
    {
        readonly Action<object> execute;
        readonly Func<object, bool> canExecute;

        public RelayCommand(Action<object> execute, Func<object, bool> canExecute = null)
        {
            this.execute = execute;
            this.canExecute = canExecute;
        }

        public event EventHandler CanExecuteChanged;
        public bool CanExecute(object parameter) => canExecute == null || canExecute(parameter);
        public void Execute(object parameter) { if (CanExecute(parameter)) execute(parameter); }
        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
