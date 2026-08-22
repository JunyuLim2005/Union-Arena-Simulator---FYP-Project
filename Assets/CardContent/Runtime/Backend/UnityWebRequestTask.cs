using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace FYP.CardContent
{
    internal static class UnityWebRequestTask
    {
        public static Task SendAsync(UnityWebRequest request, CancellationToken cancellationToken)
        {
            return SendAsync(request, cancellationToken, ignored => true);
        }

        public static async Task<T> SendAsync<T>(UnityWebRequest request, CancellationToken cancellationToken, Func<UnityWebRequest, T> completedRequest)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            UnityWebRequestAsyncOperation operation = null;
            Action<UnityEngine.AsyncOperation> completed = null;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var cancellation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                operation = request.SendWebRequest();
                completed = ignored => completion.TrySetResult(true);
                operation.completed += completed;

                using (cancellationToken.Register(() => cancellation.TrySetResult(true)))
                {
                    bool aborted = false;
                    while (!operation.isDone)
                    {
                        if (!aborted && cancellation.Task.IsCompleted)
                        {
                            // Token callbacks may run on a worker. Unity API calls stay on Unity's thread.
                            await Awaitable.MainThreadAsync();
                            request.Abort();
                            aborted = true;
                        }

                        await Awaitable.NextFrameAsync();
                    }

                    await completion.Task;
                    if (cancellation.Task.IsCompleted)
                    {
                        throw new OperationCanceledException(cancellationToken);
                    }

                    return completedRequest(request);
                }
            }
            finally
            {
                if (operation != null && completed != null)
                {
                    operation.completed -= completed;
                }

                request.Dispose();
            }
        }
    }
}
