// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// The options of <see cref="SimpleLogFormatter"/>. They are part of the options of each log output (e.g. <see cref="ConsoleLogOutputOptions.FormatterOptions"/>).
/// </summary>
/// <remarks>
/// This class is not registered in the DI container. Change it through the options of the output: <c>options with { FormatterOptions = options.FormatterOptions with { UseLocalTimestamp = false } }</c>.
/// </remarks>
public record class SimpleLogFormatterOptions
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SimpleLogFormatterOptions"/> class.
    /// </summary>
    /// <param name="enableColor">The value of <see cref="EnableColor"/>.</param>
    public SimpleLogFormatterOptions(bool enableColor)
    {
        this.EnableColor = enableColor;
    }

    /// <summary>
    /// Gets a value indicating whether colors are written as escape sequences. UTF-8 text (e.g. log files) never contains colors.
    /// </summary>
    public bool EnableColor { get; init; }

    /// <summary>
    /// Gets the format of the timestamp (a format string of <see cref="DateTimeOffset"/>). The default is <c>HH:mm:ss.fff</c>, and <see langword="null"/> omits the timestamp.
    /// </summary>
    public string? TimestampFormat { get; init; } = "HH:mm:ss.fff";

    /// <summary>
    /// Gets a value indicating whether the timestamp is local time. The default is <see langword="true"/>, and <see langword="false"/> means UTC.
    /// </summary>
    public bool UseLocalTimestamp { get; init; } = true;

    /// <summary>
    /// Gets the format of the event ID (a format string of <see cref="long"/>). The default is <c>X4</c> (hexadecimal), and <see langword="null"/> omits the event ID.
    /// </summary>
    public string? EventIdFormat { get; init; } = "X4";

    /// <summary>
    /// Gets the color of the source name. <see cref="LogLevel.Debug"/> logs are always gray.
    /// </summary>
    public ConsoleColor SourceColor { get; init; } = ConsoleColor.DarkGreen;

    /// <summary>
    /// Gets the color of the message. <see cref="LogLevel.Debug"/> logs are always gray, and <see cref="LogLevel.Error"/> and <see cref="LogLevel.Fatal"/> logs are always red.
    /// </summary>
    public ConsoleColor MessageColor { get; init; } = ConsoleColor.White;
}
