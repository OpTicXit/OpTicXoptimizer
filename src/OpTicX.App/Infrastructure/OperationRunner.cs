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

        /// <summary>Ends when nothing is running any more (at once when nothing is).</summary>
        public async Task IdleAsync()
        {
            while (IsBusy)
            {
                var idle = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                void Look(object s, System.ComponentModel.PropertyChangedEventArgs e) { if (!IsBusy) idle.TrySetResult(true); }
                PropertyChanged += Look;
                Look(null, null); // it may have ended just now
                try { await idle.Task; } finally { PropertyChanged -= Look; }
            }
        }

        /// <summary>The app is closing: long searches stop and put back what they touched; a change being written finishes.</summary>
        public event Action Closing;
        public void Close() => Closing?.Invoke();

        /// <summary>False = something else was running and this did not run at all.</summary>
        public async Task<bool> RunAsync(Action work)
        {
            if (IsBusy) return false;
            IsBusy = true;
            try { await scheduler(work); return true; }
            finally { IsBusy = false; }
        }

        /// <summary>For work that must not be dropped: waits its turn.</summary>
        public async Task RunWhenIdleAsync(Action work)
        {
            do await IdleAsync(); while (!await RunAsync(work));
        }
    }
}
