// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using Microsoft.Extensions.DependencyInjection;

namespace Arc.Unit;

/// <summary>
/// The default <see cref="ILogService"/> implementation (registered as a scoped service).
/// </summary>
internal sealed class LogService : ILogService
{
    private readonly IServiceProvider serviceProvider;
    private readonly IConsoleService consoleService;

    public LogUnit LogUnit { get; }

    public IConsoleService ConsoleService => this.consoleService;

    public LogService(LogUnit logUnit, IServiceProvider serviceProvider, IConsoleService consoleService)
    {
        this.LogUnit = logUnit;
        this.serviceProvider = serviceProvider;
        this.consoleService = consoleService;
    }

    public ILogger<TLogSource> GetLogger<TLogSource>()
       => this.serviceProvider.GetRequiredService<ILogger<TLogSource>>();

    public ILogger GetLogger(Type logSourceType)
    {
        ArgumentNullException.ThrowIfNull(logSourceType);
        return new LoggerFactory(this, this.LogUnit.GetBrokerTable(logSourceType));
    }

    public LogWriter? GetWriter<TLogSource>(LogLevel logLevel = LogLevel.Information)
    {
        var broker = this.LogUnit.GetBrokerTable(typeof(TLogSource)).GetBroker(logLevel);
        if (broker is null)
        {
            return default;
        }

        return new(this, broker);
    }
}
