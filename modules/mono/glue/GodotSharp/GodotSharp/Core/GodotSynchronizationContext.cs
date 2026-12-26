using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Godot.NativeInterop;

namespace Godot
{
    public sealed class GodotSynchronizationContext : SynchronizationContext, IDisposable
    {
        private readonly ConcurrentQueue<(SendOrPostCallback Callback, object State, TaskCompletionSource Reply)> _queue = new();
        private volatile bool _pending;
        internal bool HasPending => _pending;
        private volatile bool _disposed;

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
            ObjectDisposedException.ThrowIf(_disposed, this);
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
            if (!_pending)
                return;

            // Clear before draining: a racing producer can leave a harmless extra
            // wakeup but cannot have its notification overwritten at the end.
            _pending = false;
            // Producers synchronize with shutdown. Draining does not take the
            // producer lock, and a reentrant Post still runs in FIFO order.
            while (_queue.TryDequeue(out var item))
            {
                if (_disposed)
                {
                    item.Reply?.TrySetException(new ObjectDisposedException(nameof(GodotSynchronizationContext)));
                    continue;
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
