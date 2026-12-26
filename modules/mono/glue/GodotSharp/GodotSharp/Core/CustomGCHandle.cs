#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using Godot.Bridge;

namespace Godot;

/// <summary>
/// Provides a GCHandle that becomes weak when unloading the assembly load context, without having
/// to manually replace the GCHandle. This hides all the complexity of releasing strong GC handles
/// to allow the assembly load context to unload properly.
///
/// Internally, a strong CustomGCHandle actually contains a weak GCHandle, while the actual strong
/// reference is stored in a static table.
/// </summary>
public static class CustomGCHandle
{
    private sealed class ContextHandles
    {
        internal bool Unloading;
        internal readonly Dictionary<GCHandle, object> Values = new();
    }

    // Handle ownership is decided at allocation. The target's CLR type can belong
    // to another assembly (e.g. Action, an awaiter, or an explicit valueType).
    private static readonly ConditionalWeakTable<AssemblyLoadContext, ContextHandles> Contexts = new();
    private static readonly Dictionary<GCHandle, ContextHandles> Owners = new();
    private static volatile bool _hasOwners;

    private static ContextHandles GetOrRegister(AssemblyLoadContext alc)
    {
        // Caller holds Owners. Concurrent GetOrAdd factories may subscribe multiple times.
        if (!Contexts.TryGetValue(alc, out var state))
        {
            state = new ContextHandles();
            Contexts.Add(alc, state);
            alc.Unloading += OnAlcUnloading;
        }
        return state;
    }

    internal static void Track(AssemblyLoadContext alc)
    {
        lock (Owners)
            GetOrRegister(alc);
    }

    public static bool IsAlcBeingUnloaded(AssemblyLoadContext alc)
    {
        lock (Owners)
            return Contexts.TryGetValue(alc, out var state) && state.Unloading;
    }

    private static void OnAlcUnloading(AssemblyLoadContext alc)
    {
        lock (Owners)
        {
            if (!Contexts.TryGetValue(alc, out var state) || state.Unloading)
                return;

            state.Unloading = true;
            foreach (var pair in state.Values)
            {
                var handle = pair.Key;
                // Never run a pending continuation from the unloading script, even
                // if another managed reference keeps the awaiter alive until GC.
                if (pair.Value is SignalAwaiter)
                    handle.Target = null;
                Owners.Remove(handle);
            }
            _hasOwners = Owners.Count != 0;
            state.Values.Clear();
            // Native owners still hold the weak tokens and release them exactly once.
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static GCHandle AllocStrong(object value)
    {
        if (!AlcReloadCfg.IsAlcReloadingEnabled)
            return GCHandle.Alloc(value, GCHandleType.Normal);

        if (value is Delegate callback)
        {
            foreach (var entry in Delegate.EnumerateInvocationList(callback))
            {
                if (entry.Target is object target && target.GetType().Assembly.IsCollectible)
                    return AllocStrong(value, target.GetType());
                if (entry.Method.DeclaringType is Type type && type.Assembly.IsCollectible)
                    return AllocStrong(value, type);
            }
        }
        return AllocStrong(value, value.GetType());
    }

    public static GCHandle AllocStrong(object value, Type valueType)
    {
        if (!AlcReloadCfg.IsAlcReloadingEnabled ||
            AssemblyLoadContext.GetLoadContext(valueType.Assembly) is not { IsCollectible: true } alc)
            return GCHandle.Alloc(value, GCHandleType.Normal);

        lock (Owners)
        {
            var state = GetOrRegister(alc);
            var handle = GCHandle.Alloc(value, GCHandleType.Weak);
            if (!state.Unloading)
            {
                try
                {
                    state.Values.Add(handle, value);
                    Owners.Add(handle, state);
                    _hasOwners = true;
                }
                catch
                {
                    state.Values.Remove(handle);
                    handle.Free();
                    throw;
                }
            }
            return handle;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static GCHandle AllocWeak(object value) => GCHandle.Alloc(value, GCHandleType.Weak);

    public static void Free(GCHandle handle)
    {
        if (AlcReloadCfg.IsAlcReloadingEnabled && _hasOwners)
        {
            lock (Owners)
            {
                if (Owners.Remove(handle, out var owner))
                {
                    owner.Values.Remove(handle);
                    _hasOwners = Owners.Count != 0;
                }
            }
        }

        handle.Free();
    }
}
