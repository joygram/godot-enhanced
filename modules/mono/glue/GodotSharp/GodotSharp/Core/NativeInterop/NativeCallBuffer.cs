using System;
using System.Buffers;
using System.Runtime.CompilerServices;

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
    // A copied native Variant does not root its managed owner. Passing the
    // original span to a non-inlined call keeps it live through reentrant GC.
    internal readonly ref struct Owners
    {
        private readonly ReadOnlySpan<Variant> _arguments;

        internal Owners(ReadOnlySpan<Variant> arguments) => _arguments = arguments;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Dispose()
        {
            if (!_arguments.IsEmpty)
                GC.KeepAlive(_arguments[0].NativeOwner);
        }
    }

    internal const int StackWords = 64;

    internal static unsafe int WordCount(int values, int pointers)
    {
        int bytes = checked(values * sizeof(godot_variant.movable) + pointers * sizeof(IntPtr));
        return Math.Max(1, checked(bytes + sizeof(long) - 1) / sizeof(long));
    }
}
