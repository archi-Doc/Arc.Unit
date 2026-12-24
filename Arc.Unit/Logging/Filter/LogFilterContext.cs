// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// The information about a log which is passed to <see cref="ILogFilter.Filter(LogFilterContext)"/>. The message is not included.
/// </summary>
public readonly struct LogFilterContext : IEquatable<LogFilterContext>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LogFilterContext"/> struct. <see cref="LogWriter"/> creates it, so applications need this constructor only to test a filter.
    /// </summary>
    /// <param name="logService">The log service which writes the log.</param>
    /// <param name="logSourceType">The log source.</param>
    /// <param name="logLevel">The level.</param>
    /// <param name="eventId">The event ID, or 0 if there is none.</param>
    /// <param name="originalWriter">The writer which is used if the filter does not change it.</param>
    public LogFilterContext(ILogService logService, Type logSourceType, LogLevel logLevel, long eventId, LogWriter originalWriter)
    {
        this.LogService = logService;
        this.LogSourceType = logSourceType;
        this.LogLevel = logLevel;
        this.EventId = eventId;
        this.OriginalWriter = originalWriter;
    }

    /// <summary>
    /// The log service, which is used to get another writer.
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
    /// The writer selected by the resolvers. Return it to write the log normally.
    /// </summary>
    public readonly LogWriter OriginalWriter;

    /// <inheritdoc/>
    public override bool Equals(object? obj)
        => obj is LogFilterContext other && this.Equals(other);

    /// <summary>
    /// Compares the source, the level, the event ID and the original writer.
    /// </summary>
    /// <param name="other">The context to compare with.</param>
    /// <returns><see langword="true"/> if the contexts are equal.</returns>
    public bool Equals(LogFilterContext other)
        => this.LogSourceType == other.LogSourceType &&
        this.LogLevel == other.LogLevel &&
        this.EventId == other.EventId &&
        this.OriginalWriter == other.OriginalWriter;

    /// <inheritdoc/>
    public override int GetHashCode()
        => HashCode.Combine(this.LogSourceType, this.LogLevel, this.EventId, this.OriginalWriter);
}
