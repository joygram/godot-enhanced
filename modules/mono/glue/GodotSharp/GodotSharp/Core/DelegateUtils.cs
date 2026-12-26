#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Godot.NativeInterop;

namespace Godot
{
    internal static class DelegateUtils
    {
        [UnmanagedCallersOnly]
        internal static godot_bool DelegateEquals(IntPtr delegateGCHandleA, IntPtr delegateGCHandleB)
        {
            try
            {
                var @delegateA = (Delegate?)GCHandle.FromIntPtr(delegateGCHandleA).Target;
                var @delegateB = (Delegate?)GCHandle.FromIntPtr(delegateGCHandleB).Target;
                return (@delegateA! == @delegateB!).ToGodotBool();
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                return godot_bool.False;
            }
        }

        [UnmanagedCallersOnly]
        internal static int DelegateHash(IntPtr delegateGCHandle)
        {
            try
            {
                var @delegate = (Delegate?)GCHandle.FromIntPtr(delegateGCHandle).Target;
                return @delegate?.GetHashCode() ?? 0;
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                return 0;
            }
        }

        private static readonly ConditionalWeakTable<Type, ConstructorInvoker> CollectionConstructors = new();
        private static readonly ConditionalWeakTable<System.Reflection.MethodInfo, ParameterInfo[]> CallbackParameters = new();

        [UnmanagedCallersOnly]
        internal static unsafe int GetArgumentCount(IntPtr delegateGCHandle, godot_bool* outIsValid)
        {
            try
            {
                var @delegate = (Delegate?)GCHandle.FromIntPtr(delegateGCHandle).Target;
                if (@delegate?.Method is not { } method)
                {
                    *outIsValid = godot_bool.False;
                    return 0;
                }
                *outIsValid = godot_bool.True;
                return CallbackParameters.GetValue(method, static m => m.GetParameters()).Length;
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                *outIsValid = godot_bool.False;
                return 0;
            }
        }

        [UnmanagedCallersOnly]
        internal static unsafe void InvokeWithVariantArgs(IntPtr delegateGCHandle, void* trampoline,
            godot_variant** args, int argc, godot_variant* outRet)
        {
            try
            {
                if (trampoline == null)
                {
                    throw new ArgumentNullException(nameof(trampoline),
                        "Cannot dynamically invoke delegate because the trampoline is null.");
                }

                var @delegate = (Delegate)GCHandle.FromIntPtr(delegateGCHandle).Target!;
                var trampolineFn = (delegate* managed<object, NativeVariantPtrArgs, out godot_variant, void>)trampoline;

                trampolineFn(@delegate, new NativeVariantPtrArgs(args, argc), out godot_variant ret);

                *outRet = ret;
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                *outRet = default;
            }
        }

        private enum TargetKind : uint
        {
            Static,
            GodotObject,
            CompilerGenerated
        }

        internal static bool TrySerializeDelegate(Delegate @delegate, Collections.Array serializedData)
        {
            try
            {
                return WriteDelegate(@delegate, (godot_array)serializedData.NativeValue);
            }
            finally
            {
                GC.KeepAlive(serializedData);
            }
        }

        private static bool WriteDelegate(Delegate @delegate, godot_array serializedData)
        {
            if (@delegate is null)
            {
                return false;
            }

            if (serializedData.IsReadOnly)
                throw new InvalidOperationException("Array instance is read-only.");

            if (!@delegate.HasSingleTarget)
            {
                using var multiCastData = NativeFuncs.godotsharp_array_new();
                bool someDelegatesSerialized = false;
                foreach (Delegate oneDelegate in Delegate.EnumerateInvocationList(@delegate))
                    someDelegatesSerialized |= WriteDelegate(oneDelegate, multiCastData);
                if (!someDelegatesSerialized)
                    return false;
                using var nested = VariantUtils.CreateFromArray(multiCastData);
                NativeFuncs.godotsharp_array_add(ref serializedData, nested);
                return true;
            }

            var writer = _spareWriter ?? new BinaryWriter(new MemoryStream());
            _spareWriter = null;
            var stream = (MemoryStream)writer.BaseStream;
            bool complete = false;
            try
            {
                if (!TrySerializeSingleDelegate(@delegate, writer))
                    return false;
                writer.Flush();
                using var bytes = VariantUtils.CreateFromPackedByteArray(stream.GetBuffer().AsSpan(0, checked((int)stream.Length)));
                NativeFuncs.godotsharp_array_add(ref serializedData, bytes);
                complete = true;
                return true;
            }
            finally
            {
                if (complete && stream.Capacity <= 4096 && _spareWriter == null)
                {
                    stream.GetBuffer().AsSpan(0, (int)stream.Length).Clear();
                    stream.SetLength(0);
                    _spareWriter = writer;
                }
                else
                {
                    writer.Dispose();
                }
            }
        }

        [ThreadStatic] private static BinaryWriter? _spareWriter;
        private sealed class ClosureMetadata
        {
            internal readonly FieldInfo[] Fields;
            internal readonly bool CanWrite;

            internal ClosureMetadata(Type type)
            {
                if (!type.IsDefined(typeof(CompilerGeneratedAttribute), true))
                {
                    Fields = System.Array.Empty<FieldInfo>();
                    return;
                }
                Fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public);
                foreach (var field in Fields)
                    if (GD.TypeToVariantType(field.FieldType) == Variant.Type.Nil)
                        return;
                CanWrite = true;
            }
        }

        private static readonly ConditionalWeakTable<Type, ClosureMetadata> Closures = new();

        private static ClosureMetadata GetClosure(Type type) =>
            Closures.GetValue(type, static t => new ClosureMetadata(t));

        private static unsafe bool TrySerializeSingleDelegate(Delegate @delegate, BinaryWriter writer)
        {
            ClosureMetadata? closure = null;
            switch (@delegate.Target)
            {
                case null:
                    writer.Write((ulong)TargetKind.Static);
                    break;
                case GodotObject godotObject:
                    if (!GodotObject.IsInstanceValid(godotObject))
                        return false;
                    writer.Write((ulong)TargetKind.GodotObject);
                    writer.Write(godotObject.GetInstanceId());
                    break;
                default:
                    Type targetType = @delegate.Target.GetType();
                    closure = GetClosure(targetType);
                    if (!closure.CanWrite)
                        return false;
                    writer.Write((ulong)TargetKind.CompilerGenerated);
                    SerializeType(writer, targetType);
                    break;
            }

            SerializeType(writer, @delegate.GetType());
            if (!TrySerializeMethodInfo(writer, @delegate.Method))
                return false;
            if (closure == null)
                return true;

            var fields = closure.Fields;
            writer.Write(fields.Length);
            foreach (var field in fields)
            {
                writer.Write(field.Name);
                using var fieldValue = RuntimeTypeConversionHelper.ConvertToVariant(field.GetValue(@delegate.Target));
                NativeFuncs.godotsharp_var_to_bytes(fieldValue, godot_bool.True, out var bytes);
                using (bytes)
                {
                    writer.Write(bytes.Size);
                    writer.Write(new ReadOnlySpan<byte>(bytes.Buffer, bytes.Size));
                }
            }
            return true;
        }

        private static bool TrySerializeMethodInfo(BinaryWriter writer, MethodInfo methodInfo)
        {
            SerializeType(writer, methodInfo.DeclaringType);

            writer.Write(methodInfo.Name);

            int flags = 0;

            if (methodInfo.IsPublic)
                flags |= (int)BindingFlags.Public;
            else
                flags |= (int)BindingFlags.NonPublic;

            if (methodInfo.IsStatic)
                flags |= (int)BindingFlags.Static;
            else
                flags |= (int)BindingFlags.Instance;

            writer.Write(flags);

            Type returnType = methodInfo.ReturnType;
            bool hasReturn = methodInfo.ReturnType != typeof(void);

            writer.Write(hasReturn);
            if (hasReturn)
                SerializeType(writer, returnType);

            ParameterInfo[] parameters = CallbackParameters.GetValue(methodInfo, static m => m.GetParameters());

            writer.Write(parameters.Length);

            if (parameters.Length > 0)
            {
                for (int i = 0; i < parameters.Length; i++)
                    SerializeType(writer, parameters[i].ParameterType);
            }

            return true;
        }

        // The cache must not keep script assemblies alive across reloads.
        private static readonly ConditionalWeakTable<Type, SerializedType> SerializedTypes = new();

        private sealed class SerializedType
        {
            internal readonly Type[] Arguments;
            internal readonly string AssemblyName;
            internal readonly string Name;

            internal SerializedType(Type type)
            {
                Arguments = type.IsGenericType ? type.GetGenericArguments() : Type.EmptyTypes;
                var definition = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
                AssemblyName = definition.Assembly.GetName().Name ?? "";
                Name = definition.FullName ?? definition.ToString();
            }
        }

        private static void SerializeType(BinaryWriter writer, Type? type)
        {
            if (type == null)
            {
                writer.Write(-1);
                return;
            }

            var info = SerializedTypes.GetValue(type, static t => new SerializedType(t));
            writer.Write(info.Arguments.Length);
            writer.Write(info.AssemblyName);
            writer.Write(info.Name);
            foreach (var argument in info.Arguments)
                SerializeType(writer, argument);
        }

        [UnmanagedCallersOnly]
        internal static unsafe godot_bool TrySerializeDelegateWithGCHandle(IntPtr delegateGCHandle,
            godot_array* nSerializedData)
        {
            try
            {
                using var serializedData = NativeFuncs.godotsharp_array_new_copy(*nSerializedData);

                var @delegate = (Delegate)GCHandle.FromIntPtr(delegateGCHandle).Target!;

                return WriteDelegate(@delegate, serializedData)
                    .ToGodotBool();
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                return godot_bool.False;
            }
        }

        [UnmanagedCallersOnly]
        internal static unsafe godot_bool TryDeserializeDelegateWithGCHandle(godot_array* nSerializedData,
            IntPtr* delegateGCHandle)
        {
            try
            {
                using var serializedData = NativeFuncs.godotsharp_array_new_copy(*nSerializedData);

                Assembly[]? assemblies = null;
                if (TryRestoreList(serializedData, 0, ref assemblies, out Delegate? @delegate))
                {
                    *delegateGCHandle = GCHandle.ToIntPtr(CustomGCHandle.AllocStrong(@delegate));
                    return godot_bool.True;
                }
                else
                {
                    *delegateGCHandle = IntPtr.Zero;
                    return godot_bool.False;
                }
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                *delegateGCHandle = default;
                return godot_bool.False;
            }
        }

        internal static bool TryDeserializeDelegate(Collections.Array serializedData,
            [MaybeNullWhen(false)] out Delegate @delegate)
        {
            Assembly[]? assemblies = null;
            using var owner = NativeFuncs.godotsharp_array_new_copy((godot_array)serializedData.NativeValue);
            GC.KeepAlive(serializedData);
            return TryRestoreList(owner, 0, ref assemblies, out @delegate);
        }

        private static unsafe bool TryRestoreElement(scoped in godot_variant element, int depth,
            ref Assembly[]? assemblies, [MaybeNullWhen(false)] out Delegate callback)
        {
            callback = null;
            if (element.Type == Variant.Type.PackedByteArray)
            {
                // Retain native COW storage across reentrant assembly and object lookups.
                using var bytes = NativeFuncs.godotsharp_variant_as_packed_byte_array(element);
                if (bytes.Size < sizeof(ulong))
                    return false;
                return TryDeserializeSingleDelegate(bytes.Buffer, bytes.Size,
                    assemblies ??= AppDomain.CurrentDomain.GetAssemblies(), out callback);
            }
            // Multicast delegates are flattened by the writer. Bound recursion for cyclic arrays.
            if (element.Type != Variant.Type.Array || depth >= 32)
                return false;
            using var nested = NativeFuncs.godotsharp_variant_as_array(element);
            return TryRestoreList(nested, depth + 1, ref assemblies, out callback);
        }

        private static unsafe bool TryRestoreList(scoped in godot_array serializedData, int depth, ref Assembly[]? assemblies,
            [MaybeNullWhen(false)] out Delegate @delegate)
        {
            @delegate = null;
            int length = serializedData.Size;
            if (length == 1)
            {
                var element = serializedData.Elements[0];
                return TryRestoreElement(element, depth, ref assemblies, out @delegate);
            }

            using var buffer = new NativeCallBuffer<Delegate>(length, 0);
            var delegates = buffer.Span;
            int count = 0;
            for (int i = 0; i < length; i++)
            {
                if (i >= serializedData.Size)
                    break;
                var element = serializedData.Elements[i];
                if (TryRestoreElement(element, depth, ref assemblies, out var callback))
                    delegates[count++] = callback;
            }

            if (count <= 0)
                return false;

            @delegate = count == 1 ? delegates[0] : Delegate.Combine(delegates[..count])!;
            return true;
        }

        // Scope the assembly snapshot to one payload so a reload cannot reuse stale assemblies.
        private sealed class CallbackReader(Stream input, Assembly[] assemblies) : BinaryReader(input)
        {
            internal readonly Assembly[] Assemblies = assemblies;
        }

        private static unsafe bool TryDeserializeSingleDelegate(byte* buffer, int size, Assembly[] assemblies, [MaybeNullWhen(false)] out Delegate @delegate)
        {
            @delegate = null;

            using (var stream = new UnmanagedMemoryStream(buffer, size))
            using (var reader = new CallbackReader(stream, assemblies))
            {
                var targetKind = (TargetKind)reader.ReadUInt64();

                switch (targetKind)
                {
                    case TargetKind.Static:
                    {
                        Type? delegateType = DeserializeType(reader);
                        if (delegateType == null)
                            return false;

                        if (!TryDeserializeMethodInfo(reader, out MethodInfo? methodInfo))
                            return false;

                        @delegate = Delegate.CreateDelegate(delegateType, null, methodInfo, throwOnBindFailure: false);

                        if (@delegate == null)
                            return false;

                        return true;
                    }
                    case TargetKind.GodotObject:
                    {
                        ulong objectId = reader.ReadUInt64();
                        GodotObject? godotObject = GodotObject.InstanceFromId(objectId);
                        if (godotObject == null)
                            return false;

                        Type? delegateType = DeserializeType(reader);
                        if (delegateType == null)
                            return false;

                        if (!TryDeserializeMethodInfo(reader, out MethodInfo? methodInfo))
                            return false;

                        @delegate = Delegate.CreateDelegate(delegateType, godotObject, methodInfo,
                            throwOnBindFailure: false);

                        if (@delegate == null)
                            return false;

                        return true;
                    }
                    case TargetKind.CompilerGenerated:
                    {
                        Type? targetType = DeserializeType(reader);
                        if (targetType == null)
                            return false;

                        Type? delegateType = DeserializeType(reader);
                        if (delegateType == null)
                            return false;

                        if (!TryDeserializeMethodInfo(reader, out MethodInfo? methodInfo))
                            return false;

                        int fieldCount = reader.ReadInt32();
                        if ((uint)fieldCount > (stream.Length - stream.Position) / (1 + sizeof(int)))
                            return false;

                        object recreatedTarget = ClosureConstructors.GetValue(targetType, static type =>
                            ConstructorInvoker.Create(type.GetConstructor(Type.EmptyTypes)
                                ?? throw new MissingMethodException(type.FullName, ".ctor"))).Invoke();

                        var fields = GetClosure(targetType).Fields;
                        for (int i = 0; i < fieldCount; i++)
                        {
                            string name = reader.ReadString();
                            int valueBufferLength = reader.ReadInt32();
                            if ((uint)valueBufferLength > stream.Length - stream.Position)
                                return false;
                            var valueBuffer = new ReadOnlySpan<byte>(buffer + (int)stream.Position, valueBufferLength);
                            stream.Position += valueBufferLength;

                            FieldInfo? fieldInfo = i < fields.Length && fields[i].Name == name
                                ? fields[i]
                                : targetType.GetField(name, BindingFlags.Instance | BindingFlags.Public);

                            if (fieldInfo != null)
                            {
                                using var packed = Marshaling.ConvertSystemArrayToNativePackedByteArray(valueBuffer);
                                NativeFuncs.godotsharp_bytes_to_var(packed, godot_bool.True, out var value);
                                using (value)
                                {
                                    object? managedValue = RuntimeTypeConversionHelper.ConvertToObjectOfType(
                                        value, fieldInfo.FieldType);
                                    fieldInfo.SetValue(recreatedTarget, managedValue);
                                }
                            }
                        }

                        @delegate = Delegate.CreateDelegate(delegateType, recreatedTarget, methodInfo,
                            throwOnBindFailure: false);

                        if (@delegate == null)
                            return false;

                        return true;
                    }
                    default:
                        return false;
                }
            }
        }

        // Retain at most the last resolved method per declaring type. Never hold a
        // caller-supplied Type[] or a static reference to a collectible script type.
        private sealed class MethodSlot
        {
            internal volatile MethodInfo? Last;
        }

        private static readonly ConditionalWeakTable<Type, MethodSlot> MethodSlots = new();
        private static readonly ConditionalWeakTable<Type, ConstructorInvoker> ClosureConstructors = new();

        private static bool TryDeserializeMethodInfo(CallbackReader reader,
            [MaybeNullWhen(false)] out MethodInfo methodInfo)
        {
            methodInfo = null;

            Type? declaringType = DeserializeType(reader);

            if (declaringType == null)
                return false;

            string methodName = reader.ReadString();

            BindingFlags flags = (BindingFlags)reader.ReadInt32();

            bool hasReturn = reader.ReadBoolean();
            Type? returnType = hasReturn ? DeserializeType(reader) : typeof(void);

            int parametersCount = reader.ReadInt32();
            if ((uint)parametersCount > (reader.BaseStream.Length - reader.BaseStream.Position) / sizeof(int))
                return false;
            var slot = MethodSlots.GetValue(declaringType, static _ => new MethodSlot());
            var previous = slot.Last;
            ParameterInfo[]? cached = null;
            if (previous != null && previous.Name == methodName && previous.ReturnType == returnType &&
                flags == ((previous.IsPublic ? BindingFlags.Public : BindingFlags.NonPublic) |
                          (previous.IsStatic ? BindingFlags.Static : BindingFlags.Instance)))
            {
                var parameters = CallbackParameters.GetValue(previous, static m => m.GetParameters());
                if (parameters.Length == parametersCount)
                    cached = parameters;
            }

            Type[]? parameterTypes = null;
            for (int i = 0; i < parametersCount; i++)
            {
                Type? parameterType = DeserializeType(reader);
                if (parameterType == null)
                    return false;
                if (parameterTypes == null)
                {
                    if (cached != null && cached[i].ParameterType == parameterType)
                        continue;
                    parameterTypes = new Type[parametersCount];
                    for (int j = 0; j < i; j++)
                        parameterTypes[j] = cached![j].ParameterType;
                }
                parameterTypes[i] = parameterType;
            }

            if (cached != null && parameterTypes == null)
            {
                methodInfo = previous!;
                return true;
            }

            parameterTypes ??= Type.EmptyTypes;
#pragma warning disable REFL045 // These flags are insufficient to match any members
            // TODO: Suppressing invalid warning, remove when issue is fixed
            // https://github.com/DotNetAnalyzers/ReflectionAnalyzers/issues/209
            methodInfo = declaringType.GetMethod(methodName, flags | BindingFlags.DeclaredOnly, null, parameterTypes, null);
#pragma warning restore REFL045
            if (methodInfo == null || methodInfo.ReturnType != returnType)
                return false;
            if (methodInfo.DeclaringType == declaringType)
                slot.Last = methodInfo;
            return true;
        }

        private static Type? DeserializeType(CallbackReader reader)
        {
            int genericArgumentsCount = reader.ReadInt32();

            if (genericArgumentsCount == -1)
                return null;

            string assemblyName = reader.ReadString();

            if (assemblyName.Length == 0)
            {
                GD.PushError($"Missing assembly name of type when attempting to deserialize delegate");
                return null;
            }

            string typeFullName = reader.ReadString();
            var type = ReflectionUtils.FindTypeInLoadedAssemblies(assemblyName, typeFullName, reader.Assemblies);

            if (type == null)
                return null; // Type not found

            if (genericArgumentsCount != 0)
            {
                if (!type.IsGenericTypeDefinition || genericArgumentsCount != SerializedTypes.GetValue(type, static t => new SerializedType(t)).Arguments.Length)
                    return null;
                var genericArgumentTypes = new Type[genericArgumentsCount];

                for (int i = 0; i < genericArgumentsCount; i++)
                {
                    Type? genericArgumentType = DeserializeType(reader);
                    if (genericArgumentType == null)
                        return null;
                    genericArgumentTypes[i] = genericArgumentType;
                }

                type = type.MakeGenericType(genericArgumentTypes);
            }

            return type;
        }

        // Returns true, if unloading the delegate is necessary for assembly unloading to succeed.
        // This check is not perfect and only intended to prevent things in GodotTools from being reloaded.
        internal static bool IsDelegateCollectible(Delegate @delegate)
        {
            if (@delegate.GetType().IsCollectible)
                return true;

            if (!@delegate.HasSingleTarget)
            {
                foreach (Delegate oneDelegate in Delegate.EnumerateInvocationList(@delegate))
                    if (IsDelegateCollectible(oneDelegate))
                        return true;
                return false;
            }

            if (@delegate.Method.IsCollectible)
                return true;

            object? target = @delegate.Target;

            if (target is not null && target.GetType().IsCollectible)
                return true;

            return false;
        }

        internal static class RuntimeTypeConversionHelper
        {
            public static godot_variant ConvertToVariant(object? obj)
            {
                if (obj == null)
                    return default;

                switch (obj)
                {
                    case bool @bool:
                        return VariantUtils.CreateFrom(@bool);
                    case char @char:
                        return VariantUtils.CreateFrom(@char);
                    case sbyte int8:
                        return VariantUtils.CreateFrom(int8);
                    case short int16:
                        return VariantUtils.CreateFrom(int16);
                    case int int32:
                        return VariantUtils.CreateFrom(int32);
                    case long int64:
                        return VariantUtils.CreateFrom(int64);
                    case byte uint8:
                        return VariantUtils.CreateFrom(uint8);
                    case ushort uint16:
                        return VariantUtils.CreateFrom(uint16);
                    case uint uint32:
                        return VariantUtils.CreateFrom(uint32);
                    case ulong uint64:
                        return VariantUtils.CreateFrom(uint64);
                    case float @float:
                        return VariantUtils.CreateFrom(@float);
                    case double @double:
                        return VariantUtils.CreateFrom(@double);
                    case Vector2 vector2:
                        return VariantUtils.CreateFrom(vector2);
                    case Vector2I vector2I:
                        return VariantUtils.CreateFrom(vector2I);
                    case Rect2 rect2:
                        return VariantUtils.CreateFrom(rect2);
                    case Rect2I rect2I:
                        return VariantUtils.CreateFrom(rect2I);
                    case Transform2D transform2D:
                        return VariantUtils.CreateFrom(transform2D);
                    case Vector3 vector3:
                        return VariantUtils.CreateFrom(vector3);
                    case Vector3I vector3I:
                        return VariantUtils.CreateFrom(vector3I);
                    case Vector4 vector4:
                        return VariantUtils.CreateFrom(vector4);
                    case Vector4I vector4I:
                        return VariantUtils.CreateFrom(vector4I);
                    case Basis basis:
                        return VariantUtils.CreateFrom(basis);
                    case Quaternion quaternion:
                        return VariantUtils.CreateFrom(quaternion);
                    case Transform3D transform3D:
                        return VariantUtils.CreateFrom(transform3D);
                    case Projection projection:
                        return VariantUtils.CreateFrom(projection);
                    case Aabb aabb:
                        return VariantUtils.CreateFrom(aabb);
                    case Color color:
                        return VariantUtils.CreateFrom(color);
                    case Plane plane:
                        return VariantUtils.CreateFrom(plane);
                    case Callable callable:
                        return VariantUtils.CreateFrom(callable);
                    case Signal signal:
                        return VariantUtils.CreateFrom(signal);
                    case string @string:
                        return VariantUtils.CreateFrom(@string);
                    case byte[] byteArray:
                        return VariantUtils.CreateFrom(byteArray);
                    case int[] int32Array:
                        return VariantUtils.CreateFrom(int32Array);
                    case long[] int64Array:
                        return VariantUtils.CreateFrom(int64Array);
                    case float[] floatArray:
                        return VariantUtils.CreateFrom(floatArray);
                    case double[] doubleArray:
                        return VariantUtils.CreateFrom(doubleArray);
                    case string[] stringArray:
                        return VariantUtils.CreateFrom(stringArray);
                    case Vector2[] vector2Array:
                        return VariantUtils.CreateFrom(vector2Array);
                    case Vector3[] vector3Array:
                        return VariantUtils.CreateFrom(vector3Array);
                    case Vector4[] vector4Array:
                        return VariantUtils.CreateFrom(vector4Array);
                    case Color[] colorArray:
                        return VariantUtils.CreateFrom(colorArray);
                    case StringName[] stringNameArray:
                        return VariantUtils.CreateFrom(stringNameArray);
                    case NodePath[] nodePathArray:
                        return VariantUtils.CreateFrom(nodePathArray);
                    case Rid[] ridArray:
                        return VariantUtils.CreateFrom(ridArray);
                    case GodotObject[] godotObjectArray:
                        return VariantUtils.CreateFrom(godotObjectArray);
                    case StringName stringName:
                        return VariantUtils.CreateFrom(stringName);
                    case NodePath nodePath:
                        return VariantUtils.CreateFrom(nodePath);
                    case Rid rid:
                        return VariantUtils.CreateFrom(rid);
                    case Collections.Dictionary godotDictionary:
                        return VariantUtils.CreateFrom(godotDictionary);
                    case Collections.Array godotArray:
                        return VariantUtils.CreateFrom(godotArray);
                    case Variant variant:
                        return VariantUtils.CreateFrom(variant);
                    case GodotObject godotObject:
                        return VariantUtils.CreateFrom(godotObject);
                    case Enum @enum:
                        return VariantUtils.CreateFrom(Convert.ToInt64(@enum, CultureInfo.InvariantCulture));
                    case Collections.IGenericGodotDictionary godotDictionary:
                        return VariantUtils.CreateFrom(godotDictionary.UnderlyingDictionary);
                    case Collections.IGenericGodotArray godotArray:
                        return VariantUtils.CreateFrom(godotArray.UnderlyingArray);
                }

                GD.PushError("Attempted to convert an unmarshallable managed type to Variant. Name: '" +
                             obj.GetType().FullName + ".");
                return new godot_variant();
            }

            internal delegate object? ConvertToSystemObjectFunc(in godot_variant managed);

            private static readonly System.Collections.Generic.Dictionary<Type, ConvertToSystemObjectFunc>
                _toSystemObjectFuncByType = new()
                {
                    [typeof(bool)] = (in godot_variant variant) => VariantUtils.ConvertTo<bool>(variant),
                    [typeof(char)] = (in godot_variant variant) => VariantUtils.ConvertTo<char>(variant),
                    [typeof(sbyte)] = (in godot_variant variant) => VariantUtils.ConvertTo<sbyte>(variant),
                    [typeof(short)] = (in godot_variant variant) => VariantUtils.ConvertTo<short>(variant),
                    [typeof(int)] = (in godot_variant variant) => VariantUtils.ConvertTo<int>(variant),
                    [typeof(long)] = (in godot_variant variant) => VariantUtils.ConvertTo<long>(variant),
                    [typeof(byte)] = (in godot_variant variant) => VariantUtils.ConvertTo<byte>(variant),
                    [typeof(ushort)] = (in godot_variant variant) => VariantUtils.ConvertTo<ushort>(variant),
                    [typeof(uint)] = (in godot_variant variant) => VariantUtils.ConvertTo<uint>(variant),
                    [typeof(ulong)] = (in godot_variant variant) => VariantUtils.ConvertTo<ulong>(variant),
                    [typeof(float)] = (in godot_variant variant) => VariantUtils.ConvertTo<float>(variant),
                    [typeof(double)] = (in godot_variant variant) => VariantUtils.ConvertTo<double>(variant),
                    [typeof(Vector2)] = (in godot_variant variant) => VariantUtils.ConvertTo<Vector2>(variant),
                    [typeof(Vector2I)] = (in godot_variant variant) => VariantUtils.ConvertTo<Vector2I>(variant),
                    [typeof(Rect2)] = (in godot_variant variant) => VariantUtils.ConvertTo<Rect2>(variant),
                    [typeof(Rect2I)] = (in godot_variant variant) => VariantUtils.ConvertTo<Rect2I>(variant),
                    [typeof(Transform2D)] = (in godot_variant variant) => VariantUtils.ConvertTo<Transform2D>(variant),
                    [typeof(Vector3)] = (in godot_variant variant) => VariantUtils.ConvertTo<Vector3>(variant),
                    [typeof(Vector3I)] = (in godot_variant variant) => VariantUtils.ConvertTo<Vector3I>(variant),
                    [typeof(Basis)] = (in godot_variant variant) => VariantUtils.ConvertTo<Basis>(variant),
                    [typeof(Quaternion)] = (in godot_variant variant) => VariantUtils.ConvertTo<Quaternion>(variant),
                    [typeof(Transform3D)] = (in godot_variant variant) => VariantUtils.ConvertTo<Transform3D>(variant),
                    [typeof(Vector4)] = (in godot_variant variant) => VariantUtils.ConvertTo<Vector4>(variant),
                    [typeof(Vector4I)] = (in godot_variant variant) => VariantUtils.ConvertTo<Vector4I>(variant),
                    [typeof(Aabb)] = (in godot_variant variant) => VariantUtils.ConvertTo<Aabb>(variant),
                    [typeof(Color)] = (in godot_variant variant) => VariantUtils.ConvertTo<Color>(variant),
                    [typeof(Plane)] = (in godot_variant variant) => VariantUtils.ConvertTo<Plane>(variant),
                    [typeof(Callable)] = (in godot_variant variant) => VariantUtils.ConvertTo<Callable>(variant),
                    [typeof(Signal)] = (in godot_variant variant) => VariantUtils.ConvertTo<Signal>(variant),
                    [typeof(string)] = (in godot_variant variant) => VariantUtils.ConvertTo<string>(variant),
                    [typeof(byte[])] = (in godot_variant variant) => VariantUtils.ConvertTo<byte[]>(variant),
                    [typeof(int[])] = (in godot_variant variant) => VariantUtils.ConvertTo<int[]>(variant),
                    [typeof(long[])] = (in godot_variant variant) => VariantUtils.ConvertTo<long[]>(variant),
                    [typeof(float[])] = (in godot_variant variant) => VariantUtils.ConvertTo<float[]>(variant),
                    [typeof(double[])] = (in godot_variant variant) => VariantUtils.ConvertTo<double[]>(variant),
                    [typeof(string[])] = (in godot_variant variant) => VariantUtils.ConvertTo<string[]>(variant),
                    [typeof(Vector2[])] = (in godot_variant variant) => VariantUtils.ConvertTo<Vector2[]>(variant),
                    [typeof(Vector3[])] = (in godot_variant variant) => VariantUtils.ConvertTo<Vector3[]>(variant),
                    [typeof(Vector4[])] = (in godot_variant variant) => VariantUtils.ConvertTo<Vector4[]>(variant),
                    [typeof(Color[])] = (in godot_variant variant) => VariantUtils.ConvertTo<Color[]>(variant),
                    [typeof(StringName[])] =
                        (in godot_variant variant) => VariantUtils.ConvertTo<StringName[]>(variant),
                    [typeof(NodePath[])] = (in godot_variant variant) => VariantUtils.ConvertTo<NodePath[]>(variant),
                    [typeof(Rid[])] = (in godot_variant variant) => VariantUtils.ConvertTo<Rid[]>(variant),
                    [typeof(StringName)] = (in godot_variant variant) => VariantUtils.ConvertTo<StringName>(variant),
                    [typeof(NodePath)] = (in godot_variant variant) => VariantUtils.ConvertTo<NodePath>(variant),
                    [typeof(Rid)] = (in godot_variant variant) => VariantUtils.ConvertTo<Rid>(variant),
                    [typeof(Godot.Collections.Dictionary)] = (in godot_variant variant) =>
                        VariantUtils.ConvertTo<Godot.Collections.Dictionary>(variant),
                    [typeof(Godot.Collections.Array)] =
                        (in godot_variant variant) => VariantUtils.ConvertTo<Godot.Collections.Array>(variant),
                    [typeof(Variant)] = (in godot_variant variant) => VariantUtils.ConvertTo<Variant>(variant),
                };

            // Store the conversion on the weakly keyed script binding. Avoid
            // dictionary lookups on every parameter of every scene instance.
            internal static ConvertToSystemObjectFunc BindParameter(Type type)
            {
                if (_toSystemObjectFuncByType.TryGetValue(type, out var convert))
                    return convert;
                if (typeof(GodotObject).IsAssignableFrom(type))
                    return static (in godot_variant value) => VariantUtils.ConvertToGodotObject(value);
                return BindUncommonParameter(type);
            }

            private static ConvertToSystemObjectFunc BindUncommonParameter(Type type) =>
                (in godot_variant value) => ConvertToObjectOfType(value, type);

            public static object? ConvertToObjectOfType(in godot_variant variant, Type type)
            {
                if (_toSystemObjectFuncByType.TryGetValue(type, out var func))
                    return func(variant);

                if (typeof(GodotObject).IsAssignableFrom(type))
                    return VariantUtils.ConvertTo<GodotObject>(variant);

                if (typeof(GodotObject[]).IsAssignableFrom(type))
                {
                    static unsafe GodotObject[] ConvertToSystemArrayOfGodotObject(in godot_array nativeArray, Type type)
                    {
                        int length = nativeArray.Size;
                        var ret = (GodotObject[])Array.CreateInstance(type.GetElementType()!, length);
                        for (int i = 0; i < length; i++)
                            ret[i] = VariantUtils.ConvertToGodotObject(nativeArray.Elements[i]);
                        return ret;
                    }

                    using var godotArray = NativeFuncs.godotsharp_variant_as_array(variant);
                    return ConvertToSystemArrayOfGodotObject(godotArray, type);
                }

                if (type.IsEnum)
                {
                    var enumUnderlyingType = type.GetEnumUnderlyingType();

                    switch (Type.GetTypeCode(enumUnderlyingType))
                    {
                        case TypeCode.SByte:
                            return Enum.ToObject(type, VariantUtils.ConvertToInt8(variant));
                        case TypeCode.Int16:
                            return Enum.ToObject(type, VariantUtils.ConvertToInt16(variant));
                        case TypeCode.Int32:
                            return Enum.ToObject(type, VariantUtils.ConvertToInt32(variant));
                        case TypeCode.Int64:
                            return Enum.ToObject(type, VariantUtils.ConvertToInt64(variant));
                        case TypeCode.Byte:
                            return Enum.ToObject(type, VariantUtils.ConvertToUInt8(variant));
                        case TypeCode.UInt16:
                            return Enum.ToObject(type, VariantUtils.ConvertToUInt16(variant));
                        case TypeCode.UInt32:
                            return Enum.ToObject(type, VariantUtils.ConvertToUInt32(variant));
                        case TypeCode.UInt64:
                            return Enum.ToObject(type, VariantUtils.ConvertToUInt64(variant));
                        default:
                        {
                            GD.PushError(
                                "Attempted to convert Variant to enum value of unsupported underlying type. Name: " +
                                type.FullName + " : " + enumUnderlyingType.FullName + ".");
                            return null;
                        }
                    }
                }

                if (type.IsGenericType)
                {
                    var genericTypeDef = type.GetGenericTypeDefinition();

                    if (genericTypeDef == typeof(Godot.Collections.Dictionary<,>))
                    {
                        var ctor = CollectionConstructors.GetValue(type, static t =>
                            ConstructorInvoker.Create(t.GetConstructor([typeof(Godot.Collections.Dictionary)])
                                ?? throw new InvalidOperationException("Dictionary constructor not found")));
                        return ctor.Invoke(VariantUtils.ConvertTo<Godot.Collections.Dictionary>(variant));
                    }

                    if (genericTypeDef == typeof(Godot.Collections.Array<>))
                    {
                        var ctor = CollectionConstructors.GetValue(type, static t =>
                            ConstructorInvoker.Create(t.GetConstructor([typeof(Godot.Collections.Array)])
                                ?? throw new InvalidOperationException("Array constructor not found")));
                        return ctor.Invoke(VariantUtils.ConvertTo<Godot.Collections.Array>(variant));
                    }
                }

                GD.PushError($"Attempted to convert Variant to unsupported type. Name: {type.FullName}.");
                return null;
            }
        }
    }
}
