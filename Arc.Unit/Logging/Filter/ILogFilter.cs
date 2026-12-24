// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Implement this interface to discard individual logs, or to change their output and level.
/// </summary>
/// <remarks>
/// Register the filter as a singleton, and select it with <see cref="LogOutputResolverContext.SetFilter{TLogFilter}()"/> in a resolver. If it is not registered, <see cref="ILogger.GetWriter(LogLevel)"/> throws an exception.<br/>
/// A resolver runs only once for each source and level, but a filter runs for each log. Use a filter for conditions which change at runtime.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// public class MyLogFilter : ILogFilter
/// {
///     public LogWriter? Filter(LogFilterContext context)
///         => context.EventId == 1 ? null : context.OriginalWriter; // Discards the logs with event ID 1.
/// }
///
/// // In Configure()
/// context.AddSingleton<MyLogFilter>();
/// context.AddLogOutputResolver(x => x.SetFilter<MyLogFilter>());
/// ]]>
/// </code>
/// </example>
public interface ILogFilter
{
    internal delegate LogWriter? FilterDelegate(LogFilterContext context);

    /// <summary>
    /// Selects the writer of a log. This may be called from several threads at the same time.
    /// </summary>
    /// <param name="context">The information about the log.</param>
    /// <returns>
    /// <see cref="LogFilterContext.OriginalWriter"/> to write the log normally.<br/>
    /// <see langword="null"/> to discard the log.<br/>
    /// Another writer (e.g. <c>context.LogService.GetWriter&lt;MySource&gt;(LogLevel.Error)</c>) to use its output and level. The source and the event ID are kept, and the filter of that writer is not called.
    /// </returns>
    public LogWriter? Filter(LogFilterContext context);
}
