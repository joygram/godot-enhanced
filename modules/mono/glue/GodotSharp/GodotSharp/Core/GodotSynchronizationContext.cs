using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Godot.NativeInterop;

namespace Godot
{
    public sealed class GodotSynchronizationContext : SynchronizationContext, IDisposable
    {
        private readonly BlockingCollection<(SendOrPostCallback Callback, object State)> _queue = new();

        public override void Send(SendOrPostCallback d, object state)
        {
            // Shortcut if we're already on this context
            // Also necessary to avoid a deadlock, since Send is blocking
            if (Current == this)
            {
                d(state);
                return;
            }

            var source = new TaskCompletionSource();

            _queue.Add((st =>
            {
                try
                {
                    d(st);
                    source.SetResult();
                }
                catch (Exception e)
                {
                    source.SetException(e);
                }
            }, state));

            // Rethrows on the calling thread, which would otherwise continue as if the call had succeeded.
            source.Task.GetAwaiter().GetResult();
        }

        public override void Post(SendOrPostCallback d, object state)
        {
            _queue.Add((d, state));
        }

        /// <summary>
        /// Calls the Key method on each workItem object in the _queue to activate their callbacks.
        /// </summary>
        public void ExecutePendingContinuations()
        {
            while (_queue.TryTake(out var workItem))
            {
                // One failing continuation (such as an 'async void' method) must not hold back the others.
                try
                {
                    workItem.Callback(workItem.State);
                }
                catch (Exception e)
                {
                    ExceptionUtils.LogException(e);
                }
            }
        }

        public void Dispose()
        {
            _queue.Dispose();
        }
    }
}
