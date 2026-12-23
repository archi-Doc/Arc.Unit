// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// The default <see cref="ILogger{TLogSource}"/> implementation, which obtains writers from the <see cref="LogBrokerTable"/> of the source type.
/// </summary>
/// <remarks>If the application replaces <see cref="ILogService"/>, <see cref="GetWriter(LogLevel)"/> delegates to it.</remarks>
/// <typeparam name="TLogSource">The log source type.</typeparam>
internal sealed class LoggerFactory<TLogSource> : ILogger<TLogSource>
{
    public LoggerFactory(ILogService logService)
    {
        this.logService = logService;
        this.brokerTable = (logService as LogService)?.LogUnit.GetBrokerTable(typeof(TLogSource));
    }

    public LogWriter? GetWriter(LogLevel logLevel = LogLevel.Information)
    {
        if (this.brokerTable is null)
        {
            return this.logService.GetWriter<TLogSource>(logLevel);
        }

        var broker = this.brokerTable.GetBroker(logLevel);
        if (broker is null)
        {
            return default;
        }

        return new(this.logService, broker);
    }

    private readonly ILogService logService;
    private readonly LogBrokerTable? brokerTable;
}

/// <summary>
/// The non-generic <see cref="ILogger"/> implementation bound to a log source <see cref="Type"/> which is known only at runtime.
/// </summary>
/// <remarks>
/// This is used by <see cref="ILogService.GetLogger(Type)"/>, so that the logger can be created
/// without constructing a generic type at runtime (which is not supported by Native AOT).
/// </remarks>
internal sealed class LoggerFactory : ILogger
{
    public LoggerFactory(ILogService logService, LogBrokerTable brokerTable)
    {
        this.logService = logService;
        this.brokerTable = brokerTable;
    }

    public LogWriter? GetWriter(LogLevel logLevel = LogLevel.Information)
    {
        var broker = this.brokerTable.GetBroker(logLevel);
        if (broker is null)
        {
            return default;
        }

        return new(this.logService, broker);
    }

    private readonly ILogService logService;
    private readonly LogBrokerTable brokerTable;
}
