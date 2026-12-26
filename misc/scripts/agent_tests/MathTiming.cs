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
        if (Type.GetType("Mono.Runtime") == null && Type.GetType("Mono.RuntimeStructs") == null)
            throw new InvalidOperationException("MathTiming requires Mono.");
        GD.Print("VM Mono");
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
        var a2 = new Vector2[n];
        var d2 = new Vector2[n];
        var a4 = new Vector4[n];
        var d4 = new Vector4[n];
        var t2 = new Transform2D(new Vector2(2, 1), new Vector2(-1, 3), new Vector2(5, 6));
        var proj = new Projection(new Vector4(1, 2, 3, 4), new Vector4(2, -1, 1, 3),
            new Vector4(3, 1, -1, 1), new Vector4(1, 2, 1, 2));
        var basis = t.Basis;
        var transforms2 = new Transform2D[n];
        var transforms3 = new Transform3D[n];
        var bases = new Basis[n];
        var projections = new Projection[n];
        var out2 = new Transform2D[n];
        var out3 = new Transform3D[n];
        var outBasis = new Basis[n];
        var outProjection = new Projection[n];
        for (int i = 0; i < n; ++i)
        {
            a2[i] = new Vector2(a[i].X, a[i].Z);
            a4[i] = new Vector4(a[i].X, a[i].Y, a[i].Z, b[i].Y);
            transforms2[i] = new Transform2D(a2[i], Vector2.One, a2[i]);
            bases[i] = new Basis(a[i], b[i], Vector3.Up);
            transforms3[i] = new Transform3D(bases[i], a[i]);
            projections[i] = new Projection(a4[i], proj.Z, proj.W, proj.X);
        }
        Measure("2d_multiply", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < n; i++)
                    d2[i] = t2 * a2[i];
                sum += d2[j].X;
            }
            return sum;
        });
        Measure("2d_batch", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                t2.TransformBatch(a2, d2);
                sum += d2[j].X;
            }
            return sum;
        });
        Measure("2d_reverse", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < n; i++)
                    d2[i] = a2[i] * t2;
                sum += d2[j].X;
            }
            return sum;
        });
        Measure("2d_reverse_batch", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                t2.TransformBatch(a2, d2, inverse: true);
                sum += d2[j].X;
            }
            return sum;
        });
        Measure("basis_multiply", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < n; i++)
                    dst[i] = basis * a[i];
                sum += dst[j].Y;
            }
            return sum;
        });
        Measure("basis_batch", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                basis.TransformBatch(a, dst);
                sum += dst[j].Y;
            }
            return sum;
        });
        Measure("basis_reverse", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < n; i++)
                    dst[i] = a[i] * basis;
                sum += dst[j].Y;
            }
            return sum;
        });
        Measure("basis_reverse_batch", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                basis.TransformBatch(a, dst, inverse: true);
                sum += dst[j].Y;
            }
            return sum;
        });
        Measure("3d_reverse", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < n; i++)
                    dst[i] = a[i] * t;
                sum += dst[j].Y;
            }
            return sum;
        });
        Measure("3d_reverse_batch", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                t.TransformBatch(a, dst, inverse: true);
                sum += dst[j].Y;
            }
            return sum;
        });
        Measure("projection_multiply", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < n; i++)
                    d4[i] = proj * a4[i];
                sum += d4[j].W;
            }
            return sum;
        });
        Measure("projection_batch", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                proj.TransformBatch(a4, d4);
                sum += d4[j].W;
            }
            return sum;
        });
        Measure("projection_reverse", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < n; i++)
                    d4[i] = a4[i] * proj;
                sum += d4[j].W;
            }
            return sum;
        });
        Measure("projection_reverse_batch", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                proj.TransformBatch(a4, d4, inverse: true);
                sum += d4[j].W;
            }
            return sum;
        });
        Measure("matrix2d_multiply", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < n; i++)
                    out2[i] = t2 * transforms2[i];
                sum += out2[j].X.Y;
            }
            return sum;
        });
        Measure("matrix3d_multiply", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < n; i++)
                    out3[i] = t * transforms3[i];
                sum += out3[j].Basis.Row0.Y;
            }
            return sum;
        });
        Measure("matrix_basis_multiply", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < n; i++)
                    outBasis[i] = basis * bases[i];
                sum += outBasis[j].Row1.X;
            }
            return sum;
        });
        Measure("matrix4_multiply", n * repeats, () =>
        {
            double sum = 0;
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < n; i++)
                    outProjection[i] = proj * projections[i];
                sum += outProjection[j].X.W;
            }
            return sum;
        });
        Quit();
    }
}
