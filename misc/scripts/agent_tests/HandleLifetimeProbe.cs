using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Threading.Tasks;
using Godot;
using Godot.Bridge;

public static class HandleLifetimeProbe
{
    public static void Invoke() { }
    public static void WithParameter(int number) { }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ReleaseForeignTarget(Type owner)
    {
        var target = new object();
        var handle = CustomGCHandle.AllocStrong(target, owner);
        CustomGCHandle.Free(handle);
        return new WeakReference(target);
    }

    private static void RequireCollected(WeakReference weak)
    {
        for (int i = 0; i < 10 && weak.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        if (weak.IsAlive) throw new Exception("Unexpected strong reference");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ExerciseUnload(GCHandle[] handles)
    {
        var context = new AssemblyLoadContext("BindingProbe", isCollectible: true);
        var assembly = context.LoadFromAssemblyPath(typeof(HandleLifetimeProbe).Assembly.Location);
        var type = assembly.GetType(nameof(HandleLifetimeProbe), throwOnError: true)!;
        var callback = type.GetMethod(nameof(Invoke))!.CreateDelegate<Action>();
        // ParameterInfo retains its declaring MethodInfo. Exercise the actual runtime cache
        // with a dependent value that points back to the collectible assembly.
        var field = typeof(GodotObject).Assembly.GetType("Godot.DelegateUtils", true)!
            .GetField("CallbackParameters", BindingFlags.NonPublic | BindingFlags.Static)!;
        var cache = (ConditionalWeakTable<System.Reflection.MethodInfo, ParameterInfo[]>)field.GetValue(null)!;
        if (cache.GetValue(type.GetMethod(nameof(WithParameter))!, static m => m.GetParameters()).Length != 1)
            throw new Exception("parameter cache");
        Parallel.For(0, handles.Length, i =>
        {
            ScriptManagerBridge.TrackAlcForUnloading(context);
            handles[i] = CustomGCHandle.AllocStrong(callback);
        });
        RequireCollected(ReleaseForeignTarget(type));
        // A pending signal may still be strongly reachable while its script is unloading.
        var waiter = (SignalAwaiter)RuntimeHelpers.GetUninitializedObject(typeof(SignalAwaiter));
        var token = CustomGCHandle.AllocStrong(waiter, type);
        if (!ReferenceEquals(token.Target, waiter)) throw new Exception("missing waiter");
        // Disjoint native owners release their tokens while the context drops its strong roots.
        Parallel.Invoke(context.Unload, () => Parallel.For(0, handles.Length / 2, i =>
        {
            int index = 2 * i;
            CustomGCHandle.Free(handles[index]);
            handles[index] = default;
        }));
        if (token.Target != null) throw new Exception("stale signal token");
        GC.KeepAlive(waiter);
        CustomGCHandle.Free(token);
        if (!CustomGCHandle.IsAlcBeingUnloaded(context))
            throw new Exception("missing unload notification");
        handles[0] = CustomGCHandle.AllocStrong(callback);
        return new WeakReference(context);
    }

    public static void Main()
    {
        if (Vector3.One.Dot(Vector3.One) != 3 || Vector2I.One.LengthSquared() != 2 ||
            Basis.Identity.Determinant() != 1 || !Transform3D.Identity.IsFinite())
            throw new Exception("Standalone math before native initialization");
        AlcReloadCfg.Configure(true);
        for (int n = 0; n < 8; n++)
        {
            var handles = new GCHandle[64];
            RequireCollected(ExerciseUnload(handles));
            foreach (var handle in handles)
            {
                if (!handle.IsAllocated) continue;
                if (handle.Target != null) throw new Exception("unloaded callback retained");
                CustomGCHandle.Free(handle);
            }
        }
        Console.WriteLine("BIND unload OK");
    }
}
