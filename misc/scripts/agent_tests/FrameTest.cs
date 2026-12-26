using Godot;
using System;
using Godot.NativeInterop;
using System.Threading;
using System.Threading.Tasks;

public partial class FrameTest : Node
{
    public override void _Ready()
    {
        if (Type.GetType("Mono.RuntimeStructs") == null && Type.GetType("Mono.Runtime") == null)
            throw new Exception("Expected Mono");
        MatrixChecks.Run();
        CheckCollections();
        CheckDispatch();
        AddChild(victim);
        victim.QueueFree();
        if (!victim.IsQueuedForDeletion()) throw new Exception("QueueFree");
        AddChild(new ColorRect { Size = new Vector2(64, 64), Color = Colors.Red });
        AddChild(new Camera3D { Position = new Vector3(0, 0, 2) });
        spatial.Shader = new Shader
        {
            Code = "shader_type spatial; render_mode unshaded; uniform vec3 tint; void fragment() { ALBEDO = tint; }"
        };
        spatial.SetShaderParameter("tint", Vector3.Right);
        AddChild(new MeshInstance3D { Mesh = new BoxMesh(), MaterialOverride = spatial });
        if (NativeMath.Vector3Dot(Vector3.One, Vector3.One) != 3)
            throw new Exception("Native dot mismatch");
        using var name = new StringName("probe_done");
        AddUserSignal("probe_done");
        var signal = new Signal(this, name);
        int count = 0;
        signal.Connect(Callable.From(() => count++), GodotObject.ConnectFlags.OneShot);
        signal.Emit();
        if (count != 1 || signal.HasConnections()) throw new Exception("Signal");
        GD.Print("MONO_NATIVE_MATRIX_OK");
        RenderingServer.RequestFrameDrawnCallback(Callable.From(OnDraw));
    }

    [Signal]
    public delegate void ProbeValueEventHandler(string value);

    [Rpc]
    public void ProbeRpc(int value) { }

    private bool deferredRan;

    private static void ReadLast(object callback, NativeVariantPtrArgs args, out godot_variant result)
    {
        ((Action)callback)();
        GC.Collect();
        result = VariantUtils.CreateFromString(VariantUtils.ConvertToString(args[args.Count - 1]));
    }

    private static Variant[] Payload(int length)
    {
        var args = new Variant[length];
        args[^1] = "retained";
        return args;
    }

    private unsafe void CheckDispatch()
    {
        var previous = SynchronizationContext.Current;
        try
        {
            using var scheduler = new GodotTaskScheduler();
            var context = SynchronizationContext.Current!;
            int step = 0;
            var first = new TaskFactory(scheduler).StartNew(() => ++step);
            context.Post(_ =>
            {
                ++step;
                context.Send(_ => ++step, null);
                context.Post(_ => ++step, null);
            }, null);
            scheduler.Activate();
            if (!first.IsCompletedSuccessfully || first.Result != 1 || step != 4)
                throw new Exception("Continuation ordering");
            scheduler.Dispose();
            try
            {
                context.Send(_ => ++step, null);
                throw new Exception("Disposed context accepted Send");
            }
            catch (ObjectDisposedException) { }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        var nested = Callable.CreateWithUnsafeTrampoline((Action)(() => { }), &ReadLast);
        var outer = Callable.CreateWithUnsafeTrampoline((Action)(() =>
        {
            using var inner = nested.Call(Payload(40));
            if (inner.AsString() != "retained") throw new Exception("Nested argument lease");
        }), &ReadLast);
        using var small = outer.Call(Payload(2));
        using var large = outer.Call(Payload(40));
        using var zero = Callable.From(() => 17).Call();
        if (small.AsString() != "retained" || large.AsString() != "retained" || zero.AsInt32() != 17)
            throw new Exception("Callable argument ownership");
        Callable.From(() => { deferredRan = true; }).CallDeferred();

        var waiting = ToSignal(this, SignalName.ProbeValue);
        var ignored = ToSignalWithoutArgs(this, SignalName.ProbeValue);
        EmitSignal(SignalName.ProbeValue, "signal");
        if (!waiting.IsCompleted || !ignored.IsCompleted || ignored.GetResult().Length != 0)
            throw new Exception("Awaiter completion");
        using var captured = waiting.GetResult()[0];
        if (captured.AsString() != "signal") throw new Exception("Signal argument");
        GD.Print("MONO_DISPATCH_OK");
    }

    private static void CheckCollections()
    {
        var array = new Godot.Collections.Array<Variant>();
        var map = new Godot.Collections.Dictionary<Variant, Variant>();
        using var arrayOwner = (Godot.Collections.Array)array;
        using var mapOwner = (Godot.Collections.Dictionary)map;
        using (Variant source = "payload")
        using (Variant key = "key")
        {
            array.Add(source);
            array.Insert(0, source);
            array.Fill(source);
            map.Add(key, source);
            map[key] = source;
            if (!map.ContainsKey(key) || array.IndexOf(source, 1) != 1 || array.BinarySearch(source) < 0)
                throw new Exception("Borrowed collection argument");
        }

        using Variant lookup = "key";
        using var indexed = map[lookup];
        if (!map.TryGetValue(lookup, out var found)) throw new Exception("Missing owned result");
        using var result = found;
        using var element = array[1];
        array.Clear();
        using var cursor = map.GetEnumerator();
        if (!cursor.MoveNext()) throw new Exception("Missing dictionary pair");
        using var pairKey = cursor.Current.Key;
        using var pairValue = cursor.Current.Value;
        if (!map.Remove(lookup) || map.TryGetValue(lookup, out _)) throw new Exception("Key removal");
        cursor.Dispose();
        GC.Collect();
        if (indexed.AsString() != "payload" || result.AsString() != "payload" ||
            element.AsString() != "payload" || pairKey.AsString() != "key" || pairValue.AsString() != "payload")
            throw new Exception("Collection result lifetime");

        var ints = new Godot.Collections.Array<int>(new[] { 5, 8 });
        using var intsOwner = (Godot.Collections.Array)ints;
        int[] output = { -1, -1, -1, -1 };
        ints.CopyTo(output, 1);
        if (output[0] != -1 || output[1] != 5 || output[2] != 8 || output[3] != -1)
            throw new Exception("Typed copy range");
        GD.Print("MONO_COLLECTIONS_OK");
    }

    private readonly ShaderMaterial spatial = new();
    private readonly Node victim = new();
    private int draws;
    private ulong last;
    private void OnDraw()
    {
        ulong frame = (ulong)Engine.GetFramesDrawn();
        if (draws > 0 && frame <= last) throw new Exception("Repeated callback");
        last = frame;
        using var image = GetViewport().GetTexture().GetImage();
        var center = image.GetPixelv(image.GetSize() / 2);
        var expected = draws == 0 ? Colors.Red : Colors.Blue;
        if (Math.Abs(center.R - expected.R) + Math.Abs(center.G) + Math.Abs(center.B - expected.B) > 0.08f)
            throw new Exception($"Spatial frame {draws} expected {expected}, got {center}");
        if (draws == 0) spatial.SetShaderParameter("tint", Vector3.Back);
        if (++draws < 3) RenderingServer.RequestFrameDrawnCallback(Callable.From(OnDraw));
        else
        {
            if (GodotObject.IsInstanceValid(victim)) throw new Exception("Queued node still alive");

            var pixel = image.GetPixel(16, 16);
            if (pixel.R < 0.9f || pixel.G > 0.1f || pixel.B > 0.1f)
                throw new Exception($"Unexpected canvas pixel {pixel}");
            if (!deferredRan) throw new Exception("Deferred zero-argument callback");
            GD.Print("MONO_WEB_FRAME_OK");
        }
    }
}
