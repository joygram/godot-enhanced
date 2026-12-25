using Godot;

public partial class FrameReceiver : Node
{
    [Signal] public delegate void PulseEventHandler(int n);
    public int Index = -1;
    public static int Last;
    public static long IdleStart, PhysicsStart, IdleBytes, PhysicsBytes;
    public static readonly (long ticks, long bytes)[] IdleSamples = new (long, long)[32];
    public static readonly (long ticks, long bytes)[] PhysicsSamples = new (long, long)[32];
    public int Idle;
    public int Physics;
    public override void _Process(double delta)
    {
        if (delta >= 0) Idle++;
        if (Index == 0)
        {
            IdleBytes = System.GC.GetAllocatedBytesForCurrentThread();
            IdleStart = System.Diagnostics.Stopwatch.GetTimestamp();
        }
        if (Index == Last && Idle < IdleSamples.Length)
            IdleSamples[Idle] = (System.Diagnostics.Stopwatch.GetTimestamp() - IdleStart,
                System.GC.GetAllocatedBytesForCurrentThread() - IdleBytes);
    }
    public override void _PhysicsProcess(double delta)
    {
        if (delta > 0) Physics++;
        if (Index == 0)
        {
            PhysicsBytes = System.GC.GetAllocatedBytesForCurrentThread();
            PhysicsStart = System.Diagnostics.Stopwatch.GetTimestamp();
        }
        if (Index == Last && Physics < PhysicsSamples.Length)
            PhysicsSamples[Physics] = (System.Diagnostics.Stopwatch.GetTimestamp() - PhysicsStart,
                System.GC.GetAllocatedBytesForCurrentThread() - PhysicsBytes);
    }
}
