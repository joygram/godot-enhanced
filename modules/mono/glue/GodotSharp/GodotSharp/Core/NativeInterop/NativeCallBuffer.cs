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
