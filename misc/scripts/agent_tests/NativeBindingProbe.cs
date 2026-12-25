using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;
using G = Godot.Collections;

public partial class NativeBindingProbe : SceneTree
{
#if GE_FULL_AUDIT
    private delegate bool Restore(G.Array data, out Delegate callback);
    private static Func<int, int> Offset(int offset) => x => x + offset;

    private static void CheckBatch<[MustBeVariant] T>(T[] input) where T : unmanaged, IEquatable<T>
    {
        var values = new G.Array<T>();
        using var storage = (G.Array)values;
        values.AddRange(input);
        values.AddRange(input.AsSpan());
        Span<T> output = stackalloc T[input.Length * 2 + 1];
        if (values.CopyTo(output[1..]) != input.Length * 2 ||
            !output.Slice(1, input.Length).SequenceEqual(input) || !output[(input.Length + 1)..].SequenceEqual(input))
            throw new Exception($"Batch conversion {typeof(T)}");
        try { values.CopyTo(output[2..]); throw new Exception("Short span accepted"); }
        catch (ArgumentException) { }
    }

    private static void CheckBindingPages()
    {
        // Hold wrappers across several allocator pages and hash-table resizes.
        var owners = new RefCounted[785];
        try
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < owners.Length; i++)
                    owners[i] ??= new RefCounted();
                for (int i = 0; i < owners.Length; i++)
                    if (!ReferenceEquals(owners[i], GodotObject.InstanceFromId(owners[i].GetInstanceId())))
                        throw new Exception("Binding identity after registry growth");
                for (int i = 0; i < owners.Length; i += 2)
                {
                    owners[i].Dispose();
                    owners[i] = null;
                }
            }
        }
        finally
        {
            foreach (var owner in owners) owner?.Dispose();
        }
    }

    private static void CheckScheduler()
    {
        var previous = System.Threading.SynchronizationContext.Current;
        try
        {
            using var scheduler = new GodotTaskScheduler();
            var queue = System.Threading.SynchronizationContext.Current!;
            int step = 0;
            var factory = new System.Threading.Tasks.TaskFactory(scheduler);
            var first = factory.StartNew(() => ++step);
            var second = factory.StartNew(() => ++step);
            queue.Post(_ => {
                ++step;
                queue.Send(_ => ++step, null);
                queue.Post(_ => ++step, null);
            }, null);
            scheduler.Activate();
            if (!first.IsCompletedSuccessfully || !second.IsCompletedSuccessfully ||
                first.Result != 1 || second.Result != 2 || step != 5)
                throw new Exception("Scheduler FIFO / reentrant post");

            using var closing = new GodotSynchronizationContext();
            var sender = System.Threading.Tasks.Task.Run(() => {
                try { closing.Send(_ => { }, null); }
                catch (ObjectDisposedException) { return true; }
                return false;
            });
            closing.Dispose();
            if (!sender.Wait(5000) || !sender.Result) throw new Exception("Send blocked on shutdown");
        }
        finally
        {
            System.Threading.SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private static void CheckStringPaths()
    {
        if ("aaaaa".Count("aa") != 2 || "xAaAax".Count("aa", 1, 5, false) != 2 ||
            "A".Count("") != 0 || "".Bigrams().Length != 0)
            throw new Exception("String ranges");
        if ("aaaa".Similarity("aa") != 1.5f ||
            "ababab".Similarity(new string('a', 33) + "b") != 6f / 38f)
            throw new Exception("Duplicate bigrams");
        const string clean = "한글🍀";
        if (!ReferenceEquals(clean, clean.CEscape()) || !ReferenceEquals(clean, clean.StripEscapes()) ||
            !ReferenceEquals(clean, clean.ValidateNodeName()) ||
            ".한:@글/\"%🍀".ValidateNodeName() != clean || "\t한글\n🍀".StripEscapes() != clean ||
            "\a'\n\\\"".CEscape() != "\\a\\'\\n\\\\\\\"" ||
            "\a'\n\\\"".JSONEscape() != "\a'\\n\\\\\\\"")
            throw new Exception("String escaping");
        var parts = "::1.25::::-2::".SplitFloats("::", false);
        if (parts.Length != 2 || parts[0] != 1.25f || parts[1] != -2)
            throw new Exception("Float split");
        try { "1".SplitFloats(""); throw new Exception("Empty separator"); }
        catch (ArgumentException) { }
    }

    private static void CheckSnapshots()
    {
        CheckBatch(new[] { int.MinValue, 0, int.MaxValue });
        CheckBatch(new[] { long.MinValue, 0L, long.MaxValue });
        CheckBatch(new[] { 1.25f, -2.5f });
        CheckBatch(new[] { 1.25, -2.5 });
        CheckBatch(new[] { Vector2.Zero, Vector2.One });
        CheckBatch(new[] { Vector3.Zero, Vector3.One });
        CheckBatch(new[] { Colors.Red, Colors.Blue });
        var dictionary = new G.Dictionary<int, int> { [4] = 8, [3] = 9 };
        using var store = (G.Dictionary)dictionary;
        Span<KeyValuePair<int, int>> pairs = stackalloc KeyValuePair<int, int>[3];
        int count = dictionary.CopyTo(pairs[1..]);
        dictionary[4] = 10;
        dictionary.Remove(3);
        if (count != 2 || pairs[1].Key != 4 || pairs[1].Value != 8 || pairs[2].Value != 9)
            throw new Exception("Mutable dictionary snapshot");
        if (dictionary.CopyTo(pairs) != 1 || pairs[0].Value != 10)
            throw new Exception("Snapshot refresh");
        try { dictionary.CopyTo(Span<KeyValuePair<int, int>>.Empty); throw new Exception("Short map span"); }
        catch (ArgumentException) { }
        var refs = new G.Array<RefCounted>();
        using var refsOwner = (G.Array)refs;
        using var live = new RefCounted();
        var disposed = new RefCounted();
        disposed.Dispose();
        refs.Add(live);
        int before = live.GetReferenceCount();
        var keyed = new G.Dictionary<RefCounted, int> { [live] = 7 };
        using var keyedOwner = (G.Dictionary)keyed;
        for (int i = 0; i < 4; i++)
        {
            using var cursor = keyed.GetEnumerator();
            if (!cursor.MoveNext() || cursor.Current.Key != live) throw new Exception("Snapshot key");
        }
        keyed.Clear();
        if (live.GetReferenceCount() != before) throw new Exception("Pooled dictionary retained a key");
        var large = new G.Dictionary<int, int>();
        using var largeOwner = (G.Dictionary)large;
        foreach (int size in new[] { 1024, 1025, 1, 0, 512, 513, 4 })
        {
            large.Clear();
            for (int i = 0; i < size; i++) large.Add(i, i + 3);
            int seen = 0;
            foreach (var kv in large)
                if (kv.Key != seen++ || kv.Value != kv.Key + 3) throw new Exception("Scratch reuse");
            var copy = new KeyValuePair<int, int>[size];
            if (seen != size || large.CopyTo(copy.AsSpan()) != size ||
                (size > 0 && copy[^1].Value != size + 2)) throw new Exception("Snapshot capacity");
        }
        try { refs.AddRange(new[] { live, disposed }); throw new Exception("Invalid reference accepted"); }
        catch (ObjectDisposedException) { }
        if (refs.Count != 1 || refs[0] != live || live.GetReferenceCount() != before)
            throw new Exception("Failed batch retained partial values");
    }

    private static unsafe void CheckArgumentBuffers()
    {
        static void Read(object target, Godot.NativeInterop.NativeVariantPtrArgs args,
            out Godot.NativeInterop.godot_variant result)
        {
            ((Action)target)();
            if (args.Count == 0)
            {
                try { _ = args[0].Type; throw new Exception("Missing argument bound"); }
                catch (IndexOutOfRangeException) { }
                try { _ = args[-1].Type; throw new Exception("Negative argument bound"); }
                catch (IndexOutOfRangeException) { }
            }
            int total = 0;
            for (int i = 0; i < args.Count; i++)
                total += Godot.NativeInterop.VariantUtils.ConvertToInt32(args[i]);
            result = Godot.NativeInterop.VariantUtils.CreateFromInt(total);
        }

        var inner = Callable.CreateWithUnsafeTrampoline((Action)(() => { }), &Read);
        var large = new Variant[65];
        for (int i = 0; i < large.Length; i++) large[i] = i + 1;
        var outer = Callable.CreateWithUnsafeTrampoline((Action)(() =>
        {
            if (inner.Call(large).AsInt32() != 2145) throw new Exception("Nested argument lease");
        }), &Read);
        foreach (int n in new[] { 0, 1, 15, 16, 17, 33, 65 })
            if (outer.Call(large.AsSpan(0, n)).AsInt32() != n * (n + 1) / 2)
                throw new Exception($"Argument buffer length {n}");
    }

    private static void CheckRepeatedDispose()
    {
        static void Twice(IDisposable owner)
        {
            owner.Dispose();
            owner.Dispose();
        }

        var burst = new G.Array[512];
        for (int i = 0; i < burst.Length; i++) burst[i] = new G.Array();
        System.Threading.Tasks.Parallel.For(0, burst.Length * 2, i => burst[i % burst.Length].Dispose());
        using var reused = new G.Array();
        reused.Add(23);
        foreach (var prior in burst) prior.Dispose();
        if (reused[0].AsInt32() != 23) throw new Exception("Reused registry token");
        Twice(new G.Array());
        Twice(new G.Dictionary());
        using var sameName = new StringName("probe");
        Twice(new StringName("probe"));
        if (sameName.ToString() != "probe") throw new Exception("Tracker identity");
        Twice(new NodePath("Root/Child"));
        Twice(new StringName());
        Twice(new NodePath());
        using var resource = new RefCounted();
        int initial = resource.GetReferenceCount();
        Variant value = resource;
        _ = value.Obj;
        var alias = value;
        value.Dispose();
        if (alias.VariantType != Variant.Type.Nil || alias.Obj != null)
            throw new Exception("Stale Variant alias");
        using var afterRelease = alias.CopyNativeVariant();
        if (afterRelease.Type != Variant.Type.Nil) throw new Exception("Released native reference");
        alias.Dispose();
        value.Dispose();
        if (resource.GetReferenceCount() != initial) throw new Exception("Variant owner released incorrectly");
    }

    private static void CheckArrayOwnership()
    {
        using var resource = new RefCounted();
        int initial = resource.GetReferenceCount();
        var items = new G.Array<RefCounted>();
        using var storage = (G.Array)items;
        items.Add(resource);
        using (Variant key = resource)
        {
            int held = resource.GetReferenceCount();
            items.Fill(resource);
            items[0] = items[0];
            storage[0] = key;
            if (items.IndexOf(resource, 0) != 0 || items.LastIndexOf(key) != 0 ||
                items.LastIndexOf(key, 0) != 0 || items.PickRandom() != resource ||
                items.Max() != resource || items.Min() != resource)
                throw new Exception("Typed array result");
            if (resource.GetReferenceCount() != held)
                throw new Exception($"Temporary array references {held} -> {resource.GetReferenceCount()}");
        }
        items.Clear();
        if (resource.GetReferenceCount() != initial) throw new Exception("Array retained a resource");
    }

    private static void CheckSignalAndCallableLifetime(BindingTarget target, StringName signal)
    {
        int completed = 0;
        Action resume = () => completed++;
        for (int i = 0; i < 512; i++)
        {
            var pending = target.ToSignal(target, signal);
            if ((i & 1) == 0) pending.OnCompleted(resume);
            if (target.EmitSignal(signal, i) != Error.Ok) throw new Exception("Signal emission");
            if ((i & 1) != 0) pending.OnCompleted(resume);
            if (!pending.IsCompleted || completed != i + 1 || pending.GetResult()[0].AsInt32() != i)
                throw new Exception("Signal completion order");
        }

        // Hold more simultaneous native callables than the pool retains. Aliases
        // in the array must keep their original target until the last release.
        using var values = new G.Array();
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < 300; i++)
            {
                using var value = Variant.From(Callable.From<int, int>(Offset(i + pass)));
                values.Add(value);
            }
            for (int i = 0; i < values.Count; i++)
            {
                using var value = values[i];
                using var result = value.AsCallable().Call(7);
                if (result.AsInt32() != i + pass + 7) throw new Exception("Recycled delegate target");
            }
            values.Clear();
        }
    }

    private static void CheckCallbacks(BindingTarget target)
    {
        var type = typeof(GodotObject).Assembly.GetType("Godot.DelegateUtils", true)!;
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        var save = type.GetMethod("TrySerializeDelegate", flags)!.CreateDelegate<Func<Delegate, G.Array, bool>>();
        var restore = type.GetMethod("TryDeserializeDelegate", flags)!.CreateDelegate<Restore>();
        Func<int, int, int> add = BindingTarget.StaticAdd;
        using var rejected = new G.Array();
        if (save((Func<string>)new object().ToString, rejected) || rejected.Count != 0)
            throw new Exception("Unsupported callback");
        rejected.Add(42);
        if (restore(rejected, out _)) throw new Exception("Invalid callback data");
        rejected.Clear();
        rejected.Add(new byte[7]);
        if (restore(rejected, out _)) throw new Exception("Truncated callback header");
        rejected.Clear();
        rejected.Add(rejected);
        bool cyclic = restore(rejected, out _);
        rejected.Clear();
        if (cyclic) throw new Exception("Cyclic callback data");
        for (int i = 0; i < 8; i++)
        {
            foreach (Delegate original in new Delegate[] { add, add + add, Offset(i), (Func<ulong>)target.GetInstanceId })
            {
                using var data = new G.Array();
                if (!save(original, data) || !restore(data, out var copy) ||
                    copy.GetInvocationList().Length != original.GetInvocationList().Length ||
                    !(copy switch
                    {
                        Func<int, int, int> sum => sum(2, 5) == 7,
                        Func<int, int> offset => offset(2) == 2 + i,
                        Func<ulong> id => id() == target.GetInstanceId(),
                        _ => false
                    }))
                    throw new Exception($"Delegate round trip {original.Method}");
            }
        }
    }
#endif

    private static void Measure(string label, int repeats, Func<int> run, int expected)
    {
        if (System.Environment.GetEnvironmentVariable("GE_CHECK_CORRECTNESS_ONLY") == "1")
        {
            if (run() != expected) throw new Exception(label);
            return;
        }
        for (int i = 0; i < 3; i++)
            if (run() != expected) throw new Exception(label);
        for (int pass = 0; pass < 3; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < repeats; i++)
                if (run() != expected) throw new Exception(label);
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            GD.Print($"BIND {label} {repeats} {ms:F3} {allocated}");
        }
    }

#if !GE_BASELINE
    private static void CheckView<T>(Variant packed, T[] expected) where T : unmanaged, IEquatable<T>
    {
        using (packed)
        {
            var copy = new T[expected.Length + 1];
            packed.CopyPackedArrayTo(copy.AsSpan());
            if (!copy.AsSpan(0, expected.Length).SequenceEqual(expected) || !copy[^1].Equals(default(T)))
                throw new Exception("packed copy");
            packed.ReadPackedArray<T, T[]>(expected, static (span, values) => {
                if (!span.SequenceEqual(values)) throw new Exception("packed content");
            });
        }
    }
#endif

    private sealed class NestedText
    {
        public override string ToString() => "one\ntwo".Indent(">");
    }

    private sealed class ThrowingText
    {
        public override string ToString() => throw new FormatException();
    }

    public NativeBindingProbe()
    {
        try
        {
#if GE_FULL_AUDIT
            using (var api = System.IO.File.OpenRead(System.Environment.GetEnvironmentVariable("GE_PROBE_API")!))
            using (var pe = new System.Reflection.PortableExecutable.PEReader(api))
            {
                var metadata = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(pe);
                var expected = metadata.GetGuid(metadata.GetModuleDefinition().Mvid);
                if (typeof(GodotObject).Module.ModuleVersionId != expected)
                    throw new Exception($"Loaded binding module differs from editor API {expected}");
                GD.Print($"BIND module {expected}");
            }
            WebBindingAudit.Run();
            var join = typeof(GD).GetMethod("AppendPrintParams",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static,
                null, [typeof(char), typeof(object[])], null)!.CreateDelegate<Func<char, object[], string>>();
            try
            {
                join(',', ["stale", new ThrowingText()]);
                throw new Exception("missing format failure");
            }
            catch (FormatException) { }
            if (join('/', ["first", new NestedText(), null!]) != "first/>one\n>two/null"
                || join(',', []) != "" || join(',', [null!]) != "null"
                || join(',', [new string('a', 4096), "b"]).Length != 4098
                || join(',', ["fresh", "text"]) != "fresh,text")
                throw new Exception("reentrant string buffer");
            System.Threading.Tasks.Parallel.For(0, 64, i =>
            {
                string token = i.ToString();
                if (join('/', [token, new NestedText(), token]) != token + "/>one\n>two/" + token)
                    throw new Exception("thread-local string buffer");
            });
#endif
            byte[] bytes = new byte[128];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)(255 - i);
            var color = new Color(-1, 0.5f, 1.5f, 0.25f);
            if (bytes.HexEncode() != Convert.ToHexStringLower(bytes) || Array.Empty<byte>().HexEncode() != ""
                || color.ToHtml() != "0080ff40" || color.ToHtml(false) != "0080ff"
                || "-1.2".PadZeros(4) != "-0001.2" || ".5".PadZeros(2) != ".5"
                || "1.23".PadDecimals(1) != "1.2" || "1".PadDecimals(3) != "1.000"
                || "1.".PadDecimals(-1) != "1" || "1.2".PadDecimals(3) != "1.200"
                || "한글\n🍀".Indent(">") != ">한글\n>🍀" || "x".Indent("") != "x")
                throw new Exception("string formatting");
            if ("\n\n".Indent("!") != "\n\n" || "\nabc\n\nxyz\n".Indent("!") != "\n!abc\n\n!xyz\n"
                || "a\r\nb".Indent("▶") != "▶a\r\n▶b" || "x".Indent("a") != "ax")
                throw new Exception("empty lines");
            if ("\nx".Indent(">") != "\n>x" || "a\n".Indent(">") != ">a\n" || "\n".Indent(">") != "\n")
                throw new Exception("single newline");
            string text = new string('a', 1024);
            Measure("count", 50, () => text.Count("aa"), 512);
            Measure("escape", 1000, () => text.CEscape().Length, 1024);
            Measure("hex128", 1000, () => bytes.HexEncode().Length, 256);
            Measure("html", 10000, () => color.ToHtml().Length, 8);
            Measure("decimals", 10000, () => "1".PadDecimals(12).Length, 14);
            Measure("zeros", 10000, () => "-1.2".PadZeros(12).Length, 15);
            Measure("indent", 10000, () => "abc\ndef".Indent(">").Length, 9);
            using var script = GD.Load<CSharpScript>("res://BindingTarget.cs");
#if GE_FULL_AUDIT
            using var probeSignal = new StringName("ProbeUpdated");
            if (!script.HasScriptSignal(probeSignal)) throw new Exception("Missing signal metadata");
            using (var withArgs = script.New(true, 256))
            using (var created = (BindingTarget)withArgs.AsGodotObject())
                if (created.Number != 256) throw new Exception("Constructor arguments");
            using (var withArgs = script.New(false, -1))
            using (var created = (BindingTarget)withArgs.AsGodotObject())
                if (created.Number != -1) throw new Exception("Boolean constructor argument");
            var properties = script.GetScriptPropertyList();
            using (var lastName = new StringName("Extra95"))
            using (var lastValue = script.GetPropertyDefaultValue(lastName))
            {
                GD.Print($"BIND metadata {properties.Count} {lastValue.AsInt32()}");
                if (properties.Count < 97 || lastValue.AsInt32() != 95)
                    throw new Exception("pooled metadata");
            }
#endif
            using var staticName = new StringName(nameof(BindingTarget.StaticAdd));
            using var sumName = new StringName(nameof(BindingTarget.Sum));
            Variant[] two = [19, 23];
            Variant[] twelve = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];
            using var instance = script.New(42);
            var target = (BindingTarget)instance.AsGodotObject();
#if GE_FULL_AUDIT
            using (var dynamicName = new StringName("custom_probe"))
            using (var missingName = new StringName("missing_method"))
            using (var fromMethod = target.Get(sumName))
            using (var fromSignal = target.Get(probeSignal))
            {
                if (fromMethod.VariantType != Variant.Type.Callable || fromSignal.VariantType != Variant.Type.Signal ||
                    !target.HasMethod(sumName) || target.HasMethod(missingName) ||
                    target.GetMethodArgumentCount(sumName) != 12)
                    throw new Exception("Member index resolution");
                using (Variant input = "retained") target.Set(dynamicName, input);
                using var output = target.Get(dynamicName);
                if (output.AsString() != "retained") throw new Exception("Dynamic property ownership");
            }
            using (var objectArray = Variant.From(new GodotObject[] { target }))
            using (var emptyPaths = Variant.From(System.Array.Empty<NodePath>()))
            using (var nullPaths = Variant.From<NodePath[]>(null!))
            {
                if (objectArray.As<GodotObject[]>()[0] != target || emptyPaths.VariantType != Variant.Type.Array ||
                    emptyPaths.As<NodePath[]>().Length != 0 || nullPaths.VariantType != Variant.Type.Nil)
                    throw new Exception("Native reference array conversion");
            }
            CheckBindingPages();
            CheckScheduler();
            CheckStringPaths();
            CheckSnapshots();
            CheckArgumentBuffers();
            CheckRepeatedDispose();
            CheckArrayOwnership();
            var numbers = new G.Array<long> { long.MinValue, long.MaxValue };
            using var numbersOwner = (G.Array)numbers;
            using (var cursor = numbers.GetEnumerator())
            {
                if (!cursor.MoveNext() || cursor.Current != long.MinValue)
                    throw new Exception("First integer slot");
                using var snapshot = (G.Array)numbers.Duplicate();
                numbers.Add(0);
                numbers[1] = long.MaxValue - 1;
                if (!cursor.MoveNext() || cursor.Current != long.MaxValue - 1 ||
                    snapshot[1].AsInt64() != long.MaxValue || cursor.MoveNext())
                    throw new Exception("Stale array storage or changed iteration limit");
            }
            var left = new G.Array<string> { "first" };
            using var leftStorage = (G.Array)left;
            var assigned = new G.Array<string>((IEnumerable<string>)left);
            using var assignedStorage = (G.Array)assigned;
            assigned[0] = "detached";
            if (left[0] != "first" || assigned[0] != "detached") throw new Exception("Array copy on write");
            using var rightStorage = new G.Array();
            using Variant last = "last";
            rightStorage.Add(last);
            using var mixed = leftStorage + rightStorage;
            using var joined = leftStorage + leftStorage;
            left.Clear();
            rightStorage.Clear();
            using var mixedLast = mixed[1];
            using var joinedLast = joined[1];
            if (mixedLast.AsString() != "last" || joinedLast.AsString() != "first")
                throw new Exception("Array concatenation ownership");
            using (var path = new NodePath("Root/Node"))
            using (var name = new StringName("Node"))
            using (var paths = Variant.From(new NodePath[] { path }))
            using (var namesPayload = Variant.From(new StringName[] { name }))
            using (var pathCopy = paths.As<NodePath[]>()[0])
            using (var nameCopy = namesPayload.As<StringName[]>()[0])
            {
                if (pathCopy != path || nameCopy != name) throw new Exception("Name/path conversion");
            }
            var typed = new G.Dictionary<string, int> { ["one"] = 1 };
            var cloned = new G.Dictionary<string, int>((IDictionary<string, int>)typed);
            using var clonedStorage = (G.Dictionary)cloned;
            cloned["one"] = 7;
            if (typed["one"] != 1 || cloned["one"] != 7) throw new Exception("Dictionary assignment");
            try { typed.Add("one", 2); throw new Exception("Typed duplicate accepted"); }
            catch (ArgumentException e) when (e.ParamName == "key") { }
            using (var backing = (G.Dictionary)typed)
            using (var payload = Variant.From(typed))
            {
                var restored = payload.As<G.Dictionary<string, int>>();
                using var restoredBacking = (G.Dictionary)restored;
                if (restored["one"] != 1) throw new Exception("Generic dictionary conversion");
                typed.Add("two", 2);
                typed.MakeReadOnly();
                int frozenSum = 0;
                foreach (var pair in typed)
                {
                    if (pair.Key != (pair.Value == 1 ? "one" : "two")) throw new Exception("Frozen key");
                    foreach (var innerPair in restored) frozenSum += innerPair.Value;
                }
                if (frozenSum != 6) throw new Exception("Frozen nested dictionary");
                foreach (var pair in backing)
                {
                    using var frozenKey = pair.Key;
                    using var frozenValue = pair.Value;
                    frozenSum += frozenValue.AsInt32();
                }
                if (frozenSum != 9) throw new Exception("Frozen untyped dictionary");
            }
            using (var sourceDictionary = new G.Dictionary())
            {
                using Variant key = "entry";
                using Variant value = "retained";
                sourceDictionary.Add(key, value);
                try { sourceDictionary.Add(key, key); throw new Exception("Duplicate accepted"); }
                catch (ArgumentException e) when (e.ParamName == "key") { }
                var pairs = new KeyValuePair<Variant, Variant>[2];
                ((ICollection<KeyValuePair<Variant, Variant>>)sourceDictionary).CopyTo(pairs, 1);
                sourceDictionary.Clear();
                using var copiedKey = pairs[1].Key;
                using var copiedValue = pairs[1].Value;
                if (copiedKey.AsString() != "entry" || copiedValue.AsString() != "retained")
                    throw new Exception("Dictionary snapshot ownership");
                ((ICollection<KeyValuePair<Variant, Variant>>)sourceDictionary).CopyTo(pairs, pairs.Length);
            }
            CheckSignalAndCallableLifetime(target, probeSignal);
            CheckCallbacks(target);
#endif
            if (target.Number != 42) throw new Exception("constructor");
            var sum = new Callable(target, sumName);
            var local = Callable.From<int, int, int>(BindingTarget.StaticAdd);
            Measure("managed", 10000, () => local.Call(two.AsSpan()).AsInt32(), 42);
            var nested = Callable.From(() => local.Call(two.AsSpan()).AsInt32() + 1);
            if (nested.Call().AsInt32() != 43) throw new Exception("nested delegate");
            Measure("callable12", 10000, () => sum.Call(twelve.AsSpan()).AsInt32(), 78);
            Measure("call12", 10000, () => target.Call(sumName, twelve.AsSpan()).AsInt32(), 78);
            Measure("static", 10000, () => script.Call(staticName, two.AsSpan()).AsInt32(), 42);
            Measure("create", 1000, () => {
                using var obj = script.New();
                using var created = (BindingTarget)obj.AsGodotObject();
                return created.Number;
            }, 7);
            string[] words = ["", "한글🍀", "abc", "한글🍀"];
            using var strings = Variant.From(words);
            if (!strings.AsStringArray().AsSpan().SequenceEqual(words)) throw new Exception("strings");
            using var names = new G.Array(new Variant[] { "a", 42 });
            var destination = new Variant[3];
            ((System.Collections.ICollection)names).CopyTo(destination, 1);
            if (destination[1].AsString() != "a" || destination[2].AsInt32() != 42) throw new Exception("copy");
            foreach (var item in destination) item.Dispose();
            const int n = 1024;
            var list = new List<int>(n);
            var map = new G.Dictionary<int, int>();
            using var plain = new G.Dictionary();
            for (int i = 0; i < n; i++)
            {
                list.Add(i);
                map.Add(i, i + 1);
                plain.Add(i, i + 1);
            }
            var actor = new Node2D();
            try
            {
                using var positionName = new StringName("get_position");
                var position = new Callable(actor, positionName);
                var small = new G.Dictionary<int, int>();
                using var smallOwner = (G.Dictionary)small;
                for (int i = 0; i < 32; i++) small.Add(i, i);
                int repeat = 0;
                Measure("mixed", 100, () => {
                    int checksum = 0;
                    for (int step = 0; step < 300; step++)
                    {
                        actor.Position = new Vector2(step, repeat);
                        checksum += (int)position.Call().AsVector2().X;
                        if ((step & 15) == 0)
                            foreach (var item in small) checksum += item.Value;
                    }
                    repeat = (repeat + 1) % 100;
                    return checksum;
                }, 44850 + 19 * 496);
            }
            finally
            {
                actor.Free();
            }
            Measure("dict", 50, () => {
                int sum = 0;
                foreach (var pair in map) sum += pair.Value - pair.Key;
                return sum;
            }, n);
            Measure("plain", 50, () => {
                int sum = 0;
                foreach (var pair in plain) sum += pair.Value.AsInt32() - pair.Key.AsInt32();
                return sum;
            }, n);
            var copy = new KeyValuePair<int, int>[n + 1];
            ((ICollection<KeyValuePair<int, int>>)map).CopyTo(copy, 1);
            if (copy[n].Value != n || copy[1].Key != 0) throw new Exception("copy");
            Measure("list", 500, () => {
                var items = new G.Array<int>(list);
                using var storage = (G.Array)items;
                return items.Count + items[n - 1];
            }, 2 * n - 1);
            var source = new G.Array<int>(list);
            using (var arrayInterface = ((IEnumerable<int>)source).GetEnumerator())
            {
                if (!arrayInterface.MoveNext() || arrayInterface.Current != 0)
                    throw new Exception("array interface");
            }
            Measure("array", 50, () => {
                int total = 0;
                foreach (int value in source) total += value;
                return total;
            }, n * (n - 1) / 2);
            Measure("concat", 500, () => {
                var items = source + source;
                using var storage = (G.Array)items;
                return items.Count + items[n];
            }, 2 * n);
            using var packed = Variant.From(list.ToArray());
            Measure("packed", 10000, () => packed.AsInt32Array()[n - 1], n - 1);
#if !GE_BASELINE
            Span<int> tiny = stackalloc int[1];
            tiny[0] = -1;
            try { packed.CopyPackedArrayTo(tiny); throw new Exception("short destination"); }
            catch (ArgumentException) { if (tiny[0] != -1) throw new Exception("partial write"); }
            try { packed.CopyPackedArrayTo(stackalloc float[n]); throw new Exception("packed type"); }
            catch (InvalidCastException) { }
            var reusable = new int[n];
            Measure("reuse", 10000, () => {
                packed.CopyPackedArrayTo(reusable.AsSpan());
                return reusable[n - 1];
            }, n - 1);
            Measure("view", 10000, () => {
                packed.ReadPackedArray<int, int>(n, static (span, size) => {
                    if (span.Length != size || span[^1] != size - 1) throw new Exception("view");
                });
                return 1;
            }, 1);
            try { packed.ReadPackedArray<float, int>(0, static (_, _) => { }); throw new Exception("type"); }
            catch (InvalidCastException) { }
            using var empty = Variant.From(System.Array.Empty<byte>());
            empty.ReadPackedArray<byte, int>(0, static (s, _) => { if (!s.IsEmpty) throw new Exception("empty"); });
            byte[] databyte = { 0, 255 };
            CheckView(Variant.From(databyte), databyte);
            using (var roundTrip = Variant.From(databyte))
                if (!roundTrip.As<byte[]>().AsSpan().SequenceEqual(databyte)) throw new Exception("byte[] conversion");
            long[] datalong = { -42, long.MaxValue };
            CheckView(Variant.From(datalong), datalong);
            using (var roundTrip = Variant.From(datalong))
                if (!roundTrip.As<long[]>().AsSpan().SequenceEqual(datalong)) throw new Exception("long[] conversion");
            float[] datafloat = { 1, 2 };
            CheckView(Variant.From(datafloat), datafloat);
            using (var roundTrip = Variant.From(datafloat))
                if (!roundTrip.As<float[]>().AsSpan().SequenceEqual(datafloat)) throw new Exception("float[] conversion");
            double[] datadouble = { 3, -4 };
            CheckView(Variant.From(datadouble), datadouble);
            using (var roundTrip = Variant.From(datadouble))
                if (!roundTrip.As<double[]>().AsSpan().SequenceEqual(datadouble)) throw new Exception("double[] conversion");
            Vector2[] dataVector2 = { Vector2.Zero, Vector2.One };
            CheckView(Variant.From(dataVector2), dataVector2);
            using (var roundTrip = Variant.From(dataVector2))
                if (!roundTrip.As<Vector2[]>().AsSpan().SequenceEqual(dataVector2)) throw new Exception("Vector2[] conversion");
            Vector3[] dataVector3 = { Vector3.One, Vector3.Zero };
            CheckView(Variant.From(dataVector3), dataVector3);
            using (var roundTrip = Variant.From(dataVector3))
                if (!roundTrip.As<Vector3[]>().AsSpan().SequenceEqual(dataVector3)) throw new Exception("Vector3[] conversion");
            Vector4[] dataVector4 = { Vector4.One, Vector4.Zero };
            CheckView(Variant.From(dataVector4), dataVector4);
            using (var roundTrip = Variant.From(dataVector4))
                if (!roundTrip.As<Vector4[]>().AsSpan().SequenceEqual(dataVector4)) throw new Exception("Vector4[] conversion");
            Color[] dataColor = { Colors.Red, Colors.Green };
            CheckView(Variant.From(dataColor), dataColor);
            using (var roundTrip = Variant.From(dataColor))
                if (!roundTrip.As<Color[]>().AsSpan().SequenceEqual(dataColor)) throw new Exception("Color[] conversion");
            for (int repeat = 0; repeat < 3; repeat++)
            {
                int visited = 0;
                foreach (var outer in map)
                {
                    foreach (var inner in plain)
                    {
                        if (inner.Key.AsInt32() != 0) throw new Exception("nested");
                        break;
                    }
                    if (outer.Key != visited++) throw new Exception("order");
                    if (visited == 5) break;
                }
                if (visited != 5) throw new Exception("early exit");
            }
            var original = map.GetEnumerator();
            var copied = original;
            original.Dispose();
            using var it = map.GetEnumerator();
            if (copied.MoveNext()) throw new Exception("recycled snapshot");
            copied.Dispose();
            using var nestedMap = map.GetEnumerator();
            if (!nestedMap.MoveNext() || nestedMap.Current.Key != 0) throw new Exception("nested snapshot");
            using var boxedMap = ((IEnumerable<KeyValuePair<int, int>>)map).GetEnumerator();
            if (!boxedMap.MoveNext() || boxedMap.Current.Key != 0) throw new Exception("interface snapshot");
            if (!it.MoveNext()) throw new Exception("first");
            map.Remove(1);
            map[2] = 999;
            if (!it.MoveNext() || it.Current.Key != 2 || it.Current.Value != 999) throw new Exception("mutation");
#endif
            GD.Print("NATIVE_BINDINGS_OK");
            Quit();
        }
        catch (Exception e) { GD.PrintErr(e); Quit(1); }
    }
}
