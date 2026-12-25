using Godot;
using System;
using System.Reflection;
using System.Reflection.Emit;
using GArray = Godot.Collections.Array;

public partial class ObjectFilterProbe : SceneTree
{
    // Desktop test only. Call the internal ref-struct ABI without exposing it to games.
    private static Func<StringName, GArray, GArray> Filter(bool native)
    {
        const BindingFlags methods = BindingFlags.Static | BindingFlags.NonPublic;
        var funcs = typeof(GArray).Assembly.GetType("Godot.NativeInterop.NativeFuncs", true);
        var filter = funcs.GetMethod("godotsharp_array_filter_godot_objects_by_" +
            (native ? "native" : "non_native"), methods);
        var method = new DynamicMethod("Filter", typeof(GArray), new[] { typeof(StringName), typeof(GArray) }, true);
        var il = method.GetILGenerator();
        var output = il.DeclareLocal(filter.GetParameters()[^1].ParameterType.GetElementType());
        void LoadRef(Type type, OpCode arg)
        {
            var field = type.GetField("NativeValue", BindingFlags.Instance | BindingFlags.NonPublic);
            il.Emit(arg);
            il.Emit(OpCodes.Ldflda, field);
            il.Emit(OpCodes.Call, field.FieldType.GetProperty("DangerousSelfRef").GetMethod);
        }
        if (native)
            LoadRef(typeof(StringName), OpCodes.Ldarg_0);
        LoadRef(typeof(GArray), OpCodes.Ldarg_1);
        il.Emit(OpCodes.Ldloca, output);
        il.Emit(OpCodes.Call, filter);
        il.Emit(OpCodes.Ldloc, output);
        il.Emit(OpCodes.Call, typeof(GArray).GetMethod("CreateTakingOwnershipOfDisposableValue", methods));
        il.Emit(OpCodes.Ret);
        return method.CreateDelegate<Func<StringName, GArray, GArray>>();
    }

    public override void _Initialize()
    {
        using var first = new RefCounted();
        using var last = new BindingTarget();
        using var name = new StringName("RefCounted");
        var dead = new Node();
        using var input = new GArray { default, 42, dead, first, last };
        dead.Free();
        using var native = Filter(true)(name, input);
        using var managed = Filter(false)(name, input);
        if (native.Count != 2 || native[0].AsGodotObject() != first || native[1].AsGodotObject() != last ||
            managed.Count != 1 || managed[0].AsGodotObject() != last)
            throw new Exception("Object filter identity or order");
        GD.Print("OBJECT_FILTER_OK");
        Quit();
    }
}
