using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace OpenSpritpreise.Extensions;

public static class TaskExtensions
{
    // Fire-and-forget must not swallow faults silently: anything escaping a
    // background task gets logged so broken work stays visible.
    public static void FireAndForget(this Task task)
    {
        task.ContinueWith(
            t => Log.Error(t.Exception, "Hintergrund-Task fehlgeschlagen."),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }
}