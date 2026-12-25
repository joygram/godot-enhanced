using System;
using System.Buffers;

#nullable enable

namespace Godot.NativeInterop;

// Scratch storage only. Arguments are borrowed and must never be disposed by the pool.
// Each reentrant call gets its own lease, returned after the fixed block even on failure.
internal readonly ref struct NativeCallBuffer<T>
{
    private readonly T[]? _array;
    private readonly int _count;

    public NativeCallBuffer(int count, int stackLimit)
    {
        _count = count;
        _array = count > stackLimit ? ArrayPool<T>.Shared.Rent(count) : null;
    }

    public Span<T> Span => _array == null ? default : _array.AsSpan(0, _count);

    public void Dispose()
    {
        if (_array != null)
        {
            Span.Clear();
            ArrayPool<T>.Shared.Return(_array);
        }
    }
}

// Keep the Variant block and its pointer table in one aligned lease. Neither part
// owns the borrowed values. The table follows the last Variant, including on wasm32.
internal static class NativeArgumentBuffer
{
    internal const int StackWords = 64;

    internal static unsafe int WordCount(int values, int pointers)
    {
        int bytes = checked(values * sizeof(godot_variant.movable) + pointers * sizeof(IntPtr));
        return Math.Max(1, checked(bytes + sizeof(long) - 1) / sizeof(long));
    }
}
