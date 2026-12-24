// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Writes the logs of a log source. Get a <see cref="LogWriter"/> for a level, and write a message: <c>logger.GetWriter(LogLevel.Warning)?.Write("message")</c>.
/// </summary>
/// <remarks>
/// Inject <see cref="ILogger{TLogSource}"/> to use a class as the log source. The injected <see cref="ILogger"/> uses <see cref="DefaultLogSource"/>, which has no source name.<br/>
/// This is not <c>Microsoft.Extensions.Logging.ILogger</c>. There are no message templates and no methods such as <c>LogInformation()</c>. Use an interpolated string, and include exceptions in the message.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// public class MyService(ILogger<MyService> logger)
/// {
///     public void Process(int count)
///     {
///         logger.GetWriter()?.Write("Started"); // Information
///         logger.GetWriter(LogLevel.Debug)?.Write($"Count: {count}"); // The string is created only if Debug is written.
///     }
/// }
/// ]]>
/// </code>
/// </example>
public interface ILogger
{
    /// <summary>
    /// Gets the writer for the specified level.
    /// </summary>
    /// <param name="logLevel">The level of the logs.</param>
    /// <returns>The writer, or <see langword="null"/> if logs of this source and level are not written. Always call it with <c>?.</c>, which also skips the creation of the message.</returns>
    /// <exception cref="InvalidOperationException">The filter is not registered in the DI container, or the output cannot be created (e.g. the options type of <see cref="FileLogOutput{TOptions}"/> is not registered).</exception>
    public LogWriter? GetWriter(LogLevel logLevel = LogLevel.Information);
}

/// <summary>
/// An <see cref="ILogger"/> whose log source is <typeparamref name="TLogSource"/>. Inject it into the constructor of a class which writes logs.
/// </summary>
/// <remarks>
/// It is registered as a scoped service, and can also be injected into singletons.
/// </remarks>
/// <typeparam name="TLogSource">The log source, usually the class which writes the logs. Its name is included in the logs, and resolvers and filters can select logs by this type. Use a class or an interface, because a struct is not supported by Native AOT.</typeparam>
public interface ILogger<TLogSource> : ILogger
{
}
