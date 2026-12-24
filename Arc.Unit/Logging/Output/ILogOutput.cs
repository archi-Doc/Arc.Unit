// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Implement this interface to write logs to your own destination.
/// </summary>
/// <remarks>
/// Register the output as a singleton, and select it with <see cref="LogOutputResolverContext.SetOutput{TLogOutput}()"/> in a resolver. If it is not registered, the logs are discarded without an error.<br/>
/// To buffer the logs, derive from <see cref="BufferedLogOutput"/> instead.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// public class TraceLogOutput : ILogOutput
/// {
///     private readonly SimpleLogFormatter formatter = new(new SimpleLogFormatterOptions(false));
///
///     public void Output(LogEvent logEvent)
///         => System.Diagnostics.Trace.WriteLine(this.formatter.Format(logEvent));
/// }
///
/// // In Configure()
/// context.AddSingleton<TraceLogOutput>();
/// context.ClearLogOutputResolvers();
/// context.AddLogOutputResolver(x => x.SetOutput<TraceLogOutput>());
/// ]]>
/// </code>
/// </example>
public interface ILogOutput
{
    internal delegate void OutputDelegate(LogEvent logEvent);

    /// <summary>
    /// Writes a log. This is called on the thread which writes the log, and from several threads at the same time.
    /// </summary>
    /// <param name="logEvent">The log.</param>
    /// <remarks>
    /// An exception is passed to the caller of <see cref="LogWriter.Write(string, long)"/>, so handle the errors of the destination in this method.
    /// </remarks>
    public void Output(LogEvent logEvent);
}
