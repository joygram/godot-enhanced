using Godot;
using System;
public partial class FrameTest : Node
{
    public override void _Ready()
    {
        if (Type.GetType("Mono.RuntimeStructs") == null && Type.GetType("Mono.Runtime") == null)
            throw new Exception("Expected Mono");
        MatrixChecks.Run();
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
            GD.Print("MONO_WEB_FRAME_OK");
        }
    }
}
