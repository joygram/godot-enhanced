using System;
using Godot;
using RS = Godot.RenderingServer;

public partial class RenderingProbe : SceneTree
{
    private int _before, _after;

    public override async void _Initialize()
    {
        try
        {
            await ToSignal(this, SignalName.ProcessFrame);
            var driver = RS.GetCurrentRenderingDriverName();
            var device = RS.GetRenderingDevice();
            GD.Print($"GPU {driver} {RS.GetCurrentRenderingMethod()} {RS.GetVideoAdapterName()}");
            if (driver == "vulkan" && (device == null || string.IsNullOrEmpty(device.GetDeviceName())))
                throw new Exception("Vulkan rendering device unavailable");
            var rect = new ColorRect { Position = Vector2.Zero, Size = new Vector2(4096, 4096) };
            Root.AddChild(rect);
            ulong pre = 0, post = 0;
            void Before() { pre = Time.GetTicksUsec(); _before++; }
            void After() { post = Time.GetTicksUsec(); _after++; }
            RS.FramePreDraw += Before;
            RS.FramePostDraw += After;
            try
            {
                // Measure without readback or per-frame printing. The post-draw
                // signal brackets server work, not physical scan-out.
                var samples = new (ulong prepare, ulong draw, ulong gap)[60];
                await ToSignal(this, SignalName.ProcessFrame);
                for (int i = -10; i < samples.Length; i++)
                {
                    var start = Time.GetTicksUsec();
                    rect.Color = (i & 1) == 0 ? Colors.Red : Colors.Green;
                    await ToSignal(this, SignalName.ProcessFrame);
                    var next = Time.GetTicksUsec();
                    if (start > pre || pre > post || post > next) throw new Exception("Missing draw phase");
                    if (i >= 0) samples[i] = (pre - start, post - pre, next - post);
                }
                foreach (var sample in samples)
                    GD.Print($"DRAW {driver} {sample.prepare} {sample.draw} {sample.gap}");
                for (int i = 0; i < 8; i++)
                {
                    await ToSignal(this, SignalName.ProcessFrame);
                    rect.Color = (i & 1) == 0 ? Colors.Red : Colors.Green;
                    int previous = _after;
                    await ToSignalWithoutArgs(RS.Singleton, RS.SignalName.FramePostDraw);
                    if (_before != _after || _after != previous + 1) throw new Exception("Unpaired draw callbacks");
                    using var image = Root.GetTexture().GetImage();
                    if (image == null || image.IsEmpty()) throw new Exception("Empty frame");
                    var color = image.GetPixel(image.GetWidth() / 2, image.GetHeight() / 2);
                    if (Math.Abs(color.R - rect.Color.R) + Math.Abs(color.G - rect.Color.G) + color.B > 0.1f) throw new Exception($"Stale frame {i} {color}");
                }
            }
            finally
            {
                RS.FramePreDraw -= Before;
                RS.FramePostDraw -= After;
                rect.QueueFree();
            }
            int count = _after;
            await ToSignalWithoutArgs(RS.Singleton, RS.SignalName.FramePostDraw);
            if (_before != count || _after != count) throw new Exception("Callback after disconnect");
            GD.Print($"RENDER_OK {driver} 8");
            Quit();
        }
        catch (Exception e) { GD.PrintErr(e); Quit(1); }
    }
}
