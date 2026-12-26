using System;
using System.Runtime.InteropServices;
using Godot.Bridge;

// ReSharper disable InconsistentNaming

namespace Godot.NativeInterop
{
    internal static class InteropUtils
    {
        public static GodotObject UnmanagedGetManaged(IntPtr unmanaged)
        {
            // The native pointer may be null
            if (unmanaged == IntPtr.Zero)
                return null;

            // Resolve script and engine bindings in one native call. Only a collected
            // engine wrapper may be recreated, never a released script instance.
            IntPtr gcHandlePtr = NativeFuncs.godotsharp_internal_unmanaged_get_managed(
                unmanaged, out godot_bool hasCsScriptInstance);
            var target = gcHandlePtr != IntPtr.Zero ? (GodotObject)GCHandle.FromIntPtr(gcHandlePtr).Target : null;
            if (target != null || hasCsScriptInstance.ToBool())
                return target;

            // If the native instance binding GC handle target was collected, create a new one

            gcHandlePtr = NativeFuncs.godotsharp_internal_unmanaged_instance_binding_create_managed(
                unmanaged, gcHandlePtr);

            return gcHandlePtr != IntPtr.Zero ? (GodotObject)GCHandle.FromIntPtr(gcHandlePtr).Target : null;
        }

        public static void TieManagedToUnmanaged(GodotObject managed, IntPtr unmanaged,
            StringName nativeName, bool refCounted, Type type, Type nativeType)
        {
            var gcHandle = refCounted ?
                CustomGCHandle.AllocWeak(managed) :
                CustomGCHandle.AllocStrong(managed, type);

            godot_ref script = default;
            try
            {
                if (type == nativeType)
                {
                    var nativeNameSelf = (godot_string_name)nativeName.NativeValue;
                    NativeFuncs.godotsharp_internal_tie_native_managed_to_unmanaged(
                        GCHandle.ToIntPtr(gcHandle), unmanaged, nativeNameSelf, refCounted.ToGodotBool());
                    GC.KeepAlive(nativeName);
                }
                else
                {
                    unsafe
                    {
                        ScriptManagerBridge.GetOrLoadOrCreateScriptForType(type, &script);
                        // On successful transfer the native bridge consumes both resources.
                        NativeFuncs.godotsharp_internal_tie_user_managed_to_unmanaged(
                            GCHandle.ToIntPtr(gcHandle), unmanaged, &script, refCounted.ToGodotBool());
                    }
                }
            }
            catch
            {
                CustomGCHandle.Free(gcHandle);
                script.Dispose();
                throw;
            }
        }

        public static void TieManagedToUnmanagedWithPreSetup(GodotObject managed, IntPtr unmanaged,
            Type type, Type nativeType)
        {
            if (type == nativeType)
                return;

            var strongGCHandle = CustomGCHandle.AllocStrong(managed, type);
            try
            {
                NativeFuncs.godotsharp_internal_tie_managed_to_unmanaged_with_pre_setup(
                    GCHandle.ToIntPtr(strongGCHandle), unmanaged);
            }
            catch
            {
                CustomGCHandle.Free(strongGCHandle);
                throw;
            }
        }

        public static GodotObject EngineGetSingleton(string name)
        {
            using godot_string src = Marshaling.ConvertStringToNative(name);
            return UnmanagedGetManaged(NativeFuncs.godotsharp_engine_get_singleton(src));
        }
    }
}
