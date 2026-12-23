// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System;
using Arc.Threading;

namespace Arc.Unit;

/// <summary>
/// <see cref="ILogOutput"/> which writes logs to the console via <see cref="IConsoleService"/>.<br/>
/// Logs are written immediately, or buffered and written by a background worker when <see cref="ConsoleLogOutputOptions.EnableBuffering"/> is set.
/// </summary>
public class ConsoleLogOutput : BufferedLogOutput
{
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
        VirtualTerminal.Enable();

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
}
