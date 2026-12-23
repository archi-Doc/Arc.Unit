// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Arc.Threading;

namespace Arc.Unit;

/// <summary>
/// <see cref="ILogOutput"/> which writes logs to the console via <see cref="IConsoleService"/>.<br/>
/// Logs are written immediately, or buffered and written by a background worker when <see cref="ConsoleLogOutputOptions.EnableBuffering"/> is set.
/// </summary>
public class ConsoleLogOutput : BufferedLogOutput
{
#pragma warning disable SA1310 // Field names should not contain underscore
    private const int STD_OUTPUT_HANDLE = -11;
    private const uint ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004;
    private const uint DISABLE_NEWLINE_AUTO_RETURN = 0x0008;
#pragma warning restore SA1310 // Field names should not contain underscore

    private readonly ConsoleLogOutputOptions options;
    private readonly ConsoleLogOutputWorker? worker;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleLogOutput"/> class.
    /// </summary>
    /// <param name="root"><see cref="ExecutionRoot"/> which owns the background worker.</param>
    /// <param name="logUnit"><see cref="LogUnit"/>.</param>
    /// <param name="options"><see cref="ConsoleLogOutputOptions"/>.</param>
    public ConsoleLogOutput(ExecutionRoot root, LogUnit logUnit, ConsoleLogOutputOptions options)
        : base(logUnit)
    {
        // Console
        EnableVirtualTerminalProcessing();

        this.Formatter = new(options.FormatterOptions);
        this.options = options;
        if (options.EnableBuffering)
        {
            this.worker = new(root, this);
            if (logUnit.IsTerminated)
            {// LogUnit.FlushAndTerminateAsync() did not find this worker, and nothing else terminates it.
                _ = this.worker.FlushAsync(true);
            }
        }
    }

    /// <inheritdoc/>
    public override void Output(LogEvent logEvent)
    {
        var worker = this.worker;
        if (worker is null)
        {
            // Console output might cause unexpected exceptions after the console window is closed (IConsoleService handles them).
            this.Formatter.FormatAndWriteLine(logEvent.LogService.ConsoleService, in logEvent);
            return;
        }

        worker.Add(in logEvent, this.options.MaxQueueLength);
    }

    /// <inheritdoc/>
    public override Task<int> FlushAsync(bool terminate) => this.worker?.FlushAsync(terminate) ?? Task.FromResult(0);

    internal SimpleLogFormatter Formatter { get; init; }

    [SupportedOSPlatform("windows")]
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int nStdHandle);

    [SupportedOSPlatform("windows")]
    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

    [SupportedOSPlatform("windows")]
    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

    /// <summary>
    /// Enables the escape sequences of the Windows console (other platforms support them by default).
    /// </summary>
    private static void EnableVirtualTerminalProcessing()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            var iStdOut = GetStdHandle(STD_OUTPUT_HANDLE);
            if (GetConsoleMode(iStdOut, out uint outConsoleMode))
            {
                outConsoleMode |= ENABLE_VIRTUAL_TERMINAL_PROCESSING | DISABLE_NEWLINE_AUTO_RETURN;
                SetConsoleMode(iStdOut, outConsoleMode);
            }
        }
        catch
        {
        }
    }
}
