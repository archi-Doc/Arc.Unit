// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Writes logs of a specific source and level. Get it from <see cref="ILogger.GetWriter(LogLevel)"/>.
/// </summary>
/// <remarks>
/// The writer is immutable and thread-safe, and can be kept to write several logs. A default instance discards the logs.
/// </remarks>
public readonly record struct LogWriter
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LogWriter"/> struct.
    /// </summary>
    /// <param name="logService">The logging service that owns this writer context.</param>
    /// <param name="logBroker">The broker that defines source type, level, filtering, and output behavior.</param>
    internal LogWriter(ILogService logService, LogBroker logBroker)
    {
        this.logService = logService;
        this.logBroker = logBroker;
    }

    /// <summary>
    /// Writes a log.
    /// </summary>
    /// <param name="message">The message. Use an interpolated string to include values, and <c>exception.ToString()</c> to include an exception.</param>
    /// <param name="eventId">A number which identifies the type of the event. It is written in hexadecimal by default (e.g. <c>(001A)</c>), and omitted if it is 0.</param>
    /// <remarks>
    /// If a filter is set, it can discard the log or change the output and the level.<br/>
    /// An exception thrown by the filter or the output is passed to the caller. The built-in outputs do not throw if the console or the file is not available.
    /// </remarks>
    public void Write(string message, long eventId = default)
    {
        var broker = this.logBroker;
        if (broker is null)
        {
            return;
        }

        if (broker.FilterDelegate is { } filterDelegate)
        {// Filter -> Log
            if (filterDelegate(new(this.logService, broker.LogSourceType, broker.LogLevel, eventId, this)) is LogWriter loggerInstance &&
                loggerInstance.logBroker is { } filteredBroker)
            {// A default LogWriter (no broker) is treated as 'no log'.
                filteredBroker.LogDelegate(new(this.logService, broker.LogSourceType, filteredBroker.LogLevel, eventId, message));
            }
        }
        else
        {// Log
            broker.LogDelegate(new(this.logService, broker.LogSourceType, broker.LogLevel, eventId, message));
        }
    }

    private readonly ILogService logService;
    private readonly LogBroker logBroker;

    /// <summary>
    /// Gets the type of the output (e.g. <see cref="ConsoleLogOutput"/>). It is <see cref="EmptyLogOutput"/> for a default instance.
    /// </summary>
    /// <remarks>
    /// It can be a class derived from the selected type (e.g. for <see cref="FileLogOutput{TOptions}"/>), so compare it with <c>IsAssignableTo()</c>, not with <c>==</c>.
    /// </remarks>
    public Type OutputType => this.logBroker?.OutputType ?? typeof(EmptyLogOutput);
}
