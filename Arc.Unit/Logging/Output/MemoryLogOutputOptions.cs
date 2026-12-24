// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// The options of <see cref="MemoryLogOutput"/>. Set them with <see cref="IUnitPreConfigurationContext.SetOptions{TOptions}(TOptions)"/> in the post-configuration phase.
/// </summary>
public record class MemoryLogOutputOptions
{
    /// <summary>
    /// The default value of <see cref="MaxRetainedBytes"/>.
    /// </summary>
    public const long DefaultMaxRetainedBytes = 100_000_000;

    /// <summary>
    /// Initializes a new instance of the <see cref="MemoryLogOutputOptions"/> class with the default values.
    /// </summary>
    public MemoryLogOutputOptions()
    {
        this.FormatterOptions = new SimpleLogFormatterOptions(false) with
        {
            TimestampFormat = "yyyy-MM-dd HH:mm:ss.ffffff K",
        };
    }

    /// <summary>
    /// Gets the format of the logs. By default, the timestamp is <c>yyyy-MM-dd HH:mm:ss.ffffff K</c>. Colors are never included.
    /// </summary>
    public SimpleLogFormatterOptions FormatterOptions { get; init; }

    /// <summary>
    /// Gets the maximum size of the logs in bytes. The default is 100,000,000, and zero or a negative value means unlimited.
    /// </summary>
    /// <remarks>
    /// A log which is larger than the limit is discarded, and all the other logs are removed as well.
    /// </remarks>
    public long MaxRetainedBytes { get; init; } = DefaultMaxRetainedBytes;
}
