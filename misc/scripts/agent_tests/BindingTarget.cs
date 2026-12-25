using Godot;

public partial class BindingTarget : RefCounted
{
    [Export] public int Number { get; set; } = 7;
    public BindingTarget() { }
    public BindingTarget(int number) { Number = number; }

    public static int StaticAdd(int left, int right) => left + right;
    public int Sum(int a, int b, int c, int d, int e, int f, int g, int h, int i, int j, int k, int l)
        => a + b + c + d + e + f + g + h + i + j + k + l;
}
