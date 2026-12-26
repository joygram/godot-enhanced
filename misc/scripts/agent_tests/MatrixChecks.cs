using System;
using Godot;

internal static class MatrixChecks
{
    internal static void Run()
    {
        var t2 = new Transform2D(new Vector2(2, 1), new Vector2(-1, 3), new Vector2(7, -2));
        var t3 = new Transform3D(new Basis(new Vector3(1, 2, 3), new Vector3(4, 5, 6),
            new Vector3(7, 8, 10)), new Vector3(1, 8, 4));
        var projection = new Projection(t3);
        var a = new[] { Vector2.Zero, Vector2.One, new Vector2(-5, 2) };
        var b = new[] { Vector3.Zero, Vector3.One, new Vector3(2, 3, -4) };
        var c = new[] { Vector4.Zero, Vector4.One, new Vector4(-5, 2, 3, 4) };
        foreach (bool inv in new[] { false, true })
        {
            var u = inv ? a * t2 : t2 * a;
            var v = inv ? b * t3 : t3 * b;
            var w = (Vector4[])c.Clone();
            var basis = (Vector3[])b.Clone();
            projection.TransformBatch(w, w, inv);
            t3.Basis.TransformBatch(basis, basis, inv);
            for (int i = 0; i < a.Length; i++)
                if (u[i] != (inv ? a[i] * t2 : t2 * a[i]) || v[i] != (inv ? b[i] * t3 : t3 * b[i]) ||
                    w[i] != (inv ? c[i] * projection : projection * c[i]) ||
                    basis[i] != (inv ? b[i] * t3.Basis : t3.Basis * b[i]))
                    throw new Exception("Native batch transform mismatch");
        }
        // Verify every row and column, including translation, skew and non-affine W.
        var rhs2 = new Transform2D(new Vector2(-3, 7), new Vector2(4, 2), new Vector2(1, 8));
        var composed2 = t2 * rhs2;
        foreach (var point in a)
            if (composed2 * point != t2 * (rhs2 * point))
                throw new Exception("2D composition order");
        var lhs4 = new Projection(new Vector4(1, 2, 3, 4), new Vector4(-1, 3, 5, 4),
            new Vector4(3, 2, 1, -1), new Vector4(1, -2, 4, 2));
        var rhs4 = new Projection(lhs4.W, lhs4.Z, lhs4.X, lhs4.Y);
        var composed4 = lhs4 * rhs4;
        for (int col = 0; col < 4; ++col)
        {
            for (int row = 0; row < 4; ++row)
            {
                float expected = 0;
                for (int k = 0; k < 4; ++k)
                    expected += (float)(lhs4[k][row] * rhs4[col][k]);
                if (composed4[col][row] != expected || (lhs4 * rhs4[col])[row] != expected)
                    throw new Exception("Projection component mismatch");
            }
        }
        t2.TransformBatch(default, default);
        try { t2.TransformBatch(a, a.AsSpan(1)); throw new Exception("Short destination"); }
        catch (ArgumentException) { }
        try { t2.TransformBatch(a.AsSpan(0, 2), a.AsSpan(1)); throw new Exception("Partial overlap"); }
        catch (ArgumentException) { }
        if (!Basis.Identity.IsOrthonormal() || t3.Basis.IsConformal() || !Transform2D.Identity.IsConformal()
            || !Transform2D.Identity.LookingAt(Vector2.Down).X.IsEqualApprox(Vector2.Down))
            throw new Exception("Basis checks");
    }
}
