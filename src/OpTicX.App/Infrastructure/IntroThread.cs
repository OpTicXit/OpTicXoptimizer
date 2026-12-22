using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using OpTicX.App.Views;

namespace OpTicX.App.Infrastructure
{
    /// <summary>The intro on a thread of its own: it keeps moving while the app's thread builds the main window behind it.</summary>
    public sealed class IntroThread
    {
        readonly TaskCompletionSource<bool> finished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly object gate = new object();
        IntroWindow window;
        bool closing;

        /// <summary>Ends when the animation has, or was skipped, or could not be drawn at all.</summary>
        public Task Finished => finished.Task;

        public IntroThread(Action<Exception> failed = null)
        {
            var t = new Thread(() =>
            {
                try
                {
                    var d = Dispatcher.CurrentDispatcher;
                    // Only decoration: whatever goes wrong here must never take the app with it.
                    d.UnhandledException += (s, e) => { e.Handled = true; failed?.Invoke(e.Exception); d.InvokeShutdown(); };
                    lock (gate)
                    {
                        if (closing) return;
                        window = new IntroWindow();
                    }
                    window.Finished += (s, e) => finished.TrySetResult(true);
                    window.Closed += (s, e) => d.InvokeShutdown();
                    window.Show();
                    Dispatcher.Run();
                }
                catch (Exception e) { failed?.Invoke(e); }
                finally { finished.TrySetResult(true); }
            }) { IsBackground = true, Name = "Intro", Priority = ThreadPriority.AboveNormal }; // the start keeps every core busy; drawing a frame takes very little
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        /// <summary>Leaves the intro still, ready for the main window to be drawn. Never holds the start back: half a second at most.</summary>
        public Task SettleAsync()
        {
            var still = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (gate)
            {
                if (closing || window == null || window.Dispatcher.HasShutdownStarted) return Task.CompletedTask;
                window.Dispatcher.BeginInvoke(new Action(() => window.Settle(() => still.TrySetResult(true))));
            }
            return Task.WhenAny(still.Task, Task.Delay(500));
        }

        public void FadeOutAndClose()
        {
            lock (gate)
            {
                closing = true;
                window?.Dispatcher.BeginInvoke(new Action(window.FadeOutAndClose));
            }
        }
    }
}
