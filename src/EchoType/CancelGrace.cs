namespace EchoType;

/// <summary>
/// Awaits work that is supposed to stop by itself when cancelled, and walks away from it if it
/// doesn't. A chat page that hangs can leave a WebView2 call pending forever; without this the
/// cancelled job would never end and the tray icon would stay blue until EchoType is restarted.
/// </summary>
internal static class CancelGrace {

    /// <summary>How long cancelled work gets to stop cleanly before it is abandoned.</summary>
    public static readonly TimeSpan Default = TimeSpan.FromSeconds(1.5);

    /// <exception cref="OperationCanceledException">The work was still running after the grace period.</exception>
    public static async Task WaitAsync(Task work, string label, CancellationToken cancel, TimeSpan? grace = null) {
        if (!work.IsCompleted) {
            var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = cancel.Register(() => cancelled.TrySetResult());
            if (await Task.WhenAny(work, cancelled.Task) != work
                && await Task.WhenAny(work, Task.Delay(grace ?? Default, CancellationToken.None)) != work) {
                Log.Write(label + ": didn't stop after the cancel, abandoned");
                // It may still fail much later; nobody is waiting for that error any more.
                _ = work.ContinueWith(static t => _ = t.Exception, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                throw new OperationCanceledException(cancel);
            }
        }
        await work;
    }
}
