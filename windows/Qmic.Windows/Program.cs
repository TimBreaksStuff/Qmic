using System.Runtime.InteropServices;
using Qmic.Audio;
using Qmic.UI;

namespace Qmic;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--devices")) return DumpDevices();
        var loginItem = Array.IndexOf(args, "--login-item");
        if (loginItem >= 0) return LoginItemCommand(loginItem + 1 < args.Length ? args[loginItem + 1] : "status");

        // One instance only: two enforcement loops would fight each other.
        using var mutex = new Mutex(true, @"Local\QmicSingleInstance", out var first);
        if (!first) return 0;

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
        return 0;
    }

    static int DumpDevices()
    {
        AttachConsole(-1);
        foreach (var device in Hal.Devices())
            Console.WriteLine($"{device.Name}  [{(device.Direction == Direction.Output ? "out" : "in")}]  {device.Id}");
        Console.WriteLine("---");
        Console.WriteLine($"default output: {Hal.DefaultId(Direction.Output) ?? "none"}");
        Console.WriteLine($"default input:  {Hal.DefaultId(Direction.Input) ?? "none"}");
        return 0;
    }

    static int LoginItemCommand(string action)
    {
        AttachConsole(-1);
        switch (action)
        {
            case "enable": LoginItem.SetEnabled(true); break;
            case "disable": LoginItem.SetEnabled(false); break;
            case "status": break;
            default: Console.WriteLine($"unknown action: {action}"); return 2;
        }
        Console.WriteLine($"launch at login: {(LoginItem.Enabled ? "enabled" : "not registered")}");
        return 0;
    }

    /// A WinExe has no console of its own; borrow the calling one so --devices
    /// prints where it was typed.
    [DllImport("kernel32.dll")] static extern bool AttachConsole(int processId);
}
