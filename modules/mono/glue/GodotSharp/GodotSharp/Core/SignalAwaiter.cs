using System;
using System.Runtime.InteropServices;
using System.Threading;
using Godot.NativeInterop;

namespace Godot
{
    public class SignalAwaiter : IAwaiter<Variant[]>, IAwaitable<Variant[]>
    {
        private static readonly Action Completed = static () => { };
        private readonly bool _ignoreArguments;
        private Variant[] _result;
        private Action _continuation;

        public SignalAwaiter(GodotObject source, StringName signal, GodotObject target)
            : this(source, signal, target, true) { }

        internal SignalAwaiter(GodotObject source, StringName signal, GodotObject target, bool captureArguments)
        {
            _ignoreArguments = !captureArguments;
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(target);
            var sourcePtr = GodotObject.GetPtr(source);
            var targetPtr = GodotObject.GetPtr(target);
            // The native callable copies the name before returning and consumes the handle
            // on every native return path, including a failed connection.
            var signalSrc = (godot_string_name)(signal?.NativeValue ?? default);
            var awaiterGcHandle = CustomGCHandle.AllocStrong(this, target.GetType());
            Error result;
            try
            {
                result = NativeFuncs.godotsharp_internal_signal_awaiter_connect(sourcePtr, in signalSrc,
                    targetPtr, GCHandle.ToIntPtr(awaiterGcHandle));
            }
            catch
            {
                CustomGCHandle.Free(awaiterGcHandle);
                throw;
            }
            finally
            {
                GC.KeepAlive(signal);
                GC.KeepAlive(source);
                GC.KeepAlive(target);
            }
            if (result != Error.Ok)
                throw new InvalidOperationException($"Cannot await signal '{signal}': {result}.");
        }

        public bool IsCompleted => ReferenceEquals(Volatile.Read(ref _continuation), Completed);

        public void OnCompleted(Action continuation)
        {
            ArgumentNullException.ThrowIfNull(continuation);
            // Completion can race the compiler's IsCompleted / OnCompleted sequence.
            Action previous = Interlocked.CompareExchange(ref _continuation, continuation, null);
            if (ReferenceEquals(previous, Completed))
                continuation();
            else if (previous != null)
                throw new InvalidOperationException("A signal awaiter already has a continuation.");
        }

        public Variant[] GetResult() => _result;

        public IAwaiter<Variant[]> GetAwaiter() => this;

        [UnmanagedCallersOnly]
        internal static unsafe void SignalCallback(IntPtr awaiterGCHandlePtr, godot_variant** args, int argCount,
            godot_bool* outAwaiterIsNull)
        {
            try
            {
                var awaiter = (SignalAwaiter)GCHandle.FromIntPtr(awaiterGCHandlePtr).Target;

                if (awaiter == null)
                {
                    *outAwaiterIsNull = godot_bool.True;
                    return;
                }

                *outAwaiterIsNull = godot_bool.False;

                if (!awaiter._ignoreArguments && argCount > 0)
                {
                    Variant[] signalArgs = new Variant[argCount];

                    int initialized = 0;
                    try
                    {
                        for (; initialized < argCount; initialized++)
                            signalArgs[initialized] = Variant.CreateCopyingBorrowed(*args[initialized]);
                    }
                    catch
                    {
                        for (int i = 0; i < initialized; i++)
                            signalArgs[i].Dispose();
                        throw;
                    }

                    awaiter._result = signalArgs;
                }
                else
                {
                    awaiter._result = [];
                }

                var continuation = Interlocked.Exchange(ref awaiter._continuation, Completed);
                continuation?.Invoke();
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
                *outAwaiterIsNull = godot_bool.False;
            }
        }
    }
}
