using System;
using System.Threading.Tasks;

namespace OpTicX.App.Infrastructure
{
    // Runs one blocking engine operation at a time off the UI thread; a call made while busy is ignored.
    public class OperationRunner : ObservableObject
    {
        readonly Func<Action, Task> scheduler;
        bool isBusy;

        public OperationRunner(Func<Action, Task> scheduler = null) { this.scheduler = scheduler ?? (a => Task.Run(a)); }

        public bool IsBusy { get => isBusy; private set => Set(ref isBusy, value); }

        public async Task RunAsync(Action work)
        {
            if (IsBusy) return;
            IsBusy = true;
            try { await scheduler(work); }
            finally { IsBusy = false; }
        }
    }
}
