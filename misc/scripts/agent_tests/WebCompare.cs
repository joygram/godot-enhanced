using Godot;
using System;

public partial class FrameTest
{
    private static void CompareWeb()
    {
        if (!Godot.FileAccess.FileExists("res://web_compare.gd")) return;
        using var script = GD.Load<GDScript>("res://web_compare.gd");
        using var instance = script.New();
        using var gd = instance.As<Node2D>();
        CompareNodeBatches(gd);
        using var cs = new Node2D();
        using var spatialNode = new Node3D();
        using var method = new StringName("measure");
        int[] counts = { 500000, 200000, 20000, 100000, 100000, 200000, 20000 };
        var buffer = new int[counts[4]];
        for (int k = 0; k < counts.Length; k++)
        {
            int n = counts[k];
            for (int r = -2; r < 10; r++)
            {
                long expected = -1;
                for (int pass = 0; pass < 2; pass++)
                {
                    bool managed = ((r + pass) & 1) == 0;
                    long sum = 0, alloc = 0, delta, elapsed;
                    if (managed)
                    {
                        int[] data = null;
                        Vector2 v = default;
                        Vector3 v3 = default;
                        long before = (long)OS.GetStaticMemoryUsage();
                        long bytes = GC.GetAllocatedBytesForCurrentThread();
                        ulong start = Time.GetTicksUsec();
                        switch (k)
                        {
                            case 0:
                                for (int i = 0; i < n; i++) sum += i & 255;
                                break;
                            case 1:
                                for (int i = 0; i < n; i++) v += new Vector2(1, 2);
                                sum = (long)(v.X + v.Y);
                                break;
                            case 2:
                                for (int i = 0; i < n; i++)
                                {
                                    cs.Position = new Vector2(i, 1);
                                    sum += (long)cs.Position.X;
                                }
                                break;
                            case 5:
                                for (int i = 0; i < n; i++) v3 += new Vector3(1, 2, 3);
                                sum = (long)(v3.X + v3.Y + v3.Z);
                                break;
                            case 6:
                                for (int i = 0; i < n; i++)
                                {
                                    spatialNode.Position = new Vector3(i, 1, 2);
                                    sum += (long)spatialNode.Position.X;
                                }
                                break;
                            case 3:
                            case 4:
                                data = k == 4 ? buffer : new int[n];
                                for (int i = 0; i < n; i++) data[i] = i;
                                for (int i = 0; i < n; i++) sum += data[i];
                                break;
                        }
                        elapsed = (long)(Time.GetTicksUsec() - start);
                        alloc = GC.GetAllocatedBytesForCurrentThread() - bytes;
                        delta = (long)OS.GetStaticMemoryUsage() - before;
                        GC.KeepAlive(data);
                    }
                    else
                    {
                        using var result = gd.Call(method, k, n);
                        using var a = result.AsGodotArray();
                        elapsed = a[0].AsInt64();
                        sum = a[1].AsInt64();
                        delta = a[2].AsInt64();
                    }
                    if (pass == 1 && expected != sum) throw new Exception("Benchmark checksum mismatch");
                    expected = sum;
                    if (r >= 0) GD.Print($"WEB_COMPARE {k} {n} {r} {(managed ? "CS" : "GD")} {elapsed} {sum} {delta} {alloc}");
                }
            }
        }
    }
}
