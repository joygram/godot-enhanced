using Godot;

public partial class RemovingReceiver : Node
{
    public bool PhysicsMode;
    public int LateCalls;
    public FrameReceiver Replacement;

    public override void _Notification(int what)
    {
        if (what != (PhysicsMode ? NotificationInternalPhysicsProcess : NotificationInternalProcess)) return;
        var parent = GetParent();
        parent.RemoveChild(this);
        Replacement = new FrameReceiver();
        parent.AddChild(Replacement);
    }

    public override void _Process(double delta) { if (!IsInsideTree()) LateCalls++; }
    public override void _PhysicsProcess(double delta) { if (!IsInsideTree()) LateCalls++; }
}
