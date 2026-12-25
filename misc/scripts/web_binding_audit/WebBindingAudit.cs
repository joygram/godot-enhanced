using System;
using System.IO;
using System.Reflection;
using Godot;

public static class WebBindingAudit
{
    public static void Run()
    {
        var lookup = typeof(GodotObject).GetMethod("ClassDB_get_method_with_compatibility",
            BindingFlags.NonPublic | BindingFlags.Static)!
            .CreateDelegate<Func<StringName, StringName, ulong, IntPtr>>();
        using var input = new StreamReader(typeof(WebBindingAudit).Assembly.GetManifestResourceStream("bindings.tsv")!);
        int resolved = 0, absent = 0, missing = 0, incompatible = 0;
        string lastAbsent = "";
        while (input.ReadLine() is string line)
        {
            var parts = line.Split('\t');
            using var type = new StringName(parts[0]);
            using var method = new StringName(parts[1]);
            if (!ClassDB.ClassExists(type))
            {
                if (lastAbsent != parts[0])
                    GD.Print("BIND class " + parts[0]);
                lastAbsent = parts[0];
                absent++;
            }
            else if (lookup(type, method, ulong.Parse(parts[2])) != IntPtr.Zero)
                resolved++;
            else if (!ClassDB.ClassHasMethod(type, method))
            {
                GD.Print("BIND method " + line);
                missing++;
            }
            else
            {
                GD.Print("BIND signature " + line);
                incompatible++;
            }
        }
        GD.Print($"BIND totals {resolved} {absent} {missing} {incompatible}");
        CheckValues();
    }

    private static void CheckValues()
    {
        static void Check(bool valid, string name)
        {
            if (!valid)
                throw new InvalidOperationException("Binding mismatch: " + name);
        }

        var parent = new Node2D();
        try
        {
            var child = new Node2D { Name = "GE_한글" };
            parent.AddChild(child);
            Check(parent.GetChildCount() == 1 && parent.GetChild(0) == child, "object");
            Check(child.Name.ToString() == "GE_한글", "StringName");
            Check(parent.GetPathTo(child).ToString() == "GE_한글", "NodePath");
            child.Position = new Vector2(-13.25f, 72.5f);
            Check(child.Position == new Vector2(-13.25f, 72.5f), "Vector2");
            var transform = new Transform2D(new Vector2(2, 1), new Vector2(0, 3), new Vector2(17, -12));
            child.Transform = transform;
            Check(child.Transform.IsEqualApprox(transform), "Transform2D");
            child.Modulate = new Color(0.25f, 0.75f, 0.5f, 1);
            Check(child.Modulate == new Color(0.25f, 0.75f, 0.5f, 1), "Color");
            Check(child.GetCanvasItem().IsValid && child.GetCanvasItem() != parent.GetCanvasItem(), "RID");
            child.SetMeta("number", 9007199254740993L);
            Check(child.GetMeta("number").AsInt64() == 9007199254740993L, "Variant int64");
            bool signal = false;
            child.ChildOrderChanged += () => signal = true;
            child.AddChild(new Node());
            Check(signal, "signal");
            Check(RenderingServer.RenderLoopEnabled, "RenderingServer");
            GD.Print("BIND values OK");
        }
        finally
        {
            parent.Free();
        }
    }
}
