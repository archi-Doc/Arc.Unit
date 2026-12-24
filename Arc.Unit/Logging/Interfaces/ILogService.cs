// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Creates loggers and writers for any log source. It is used if the log source is known only at runtime, and in filters.
/// </summary>
/// <remarks>
/// If the log source is known at compile time, inject <see cref="ILogger{TLogSource}"/> instead. This service is registered as a scoped service, and can also be injected into singletons.
/// </remarks>
public interface ILogService
{
    /// <summary>
    /// Gets the writer for the specified log source and level.
    /// </summary>
    /// <typeparam name="TLogSource">The log source.</typeparam>
    /// <param name="logLevel">The level of the logs.</param>
    /// <returns>The writer, or <see langword="null"/> if logs of this source and level are not written.</returns>
    /// <exception cref="InvalidOperationException">The filter is not registered in the DI container, or the output cannot be created (e.g. the options type of <see cref="FileLogOutput{TOptions}"/> is not registered).</exception>
    /// <remarks>
    /// A filter calls this method to send a log to another output. In this case, <typeparamref name="TLogSource"/> only selects the output through the resolvers, and the source of the log is not changed.
    /// </remarks>
    LogWriter? GetWriter<TLogSource>(LogLevel logLevel = LogLevel.Information);

    /// <summary>
    /// Gets the logger of the specified log source.
    /// </summary>
    /// <typeparam name="TLogSource">The log source.</typeparam>
    /// <returns>The same instance as the injected <see cref="ILogger{TLogSource}"/>.</returns>
    ILogger<TLogSource> GetLogger<TLogSource>();

    /// <summary>
    /// Gets the logger of a log source which is known only at runtime.
    /// </summary>
    /// <param name="logSourceType">The log source.</param>
    /// <returns>A new logger. Keep and reuse it. It cannot be cast to <see cref="ILogger{TLogSource}"/>.</returns>
    ILogger GetLogger(Type logSourceType);

    /// <summary>
    /// Gets the console service, which is used by <see cref="ConsoleLogOutput"/>.
    /// </summary>
    IConsoleService ConsoleService { get; }
}
