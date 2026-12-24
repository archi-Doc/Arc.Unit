// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using Arc.Threading;

namespace Arc.Unit;

/// <summary>
/// The methods of <see cref="FileLogOutput{TOptions}"/> which do not depend on the type of the options.
/// </summary>
public interface IFileLogOutput
{
    /// <summary>
    /// Gets the full path of the log file of today (UTC). The file does not exist until logs have been written.
    /// </summary>
    /// <returns>The path (e.g. <c>C:\App\Logs\Log20260101.txt</c>).</returns>
    string GetCurrentPath();

    /// <summary>
    /// Deletes all the daily log files of this output, including the file of today. Logs which are still buffered are not deleted, and are written to a new file.
    /// </summary>
    void DeleteAllLogs();

    /// <summary>
    /// Writes the buffered logs to the file. <see cref="LogUnit"/> calls this method, so applications usually call <see cref="LogUnit.FlushAsync()"/> instead.
    /// </summary>
    /// <param name="terminate"><see langword="false"/> to write up to 10,000 logs. <see langword="true"/> to write all the logs, terminate the background worker and discard later logs.</param>
    /// <returns>The number of logs taken from the buffer, even if the file could not be written.</returns>
    Task<int> FlushAsync(bool terminate);
}

/// <summary>
/// Writes logs to a file, one file per day (e.g. <c>Log20260101.txt</c>). A background worker writes the logs every second.
/// </summary>
/// <remarks>
/// Call <see cref="LogUnit.FlushAndTerminateAsync()"/> before the application exits, or the last logs are lost.<br/>
/// To write to another file, derive a record from <see cref="FileLogOutputOptions"/>, register it as a singleton (required), and use it as <typeparamref name="TOptions"/>. Each output must have its own path.<br/>
/// Errors are not reported. If the file cannot be written (e.g. another program has locked it), the logs are kept and written later. They are discarded if they exceed 4 MB, or if the file is still not available when the output terminates.
/// </remarks>
/// <typeparam name="TOptions">The type of the options, which specify the file. <see cref="FileLogOutputOptions"/> is registered by default.</typeparam>
/// <example>
/// <code>
/// <![CDATA[
/// public record ErrorLogOptions : FileLogOutputOptions;
///
/// // In Configure()
/// context.AddSingleton<ErrorLogOptions>();
/// context.AddLogOutputResolver(x =>
/// {
///     if (x.LogLevel >= LogLevel.Error)
///     {
///         x.SetOutput<FileLogOutput<ErrorLogOptions>>();
///     }
/// });
///
/// // In PostConfigure()
/// context.SetOptions(context.GetOrCreateOptions<ErrorLogOptions>() with { FilePath = "Logs/Error.txt" });
/// ]]>
/// </code>
/// </example>
public class FileLogOutput<TOptions> : BufferedLogOutput, IFileLogOutput
    where TOptions : FileLogOutputOptions
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FileLogOutput{TOptions}"/> class. Do not change the options afterwards, because most of them are read only here.
    /// </summary>
    /// <param name="root">The execution root, to which the background worker belongs.</param>
    /// <param name="logUnit">The log unit, which flushes this output.</param>
    /// <param name="options">The options, which specify the file.</param>
    public FileLogOutput(ExecutionRoot root, LogUnit logUnit, TOptions options)
        : base(logUnit)
    {
        if (!Path.IsPathFullyQualified(options.FilePath))
        {// Relative to the current directory.
            options = options with { FilePath = Path.GetFullPath(options.FilePath), };
        }

        this.worker = new(root, options);
        this.options = options;
        this.worker.SendSignal(ExecutionSignal.Start);
        if (logUnit.IsTerminated)
        {// LogUnit.FlushAndTerminateAsync() did not find this worker, and nothing else terminates it.
            _ = this.worker.FlushAsync(true);
        }
    }

    /// <inheritdoc/>
    public string GetCurrentPath()
        => this.worker.GetCurrentPath();

    /// <inheritdoc/>
    public void DeleteAllLogs()
        => this.worker.LimitLogs(true);

    /// <inheritdoc/>
    public override void Output(LogEvent logEvent)
    {
        this.worker.Add(in logEvent, this.options.MaxQueueLength);
    }

    /// <inheritdoc/>
    public override Task<int> FlushAsync(bool terminate)
        => this.worker?.FlushAsync(terminate) ?? Task.FromResult(0); // The base constructor registers this output before the worker is created, and this constructor may fail.

    private readonly FileLogOutputWorker worker;
    private readonly TOptions options;
}
