using System;
using System.Runtime.CompilerServices;

namespace Godot.NativeInterop;

#nullable enable

public partial class VariantUtils
{
    // For synchronous, non-retaining input parameters only. Native containers
    // copy on insertion. Slots that take ownership must still use CreateFrom.
    internal ref struct Input<[MustBeVariant] T>
    {
        private readonly object? _owner;
        internal godot_variant Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Input(scoped in T item)
        {
            if (typeof(T) == typeof(Variant))
            {
                ref readonly Variant variant = ref Unsafe.As<T, Variant>(ref Unsafe.AsRef(in item));
                _owner = variant.NativeOwner;
                Value = (godot_variant)variant.NativeVar;
            }
            else
            {
                _owner = null;
                Value = CreateFrom(item);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose()
        {
            if (typeof(T) == typeof(Variant))
                GC.KeepAlive(_owner);
            else
                Value.Dispose();
        }
    }

    // Consume exactly one owned return value, never a borrowed array element.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static T TakeResult<[MustBeVariant] T>(ref godot_variant value)
    {
        var owned = value;
        value = default;
        if (typeof(T) == typeof(Variant))
        {
            var result = Variant.CreateTakingOwnershipOfDisposableValue(owned);
            return Unsafe.As<Variant, T>(ref result);
        }
        using (owned)
            return ConvertTo<T>(owned);
    }

    private static InvalidOperationException UnsupportedType<T>() => new InvalidOperationException(
        $"The type is not supported for conversion to/from Variant: '{typeof(T).FullName}'");

    internal static class GenericConversion<T>
    {
        internal delegate godot_variant ToVariantConverter(scoped in T from);
        internal delegate T FromVariantConverter(in godot_variant from);

        public static unsafe godot_variant ToVariant(scoped in T from) =>
             ToVariantCb != null ? ToVariantCb(from) : throw UnsupportedType<T>();

        public static unsafe T FromVariant(in godot_variant variant) =>
            FromVariantCb != null ? FromVariantCb(variant) : throw UnsupportedType<T>();

        internal static ToVariantConverter? ToVariantCb;

        internal static FromVariantConverter? FromVariantCb;

        static GenericConversion()
        {
            RuntimeHelpers.RunClassConstructor(typeof(T).TypeHandle);
        }
    }

    // Reference-type instantiations share machine code. Resolve the conversion once per
    // closed T instead of walking all packed-array types and IsAssignableFrom on each call.
    private enum ReferenceKind : byte
    {
        Custom, Object, ObjectArray,
        String,
        ByteArray,
        IntArray,
        LongArray,
        FloatArray,
        DoubleArray,
        StringArray,
        Vector2Array,
        Vector3Array,
        Vector4Array,
        ColorArray,
        StringNameArray,
        NodePathArray,
        RidArray,
        StringName,
        NodePath,
        Dictionary,
        Array,
    }

    private static class ReferenceConversion<T>
    {
        internal static readonly ReferenceKind Kind = Resolve();

        private static ReferenceKind Resolve()
        {
            if (typeof(T) == typeof(string)) return ReferenceKind.String;
            if (typeof(T) == typeof(GodotObject[])) return ReferenceKind.ObjectArray;
            if (typeof(T) == typeof(byte[])) return ReferenceKind.ByteArray;
            if (typeof(T) == typeof(int[])) return ReferenceKind.IntArray;
            if (typeof(T) == typeof(long[])) return ReferenceKind.LongArray;
            if (typeof(T) == typeof(float[])) return ReferenceKind.FloatArray;
            if (typeof(T) == typeof(double[])) return ReferenceKind.DoubleArray;
            if (typeof(T) == typeof(string[])) return ReferenceKind.StringArray;
            if (typeof(T) == typeof(Vector2[])) return ReferenceKind.Vector2Array;
            if (typeof(T) == typeof(Vector3[])) return ReferenceKind.Vector3Array;
            if (typeof(T) == typeof(Vector4[])) return ReferenceKind.Vector4Array;
            if (typeof(T) == typeof(Color[])) return ReferenceKind.ColorArray;
            if (typeof(T) == typeof(StringName[])) return ReferenceKind.StringNameArray;
            if (typeof(T) == typeof(NodePath[])) return ReferenceKind.NodePathArray;
            if (typeof(T) == typeof(Rid[])) return ReferenceKind.RidArray;
            if (typeof(T) == typeof(StringName)) return ReferenceKind.StringName;
            if (typeof(T) == typeof(NodePath)) return ReferenceKind.NodePath;
            if (typeof(T) == typeof(Godot.Collections.Dictionary)) return ReferenceKind.Dictionary;
            if (typeof(T) == typeof(Godot.Collections.Array)) return ReferenceKind.Array;
            return typeof(GodotObject).IsAssignableFrom(typeof(T)) ? ReferenceKind.Object : ReferenceKind.Custom;
        }

        internal static godot_variant Write(scoped in T from)
        {
            static TTo UnsafeAs<TTo>(in T value) => Unsafe.As<T, TTo>(ref Unsafe.AsRef(in value));
            switch (Kind)
            {
                case ReferenceKind.String: return CreateFromString(UnsafeAs<string>(from));
                case ReferenceKind.ByteArray: return CreateFromPackedByteArray(UnsafeAs<byte[]>(from));
                case ReferenceKind.IntArray: return CreateFromPackedInt32Array(UnsafeAs<int[]>(from));
                case ReferenceKind.LongArray: return CreateFromPackedInt64Array(UnsafeAs<long[]>(from));
                case ReferenceKind.FloatArray: return CreateFromPackedFloat32Array(UnsafeAs<float[]>(from));
                case ReferenceKind.DoubleArray: return CreateFromPackedFloat64Array(UnsafeAs<double[]>(from));
                case ReferenceKind.StringArray: return CreateFromPackedStringArray(UnsafeAs<string[]>(from));
                case ReferenceKind.Vector2Array: return CreateFromPackedVector2Array(UnsafeAs<Vector2[]>(from));
                case ReferenceKind.Vector3Array: return CreateFromPackedVector3Array(UnsafeAs<Vector3[]>(from));
                case ReferenceKind.Vector4Array: return CreateFromPackedVector4Array(UnsafeAs<Vector4[]>(from));
                case ReferenceKind.ColorArray: return CreateFromPackedColorArray(UnsafeAs<Color[]>(from));
                case ReferenceKind.StringNameArray: return CreateFromSystemArrayOfStringName(UnsafeAs<StringName[]>(from));
                case ReferenceKind.NodePathArray: return CreateFromSystemArrayOfNodePath(UnsafeAs<NodePath[]>(from));
                case ReferenceKind.RidArray: return CreateFromSystemArrayOfRid(UnsafeAs<Rid[]>(from));
                case ReferenceKind.StringName: return CreateFromStringName(UnsafeAs<StringName>(from));
                case ReferenceKind.NodePath: return CreateFromNodePath(UnsafeAs<NodePath>(from));
                case ReferenceKind.Dictionary: return CreateFromDictionary(UnsafeAs<Godot.Collections.Dictionary>(from));
                case ReferenceKind.Array: return CreateFromArray(UnsafeAs<Godot.Collections.Array>(from));
                case ReferenceKind.ObjectArray: return CreateFromSystemArrayOfGodotObject(UnsafeAs<GodotObject[]>(from));
                case ReferenceKind.Object: return CreateFromGodotObject(UnsafeAs<GodotObject>(from));
                default: return GenericConversion<T>.ToVariant(from);
            }
        }

        internal static T Read(in godot_variant variant)
        {
            static T UnsafeAsT<TFrom>(TFrom value) => Unsafe.As<TFrom, T>(ref value);
            switch (Kind)
            {
                case ReferenceKind.String: return UnsafeAsT(ConvertToString(variant));
                case ReferenceKind.ByteArray: return UnsafeAsT(ConvertAsPackedByteArrayToSystemArray(variant));
                case ReferenceKind.IntArray: return UnsafeAsT(ConvertAsPackedInt32ArrayToSystemArray(variant));
                case ReferenceKind.LongArray: return UnsafeAsT(ConvertAsPackedInt64ArrayToSystemArray(variant));
                case ReferenceKind.FloatArray: return UnsafeAsT(ConvertAsPackedFloat32ArrayToSystemArray(variant));
                case ReferenceKind.DoubleArray: return UnsafeAsT(ConvertAsPackedFloat64ArrayToSystemArray(variant));
                case ReferenceKind.StringArray: return UnsafeAsT(ConvertAsPackedStringArrayToSystemArray(variant));
                case ReferenceKind.Vector2Array: return UnsafeAsT(ConvertAsPackedVector2ArrayToSystemArray(variant));
                case ReferenceKind.Vector3Array: return UnsafeAsT(ConvertAsPackedVector3ArrayToSystemArray(variant));
                case ReferenceKind.Vector4Array: return UnsafeAsT(ConvertAsPackedVector4ArrayToSystemArray(variant));
                case ReferenceKind.ColorArray: return UnsafeAsT(ConvertAsPackedColorArrayToSystemArray(variant));
                case ReferenceKind.StringNameArray: return UnsafeAsT(ConvertToSystemArrayOfStringName(variant));
                case ReferenceKind.NodePathArray: return UnsafeAsT(ConvertToSystemArrayOfNodePath(variant));
                case ReferenceKind.RidArray: return UnsafeAsT(ConvertToSystemArrayOfRid(variant));
                case ReferenceKind.StringName: return UnsafeAsT(ConvertToStringName(variant));
                case ReferenceKind.NodePath: return UnsafeAsT(ConvertToNodePath(variant));
                case ReferenceKind.Dictionary: return UnsafeAsT(ConvertToDictionary(variant));
                case ReferenceKind.Array: return UnsafeAsT(ConvertToArray(variant));
                case ReferenceKind.ObjectArray: return UnsafeAsT(ConvertToSystemArrayOfGodotObject<GodotObject>(variant));
                case ReferenceKind.Object: return (T)(object)ConvertToGodotObject(variant);
                default: return GenericConversion<T>.FromVariant(variant);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    public static godot_variant CreateFrom<[MustBeVariant] T>(scoped in T from)
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static TTo UnsafeAs<TTo>(in T f) => Unsafe.As<T, TTo>(ref Unsafe.AsRef(in f));

        // `typeof(T) == typeof(X)` is optimized away. We cannot cache `typeof(T)` in a local variable, as it's not optimized when done like that.

        if (!typeof(T).IsValueType)
            return ReferenceConversion<T>.Write(from);

        if (typeof(T) == typeof(bool))
            return CreateFromBool(UnsafeAs<bool>(from));

        if (typeof(T) == typeof(char))
            return CreateFromInt(UnsafeAs<char>(from));

        if (typeof(T) == typeof(sbyte))
            return CreateFromInt(UnsafeAs<sbyte>(from));

        if (typeof(T) == typeof(short))
            return CreateFromInt(UnsafeAs<short>(from));

        if (typeof(T) == typeof(int))
            return CreateFromInt(UnsafeAs<int>(from));

        if (typeof(T) == typeof(long))
            return CreateFromInt(UnsafeAs<long>(from));

        if (typeof(T) == typeof(byte))
            return CreateFromInt(UnsafeAs<byte>(from));

        if (typeof(T) == typeof(ushort))
            return CreateFromInt(UnsafeAs<ushort>(from));

        if (typeof(T) == typeof(uint))
            return CreateFromInt(UnsafeAs<uint>(from));

        if (typeof(T) == typeof(ulong))
            return CreateFromInt(UnsafeAs<ulong>(from));

        if (typeof(T) == typeof(float))
            return CreateFromFloat(UnsafeAs<float>(from));

        if (typeof(T) == typeof(double))
            return CreateFromFloat(UnsafeAs<double>(from));

        if (typeof(T) == typeof(Vector2))
            return CreateFromVector2(UnsafeAs<Vector2>(from));

        if (typeof(T) == typeof(Vector2I))
            return CreateFromVector2I(UnsafeAs<Vector2I>(from));

        if (typeof(T) == typeof(Rect2))
            return CreateFromRect2(UnsafeAs<Rect2>(from));

        if (typeof(T) == typeof(Rect2I))
            return CreateFromRect2I(UnsafeAs<Rect2I>(from));

        if (typeof(T) == typeof(Transform2D))
            return CreateFromTransform2D(UnsafeAs<Transform2D>(from));

        if (typeof(T) == typeof(Projection))
            return CreateFromProjection(UnsafeAs<Projection>(from));

        if (typeof(T) == typeof(Vector3))
            return CreateFromVector3(UnsafeAs<Vector3>(from));

        if (typeof(T) == typeof(Vector3I))
            return CreateFromVector3I(UnsafeAs<Vector3I>(from));

        if (typeof(T) == typeof(Basis))
            return CreateFromBasis(UnsafeAs<Basis>(from));

        if (typeof(T) == typeof(Quaternion))
            return CreateFromQuaternion(UnsafeAs<Quaternion>(from));

        if (typeof(T) == typeof(Transform3D))
            return CreateFromTransform3D(UnsafeAs<Transform3D>(from));

        if (typeof(T) == typeof(Vector4))
            return CreateFromVector4(UnsafeAs<Vector4>(from));

        if (typeof(T) == typeof(Vector4I))
            return CreateFromVector4I(UnsafeAs<Vector4I>(from));

        if (typeof(T) == typeof(Aabb))
            return CreateFromAabb(UnsafeAs<Aabb>(from));

        if (typeof(T) == typeof(Color))
            return CreateFromColor(UnsafeAs<Color>(from));

        if (typeof(T) == typeof(Plane))
            return CreateFromPlane(UnsafeAs<Plane>(from));

        if (typeof(T) == typeof(Callable))
            return CreateFromCallable(UnsafeAs<Callable>(from));

        if (typeof(T) == typeof(Signal))
            return CreateFromSignal(UnsafeAs<Signal>(from));

        if (typeof(T) == typeof(Rid))
            return CreateFromRid(UnsafeAs<Rid>(from));

        if (typeof(T) == typeof(Variant))
            return NativeFuncs.godotsharp_variant_new_copy((godot_variant)UnsafeAs<Variant>(from).NativeVar);

        // `typeof(T).IsEnum` is optimized away

        if (typeof(T).IsEnum)
        {
            // `typeof(T).GetEnumUnderlyingType()` is optimized away

            var enumType = typeof(T).GetEnumUnderlyingType();

            if (enumType == typeof(sbyte))
                return CreateFromInt(UnsafeAs<sbyte>(from));

            if (enumType == typeof(short))
                return CreateFromInt(UnsafeAs<short>(from));

            if (enumType == typeof(int))
                return CreateFromInt(UnsafeAs<int>(from));

            if (enumType == typeof(long))
                return CreateFromInt(UnsafeAs<long>(from));

            if (enumType == typeof(byte))
                return CreateFromInt(UnsafeAs<byte>(from));

            if (enumType == typeof(ushort))
                return CreateFromInt(UnsafeAs<ushort>(from));

            if (enumType == typeof(uint))
                return CreateFromInt(UnsafeAs<uint>(from));

            if (enumType == typeof(ulong))
                return CreateFromInt(UnsafeAs<ulong>(from));

            throw UnsupportedType<T>();
        }

        return GenericConversion<T>.ToVariant(from);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    public static T ConvertTo<[MustBeVariant] T>(in godot_variant variant)
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static T UnsafeAsT<TFrom>(TFrom f) => Unsafe.As<TFrom, T>(ref Unsafe.AsRef(in f));

        if (!typeof(T).IsValueType)
            return ReferenceConversion<T>.Read(variant);

        if (typeof(T) == typeof(bool))
            return UnsafeAsT(ConvertToBool(variant));

        if (typeof(T) == typeof(char))
            return UnsafeAsT(ConvertToChar(variant));

        if (typeof(T) == typeof(sbyte))
            return UnsafeAsT(ConvertToInt8(variant));

        if (typeof(T) == typeof(short))
            return UnsafeAsT(ConvertToInt16(variant));

        if (typeof(T) == typeof(int))
            return UnsafeAsT(ConvertToInt32(variant));

        if (typeof(T) == typeof(long))
            return UnsafeAsT(ConvertToInt64(variant));

        if (typeof(T) == typeof(byte))
            return UnsafeAsT(ConvertToUInt8(variant));

        if (typeof(T) == typeof(ushort))
            return UnsafeAsT(ConvertToUInt16(variant));

        if (typeof(T) == typeof(uint))
            return UnsafeAsT(ConvertToUInt32(variant));

        if (typeof(T) == typeof(ulong))
            return UnsafeAsT(ConvertToUInt64(variant));

        if (typeof(T) == typeof(float))
            return UnsafeAsT(ConvertToFloat32(variant));

        if (typeof(T) == typeof(double))
            return UnsafeAsT(ConvertToFloat64(variant));

        if (typeof(T) == typeof(Vector2))
            return UnsafeAsT(ConvertToVector2(variant));

        if (typeof(T) == typeof(Vector2I))
            return UnsafeAsT(ConvertToVector2I(variant));

        if (typeof(T) == typeof(Rect2))
            return UnsafeAsT(ConvertToRect2(variant));

        if (typeof(T) == typeof(Rect2I))
            return UnsafeAsT(ConvertToRect2I(variant));

        if (typeof(T) == typeof(Transform2D))
            return UnsafeAsT(ConvertToTransform2D(variant));

        if (typeof(T) == typeof(Vector3))
            return UnsafeAsT(ConvertToVector3(variant));

        if (typeof(T) == typeof(Vector3I))
            return UnsafeAsT(ConvertToVector3I(variant));

        if (typeof(T) == typeof(Basis))
            return UnsafeAsT(ConvertToBasis(variant));

        if (typeof(T) == typeof(Quaternion))
            return UnsafeAsT(ConvertToQuaternion(variant));

        if (typeof(T) == typeof(Transform3D))
            return UnsafeAsT(ConvertToTransform3D(variant));

        if (typeof(T) == typeof(Projection))
            return UnsafeAsT(ConvertToProjection(variant));

        if (typeof(T) == typeof(Vector4))
            return UnsafeAsT(ConvertToVector4(variant));

        if (typeof(T) == typeof(Vector4I))
            return UnsafeAsT(ConvertToVector4I(variant));

        if (typeof(T) == typeof(Aabb))
            return UnsafeAsT(ConvertToAabb(variant));

        if (typeof(T) == typeof(Color))
            return UnsafeAsT(ConvertToColor(variant));

        if (typeof(T) == typeof(Plane))
            return UnsafeAsT(ConvertToPlane(variant));

        if (typeof(T) == typeof(Callable))
            return UnsafeAsT(ConvertToCallable(variant));

        if (typeof(T) == typeof(Signal))
            return UnsafeAsT(ConvertToSignal(variant));

        if (typeof(T) == typeof(Rid))
            return UnsafeAsT(ConvertToRid(variant));

        if (typeof(T) == typeof(Variant))
            return UnsafeAsT(Variant.CreateCopyingBorrowed(variant));

        // `typeof(T).IsEnum` is optimized away

        if (typeof(T).IsEnum)
        {
            // `typeof(T).GetEnumUnderlyingType()` is optimized away

            var enumType = typeof(T).GetEnumUnderlyingType();

            if (enumType == typeof(sbyte))
                return UnsafeAsT(ConvertToInt8(variant));

            if (enumType == typeof(short))
                return UnsafeAsT(ConvertToInt16(variant));

            if (enumType == typeof(int))
                return UnsafeAsT(ConvertToInt32(variant));

            if (enumType == typeof(long))
                return UnsafeAsT(ConvertToInt64(variant));

            if (enumType == typeof(byte))
                return UnsafeAsT(ConvertToUInt8(variant));

            if (enumType == typeof(ushort))
                return UnsafeAsT(ConvertToUInt16(variant));

            if (enumType == typeof(uint))
                return UnsafeAsT(ConvertToUInt32(variant));

            if (enumType == typeof(ulong))
                return UnsafeAsT(ConvertToUInt64(variant));

            throw UnsupportedType<T>();
        }

        return GenericConversion<T>.FromVariant(variant);
    }
}
