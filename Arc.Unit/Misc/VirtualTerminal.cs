// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Arc.Unit;

/// <summary>
/// Controls the virtual terminal mode of the Windows console.
/// </summary>
internal static class VirtualTerminal
{
    private const int StandardOutputHandle = -11; // STD_OUTPUT_HANDLE
    private const uint EnableVirtualTerminalProcessing = 0x0004; // ENABLE_VIRTUAL_TERMINAL_PROCESSING (DISABLE_NEWLINE_AUTO_RETURN is not set, since it prevents '\n' from returning the cursor to the first column.)

    /// <summary>
    /// Enables the escape sequences of the Windows console (other platforms support them by default).<br/>
    /// Nothing is changed if the standard output is not a console.
    /// </summary>
    internal static void Enable()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var handle = GetStdHandle(StandardOutputHandle);
        if (GetConsoleMode(handle, out var mode))
        {
            SetConsoleMode(handle, mode | EnableVirtualTerminalProcessing);
        }
    }

    [SupportedOSPlatform("windows")]
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetStdHandle(int nStdHandle);

    [SupportedOSPlatform("windows")]
    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

    [SupportedOSPlatform("windows")]
    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);
}
