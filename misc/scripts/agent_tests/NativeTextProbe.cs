using Godot;
using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;

public partial class NativeTextProbe : SceneTree
{
    private const string Input = "Actors/가나다🍀:position";

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string Read(object value) => value.ToString();

    private static void Measure(object value)
    {
        var expected = Read(value);
        if (expected != Input) throw new Exception(expected);
        for (int i = 0; i < 100; i++) Read(value);
        // Include one full warm-up pass so tiered JIT and stopwatch initialization
        // are reported separately from steady-state allocations.
        for (int trial = -1; trial < 3; trial++)
        {
            var start = GC.GetAllocatedBytesForCurrentThread();
            var stamp = Stopwatch.GetTimestamp();
            int sum = 0;
            for (int i = 0; i < 100000; i++) sum += Read(value).Length;
            var elapsed = Stopwatch.GetElapsedTime(stamp);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
            if (sum != 100000 * expected.Length) throw new Exception("native text length");
            if (trial == -1)
            {
                GD.Print($"NATIVE_TEXT_WARMUP {value.GetType().Name} {allocated}");
                continue;
            }
            if (allocated != 0) throw new Exception($"native text allocated {allocated} bytes");
            GD.Print($"NATIVE_TEXT {value.GetType().Name} {trial} {elapsed.TotalMilliseconds:F3} {allocated}");
        }
    }

    public NativeTextProbe()
    {
        try
        {
            var name = new StringName(Input);
            var path = new NodePath(Input);
            Measure(name);
            Measure(path);
            name.Dispose();
            path.Dispose();
            if (name.ToString() != "" || path.ToString() != "") throw new Exception("stale native text");
            GD.Print("NATIVE_TEXT_OK");
            Quit();
        }
        catch (Exception e) { GD.PrintErr(e); Quit(1); }
    }
}
