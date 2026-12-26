using System;
using Godot;

public partial class NativeMathProbe : SceneTree
{
    public override void _Initialize()
    {
        // Only ordinary C# methods here. Check the generated caches before any explicit ptrcall.
        if (Vector2.One.LengthSquared() != 2 || Vector2I.One.LengthSquared() != 2 ||
            Vector3.One.Dot(Vector3.One) != 3 || Vector3I.One.LengthSquared() != 3 ||
            Vector4.One.Dot(Vector4.One) != 4 || Vector4I.One.LengthSquared() != 4 ||
            Transform2D.Identity.Determinant() != 1 || !Transform3D.Identity.IsFinite() ||
            Basis.Identity.Determinant() != 1 || Quaternion.Identity.LengthSquared() != 1 ||
            Projection.Identity.Determinant() != 1 || new Plane(Vector3.Up, 0).DistanceTo(Vector3.Up) != 1 ||
            new Rect2(0, 0, 2, 2).GetCenter() != Vector2.One ||
            new Rect2I(0, 0, 2, 2).GetCenter() != Vector2I.One ||
            new Aabb(Vector3.Zero, Vector3.One * 2).GetCenter() != Vector3.One ||
            new Color(1, 0, 0).ToRgba32() != 0xff0000ffu)
            throw new Exception("Scalar math results");
        foreach (string methodName in new[] {
            "Vector2LengthSquared", "Vector2ILengthSquared", "Vector3Dot", "Vector3ILengthSquared",
            "Vector4Dot", "Vector4ILengthSquared", "Transform2DDeterminant", "Transform3DIsFinite",
            "BasisDeterminant", "QuaternionLengthSquared", "ProjectionDeterminant", "PlaneDistanceTo",
            "Rect2GetCenter", "Rect2IGetCenter", "AabbGetCenter", "ColorToRgba32" })
        {
            var cache = typeof(NativeMath).GetField("_" + methodName,
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (cache == null || (IntPtr)cache.GetValue(null) != IntPtr.Zero)
                throw new Exception($"Unexpected scalar native dispatch {methodName}");
        }
        if (new Vector2(0.5f, 2.5f).Round() != new Vector2(0, 2))
            throw new Exception("Midpoint rounding changed");
        try { Vector3.One.Clamp(2, 1); throw new Exception("Invalid bounds accepted"); }
        catch (ArgumentException) { }
        GD.Print("SCALAR_MATH_OK");
        var resolve = typeof(NativeMath).GetMethod("Resolve",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        foreach (var (type, method, hash) in MathManifest.Methods)
        {
            object[] args = { IntPtr.Zero, type, method, hash };
            if ((IntPtr)resolve.Invoke(null, args) == IntPtr.Zero)
                throw new Exception($"Unresolved native method {type} {method}");
        }
        GD.Print($"NATIVE_MATH_RESOLVED {MathManifest.Methods.Length}");
        if (NativeMath.Vector3Dot(Vector3.One, Vector3.One) != 3 ||
            NativeMath.Vector3Cross(Vector3.Right, Vector3.Up) != Vector3.Back ||
            NativeMath.Vector2ILengthSquared(new Vector2I(3, 4)) != 25 ||
            NativeMath.Vector2LengthSquared(new Vector2(6, 8)) != 100 ||
            NativeMath.ColorToHtml(NativeMath.ColorHtml("ff0000"), false) != "ff0000" ||
            !NativeMath.ColorHtmlIsValid("00ff00") || !NativeMath.BasisIsOrthonormal(Basis.Identity))
            throw new Exception("Built-in ptrcall");
        using var hit = NativeMath.PlaneIntersectsRay(new Plane(Vector3.Up, 0), Vector3.Up, Vector3.Down);
        if (hit.VariantType != Variant.Type.Vector3 || hit.AsVector3() != Vector3.Zero)
            throw new Exception("Variant ptrcall result");
        MatrixChecks.Run();
        using var owner = new RefCounted();
        using var name = new StringName("batch_ready");
        owner.AddUserSignal("batch_ready");
        var signal = new Signal(owner, name);
        int calls = 0;
        var handler = Callable.From(() => calls++);
        if (!default(Signal).IsNull || default(Signal).Emit() != Error.InvalidData ||
            signal.Connect(handler, GodotObject.ConnectFlags.OneShot) != Error.Ok ||
            !signal.IsConnected(handler) || signal.GetObjectId() != owner.GetInstanceId())
            throw new Exception("Signal connect");
        using var list = (Godot.Collections.Array)signal.GetConnections();
        if (list.Count != 1 || signal.Emit() != Error.Ok || calls != 1 || signal.HasConnections())
            throw new Exception("Signal emission");
        signal.Connect(handler);
        signal.Disconnect(handler);
        if (signal.HasConnections())
            throw new Exception("Signal disconnect");
        GD.Print("NATIVE_MATH_SIGNAL_OK");
        Quit();
    }
}
