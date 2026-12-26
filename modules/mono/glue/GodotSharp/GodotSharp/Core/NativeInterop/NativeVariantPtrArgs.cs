using System.Runtime.CompilerServices;

namespace Godot.NativeInterop
{
    // Our source generators will add trampolines methods that access variant arguments.
    // This struct makes that possible without having to enable `AllowUnsafeBlocks` in game projects.

    public unsafe ref struct NativeVariantPtrArgs
    {
        private godot_variant** _args;
        private godot_variant* _packed;
        private int _argc;

        internal NativeVariantPtrArgs(godot_variant** args, int argc)
        {
            _args = args;
            _packed = null;
            _argc = argc;
        }

        // Synchronous managed calls already have contiguous borrowed values.
        internal NativeVariantPtrArgs(godot_variant* packed, int argc)
        {
            _args = null;
            _packed = packed;
            _argc = argc;
        }

        /// <summary>
        /// Returns the number of arguments.
        /// </summary>
        public int Count
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _argc;
        }

        public ref godot_variant this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if ((uint)index >= (uint)_argc)
                    throw new System.IndexOutOfRangeException();
                if (_args != null)
                    return ref *_args[index];
                return ref _packed[index];
            }
        }
    }
}
