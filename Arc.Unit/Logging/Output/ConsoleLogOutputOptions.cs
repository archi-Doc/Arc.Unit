// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// The options of <see cref="ConsoleLogOutput"/>. Set them with <see cref="IUnitPreConfigurationContext.SetOptions{TOptions}(TOptions)"/> in the post-configuration phase.
/// </summary>
/// <example>
/// <code>
/// <![CDATA[
/// var options = context.GetOrCreateOptions<ConsoleLogOutputOptions>();
/// context.SetOptions(options with
/// {
///     FormatterOptions = options.FormatterOptions with { EnableColor = false },
/// });
/// ]]>
/// </code>
/// </example>
public record class ConsoleLogOutputOptions
{
    /// <summary>
    /// The default value of <see cref="MaxQueueLength"/>.
    /// </summary>
    public const int DefaultMaxQueueLength = 1_000;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleLogOutputOptions"/> class with the default values.
    /// </summary>
    public ConsoleLogOutputOptions()
    {
        this.FormatterOptions = new(true);
    }

    /// <summary>
    /// Gets a value indicating whether a background worker writes the logs. The default is <see langword="false"/>.
    /// </summary>
    /// <remarks>
    /// <see langword="false"/>: each log is written immediately on the calling thread, in order with the other console output.<br/>
    /// <see langword="true"/>: the logs are written about every 40 milliseconds. This is faster for the caller, but call <see cref="LogUnit.FlushConsoleAsync()"/> to keep the order with other console output, and <see cref="LogUnit.FlushAndTerminateAsync()"/> before the application exits.
    /// </remarks>
    public bool EnableBuffering { get; init; } = false;

    /// <summary>
    /// Gets the format of the logs. By default, colors are enabled and the timestamp is <c>HH:mm:ss.fff</c>.
    /// </summary>
    public SimpleLogFormatterOptions FormatterOptions { get; init; }

    /// <summary>
    /// Gets the maximum number of logs waiting to be written. The default is 1,000, and zero or a negative value means unlimited.
    /// </summary>
    /// <remarks>
    /// New logs are discarded without an error while the queue is full (e.g. if a loop writes thousands of logs). Specify zero to keep all the logs, but the memory usage is then not limited.<br/>
    /// This is used only if <see cref="EnableBuffering"/> is enabled.
    /// </remarks>
    public int MaxQueueLength { get; init; } = DefaultMaxQueueLength;
}
