using System.Threading.Tasks;

static class TestWait
{
    // Waits without holding the thread. Blocking here (task.Wait) can get stuck: the work a test starts goes to the
    // queue of its own thread, and on a busy PC nobody else may come to take it from there.
    public static async Task<bool> InTime(this Task t) => await Task.WhenAny(t, Task.Delay(30000)) == t;
}
