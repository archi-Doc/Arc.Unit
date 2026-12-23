// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Collections.Concurrent;
using Arc.Threading;
using Microsoft.Extensions.DependencyInjection;

namespace Arc.Unit;

/// <summary>
/// Central logging composition root and runtime broker cache for the unit system.
/// </summary>
public class LogUnit
{
    /// <summary>
    /// A value indicating whether the execution group of the log workers is independent of the parent (so that logs are written during termination).
    /// </summary>
    public const bool IsWorkerGroupIndependent = true;

    /// <summary>
    /// The name of the execution group which owns the log workers.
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
    /// Sets a global timestamp offset applied by the logging pipeline.
    /// </summary>
    /// <param name="offset">The offset to apply to log time values.</param>
    public static void SetTimestampOffset(TimeSpan offset)
    {
        OffsetTicks = offset.Ticks;
    }

    /// <summary>
    /// Registers core logging services, log outputs, options, and the default resolver.
    /// </summary>
    /// <param name="context">The unit configuration context used to register services.</param>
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
    /// Initializes a new instance of the <see cref="LogUnit"/> class.
    /// </summary>
    /// <param name="unitContext">The runtime unit context containing services and resolvers.</param>
    public LogUnit(UnitContext unitContext)
    {
        this.serviceProvider = unitContext.ServiceProvider;
        this.logOutputResolvers = unitContext.LogOutputResolvers;
    }

    /// <summary>
    /// Gets the root <see cref="ILogService"/> from dependency injection.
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
    /// Registers a buffered output so it participates in future flush operations.
    /// </summary>
    /// <param name="logOutput">The buffered log output instance.</param>
    /// <returns>
    /// <see langword="true"/> if the output was newly registered; otherwise <see langword="false"/>.
    /// </returns>
    /// <remarks>
    /// This is called by the constructor of <see cref="BufferedLogOutput"/>, so it is usually not necessary to call it directly.
    /// </remarks>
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
    /// Flushes all registered buffered outputs without termination.
    /// </summary>
    /// <returns>A task that represents the asynchronous flush operation.</returns>
    public Task FlushAsync() => this.FlushTargets(false, false);

    /// <summary>
    /// Flushes only registered console outputs without termination.
    /// </summary>
    /// <returns>A task that represents the asynchronous flush operation.</returns>
    public Task FlushConsoleAsync() => this.FlushTargets(false, true);

    /// <summary>
    /// Flushes all registered buffered outputs and requests termination semantics.
    /// </summary>
    /// <returns>A task that represents the asynchronous flush and termination operation.</returns>
    public Task FlushAndTerminateAsync() => this.FlushTargets(true, false);

    internal static ExecutionGroup GetGroup(ExecutionRoot root)
        => root.IndependentGroup.GetOrAddGroup(IsWorkerGroupIndependent, WorkerGroupName);

    /// <summary>
    /// Blocks the dedicated thread of the worker without allocation, until the time elapses or the termination is requested.
    /// </summary>
    /// <param name="worker">The worker.</param>
    /// <param name="milliseconds">The time to wait in milliseconds.</param>
    /// <returns><see langword="true"/> if the worker must flush the remaining logs and exit.</returns>
    internal static bool WaitForTermination(TaskCore worker, int milliseconds)
    {
        try
        {
            return worker.CancellationToken.WaitHandle.WaitOne(milliseconds);
        }
        catch (ObjectDisposedException)
        {// Another thread disposed the worker while it was writing logs.
            return true;
        }
    }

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
