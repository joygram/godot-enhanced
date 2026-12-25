using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Godot.NativeInterop;

namespace Godot
{
    public sealed class GodotSynchronizationContext : SynchronizationContext, IDisposable
    {
        private readonly Queue<(SendOrPostCallback Callback, object State, TaskCompletionSource Reply)> _queue = new();
        private volatile bool _pending;
        private bool _disposed;

        private void Enqueue(SendOrPostCallback callback, object state, TaskCompletionSource reply)
        {
            lock (_queue)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                _queue.Enqueue((callback, state, reply));
                _pending = true;
            }
        }

        public override void Send(SendOrPostCallback d, object state)
        {
            if (Current == this)
            {
                d(state);
                return;
            }

            var reply = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Enqueue(d, state, reply);
            reply.Task.GetAwaiter().GetResult();
        }

        public override void Post(SendOrPostCallback d, object state) => Enqueue(d, state, null);

        /// <summary>Run queued continuations without holding the queue lock during callbacks.</summary>
        public void ExecutePendingContinuations()
        {
            while (_pending)
            {
                (SendOrPostCallback Callback, object State, TaskCompletionSource Reply) item;
                lock (_queue)
                {
                    if (!_queue.TryDequeue(out item))
                        return;
                    _pending = _queue.Count != 0;
                }
                try
                {
                    item.Callback(item.State);
                    item.Reply?.SetResult();
                }
                catch (Exception e)
                {
                    if (item.Reply != null)
                        item.Reply.SetException(e);
                    else
                        ExceptionUtils.LogException(e);
                }
            }
        }

        public void Dispose()
        {
            lock (_queue)
            {
                _disposed = true;
                _pending = false;
                // Send waits synchronously. Wake every unstarted sender during shutdown.
                while (_queue.TryDequeue(out var item))
                    item.Reply?.TrySetException(new ObjectDisposedException(nameof(GodotSynchronizationContext)));
            }
        }
    }
}
