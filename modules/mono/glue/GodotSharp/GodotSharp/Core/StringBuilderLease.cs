using System;
using System.Text;

#nullable enable

namespace Godot;

// One small buffer per thread. Detach before user code can reenter via ToString().
internal readonly ref struct StringBuilderLease
{
    [ThreadStatic] private static StringBuilder? _spare;
    internal StringBuilder Builder { get; }

    public StringBuilderLease()
    {
        Builder = _spare ?? new StringBuilder();
        _spare = null;
    }

    public void Dispose()
    {
        if (Builder.Capacity <= 512 && _spare == null)
            _spare = Builder.Clear();
    }
}
