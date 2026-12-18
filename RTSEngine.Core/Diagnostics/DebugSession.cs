namespace RTSEngine.Core.Diagnostics;

public static class DebugSession
{
    private static Logger _log = new();

    // Fail-once guard - the first Log access before
    // Initialize writes one line to Console (Core cannot reference
    // UnityEngine.Debug), then goes quiet. Gives IsInitialized a reader.
    internal static bool UninitializedWarningEmitted;

    public static Logger Log
    {
        get
        {
            if (!IsInitialized && !UninitializedWarningEmitted)
            {
                UninitializedWarningEmitted = true;
                Console.WriteLine(
                    "[RTSEngine] DebugSession.Log used before Initialize - "
                    + "logging is a no-op until a Logger with sinks is installed.");
            }

            return _log;
        }
    }

    public static bool IsInitialized { get; private set; }

    public static void Initialize(Logger logger)
    {
        _log = logger;
        IsInitialized = true;
    }
}
