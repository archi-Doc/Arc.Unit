// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// The options of <see cref="FileLogOutput{TOptions}"/>. Set them with <see cref="IUnitPreConfigurationContext.SetOptions{TOptions}(TOptions)"/> in the post-configuration phase.
/// </summary>
/// <example>
/// <code>
/// <![CDATA[
/// context.SetOptions(context.GetOrCreateOptions<FileLogOutputOptions>() with
/// {
///     FilePath = Path.Combine(context.DataDirectory, "Logs/Log.txt"),
///     MaxLogCapacityInMegabytes = 2,
/// });
/// ]]>
/// </code>
/// </example>
public record class FileLogOutputOptions
{
    /// <summary>
    /// The default value of <see cref="FilePath"/>.
    /// </summary>
    public const string DefaultFilePath = "Log.txt";

    /// <summary>
    /// The default value of <see cref="MaxQueueLength"/>.
    /// </summary>
    public const int DefaultMaxQueueLength = 1_000;

    /// <summary>
    /// Initializes a new instance of the <see cref="FileLogOutputOptions"/> class with the default values.
    /// </summary>
    public FileLogOutputOptions()
    {
        this.FormatterOptions = new SimpleLogFormatterOptions(false) with
        {
            TimestampFormat = "yyyy-MM-dd HH:mm:ss.fff K",
        };
    }

    /// <summary>
    /// Gets the path of the log file. The default is <c>Log.txt</c>.
    /// </summary>
    /// <remarks>
    /// The UTC date is inserted before the extension: <c>Logs/Log.txt</c> becomes <c>Logs/Log20260101.txt</c>. The directory is created automatically.<br/>
    /// A relative path is combined with the current directory when the output is created, not with <see cref="UnitOptions.DataDirectory"/>.
    /// </remarks>
    public string FilePath { get; init; } = DefaultFilePath;

    /// <summary>
    /// Gets the format of the logs. By default, the timestamp is <c>yyyy-MM-dd HH:mm:ss.fff K</c>. Colors are never written to the file.
    /// </summary>
    public SimpleLogFormatterOptions FormatterOptions { get; init; }

    /// <summary>
    /// Gets the maximum number of logs waiting to be written. The default is 1,000, and zero or a negative value means unlimited.
    /// </summary>
    /// <remarks>
    /// New logs are discarded without an error while the queue is full (e.g. if a loop writes thousands of logs). Specify zero to keep all the logs, but the memory usage is then not limited.
    /// </remarks>
    public int MaxQueueLength { get; init; } = DefaultMaxQueueLength;

    /// <summary>
    /// Gets the maximum total size of the log files in megabytes (1,000,000 bytes). The default is 10. When the total size exceeds it, the oldest files are deleted, including the file of today if necessary.
    /// </summary>
    /// <remarks>
    /// Only the daily files of <see cref="FilePath"/> are counted and deleted. The size is checked before the first write, and then every 10 minutes or 10,000 logs, so it can be exceeded temporarily.<br/>
    /// Zero or a negative value does not mean unlimited: all the existing files are deleted at each check.
    /// </remarks>
    public int MaxLogCapacityInMegabytes { get; init; } = 10;

    /// <summary>
    /// Gets a value indicating whether the existing daily log files are deleted when the output is created. The default is <see langword="false"/>.
    /// </summary>
    public bool ClearLogsAtStartup { get; init; } = false;
}
