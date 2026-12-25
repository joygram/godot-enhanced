using System;
using System.Runtime.CompilerServices;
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

            foreach (var entry in GodotObjectInstances)
                entry.Key.Dispose();

            foreach (var entry in OtherInstances)
                entry.Key.Dispose();

            if (isStdoutVerbose)
                GD.Print("Unloading: Finished disposing tracked instances.");
        }

        // Compare by object identity, never by StringName/NodePath value. The shared marker
        // has no reference to a key. A finalizer can run after its weak entry was removed.
        private static readonly object Registered = new();
        private static readonly ConditionalWeakTable<GodotObject, object> GodotObjectInstances = new();
        private static readonly ConditionalWeakTable<IDisposable, object> OtherInstances = new();

        internal static void RegisterGodotObject(GodotObject instance) =>
            GodotObjectInstances.Add(instance, Registered);

        internal static void RegisterDisposable(IDisposable instance) =>
            OtherInstances.Add(instance, Registered);

        internal static void UnregisterGodotObject(GodotObject instance) =>
            GodotObjectInstances.Remove(instance);

        internal static void UnregisterDisposable(IDisposable instance) =>
            OtherInstances.Remove(instance);
    }
}
