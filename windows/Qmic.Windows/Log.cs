namespace Qmic;

/// <summary>set QMIC_DEBUG=1 to have the loop print what it decides.</summary>
static class Log
{
    static readonly bool Enabled = Environment.GetEnvironmentVariable("QMIC_DEBUG") != null;

    public static void Debug(string message)
    {
        if (Enabled) Console.Error.WriteLine("[qmic] " + message);
    }
}
