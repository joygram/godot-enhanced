using System;
using System.Collections.Generic;
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot.NativeInterop;
using System.Diagnostics;
using System.ComponentModel;

#nullable enable

namespace Godot.Collections
{
    /// <summary>
    /// Wrapper around Godot's Array class, an array of Variant
    /// typed elements allocated in the engine in C++. Useful when
    /// interfacing with the engine. Otherwise prefer .NET collections
    /// such as <see cref="System.Array"/> or <see cref="List{T}"/>.
    /// </summary>
    [DebuggerTypeProxy(typeof(ArrayDebugView<Variant>))]
    [DebuggerDisplay("Count = {Count}")]
#pragma warning disable CA1710 // Identifiers should have correct suffix
    public sealed class Array :
#pragma warning restore CA1710
        IList<Variant>,
        IReadOnlyList<Variant>,
        ICollection,
        IDisposable
    {
        internal godot_array.movable NativeValue;

        private WeakReference<IDisposable>? _registration;

        /// <summary>
        /// Constructs a new empty <see cref="Array"/>.
        /// </summary>
        public Array()
        {
            NativeValue = (godot_array.movable)NativeFuncs.godotsharp_array_new();
            DisposablesTracker.RegisterDisposable(this, ref _registration);
        }

        /// <summary>
        /// Constructs a new <see cref="Array"/> from the given collection's elements.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="collection"/> is <see langword="null"/>.
        /// </exception>
        /// <param name="collection">The collection of elements to construct from.</param>
        /// <returns>A new Godot Array.</returns>
        public Array(IEnumerable<Variant> collection) : this()
        {
            ArgumentNullException.ThrowIfNull(collection);

            AddRange(collection);
        }

        /// <summary>
        /// Constructs a new <see cref="Array"/> from the given objects.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="array"/> is <see langword="null"/>.
        /// </exception>
        /// <param name="array">The objects to put in the new array.</param>
        /// <returns>A new Godot Array.</returns>
        public Array(Variant[] array)
        {
            ArgumentNullException.ThrowIfNull(array);

            NativeValue = (godot_array.movable)NativeFuncs.godotsharp_array_new();
            DisposablesTracker.RegisterDisposable(this, ref _registration);

            AddRange<Variant>(array.AsSpan());
        }

        /// <summary>
        /// Constructs a new <see cref="Array"/> from the given span's elements.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="span"/> is <see langword="null"/>.
        /// </exception>
        /// <returns>A new Godot Array.</returns>
        public Array(scoped ReadOnlySpan<StringName> span)
        {
            NativeValue = (godot_array.movable)NativeFuncs.godotsharp_array_new();
            DisposablesTracker.RegisterDisposable(this, ref _registration);

            AddRange<StringName>(span);
        }

        /// <inheritdoc cref="Array(ReadOnlySpan{StringName})"/>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public Array(scoped Span<StringName> span) : this((ReadOnlySpan<StringName>)span) { }

        /// <summary>
        /// Constructs a new <see cref="Array"/> from the given span's elements.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="span"/> is <see langword="null"/>.
        /// </exception>
        /// <returns>A new Godot Array.</returns>
        public Array(scoped ReadOnlySpan<NodePath> span)
        {
            NativeValue = (godot_array.movable)NativeFuncs.godotsharp_array_new();
            DisposablesTracker.RegisterDisposable(this, ref _registration);

            AddRange<NodePath>(span);
        }

        /// <inheritdoc cref="Array(ReadOnlySpan{NodePath})"/>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public Array(scoped Span<NodePath> span) : this((ReadOnlySpan<NodePath>)span) { }

        /// <summary>
        /// Constructs a new <see cref="Array"/> from the given span's elements.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="span"/> is <see langword="null"/>.
        /// </exception>
        /// <returns>A new Godot Array.</returns>
        public Array(scoped ReadOnlySpan<Rid> span)
        {
            NativeValue = (godot_array.movable)NativeFuncs.godotsharp_array_new();
            DisposablesTracker.RegisterDisposable(this, ref _registration);

            AddRange<Rid>(span);
        }

        /// <inheritdoc cref="Array(ReadOnlySpan{Rid})"/>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public Array(scoped Span<Rid> span) : this((ReadOnlySpan<Rid>)span) { }

        /// <summary>
        /// Constructs a new <see cref="Array"/> from the given ReadOnlySpan's elements.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="span"/> is <see langword="null"/>.
        /// </exception>
        /// <returns>A new Godot Array.</returns>
        public Array(scoped ReadOnlySpan<GodotObject> span)
        {
            NativeValue = (godot_array.movable)NativeFuncs.godotsharp_array_new();
            DisposablesTracker.RegisterDisposable(this, ref _registration);

            AddRange<GodotObject>(span);
        }

        private Array(godot_array nativeValueToOwn)
        {
            NativeValue = (godot_array.movable)(nativeValueToOwn.IsAllocated ?
                nativeValueToOwn :
                NativeFuncs.godotsharp_array_new());
            DisposablesTracker.RegisterDisposable(this, ref _registration);
        }

        // Explicit name to make it very clear
        internal static Array CreateTakingOwnershipOfDisposableValue(godot_array nativeValueToOwn)
            => new Array(nativeValueToOwn);

        ~Array()
        {
            Dispose(false);
        }

        /// <summary>
        /// Disposes of this <see cref="Array"/>.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        public void Dispose(bool disposing)
        {
            if (!DisposablesTracker.TryBeginDispose(ref _registration, out var token))
                return;

            NativeValue.DangerousSelfRef.Dispose();

            DisposablesTracker.UnregisterDisposable(token);
        }

        /// <summary>
        /// Returns a copy of the <see cref="Array"/>.
        /// If <paramref name="deep"/> is <see langword="true"/>, a deep copy if performed:
        /// all nested arrays and dictionaries are duplicated and will not be shared with
        /// the original array. If <see langword="false"/>, a shallow copy is made and
        /// references to the original nested arrays and dictionaries are kept, so that
        /// modifying a sub-array or dictionary in the copy will also impact those
        /// referenced in the source array. Note that any <see cref="GodotObject"/> derived
        /// elements will be shallow copied regardless of the <paramref name="deep"/>
        /// setting.
        /// </summary>
        /// <param name="deep">If <see langword="true"/>, performs a deep copy.</param>
        /// <returns>A new Godot Array.</returns>
        public Array Duplicate(bool deep = false)
        {
            godot_array newArray;
            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_duplicate(ref self, deep.ToGodotBool(), out newArray);
            return CreateTakingOwnershipOfDisposableValue(newArray);
        }

        /// <summary>
        /// Assigns the given value to all elements in the array. This can typically be
        /// used together with <see cref="Resize(int)"/> to create an array with a given
        /// size and initialized elements.
        /// Note: If <paramref name="value"/> is of a reference type (<see cref="GodotObject"/>
        /// derived, <see cref="Array"/> or <see cref="Dictionary"/>, etc.) then the array
        /// is filled with the references to the same object, i.e. no duplicates are
        /// created.
        /// </summary>
        /// <example>
        /// <code>
        /// var array = new Godot.Collections.Array();
        /// array.Resize(10);
        /// array.Fill(0); // Initialize the 10 elements to 0.
        /// </code>
        /// </example>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <param name="value">The value to fill the array with.</param>
        public void Fill(Variant value)
        {
            ThrowIfReadOnly();

            godot_variant variantValue = (godot_variant)value.NativeVar;
            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_fill(ref self, variantValue);
        }

        /// <summary>
        /// Returns the maximum value contained in the array if all elements are of
        /// comparable types. If the elements can't be compared, <see langword="null"/>
        /// is returned.
        /// </summary>
        /// <returns>The maximum value contained in the array.</returns>
        public Variant Max()
        {
            godot_variant resVariant;
            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_max(ref self, out resVariant);
            return Variant.CreateTakingOwnershipOfDisposableValue(resVariant);
        }

        /// <summary>
        /// Returns the minimum value contained in the array if all elements are of
        /// comparable types. If the elements can't be compared, <see langword="null"/>
        /// is returned.
        /// </summary>
        /// <returns>The minimum value contained in the array.</returns>
        public Variant Min()
        {
            godot_variant resVariant;
            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_min(ref self, out resVariant);
            return Variant.CreateTakingOwnershipOfDisposableValue(resVariant);
        }

        /// <summary>
        /// Returns a random value from the target array.
        /// </summary>
        /// <example>
        /// <code>
        /// var array = new Godot.Collections.Array { 1, 2, 3, 4 };
        /// GD.Print(array.PickRandom()); // Prints either of the four numbers.
        /// </code>
        /// </example>
        /// <returns>A random element from the array.</returns>
        public Variant PickRandom()
        {
            godot_variant resVariant;
            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_pick_random(ref self, out resVariant);
            return Variant.CreateTakingOwnershipOfDisposableValue(resVariant);
        }

        /// <summary>
        /// Compares this <see cref="Array"/> against the <paramref name="other"/>
        /// <see cref="Array"/> recursively. Returns <see langword="true"/> if the
        /// sizes and contents of the arrays are equal, <see langword="false"/>
        /// otherwise.
        /// </summary>
        /// <param name="other">The other array to compare against.</param>
        /// <returns>
        /// <see langword="true"/> if the sizes and contents of the arrays are equal,
        /// <see langword="false"/> otherwise.
        /// </returns>
        public bool RecursiveEqual(Array other)
        {
            var self = (godot_array)NativeValue;
            var otherVariant = (godot_array)other.NativeValue;
            return NativeFuncs.godotsharp_array_recursive_equal(ref self, otherVariant).ToBool();
        }

        /// <summary>
        /// Resizes the array to contain a different number of elements. If the array
        /// size is smaller, elements are cleared, if bigger, new elements are
        /// <see langword="null"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <param name="newSize">The new size of the array.</param>
        /// <returns><see cref="Error.Ok"/> if successful, or an error code.</returns>
        public Error Resize(int newSize)
        {
            ThrowIfReadOnly();

            var self = (godot_array)NativeValue;
            return NativeFuncs.godotsharp_array_resize(ref self, newSize);
        }

        /// <summary>
        /// Reverses the order of the elements in the array.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        public void Reverse()
        {
            ThrowIfReadOnly();

            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_reverse(ref self);
        }

        /// <summary>
        /// Shuffles the array such that the items will have a random order.
        /// This method uses the global random number generator common to methods
        /// such as <see cref="GD.Randi"/>. Call <see cref="GD.Randomize"/> to
        /// ensure that a new seed will be used each time if you want
        /// non-reproducible shuffling.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        public void Shuffle()
        {
            ThrowIfReadOnly();

            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_shuffle(ref self);
        }

        /// <summary>
        /// Creates a shallow copy of a range of elements in the source <see cref="Array"/>.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="start"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <param name="start">The zero-based index at which the range starts.</param>
        /// <returns>A new array that contains the elements inside the slice range.</returns>
        public Array Slice(int start)
        {
            if (start < 0 || start > Count)
                throw new ArgumentOutOfRangeException(nameof(start));

            return GetSliceRange(start, Count, step: 1, deep: false);
        }

        /// <summary>
        /// Creates a shallow copy of a range of elements in the source <see cref="Array"/>.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="start"/> is less than 0 or greater than the array's size.
        /// -or-
        /// <paramref name="length"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <param name="start">The zero-based index at which the range starts.</param>
        /// <param name="length">The length of the range.</param>
        /// <returns>A new array that contains the elements inside the slice range.</returns>
        // The Slice method must have this signature to get implicit Range support.
        public Array Slice(int start, int length)
        {
            if (start < 0 || start > Count)
                throw new ArgumentOutOfRangeException(nameof(start));

            if (length < 0 || length > Count)
                throw new ArgumentOutOfRangeException(nameof(start));

            return GetSliceRange(start, start + length, step: 1, deep: false);
        }

        /// <summary>
        /// Returns the slice of the <see cref="Array"/>, from <paramref name="start"/>
        /// (inclusive) to <paramref name="end"/> (exclusive), as a new <see cref="Array"/>.
        /// The absolute value of <paramref name="start"/> and <paramref name="end"/>
        /// will be clamped to the array size.
        /// If either <paramref name="start"/> or <paramref name="end"/> are negative, they
        /// will be relative to the end of the array (i.e. <c>arr.GetSliceRange(0, -2)</c>
        /// is a shorthand for <c>arr.GetSliceRange(0, arr.Count - 2)</c>).
        /// If specified, <paramref name="step"/> is the relative index between source
        /// elements. It can be negative, then <paramref name="start"/> must be higher than
        /// <paramref name="end"/>. For example, <c>[0, 1, 2, 3, 4, 5].GetSliceRange(5, 1, -2)</c>
        /// returns <c>[5, 3]</c>.
        /// If <paramref name="deep"/> is true, each element will be copied by value
        /// rather than by reference.
        /// </summary>
        /// <param name="start">The zero-based index at which the range starts.</param>
        /// <param name="end">The zero-based index at which the range ends.</param>
        /// <param name="step">The relative index between source elements to take.</param>
        /// <param name="deep">If <see langword="true"/>, performs a deep copy.</param>
        /// <returns>A new array that contains the elements inside the slice range.</returns>
        public Array GetSliceRange(int start, int end, int step = 1, bool deep = false)
        {
            godot_array newArray;
            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_slice(ref self, start, end, step, deep.ToGodotBool(), out newArray);
            return CreateTakingOwnershipOfDisposableValue(newArray);
        }

        /// <summary>
        /// Sorts the array.
        /// Note: The sorting algorithm used is not stable. This means that values
        /// considered equal may have their order changed when using <see cref="Sort"/>.
        /// Note: Strings are sorted in alphabetical order (as opposed to natural order).
        /// This may lead to unexpected behavior when sorting an array of strings ending
        /// with a sequence of numbers.
        /// To sort with a custom predicate use
        /// <see cref="Enumerable.OrderBy{TSource, TKey}(IEnumerable{TSource}, Func{TSource, TKey})"/>.
        /// </summary>
        /// <example>
        /// <code>
        /// var strings = new Godot.Collections.Array { "string1", "string2", "string10", "string11" };
        /// strings.Sort();
        /// GD.Print(strings); // Prints [string1, string10, string11, string2]
        /// </code>
        /// </example>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        public void Sort()
        {
            ThrowIfReadOnly();

            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_sort(ref self);
        }

        /// <summary>
        /// Concatenates two <see cref="Array"/>s together, with the <paramref name="right"/>
        /// being added to the end of the <see cref="Array"/> specified in <paramref name="left"/>.
        /// For example, <c>[1, 2] + [3, 4]</c> results in <c>[1, 2, 3, 4]</c>.
        /// </summary>
        /// <param name="left">The first array.</param>
        /// <param name="right">The second array.</param>
        /// <returns>A new Godot Array with the contents of both arrays.</returns>
        public static Array operator +(Array left, Array right)
        {
            if (left == null)
            {
                if (right == null)
                    return new Array();

                return right.Duplicate(deep: false);
            }

            if (right == null)
                return left.Duplicate(deep: false);

            NativeFuncs.godotsharp_array_concat((godot_array)left.NativeValue,
                (godot_array)right.NativeValue, out godot_array result);
            GC.KeepAlive(left);
            GC.KeepAlive(right);
            return CreateTakingOwnershipOfDisposableValue(result);
        }

        /// <summary>
        /// Returns the item at the given <paramref name="index"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The property is assigned and the array is read-only.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <value>The <see cref="Variant"/> item at the given <paramref name="index"/>.</value>
        public unsafe Variant this[int index]
        {
            get
            {
                GetVariantBorrowElementAt(index, out godot_variant borrowElem);
                return Variant.CreateCopyingBorrowed(borrowElem);
            }
            set
            {
                ThrowIfReadOnly();

                if (index < 0 || index >= Count)
                    throw new ArgumentOutOfRangeException(nameof(index));

                // Prepare the replacement before releasing the old value, including self-assignment.
                var replacement = value.CopyNativeVariant();
                var self = (godot_array)NativeValue;
                godot_variant* slot = NativeFuncs.godotsharp_array_ptrw(ref self) + index;
                var previous = *slot;
                *slot = replacement;
                previous.Dispose();
                GC.KeepAlive(this);
            }
        }

        /// <summary>
        /// Adds an item to the end of this <see cref="Array"/>.
        /// This is the same as <c>append</c> or <c>push_back</c> in GDScript.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <param name="item">The <see cref="Variant"/> item to add.</param>
        public void Add(Variant item)
        {
            ThrowIfReadOnly();

            godot_variant variantValue = (godot_variant)item.NativeVar;
            var self = (godot_array)NativeValue;
            _ = NativeFuncs.godotsharp_array_add(ref self, variantValue);
        }

        /// <summary>
        /// Adds the elements of the specified collection to the end of this <see cref="Array"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="collection"/> is <see langword="null"/>.
        /// </exception>
        /// <param name="collection">Collection of <see cref="Variant"/> items to add.</param>
        public void AddRange<[MustBeVariant] T>(IEnumerable<T> collection)
        {
            ThrowIfReadOnly();

            if (collection == null)
                throw new ArgumentNullException(nameof(collection), "Value cannot be null.");

            if (collection is List<T> list)
            {
                AddRange<T>(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(list));
                return;
            }
            if (collection is T[] items)
            {
                AddRange<T>(items.AsSpan());
                return;
            }

            // If the collection is another Godot Array, we can add the items
            // with a single interop call.
            if (collection is Array array)
            {
                AppendNative(array);
                return;
            }
            if (collection is Array<T> typedArray)
            {
                AppendNative((Array)typedArray);
                return;
            }

            // Do not materialize a managed Variant/Disposer per item. Enumerators
            // may run arbitrary code, so never retain a writable pointer across MoveNext.
            foreach (var item in collection)
            {
                ThrowIfReadOnly();
                using var value = new VariantUtils.Input<T>(item);
                var self = (godot_array)NativeValue;
                _ = NativeFuncs.godotsharp_array_add(ref self, value.Value);
            }
        }

        private void AppendNative(Array source)
        {
            var self = (godot_array)NativeValue;
            var other = (godot_array)source.NativeValue;
            _ = NativeFuncs.godotsharp_array_add_range(ref self, other);
            GC.KeepAlive(source);
            GC.KeepAlive(this);
        }

        /// <summary>
        /// Adds the elements of the specified array to the end of this <see cref="Array"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <param name="array">The array of <see cref="Variant"/> items to add.</param>
        public void AddRange<[MustBeVariant] T>(T[] array)
        {
            AddRange<T>(array.AsSpan());
        }

        /// <summary>
        /// Adds the elements of the specified collection to the end of this <see cref="Array"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <param name="span">The span of <see cref="Variant"/> items to add.</param>
        public void AddRange<[MustBeVariant] T>(ReadOnlySpan<T> span)
        {
            ThrowIfReadOnly();
            if (span.Length == 0)
            {
                return;
            }

            if (typeof(T) == typeof(Transform2D) || typeof(T) == typeof(Transform3D) ||
                typeof(T) == typeof(Basis) || typeof(T) == typeof(Projection) || typeof(T) == typeof(Aabb))
            {
                var type = typeof(T) == typeof(Transform2D) ? Variant.Type.Transform2D :
                    typeof(T) == typeof(Transform3D) ? Variant.Type.Transform3D :
                    typeof(T) == typeof(Basis) ? Variant.Type.Basis :
                    typeof(T) == typeof(Projection) ? Variant.Type.Projection : Variant.Type.Aabb;
                var array = (godot_array)NativeValue;
                unsafe
                {
                    ref T data = ref System.Runtime.InteropServices.MemoryMarshal.GetReference(span);
                    fixed (byte* source = &Unsafe.As<T, byte>(ref data))
                    {
                        var error = (Error)NativeFuncs.godotsharp_array_append_math(ref array, source, span.Length,
                            (int)type, Unsafe.SizeOf<T>());
                        GC.KeepAlive(this);
                        if (error != Error.Ok)
                            throw new InvalidOperationException($"Cannot append {type} values: {error}");
                    }
                }
                return;
            }

            int oldCount = Count;
            if (Resize(checked(oldCount + span.Length)) != Error.Ok)
                throw new InvalidOperationException("Failed to grow the native array.");

            // Resize invalidates the previous backing storage. Acquire the writable
            // pointer once, after resizing. Each new slot takes ownership of its value.
            unsafe
            {
                var self = (godot_array)NativeValue;
                godot_variant* items = NativeFuncs.godotsharp_array_ptrw(ref self);
                // Resolve the converter once per primitive/vector batch, including on the interpreter.
                ref T first = ref System.Runtime.InteropServices.MemoryMarshal.GetReference(span);
                if (typeof(T) == typeof(int))
                {
                    ref int source = ref Unsafe.As<T, int>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromInt(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(long))
                {
                    ref long source = ref Unsafe.As<T, long>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromInt(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(float))
                {
                    ref float source = ref Unsafe.As<T, float>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromFloat(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(double))
                {
                    ref double source = ref Unsafe.As<T, double>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromFloat(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(Vector2))
                {
                    ref Vector2 source = ref Unsafe.As<T, Vector2>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromVector2(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(Vector3))
                {
                    ref Vector3 source = ref Unsafe.As<T, Vector3>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromVector3(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(Color))
                {
                    ref Color source = ref Unsafe.As<T, Color>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromColor(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(bool))
                {
                    ref bool source = ref Unsafe.As<T, bool>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromBool(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(Vector2I))
                {
                    ref Vector2I source = ref Unsafe.As<T, Vector2I>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromVector2I(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(Vector3I))
                {
                    ref Vector3I source = ref Unsafe.As<T, Vector3I>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromVector3I(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(Vector4))
                {
                    ref Vector4 source = ref Unsafe.As<T, Vector4>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromVector4(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(Vector4I))
                {
                    ref Vector4I source = ref Unsafe.As<T, Vector4I>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromVector4I(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(Quaternion))
                {
                    ref Quaternion source = ref Unsafe.As<T, Quaternion>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromQuaternion(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(Rect2))
                {
                    ref Rect2 source = ref Unsafe.As<T, Rect2>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromRect2(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(Rect2I))
                {
                    ref Rect2I source = ref Unsafe.As<T, Rect2I>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromRect2I(Unsafe.Add(ref source, i));
                    }
                }
                else if (typeof(T) == typeof(Plane))
                {
                    ref Plane source = ref Unsafe.As<T, Plane>(ref first);
                    for (int i = 0; i < span.Length; i++)
                    {
                        items[oldCount + i].Dispose();
                        items[oldCount + i] = VariantUtils.CreateFromPlane(Unsafe.Add(ref source, i));
                    }
                }
                else
                {
                    try
                    {
                        for (int i = 0; i < span.Length; i++)
                        {
                            godot_variant value = VariantUtils.CreateFrom(span[i]);
                            items[oldCount + i].Dispose();
                            items[oldCount + i] = value;
                        }
                    }
                    catch
                    {
                        // Remove both partially converted values and default-initialized slots.
                        Resize(oldCount);
                        throw;
                    }
                }
                GC.KeepAlive(this);
            }
        }

        /// <summary>
        /// Finds the index of an existing value using binary search.
        /// If the value is not present in the array, it returns the bitwise
        /// complement of the insertion index that maintains sorting order.
        /// Note: Calling <see cref="BinarySearch(int, int, Variant)"/> on an
        /// unsorted array results in unexpected behavior.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0.
        /// -or-
        /// <paramref name="count"/> is less than 0.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="index"/> and <paramref name="count"/> do not denote
        /// a valid range in the <see cref="Array"/>.
        /// </exception>
        /// <param name="index">The starting index of the range to search.</param>
        /// <param name="count">The length of the range to search.</param>
        /// <param name="item">The object to locate.</param>
        /// <returns>
        /// The index of the item in the array, if <paramref name="item"/> is found;
        /// otherwise, a negative number that is the bitwise complement of the index
        /// of the next element that is larger than <paramref name="item"/> or, if
        /// there is no larger element, the bitwise complement of <see cref="Count"/>.
        /// </returns>
        public int BinarySearch(int index, int count, Variant item)
        {
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index), "index cannot be negative.");
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count), "count cannot be negative.");
            if (Count - index < count)
                throw new ArgumentException("length is out of bounds or count is greater than the number of elements.");

            if (Count == 0)
            {
                // Special case for empty array to avoid an interop call.
                return -1;
            }

            godot_variant variantValue = (godot_variant)item.NativeVar;
            var self = (godot_array)NativeValue;
            return NativeFuncs.godotsharp_array_binary_search(ref self, index, count, variantValue);
        }

        /// <summary>
        /// Finds the index of an existing value using binary search.
        /// If the value is not present in the array, it returns the bitwise
        /// complement of the insertion index that maintains sorting order.
        /// Note: Calling <see cref="BinarySearch(Variant)"/> on an unsorted
        /// array results in unexpected behavior.
        /// </summary>
        /// <param name="item">The object to locate.</param>
        /// <returns>
        /// The index of the item in the array, if <paramref name="item"/> is found;
        /// otherwise, a negative number that is the bitwise complement of the index
        /// of the next element that is larger than <paramref name="item"/> or, if
        /// there is no larger element, the bitwise complement of <see cref="Count"/>.
        /// </returns>
        public int BinarySearch(Variant item)
        {
            return BinarySearch(0, Count, item);
        }

        /// <summary>
        /// Returns <see langword="true"/> if the array contains the given value.
        /// </summary>
        /// <example>
        /// <code>
        /// var arr = new Godot.Collections.Array { "inside", 7 };
        /// GD.Print(arr.Contains("inside")); // True
        /// GD.Print(arr.Contains("outside")); // False
        /// GD.Print(arr.Contains(7)); // True
        /// GD.Print(arr.Contains("7")); // False
        /// </code>
        /// </example>
        /// <param name="item">The <see cref="Variant"/> item to look for.</param>
        /// <returns>Whether or not this array contains the given item.</returns>
        public bool Contains(Variant item) => IndexOf(item) != -1;

        /// <summary>
        /// Clears the array. This is the equivalent to using <see cref="Resize(int)"/>
        /// with a size of <c>0</c>
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        public void Clear() => Resize(0);

        /// <summary>
        /// Searches the array for a value and returns its index or <c>-1</c> if not found.
        /// </summary>
        /// <param name="item">The <see cref="Variant"/> item to search for.</param>
        /// <returns>The index of the item, or -1 if not found.</returns>
        public int IndexOf(Variant item)
        {
            if (Count == 0)
            {
                // Special case for empty array to avoid an interop call.
                return -1;
            }

            godot_variant variantValue = (godot_variant)item.NativeVar;
            var self = (godot_array)NativeValue;
            return NativeFuncs.godotsharp_array_index_of(ref self, variantValue);
        }

        /// <summary>
        /// Searches the array for a value and returns its index or <c>-1</c> if not found.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <param name="item">The <see cref="Variant"/> item to search for.</param>
        /// <param name="index">The initial search index to start from.</param>
        /// <returns>The index of the item, or -1 if not found.</returns>
        public int IndexOf(Variant item, int index)
        {
            if (index < 0 || index > Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            if (Count == 0)
            {
                // Special case for empty array to avoid an interop call.
                return -1;
            }

            godot_variant variantValue = (godot_variant)item.NativeVar;
            var self = (godot_array)NativeValue;
            return NativeFuncs.godotsharp_array_index_of(ref self, variantValue, index);
        }

        /// <summary>
        /// Searches the array for a value in reverse order and returns its index
        /// or <c>-1</c> if not found.
        /// </summary>
        /// <param name="item">The <see cref="Variant"/> item to search for.</param>
        /// <returns>The index of the item, or -1 if not found.</returns>
        public int LastIndexOf(Variant item)
        {
            if (Count == 0)
            {
                // Special case for empty array to avoid an interop call.
                return -1;
            }

            godot_variant variantValue = (godot_variant)item.NativeVar;
            var self = (godot_array)NativeValue;
            return NativeFuncs.godotsharp_array_last_index_of(ref self, variantValue, Count - 1);
        }

        /// <summary>
        /// Searches the array for a value in reverse order and returns its index
        /// or <c>-1</c> if not found.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <param name="item">The <see cref="Variant"/> item to search for.</param>
        /// <param name="index">The initial search index to start from.</param>
        /// <returns>The index of the item, or -1 if not found.</returns>
        public int LastIndexOf(Variant item, int index)
        {
            if (index < 0 || index >= Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            if (Count == 0)
            {
                // Special case for empty array to avoid an interop call.
                return -1;
            }

            godot_variant variantValue = (godot_variant)item.NativeVar;
            var self = (godot_array)NativeValue;
            return NativeFuncs.godotsharp_array_last_index_of(ref self, variantValue, index);
        }

        /// <summary>
        /// Inserts a new element at a given position in the array. The position
        /// must be valid, or at the end of the array (<c>pos == Count - 1</c>).
        /// Existing items will be moved to the right.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <param name="index">The index to insert at.</param>
        /// <param name="item">The <see cref="Variant"/> item to insert.</param>
        public void Insert(int index, Variant item)
        {
            ThrowIfReadOnly();

            if (index < 0 || index > Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            godot_variant variantValue = (godot_variant)item.NativeVar;
            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_insert(ref self, index, variantValue);
        }

        /// <summary>
        /// Removes the first occurrence of the specified <paramref name="item"/>
        /// from this <see cref="Array"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <param name="item">The value to remove.</param>
        public bool Remove(Variant item)
        {
            ThrowIfReadOnly();

            int index = IndexOf(item);
            if (index >= 0)
            {
                RemoveAt(index);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Removes an element from the array by index.
        /// To remove an element by searching for its value, use
        /// <see cref="Remove(Variant)"/> instead.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <param name="index">The index of the element to remove.</param>
        public void RemoveAt(int index)
        {
            ThrowIfReadOnly();

            if (index < 0 || index > Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_remove_at(ref self, index);
        }

        // ICollection

        /// <summary>
        /// Returns the number of elements in this <see cref="Array"/>.
        /// This is also known as the size or length of the array.
        /// </summary>
        /// <returns>The number of elements.</returns>
        public int Count => NativeValue.DangerousSelfRef.Size;

        bool ICollection.IsSynchronized => false;

        object ICollection.SyncRoot => this;

        /// <summary>
        /// Returns <see langword="true"/> if the array is read-only.
        /// See <see cref="MakeReadOnly"/>.
        /// </summary>
        public bool IsReadOnly => NativeValue.DangerousSelfRef.IsReadOnly;

        /// <summary>
        /// Makes the <see cref="Array"/> read-only, i.e. disabled modying of the
        /// array's elements. Does not apply to nested content, e.g. content of
        /// nested arrays.
        /// </summary>
        public void MakeReadOnly()
        {
            if (IsReadOnly)
            {
                // Avoid interop call when the array is already read-only.
                return;
            }

            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_make_read_only(ref self);
        }

        /// <summary>
        /// Copies the elements of this <see cref="Array"/> to the given
        /// <see cref="Variant"/> C# array, starting at the given index.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="array"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="arrayIndex"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// The destination array was not long enough.
        /// </exception>
        /// <param name="array">The array to copy to.</param>
        /// <param name="arrayIndex">The index to start at.</param>
        public void CopyTo(Variant[] array, int arrayIndex)
        {
            if (array == null)
                throw new ArgumentNullException(nameof(array), "Value cannot be null.");

            if (arrayIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(arrayIndex),
                    "Number was less than the array's lower bound in the first dimension.");
            }

            int count = Count;

            if (arrayIndex > array.Length - count)
            {
                throw new ArgumentException(
                    "Destination array was not long enough. Check destIndex and length, and the array's lower bounds.");
            }

            unsafe
            {
                for (int i = 0; i < count; i++)
                {
                    array[arrayIndex] = Variant.CreateCopyingBorrowed(NativeValue.DangerousSelfRef.Elements[i]);
                    arrayIndex++;
                }
            }
        }

        void ICollection.CopyTo(System.Array array, int index)
        {
            if (array is Variant[] variants)
            {
                CopyTo(variants, index);
                return;
            }

            if (array == null)
                throw new ArgumentNullException(nameof(array), "Value cannot be null.");

            if (index < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(index),
                    "Number was less than the array's lower bound in the first dimension.");
            }

            int count = Count;

            if (index > array.Length - count)
            {
                throw new ArgumentException(
                    "Destination array was not long enough. Check destIndex and length, and the array's lower bounds.");
            }

            unsafe
            {
                for (int i = 0; i < count; i++)
                {
                    object boxedVariant = Variant.CreateCopyingBorrowed(NativeValue.DangerousSelfRef.Elements[i]);
                    array.SetValue(boxedVariant, index);
                    index++;
                }
            }
        }

        // IEnumerable

        /// <summary>
        /// Gets an enumerator for this <see cref="Array"/>.
        /// </summary>
        /// <returns>An enumerator.</returns>
        public Enumerator GetEnumerator() => new(this);

        IEnumerator<Variant> IEnumerable<Variant>.GetEnumerator() => GetEnumerator();

        /// <summary>Enumerates the original range and checks each live index.</summary>
        public struct Enumerator : IEnumerator<Variant>
        {
            private readonly Array _owner;
            private readonly int _count;
            private int _index;

            internal Enumerator(Array owner)
            {
                _owner = owner;
                _count = owner.Count;
                _index = 0;
                Current = default!;
            }

            /// <inheritdoc/>
            public Variant Current { get; private set; }
            object? IEnumerator.Current => Current;

            /// <inheritdoc/>
            public bool MoveNext()
            {
                if (_index >= _count)
                    return false;
                Current = _owner[_index++];
                return true;
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                _index = _count;
                Current = default!;
            }

            void IEnumerator.Reset() => throw new NotSupportedException();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>
        /// Converts this <see cref="Array"/> to a string.
        /// </summary>
        /// <returns>A string representation of this array.</returns>
        public override string ToString()
        {
            var self = (godot_array)NativeValue;
            NativeFuncs.godotsharp_array_to_string(ref self, out godot_string str);
            using (str)
                return Marshaling.ConvertStringToManaged(str);
        }

        /// <summary>
        /// The variant returned via the <paramref name="elem"/> parameter is owned by the Array and must not be disposed.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0 or greater than the array's size.
        /// </exception>
        internal void GetVariantBorrowElementAt(int index, out godot_variant elem)
        {
            if (index < 0 || index >= Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            GetVariantBorrowElementAtUnchecked(index, out elem);
        }

        /// <summary>
        /// The variant returned via the <paramref name="elem"/> parameter is owned by the Array and must not be disposed.
        /// </summary>
        internal unsafe void GetVariantBorrowElementAtUnchecked(int index, out godot_variant elem)
        {
            elem = NativeValue.DangerousSelfRef.Elements[index];
        }

        private void ThrowIfReadOnly()
        {
            if (IsReadOnly)
            {
                throw new InvalidOperationException("Array instance is read-only.");
            }
        }
    }

    internal interface IGenericGodotArray
    {
        public Array UnderlyingArray { get; }
    }

    /// <summary>
    /// Typed wrapper around Godot's Array class, an array of <typeparamref name="T"/>
    /// annotated, Variant typed elements allocated in the engine in C++.
    /// Useful when interfacing with the engine. Otherwise prefer .NET collections
    /// such as arrays or <see cref="List{T}"/>.
    /// </summary>
    /// <typeparam name="T">The type of the array.</typeparam>
    /// <remarks>
    /// While the elements are statically annotated to <typeparamref name="T"/>,
    /// the underlying array still stores <see cref="Variant"/>, which has the same
    /// memory footprint per element as an untyped <see cref="Array"/>.
    /// </remarks>
    [DebuggerTypeProxy(typeof(ArrayDebugView<>))]
    [DebuggerDisplay("Count = {Count}")]
    [SuppressMessage("ReSharper", "RedundantExtendsListEntry")]
    [SuppressMessage("Design", "CA1001", MessageId = "Types that own disposable fields should be disposable",
            Justification = "Known issue. Requires explicit refcount management to not dispose untyped collections.")]
    [SuppressMessage("Naming", "CA1710", MessageId = "Identifiers should have correct suffix")]
    public sealed class Array<[MustBeVariant] T> :
        IList<T>,
        IReadOnlyList<T>,
        ICollection<T>,
        IEnumerable<T>,
        IGenericGodotArray
    {
        private static godot_variant ToVariantFunc(scoped in Array<T> godotArray) =>
            VariantUtils.CreateFromArray(godotArray);

        private static Array<T> FromVariantFunc(in godot_variant variant) =>
            VariantUtils.ConvertToArray<T>(variant);

        private void SetTypedForUnderlyingArray()
        {
            Marshaling.GetTypedCollectionParameterInfo<T>(out var elemVariantType, out var elemClassName, out var elemScriptRef);

            var self = (godot_array)NativeValue;

            using (elemScriptRef)
            {
                NativeFuncs.godotsharp_array_set_typed(
                    ref self,
                    (uint)elemVariantType,
                    elemClassName,
                    elemScriptRef);
            }
        }

        static unsafe Array()
        {
            VariantUtils.GenericConversion<Array<T>>.ToVariantCb = ToVariantFunc;
            VariantUtils.GenericConversion<Array<T>>.FromVariantCb = FromVariantFunc;
        }

        private readonly Array _underlyingArray;

        Array IGenericGodotArray.UnderlyingArray => _underlyingArray;

        internal ref godot_array.movable NativeValue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref _underlyingArray.NativeValue;
        }

        /// <summary>
        /// Constructs a new empty <see cref="Array{T}"/>.
        /// </summary>
        /// <returns>A new Godot Array.</returns>
        public Array()
        {
            _underlyingArray = new Array();
            SetTypedForUnderlyingArray();
        }

        /// <summary>
        /// Constructs a new <see cref="Array{T}"/> from the given collection's elements.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="collection"/> is <see langword="null"/>.
        /// </exception>
        /// <param name="collection">The collection of elements to construct from.</param>
        /// <returns>A new Godot Array.</returns>
        public Array(IEnumerable<T> collection)
        {
            ArgumentNullException.ThrowIfNull(collection);

            _underlyingArray = new Array();
            SetTypedForUnderlyingArray();

            AddRange(collection);
        }

        /// <summary>
        /// Constructs a new <see cref="Array{T}"/> from the given items.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="array"/> is <see langword="null"/>.
        /// </exception>
        /// <param name="array">The items to put in the new array.</param>
        /// <returns>A new Godot Array.</returns>
        public Array(T[] array)
        {
            ArgumentNullException.ThrowIfNull(array);

            _underlyingArray = new Array();
            SetTypedForUnderlyingArray();

            AddRange(array);
        }

        /// <summary>
        /// Constructs a typed <see cref="Array{T}"/> from an untyped <see cref="Array"/>.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="array"/> is <see langword="null"/>.
        /// </exception>
        /// <param name="array">The untyped array to construct from.</param>
        /// <returns>A new Godot Array.</returns>
        public Array(Array array)
        {
            ArgumentNullException.ThrowIfNull(array);

            _underlyingArray = array;
        }

        // Explicit name to make it very clear
        internal static Array<T> CreateTakingOwnershipOfDisposableValue(godot_array nativeValueToOwn)
            => new Array<T>(Array.CreateTakingOwnershipOfDisposableValue(nativeValueToOwn));

        /// <summary>
        /// Converts this typed <see cref="Array{T}"/> to an untyped <see cref="Array"/>.
        /// </summary>
        /// <param name="from">The typed array to convert.</param>
        /// <returns>A new Godot Array, or <see langword="null"/> if <see paramref="from"/> was null.</returns>
        [return: NotNullIfNotNull("from")]
        public static explicit operator Array?(Array<T>? from)
        {
            return from?._underlyingArray;
        }

        /// <summary>
        /// Duplicates this <see cref="Array{T}"/>.
        /// </summary>
        /// <param name="deep">If <see langword="true"/>, performs a deep copy.</param>
        /// <returns>A new Godot Array.</returns>
        public Array<T> Duplicate(bool deep = false)
        {
            return new Array<T>(_underlyingArray.Duplicate(deep));
        }

        /// <summary>
        /// Assigns the given value to all elements in the array. This can typically be
        /// used together with <see cref="Resize(int)"/> to create an array with a given
        /// size and initialized elements.
        /// Note: If <paramref name="value"/> is of a reference type (<see cref="GodotObject"/>
        /// derived, <see cref="Array"/> or <see cref="Dictionary"/>, etc.) then the array
        /// is filled with the references to the same object, i.e. no duplicates are
        /// created.
        /// </summary>
        /// <example>
        /// <code>
        /// var array = new Godot.Collections.Array&lt;int&gt;();
        /// array.Resize(10);
        /// array.Fill(0); // Initialize the 10 elements to 0.
        /// </code>
        /// </example>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <param name="value">The value to fill the array with.</param>
        public void Fill(T value)
        {
            ThrowIfReadOnly();

            using var variantValue = new VariantUtils.Input<T>(value);
            var self = (godot_array)_underlyingArray.NativeValue;
            NativeFuncs.godotsharp_array_fill(ref self, variantValue.Value);
        }

        /// <summary>
        /// Returns the maximum value contained in the array if all elements are of
        /// comparable types. If the elements can't be compared, <see langword="default"/>
        /// is returned.
        /// </summary>
        /// <returns>The maximum value contained in the array.</returns>
        public T Max()
        {
            godot_variant resVariant;
            var self = (godot_array)_underlyingArray.NativeValue;
            NativeFuncs.godotsharp_array_max(ref self, out resVariant);
            using (resVariant)
                return VariantUtils.ConvertTo<T>(resVariant);
        }

        /// <summary>
        /// Returns the minimum value contained in the array if all elements are of
        /// comparable types. If the elements can't be compared, <see langword="default"/>
        /// is returned.
        /// </summary>
        /// <returns>The minimum value contained in the array.</returns>
        public T Min()
        {
            godot_variant resVariant;
            var self = (godot_array)_underlyingArray.NativeValue;
            NativeFuncs.godotsharp_array_min(ref self, out resVariant);
            using (resVariant)
                return VariantUtils.ConvertTo<T>(resVariant);
        }

        /// <summary>
        /// Returns a random value from the target array.
        /// </summary>
        /// <example>
        /// <code>
        /// var array = new Godot.Collections.Array&lt;int&gt; { 1, 2, 3, 4 };
        /// GD.Print(array.PickRandom()); // Prints either of the four numbers.
        /// </code>
        /// </example>
        /// <returns>A random element from the array.</returns>
        public T PickRandom()
        {
            godot_variant resVariant;
            var self = (godot_array)_underlyingArray.NativeValue;
            NativeFuncs.godotsharp_array_pick_random(ref self, out resVariant);
            using (resVariant)
                return VariantUtils.ConvertTo<T>(resVariant);
        }

        /// <summary>
        /// Compares this <see cref="Array{T}"/> against the <paramref name="other"/>
        /// <see cref="Array{T}"/> recursively. Returns <see langword="true"/> if the
        /// sizes and contents of the arrays are equal, <see langword="false"/>
        /// otherwise.
        /// </summary>
        /// <param name="other">The other array to compare against.</param>
        /// <returns>
        /// <see langword="true"/> if the sizes and contents of the arrays are equal,
        /// <see langword="false"/> otherwise.
        /// </returns>
        public bool RecursiveEqual(Array<T> other)
        {
            return _underlyingArray.RecursiveEqual(other._underlyingArray);
        }

        /// <summary>
        /// Resizes this <see cref="Array{T}"/> to the given size.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <param name="newSize">The new size of the array.</param>
        /// <returns><see cref="Error.Ok"/> if successful, or an error code.</returns>
        public Error Resize(int newSize)
        {
            return _underlyingArray.Resize(newSize);
        }

        /// <summary>
        /// Reverses the order of the elements in the array.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        public void Reverse()
        {
            _underlyingArray.Reverse();
        }

        /// <summary>
        /// Shuffles the array such that the items will have a random order.
        /// This method uses the global random number generator common to methods
        /// such as <see cref="GD.Randi"/>. Call <see cref="GD.Randomize"/> to
        /// ensure that a new seed will be used each time if you want
        /// non-reproducible shuffling.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        public void Shuffle()
        {
            _underlyingArray.Shuffle();
        }

        /// <summary>
        /// Creates a shallow copy of a range of elements in the source <see cref="Array{T}"/>.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="start"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <param name="start">The zero-based index at which the range starts.</param>
        /// <returns>A new array that contains the elements inside the slice range.</returns>
        public Array<T> Slice(int start)
        {
            return GetSliceRange(start, Count, step: 1, deep: false);
        }

        /// <summary>
        /// Creates a shallow copy of a range of elements in the source <see cref="Array{T}"/>.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="start"/> is less than 0 or greater than the array's size.
        /// -or-
        /// <paramref name="length"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <param name="start">The zero-based index at which the range starts.</param>
        /// <param name="length">The length of the range.</param>
        /// <returns>A new array that contains the elements inside the slice range.</returns>
        // The Slice method must have this signature to get implicit Range support.
        public Array<T> Slice(int start, int length)
        {
            return GetSliceRange(start, start + length, step: 1, deep: false);
        }

        /// <summary>
        /// Returns the slice of the <see cref="Array{T}"/>, from <paramref name="start"/>
        /// (inclusive) to <paramref name="end"/> (exclusive), as a new <see cref="Array{T}"/>.
        /// The absolute value of <paramref name="start"/> and <paramref name="end"/>
        /// will be clamped to the array size.
        /// If either <paramref name="start"/> or <paramref name="end"/> are negative, they
        /// will be relative to the end of the array (i.e. <c>arr.GetSliceRange(0, -2)</c>
        /// is a shorthand for <c>arr.GetSliceRange(0, arr.Count - 2)</c>).
        /// If specified, <paramref name="step"/> is the relative index between source
        /// elements. It can be negative, then <paramref name="start"/> must be higher than
        /// <paramref name="end"/>. For example, <c>[0, 1, 2, 3, 4, 5].GetSliceRange(5, 1, -2)</c>
        /// returns <c>[5, 3]</c>.
        /// If <paramref name="deep"/> is true, each element will be copied by value
        /// rather than by reference.
        /// </summary>
        /// <param name="start">The zero-based index at which the range starts.</param>
        /// <param name="end">The zero-based index at which the range ends.</param>
        /// <param name="step">The relative index between source elements to take.</param>
        /// <param name="deep">If <see langword="true"/>, performs a deep copy.</param>
        /// <returns>A new array that contains the elements inside the slice range.</returns>
        public Array<T> GetSliceRange(int start, int end, int step = 1, bool deep = false)
        {
            return new Array<T>(_underlyingArray.GetSliceRange(start, end, step, deep));
        }

        /// <summary>
        /// Sorts the array.
        /// Note: The sorting algorithm used is not stable. This means that values
        /// considered equal may have their order changed when using <see cref="Sort"/>.
        /// Note: Strings are sorted in alphabetical order (as opposed to natural order).
        /// This may lead to unexpected behavior when sorting an array of strings ending
        /// with a sequence of numbers.
        /// To sort with a custom predicate use
        /// <see cref="Enumerable.OrderBy{TSource, TKey}(IEnumerable{TSource}, Func{TSource, TKey})"/>.
        /// </summary>
        /// <example>
        /// <code>
        /// var strings = new Godot.Collections.Array&lt;string&gt; { "string1", "string2", "string10", "string11" };
        /// strings.Sort();
        /// GD.Print(strings); // Prints [string1, string10, string11, string2]
        /// </code>
        /// </example>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        public void Sort()
        {
            _underlyingArray.Sort();
        }

        /// <summary>
        /// Concatenates two <see cref="Array{T}"/>s together, with the <paramref name="right"/>
        /// being added to the end of the <see cref="Array{T}"/> specified in <paramref name="left"/>.
        /// For example, <c>[1, 2] + [3, 4]</c> results in <c>[1, 2, 3, 4]</c>.
        /// </summary>
        /// <param name="left">The first array.</param>
        /// <param name="right">The second array.</param>
        /// <returns>A new Godot Array with the contents of both arrays.</returns>
        public static Array<T> operator +(Array<T> left, Array<T> right)
        {
            if (left == null)
            {
                if (right == null)
                    return new Array<T>();

                return right.Duplicate(deep: false);
            }

            if (right == null)
                return left.Duplicate(deep: false);

            return new Array<T>(left._underlyingArray + right._underlyingArray);
        }

        // IList<T>

        /// <summary>
        /// Returns the item at the given <paramref name="index"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The property is assigned and the array is read-only.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <value>The <see cref="Variant"/> item at the given <paramref name="index"/>.</value>
        public unsafe T this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
            get
            {
                // Reload the vector after any COW detach or resize between reads.
                ref var array = ref _underlyingArray.NativeValue.DangerousSelfRef;
                if ((uint)index >= (uint)array.Size)
                    throw new ArgumentOutOfRangeException(nameof(index));

                T value = VariantUtils.ConvertTo<T>(in array.Elements[index]);
                GC.KeepAlive(_underlyingArray);
                return value;
            }
            set
            {
                ThrowIfReadOnly();

                if (index < 0 || index >= Count)
                    throw new ArgumentOutOfRangeException(nameof(index));

                // Prepare the replacement before releasing the old value, including self-assignment.
                var replacement = VariantUtils.CreateFrom(value);
                var self = (godot_array)_underlyingArray.NativeValue;
                godot_variant* slot = NativeFuncs.godotsharp_array_ptrw(ref self) + index;
                var previous = *slot;
                *slot = replacement;
                previous.Dispose();
                GC.KeepAlive(this);
            }
        }

        /// <summary>
        /// Searches the array for a value and returns its index or <c>-1</c> if not found.
        /// </summary>
        /// <param name="item">The <see cref="Variant"/> item to search for.</param>
        /// <returns>The index of the item, or -1 if not found.</returns>
        public int IndexOf(T item)
        {
            if (Count == 0)
            {
                // Special case for empty array to avoid an interop call.
                return -1;
            }

            using var variantValue = new VariantUtils.Input<T>(item);
            var self = (godot_array)_underlyingArray.NativeValue;
            return NativeFuncs.godotsharp_array_index_of(ref self, variantValue.Value);
        }

        /// <summary>
        /// Searches the array for a value and returns its index or <c>-1</c> if not found.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <param name="item">The <see cref="Variant"/> item to search for.</param>
        /// <param name="index">The initial search index to start from.</param>
        /// <returns>The index of the item, or -1 if not found.</returns>
        public int IndexOf(T item, int index)
        {
            if (index < 0 || index > Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            if (Count == 0)
            {
                // Special case for empty array to avoid an interop call.
                return -1;
            }

            using var variantValue = new VariantUtils.Input<T>(item);
            var self = (godot_array)_underlyingArray.NativeValue;
            return NativeFuncs.godotsharp_array_index_of(ref self, variantValue.Value, index);
        }

        /// <summary>
        /// Searches the array for a value in reverse order and returns its index
        /// or <c>-1</c> if not found.
        /// </summary>
        /// <param name="item">The <see cref="Variant"/> item to search for.</param>
        /// <returns>The index of the item, or -1 if not found.</returns>
        public int LastIndexOf(Variant item) => _underlyingArray.LastIndexOf(item);

        /// <summary>
        /// Searches the array for a value in reverse order and returns its index
        /// or <c>-1</c> if not found.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <param name="item">The <see cref="Variant"/> item to search for.</param>
        /// <param name="index">The initial search index to start from.</param>
        /// <returns>The index of the item, or -1 if not found.</returns>
        public int LastIndexOf(Variant item, int index) => _underlyingArray.LastIndexOf(item, index);

        /// <summary>
        /// Inserts a new element at a given position in the array. The position
        /// must be valid, or at the end of the array (<c>pos == Count - 1</c>).
        /// Existing items will be moved to the right.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <param name="index">The index to insert at.</param>
        /// <param name="item">The <see cref="Variant"/> item to insert.</param>
        public void Insert(int index, T item)
        {
            ThrowIfReadOnly();

            if (index < 0 || index > Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            using var variantValue = new VariantUtils.Input<T>(item);
            var self = (godot_array)_underlyingArray.NativeValue;
            NativeFuncs.godotsharp_array_insert(ref self, index, variantValue.Value);
        }

        /// <summary>
        /// Removes an element from the array by index.
        /// To remove an element by searching for its value, use
        /// <see cref="Remove(T)"/> instead.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <param name="index">The index of the element to remove.</param>
        public void RemoveAt(int index)
        {
            _underlyingArray.RemoveAt(index);
        }

        // ICollection<T>

        /// <summary>
        /// Returns the number of elements in this <see cref="Array{T}"/>.
        /// This is also known as the size or length of the array.
        /// </summary>
        /// <returns>The number of elements.</returns>
        public int Count => _underlyingArray.Count;

        /// <summary>
        /// Returns <see langword="true"/> if the array is read-only.
        /// See <see cref="MakeReadOnly"/>.
        /// </summary>
        public bool IsReadOnly => _underlyingArray.IsReadOnly;

        /// <summary>
        /// Makes the <see cref="Array{T}"/> read-only, i.e. disabled modying of the
        /// array's elements. Does not apply to nested content, e.g. content of
        /// nested arrays.
        /// </summary>
        public void MakeReadOnly()
        {
            _underlyingArray.MakeReadOnly();
        }

        /// <summary>
        /// Adds an item to the end of this <see cref="Array{T}"/>.
        /// This is the same as <c>append</c> or <c>push_back</c> in GDScript.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <param name="item">The <see cref="Variant"/> item to add.</param>
        public void Add(T item)
        {
            ThrowIfReadOnly();

            using var variantValue = new VariantUtils.Input<T>(item);
            var self = (godot_array)_underlyingArray.NativeValue;
            _ = NativeFuncs.godotsharp_array_add(ref self, variantValue.Value);
        }

        /// <summary>
        /// Adds the elements of the specified collection to the end of this <see cref="Array{T}"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="collection"/> is <see langword="null"/>.
        /// </exception>
        /// <param name="collection">Collection of <see cref="Variant"/> items to add.</param>
        public void AddRange(IEnumerable<T> collection)
        {
            _underlyingArray.AddRange<T>(collection);
        }

        /// <summary>
        /// Adds the elements of the specified array to the end of this <see cref="Array{T}"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="array"/> is <see langword="null"/>.
        /// </exception>
        /// <param name="array">The array of <see cref="Variant"/> items to add.</param>
        public void AddRange(T[] array)
        {
            AddRange(array.AsSpan());
        }

        /// <summary>
        /// Adds the elements of the specified span to the end of this <see cref="Array{T}"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <param name="span">The span of <see cref="Variant"/> items to add.</param>
        public void AddRange(ReadOnlySpan<T> span)
        {
            _underlyingArray.AddRange<T>(span);
        }

        /// <summary>
        /// Finds the index of an existing value using binary search.
        /// If the value is not present in the array, it returns the bitwise
        /// complement of the insertion index that maintains sorting order.
        /// Note: Calling <see cref="BinarySearch(int, int, T)"/> on an unsorted
        /// array results in unexpected behavior.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than 0.
        /// -or-
        /// <paramref name="count"/> is less than 0.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="index"/> and <paramref name="count"/> do not denote
        /// a valid range in the <see cref="Array{T}"/>.
        /// </exception>
        /// <param name="index">The starting index of the range to search.</param>
        /// <param name="count">The length of the range to search.</param>
        /// <param name="item">The object to locate.</param>
        /// <returns>
        /// The index of the item in the array, if <paramref name="item"/> is found;
        /// otherwise, a negative number that is the bitwise complement of the index
        /// of the next element that is larger than <paramref name="item"/> or, if
        /// there is no larger element, the bitwise complement of <see cref="Count"/>.
        /// </returns>
        public int BinarySearch(int index, int count, T item)
        {
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index), "index cannot be negative.");
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count), "count cannot be negative.");
            if (Count - index < count)
                throw new ArgumentException("length is out of bounds or count is greater than the number of elements.");

            if (Count == 0)
            {
                // Special case for empty array to avoid an interop call.
                return -1;
            }

            using var variantValue = new VariantUtils.Input<T>(item);
            var self = (godot_array)_underlyingArray.NativeValue;
            return NativeFuncs.godotsharp_array_binary_search(ref self, index, count, variantValue.Value);
        }

        /// <summary>
        /// Finds the index of an existing value using binary search.
        /// If the value is not present in the array, it returns the bitwise
        /// complement of the insertion index that maintains sorting order.
        /// Note: Calling <see cref="BinarySearch(T)"/> on an unsorted
        /// array results in unexpected behavior.
        /// </summary>
        /// <param name="item">The object to locate.</param>
        /// <returns>
        /// The index of the item in the array, if <paramref name="item"/> is found;
        /// otherwise, a negative number that is the bitwise complement of the index
        /// of the next element that is larger than <paramref name="item"/> or, if
        /// there is no larger element, the bitwise complement of <see cref="Count"/>.
        /// </returns>
        public int BinarySearch(T item)
        {
            return BinarySearch(0, Count, item);
        }

        /// <summary>
        /// Clears the array. This is the equivalent to using <see cref="Resize(int)"/>
        /// with a size of <c>0</c>
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        public void Clear()
        {
            _underlyingArray.Clear();
        }

        /// <summary>
        /// Returns <see langword="true"/> if the array contains the given value.
        /// </summary>
        /// <example>
        /// <code>
        /// var arr = new Godot.Collections.Array&lt;string&gt; { "inside", "7" };
        /// GD.Print(arr.Contains("inside")); // True
        /// GD.Print(arr.Contains("outside")); // False
        /// GD.Print(arr.Contains(7)); // False
        /// GD.Print(arr.Contains("7")); // True
        /// </code>
        /// </example>
        /// <param name="item">The item to look for.</param>
        /// <returns>Whether or not this array contains the given item.</returns>
        public bool Contains(T item) => IndexOf(item) != -1;

        /// <summary>
        /// Copies the elements of this <see cref="Array{T}"/> to the given
        /// C# array, starting at the given index.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="array"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="arrayIndex"/> is less than 0 or greater than the array's size.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// The destination array was not long enough.
        /// </exception>
        /// <param name="array">The C# array to copy to.</param>
        /// <param name="arrayIndex">The index to start at.</param>
        public void CopyTo(T[] array, int arrayIndex)
        {
            if (array == null)
                throw new ArgumentNullException(nameof(array), "Value cannot be null.");

            if (arrayIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(arrayIndex),
                    "Number was less than the array's lower bound in the first dimension.");
            }

            int count = Count;

            if (arrayIndex > array.Length - count)
            {
                throw new ArgumentException(
                    "Destination array was not long enough. Check destIndex and length, and the array's lower bounds.");
            }

            // Span<T> rejects covariant reference arrays. Preserve normal array-store checks.
            if (!typeof(T).IsValueType && array.GetType() != typeof(T[]))
            {
                for (int i = 0; i < count; i++)
                    array[arrayIndex + i] = this[i];
                return;
            }
            CopyElements(array.AsSpan(arrayIndex, count));
        }

        /// <summary>Copies all elements into caller-owned storage and returns the number written.</summary>
        /// <exception cref="ArgumentException">The destination is too short.</exception>
        public unsafe int CopyTo(Span<T> destination)
        {
            int count = Count;
            if (destination.Length < count)
                throw new ArgumentException("The destination is too short.", nameof(destination));
            return CopyElements(destination[..count]);
        }

        private unsafe int CopyElements(Span<T> destination)
        {
            int count = destination.Length;
            if (count == 0)
                return 0;

            var items = _underlyingArray.NativeValue.DangerousSelfRef.Elements;
            ref T first = ref System.Runtime.InteropServices.MemoryMarshal.GetReference(destination);
            if (typeof(T) == typeof(int))
            {
                ref int output = ref Unsafe.As<T, int>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToInt32(items[i]);
            }
            else if (typeof(T) == typeof(long))
            {
                ref long output = ref Unsafe.As<T, long>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToInt64(items[i]);
            }
            else if (typeof(T) == typeof(float))
            {
                ref float output = ref Unsafe.As<T, float>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToFloat32(items[i]);
            }
            else if (typeof(T) == typeof(double))
            {
                ref double output = ref Unsafe.As<T, double>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToFloat64(items[i]);
            }
            else if (typeof(T) == typeof(Vector2))
            {
                ref Vector2 output = ref Unsafe.As<T, Vector2>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToVector2(items[i]);
            }
            else if (typeof(T) == typeof(Vector3))
            {
                ref Vector3 output = ref Unsafe.As<T, Vector3>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToVector3(items[i]);
            }
            else if (typeof(T) == typeof(Color))
            {
                ref Color output = ref Unsafe.As<T, Color>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToColor(items[i]);
            }
            else if (typeof(T) == typeof(bool))
            {
                ref bool output = ref Unsafe.As<T, bool>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToBool(items[i]);
            }
            else if (typeof(T) == typeof(Vector2I))
            {
                ref Vector2I output = ref Unsafe.As<T, Vector2I>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToVector2I(items[i]);
            }
            else if (typeof(T) == typeof(Vector3I))
            {
                ref Vector3I output = ref Unsafe.As<T, Vector3I>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToVector3I(items[i]);
            }
            else if (typeof(T) == typeof(Vector4))
            {
                ref Vector4 output = ref Unsafe.As<T, Vector4>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToVector4(items[i]);
            }
            else if (typeof(T) == typeof(Vector4I))
            {
                ref Vector4I output = ref Unsafe.As<T, Vector4I>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToVector4I(items[i]);
            }
            else if (typeof(T) == typeof(Quaternion))
            {
                ref Quaternion output = ref Unsafe.As<T, Quaternion>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToQuaternion(items[i]);
            }
            else if (typeof(T) == typeof(Rect2))
            {
                ref Rect2 output = ref Unsafe.As<T, Rect2>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToRect2(items[i]);
            }
            else if (typeof(T) == typeof(Rect2I))
            {
                ref Rect2I output = ref Unsafe.As<T, Rect2I>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToRect2I(items[i]);
            }
            else if (typeof(T) == typeof(Plane))
            {
                ref Plane output = ref Unsafe.As<T, Plane>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToPlane(items[i]);
            }
            // Indirect math values are borrowed only during the copy. Writes use the native batch path.
            else if (typeof(T) == typeof(Transform2D))
            {
                ref Transform2D output = ref Unsafe.As<T, Transform2D>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToTransform2D(items[i]);
            }
            else if (typeof(T) == typeof(Basis))
            {
                ref Basis output = ref Unsafe.As<T, Basis>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToBasis(items[i]);
            }
            else if (typeof(T) == typeof(Transform3D))
            {
                ref Transform3D output = ref Unsafe.As<T, Transform3D>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToTransform3D(items[i]);
            }
            else if (typeof(T) == typeof(Projection))
            {
                ref Projection output = ref Unsafe.As<T, Projection>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToProjection(items[i]);
            }
            else if (typeof(T) == typeof(Aabb))
            {
                ref Aabb output = ref Unsafe.As<T, Aabb>(ref first);
                for (int i = 0; i < count; i++)
                    Unsafe.Add(ref output, i) = VariantUtils.ConvertToAabb(items[i]);
            }
            else
            {
                // Object conversion may reenter user code. Reacquire the element on every iteration.
                for (int i = 0; i < count; i++)
                    destination[i] = this[i];
            }
            GC.KeepAlive(this);
            return count;
        }

        /// <summary>
        /// Removes the first occurrence of the specified <paramref name="item"/>
        /// from this <see cref="Array{T}"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The array is read-only.
        /// </exception>
        /// <param name="item">The value to remove.</param>
        /// <returns>A <see langword="bool"/> indicating success or failure.</returns>
        public bool Remove(T item)
        {
            ThrowIfReadOnly();

            int index = IndexOf(item);
            if (index >= 0)
            {
                RemoveAt(index);
                return true;
            }

            return false;
        }

        // IEnumerable<T>

        /// <summary>
        /// Gets an enumerator for this <see cref="Array{T}"/>.
        /// </summary>
        /// <returns>An enumerator.</returns>
        public Enumerator GetEnumerator() => new(this);

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

        /// <summary>Enumerates the original range and checks each live index.</summary>
        public struct Enumerator : IEnumerator<T>
        {
            private readonly Array<T> _owner;
            private readonly int _count;
            private int _index;

            internal Enumerator(Array<T> owner)
            {
                _owner = owner;
                _count = owner.Count;
                _index = 0;
                Current = default!;
            }

            /// <inheritdoc/>
            public T Current { get; private set; }
            object? IEnumerator.Current => Current;

            /// <inheritdoc/>
            [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
            public bool MoveNext()
            {
                if (_index >= _count)
                    return false;
                Current = _owner[_index++];
                return true;
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                _index = _count;
                Current = default!;
            }

            void IEnumerator.Reset() => throw new NotSupportedException();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>
        /// Converts this <see cref="Array{T}"/> to a string.
        /// </summary>
        /// <returns>A string representation of this array.</returns>
        public override string ToString() => _underlyingArray.ToString();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static implicit operator Variant(Array<T> from) => Variant.CreateFrom(from);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static explicit operator Array<T>(Variant from) => from.AsGodotArray<T>();

        private void ThrowIfReadOnly()
        {
            if (IsReadOnly)
            {
                throw new InvalidOperationException("Array instance is read-only.");
            }
        }
    }
}
