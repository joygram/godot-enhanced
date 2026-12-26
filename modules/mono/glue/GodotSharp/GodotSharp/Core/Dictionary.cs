using System;
using System.Collections.Generic;
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Godot.NativeInterop;
using System.Diagnostics;

#nullable enable

namespace Godot.Collections
{
    /// <summary>
    /// Wrapper around Godot's Dictionary class, a dictionary of Variant
    /// typed elements allocated in the engine in C++. Useful when
    /// interfacing with the engine.
    /// </summary>
    [DebuggerTypeProxy(typeof(DictionaryDebugView<Variant, Variant>))]
    [DebuggerDisplay("Count = {Count}")]
    public sealed class Dictionary :
        IDictionary<Variant, Variant>,
        IReadOnlyDictionary<Variant, Variant>,
        IDisposable
    {
        internal godot_dictionary.movable NativeValue;

        private WeakReference<IDisposable>? _registration;

        /// <summary>
        /// Constructs a new empty <see cref="Dictionary"/>.
        /// </summary>
        public Dictionary()
        {
            NativeValue = (godot_dictionary.movable)NativeFuncs.godotsharp_dictionary_new();
            DisposablesTracker.RegisterDisposable(this, ref _registration);
        }

        private Dictionary(godot_dictionary nativeValueToOwn)
        {
            NativeValue = (godot_dictionary.movable)(nativeValueToOwn.IsAllocated ?
                nativeValueToOwn :
                NativeFuncs.godotsharp_dictionary_new());
            DisposablesTracker.RegisterDisposable(this, ref _registration);
        }

        // Explicit name to make it very clear
        internal static Dictionary CreateTakingOwnershipOfDisposableValue(godot_dictionary nativeValueToOwn)
            => new Dictionary(nativeValueToOwn);

        ~Dictionary()
        {
            Dispose(false);
        }

        /// <summary>
        /// Disposes of this <see cref="Dictionary"/>.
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
        /// Returns a copy of the <see cref="Dictionary"/>.
        /// If <paramref name="deep"/> is <see langword="true"/>, a deep copy is performed:
        /// all nested arrays and dictionaries are duplicated and will not be shared with
        /// the original dictionary. If <see langword="false"/>, a shallow copy is made and
        /// references to the original nested arrays and dictionaries are kept, so that
        /// modifying a sub-array or dictionary in the copy will also impact those
        /// referenced in the source dictionary. Note that any <see cref="GodotObject"/> derived
        /// elements will be shallow copied regardless of the <paramref name="deep"/>
        /// setting.
        /// </summary>
        /// <param name="deep">If <see langword="true"/>, performs a deep copy.</param>
        /// <returns>A new Godot Dictionary.</returns>
        public Dictionary Duplicate(bool deep = false)
        {
            godot_dictionary newDictionary;
            var self = (godot_dictionary)NativeValue;
            NativeFuncs.godotsharp_dictionary_duplicate(ref self, deep.ToGodotBool(), out newDictionary);
            return CreateTakingOwnershipOfDisposableValue(newDictionary);
        }

        /// <summary>
        /// Adds entries from <paramref name="dictionary"/> to this dictionary.
        /// By default, duplicate keys are not copied over, unless <paramref name="overwrite"/>
        /// is <see langword="true"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The dictionary is read-only.
        /// </exception>
        /// <param name="dictionary">Dictionary to copy entries from.</param>
        /// <param name="overwrite">If duplicate keys should be copied over as well.</param>
        public void Merge(Dictionary dictionary, bool overwrite = false)
        {
            ThrowIfReadOnly();

            var self = (godot_dictionary)NativeValue;
            var other = (godot_dictionary)dictionary.NativeValue;
            NativeFuncs.godotsharp_dictionary_merge(ref self, in other, overwrite.ToGodotBool());
        }

        /// <summary>
        /// Compares this <see cref="Dictionary"/> against the <paramref name="other"/>
        /// <see cref="Dictionary"/> recursively. Returns <see langword="true"/> if the
        /// two dictionaries contain the same keys and values. The order of the entries
        /// does not matter.
        /// otherwise.
        /// </summary>
        /// <param name="other">The other dictionary to compare against.</param>
        /// <returns>
        /// <see langword="true"/> if the dictionaries contain the same keys and values,
        /// <see langword="false"/> otherwise.
        /// </returns>
        public bool RecursiveEqual(Dictionary other)
        {
            var self = (godot_dictionary)NativeValue;
            var otherVariant = (godot_dictionary)other.NativeValue;
            return NativeFuncs.godotsharp_dictionary_recursive_equal(ref self, otherVariant).ToBool();
        }

        // IDictionary

        /// <summary>
        /// Gets the collection of keys in this <see cref="Dictionary"/>.
        /// </summary>
        public ICollection<Variant> Keys
        {
            get
            {
                godot_array keysArray;
                var self = (godot_dictionary)NativeValue;
                NativeFuncs.godotsharp_dictionary_keys(ref self, out keysArray);
                return Array.CreateTakingOwnershipOfDisposableValue(keysArray);
            }
        }

        /// <summary>
        /// Gets the collection of elements in this <see cref="Dictionary"/>.
        /// </summary>
        public ICollection<Variant> Values
        {
            get
            {
                godot_array valuesArray;
                var self = (godot_dictionary)NativeValue;
                NativeFuncs.godotsharp_dictionary_values(ref self, out valuesArray);
                return Array.CreateTakingOwnershipOfDisposableValue(valuesArray);
            }
        }

        IEnumerable<Variant> IReadOnlyDictionary<Variant, Variant>.Keys => Keys;

        IEnumerable<Variant> IReadOnlyDictionary<Variant, Variant>.Values => Values;

        // A copied value enumerator must never return another enumeration's snapshot.
        internal sealed class KeySnapshot
        {
            [ThreadStatic] private static KeySnapshot? _spare;
            internal readonly Array Keys;
            internal long Generation;

            private KeySnapshot(Array keys) => Keys = keys;

            internal static KeySnapshot Rent(Dictionary source, bool includeValues)
            {
                var snapshot = _spare;
                _spare = null;
                var self = (godot_dictionary)source.NativeValue;
                if (snapshot == null || !snapshot.Keys.NativeValue.DangerousSelfRef.IsAllocated)
                {
                    // Dictionary.keys() preserves the key type. Scratch must always be
                    // untyped to hold arbitrary key/value pairs and clear them to Nil.
                    if (includeValues)
                        return new KeySnapshot(Array.CreateTakingOwnershipOfDisposableValue(source.SnapshotPairs()));
                    snapshot = new KeySnapshot(new Array());
                }

                bool ok = NativeFuncs.godotsharp_dictionary_refill(self,
                    ref snapshot.Keys.NativeValue.DangerousSelfRef, includeValues.ToGodotBool()).ToBool();
                GC.KeepAlive(source);
                if (!ok)
                {
                    snapshot.Keys.Dispose();
                    throw new InvalidOperationException("Unable to refill dictionary snapshot.");
                }
                return snapshot;
            }

            internal void Release(long generation)
            {
                if (System.Threading.Interlocked.CompareExchange(ref Generation, generation + 1, generation) != generation)
                    return;
                if (_spare != null || !Keys.NativeValue.DangerousSelfRef.IsAllocated || Keys.Count > 1024)
                {
                    Keys.Dispose();
                    return;
                }
                // Drop every native reference, but keep bounded storage for the next traversal.
                var scratch = (godot_array)Keys.NativeValue;
                NativeFuncs.godotsharp_array_fill(ref scratch, default);
                _spare = this;
            }
        }

        internal struct KeyCursor
        {
            private KeySnapshot? _snapshot;
            private readonly long _generation;
            private readonly int _count;
            internal readonly bool HasValues;
            private int _index;

            internal KeyCursor(Dictionary source)
            {
                // Only frozen dictionaries can reuse values between MoveNext calls.
                HasValues = source.IsReadOnly;
                _snapshot = KeySnapshot.Rent(source, HasValues);
                _generation = _snapshot.Generation;
                _count = _snapshot.Keys.Count;
                _index = 0;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal bool Next([NotNullWhen(true)] out Array? keys, out int index)
            {
                index = _index;
                if (index >= _count || _snapshot == null || _snapshot.Generation != _generation ||
                    !_snapshot.Keys.NativeValue.DangerousSelfRef.IsAllocated)
                {
                    keys = null;
                    return false;
                }
                keys = _snapshot.Keys;
                _index += HasValues ? 2 : 1;
                return true;
            }

            internal void Dispose()
            {
                _snapshot?.Release(_generation);
                _snapshot = null;
            }
        }

        /// <summary>
        /// Returns the value at the given <paramref name="key"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The property is assigned and the dictionary is read-only.
        /// </exception>
        /// <exception cref="KeyNotFoundException">
        /// The property is retrieved and an entry for <paramref name="key"/>
        /// does not exist in the dictionary.
        /// </exception>
        /// <value>The value at the given <paramref name="key"/>.</value>
        public Variant this[Variant key]
        {
            get
            {
                var self = (godot_dictionary)NativeValue;

                if (NativeFuncs.godotsharp_dictionary_try_get_value(ref self,
                        (godot_variant)key.NativeVar, out godot_variant value).ToBool())
                {
                    return Variant.CreateTakingOwnershipOfDisposableValue(value);
                }
                else
                {
                    throw new KeyNotFoundException();
                }
            }
            set
            {
                ThrowIfReadOnly();

                var self = (godot_dictionary)NativeValue;
                NativeFuncs.godotsharp_dictionary_set_value(ref self,
                    (godot_variant)key.NativeVar, (godot_variant)value.NativeVar);
            }
        }

        /// <summary>
        /// Adds an value <paramref name="value"/> at key <paramref name="key"/>
        /// to this <see cref="Dictionary"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The dictionary is read-only.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// An entry for <paramref name="key"/> already exists in the dictionary.
        /// </exception>
        /// <param name="key">The key at which to add the value.</param>
        /// <param name="value">The value to add.</param>
        public void Add(Variant key, Variant value)
        {
            ThrowIfReadOnly();

            var variantKey = (godot_variant)key.NativeVar;
            var self = (godot_dictionary)NativeValue;

            godot_variant variantValue = (godot_variant)value.NativeVar;
            if (!NativeFuncs.godotsharp_dictionary_try_add(ref self, variantKey, variantValue).ToBool())
                throw new ArgumentException("An element with the same key already exists.", nameof(key));
        }

        void ICollection<KeyValuePair<Variant, Variant>>.Add(KeyValuePair<Variant, Variant> item)
            => Add(item.Key, item.Value);

        /// <summary>
        /// Clears the dictionary, removing all entries from it.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The dictionary is read-only.
        /// </exception>
        public void Clear()
        {
            ThrowIfReadOnly();

            var self = (godot_dictionary)NativeValue;
            NativeFuncs.godotsharp_dictionary_clear(ref self);
        }

        /// <summary>
        /// Checks if this <see cref="Dictionary"/> contains the given key.
        /// </summary>
        /// <param name="key">The key to look for.</param>
        /// <returns>Whether or not this dictionary contains the given key.</returns>
        public bool ContainsKey(Variant key)
        {
            var self = (godot_dictionary)NativeValue;
            return NativeFuncs.godotsharp_dictionary_contains_key(ref self, (godot_variant)key.NativeVar).ToBool();
        }

        bool ICollection<KeyValuePair<Variant, Variant>>.Contains(KeyValuePair<Variant, Variant> item)
        {
            godot_variant variantKey = (godot_variant)item.Key.NativeVar;
            var self = (godot_dictionary)NativeValue;
            bool found = NativeFuncs.godotsharp_dictionary_try_get_value(ref self,
                variantKey, out godot_variant retValue).ToBool();

            using (retValue)
            {
                if (!found)
                    return false;

                godot_variant variantValue = (godot_variant)item.Value.NativeVar;
                return NativeFuncs.godotsharp_variant_equals(variantValue, retValue).ToBool();
            }
        }

        /// <summary>
        /// Removes an element from this <see cref="Dictionary"/> by key.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The dictionary is read-only.
        /// </exception>
        /// <param name="key">The key of the element to remove.</param>
        public bool Remove(Variant key)
        {
            ThrowIfReadOnly();

            var self = (godot_dictionary)NativeValue;
            return NativeFuncs.godotsharp_dictionary_remove_key(ref self, (godot_variant)key.NativeVar).ToBool();
        }

        bool ICollection<KeyValuePair<Variant, Variant>>.Remove(KeyValuePair<Variant, Variant> item)
        {
            ThrowIfReadOnly();

            godot_variant variantKey = (godot_variant)item.Key.NativeVar;
            var self = (godot_dictionary)NativeValue;
            bool found = NativeFuncs.godotsharp_dictionary_try_get_value(ref self,
                variantKey, out godot_variant retValue).ToBool();

            using (retValue)
            {
                if (!found)
                    return false;

                godot_variant variantValue = (godot_variant)item.Value.NativeVar;
                if (NativeFuncs.godotsharp_variant_equals(variantValue, retValue).ToBool())
                {
                    return NativeFuncs.godotsharp_dictionary_remove_key(
                        ref self, variantKey).ToBool();
                }

                return false;
            }
        }

        /// <summary>
        /// Returns the number of elements in this <see cref="Dictionary"/>.
        /// This is also known as the size or length of the dictionary.
        /// </summary>
        /// <returns>The number of elements.</returns>
        public int Count
        {
            get
            {
                var self = (godot_dictionary)NativeValue;
                return NativeFuncs.godotsharp_dictionary_count(ref self);
            }
        }

        /// <summary>
        /// Returns <see langword="true"/> if the dictionary is read-only.
        /// See <see cref="MakeReadOnly"/>.
        /// </summary>
        public bool IsReadOnly => NativeValue.DangerousSelfRef.IsReadOnly;

        /// <summary>
        /// Makes the <see cref="Dictionary"/> read-only, i.e. disabled modying of the
        /// dictionary's elements. Does not apply to nested content, e.g. content of
        /// nested dictionaries.
        /// </summary>
        public void MakeReadOnly()
        {
            if (IsReadOnly)
            {
                // Avoid interop call when the dictionary is already read-only.
                return;
            }

            var self = (godot_dictionary)NativeValue;
            NativeFuncs.godotsharp_dictionary_make_read_only(ref self);
        }

        /// <summary>
        /// Gets the value for the given <paramref name="key"/> in the dictionary.
        /// Returns <see langword="true"/> if an entry for the given key exists in
        /// the dictionary; otherwise, returns <see langword="false"/>.
        /// </summary>
        /// <param name="key">The key of the element to get.</param>
        /// <param name="value">The value at the given <paramref name="key"/>.</param>
        /// <returns>If an entry was found for the given <paramref name="key"/>.</returns>
        public bool TryGetValue(Variant key, out Variant value)
        {
            var self = (godot_dictionary)NativeValue;
            bool found = NativeFuncs.godotsharp_dictionary_try_get_value(ref self,
                (godot_variant)key.NativeVar, out godot_variant retValue).ToBool();

            value = found ? Variant.CreateTakingOwnershipOfDisposableValue(retValue) : default;

            return found;
        }

        /// <summary>
        /// Copies a snapshot of all entries in insertion order to caller-owned storage.
        /// Returns the number of entries written. Later mutations do not change the snapshot.
        /// </summary>
        /// <exception cref="ArgumentException">The destination is too short.</exception>
        public int CopyTo(Span<KeyValuePair<Variant, Variant>> destination)
        {
            int count = Count;
            if (destination.Length < count)
                throw new ArgumentException("The destination is too short.", nameof(destination));
            CopyPairs(destination[..count]);
            return count;
        }

        /// <summary>
        /// Copies the elements of this <see cref="Dictionary"/> to the given untyped
        /// <see cref="KeyValuePair{TKey, TValue}"/> array, starting at the given index.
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
        void ICollection<KeyValuePair<Variant, Variant>>.CopyTo(KeyValuePair<Variant, Variant>[] array, int arrayIndex)
        {
            if (array == null)
                throw new ArgumentNullException(nameof(array), "Value cannot be null.");

            if (arrayIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(arrayIndex),
                    "Number was less than the array's lower bound in the first dimension.");

            int count = Count;

            if (arrayIndex > array.Length - count)
                throw new ArgumentException(
                    "Destination array was not long enough. Check destIndex and length, and the array's lower bounds.");

            CopyPairs(array.AsSpan(arrayIndex, count));
        }

        private godot_array SnapshotPairs()
        {
            bool ok = NativeFuncs.godotsharp_dictionary_snapshot((godot_dictionary)NativeValue, out var pairs).ToBool();
            GC.KeepAlive(this);
            if (!ok)
            {
                pairs.Dispose();
                throw new InvalidOperationException("Unable to snapshot dictionary entries.");
            }
            return pairs;
        }

        internal unsafe void CopyPairs<[MustBeVariant] TKey, [MustBeVariant] TValue>(
            Span<KeyValuePair<TKey, TValue>> destination)
        {
            int count = destination.Length;
            if (count == 0)
                return;

            var snapshot = KeySnapshot.Rent(this, true);
            long generation = snapshot.Generation;
            try
            {
                var pairs = (godot_array)snapshot.Keys.NativeValue;
                if (pairs.Size != checked(count * 2))
                    throw new InvalidOperationException("Dictionary changed while copying.");

                var data = pairs.Elements;
                for (int i = 0; i < count; i++)
                    destination[i] = new(VariantUtils.ConvertTo<TKey>(data[2 * i]),
                        VariantUtils.ConvertTo<TValue>(data[2 * i + 1]));
            }
            finally
            {
                snapshot.Release(generation);
            }
        }

        // IEnumerable

        /// <summary>
        /// Gets an enumerator for this <see cref="Dictionary"/>.
        /// </summary>
        /// <returns>An enumerator.</returns>
        public Enumerator GetEnumerator() => new(this);

        IEnumerator<KeyValuePair<Variant, Variant>> IEnumerable<KeyValuePair<Variant, Variant>>.GetEnumerator() => GetEnumerator();

        /// <summary>Enumerates a snapshot of keys with live values. Dispose after use.</summary>
        public struct Enumerator : IEnumerator<KeyValuePair<Variant, Variant>>
        {
            private readonly Dictionary _owner;
            private Dictionary.KeyCursor _cursor;

            internal Enumerator(Dictionary owner)
            {
                _owner = owner;
                _cursor = new Dictionary.KeyCursor(owner);
                Current = default;
            }

            /// <inheritdoc/>
            public KeyValuePair<Variant, Variant> Current { get; private set; }
            object IEnumerator.Current => Current;

            /// <inheritdoc/>
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
            public bool MoveNext()
            {
                while (_cursor.Next(out var keys, out int index))
                {
                    // The cursor validates the generation and bounds of the private snapshot.
                    // A deleted key must not allocate a disposable wrapper just to skip it.
                    keys.GetVariantBorrowElementAtUnchecked(index, out var key);
                    try
                    {
                        if (_cursor.HasValues)
                        {
                            keys.GetVariantBorrowElementAtUnchecked(index + 1, out var value);
                            Current = new(Variant.CreateCopyingBorrowed(key), Variant.CreateCopyingBorrowed(value));
                            return true;
                        }
                        var self = (godot_dictionary)_owner.NativeValue;
                        if (NativeFuncs.godotsharp_dictionary_try_get_value(ref self, key, out var live).ToBool())
                        {
                            Variant managedKey;
                            try
                            {
                                managedKey = Variant.CreateCopyingBorrowed(key);
                            }
                            catch
                            {
                                live.Dispose();
                                throw;
                            }
                            Current = new(managedKey, Variant.CreateTakingOwnershipOfDisposableValue(live));
                            return true;
                        }
                    }
                    finally
                    {
                        GC.KeepAlive(keys);
                        GC.KeepAlive(_owner);
                    }
                }
                Dispose();
                return false;
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                _cursor.Dispose();
                Current = default;
            }

            void IEnumerator.Reset() => throw new NotSupportedException();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>
        /// Converts this <see cref="Dictionary"/> to a string.
        /// </summary>
        /// <returns>A string representation of this dictionary.</returns>
        public override string ToString()
        {
            var self = (godot_dictionary)NativeValue;
            NativeFuncs.godotsharp_dictionary_to_string(ref self, out godot_string str);
            using (str)
                return Marshaling.ConvertStringToManaged(str);
        }

        private void ThrowIfReadOnly()
        {
            if (IsReadOnly)
            {
                throw new InvalidOperationException("Dictionary instance is read-only.");
            }
        }
    }

    internal interface IGenericGodotDictionary
    {
        public Dictionary UnderlyingDictionary { get; }
    }

    /// <summary>
    /// Typed wrapper around Godot's Dictionary class, a dictionary of <typeparamref name="TKey"/>
    /// and <typeparamref name="TValue"/> annotated, Variant typed elements allocated in the engine in C++.
    /// Useful when interfacing with the engine. Otherwise prefer .NET collections
    /// such as <see cref="System.Collections.Generic.Dictionary{TKey, TValue}"/>.
    /// </summary>
    /// <typeparam name="TKey">The type of the dictionary's keys.</typeparam>
    /// <typeparam name="TValue">The type of the dictionary's values.</typeparam>
    /// <remarks>
    /// While the elements are statically annotated to <typeparamref name="TKey"/> and <typeparamref name="TValue"/>,
    /// the underlying dictionary still stores <see cref="Variant"/>, which has the same memory footprint per element
    /// as an untyped <see cref="Dictionary"/>.
    /// </remarks>
    [DebuggerTypeProxy(typeof(DictionaryDebugView<,>))]
    [DebuggerDisplay("Count = {Count}")]
    [SuppressMessage("Design", "CA1001", MessageId = "Types that own disposable fields should be disposable",
            Justification = "Known issue. Requires explicit refcount management to not dispose untyped collections.")]
    public class Dictionary<[MustBeVariant] TKey, [MustBeVariant] TValue> :
        IDictionary<TKey, TValue>,
        IReadOnlyDictionary<TKey, TValue>,
        IGenericGodotDictionary
    {
        private static godot_variant ToVariantFunc(scoped in Dictionary<TKey, TValue> godotDictionary) =>
            VariantUtils.CreateFromDictionary(godotDictionary);

        private static Dictionary<TKey, TValue> FromVariantFunc(in godot_variant variant) =>
            VariantUtils.ConvertToDictionary<TKey, TValue>(variant);

        private void SetTypedForUnderlyingDictionary()
        {
            Marshaling.GetTypedCollectionParameterInfo<TKey>(out var keyVariantType, out var keyClassName, out var keyScriptRef);
            Marshaling.GetTypedCollectionParameterInfo<TValue>(out var valueVariantType, out var valueClassName, out var valueScriptRef);

            var self = (godot_dictionary)NativeValue;

            using (keyScriptRef)
            using (valueScriptRef)
            {
                NativeFuncs.godotsharp_dictionary_set_typed(
                    ref self,
                    (uint)keyVariantType,
                    keyClassName,
                    keyScriptRef,
                    (uint)valueVariantType,
                    valueClassName,
                    valueScriptRef);
            }
        }

        static unsafe Dictionary()
        {
            VariantUtils.GenericConversion<Dictionary<TKey, TValue>>.ToVariantCb = ToVariantFunc;
            VariantUtils.GenericConversion<Dictionary<TKey, TValue>>.FromVariantCb = FromVariantFunc;
        }

        private readonly Dictionary _underlyingDict;

        Dictionary IGenericGodotDictionary.UnderlyingDictionary => _underlyingDict;

        internal ref godot_dictionary.movable NativeValue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref _underlyingDict.NativeValue;
        }

        /// <summary>
        /// Constructs a new empty <see cref="Dictionary{TKey, TValue}"/>.
        /// </summary>
        /// <returns>A new Godot Dictionary.</returns>
        public Dictionary()
        {
            _underlyingDict = new Dictionary();
            SetTypedForUnderlyingDictionary();
        }

        /// <summary>
        /// Constructs a new <see cref="Dictionary{TKey, TValue}"/> from the given dictionary's elements.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="dictionary"/> is <see langword="null"/>.
        /// </exception>
        /// <param name="dictionary">The dictionary to construct from.</param>
        /// <returns>A new Godot Dictionary.</returns>
        public Dictionary(IDictionary<TKey, TValue> dictionary)
        {
            ArgumentNullException.ThrowIfNull(dictionary);

            _underlyingDict = new Dictionary();
            SetTypedForUnderlyingDictionary();

            // A typed wrapper may wrap an untyped dictionary. Let Godot validate the
            // native types before bypassing the managed conversion for each entry.
            if (dictionary is Dictionary<TKey, TValue> source)
            {
                var self = (godot_dictionary)_underlyingDict.NativeValue;
                bool copied = NativeFuncs.godotsharp_dictionary_try_assign(ref self,
                    (godot_dictionary)source._underlyingDict.NativeValue).ToBool();
                GC.KeepAlive(source);
                GC.KeepAlive(this);
                if (copied)
                    return;
            }

            foreach (KeyValuePair<TKey, TValue> entry in dictionary)
                Add(entry.Key, entry.Value);
        }

        /// <summary>
        /// Constructs a new <see cref="Dictionary{TKey, TValue}"/> from the given dictionary's elements.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        /// The <paramref name="dictionary"/> is <see langword="null"/>.
        /// </exception>
        /// <param name="dictionary">The dictionary to construct from.</param>
        /// <returns>A new Godot Dictionary.</returns>
        public Dictionary(Dictionary dictionary)
        {
            ArgumentNullException.ThrowIfNull(dictionary);

            _underlyingDict = dictionary;
        }

        // Explicit name to make it very clear
        internal static Dictionary<TKey, TValue> CreateTakingOwnershipOfDisposableValue(
            godot_dictionary nativeValueToOwn)
            => new Dictionary<TKey, TValue>(Dictionary.CreateTakingOwnershipOfDisposableValue(nativeValueToOwn));

        /// <summary>
        /// Converts this typed <see cref="Dictionary{TKey, TValue}"/> to an untyped <see cref="Dictionary"/>.
        /// </summary>
        /// <param name="from">The typed dictionary to convert.</param>
        /// <returns>A new Godot Dictionary, or <see langword="null"/> if <see paramref="from"/> was null.</returns>
        [return: NotNullIfNotNull("from")]
        public static explicit operator Dictionary?(Dictionary<TKey, TValue>? from)
        {
            return from?._underlyingDict;
        }

        /// <summary>
        /// Returns a copy of the <see cref="Dictionary{TKey, TValue}"/>.
        /// If <paramref name="deep"/> is <see langword="true"/>, a deep copy is performed:
        /// all nested arrays and dictionaries are duplicated and will not be shared with
        /// the original dictionary. If <see langword="false"/>, a shallow copy is made and
        /// references to the original nested arrays and dictionaries are kept, so that
        /// modifying a sub-array or dictionary in the copy will also impact those
        /// referenced in the source dictionary. Note that any <see cref="GodotObject"/> derived
        /// elements will be shallow copied regardless of the <paramref name="deep"/>
        /// setting.
        /// </summary>
        /// <param name="deep">If <see langword="true"/>, performs a deep copy.</param>
        /// <returns>A new Godot Dictionary.</returns>
        public Dictionary<TKey, TValue> Duplicate(bool deep = false)
        {
            return new Dictionary<TKey, TValue>(_underlyingDict.Duplicate(deep));
        }

        /// <summary>
        /// Adds entries from <paramref name="dictionary"/> to this dictionary.
        /// By default, duplicate keys are not copied over, unless <paramref name="overwrite"/>
        /// is <see langword="true"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The dictionary is read-only.
        /// </exception>
        /// <param name="dictionary">Dictionary to copy entries from.</param>
        /// <param name="overwrite">If duplicate keys should be copied over as well.</param>
        public void Merge(Dictionary<TKey, TValue> dictionary, bool overwrite = false)
        {
            _underlyingDict.Merge(dictionary._underlyingDict, overwrite);
        }

        /// <summary>
        /// Compares this <see cref="Dictionary{TKey, TValue}"/> against the <paramref name="other"/>
        /// <see cref="Dictionary{TKey, TValue}"/> recursively. Returns <see langword="true"/> if the
        /// two dictionaries contain the same keys and values. The order of the entries does not matter.
        /// otherwise.
        /// </summary>
        /// <param name="other">The other dictionary to compare against.</param>
        /// <returns>
        /// <see langword="true"/> if the dictionaries contain the same keys and values,
        /// <see langword="false"/> otherwise.
        /// </returns>
        public bool RecursiveEqual(Dictionary<TKey, TValue> other)
        {
            return _underlyingDict.RecursiveEqual(other._underlyingDict);
        }

        // IDictionary<TKey, TValue>

        /// <summary>
        /// Returns the value at the given <paramref name="key"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The property is assigned and the dictionary is read-only.
        /// </exception>
        /// <exception cref="KeyNotFoundException">
        /// The property is retrieved and an entry for <paramref name="key"/>
        /// does not exist in the dictionary.
        /// </exception>
        /// <value>The value at the given <paramref name="key"/>.</value>
        public TValue this[TKey key]
        {
            get
            {
                using var variantKey = new VariantUtils.Input<TKey>(key);
                var self = (godot_dictionary)_underlyingDict.NativeValue;

                if (NativeFuncs.godotsharp_dictionary_try_get_value(ref self,
                        variantKey.Value, out godot_variant value).ToBool())
                {
                    return VariantUtils.TakeResult<TValue>(ref value);
                }
                else
                {
                    throw new KeyNotFoundException();
                }
            }
            set
            {
                ThrowIfReadOnly();

                using var variantKey = new VariantUtils.Input<TKey>(key);
                using var variantValue = new VariantUtils.Input<TValue>(value);
                var self = (godot_dictionary)_underlyingDict.NativeValue;
                NativeFuncs.godotsharp_dictionary_set_value(ref self,
                    variantKey.Value, variantValue.Value);
            }
        }

        /// <summary>
        /// Gets the collection of keys in this <see cref="Dictionary{TKey, TValue}"/>.
        /// </summary>
        public ICollection<TKey> Keys
        {
            get
            {
                godot_array keyArray;
                var self = (godot_dictionary)_underlyingDict.NativeValue;
                NativeFuncs.godotsharp_dictionary_keys(ref self, out keyArray);
                return Array<TKey>.CreateTakingOwnershipOfDisposableValue(keyArray);
            }
        }

        /// <summary>
        /// Gets the collection of elements in this <see cref="Dictionary{TKey, TValue}"/>.
        /// </summary>
        public ICollection<TValue> Values
        {
            get
            {
                godot_array valuesArray;
                var self = (godot_dictionary)_underlyingDict.NativeValue;
                NativeFuncs.godotsharp_dictionary_values(ref self, out valuesArray);
                return Array<TValue>.CreateTakingOwnershipOfDisposableValue(valuesArray);
            }
        }

        IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => Keys;

        IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => Values;

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private bool TryReadPair(Array keys, int index, out KeyValuePair<TKey, TValue> pair)
        {
            keys.GetVariantBorrowElementAtUnchecked(index, out godot_variant key);
            var self = (godot_dictionary)_underlyingDict.NativeValue;
            bool found = NativeFuncs.godotsharp_dictionary_try_get_value(ref self, key, out godot_variant value).ToBool();
            GC.KeepAlive(_underlyingDict);
            if (!found)
            {
                GC.KeepAlive(keys);
                pair = default;
                return false;
            }
            try
            {
                pair = new(VariantUtils.ConvertTo<TKey>(key), VariantUtils.TakeResult<TValue>(ref value));
                return true;
            }
            finally
            {
                // Key conversion may throw before the owned result is consumed.
                value.Dispose();
                GC.KeepAlive(keys);
            }
        }

        /// <summary>
        /// Adds an object <paramref name="value"/> at key <paramref name="key"/>
        /// to this <see cref="Dictionary{TKey, TValue}"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The dictionary is read-only.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// An element with the same <paramref name="key"/> already exists.
        /// </exception>
        /// <param name="key">The key at which to add the object.</param>
        /// <param name="value">The object to add.</param>
        public void Add(TKey key, TValue value)
        {
            ThrowIfReadOnly();

            using var variantKey = new VariantUtils.Input<TKey>(key);
            var self = (godot_dictionary)_underlyingDict.NativeValue;

            using var variantValue = new VariantUtils.Input<TValue>(value);
            if (!NativeFuncs.godotsharp_dictionary_try_add(ref self, variantKey.Value, variantValue.Value).ToBool())
                throw new ArgumentException("An element with the same key already exists.", nameof(key));
        }

        /// <summary>
        /// Checks if this <see cref="Dictionary{TKey, TValue}"/> contains the given key.
        /// </summary>
        /// <param name="key">The key to look for.</param>
        /// <returns>Whether or not this dictionary contains the given key.</returns>
        public bool ContainsKey(TKey key)
        {
            using var variantKey = new VariantUtils.Input<TKey>(key);
            var self = (godot_dictionary)_underlyingDict.NativeValue;
            return NativeFuncs.godotsharp_dictionary_contains_key(ref self, variantKey.Value).ToBool();
        }

        /// <summary>
        /// Removes an element from this <see cref="Dictionary{TKey, TValue}"/> by key.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The dictionary is read-only.
        /// </exception>
        /// <param name="key">The key of the element to remove.</param>
        public bool Remove(TKey key)
        {
            ThrowIfReadOnly();

            using var variantKey = new VariantUtils.Input<TKey>(key);
            var self = (godot_dictionary)_underlyingDict.NativeValue;
            return NativeFuncs.godotsharp_dictionary_remove_key(ref self, variantKey.Value).ToBool();
        }

        /// <summary>
        /// Gets the value for the given <paramref name="key"/> in the dictionary.
        /// Returns <see langword="true"/> if an entry for the given key exists in
        /// the dictionary; otherwise, returns <see langword="false"/>.
        /// </summary>
        /// <param name="key">The key of the element to get.</param>
        /// <param name="value">The value at the given <paramref name="key"/>.</param>
        /// <returns>If an entry was found for the given <paramref name="key"/>.</returns>
        public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value)
        {
            using var variantKey = new VariantUtils.Input<TKey>(key);
            var self = (godot_dictionary)_underlyingDict.NativeValue;
            bool found = NativeFuncs.godotsharp_dictionary_try_get_value(ref self,
                variantKey.Value, out godot_variant retValue).ToBool();

            value = found ? VariantUtils.TakeResult<TValue>(ref retValue) : default;

            return found;
        }

        // ICollection<KeyValuePair<TKey, TValue>>

        /// <summary>
        /// Returns the number of elements in this <see cref="Dictionary{TKey, TValue}"/>.
        /// This is also known as the size or length of the dictionary.
        /// </summary>
        /// <returns>The number of elements.</returns>
        public int Count => _underlyingDict.Count;

        /// <summary>
        /// Returns <see langword="true"/> if the dictionary is read-only.
        /// See <see cref="MakeReadOnly"/>.
        /// </summary>
        public bool IsReadOnly => _underlyingDict.IsReadOnly;

        /// <summary>
        /// Makes the <see cref="Dictionary{TKey, TValue}"/> read-only, i.e. disabled
        /// modying of the dictionary's elements. Does not apply to nested content,
        /// e.g. content of nested dictionaries.
        /// </summary>
        public void MakeReadOnly()
        {
            _underlyingDict.MakeReadOnly();
        }

        void ICollection<KeyValuePair<TKey, TValue>>.Add(KeyValuePair<TKey, TValue> item)
            => Add(item.Key, item.Value);

        /// <summary>
        /// Clears the dictionary, removing all entries from it.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The dictionary is read-only.
        /// </exception>
        public void Clear() => _underlyingDict.Clear();

        bool ICollection<KeyValuePair<TKey, TValue>>.Contains(KeyValuePair<TKey, TValue> item)
        {
            using var variantKey = new VariantUtils.Input<TKey>(item.Key);
            var self = (godot_dictionary)_underlyingDict.NativeValue;
            bool found = NativeFuncs.godotsharp_dictionary_try_get_value(ref self,
                variantKey.Value, out godot_variant retValue).ToBool();

            using (retValue)
            {
                if (!found)
                    return false;

                using var variantValue = new VariantUtils.Input<TValue>(item.Value);
                return NativeFuncs.godotsharp_variant_equals(variantValue.Value, retValue).ToBool();
            }
        }

        /// <summary>
        /// Copies a snapshot of all entries in insertion order to caller-owned storage.
        /// Returns the number of entries written. Later mutations do not change the snapshot.
        /// </summary>
        /// <exception cref="ArgumentException">The destination is too short.</exception>
        public int CopyTo(Span<KeyValuePair<TKey, TValue>> destination)
        {
            int count = Count;
            if (destination.Length < count)
                throw new ArgumentException("The destination is too short.", nameof(destination));
            _underlyingDict.CopyPairs(destination[..count]);
            return count;
        }

        /// <summary>
        /// Copies the elements of this <see cref="Dictionary{TKey, TValue}"/> to the given
        /// untyped C# array, starting at the given index.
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
        void ICollection<KeyValuePair<TKey, TValue>>.CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex)
        {
            if (array == null)
                throw new ArgumentNullException(nameof(array), "Value cannot be null.");

            if (arrayIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(arrayIndex),
                    "Number was less than the array's lower bound in the first dimension.");

            int count = Count;

            if (arrayIndex > array.Length - count)
                throw new ArgumentException(
                    "Destination array was not long enough. Check destIndex and length, and the array's lower bounds.");

            _underlyingDict.CopyPairs(array.AsSpan(arrayIndex, count));
        }

        bool ICollection<KeyValuePair<TKey, TValue>>.Remove(KeyValuePair<TKey, TValue> item)
        {
            ThrowIfReadOnly();

            using var variantKey = new VariantUtils.Input<TKey>(item.Key);
            var self = (godot_dictionary)_underlyingDict.NativeValue;
            bool found = NativeFuncs.godotsharp_dictionary_try_get_value(ref self,
                variantKey.Value, out godot_variant retValue).ToBool();

            using (retValue)
            {
                if (!found)
                    return false;

                using var variantValue = new VariantUtils.Input<TValue>(item.Value);
                if (NativeFuncs.godotsharp_variant_equals(variantValue.Value, retValue).ToBool())
                {
                    return NativeFuncs.godotsharp_dictionary_remove_key(
                        ref self, variantKey.Value).ToBool();
                }

                return false;
            }
        }

        // IEnumerable<KeyValuePair<TKey, TValue>>

        /// <summary>
        /// Gets an enumerator for this <see cref="Dictionary{TKey, TValue}"/>.
        /// </summary>
        /// <returns>An enumerator.</returns>
        public Enumerator GetEnumerator() => new(this);

        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() => GetEnumerator();

        /// <summary>Enumerates a snapshot of keys with live values. Dispose after use.</summary>
        public struct Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>
        {
            private readonly Dictionary<TKey, TValue> _owner;
            private Dictionary.KeyCursor _cursor;

            internal Enumerator(Dictionary<TKey, TValue> owner)
            {
                _owner = owner;
                _cursor = new Dictionary.KeyCursor(owner._underlyingDict);
                Current = default;
            }

            /// <inheritdoc/>
            public KeyValuePair<TKey, TValue> Current { get; private set; }
            object IEnumerator.Current => Current;

            /// <inheritdoc/>
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
            public bool MoveNext()
            {
                while (_cursor.Next(out var keys, out int index))
                {
                    if (_cursor.HasValues)
                    {
                        keys.GetVariantBorrowElementAtUnchecked(index, out var key);
                        keys.GetVariantBorrowElementAtUnchecked(index + 1, out var value);
                        Current = new(VariantUtils.ConvertTo<TKey>(key), VariantUtils.ConvertTo<TValue>(value));
                        GC.KeepAlive(keys);
                        return true;
                    }
                    if (_owner.TryReadPair(keys, index, out var pair))
                    {
                        Current = pair;
                        return true;
                    }
                }
                Dispose();
                return false;
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                _cursor.Dispose();
                Current = default;
            }

            void IEnumerator.Reset() => throw new NotSupportedException();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>
        /// Converts this <see cref="Dictionary{TKey, TValue}"/> to a string.
        /// </summary>
        /// <returns>A string representation of this dictionary.</returns>
        public override string ToString() => _underlyingDict.ToString();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static implicit operator Variant(Dictionary<TKey, TValue> from) => Variant.CreateFrom(from);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static explicit operator Dictionary<TKey, TValue>(Variant from) =>
            from.AsGodotDictionary<TKey, TValue>();

        private void ThrowIfReadOnly()
        {
            if (IsReadOnly)
            {
                throw new InvalidOperationException("Dictionary instance is read-only.");
            }
        }
    }
}
