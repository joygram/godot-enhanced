#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using Godot.NativeInterop;
using ArgumentConverter = Godot.DelegateUtils.RuntimeTypeConversionHelper.ConvertToSystemObjectFunc;

namespace Godot.Bridge
{
    // TODO: Make class internal once we replace LookupScriptsInAssembly (the only public member) with source generators
    public static partial class ScriptManagerBridge
    {
        // Keep aligned scratch space bounded by bytes, including in nested callbacks.
        private const int MetadataStackWords = 2048 / sizeof(long);

        private static readonly ConditionalWeakTable<AssemblyLoadContext, HashSet<Type>> _alcData = new();

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void OnAlcUnloading(AssemblyLoadContext alc)
        {
            _scriptTypeBiMap.ReadWriteLock.EnterWriteLock();
            try
            {
                if (!_alcData.TryGetValue(alc, out var typesInAlc))
                    return;
                _alcData.Remove(alc);
                foreach (var type in typesInAlc)
                {
                    if (_scriptTypeBiMap.RemoveByScriptType(type, out IntPtr scriptPtr) &&
                        (!_pathTypeBiMap.TryGetScriptPath(type, out string? scriptPath) ||
                         scriptPath.StartsWith("csharp://", StringComparison.Ordinal)))
                    {
                        // For scripts without a path, we need to keep the class qualified name for reloading
                        _scriptDataForReload.TryAdd(scriptPtr,
                            (type.Assembly.GetName().Name, type.FullName ?? type.ToString()));
                    }

                    _pathTypeBiMap.RemoveByScriptType(type);
                }
            }
            finally
            {
                _scriptTypeBiMap.ReadWriteLock.ExitWriteLock();
            }
        }

        private static void AddTypeForAlcReloading(Type type)
        {
            if (!AlcReloadCfg.IsAlcReloadingEnabled ||
                AssemblyLoadContext.GetLoadContext(type.Assembly) is not { IsCollectible: true } alc)
                return;
            TrackAlcForUnloading(alc);
            if (!_alcData.TryGetValue(alc, out var types) || CustomGCHandle.IsAlcBeingUnloaded(alc))
                throw new InvalidOperationException("Cannot register a script while its assembly is unloading.");
            types.Add(type);
        }

        public static void TrackAlcForUnloading(AssemblyLoadContext alc)
        {
            lock (_alcData)
            {
                if (_alcData.TryGetValue(alc, out _) || CustomGCHandle.IsAlcBeingUnloaded(alc))
                    return;
                CustomGCHandle.Track(alc);
                _alcData.Add(alc, new HashSet<Type>());
                alc.Unloading += OnAlcUnloading;
            }
        }

        private static ScriptTypeBiMap _scriptTypeBiMap = new();
        private static PathScriptTypeBiMap _pathTypeBiMap = new();

        private static ConcurrentDictionary<IntPtr, (string? assemblyName, string classFullName)>
            _scriptDataForReload = new();

        [UnmanagedCallersOnly]
        internal static void FrameCallback()
        {
            try
            {
                Dispatcher.DefaultGodotTaskScheduler?.Activate();
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
            }
        }

        // Entries are limited to generated engine types. Keep one private name per
        // constructor so recycling a native StringName address cannot alias another class.
        private static readonly ConcurrentDictionary<IntPtr, (StringName Name, Func<IntPtr, GodotObject> Create)>
            NativeConstructors = new();

        private static Func<IntPtr, GodotObject> ResolveNativeConstructor(scoped in godot_string_name name)
        {
            if (NativeConstructors.TryGetValue(name.Identity, out var cached) && cached.Name.Equals(name))
                return cached.Create;

            var owner = StringName.CreateTakingOwnershipOfDisposableValue(
                NativeFuncs.godotsharp_string_name_new_copy(name));
            bool retained = false;
            try
            {
                string text = owner.ToString();
                if (!Constructors.BuiltInMethodConstructors.TryGetValue(text, out var create))
                    throw new InvalidOperationException($"Wrapper class not found for type: {text}");
                retained = NativeConstructors.TryAdd(name.Identity, (owner, create));
                return create;
            }
            finally
            {
                if (!retained)
                    owner.Dispose();
            }
        }

        internal static void ClearNativeConstructors() => NativeConstructors.Clear();

        [UnmanagedCallersOnly]
        internal static unsafe IntPtr CreateManagedForGodotObjectBinding(godot_string_name* nativeTypeName,
            IntPtr godotObject)
        {
            try
            {
                var instance = ResolveNativeConstructor(*nativeTypeName)(godotObject);
                return GCHandle.ToIntPtr(CustomGCHandle.AllocStrong(instance));
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                return IntPtr.Zero;
            }
        }

        [InlineArray(4)]
        private struct SmallArguments
        {
            private object? _first;
        }

        // Only exact by-value parameters can use shared boxes. Never expose them to object or ref arguments.
        private static class ConstructorValues
        {
            internal static readonly object True = true;
            internal static readonly object False = false;
            private static readonly object?[] SmallInts = new object?[257];

            internal static object Box(int value)
            {
                uint index = unchecked((uint)value + 1);
                if (index >= SmallInts.Length)
                    return value;
                return SmallInts[index] ??= value;
            }
        }

        // Ordinary scene creation needs only the parameterless constructor.
        // Avoid building parameter arrays and invokers for unrelated overloads.
        private static readonly ConditionalWeakTable<Type, MethodInvoker> DefaultConstructors = new();

        private static MethodInvoker GetDefaultConstructor(Type type)
        {
            var constructor = type.GetConstructor(BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.Instance | BindingFlags.ExactBinding, null, Type.EmptyTypes, null);
            if (constructor == null)
                throw new MissingMemberException(
                    $"Cannot create script instance. The class '{type.FullName}' does not define a parameterless constructor.");
            return MethodInvoker.Create(constructor);
        }

        // ConstructorInfo retains its declaring type. A weak key lets the editor unload
        // the entire script assembly and its constructor metadata together.
        private static readonly ConditionalWeakTable<Type, Dictionary<int, (MethodInvoker Constructor, ArgumentConverter[] Convert)>>
            ScriptConstructors = new();

        private static Dictionary<int, (MethodInvoker, ArgumentConverter[])> CollectConstructors(Type type)
        {
            var result = new Dictionary<int, (MethodInvoker, ArgumentConverter[])>();
            foreach (var constructor in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                var parameters = constructor.GetParameters();
                // Preserve the first match for overloads with the same arity.
                if (parameters.Length == 0 || result.ContainsKey(parameters.Length))
                    continue;
                var converters = new ArgumentConverter[parameters.Length];
                for (int i = 0; i < parameters.Length; i++)
                {
                    var parameterType = parameters[i].ParameterType;
                    if (parameterType == typeof(int))
                        converters[i] = static (in godot_variant value) => ConstructorValues.Box(VariantUtils.ConvertToInt32(value));
                    else if (parameterType == typeof(bool))
                        converters[i] = static (in godot_variant value) =>
                            VariantUtils.ConvertToBool(value) ? ConstructorValues.True : ConstructorValues.False;
                    else
                        converters[i] = DelegateUtils.RuntimeTypeConversionHelper.BindParameter(parameterType);
                }
                result.Add(converters.Length, (MethodInvoker.Create(constructor), converters));
            }
            return result;
        }

        [UnmanagedCallersOnly]
        internal static unsafe godot_bool CreateManagedForGodotObjectScriptInstance(IntPtr scriptPtr,
            IntPtr godotObject,
            godot_variant** args, int argCount)
        {
            try
            {
                Type scriptType = _scriptTypeBiMap.GetScriptType(scriptPtr);

                Debug.Assert(!scriptType.IsAbstract,
                    $"Cannot create script instance. The class '{scriptType.FullName}' is abstract.");

                if (argCount == 0)
                {
                    var constructor = DefaultConstructors.GetValue(scriptType, GetDefaultConstructor);
                    var instance = (GodotObject)RuntimeHelpers.GetUninitializedObject(scriptType);
                    instance.NativePtr = godotObject;
                    constructor.Invoke(instance);
                    return godot_bool.True;
                }

                if (!ScriptConstructors.GetValue(scriptType, CollectConstructors).TryGetValue(argCount, out var binding))
                    throw new MissingMemberException(
                        $"The class '{scriptType.FullName}' does not define a constructor that takes {argCount} parameters.");

                var obj = (GodotObject)RuntimeHelpers.GetUninitializedObject(scriptType);
                var parameters = binding.Convert;
                int paramCount = parameters.Length;

                SmallArguments small = default;
                using var rented = new NativeCallBuffer<object?>(paramCount, 4);
                Span<object?> invokeParams = paramCount <= 4 ? ((Span<object?>)small)[..paramCount] : rented.Span;

                for (int i = 0; i < paramCount; i++)
                    invokeParams[i] = parameters[i](*args[i]);

                obj.NativePtr = godotObject;

                binding.Constructor.Invoke(obj, invokeParams);

                return godot_bool.True;
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                return godot_bool.False;
            }
        }

        [UnmanagedCallersOnly]
        internal static unsafe void GetScriptNativeName(IntPtr scriptPtr, godot_string_name* outRes)
        {
            try
            {
                if (!_scriptTypeBiMap.TryGetScriptType(scriptPtr, out Type? scriptType))
                {
                    *outRes = default;
                    return;
                }

                var nativeName = GodotObject.InternalGetClassNativeBaseName(scriptType);

                if (nativeName == null)
                {
                    *outRes = default;
                    return;
                }

                *outRes = NativeFuncs.godotsharp_string_name_new_copy((godot_string_name)nativeName.NativeValue);
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                *outRes = default;
            }
        }

        [UnmanagedCallersOnly]
        internal static unsafe void GetGlobalClassName(godot_string* scriptPath, godot_string* outBaseType,
            godot_string* outIconPath, godot_bool* outIsAbstract, godot_bool* outIsTool, godot_string* outClassName)
        {
            // This method must always return the outBaseType for every script, even if the script is
            // not a global class. But if the script is not a global class it must return an empty
            // outClassName string since it should not have a name.
            string scriptPathStr = Marshaling.ConvertStringToManaged(*scriptPath);
            Debug.Assert(!string.IsNullOrEmpty(scriptPathStr), "Script path can't be empty.");

            if (!_pathTypeBiMap.TryGetScriptType(scriptPathStr, out Type? scriptType))
            {
                // Script at the given path does not exist, or it's not a C# type.
                // This is fine, it may be a path to a generic script and those can't be global classes.
                *outClassName = default;
                return;
            }

            if (outIconPath != null)
            {
                var iconAttr = GetScriptMetadata(scriptType).Icon;

                if (!string.IsNullOrEmpty(iconAttr?.Path))
                {
                    string iconPath = iconAttr.Path.IsAbsolutePath()
                        ? iconAttr.Path.SimplifyPath()
                        : scriptPathStr.GetBaseDir().PathJoin(iconAttr.Path).SimplifyPath();
                    *outIconPath = Marshaling.ConvertStringToNative(iconPath);
                }
            }

            if (outBaseType != null)
            {
                bool foundGlobalBaseScript = false;

                Type native = GodotObject.InternalGetClassNativeBase(scriptType);
                Type? top = scriptType.BaseType;

                while (top != null && top != native)
                {
                    if (IsGlobalClass(top))
                    {
                        *outBaseType = Marshaling.ConvertStringToNative(top.Name);
                        foundGlobalBaseScript = true;
                        break;
                    }

                    top = top.BaseType;
                }

                if (!foundGlobalBaseScript)
                {
                    string nativeName = native.GetCustomAttribute<GodotClassNameAttribute>(false)?.Name ?? native.Name;
                    *outBaseType = Marshaling.ConvertStringToNative(nativeName);
                }
            }

            if (outIsAbstract != null)
            {
                *outIsAbstract = scriptType.IsAbstract.ToGodotBool();
            }

            if (outIsTool != null)
            {
                *outIsTool = GetScriptMetadata(scriptType).InheritedTool.ToGodotBool();
            }

            if (!IsGlobalClass(scriptType))
            {
                // Scripts that are not global classes should not have a name.
                // Return an empty string to prevent the class from being registered
                // as a global class in the editor.
                *outClassName = default;
                return;
            }

            *outClassName = Marshaling.ConvertStringToNative(scriptType.Name);

            static bool IsGlobalClass(Type scriptType) =>
                GetScriptMetadata(scriptType).IsGlobal;
        }

        [UnmanagedCallersOnly]
        internal static void SetGodotObjectPtr(IntPtr gcHandlePtr, IntPtr newPtr)
        {
            try
            {
                var target = (GodotObject?)GCHandle.FromIntPtr(gcHandlePtr).Target;
                if (target != null)
                    target.NativePtr = newPtr;
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
            }
        }

        // Called from GodotPlugins
        // ReSharper disable once UnusedMember.Local
        public static void LookupScriptsInAssembly(Assembly assembly)
        {
            static void LookupScriptForClass(Type type)
            {
                if (type.GetCustomAttributes(typeof(ScriptPathAttribute), inherit: false) is not [ScriptPathAttribute scriptPathAttr, ..])
                    return;

                _scriptTypeBiMap.ReadWriteLock.EnterWriteLock();
                try
                {
                    _pathTypeBiMap.Add(scriptPathAttr.Path, type);
                }
                finally
                {
                    _scriptTypeBiMap.ReadWriteLock.ExitWriteLock();
                }
            }

            var assemblyHasScriptsAttr = assembly.GetCustomAttribute<AssemblyHasScriptsAttribute>();

            if (assemblyHasScriptsAttr == null)
                return;

            if (assemblyHasScriptsAttr.RequiresLookup)
            {
                // This is supported for scenarios where specifying all types would be cumbersome,
                // such as when disabling C# source generators (for whatever reason) or when using a
                // language other than C# that has nothing similar to source generators to automate it.

                var typeOfGodotObject = typeof(GodotObject);

                foreach (var type in assembly.GetTypes())
                {
                    if (type.IsNested)
                        continue;

                    if (!typeOfGodotObject.IsAssignableFrom(type))
                        continue;

                    LookupScriptForClass(type);
                }
            }
            else
            {
                // This is the most likely scenario as we use C# source generators

                var scriptTypes = assemblyHasScriptsAttr.ScriptTypes;

                if (scriptTypes != null)
                {
                    foreach (var type in scriptTypes)
                    {
                        LookupScriptForClass(type);
                    }
                }
            }

            // This method may be called before initialization.
            if (NativeFuncs.godotsharp_dotnet_module_is_initialized().ToBool() && Engine.IsEditorHint())
            {
                if (_pathTypeBiMap.Paths.Count > 0)
                {
                    Callable.From(() =>
                    {
                        var scriptPaths = new string[_pathTypeBiMap.Paths.Count];
                        _pathTypeBiMap.Paths.CopyTo(scriptPaths, 0);
                        using godot_packed_string_array scriptPathsNative =
                            Marshaling.ConvertSystemArrayToNativePackedStringArray(scriptPaths);
                        NativeFuncs.godotsharp_internal_editor_file_system_update_files(scriptPathsNative);
                    }).CallDeferred();
                }
            }
        }

        [UnmanagedCallersOnly]
        internal static unsafe void RaiseEventSignal(IntPtr ownerGCHandlePtr,
            godot_string_name* eventSignalName, godot_variant** args, int argCount, godot_bool* outOwnerIsNull)
        {
            try
            {
                var owner = (GodotObject?)GCHandle.FromIntPtr(ownerGCHandlePtr).Target;

                if (owner == null)
                {
                    *outOwnerIsNull = godot_bool.True;
                    return;
                }

                *outOwnerIsNull = godot_bool.False;

                owner.RaiseGodotClassSignalCallbacks(CustomUnsafe.AsRef(eventSignalName),
                    new NativeVariantPtrArgs(args, argCount));
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                *outOwnerIsNull = godot_bool.False;
            }
        }

        [UnmanagedCallersOnly]
        internal static unsafe void RaiseEventSignalViaTrampoline(
            RaiseSignalTrampolineDelegate raiseSignalTrampoline,
            IntPtr ownerGCHandlePtr, godot_variant** args, int argCount,
            godot_variant_call_error* refCallError, godot_bool* outOwnerIsNull)
        {
            try
            {
                object? owner = GCHandle.FromIntPtr(ownerGCHandlePtr).Target;

                if (owner == null)
                {
                    *outOwnerIsNull = godot_bool.True;
                    return;
                }

                *outOwnerIsNull = godot_bool.False;

                raiseSignalTrampoline(owner, new NativeVariantPtrArgs(args, argCount), ref *refCallError);
            }
            catch (Exception e)
            {
                refCallError->Error = godot_variant_call_error_error.GODOT_CALL_ERROR_CALL_ERROR_INVALID_METHOD;
                ExceptionUtils.LogException(e);
                *outOwnerIsNull = godot_bool.False;
            }
        }

        [UnmanagedCallersOnly]
        internal static godot_bool ScriptIsOrInherits(IntPtr scriptPtr, IntPtr scriptPtrMaybeBase)
        {
            try
            {
                if (!_scriptTypeBiMap.TryGetScriptType(scriptPtr, out Type? scriptType))
                    return godot_bool.False;

                if (!_scriptTypeBiMap.TryGetScriptType(scriptPtrMaybeBase, out Type? maybeBaseType))
                    return godot_bool.False;

                return (scriptType == maybeBaseType || maybeBaseType.IsAssignableFrom(scriptType)).ToGodotBool();
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                return godot_bool.False;
            }
        }

        [UnmanagedCallersOnly]
        internal static unsafe godot_bool AddScriptBridge(IntPtr scriptPtr, godot_string* scriptPath)
        {
            try
            {
                string scriptPathStr = Marshaling.ConvertStringToManaged(*scriptPath);
                return AddScriptBridgeCore(scriptPtr, scriptPathStr).ToGodotBool();
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                return godot_bool.False;
            }
        }

        private static bool AddScriptBridgeCore(IntPtr scriptPtr, string scriptPath)
        {
            _scriptTypeBiMap.ReadWriteLock.EnterUpgradeableReadLock();
            try
            {
                if (!_scriptTypeBiMap.IsScriptRegistered(scriptPtr))
                {
                    if (!_pathTypeBiMap.TryGetScriptType(scriptPath, out Type? scriptType))
                        return false;

                    _scriptTypeBiMap.ReadWriteLock.EnterWriteLock();
                    try
                    {
                        _scriptTypeBiMap.Add(scriptPtr, scriptType);
                    }
                    finally
                    {
                        _scriptTypeBiMap.ReadWriteLock.ExitWriteLock();
                    }
                }
            }
            finally
            {
                _scriptTypeBiMap.ReadWriteLock.ExitUpgradeableReadLock();
            }

            return true;
        }

        [UnmanagedCallersOnly]
        internal static unsafe void GetOrCreateScriptBridgeForPath(godot_string* scriptPath, godot_ref* outScript)
        {
            string scriptPathStr = Marshaling.ConvertStringToManaged(*scriptPath);

            if (!_pathTypeBiMap.TryGetScriptType(scriptPathStr, out Type? scriptType))
            {
                NativeFuncs.godotsharp_internal_new_csharp_script(outScript);
                return;
            }

            Debug.Assert(!scriptType.IsGenericTypeDefinition,
                $"Cannot get or create script for a generic type definition '{scriptType.FullName}'. Path: '{scriptPathStr}'.");

            GetOrCreateScriptBridgeForType(scriptType, outScript);
        }

        private static unsafe void GetOrCreateScriptBridgeForType(Type scriptType, godot_ref* outScript)
        {
            _scriptTypeBiMap.ReadWriteLock.EnterUpgradeableReadLock();
            try
            {
                if (_scriptTypeBiMap.TryGetScriptPtr(scriptType, out IntPtr scriptPtr))
                {
                    // Use existing
                    NativeFuncs.godotsharp_ref_new_from_ref_counted_ptr(out *outScript, scriptPtr);
                    return;
                }

                // This path is slower, but it's only executed for the first instantiation of the type
                CreateScriptBridgeForType(scriptType, outScript);
            }
            finally
            {
                _scriptTypeBiMap.ReadWriteLock.ExitUpgradeableReadLock();
            }

            NativeFuncs.godotsharp_internal_reload_registered_script(outScript->Reference);
        }

        internal static unsafe void GetOrLoadOrCreateScriptForType(Type scriptType, godot_ref* outScript)
        {
            static bool GetPathOtherwiseGetOrCreateScript(Type scriptType, godot_ref* outScript,
                [MaybeNullWhen(false)] out string scriptPath)
            {
                _scriptTypeBiMap.ReadWriteLock.EnterUpgradeableReadLock();
                try
                {
                    if (_scriptTypeBiMap.TryGetScriptPtr(scriptType, out IntPtr scriptPtr))
                    {
                        // Use existing
                        NativeFuncs.godotsharp_ref_new_from_ref_counted_ptr(out *outScript, scriptPtr);
                        scriptPath = null;
                        return false;
                    }

                    // This path is slower, but it's only executed for the first instantiation of the type

                    if (_pathTypeBiMap.TryGetScriptPath(scriptType, out scriptPath))
                        return true;

                    if (scriptType.IsConstructedGenericType)
                    {
                        // If the script type is generic, also try looking for the path of the generic type definition
                        // since we can use it to create the script.
                        Type genericTypeDefinition = scriptType.GetGenericTypeDefinition();
                        if (_pathTypeBiMap.TryGetGenericTypeDefinitionPath(genericTypeDefinition, out scriptPath))
                            return true;
                    }

                    CreateScriptBridgeForType(scriptType, outScript);
                    scriptPath = null;
                }
                finally
                {
                    _scriptTypeBiMap.ReadWriteLock.ExitUpgradeableReadLock();
                }

                NativeFuncs.godotsharp_internal_reload_registered_script(outScript->Reference);
                return false;
            }

            static string GetVirtualConstructedGenericTypeScriptPath(Type scriptType, string scriptPath)
            {
                // Constructed generic types all have the same path which is not allowed by Godot
                // (every Resource must have a unique path). So we create a unique "virtual" path
                // for each type.

                if (!scriptPath.StartsWith("res://", StringComparison.Ordinal))
                {
                    throw new ArgumentException("Script path must start with 'res://'.", nameof(scriptPath));
                }

                var relative = scriptPath.AsSpan("res://".Length);
                return $"csharp://{relative}:{scriptType}.cs";
            }

            if (GetPathOtherwiseGetOrCreateScript(scriptType, outScript, out string? scriptPath))
            {
                // This path is slower, but it's only executed for the first instantiation of the type

                if (scriptType.IsConstructedGenericType &&
                    !scriptPath.StartsWith("csharp://", StringComparison.Ordinal))
                {
                    // If the script type is generic it can't be loaded using the real script path.
                    // Construct a virtual path unique to this constructed generic type and add it
                    // to the path bimap so they can be found later by their virtual path.
                    // IMPORTANT: The virtual path must be added to _pathTypeBiMap before the first
                    // load of the script, otherwise the loaded script won't be added to _scriptTypeBiMap.
                    scriptPath = GetVirtualConstructedGenericTypeScriptPath(scriptType, scriptPath);

                    _scriptTypeBiMap.ReadWriteLock.EnterWriteLock();
                    try
                    {
                        _pathTypeBiMap.Add(scriptPath, scriptType);
                    }
                    finally
                    {
                        _scriptTypeBiMap.ReadWriteLock.ExitWriteLock();
                    }
                }

                // This must be done outside the read-write lock, as the script resource loading can lock it
                using godot_string scriptPathIn = Marshaling.ConvertStringToNative(scriptPath);
                if (!NativeFuncs.godotsharp_internal_script_load(scriptPathIn, outScript).ToBool())
                {
                    GD.PushError($"Cannot load script for type '{scriptType.FullName}'. Path: '{scriptPath}'.");

                    // If loading of the script fails, best we can do create a new script
                    // with no path, as we do for types without an associated script file.
                    GetOrCreateScriptBridgeForType(scriptType, outScript);
                }

                if (scriptType.IsConstructedGenericType)
                {
                    // When reloading generic scripts they won't be added to the script bimap because their
                    // virtual path won't be in the path bimap yet. The current method executes when a derived type
                    // is trying to get or create the script for their base type. The code above has now added
                    // the virtual path to the path bimap and loading the script with that path should retrieve
                    // any existing script, so now we have a chance to make sure it's added to the script bimap.
                    AddScriptBridgeCore(outScript->Reference, scriptPath);
                }
            }
        }

        /// <summary>
        /// WARNING: We need to make sure that after unlocking the bimap, we call godotsharp_internal_reload_registered_script
        /// </summary>
        private static unsafe void CreateScriptBridgeForType(Type scriptType, godot_ref* outScript)
        {
            Debug.Assert(!scriptType.IsGenericTypeDefinition,
                $"Script type must be a constructed generic type or not generic at all. Type: {scriptType}.");

            _scriptTypeBiMap.ReadWriteLock.EnterWriteLock();
            try
            {
                NativeFuncs.godotsharp_internal_new_csharp_script(outScript);
                IntPtr scriptPtr = outScript->Reference;

                _scriptTypeBiMap.Add(scriptPtr, scriptType);
            }
            finally
            {
                _scriptTypeBiMap.ReadWriteLock.ExitWriteLock();
            }
        }

        [UnmanagedCallersOnly]
        internal static void RemoveScriptBridge(IntPtr scriptPtr)
        {
            _scriptTypeBiMap.ReadWriteLock.EnterWriteLock();
            try
            {
                _scriptTypeBiMap.Remove(scriptPtr);
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
            }
            finally
            {
                _scriptTypeBiMap.ReadWriteLock.ExitWriteLock();
            }
        }

        [UnmanagedCallersOnly]
        internal static godot_bool TryReloadRegisteredScriptWithClass(IntPtr scriptPtr)
        {
            _scriptTypeBiMap.ReadWriteLock.EnterUpgradeableReadLock();
            try
            {
                if (_scriptTypeBiMap.TryGetScriptType(scriptPtr, out _))
                {
                    // NOTE:
                    // Currently, we reload all scripts, not only the ones from the unloaded ALC.
                    // As such, we need to handle this case instead of treating it as an error.
                    NativeFuncs.godotsharp_internal_reload_registered_script(scriptPtr);
                    return godot_bool.True;
                }

                if (!_scriptDataForReload.TryGetValue(scriptPtr, out var dataForReload))
                {
                    GD.PushError("Missing class qualified name for reloading script");
                    return godot_bool.False;
                }

                _ = _scriptDataForReload.TryRemove(scriptPtr, out _);

                if (dataForReload.assemblyName == null)
                {
                    GD.PushError(
                        $"Missing assembly name of class '{dataForReload.classFullName}' for reloading script");
                    return godot_bool.False;
                }

                var scriptType = ReflectionUtils.FindTypeInLoadedAssemblies(dataForReload.assemblyName,
                    dataForReload.classFullName);

                if (scriptType == null)
                {
                    // The class was removed, can't reload
                    return godot_bool.False;
                }

                if (!typeof(GodotObject).IsAssignableFrom(scriptType))
                {
                    // The class no longer inherits GodotObject, can't reload
                    return godot_bool.False;
                }

                _scriptTypeBiMap.ReadWriteLock.EnterWriteLock();
                try
                {
                    _scriptTypeBiMap.Add(scriptPtr, scriptType);
                }
                finally
                {
                    _scriptTypeBiMap.ReadWriteLock.ExitWriteLock();
                }

                NativeFuncs.godotsharp_internal_reload_registered_script(scriptPtr);

                return godot_bool.True;
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                return godot_bool.False;
            }
            finally
            {
                _scriptTypeBiMap.ReadWriteLock.ExitUpgradeableReadLock();
            }
        }

        private static unsafe void GetScriptTypeInfo(Type scriptType, godot_csharp_type_info* outTypeInfo)
        {
            var metadata = GetScriptMetadata(scriptType);
            StringName? nativeBase = GodotObject.InternalGetClassNativeBaseName(scriptType);
            outTypeInfo->ClassName = Marshaling.ConvertStringToNative(ReflectionUtils.ConstructTypeName(scriptType));
            outTypeInfo->NativeBaseName = nativeBase != null
                ? NativeFuncs.godotsharp_string_name_new_copy((godot_string_name)nativeBase.NativeValue)
                : default;
            outTypeInfo->IconPath = Marshaling.ConvertStringToNative(metadata.Icon?.Path);
            outTypeInfo->IsTool = metadata.IsTool.ToGodotBool();
            outTypeInfo->IsGlobalClass = metadata.IsGlobal.ToGodotBool();
            outTypeInfo->IsAbstract = scriptType.IsAbstract.ToGodotBool();
            outTypeInfo->IsGenericTypeDefinition = scriptType.IsGenericTypeDefinition.ToGodotBool();
            outTypeInfo->IsConstructedGenericType = scriptType.IsConstructedGenericType.ToGodotBool();
        }

        private static readonly ConditionalWeakTable<Type, ScriptMetadata> ScriptMetadataCache = new();

        private static ScriptMetadata GetScriptMetadata(Type type) =>
            ScriptMetadataCache.GetValue(type, static t => new ScriptMetadata(t));

        private sealed class ScriptMetadata
        {
            internal readonly IconAttribute? Icon;
            internal readonly bool IsGlobal;
            internal readonly bool IsTool;
            internal readonly bool InheritedTool;

            internal ScriptMetadata(Type type)
            {
                Icon = type.GetCustomAttribute<IconAttribute>(inherit: false);
                IsGlobal = type.IsDefined(typeof(GlobalClassAttribute), inherit: false);
                InheritedTool = Attribute.IsDefined(type, typeof(ToolAttribute));
                // Nested scripts and GodotTools also run in the editor without an explicit attribute.
                IsTool = type.IsDefined(typeof(ToolAttribute), inherit: false)
                    || (type.IsNested && type.DeclaringType?.IsDefined(typeof(ToolAttribute), inherit: false) == true)
                    || type.Assembly.GetName().Name == "GodotTools";
            }
        }

        [ThreadStatic] private static TrampolineCollectorPool? _cachedTrampolineCollectorPool;

        [UnmanagedCallersOnly]
        internal static unsafe void UpdateScriptTrampolines(
            IntPtr scriptPtr, godot_bool* outShouldFallbackToLegacyTrampolines,
            TryAddMethodTrampolineDelegate tryAddMethodTrampoline,
            TryAddPropertyTrampolineDelegate tryAddPropertyTrampoline,
            TryAddRaiseSignalTrampolineDelegate tryAddRaiseSignalTrampoline)
        {
            try
            {
                var scriptType = _scriptTypeBiMap.GetScriptType(scriptPtr);
                Debug.Assert(!scriptType.IsGenericTypeDefinition,
                    $"Script type must be a constructed generic type or not generic at all. Type: {scriptType}.");

                // A nested registration must not overwrite the active script pointer.
                var cached = _cachedTrampolineCollectorPool;
                _cachedTrampolineCollectorPool = null;
                var pool = cached ?? new TrampolineCollectorPool(
                    new(new(scriptPtr, tryAddMethodTrampoline),
                        new(scriptPtr, tryAddPropertyTrampoline),
                        new(scriptPtr, tryAddRaiseSignalTrampoline)),
                    new(includeAncestors: true));
                try
                {
                    if (cached.HasValue)
                        pool.Collectors.UpdateCollectors(scriptPtr, tryAddMethodTrampoline,
                            tryAddPropertyTrampoline, tryAddRaiseSignalTrampoline);
                    GetGodotClassTrampolinesForType(scriptType, pool);
                }
                finally
                {
                    _cachedTrampolineCollectorPool = pool;
                }

                *outShouldFallbackToLegacyTrampolines = LegacyBindings.GetValue(scriptType,
                    static t => new LegacyBindingInfo(t)).LegacyTrampolines.ToGodotBool();
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
            }
        }

        private static readonly ConditionalWeakTable<Type, LegacyBindingInfo> LegacyBindings = new();

        private sealed class LegacyBindingInfo
        {
            internal readonly bool LegacyTrampolines;

            internal LegacyBindingInfo(Type scriptType)
            {
                Type native = GodotObject.InternalGetClassNativeBase(scriptType);

                // No need to check for "HasGodotClassMethod" nor "HasGodotClassSignal",
                // as these always accompany "InvokeGodotClassMethod" and "RaiseGodotClassSignalCallbacks".
                LegacyTrampolines =
                    (DoesUserScriptContainMethod("InvokeGodotClassMethod")
                     || DoesUserScriptContainMethod("SetGodotClassPropertyValue")
                     || DoesUserScriptContainMethod("GetGodotClassPropertyValue")
                     || DoesUserScriptContainMethod("RaiseGodotClassSignalCallbacks"));

                bool DoesUserScriptContainMethod(string methodName)
                {
                    var methodInfo = scriptType.GetMethod(methodName,
                        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

                    if (methodInfo == null)
                        return false;

                    for (Type? top = scriptType; top != null && top != native; top = top.BaseType)
                    {
                        if (methodInfo.DeclaringType == top)
                            return true;
                    }

                    return false;
                }
            }
        }

        private static readonly ConditionalWeakTable<Type, Dictionary<string, RpcAttribute>> RpcMethods = new();

        private static Dictionary<string, RpcAttribute> CollectRpcMethods(Type scriptType)
        {
            // Resolve each declaring type once even when many scripts share a base.
            // Never mutate an inherited map. The first derived declaration wins.
            Type? parent = scriptType.BaseType;
            Type native = GodotObject.InternalGetClassNativeBase(scriptType);
            if (scriptType == native)
                return EmptyRpcMethods;
            var inherited = parent == null || parent == native
                ? EmptyRpcMethods
                : RpcMethods.GetValue(parent, CollectRpcMethods);
            Dictionary<string, RpcAttribute>? own = null;
            foreach (var method in scriptType.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance |
                                                        BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (method.GetCustomAttribute<RpcAttribute>(inherit: false) is { } rpc)
                {
                    own ??= new(StringComparer.Ordinal);
                    own.TryAdd(method.Name, rpc);
                }
            }
            if (own == null)
                return inherited;
            foreach (var pair in inherited)
                own.TryAdd(pair.Key, pair.Value);
            return own;
        }

        private static readonly Dictionary<string, RpcAttribute> EmptyRpcMethods = new(StringComparer.Ordinal);

        // One independent stack cache per script update, including nested updates.
        // Native dictionaries retain their own key references.
        private enum MetadataKey { Name, Type, Usage, ClassName, ReturnVal, Params, Flags, RpcMode, CallLocal, TransferMode, Channel, Count }

        private readonly ref struct MetadataKeys
        {
            private readonly Span<godot_variant.movable> _names;

            internal MetadataKeys(Span<godot_variant.movable> names)
            {
                names.Clear();
                _names = names;
            }

            internal void Set(scoped in godot_dictionary destination, MetadataKey key, godot_variant value)
            {
                using (value)
                {
                    ref var name = ref _names[(int)key].DangerousSelfRef;
                    if (name.Type == Variant.Type.Nil)
                    {
                        name = VariantUtils.CreateFromString(key switch
                        {
                            MetadataKey.Name => "name",
                            MetadataKey.Type => "type",
                            MetadataKey.Usage => "usage",
                            MetadataKey.ClassName => "class_name",
                            MetadataKey.ReturnVal => "return_val",
                            MetadataKey.Params => "params",
                            MetadataKey.Flags => "flags",
                            MetadataKey.RpcMode => "rpc_mode",
                            MetadataKey.CallLocal => "call_local",
                            MetadataKey.TransferMode => "transfer_mode",
                            MetadataKey.Channel => "channel",
                            _ => throw new ArgumentOutOfRangeException(nameof(key)),
                        });
                    }
                    var self = destination;
                    NativeFuncs.godotsharp_dictionary_set_value(ref self, name, value);
                }
            }

            public void Dispose()
            {
                foreach (ref var name in _names)
                    name.DangerousSelfRef.Dispose();
            }
        }

        private static void AppendMetadata(scoped in godot_array destination, godot_variant value)
        {
            using (value)
            {
                var self = destination;
                NativeFuncs.godotsharp_array_add(ref self, value);
            }
        }

        private static godot_variant PropertyMetadata(scoped in MetadataKeys keys, in PropertyInfo property)
        {
            using var info = NativeFuncs.godotsharp_dictionary_new();
            keys.Set(info, MetadataKey.Name, VariantUtils.CreateFromStringName(property.Name));
            keys.Set(info, MetadataKey.Type, VariantUtils.CreateFromInt((int)property.Type));
            keys.Set(info, MetadataKey.Usage, VariantUtils.CreateFromInt((int)property.Usage));
            if (property.ClassName != null)
                keys.Set(info, MetadataKey.ClassName, VariantUtils.CreateFromStringName(property.ClassName));
            return VariantUtils.CreateFromDictionary(info);
        }

        private static godot_variant ArgumentMetadata(scoped in MetadataKeys keys, List<PropertyInfo>? arguments)
        {
            using var parameters = NativeFuncs.godotsharp_array_new();
            if (arguments != null)
                foreach (var argument in arguments)
                    AppendMetadata(parameters, PropertyMetadata(keys, argument));
            return VariantUtils.CreateFromArray(parameters);
        }

        [UnmanagedCallersOnly]
        internal static unsafe void UpdateScriptClassInfo(IntPtr scriptPtr, godot_csharp_type_info* outTypeInfo,
            godot_array* outMethodsDest, godot_dictionary* outRpcFunctionsDest, godot_dictionary* outEventSignalsDest,
            godot_ref* outBaseScript)
        {
            try
            {
                var scriptType = _scriptTypeBiMap.GetScriptType(scriptPtr);
                Debug.Assert(!scriptType.IsGenericTypeDefinition,
                    $"Script type must be a constructed generic type or not generic at all. Type: {scriptType}.");

                GetScriptTypeInfo(scriptType, outTypeInfo);

                Type native = GodotObject.InternalGetClassNativeBase(scriptType);

                using var keys = new MetadataKeys(stackalloc godot_variant.movable[(int)MetadataKey.Count]);
                var methods = *outMethodsDest;
                if (scriptType != native && GetMethodListForType(scriptType) is { } methodList)
                {
                    foreach (var method in methodList)
                    {
                        using var info = NativeFuncs.godotsharp_dictionary_new();
                        keys.Set(info, MetadataKey.Name, VariantUtils.CreateFromStringName(method.Name));
                        keys.Set(info, MetadataKey.ReturnVal, PropertyMetadata(keys, method.ReturnVal));
                        keys.Set(info, MetadataKey.Params, ArgumentMetadata(keys, method.Arguments));
                        keys.Set(info, MetadataKey.Flags, VariantUtils.CreateFromInt((int)method.Flags));
                        AppendMetadata(methods, VariantUtils.CreateFromDictionary(info));
                    }
                }

                var rpcFunctions = *outRpcFunctionsDest;
                foreach (var (methodName, rpcAttr) in RpcMethods.GetValue(scriptType, CollectRpcMethods))
                {
                    using var config = NativeFuncs.godotsharp_dictionary_new();
                    keys.Set(config, MetadataKey.RpcMode, VariantUtils.CreateFromInt((long)rpcAttr.Mode));
                    keys.Set(config, MetadataKey.CallLocal, VariantUtils.CreateFromBool(rpcAttr.CallLocal));
                    keys.Set(config, MetadataKey.TransferMode, VariantUtils.CreateFromInt((long)rpcAttr.TransferMode));
                    keys.Set(config, MetadataKey.Channel, VariantUtils.CreateFromInt(rpcAttr.TransferChannel));
                    using var rpcName = VariantUtils.CreateFromString(methodName);
                    using var rpcConfig = VariantUtils.CreateFromDictionary(config);
                    NativeFuncs.godotsharp_dictionary_set_value(ref rpcFunctions, rpcName, rpcConfig);
                }

                var signals = *outEventSignalsDest;
                if (scriptType != native && GetSignalListForType(scriptType) is { } signalList)
                {
                    foreach (var signal in signalList)
                    {
                        using var name = VariantUtils.CreateFromString(signal.Name);
                        using var parameters = ArgumentMetadata(keys, signal.Arguments);
                        scoped godot_dictionary self = signals;
                        // Preserve the first declaration with one managed/native crossing.
                        _ = NativeFuncs.godotsharp_dictionary_try_add(ref self, name, parameters);
                    }
                }

                // Base script

                var baseType = scriptType.BaseType;
                if (baseType != null && baseType != native)
                {
                    GetOrLoadOrCreateScriptForType(baseType, outBaseScript);
                }
                else
                {
                    *outBaseScript = default;
                }
            }
            catch (Exception e)
            {
                // Native storage remains initialized. Roll back partial metadata before
                // reporting the failure, including any script acquired during loading.
                NativeFuncs.godotsharp_array_resize(ref *outMethodsDest, 0);
                NativeFuncs.godotsharp_dictionary_clear(ref *outRpcFunctionsDest);
                NativeFuncs.godotsharp_dictionary_clear(ref *outEventSignalsDest);
                outBaseScript->Dispose();
                outTypeInfo->ClassName.Dispose();
                outTypeInfo->NativeBaseName.Dispose();
                outTypeInfo->IconPath.Dispose();
                *outTypeInfo = default;
                ExceptionUtils.LogException(e);
            }
        }

        private const BindingFlags GeneratedFlags = BindingFlags.DeclaredOnly | BindingFlags.Static |
            BindingFlags.NonPublic | BindingFlags.Public;

        // Cache the generated entry points, never their mutable results. The value may
        // refer back to its weak key without keeping a collectible script assembly alive.
        private sealed class GeneratedCall<T>(T? target) where T : Delegate
        {
            public T? Target { get; } = target;
        }

        private sealed class GeneratedMethod<T>(string name) where T : Delegate
        {
            private readonly ConditionalWeakTable<Type, GeneratedCall<T>> _calls = new();

            public T? Get(Type type)
            {
                if (!_calls.TryGetValue(type, out var call))
                    call = _calls.GetValue(type, Bind);
                return call.Target;
            }

            private GeneratedCall<T> Bind(Type type) =>
                new(type.GetMethod(name, GeneratedFlags)?.CreateDelegate<T>());
        }

        private static readonly GeneratedMethod<Func<List<MethodInfo>?>> Signals = new("GetGodotSignalList");
        private static readonly GeneratedMethod<Func<List<MethodInfo>?>> Methods = new("GetGodotMethodList");
        private static readonly GeneratedMethod<Func<List<PropertyInfo>?>> Properties = new("GetGodotPropertyList");
        private static readonly GeneratedMethod<Func<object?>> Defaults = new("GetGodotPropertyDefaultValues");
        private static readonly GeneratedMethod<InvokeGodotClassStaticMethodDelegate> StaticDispatch = new("InvokeGodotClassStaticMethod");
        private static readonly GeneratedMethod<Func<Type?>> InternalType = new("GetGodotClassGodotInternalType");
        private static readonly GeneratedMethod<Action<TrampolineCollectors, TrampolineCollectionOptions>> Trampolines =
            new("GetGodotClassTrampolines");

        private static List<MethodInfo>? GetSignalListForType(Type type) => Signals.Get(type)?.Invoke();
        private static List<MethodInfo>? GetMethodListForType(Type type) => Methods.Get(type)?.Invoke();

        private readonly struct TrampolineCollectorPool(
            TrampolineCollectors collectors,
            TrampolineCollectionOptions collectionOptions)
        {
            public TrampolineCollectors Collectors { get; } = collectors;
            public TrampolineCollectionOptions CollectionOptions { get; } = collectionOptions;
        }

        private static void GetGodotClassTrampolinesForType(Type type, TrampolineCollectorPool pool)
        {
            Type? internalType = type.IsGenericType
                ? InternalType.Get(type)?.Invoke()
                : type.GetNestedType("GodotInternal", GeneratedFlags);
            if (internalType != null)
                Trampolines.Get(internalType)?.Invoke(pool.Collectors, pool.CollectionOptions);
        }

#pragma warning disable IDE1006 // Naming rule violation
        // ReSharper disable once InconsistentNaming
        // ReSharper disable once NotAccessedField.Local
        [StructLayout(LayoutKind.Sequential)]
        private ref struct godotsharp_property_info
        {
            // Careful with padding...
            public godot_string_name Name; // Not owned
            public godot_string HintString;
            public int Type;
            public int Hint;
            public int Usage;
            public unsafe godot_string_name* ClassName; // Not owned
            public godot_bool Exported;

            public void Dispose()
            {
                HintString.Dispose();
            }
        }
#pragma warning restore IDE1006

        [UnmanagedCallersOnly]
        internal static unsafe void GetPropertyInfoList(IntPtr scriptPtr,
            delegate* unmanaged<IntPtr, godot_string*, void*, int, void> addPropInfoFunc)
        {
            try
            {
                Type scriptType = _scriptTypeBiMap.GetScriptType(scriptPtr);
                GetPropertyInfoListForType(scriptType, scriptPtr, addPropInfoFunc);
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
            }
        }

        private static unsafe void GetPropertyInfoListForType(Type type, IntPtr scriptPtr,
            delegate* unmanaged<IntPtr, godot_string*, void*, int, void> addPropInfoFunc)
        {
            try
            {
                var properties = Properties.Get(type)?.Invoke();
                if (properties == null || properties.Count <= 0)
                    return;

                int length = properties.Count;

                int stride = sizeof(godotsharp_property_info) + sizeof(godot_string_name);
                int words = checked((length * stride + sizeof(long) - 1) / sizeof(long));
                using var scratch = new NativeCallBuffer<long>(words, MetadataStackWords);
                Span<long> buffer = words <= MetadataStackWords ? stackalloc long[words] : scratch.Span;
                fixed (long* storage = buffer)
                {
                    var interopProperties = (godotsharp_property_info*)storage;
                    var names = (godot_string_name*)(interopProperties + length);
                    int initialized = 0;
                    try
                    {
                        for (int i = 0; i < length; i++)
                        {
                            var property = properties[i];
                            if (property.ClassName != null)
                                names[i] = (godot_string_name)property.ClassName.NativeValue;

                            godotsharp_property_info interopProperty = new()
                            {
                                Type = (int)property.Type,
                                Name = (godot_string_name)property.Name.NativeValue, // Not owned
                                Hint = (int)property.Hint,
                                HintString = Marshaling.ConvertStringToNative(property.HintString),
                                Usage = (int)property.Usage,
                                ClassName = property.ClassName is not null
                                    ? &names[i] // Not owned
                                    : null,
                                Exported = property.Exported.ToGodotBool(),
                            };

                            interopProperties[i] = interopProperty;
                            initialized++;
                        }

                        using godot_string currentClassName =
                            Marshaling.ConvertStringToNative(ReflectionUtils.ConstructTypeName(type));

                        addPropInfoFunc(scriptPtr, &currentClassName, interopProperties, length);

                        // We're borrowing the native value of the StringName entries.
                        // The dictionary needs to be kept alive until `addPropInfoFunc` returns.
                        GC.KeepAlive(properties);
                    }
                    finally
                    {
                        for (int i = 0; i < initialized; i++)
                            interopProperties[i].Dispose();
                    }
                }
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
            }
        }

#pragma warning disable IDE1006 // Naming rule violation
        // ReSharper disable once InconsistentNaming
        // ReSharper disable once NotAccessedField.Local
        [StructLayout(LayoutKind.Sequential)]
        private ref struct godotsharp_property_def_val_pair
        {
            // Careful with padding...
            public godot_string_name Name; // Not owned
            public godot_variant Value; // Borrowed except for legacy conversions.
        }
#pragma warning restore IDE1006

        private delegate bool InvokeGodotClassStaticMethodDelegate(in godot_string_name method,
            NativeVariantPtrArgs args, out godot_variant ret);

        [UnmanagedCallersOnly]
        internal static unsafe godot_bool CallStatic(IntPtr scriptPtr, godot_string_name* method,
            godot_variant** args, int argCount, godot_variant_call_error* refCallError, godot_variant* outRet)
        {
            try
            {
                Type scriptType = _scriptTypeBiMap.GetScriptType(scriptPtr);

                Type? top = scriptType;
                Type native = GodotObject.InternalGetClassNativeBase(top);

                while (top != null && top != native)
                {
                    var dispatch = StaticDispatch.Get(top);
                    if (dispatch != null && dispatch(CustomUnsafe.AsRef(method),
                            new NativeVariantPtrArgs(args, argCount), out godot_variant retValue))
                    {
                        *outRet = retValue;
                        return godot_bool.True;
                    }

                    top = top.BaseType;
                }
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                *outRet = default;
                return godot_bool.False;
            }

            *outRet = default;
            (*refCallError).Error = godot_variant_call_error_error.GODOT_CALL_ERROR_CALL_ERROR_INVALID_METHOD;
            return godot_bool.False;
        }

        [UnmanagedCallersOnly]
        internal static unsafe godot_bool CallStaticWithTrampoline(MethodTrampolineDelegate methodTrampoline,
            godot_variant** args, int argCount, godot_variant_call_error* refCallError, godot_variant* outRet)
        {
            try
            {
                *outRet = methodTrampoline(null, new NativeVariantPtrArgs(args, argCount), ref *refCallError);
                return godot_bool.True;
            }
            catch (Exception e)
            {
                refCallError->Error = godot_variant_call_error_error.GODOT_CALL_ERROR_CALL_ERROR_INVALID_METHOD;
                ExceptionUtils.LogException(e);
                *outRet = default;
                return godot_bool.False;
            }
        }

        [UnmanagedCallersOnly]
        internal static unsafe void GetPropertyDefaultValues(IntPtr scriptPtr,
            delegate* unmanaged<IntPtr, void*, int, void> addDefValFunc)
        {
            try
            {
                Type? top = _scriptTypeBiMap.GetScriptType(scriptPtr);
                Type native = GodotObject.InternalGetClassNativeBase(top);

                while (top != null && top != native)
                {
                    GetPropertyDefaultValuesForType(top, scriptPtr, addDefValFunc);

                    top = top.BaseType;
                }
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
            }
        }

        [SkipLocalsInit]
        private static unsafe void GetPropertyDefaultValuesForType(Type type, IntPtr scriptPtr,
            delegate* unmanaged<IntPtr, void*, int, void> addDefValFunc)
        {
            try
            {
                var defaultValuesObj = Defaults.Get(type)?.Invoke();
                if (defaultValuesObj == null)
                    return;

                var legacy = defaultValuesObj as Dictionary<StringName, object>;
                var current = defaultValuesObj as Dictionary<StringName, Variant>;
                int length = legacy?.Count ?? current?.Count ?? 0;
                if (length == 0)
                    return;

                int words = checked((length * sizeof(godotsharp_property_def_val_pair) + sizeof(long) - 1) / sizeof(long));
                using var scratch = new NativeCallBuffer<long>(words, MetadataStackWords);
                Span<long> buffer = words <= MetadataStackWords ? stackalloc long[words] : scratch.Span;
                fixed (long* storage = buffer)
                {
                    var interopDefaultValues = (godotsharp_property_def_val_pair*)storage;
                    int written = 0;
                    try
                    {
                        if (legacy != null)
                        {
                            foreach (var pair in legacy)
                            {
                                interopDefaultValues[written].Name = (godot_string_name)pair.Key.NativeValue;
                                interopDefaultValues[written].Value =
                                    DelegateUtils.RuntimeTypeConversionHelper.ConvertToVariant(pair.Value);
                                written++;
                            }
                        }
                        else
                        {
                            foreach (var pair in current!)
                            {
                                interopDefaultValues[written].Name = (godot_string_name)pair.Key.NativeValue;
                                interopDefaultValues[written].Value = (godot_variant)pair.Value.NativeVar;
                                written++;
                            }
                        }

                        addDefValFunc(scriptPtr, interopDefaultValues, written);
                    }
                    finally
                    {
                        // Legacy values were converted here. Current values belong to the caller.
                        if (legacy != null)
                            for (int i = 0; i < written; i++)
                                interopDefaultValues[i].Value.Dispose();
                        GC.KeepAlive(defaultValuesObj);
                    }
                }
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
            }
        }

        [UnmanagedCallersOnly]
        internal static unsafe godot_bool SwapGCHandleForType(IntPtr oldGCHandlePtr, IntPtr* outNewGCHandlePtr,
            godot_bool createWeak)
        {
            try
            {
                var oldGCHandle = GCHandle.FromIntPtr(oldGCHandlePtr);

                object? target = oldGCHandle.Target;

                if (target == null)
                {
                    CustomGCHandle.Free(oldGCHandle);
                    *outNewGCHandlePtr = IntPtr.Zero;
                    return godot_bool.False; // Called after the managed side was collected, so nothing to do here
                }

                // Release the current weak handle and replace it with a strong handle.
                var newGCHandle = createWeak.ToBool()
                    ? CustomGCHandle.AllocWeak(target)
                    : CustomGCHandle.AllocStrong(target);

                CustomGCHandle.Free(oldGCHandle);
                *outNewGCHandlePtr = GCHandle.ToIntPtr(newGCHandle);
                return godot_bool.True;
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                *outNewGCHandlePtr = IntPtr.Zero;
                return godot_bool.False;
            }
        }
    }
}
