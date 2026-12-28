#pragma warning disable CA1707 // Identifiers should not contain underscores

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Godot.Collections;
using Array = System.Array;

// ReSharper disable InconsistentNaming

// We want to use full name qualifiers here even if redundant for clarity
// ReSharper disable RedundantNameQualifier

#nullable enable

namespace Godot.NativeInterop
{
    public static class Marshaling
    {
        public static ulong RefCountOffset { get; set; }
        public static ulong CapacityOffset { get; set; } = RefCountOffset + (ulong)IntPtr.Size;
        public static ulong SizeOffset { get; set; } = CapacityOffset + (ulong)IntPtr.Size;
        public static ulong DataOffset { get; set; } = SizeOffset + (ulong)IntPtr.Size;

        public static void Initialize()
        {
            NativeFuncs.godotsharp_initialize_marshaling_information(out ulong refCountOffset, out ulong capacityOffset, out ulong sizeOffset, out ulong dataOffset);
            RefCountOffset = refCountOffset;
            CapacityOffset = capacityOffset;
            SizeOffset = sizeOffset;
            DataOffset = dataOffset;
        }

        internal static Variant.Type ConvertManagedTypeToVariantType(Type type, out bool r_nil_is_variant)
        {
            r_nil_is_variant = false;

            switch (Type.GetTypeCode(type))
            {
                case TypeCode.Boolean:
                    return Variant.Type.Bool;
                case TypeCode.Char:
                    return Variant.Type.Int;
                case TypeCode.SByte:
                    return Variant.Type.Int;
                case TypeCode.Int16:
                    return Variant.Type.Int;
                case TypeCode.Int32:
                    return Variant.Type.Int;
                case TypeCode.Int64:
                    return Variant.Type.Int;
                case TypeCode.Byte:
                    return Variant.Type.Int;
                case TypeCode.UInt16:
                    return Variant.Type.Int;
                case TypeCode.UInt32:
                    return Variant.Type.Int;
                case TypeCode.UInt64:
                    return Variant.Type.Int;
                case TypeCode.Single:
                    return Variant.Type.Float;
                case TypeCode.Double:
                    return Variant.Type.Float;
                case TypeCode.String:
                    return Variant.Type.String;
                default:
                {
                    if (type == typeof(Vector2))
                        return Variant.Type.Vector2;

                    if (type == typeof(Vector2I))
                        return Variant.Type.Vector2I;

                    if (type == typeof(Rect2))
                        return Variant.Type.Rect2;

                    if (type == typeof(Rect2I))
                        return Variant.Type.Rect2I;

                    if (type == typeof(Transform2D))
                        return Variant.Type.Transform2D;

                    if (type == typeof(Vector3))
                        return Variant.Type.Vector3;

                    if (type == typeof(Vector3I))
                        return Variant.Type.Vector3I;

                    if (type == typeof(Vector4))
                        return Variant.Type.Vector4;

                    if (type == typeof(Vector4I))
                        return Variant.Type.Vector4I;

                    if (type == typeof(Basis))
                        return Variant.Type.Basis;

                    if (type == typeof(Quaternion))
                        return Variant.Type.Quaternion;

                    if (type == typeof(Transform3D))
                        return Variant.Type.Transform3D;

                    if (type == typeof(Projection))
                        return Variant.Type.Projection;

                    if (type == typeof(Aabb))
                        return Variant.Type.Aabb;

                    if (type == typeof(Color))
                        return Variant.Type.Color;

                    if (type == typeof(Plane))
                        return Variant.Type.Plane;

                    if (type == typeof(Callable))
                        return Variant.Type.Callable;

                    if (type == typeof(Signal))
                        return Variant.Type.Signal;

                    if (type.IsEnum)
                        return Variant.Type.Int;

                    if (type.IsArray || type.IsSZArray)
                    {
                        if (type == typeof(byte[]))
                            return Variant.Type.PackedByteArray;

                        if (type == typeof(int[]))
                            return Variant.Type.PackedInt32Array;

                        if (type == typeof(long[]))
                            return Variant.Type.PackedInt64Array;

                        if (type == typeof(float[]))
                            return Variant.Type.PackedFloat32Array;

                        if (type == typeof(double[]))
                            return Variant.Type.PackedFloat64Array;

                        if (type == typeof(string[]))
                            return Variant.Type.PackedStringArray;

                        if (type == typeof(Vector2[]))
                            return Variant.Type.PackedVector2Array;

                        if (type == typeof(Vector3[]))
                            return Variant.Type.PackedVector3Array;

                        if (type == typeof(Vector4[]))
                            return Variant.Type.PackedVector4Array;

                        if (type == typeof(Color[]))
                            return Variant.Type.PackedColorArray;

                        if (type == typeof(StringName[]))
                            return Variant.Type.Array;

                        if (type == typeof(NodePath[]))
                            return Variant.Type.Array;

                        if (type == typeof(Rid[]))
                            return Variant.Type.Array;

                        if (typeof(GodotObject[]).IsAssignableFrom(type))
                            return Variant.Type.Array;
                    }
                    else if (type.IsGenericType)
                    {
                        if (typeof(GodotObject).IsAssignableFrom(type))
                            return Variant.Type.Object;

                        // We use `IsAssignableFrom` with our helper interfaces to detect generic Godot collections
                        // because `GetGenericTypeDefinition` is not supported in NativeAOT reflection-free mode.

                        if (typeof(IGenericGodotDictionary).IsAssignableFrom(type))
                            return Variant.Type.Dictionary;

                        if (typeof(IGenericGodotArray).IsAssignableFrom(type))
                            return Variant.Type.Array;
                    }
                    else if (type == typeof(Variant))
                    {
                        r_nil_is_variant = true;
                        return Variant.Type.Nil;
                    }
                    else
                    {
                        if (typeof(GodotObject).IsAssignableFrom(type))
                            return Variant.Type.Object;

                        if (typeof(StringName) == type)
                            return Variant.Type.StringName;

                        if (typeof(NodePath) == type)
                            return Variant.Type.NodePath;

                        if (typeof(Rid) == type)
                            return Variant.Type.Rid;

                        if (typeof(Collections.Dictionary) == type)
                            return Variant.Type.Dictionary;

                        if (typeof(Collections.Array) == type)
                            return Variant.Type.Array;
                    }

                    break;
                }
            }

            // Unknown
            return Variant.Type.Nil;
        }

        // Cache only CLR facts. Script references and native names belong to the current load.
        private static class CollectionElement<T>
        {
            internal static readonly Variant.Type Kind = ConvertManagedTypeToVariantType(typeof(T), out _);
            internal static readonly bool NeedsScript = Kind == Variant.Type.Object && !GodotObject.IsNativeClass(typeof(T));
        }

        internal static void GetTypedCollectionParameterInfo<T>(
            out Variant.Type variantType,
            out godot_string_name className,
            out godot_ref script)
        {
            variantType = CollectionElement<T>.Kind;

            if (variantType != Variant.Type.Object)
            {
                className = default;
                script = default;
                return;
            }

            godot_ref scriptRef = default;

            if (CollectionElement<T>.NeedsScript)
            {
                unsafe
                {
                    Godot.Bridge.ScriptManagerBridge.GetOrLoadOrCreateScriptForType(typeof(T), &scriptRef);
                }

                // Don't call GodotObject.InternalGetClassNativeBaseName here!
                // godot_dictionary_set_typed and godot_array_set_typed will call CSharpScript::get_instance_base_type
                // when a script is passed, because this is better for performance than using reflection to find the
                // native base type.
                className = default;
            }
            else
            {
                StringName? nativeBaseName = GodotObject.InternalGetClassNativeBaseName(typeof(T));
                className = nativeBaseName != null ? (godot_string_name)nativeBaseName.NativeValue : default;
            }

            script = scriptRef;
        }

        // String

        public static unsafe godot_string ConvertStringToNative(string? p_mono_string)
        {
            if (string.IsNullOrEmpty(p_mono_string))
                return new godot_string();

            fixed (char* methodChars = p_mono_string)
            {
                NativeFuncs.godotsharp_string_new_with_utf16_length(out godot_string dest, methodChars, p_mono_string.Length);
                return dest;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe string ConvertStringToManaged(in godot_string p_string)
        {
            int size = p_string.Size;
            if (size <= 1)
                return string.Empty;

            var scalars = new ReadOnlySpan<uint>((void*)p_string.Buffer, size - 1);
            return scalars.Length <= 128 ? DecodeShortString(scalars) : DecodeLongString(scalars);
        }

        // One pass for short strings, with at most 512 bytes of stack storage.
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static string DecodeShortString(ReadOnlySpan<uint> scalars)
        {
            Span<char> buffer = stackalloc char[scalars.Length * 2];
            int written = DecodeScalars(buffer, scalars);
            return new string(buffer[..written]);
        }

        private static string DecodeLongString(ReadOnlySpan<uint> scalars)
        {
            int units = scalars.Length;
            foreach (uint scalar in scalars)
            {
                if (scalar > char.MaxValue && System.Text.Rune.IsValid(scalar))
                    units = checked(units + 1);
            }
            return string.Create(units, scalars, static (output, input) => DecodeScalars(output, input));
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static int DecodeScalars(Span<char> output, ReadOnlySpan<uint> scalars)
        {
            int index = 0;
            foreach (uint scalar in scalars)
            {
                if (scalar <= char.MaxValue && !char.IsSurrogate((char)scalar))
                    output[index++] = (char)scalar;
                else if (System.Text.Rune.TryCreate(scalar, out var rune))
                    index += rune.EncodeToUtf16(output[index..]);
                else
                    output[index++] = (char)System.Text.Rune.ReplacementChar.Value;
            }
            return index;
        }

        // Callable

        public static godot_callable ConvertCallableToNative(scoped in Callable p_managed_callable)
        {
            if (p_managed_callable.Delegate != null)
            {
                IntPtr objectPtr = p_managed_callable.Target != null ?
                    GodotObject.GetPtr(p_managed_callable.Target) :
                    IntPtr.Zero;

                // A disposed target throws above, before a handle is allocated.
                var gcHandle = CustomGCHandle.AllocStrong(p_managed_callable.Delegate);
                unsafe
                {
                    try
                    {
                        NativeFuncs.godotsharp_callable_new_with_delegate(
                            GCHandle.ToIntPtr(gcHandle), (IntPtr)p_managed_callable.Trampoline,
                            objectPtr, out godot_callable callable);
                        return callable;
                    }
                    catch
                    {
                        CustomGCHandle.Free(gcHandle);
                        throw;
                    }
                    finally
                    {
                        GC.KeepAlive(p_managed_callable.Target);
                    }
                }
            }
            else
            {
                ulong targetId = p_managed_callable.Target?.GetInstanceId() ?? 0;
                godot_string_name method;

                if (p_managed_callable.Method != null && !p_managed_callable.Method.IsEmpty)
                {
                    var src = (godot_string_name)p_managed_callable.Method.NativeValue;
                    method = NativeFuncs.godotsharp_string_name_new_copy(src);
                }
                else
                {
                    method = default;
                }

                return new godot_callable(method /* Takes ownership of disposable */, targetId);
            }
        }

        public static Callable ConvertCallableToManaged(in godot_callable p_callable)
        {
            if (NativeFuncs.godotsharp_callable_get_data_for_marshalling(p_callable,
                    out IntPtr delegateGCHandle, out IntPtr trampoline,
                    out IntPtr godotObject, out godot_string_name name).ToBool())
            {
                if (delegateGCHandle != IntPtr.Zero)
                {
                    unsafe
                    {
                        return Callable.CreateWithUnsafeTrampoline(
                            (Delegate?)GCHandle.FromIntPtr(delegateGCHandle).Target,
                            (delegate* managed<object, NativeVariantPtrArgs, out godot_variant, void>)trampoline);
                    }
                }

                return new Callable(
                    InteropUtils.UnmanagedGetManaged(godotObject),
                    StringName.CreateTakingOwnershipOfDisposableValue(name));
            }

            // Some other unsupported callable
            return new Callable();
        }

        // Signal

        public static godot_signal ConvertSignalToNative(scoped in Signal p_managed_signal)
        {
            ulong ownerId = p_managed_signal.GetObjectId();
            godot_string_name name;

            if (p_managed_signal.Name != null && !p_managed_signal.Name.IsEmpty)
            {
                var src = (godot_string_name)p_managed_signal.Name.NativeValue;
                name = NativeFuncs.godotsharp_string_name_new_copy(src);
            }
            else
            {
                name = default;
            }

            return new godot_signal(name, ownerId);
        }

        public static Signal ConvertSignalToManaged(in godot_signal p_signal)
        {
            var owner = GodotObject.InstanceFromId(p_signal.ObjectId);
            var name = StringName.CreateTakingOwnershipOfDisposableValue(
                NativeFuncs.godotsharp_string_name_new_copy(p_signal.Name));
            return new Signal(owner, name);
        }

        // Array

        internal static unsafe T[] ConvertNativeGodotArrayToSystemArrayOfGodotObjectType<T>(in godot_array p_array)
            where T : GodotObject
        {
            int length = p_array.Size;
            if (length == 0)
                return Array.Empty<T>();
            var ret = new T[length];

            for (int i = 0; i < length; i++)
                ret[i] = (T)VariantUtils.ConvertToGodotObject(p_array.Elements[i]);

            return ret;
        }

        internal static unsafe StringName[] ConvertNativeGodotArrayToSystemArrayOfStringName(in godot_array p_array)
        {
            int length = p_array.Size;
            if (length == 0)
                return Array.Empty<StringName>();
            var ret = new StringName[length];

            for (int i = 0; i < length; i++)
                ret[i] = VariantUtils.ConvertToStringName(p_array.Elements[i]);

            return ret;
        }

        internal static unsafe NodePath[] ConvertNativeGodotArrayToSystemArrayOfNodePath(in godot_array p_array)
        {
            int length = p_array.Size;
            if (length == 0)
                return Array.Empty<NodePath>();
            var ret = new NodePath[length];

            for (int i = 0; i < length; i++)
                ret[i] = VariantUtils.ConvertToNodePath(p_array.Elements[i]);

            return ret;
        }

        internal static unsafe Rid[] ConvertNativeGodotArrayToSystemArrayOfRid(in godot_array p_array)
        {
            int length = p_array.Size;
            if (length == 0)
                return Array.Empty<Rid>();
            var ret = new Rid[length];

            for (int i = 0; i < length; i++)
                ret[i] = VariantUtils.ConvertToRid(p_array.Elements[i]);

            return ret;
        }

        // All elements are overwritten before the array escapes. No reference slots or pinning.
        private static unsafe T[] CopyPacked<T>(T* source, int length) where T : unmanaged
        {
            if (length == 0)
                return System.Array.Empty<T>();

            var result = GC.AllocateUninitializedArray<T>(length);
            new ReadOnlySpan<T>(source, length).CopyTo(result);
            return result;
        }

        // PackedByteArray

        public static unsafe byte[] ConvertNativePackedByteArrayToSystemArray(in godot_packed_byte_array p_array)
        {
            return CopyPacked<byte>(p_array.Buffer, p_array.Size);
        }

        public static godot_packed_byte_array ConvertSystemArrayToNativePackedByteArray(scoped Span<byte> p_array)
        {
            return ConvertSystemArrayToNativePackedByteArray((ReadOnlySpan<byte>)p_array);
        }

        public static unsafe godot_packed_byte_array ConvertSystemArrayToNativePackedByteArray(scoped ReadOnlySpan<byte> p_array)
        {
            if (p_array.IsEmpty)
                return new godot_packed_byte_array();
            fixed (byte* src = p_array)
                return NativeFuncs.godotsharp_packed_byte_array_new_mem_copy(src, p_array.Length);
        }

        // PackedInt32Array

        public static unsafe int[] ConvertNativePackedInt32ArrayToSystemArray(godot_packed_int32_array p_array)
        {
            return CopyPacked<int>(p_array.Buffer, p_array.Size);
        }

        public static godot_packed_int32_array ConvertSystemArrayToNativePackedInt32Array(scoped Span<int> p_array)
        {
            return ConvertSystemArrayToNativePackedInt32Array((ReadOnlySpan<int>)p_array);
        }

        public static unsafe godot_packed_int32_array ConvertSystemArrayToNativePackedInt32Array(scoped ReadOnlySpan<int> p_array)
        {
            if (p_array.IsEmpty)
                return new godot_packed_int32_array();
            fixed (int* src = p_array)
                return NativeFuncs.godotsharp_packed_int32_array_new_mem_copy(src, p_array.Length);
        }

        // PackedInt64Array

        public static unsafe long[] ConvertNativePackedInt64ArrayToSystemArray(godot_packed_int64_array p_array)
        {
            return CopyPacked<long>(p_array.Buffer, p_array.Size);
        }

        public static godot_packed_int64_array ConvertSystemArrayToNativePackedInt64Array(scoped Span<long> p_array)
        {
            return ConvertSystemArrayToNativePackedInt64Array((ReadOnlySpan<long>)p_array);
        }

        public static unsafe godot_packed_int64_array ConvertSystemArrayToNativePackedInt64Array(scoped ReadOnlySpan<long> p_array)
        {
            if (p_array.IsEmpty)
                return new godot_packed_int64_array();
            fixed (long* src = p_array)
                return NativeFuncs.godotsharp_packed_int64_array_new_mem_copy(src, p_array.Length);
        }

        // PackedFloat32Array

        public static unsafe float[] ConvertNativePackedFloat32ArrayToSystemArray(godot_packed_float32_array p_array)
        {
            return CopyPacked<float>(p_array.Buffer, p_array.Size);
        }

        public static godot_packed_float32_array ConvertSystemArrayToNativePackedFloat32Array(scoped Span<float> p_array)
        {
            return ConvertSystemArrayToNativePackedFloat32Array((ReadOnlySpan<float>)p_array);
        }

        public static unsafe godot_packed_float32_array ConvertSystemArrayToNativePackedFloat32Array(scoped ReadOnlySpan<float> p_array)
        {
            if (p_array.IsEmpty)
                return new godot_packed_float32_array();
            fixed (float* src = p_array)
                return NativeFuncs.godotsharp_packed_float32_array_new_mem_copy(src, p_array.Length);
        }

        // PackedFloat64Array

        public static unsafe double[] ConvertNativePackedFloat64ArrayToSystemArray(godot_packed_float64_array p_array)
        {
            return CopyPacked<double>(p_array.Buffer, p_array.Size);
        }

        public static godot_packed_float64_array ConvertSystemArrayToNativePackedFloat64Array(scoped Span<double> p_array)
        {
            return ConvertSystemArrayToNativePackedFloat64Array((ReadOnlySpan<double>)p_array);
        }

        public static unsafe godot_packed_float64_array ConvertSystemArrayToNativePackedFloat64Array(scoped ReadOnlySpan<double> p_array)
        {
            if (p_array.IsEmpty)
                return new godot_packed_float64_array();
            fixed (double* src = p_array)
                return NativeFuncs.godotsharp_packed_float64_array_new_mem_copy(src, p_array.Length);
        }

        // PackedStringArray

        public static unsafe string[] ConvertNativePackedStringArrayToSystemArray(godot_packed_string_array p_array)
        {
            godot_string* buffer = p_array.Buffer;
            int size = p_array.Size;
            if (size == 0)
                return Array.Empty<string>();
            var array = new string[size];
            for (int i = 0; i < size; i++)
                array[i] = ConvertStringToManaged(buffer[i]);
            return array;
        }

        public static godot_packed_string_array ConvertSystemArrayToNativePackedStringArray(scoped Span<string> p_array)
        {
            return ConvertSystemArrayToNativePackedStringArray((ReadOnlySpan<string>)p_array);
        }

        public static unsafe godot_packed_string_array ConvertSystemArrayToNativePackedStringArray(scoped ReadOnlySpan<string> p_array)
        {
            godot_packed_string_array dest = new godot_packed_string_array();

            if (p_array.IsEmpty)
                return dest;

            // The new array is unique and every slot starts as an empty Godot String.
            // Transfer each converted string directly to its final slot.
            godot_string* buffer = NativeFuncs.godotsharp_packed_string_array_new_writable(out dest, p_array.Length);
            if (buffer == null)
                throw new OutOfMemoryException();
            try
            {
                for (int i = 0; i < p_array.Length; i++)
                    buffer[i] = ConvertStringToNative(p_array[i]);
                return dest;
            }
            catch
            {
                dest.Dispose();
                throw;
            }
        }

        // PackedVector2Array

        public static unsafe Vector2[] ConvertNativePackedVector2ArrayToSystemArray(godot_packed_vector2_array p_array)
        {
            return CopyPacked<Vector2>(p_array.Buffer, p_array.Size);
        }

        public static godot_packed_vector2_array ConvertSystemArrayToNativePackedVector2Array(scoped Span<Vector2> p_array)
        {
            return ConvertSystemArrayToNativePackedVector2Array((ReadOnlySpan<Vector2>)p_array);
        }

        public static unsafe godot_packed_vector2_array ConvertSystemArrayToNativePackedVector2Array(scoped ReadOnlySpan<Vector2> p_array)
        {
            if (p_array.IsEmpty)
                return new godot_packed_vector2_array();
            fixed (Vector2* src = p_array)
                return NativeFuncs.godotsharp_packed_vector2_array_new_mem_copy(src, p_array.Length);
        }

        // PackedVector3Array

        public static unsafe Vector3[] ConvertNativePackedVector3ArrayToSystemArray(godot_packed_vector3_array p_array)
        {
            return CopyPacked<Vector3>(p_array.Buffer, p_array.Size);
        }

        public static godot_packed_vector3_array ConvertSystemArrayToNativePackedVector3Array(scoped Span<Vector3> p_array)
        {
            return ConvertSystemArrayToNativePackedVector3Array((ReadOnlySpan<Vector3>)p_array);
        }

        public static unsafe godot_packed_vector3_array ConvertSystemArrayToNativePackedVector3Array(scoped ReadOnlySpan<Vector3> p_array)
        {
            if (p_array.IsEmpty)
                return new godot_packed_vector3_array();
            fixed (Vector3* src = p_array)
                return NativeFuncs.godotsharp_packed_vector3_array_new_mem_copy(src, p_array.Length);
        }

        // PackedVector4Array

        public static unsafe Vector4[] ConvertNativePackedVector4ArrayToSystemArray(godot_packed_vector4_array p_array)
        {
            return CopyPacked<Vector4>(p_array.Buffer, p_array.Size);
        }

        public static godot_packed_vector4_array ConvertSystemArrayToNativePackedVector4Array(scoped Span<Vector4> p_array)
        {
            return ConvertSystemArrayToNativePackedVector4Array((ReadOnlySpan<Vector4>)p_array);
        }

        public static unsafe godot_packed_vector4_array ConvertSystemArrayToNativePackedVector4Array(scoped ReadOnlySpan<Vector4> p_array)
        {
            if (p_array.IsEmpty)
                return new godot_packed_vector4_array();
            fixed (Vector4* src = p_array)
                return NativeFuncs.godotsharp_packed_vector4_array_new_mem_copy(src, p_array.Length);
        }

        // PackedColorArray

        public static unsafe Color[] ConvertNativePackedColorArrayToSystemArray(godot_packed_color_array p_array)
        {
            return CopyPacked<Color>(p_array.Buffer, p_array.Size);
        }

        public static godot_packed_color_array ConvertSystemArrayToNativePackedColorArray(scoped Span<Color> p_array)
        {
            return ConvertSystemArrayToNativePackedColorArray((ReadOnlySpan<Color>)p_array);
        }

        public static unsafe godot_packed_color_array ConvertSystemArrayToNativePackedColorArray(scoped ReadOnlySpan<Color> p_array)
        {
            if (p_array.IsEmpty)
                return new godot_packed_color_array();
            fixed (Color* src = p_array)
                return NativeFuncs.godotsharp_packed_color_array_new_mem_copy(src, p_array.Length);
        }
    }
}
