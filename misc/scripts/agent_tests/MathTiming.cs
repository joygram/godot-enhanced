using System;
using System.Diagnostics;
using System.Reflection;
using Godot;

public partial class MathTiming : SceneTree
{
    private static void Measure(string label, int operations, Func<double> run)
    {
        for (int i = 0; i < 3; ++i)
            run();
        for (int i = 0; i < 9; ++i)
        {
            long alloc = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            double checksum = run();
            long elapsed = Stopwatch.GetTimestamp() - start;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - alloc;
            GD.Print(FormattableString.Invariant($"TIME,{label},{i},{elapsed * 1e9 / Stopwatch.Frequency / operations:F4},{bytes},{checksum:R}"));
        }
    }

    public override void _Initialize()
    {
        GD.Print("VM " + (Type.GetType("Mono.Runtime") == null ? "CoreCLR" : "Mono"));
        const int n = 1024;
        const int repeats = 256;
        var a = new Vector3[n];
        var b = new Vector3[n];
        var q = new Quaternion[n];
        var dst = new Vector3[n];
        var t = new Transform3D(new Basis(Vector3.Up, 0.4f), new Vector3(1, 2, 3));
        for (int i = 0; i < n; i++)
        {
            a[i] = new Vector3(i * 0.003f, 1.25f, i * 0.01f);
            b[i] = new Vector3(0.125f, i * 0.007f, 2.5f);
            q[i] = new Quaternion(Vector3.Up, 0.01f + i * 0.001f);
        }
        GD.Print($"RUNTIME {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription} {typeof(Vector3).Assembly.Location}");
        // Run the direct entry first so automatic scalar calls cannot pre-warm its JIT tier.
        Measure("explicit_dot", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
                for (int i = 0; i < n; i++)
                    sum += NativeMath.Vector3Dot(a[i], b[i]);
            return sum;
        });
        Measure("dot", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
                for (int i = 0; i < n; i++)
                    sum += a[i].Dot(b[i]);
            return sum;
        });
        Measure("cross", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
                for (int i = 0; i < n; i++)
                {
                    var v = a[i].Cross(b[i]);
                    sum += v.X + v.Y + v.Z;
                }
            return sum;
        });
        var cache = typeof(NativeMath).GetField("_Vector3Cross", BindingFlags.Static | BindingFlags.NonPublic);
        GD.Print("ROUTE " + ((IntPtr)cache.GetValue(null) == IntPtr.Zero ? "managed" : "native"));
        Measure("distance", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
                for (int i = 0; i < n; i++)
                    sum += a[i].DistanceTo(b[i]);
            return sum;
        });
        Measure("slerp", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
                for (int i = 0; i < n; i++)
                    sum += q[i].Slerp(Quaternion.Identity, 0.4f).W;
            return sum;
        });
        Measure("transform", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < n; i++)
                    dst[i] = t * a[i];
                sum += dst[j].X;
            }
            return sum;
        });
        Measure("batch", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                t.TransformBatch(a, dst);
                sum += dst[j].X;
            }
            return sum;
        });
        Quit();
    }
}
