using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot.NativeInterop;

namespace Godot
{
    public static partial class GD
    {
        /// <summary>
        /// How often each exception was reported since the start, by exception type, method and position.
        /// Only the first occurrence is printed. The rest only raises this count.
        /// </summary>
        public static System.Collections.Generic.IReadOnlyDictionary<string, int> ExceptionCounts => ExceptionUtils.ExceptionCounts;

        /// <summary>
        /// Reports a caught exception like the engine does for exceptions that leave a script method.
        /// </summary>
        /// <param name="exception">The caught exception.</param>
        public static void ReportException(Exception exception) => ExceptionUtils.LogException(exception);

        [UnmanagedCallersOnly]
        internal static void OnCoreApiAssemblyLoaded(godot_bool isDebug)
        {
            try
            {
                Dispatcher.InitializeDefaultGodotTaskScheduler();

                if (isDebug.ToBool())
                {
                    DebuggingUtils.InstallTraceListener();
                }

                AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                {
                    // Exception.ToString() includes the inner exception
                    ExceptionUtils.LogUnhandledException((Exception)e.ExceptionObject);
                };

                // Tasks that failed without anyone awaiting them
                TaskScheduler.UnobservedTaskException += (_, e) =>
                {
                    ExceptionUtils.LogException(e.Exception);
                    e.SetObserved();
                };
            }
            catch (Exception e)
            {
                ExceptionUtils.LogException(e);
            }
        }
    }
}
