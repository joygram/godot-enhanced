using System;
using Godot.NativeInterop;

namespace Godot
{
    /// <summary>
    /// Transfers node data on the main thread, in input order. Cache IDs from
    /// GetInstanceId() and reuse buffers. Global operations require nodes in the tree.
    /// A stale, inaccessible or wrong-type ID stops processing at its index and
    /// throws InvalidOperationException. Completed entries are not rolled back.
    /// Keep buffers disjoint and unchanged by callbacks throughout the call.
    /// </summary>
    public static unsafe class NodeTransformBatch
    {
        private static void Check(int processed, int count)
        {
            if (processed == count) return;
            if (processed == -1) throw new InvalidOperationException("Node batches require the main thread.");
            if (processed == -3) throw new InvalidOperationException("Invalid node property binding or element size.");
            if (processed == -2) throw new PlatformNotSupportedException("3D is disabled in this engine.");
            throw new InvalidOperationException($"Node batch stopped at index {processed}. Check the ID, type, tree and thread group.");
        }

        internal static void Read<T>(IntPtr method, ReadOnlySpan<ulong> ids, Span<T> values) where T : unmanaged
        {
            if (values.Length < ids.Length) throw new ArgumentException("Buffer too short.", nameof(values));
            if (ids.IsEmpty) return;
            ExceptionUtils.ThrowIfMethodUnavailable(method);
            fixed (ulong* id = ids)
            fixed (T* data = values)
                Check(NativeFuncs.godotsharp_node_property_batch(method, id, data, ids.Length, sizeof(T), godot_bool.False), ids.Length);
        }

        internal static void Write<T>(IntPtr method, ReadOnlySpan<ulong> ids, ReadOnlySpan<T> values) where T : unmanaged
        {
            if (values.Length < ids.Length) throw new ArgumentException("Buffer too short.", nameof(values));
            if (ids.IsEmpty) return;
            ExceptionUtils.ThrowIfMethodUnavailable(method);
            fixed (ulong* id = ids)
            fixed (T* data = values)
                Check(NativeFuncs.godotsharp_node_property_batch(method, id, data, ids.Length, sizeof(T), godot_bool.True), ids.Length);
        }

        /// <summary>Read 2D positions with one native call. The first ids.Length elements are used.</summary>
        public static void GetPositions(ReadOnlySpan<ulong> ids, Span<Vector2> values, bool global = false)
        {
            if (values.Length < ids.Length) throw new ArgumentException("Buffer too short.", nameof(values));
            if (ids.IsEmpty) return;
            fixed (ulong* id = ids)
            fixed (Vector2* data = values)
                Check(NativeFuncs.godotsharp_node2d_positions(id, data, ids.Length, godot_bool.False, global.ToGodotBool()), ids.Length);
        }

        /// <summary>Write 2D positions with one native call. The first ids.Length elements are used.</summary>
        public static void SetPositions(ReadOnlySpan<ulong> ids, ReadOnlySpan<Vector2> values, bool global = false)
        {
            if (values.Length < ids.Length) throw new ArgumentException("Buffer too short.", nameof(values));
            if (ids.IsEmpty) return;
            fixed (ulong* id = ids)
            fixed (Vector2* data = values)
                Check(NativeFuncs.godotsharp_node2d_positions(id, data, ids.Length, godot_bool.True, global.ToGodotBool()), ids.Length);
        }

        /// <summary>Read 2D transforms with one native call. The first ids.Length elements are used.</summary>
        public static void GetTransforms(ReadOnlySpan<ulong> ids, Span<Transform2D> values, bool global = false)
        {
            if (values.Length < ids.Length) throw new ArgumentException("Buffer too short.", nameof(values));
            if (ids.IsEmpty) return;
            fixed (ulong* id = ids)
            fixed (Transform2D* data = values)
                Check(NativeFuncs.godotsharp_node2d_transforms(id, data, ids.Length, godot_bool.False, global.ToGodotBool()), ids.Length);
        }

        /// <summary>Write 2D transforms with one native call. The first ids.Length elements are used.</summary>
        public static void SetTransforms(ReadOnlySpan<ulong> ids, ReadOnlySpan<Transform2D> values, bool global = false)
        {
            if (values.Length < ids.Length) throw new ArgumentException("Buffer too short.", nameof(values));
            if (ids.IsEmpty) return;
            fixed (ulong* id = ids)
            fixed (Transform2D* data = values)
                Check(NativeFuncs.godotsharp_node2d_transforms(id, data, ids.Length, godot_bool.True, global.ToGodotBool()), ids.Length);
        }

        /// <summary>Read 3D positions with one native call. The first ids.Length elements are used.</summary>
        public static void GetPositions(ReadOnlySpan<ulong> ids, Span<Vector3> values, bool global = false)
        {
            if (values.Length < ids.Length) throw new ArgumentException("Buffer too short.", nameof(values));
            if (ids.IsEmpty) return;
            fixed (ulong* id = ids)
            fixed (Vector3* data = values)
                Check(NativeFuncs.godotsharp_node3d_positions(id, data, ids.Length, godot_bool.False, global.ToGodotBool()), ids.Length);
        }

        /// <summary>Write 3D positions with one native call. The first ids.Length elements are used.</summary>
        public static void SetPositions(ReadOnlySpan<ulong> ids, ReadOnlySpan<Vector3> values, bool global = false)
        {
            if (values.Length < ids.Length) throw new ArgumentException("Buffer too short.", nameof(values));
            if (ids.IsEmpty) return;
            fixed (ulong* id = ids)
            fixed (Vector3* data = values)
                Check(NativeFuncs.godotsharp_node3d_positions(id, data, ids.Length, godot_bool.True, global.ToGodotBool()), ids.Length);
        }

        /// <summary>Read 3D transforms with one native call. The first ids.Length elements are used.</summary>
        public static void GetTransforms(ReadOnlySpan<ulong> ids, Span<Transform3D> values, bool global = false)
        {
            if (values.Length < ids.Length) throw new ArgumentException("Buffer too short.", nameof(values));
            if (ids.IsEmpty) return;
            fixed (ulong* id = ids)
            fixed (Transform3D* data = values)
                Check(NativeFuncs.godotsharp_node3d_transforms(id, data, ids.Length, godot_bool.False, global.ToGodotBool()), ids.Length);
        }

        /// <summary>Write 3D transforms with one native call. The first ids.Length elements are used.</summary>
        public static void SetTransforms(ReadOnlySpan<ulong> ids, ReadOnlySpan<Transform3D> values, bool global = false)
        {
            if (values.Length < ids.Length) throw new ArgumentException("Buffer too short.", nameof(values));
            if (ids.IsEmpty) return;
            fixed (ulong* id = ids)
            fixed (Transform3D* data = values)
                Check(NativeFuncs.godotsharp_node3d_transforms(id, data, ids.Length, godot_bool.True, global.ToGodotBool()), ids.Length);
        }
    }
}
