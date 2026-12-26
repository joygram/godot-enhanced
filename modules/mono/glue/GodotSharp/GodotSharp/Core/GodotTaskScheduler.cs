using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Godot
{
    /// <summary>
    /// Executes queued tasks on the Godot synchronization context in FIFO order.
    /// </summary>
    public sealed class GodotTaskScheduler : TaskScheduler, IDisposable
    {
        /// <summary>
        /// The current synchronization context.
        /// </summary>
        internal GodotSynchronizationContext Context { get; }

        /// <summary>
        /// The queue of tasks for the task scheduler.
        /// </summary>
        private readonly Queue<Task> _tasks = new();
        private volatile bool _hasTasks;

        /// <summary>
        /// Constructs a new GodotTaskScheduler instance.
        /// </summary>
        public GodotTaskScheduler()
        {
            Context = new GodotSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(Context);
        }

        protected sealed override void QueueTask(Task task)
        {
            lock (_tasks)
            {
                _tasks.Enqueue(task);
                _hasTasks = true;
            }
        }

        protected sealed override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
        {
            if (SynchronizationContext.Current != Context)
                return false;

            if (taskWasPreviouslyQueued && !TryDequeue(task))
                return false;

            return TryExecuteTask(task);
        }

        protected sealed override bool TryDequeue(Task task)
        {
            lock (_tasks)
            {
                if (!_tasks.TryPeek(out var first))
                    return false;
                if (ReferenceEquals(first, task))
                {
                    _tasks.Dequeue();
                    _hasTasks = _tasks.Count != 0;
                    return true;
                }

                // Arbitrary removal is rare. Rotate once, preserving FIFO order,
                // instead of allocating a linked-list node for every scheduled task.
                bool removed = false;
                for (int remaining = _tasks.Count; remaining > 0; remaining--)
                {
                    var current = _tasks.Dequeue();
                    if (!removed && ReferenceEquals(current, task))
                        removed = true;
                    else
                        _tasks.Enqueue(current);
                }
                _hasTasks = _tasks.Count != 0;
                return removed;
            }
        }

        protected sealed override IEnumerable<Task> GetScheduledTasks()
        {
            lock (_tasks)
            {
                // The debugger may enumerate this after the scheduler resumes.
                return _tasks.ToArray();
            }
        }

        /// <summary>
        /// Executes all queued tasks and pending tasks from the current context.
        /// </summary>
        public void Activate()
        {
            if (_hasTasks)
                ExecuteQueuedTasks();
            if (Context.HasPending)
                Context.ExecutePendingContinuations();
        }

        /// <summary>
        /// Loops through and attempts to execute each task in _tasks.
        /// </summary>
        /// <exception cref="InvalidOperationException"></exception>
        private void ExecuteQueuedTasks()
        {
            while (_hasTasks)
            {
                Task task;
                lock (_tasks)
                {
                    if (!_tasks.TryDequeue(out task))
                        return;
                    _hasTasks = _tasks.Count != 0;
                }
                if (!TryExecuteTask(task))
                    throw new InvalidOperationException();
            }
        }

        public void Dispose()
        {
            Context.Dispose();
        }
    }
}
