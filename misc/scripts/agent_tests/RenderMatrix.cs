using System;
using Godot;
using RS = Godot.RenderingServer;

public partial class RenderMatrix : SceneTree
{
    private ulong _pre, _post;
    private void Before() => _pre = Time.GetTicksUsec();
    private void After() => _post = Time.GetTicksUsec();

    public override async void _Initialize()
    {
        try
        {
            await ToSignal(this, SignalName.ProcessFrame);
            var viewport = Root.GetViewportRid();
            RS.ViewportSetMeasureRenderTime(viewport, true);
            RS.FramePreDraw += Before;
            RS.FramePostDraw += After;
            GD.Print($"DRIVER {RS.GetCurrentRenderingDriverName()} {(int)DisplayServer.WindowGetVsyncMode()} {DisplayServer.ScreenGetRefreshRate()} {Engine.MaxFps} {RS.GetVideoAdapterName()}");
            foreach (var key in OS.GetCmdlineUserArgs())
            {
                var world = GD.Load<PackedScene>($"res://{key}.tscn").Instantiate();
                Root.AddChild(world);
                var canvas = world as Node2D;
                var spatial = world as Node3D;
                var samples = new (ulong prepare, ulong draw, ulong gap, double cpu, double gpu, ulong calls)[60];
                await ToSignal(this, SignalName.ProcessFrame);
                for (int i = -20; i < samples.Length; i++)
                {
                    var start = Time.GetTicksUsec();
                    if (canvas != null) canvas.Rotation = i * 0.001f;
                    else spatial.Rotation = new Vector3(0, i * 0.001f, 0);
                    await ToSignal(this, SignalName.ProcessFrame);
                    var next = Time.GetTicksUsec();
                    if (start > _pre || _pre > _post || _post > next) throw new Exception("draw phase");
                    if (i >= 0) samples[i] = (_pre - start, _post - _pre, next - _post,
                        RS.ViewportGetMeasuredRenderTimeCpu(viewport), RS.ViewportGetMeasuredRenderTimeGpu(viewport),
                        RS.GetRenderingInfo(RS.RenderingInfo.TotalDrawCallsInFrame));
                }
                using var image = Root.GetTexture().GetImage();
                var center = image.GetPixel(image.GetWidth() / 2, image.GetHeight() / 2);
                if (Math.Abs(center.R - center.B) < 0.05f) throw new Exception($"Missing {key} center {center}");
                foreach (var x in samples)
                    GD.Print(FormattableString.Invariant($"SAMPLE {key} {x.prepare} {x.draw} {x.gap} {x.cpu} {x.gpu} {x.calls}"));
                world.Free();
            }
            RS.FramePreDraw -= Before;
            RS.FramePostDraw -= After;
            GD.Print("MATRIX_RENDER_OK");
            Quit();
        }
        catch (Exception e) { GD.PrintErr(e); Quit(1); }
    }
}
