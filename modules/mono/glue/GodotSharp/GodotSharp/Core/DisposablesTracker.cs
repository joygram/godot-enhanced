using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot.NativeInterop;

#nullable enable

namespace Godot
{
    internal static class DisposablesTracker
    {
        [UnmanagedCallersOnly]
        internal static void OnGodotShuttingDown()
        {
            try
            {
                OnGodotShuttingDownImpl();
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
            }
        }

        private static void OnGodotShuttingDownImpl()
        {
            bool isStdoutVerbose;

            try
            {
                isStdoutVerbose = OS.IsStdOutVerbose();
            }
            catch (ObjectDisposedException)
            {
                // OS singleton already disposed. Maybe OnUnloading was called twice.
                isStdoutVerbose = false;
            }

            if (isStdoutVerbose)
                GD.Print("Unloading: Disposing tracked instances...");

            // Unreachable instances are no longer returned by the weak references below, but their finalizers
            // still release the native objects. Let them finish while the native side is available.
            GC.Collect();
            GC.WaitForPendingFinalizers();

            // Dispose Godot Objects first, and only then dispose other disposables
            // like StringName, NodePath, Godot.Collections.Array/Dictionary, etc.
            // The Godot Object Dispose() method may need any of the later instances.

            GodotObjectInstances.DisposeLive();
            OtherInstances.DisposeLive();
            Bridge.ScriptManagerBridge.ClearNativeConstructors();

            if (isStdoutVerbose)
                GD.Print("Unloading: Finished disposing tracked instances.");
        }

        // Track weak tokens by identity. A ConditionalWeakTable repeatedly resizes under
        // add/remove churn. HashSet reuses removed entries and the bounded pool reuses tokens.
        private sealed class Registry<T> where T : class, IDisposable
        {
            private const int MaxSpare = 256;
            private readonly HashSet<WeakReference<T>> _live = new();
            private readonly Stack<WeakReference<T>> _spare = new(MaxSpare);

            internal void Register(T instance, ref WeakReference<T>? registration)
            {
                lock (_live)
                {
                    if (_spare.TryPop(out var token))
                        token.SetTarget(instance);
                    else
                        token = new WeakReference<T>(instance);
                    _live.Add(token);
                    // Shutdown takes this lock to snapshot targets. Publish the token before
                    // it can see the instance, otherwise Dispose may unregister a null token.
                    registration = token;
                }
            }

            internal void Release(WeakReference<T>? token)
            {
                if (token == null)
                    return;
                lock (_live)
                {
                    if (_live.Remove(token) && _spare.Count < MaxSpare)
                    {
                        token.SetTarget(null!);
                        _spare.Push(token);
                    }
                }
            }

            internal void DisposeLive()
            {
                // Snapshot targets, never tokens: a Dispose callback may register another
                // wrapper using the same token. Do not call managed or engine code under lock.
                List<T> targets;
                lock (_live)
                {
                    targets = new List<T>(_live.Count);
                    foreach (var token in _live)
                        if (token.TryGetTarget(out var instance))
                            targets.Add(instance);
                }
                foreach (var instance in targets)
                {
                    try
                    {
                        instance.Dispose();
                    }
                    catch (Exception e)
                    {
                        // A failing user override must not strand the remaining native owners.
                        ExceptionUtils.LogException(e);
                    }
                }
            }
        }

        private static readonly Registry<GodotObject> GodotObjectInstances = new();
        private static readonly Registry<IDisposable> OtherInstances = new();
        private static readonly WeakReference<IDisposable> Released = new(null!);

        internal static void RegisterGodotObject(GodotObject instance, ref WeakReference<GodotObject>? registration) =>
            GodotObjectInstances.Register(instance, ref registration);

        internal static void RegisterDisposable(IDisposable instance, ref WeakReference<IDisposable>? registration) =>
            OtherInstances.Register(instance, ref registration);

        internal static void UnregisterGodotObject(WeakReference<GodotObject>? token) =>
            GodotObjectInstances.Release(token);

        // Null is valid for empty names and a constructor which failed before registration.
        internal static bool TryBeginDispose(ref WeakReference<IDisposable>? registration,
            out WeakReference<IDisposable>? token)
        {
            token = System.Threading.Interlocked.Exchange(ref registration, Released);
            return !ReferenceEquals(token, Released);
        }

        internal static void UnregisterDisposable(WeakReference<IDisposable>? token) =>
            OtherInstances.Release(token);
    }
}
