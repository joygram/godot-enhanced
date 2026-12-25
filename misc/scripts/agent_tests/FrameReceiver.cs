using Godot;

public partial class FrameReceiver : Node
{
    [Signal] public delegate void PulseEventHandler(int n);
    public int Idle;
    public int Physics;
    public override void _Process(double delta) { if (delta >= 0) Idle++; }
    public override void _PhysicsProcess(double delta) { if (delta > 0) Physics++; }
}
