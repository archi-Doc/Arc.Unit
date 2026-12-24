// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// A log which is passed to <see cref="ILogOutput.Output(LogEvent)"/>.
/// </summary>
/// <remarks>
/// Use <see cref="SimpleLogFormatter"/> to convert it into text.
/// </remarks>
public readonly struct LogEvent : IEquatable<LogEvent>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LogEvent"/> struct with the current time. <see cref="LogWriter"/> creates the logs, so applications do not usually need this constructor.
    /// </summary>
    /// <param name="logService">The log service which writes the log.</param>
    /// <param name="logSourceType">The log source.</param>
    /// <param name="logLevel">The level.</param>
    /// <param name="eventId">The event ID, or 0 if there is none.</param>
    /// <param name="message">The message.</param>
    public LogEvent(ILogService logService, Type logSourceType, LogLevel logLevel, long eventId, string message)
    {
        this.LogService = logService;
        this.LogSourceType = logSourceType;
        this.LogLevel = logLevel;
        this.EventId = eventId;
        this.Message = message;
        this.Timestamp = DateTimeOffset.UtcNow.AddTicks(LogUnit.OffsetTicks);
    }

    /// <summary>
    /// The log service which wrote the log. It provides <see cref="ILogService.ConsoleService"/>.
    /// </summary>
    public readonly ILogService LogService;

    /// <summary>
    /// The log source.
    /// </summary>
    public readonly Type LogSourceType;

    /// <summary>
    /// The level.
    /// </summary>
    public readonly LogLevel LogLevel;

    /// <summary>
    /// The event ID, or 0 if it was not specified.
    /// </summary>
    public readonly long EventId;

    /// <summary>
    /// The message.
    /// </summary>
    public readonly string Message;

    /// <summary>
    /// The UTC time at which the log was written, including the offset set by <see cref="LogUnit.SetTimestampOffset(TimeSpan)"/>.
    /// </summary>
    public readonly DateTimeOffset Timestamp;

    /// <inheritdoc/>
    public override bool Equals(object? obj)
        => obj is LogEvent other && this.Equals(other);

    /// <summary>
    /// Compares the source, the level, the event ID and the message. The time is ignored.
    /// </summary>
    /// <param name="other">The log to compare with.</param>
    /// <returns><see langword="true"/> if the logs are equal.</returns>
    public bool Equals(LogEvent other)
        => this.LogSourceType == other.LogSourceType &&
        this.LogLevel == other.LogLevel &&
        this.EventId == other.EventId &&
        this.Message == other.Message;

    /// <inheritdoc/>
    public override int GetHashCode()
        => HashCode.Combine(this.LogSourceType, this.LogLevel, this.EventId, this.Message);
}
