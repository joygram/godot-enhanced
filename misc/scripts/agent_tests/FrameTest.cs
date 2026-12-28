using Godot;
using System;
using Godot.NativeInterop;
using System.Threading;
using System.Threading.Tasks;

public partial class FrameTest : Node
{
    private readonly bool constructed;

    public FrameTest() { }

    public FrameTest(int number, bool enabled, string name, Vector2 direction, Node owner)
    {
        constructed = number == 71 && enabled && name == "생성자" && direction == Vector2.Up && owner != null;
    }

    public override void _Ready()
    {
        if (Type.GetType("Mono.RuntimeStructs") == null && Type.GetType("Mono.Runtime") == null)
            throw new Exception("Expected Mono");
        bool generic = ProjectSettings.HasSetting("probe/generic_node_ptrcall");
        AppContext.SetSwitch("Godot.UseGenericNodePtrcall", generic);
        MatrixChecks.Run();
        CheckScalarConversions();
        CheckStringConversions();
        CheckCollections();
        CheckMathBatches();
        CheckInterop();
        CheckDirectCalls();
        CheckNodeBatches();
        VerifyNodeRoute(typeof(Node2D), generic);
        VerifyNodeRoute(typeof(Node3D), generic);
        CheckDispatch();
        Dispatcher.SynchronizationContext.Post(_ => framePostRan = true, null);
        using var scriptValue = GetScript();
        var script = scriptValue.As<CSharpScript>();
        for (int i = 0; i < 2; i++)
        {
            using var created = script.New(71, true, "생성자", Vector2.Up, this);
            var node = created.As<FrameTest>();
            if (node == null || !node.constructed) throw new Exception("Constructor arguments");
            node.Free();
        }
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
        const string tint = "tint";
        using (StringName owned = tint)
        {
            if (spatial.GetShaderParameter(owned).AsVector3() != Vector3.Right)
                throw new Exception("Shader parameter name mismatch");
        }
        string repeated = new string(tint.ToCharArray());
        if (spatial.GetShaderParameter(in repeated).AsVector3() != Vector3.Right ||
            spatial.GetShaderParameter(tint).AsVector3() != Vector3.Right)
            throw new Exception("Shader parameter cache lifetime");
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

    private bool framePostRan;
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

    private static void CheckMathBatches()
    {
        CheckBatch(true);
        CheckBatch(new Vector2I(-9, 11));
        CheckBatch(new Vector3I(3, -2, 8));
        CheckBatch(new Vector4(1, 2, -3, 4));
        CheckBatch(new Vector4I(5, -6, 7, 8));
        CheckBatch(new Quaternion(1, 2, 3, 4));
        CheckBatch(new Rect2(2, -7, 18, 31));
        CheckBatch(new Rect2I(-2, 7, 31, 18));
        CheckBatch(new Plane(Vector3.Up, 9));
        CheckBatch(new Transform2D(0.5f, new Vector2(7, 8)));
        CheckBatch(Basis.Identity);
        CheckBatch(new Transform3D(Basis.Identity, new Vector3(2, 3, 4)));
        CheckBatch(Projection.Identity);
        CheckBatch(new Aabb(Vector3.One, new Vector3(3, 4, 5)));
        GD.Print("MONO_MATH_BATCH_OK");
    }

    private static void CheckBatch<[MustBeVariant] T>(T value) where T : struct, IEquatable<T>
    {
        using var untyped = new Godot.Collections.Array();
        untyped.Add(13);
        untyped.AddRange<T>(new T[] { value, default });
        using var untypedValue = untyped[1];
        if (untyped.Count != 3 || untyped[0].AsInt32() != 13 || !untypedValue.As<T>().Equals(value))
            throw new Exception($"Untyped append {typeof(T)}");
        var source = new Godot.Collections.Array<T>();
        using var owner = (Godot.Collections.Array)source;
        source.Add(value);
        source.AddRange(new T[] { default, value });
        var output = new T[5];
        if (source.CopyTo(output.AsSpan(1, 3)) != 3 || !output[0].Equals(default(T)) ||
            !output[1].Equals(value) || !output[2].Equals(default(T)) ||
            !output[3].Equals(value) || !output[4].Equals(default(T)))
            throw new Exception($"Math batch copy {typeof(T)}");
        if (!source[1].Equals(default(T)) || !source[2].Equals(value))
            throw new Exception($"Math batch append {typeof(T)}");
    }

    private static void VerifyNodeRoute(Type type, bool generic)
    {
        // Inspect the actual cached fields outside the timed region. Never
        // report a comparison where the switch was set after initialization.
        int resolved = 0;
        foreach (var field in type.GetFields(System.Reflection.BindingFlags.Static |
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
        {
            if (field.Name.EndsWith("Accessor", StringComparison.Ordinal) &&
                (IntPtr)field.GetValue(null) != IntPtr.Zero)
                resolved++;
        }
        // Node2D inherits transform getters from CanvasItem. The interpolated
        // Node3D getter uses the generic fallback in either configuration.
        int expected = generic ? 0 : type == typeof(Node2D) ? 10 : 24;
        if (resolved != expected)
            throw new Exception($"Unexpected {type.Name} route {resolved} / {expected}");
        GD.Print($"NODE_ROUTE {type.Name} {resolved}");
    }

    private static void CheckDirectCalls()
    {
        var item = RenderingServer.CanvasItemCreate();
        if (!item.IsValid) throw new Exception("Invalid canvas RID");
        try
        {
            RenderingServer.CanvasItemSetVisible(item, false);
            RenderingServer.CanvasItemSetTransform(item, Transform2D.Identity);
        }
        finally
        {
            RenderingServer.FreeRid(item);
        }

        var node = new Node2D();
        node.Position = new Vector2(-3, 7);
        node.ProcessPriority = -17;
        node.ProcessMode = ProcessModeEnum.Disabled;
        if (node.Position != new Vector2(-3, 7) || node.ProcessPriority != -17 ||
            node.ProcessMode != ProcessModeEnum.Disabled)
            throw new Exception("Direct value round trip");
        node.Free();
        try
        {
            _ = node.Position;
            throw new Exception("Disposed receiver survived direct call");
        }
        catch (ObjectDisposedException) { }
        GD.Print("MONO_DIRECT_CALLS_OK");
    }

    private static void CheckInterop()
    {
        foreach (var text in new[] { "", "ASCII", "한글日本語", "A🍀끝", "가\0나", "\uFEFFhello" })
        {
            using Variant variant = text;
            string expected = text switch { "가\0나" => "가", "\uFEFFhello" => "hello", _ => text };
            if (variant.AsString() != expected)
                throw new Exception("UTF-16 conversion");
        }

        using var map = new Godot.Collections.Dictionary();
        using Variant first = "first";
        using Variant removed = "removed";
        using Variant last = "last";
        map.Add(first, 1);
        map.Add(removed, 2);
        map.Add(last, 3);
        using (var cursor = map.GetEnumerator())
        {
            if (!cursor.MoveNext()) throw new Exception("Initial key");
            using var initial = cursor.Current.Key;
            map.Remove(removed);
            map[last] = 8;
            if (!cursor.MoveNext()) throw new Exception("Live key");
            using var final = cursor.Current.Key;
            if (initial.AsString() != "first" || final.AsString() != "last" ||
                cursor.Current.Value.AsInt32() != 8 || cursor.MoveNext())
                throw new Exception("Live dictionary mutation");
        }
        map.MakeReadOnly();
        int total = 0;
        foreach (var pair in map)
        {
            using var key = pair.Key;
            total += pair.Value.AsInt32();
        }
        if (total != 9) throw new Exception("Frozen dictionary");
        GD.Print("MONO_INTEROP_OK");
    }

    private static void CheckStringConversions()
    {
        foreach (string text in new[] {
            "", "한글", "a\u0301", "🌙달빛", "\U00010000\U0010ffff",
            new string('한', 127) + "🌙", new string('한', 128) + "🌙",
            new string('a', 4096) + "🎮끝",
        })
        {
            using Variant value = text;
            if (value.AsString() != text || value.As<string>() != text)
                throw new Exception($"String roundtrip failed at length {text.Length}");
        }
        foreach (Variant value in new Variant[] { true, false, 0L, -1L, long.MinValue, long.MaxValue })
        {
            using var raw = value.CopyNativeVariant();
            using var native = NativeFuncs.godotsharp_variant_as_string(raw);
            if (value.AsString() != Marshaling.ConvertStringToManaged(native))
                throw new Exception("Scalar string conversion differs from engine");
        }
        GD.Print("MONO_STRING_CONVERSIONS_OK");
    }

    private static void CheckScalarConversions()
    {
        const double upper = -(double)long.MinValue;
        Variant[] samples = {
            default, true, false, -1L, 0L, long.MaxValue, long.MinValue, -2.75, 0.0, -0.0, 1.25,
            double.NaN, double.PositiveInfinity, double.NegativeInfinity, Math.BitDecrement(upper),
            upper, -upper, Math.BitDecrement(-upper), "123.75", Vector2.One, Colors.Red,
        };
        foreach (var value in samples)
        {
            using var raw = value.CopyNativeVariant();
            long integer = NativeFuncs.godotsharp_variant_as_int(raw);
            double real = NativeFuncs.godotsharp_variant_as_float(raw);
            bool flag = NativeFuncs.godotsharp_variant_as_bool(raw).ToBool();
            if (value.AsInt64() != integer || value.As<long>() != integer ||
                value.AsInt32() != (int)integer || value.AsUInt64() != (ulong)integer ||
                !value.AsDouble().Equals(real) || !value.AsSingle().Equals((float)real) ||
                value.AsBool() != flag || value.As<bool>() != flag)
                throw new Exception($"Scalar conversion mismatch for {value.VariantType}");
            value.Dispose();
        }
        GD.Print("MONO_SCALAR_CONVERSIONS_OK");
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
            if (!framePostRan) throw new Exception("Default scheduler lost a frame callback");
            if (!deferredRan) throw new Exception("Deferred zero-argument callback");
            CompareWeb();
            GD.Print("MONO_WEB_FRAME_OK");
        }
    }
}
