// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System;
using Arc.Threading;

namespace Arc.Unit;

/// <summary>
/// Writes logs to the console through <see cref="IConsoleService"/>. This is the default output of all the levels.
/// </summary>
/// <remarks>
/// Each log is written immediately on the calling thread. If <see cref="ConsoleLogOutputOptions.EnableBuffering"/> is enabled, a background worker writes the logs.
/// </remarks>
public class ConsoleLogOutput : BufferedLogOutput
{
    private readonly ConsoleLogOutputOptions options;
    private readonly ConsoleLogOutputWorker? worker;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleLogOutput"/> class. Do not change the options afterwards, because most of them are read only here.
    /// </summary>
    /// <param name="root">The execution root, to which the background worker belongs.</param>
    /// <param name="logUnit">The log unit, which flushes this output.</param>
    /// <param name="options">The options.</param>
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
