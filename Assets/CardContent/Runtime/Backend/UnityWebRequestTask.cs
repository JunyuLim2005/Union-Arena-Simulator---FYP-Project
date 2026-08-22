using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace FYP.CardContent
{
    internal static class UnityWebRequestTask
    {
        public static async Task SendAsync(UnityWebRequest request, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            cancellationToken.ThrowIfCancellationRequested();
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var cancellation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            Action<UnityEngine.AsyncOperation> completed = ignored => completion.TrySetResult(true);
            operation.completed += completed;

            using (cancellationToken.Register(() =>
            {
                request.Abort();
                cancellation.TrySetResult(true);
            }))
            {
                try
                {
                    Task winner = await Task.WhenAny(completion.Task, cancellation.Task);
                    if (winner == cancellation.Task)
                    {
                        while (!operation.isDone)
                        {
                            await Awaitable.NextFrameAsync();
                        }

                        throw new OperationCanceledException(cancellationToken);
                    }

                    await completion.Task;
                }
                finally
                {
                    operation.completed -= completed;
                }
            }
        }
    }
}
