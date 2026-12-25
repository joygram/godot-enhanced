using System;
using System.Diagnostics;
using Godot;

public partial class FrameSignalProbe : SceneTree
{
#if !GE_BASELINE
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private WeakReference ReleaseSender()
    {
        var source = new FrameReceiver();
        var wait = ToSignal(source, FrameReceiver.SignalName.Pulse);
        if (wait.IsCompleted) throw new Exception("Premature completion");
        source.Free();
        return new WeakReference(wait);
    }

    private static void CheckFanout(FrameReceiver node, bool capture)
    {
        var pending = new SignalAwaiter[512];
        var signal = FrameReceiver.SignalName.Pulse;
        for (int pass = -1; pass < 3; pass++)
        {
            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < pending.Length; i++)
                pending[i] = capture ? node.ToSignal(node, signal) : node.ToSignalWithoutArgs(node, signal);
            long connected = GC.GetAllocatedBytesForCurrentThread();
            node.EmitSignal(signal, 42);
            long completed = GC.GetAllocatedBytesForCurrentThread();
            foreach (var a in pending)
            {
                var args = a.GetResult();
                if (!a.IsCompleted || args.Length != (capture ? 1 : 0) || (capture && args[0].AsInt32() != 42))
                    throw new Exception("Incorrect payload");
            }
            if (pass >= 0) GD.Print($"FANOUT {capture} {connected-start} {completed-connected}");
        }
    }

#endif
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
            var nodes = new FrameReceiver[2048];
            FrameReceiver.Last = nodes.Length - 1;
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i] = new FrameReceiver { Index = i };
                Root.AddChild(nodes[i]);
            }
            while (nodes[^1].Idle < 20 || nodes[^1].Physics < 20)
                await ToSignal(this, SignalName.ProcessFrame);
            foreach (var item in nodes)
                if (item.Idle != nodes[0].Idle || item.Physics != nodes[0].Physics)
                    throw new Exception("Uneven processing");
            foreach (var item in nodes) item.Free();
            for (int i = 5; i <= 20; i++)
            {
                var a = FrameReceiver.IdleSamples[i];
                var b = FrameReceiver.PhysicsSamples[i];
                if (a.ticks <= 0 || b.ticks <= 0) throw new Exception("Missing timing");
                GD.Print($"LOOP {nodes.Length} {a.ticks} {a.bytes} {b.ticks} {b.bytes} {Stopwatch.Frequency}");
            }
#if !GE_BASELINE
            CheckFanout(node, true);
            CheckFanout(node, false);
            var first = node.ToSignalWithoutArgs(node, signal);
            int nested = 0;
            first.OnCompleted(() => { nested++; node.EmitSignal(signal, 7); });
            node.EmitSignal(signal, 8);
            if (nested != 1) throw new Exception("One-shot reentry");
            var abandoned = ReleaseSender();
            for (int i = 0; i < 5 && abandoned.IsAlive; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            if (abandoned.IsAlive) throw new Exception("Sender retained waiter");
            foreach (bool physicsMode in new[] { false, true })
            {
                var removing = new RemovingReceiver { PhysicsMode = physicsMode };
                Root.AddChild(removing);
                removing.SetProcessInternal(!physicsMode);
                removing.SetPhysicsProcessInternal(physicsMode);
                for (int i = 0; i < 4 && removing.IsInsideTree(); i++)
                    await ToSignal(this, physicsMode ? SignalName.PhysicsFrame : SignalName.ProcessFrame);
                if (removing.IsInsideTree() || removing.LateCalls != 0 || removing.Replacement == null)
                    throw new Exception("Removed node received callback");
                removing.Replacement.Free();
                removing.Free();
            }

#endif
            node.Free();
            GD.Print("FRAME_SIGNALS_OK");
            Quit();
        }
        catch (Exception e) { GD.PrintErr(e); Quit(1); }
    }
}
