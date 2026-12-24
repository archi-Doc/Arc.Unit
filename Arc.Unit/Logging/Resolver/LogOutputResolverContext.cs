// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Passed to <see cref="LogOutputResolver"/> to select the output and the filter for <see cref="LogSourceType"/> and <see cref="LogLevel"/>.
/// </summary>
/// <remarks>
/// The context is shared by all the resolvers. Initially there is no output, and the default resolver (if not cleared) sets <see cref="ConsoleLogOutput"/>.<br/>
/// A log source and level has one output. To write to several outputs, use <see cref="ConsoleAndFileLogOutput"/>, or an <see cref="ILogOutput"/> which calls the others.<br/>
/// The output and the filter are resolved from the DI container, so register your own types as singletons. If the output is not registered, the logs are discarded without an error.
/// If the filter or a constructor parameter of the output is not registered, <see cref="ILogger.GetWriter(LogLevel)"/> throws an exception.
/// </remarks>
public sealed class LogOutputResolverContext
{
    internal LogOutputResolverContext(Type logSourceType, LogLevel logLevel)
    {
        this.LogSourceType = logSourceType;
        this.LogLevel = logLevel;
    }

    /// <summary>
    /// Gets the log source (e.g. compare it with <c>typeof(MyClass)</c>).
    /// </summary>
    public Type LogSourceType { get; }

    /// <summary>
    /// Gets the level.
    /// </summary>
    public LogLevel LogLevel { get; }

    /// <summary>
    /// Gets the current output type, or <see langword="null"/> if the logs are not written.
    /// </summary>
    public Type? LogOutputType { get; private set; }

    /// <summary>
    /// Gets the current filter type, or <see langword="null"/> if there is no filter.
    /// </summary>
    public Type? LogFilterType { get; private set; }

    /// <summary>
    /// Sets the output. This replaces the output set by the earlier resolvers.
    /// </summary>
    /// <typeparam name="TLogOutput">The type of the output (e.g. <see cref="ConsoleLogOutput"/>, <see cref="ConsoleAndFileLogOutput"/> or <see cref="FileLogOutput{TOptions}"/>).</typeparam>
    public void SetOutput<TLogOutput>()
        where TLogOutput : ILogOutput
    {
        this.LogOutputType = typeof(TLogOutput);
    }

    /// <summary>
    /// Sets the output. This replaces the output set by the earlier resolvers.
    /// </summary>
    /// <param name="logOutputType">The type of the output.</param>
    /// <exception cref="ArgumentException"><paramref name="logOutputType"/> does not implement <see cref="ILogOutput"/>.</exception>
    public void SetOutput(Type logOutputType)
    {
        if (!typeof(ILogOutput).IsAssignableFrom(logOutputType))
        {
            throw new ArgumentException($"The type must implement the {nameof(ILogOutput)} interface.", nameof(logOutputType));
        }

        this.LogOutputType = logOutputType;
    }

    /// <summary>
    /// Sets the filter, which is called for each log before the output. This replaces the filter set by the earlier resolvers.
    /// </summary>
    /// <typeparam name="TLogFilter">The type of the filter.</typeparam>
    public void SetFilter<TLogFilter>()
        where TLogFilter : ILogFilter
    {
        this.LogFilterType = typeof(TLogFilter);
    }

    /// <summary>
    /// Sets the filter, which is called for each log before the output. This replaces the filter set by the earlier resolvers.
    /// </summary>
    /// <param name="logFilterType">The type of the filter.</param>
    /// <exception cref="ArgumentException"><paramref name="logFilterType"/> does not implement <see cref="ILogFilter"/>.</exception>
    public void SetFilter(Type logFilterType)
    {
        if (!typeof(ILogFilter).IsAssignableFrom(logFilterType))
        {
            throw new ArgumentException($"The type must implement the {nameof(ILogFilter)} interface.", nameof(logFilterType));
        }

        this.LogFilterType = logFilterType;
    }

    /// <summary>
    /// Sets the output and the filter.
    /// </summary>
    /// <typeparam name="TLogOutput">The type of the output.</typeparam>
    /// <typeparam name="TLogFilter">The type of the filter.</typeparam>
    public void SetOutputAndFilter<TLogOutput, TLogFilter>()
        where TLogOutput : ILogOutput
        where TLogFilter : ILogFilter
    {
        this.LogOutputType = typeof(TLogOutput);
        this.LogFilterType = typeof(TLogFilter);
    }

    /// <summary>
    /// Sets the output if no output has been set yet. With the default resolver, an output is always set.
    /// </summary>
    /// <typeparam name="TLogOutput">The type of the output.</typeparam>
    public void TrySetOutput<TLogOutput>()
        where TLogOutput : ILogOutput
    {
        this.LogOutputType ??= typeof(TLogOutput);
    }

    /// <summary>
    /// Sets the filter if no filter has been set yet.
    /// </summary>
    /// <typeparam name="TLogFilter">The type of the filter.</typeparam>
    public void TrySetFilter<TLogFilter>()
        where TLogFilter : ILogFilter
    {
        this.LogFilterType ??= typeof(TLogFilter);
    }

    /// <summary>
    /// Sets the output if no output has been set yet, and the filter if no filter has been set yet.
    /// </summary>
    /// <typeparam name="TLogOutput">The type of the output.</typeparam>
    /// <typeparam name="TLogFilter">The type of the filter.</typeparam>
    public void TrySetOutputAndFilter<TLogOutput, TLogFilter>()
        where TLogOutput : ILogOutput
        where TLogFilter : ILogFilter
    {
        this.LogOutputType ??= typeof(TLogOutput);
        this.LogFilterType ??= typeof(TLogFilter);
    }

    /// <summary>
    /// Removes the output, so that the logs are not written.
    /// </summary>
    public void ClearOutput()
    {
        this.LogOutputType = null;
    }

    /// <summary>
    /// Removes the filter.
    /// </summary>
    public void ClearFilter()
    {
        this.LogFilterType = null;
    }

    /// <summary>
    /// Removes the output and the filter, so that the logs are not written.
    /// </summary>
    public void ClearOutputAndFilter()
    {
        this.LogOutputType = null;
        this.LogFilterType = null;
    }
}
