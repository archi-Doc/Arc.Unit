// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Collections.Concurrent;
using Arc.Threading;
using Microsoft.Extensions.DependencyInjection;

namespace Arc.Unit;

/// <summary>
/// Manages the log outputs. Resolve it to flush the logs, in particular to call <see cref="FlushAndTerminateAsync()"/> before the application exits.
/// </summary>
/// <remarks>
/// It is registered as a singleton. Use <see cref="ILogger{TLogSource}"/> to write logs, and <see cref="IUnitConfigurationContext.AddLogOutputResolver(LogOutputResolver)"/> to select the outputs.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// // using Arc.Threading; using Microsoft.Extensions.DependencyInjection;
/// var context = product.Context;
/// context.ExecutionRoot.RequestTermination();
/// await context.ServiceProvider.GetRequiredService<LogUnit>().FlushAndTerminateAsync();
/// await context.ExecutionRoot.WaitForTerminationAsync(TerminationOptions.IncludeIndependent);
/// ]]>
/// </code>
/// </example>
public class LogUnit
{
    /// <summary>
    /// Indicates that the log workers are not terminated by <c>ExecutionRoot.RequestTermination()</c>, so that logs can be written during the termination.
    /// </summary>
    public const bool IsWorkerGroupIndependent = true;

    /// <summary>
    /// The name of the execution group of the log workers, which is a child of <c>ExecutionRoot.IndependentGroup</c>.
    /// </summary>
    public const string WorkerGroupName = "Logger";

    /// <summary>
    /// Gets the global log timestamp offset in ticks.
    /// </summary>
    internal static long OffsetTicks
    {// Usually set by another thread, and a 64-bit value must not be torn on a 32-bit platform.
        get => Volatile.Read(ref field);
        private set => Volatile.Write(ref field, value);
    }

    /// <summary>
    /// Sets the offset which is added to the time of new logs (e.g. to follow the clock of a server). It affects the whole process.
    /// </summary>
    /// <param name="offset">The offset from the system clock.</param>
    public static void SetTimestampOffset(TimeSpan offset)
    {
        OffsetTicks = offset.Ticks;
    }

    /// <summary>
    /// Registers the logging services, the built-in outputs and the default resolver, which writes all the levels to <see cref="ConsoleLogOutput"/>.
    /// </summary>
    /// <param name="context">The configuration context.</param>
    /// <remarks>
    /// <see cref="UnitBuilder"/> calls this method before the configuration delegates, so applications do not call it.
    /// </remarks>
    public static void Configure(IUnitConfigurationContext context)
    {
        // Main
        context.AddSingleton<LogUnit>();
        context.AddScoped<ILogService, LogService>();

        // ILogger
        context.Services.Add(ServiceDescriptor.Scoped(typeof(ILogger), typeof(LoggerFactory<DefaultLogSource>)));
        context.Services.Add(ServiceDescriptor.Scoped(typeof(ILogger<>), typeof(LoggerFactory<>)));

        // Empty log output
        context.TryAddSingleton<EmptyLogOutput>();

        // Memory log output
        context.TryAddSingleton<MemoryLogOutput>();
        context.TryAddSingleton<MemoryLogOutputOptions>();

        // Console log output
        context.TryAddSingleton<ConsoleLogOutput>();
        context.TryAddSingleton<ConsoleLogOutputOptions>();

        // File log output
        context.Services.Add(ServiceDescriptor.Singleton(typeof(FileLogOutput<>), typeof(FileLogOutputFactory<>)));
        context.TryAddSingleton<FileLogOutputOptions>();

        // Console and file log output
        context.TryAddSingleton<ConsoleAndFileLogOutput>();

        // Default resolver
        context.AddLogOutputResolver(x =>
        {
            x.SetOutput<ConsoleLogOutput>();
        });
    }

    #region FieldAndProperty

    private readonly IServiceProvider serviceProvider;
    private readonly LogOutputResolver[] logOutputResolvers;
    private readonly ConcurrentDictionary<Type, LogBrokerTable> brokerTables = new();
    private readonly Lock flushTargetsLock = new();
    private BufferedLogOutput[] flushTargets = [];
    private bool isTerminated;

    #endregion

    /// <summary>
    /// Initializes a new instance of the <see cref="LogUnit"/> class. The DI container creates the instance, so applications do not call this constructor.
    /// </summary>
    /// <param name="unitContext">The context of the unit.</param>
    public LogUnit(UnitContext unitContext)
    {
        this.serviceProvider = unitContext.ServiceProvider;
        this.logOutputResolvers = unitContext.LogOutputResolvers;
    }

    /// <summary>
    /// Gets the <see cref="ILogService"/> of the root service provider.
    /// </summary>
    public ILogService RootLogService => field ??= this.serviceProvider.GetRequiredService<ILogService>();

    /// <summary>
    /// Gets a value indicating whether <see cref="FlushAndTerminateAsync()"/> was called.<br/>
    /// An output must check this after creating its worker, and terminate the worker by itself if it was too late to be flushed.
    /// </summary>
    internal bool IsTerminated
    {
        get
        {
            lock (this.flushTargetsLock)
            {// If this returns false, the terminating flush starts later and finds the worker.
                return this.isTerminated;
            }
        }
    }

    /// <summary>
    /// Registers an output which is flushed by this class. The constructor of <see cref="BufferedLogOutput"/> calls this method, so other code does not need to.
    /// </summary>
    /// <param name="logOutput">The output to register.</param>
    /// <returns><see langword="true"/> if the output was registered; <see langword="false"/> if it had already been registered.</returns>
    public bool RegisterFlushTarget(BufferedLogOutput logOutput)
    {
        ArgumentNullException.ThrowIfNull(logOutput);
        lock (this.flushTargetsLock)
        {
            foreach (var target in this.flushTargets)
            {
                if (ReferenceEquals(target, logOutput))
                {
                    return false;
                }
            }

            this.flushTargets = [.. this.flushTargets, logOutput];
            return true;
        }
    }

    /// <summary>
    /// Writes the buffered logs of all the outputs now, instead of waiting for the background workers.
    /// </summary>
    /// <returns>A task which completes when the logs have been written. If an output fails, the other outputs are still flushed, and then the task fails.</returns>
    /// <remarks>
    /// Each output writes up to 1,000 logs to the console, or 10,000 logs to a file. More logs can remain only if the queue length has been increased.<br/>
    /// If a file cannot be written, the task does not fail, and the logs are kept for the next flush.
    /// </remarks>
    public Task FlushAsync() => this.FlushTargets(false, false);

    /// <summary>
    /// Writes the buffered logs of <see cref="ConsoleLogOutput"/> now, for example before other text is written to the console. It is needed only if <see cref="ConsoleLogOutputOptions.EnableBuffering"/> is enabled.
    /// </summary>
    /// <returns>A task which completes when the logs have been written.</returns>
    public Task FlushConsoleAsync() => this.FlushTargets(false, true);

    /// <summary>
    /// Writes all the buffered logs, and terminates the background workers. Call this once at the end of the application, after the last log.
    /// </summary>
    /// <returns>A task which completes when the logs have been written. If an output fails, the other outputs are still flushed, and then the task fails.</returns>
    /// <remarks>
    /// Without this call, the last logs can be lost, and <c>ExecutionRoot.WaitForTerminationAsync(TerminationOptions.IncludeIndependent)</c> never completes if a worker exists.<br/>
    /// Logs which are written to a buffered output afterwards are discarded.
    /// </remarks>
    public Task FlushAndTerminateAsync() => this.FlushTargets(true, false);

    internal static ExecutionGroup GetGroup(ExecutionRoot root)
        => root.IndependentGroup.GetOrAddGroup(IsWorkerGroupIndependent, WorkerGroupName);

    /// <summary>
    /// Gets or creates the cached <see cref="LogBrokerTable"/> for the specified source type.
    /// </summary>
    /// <param name="logSourceType">The log source marker type.</param>
    /// <returns>The <see cref="LogBrokerTable"/> shared by the loggers of the source type.</returns>
    internal LogBrokerTable GetBrokerTable(Type logSourceType)
        => this.brokerTables.GetOrAdd(
            logSourceType,
            static (logSourceType, logUnit) => new(logUnit, logSourceType), // Static lambda: no closure is allocated.
            this);

    /// <summary>
    /// Runs the resolvers for the specified source type and level (the result is cached by <see cref="LogBrokerTable"/>).
    /// </summary>
    /// <param name="logSourceType">The log source marker type.</param>
    /// <param name="logLevel">The log level.</param>
    /// <returns>
    /// A resolved <see cref="LogBroker"/> when an output can be resolved; otherwise <see langword="null"/>.
    /// </returns>
    internal LogBroker? ResolveLogBroker(Type logSourceType, LogLevel logLevel)
    {
        var context = new LogOutputResolverContext(logSourceType, logLevel);
        foreach (var x in this.logOutputResolvers)
        {
            x(context);
        }

        if (context.LogOutputType is not null &&
            this.serviceProvider.GetService(context.LogOutputType) is ILogOutput logOutput)
        {
            var logFilter = context.LogFilterType is null ?
                null : (ILogFilter)this.serviceProvider.GetRequiredService(context.LogFilterType);
            return new LogBroker(logSourceType, logLevel, logOutput, logFilter);
        }

        return default;
    }

    private Task FlushTargets(bool terminate, bool consoleOnly)
    {
        BufferedLogOutput[] targets;
        lock (this.flushTargetsLock)
        {
            this.isTerminated |= terminate;
            targets = this.flushTargets;
        }

        Task? first = null;
        List<Task>? pending = null;
        foreach (var target in targets)
        {
            if (consoleOnly && target is not ConsoleLogOutput)
            {
                continue;
            }

            Task task;
            try
            {
                task = target.FlushAsync(terminate);
            }
            catch (Exception exception)
            {
                task = Task.FromException(exception);
            }

            if (task.IsCompletedSuccessfully)
            {
                continue;
            }

            if (first is null)
            {
                first = task;
            }
            else
            {
                pending ??= [first];
                pending.Add(task);
            }
        }

        return pending is not null ? Task.WhenAll(pending) : first ?? Task.CompletedTask;
    }
}
