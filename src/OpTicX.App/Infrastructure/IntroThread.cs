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
            }) { IsBackground = true, Name = "Intro" };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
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
