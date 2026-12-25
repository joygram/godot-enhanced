using System;
using System.Diagnostics;
using Godot;

public partial class FrameSignalProbe : SceneTree
{
    public override async void _Initialize()
    {
        try
        {
            var node = new FrameReceiver();
            Root.AddChild(node);
            for (int i = 0; i < 5 && (node.Idle == 0 || node.Physics == 0); i++)
            {
                await ToSignal(this, SignalName.PhysicsFrame);
                await ToSignal(this, SignalName.ProcessFrame);
            }
            if (node.Idle == 0 || node.Physics == 0) throw new Exception("Missing frame callback");
            node.SetProcess(false);
            node.SetPhysicsProcess(false);
            int idle = node.Idle, physics = node.Physics;
            await ToSignal(this, SignalName.PhysicsFrame);
            await ToSignal(this, SignalName.ProcessFrame);
            if (node.Idle != idle || node.Physics != physics) throw new Exception("Disabled processing");

            var signal = FrameReceiver.SignalName.Pulse;
            int received = 0;
            void Receive(int n) => received += n;
            node.Pulse += Receive;
            var callback = Callable.From<int>(Receive);
            for (int pass = -1; pass < 3; pass++)
            {
                received = 0;
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                for (int i = 0; i < 10000; i++)
                {
                    node.EmitSignal(signal, 1);
                    using var result = callback.Call(2);
                }
                double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
                if (received != 30000) throw new Exception("Lost or duplicate callback");
                if (pass >= 0) GD.Print($"BIND dispatch 10000 {ms:F4} {bytes}");
            }
            node.Pulse -= Receive;
            var pending = new SignalAwaiter[512];
            for (int pass = -1; pass < 3; pass++)
            {
                long start = Stopwatch.GetTimestamp();
                for (int i = 0; i < pending.Length; i++) pending[i] = node.ToSignal(node, signal);
                node.EmitSignal(signal, 42);
                double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                foreach (var a in pending)
                    if (!a.IsCompleted || a.GetResult()[0].AsInt32() != 42) throw new Exception("Missing waiter");
                if (pass >= 0) GD.Print($"BIND waiters 512 {ms:F4}");
            }
            if (received != 30000) throw new Exception("Disconnected callback");
            node.Free();
            GD.Print("FRAME_SIGNALS_OK");
            Quit();
        }
        catch (Exception e) { GD.PrintErr(e); Quit(1); }
    }
}
