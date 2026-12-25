using System;

namespace Godot
{
    /// <summary>
    /// Represents a signal defined in an object.
    /// </summary>
    public readonly struct Signal : IAwaitable<Variant[]>
    {
        private readonly GodotObject _owner;
        private readonly StringName _signalName;

        /// <summary>
        /// Object that contains the signal.
        /// </summary>
        public GodotObject Owner => _owner;

        /// <summary>
        /// Name of the signal.
        /// </summary>
        public StringName Name => _signalName;

        /// <summary>
        /// Creates a new <see cref="Signal"/> with the name <paramref name="name"/>
        /// in the specified <paramref name="owner"/>.
        /// </summary>
        /// <param name="owner">Object that contains the signal.</param>
        /// <param name="name">Name of the signal.</param>
        public Signal(GodotObject owner, StringName name)
        {
            _owner = owner;
            _signalName = name;
        }

        /// <summary>Whether this is an empty signal.</summary>
        public bool IsNull => _owner == null && (_signalName == null || _signalName.IsEmpty);

        /// <summary>Returns the live owner ID, or zero when unavailable.</summary>
        public ulong GetObjectId() => GodotObject.IsInstanceValid(_owner) ? _owner.GetInstanceId() : 0;

        /// <summary>Connects through the engine signal dispatcher.</summary>
        public Error Connect(Callable callable, GodotObject.ConnectFlags flags = 0) =>
            GodotObject.IsInstanceValid(_owner) ? _owner.Connect(_signalName, callable, (uint)flags) : Error.Unconfigured;

        /// <summary>Removes a connection from the live owner.</summary>
        public void Disconnect(Callable callable)
        {
            if (GodotObject.IsInstanceValid(_owner))
                _owner.Disconnect(_signalName, callable);
        }

        /// <summary>Checks for the specified connection.</summary>
        public bool IsConnected(Callable callable) =>
            GodotObject.IsInstanceValid(_owner) && _owner.IsConnected(_signalName, callable);

        /// <summary>Checks for any listeners without building a connection list.</summary>
        public bool HasConnections() =>
            GodotObject.IsInstanceValid(_owner) && _owner.HasConnections(_signalName);

        /// <summary>Returns a snapshot of the native connections.</summary>
        public Collections.Array<Collections.Dictionary> GetConnections() =>
            GodotObject.IsInstanceValid(_owner) ? _owner.GetSignalConnectionList(_signalName) : new();

        /// <summary>Emits via the native span overload.</summary>
        public Error Emit(params ReadOnlySpan<Variant> args) =>
            GodotObject.IsInstanceValid(_owner) ? _owner.EmitSignal(_signalName, args) : Error.InvalidData;

        public IAwaiter<Variant[]> GetAwaiter()
        {
            return new SignalAwaiter(_owner, _signalName, _owner);
        }
    }
}
