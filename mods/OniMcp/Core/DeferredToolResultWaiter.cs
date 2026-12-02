using System;
using System.Threading.Tasks;

namespace OniMcp.Core
{
    internal static class DeferredToolResultWaiter
    {
        internal static bool TryWait(IDeferredMcpResponse deferred, Func<TimeSpan> remainingBudget,
            out CallToolResult result, out Exception failure)
        {
            // A timeout ends observation; the native callback can still arrive later.
            var completion = new TaskCompletionSource<System.Tuple<CallToolResult, Exception>>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            deferred.RegisterCompletion((value, error) =>
                completion.TrySetResult(System.Tuple.Create(value as CallToolResult, error)));

            result = null;
            failure = null;
            var remaining = remainingBudget();
            if (remaining <= TimeSpan.Zero || !completion.Task.Wait(remaining))
                return false;

            var terminal = completion.Task.Result;
            result = terminal.Item1;
            failure = terminal.Item2;
            return true;
        }
    }
}
