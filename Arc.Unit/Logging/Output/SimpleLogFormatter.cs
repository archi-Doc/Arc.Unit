// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Buffers;
using System.Text;
using Utf8StringInterpolation;

namespace Arc.Unit;

/// <summary>
/// Formats a log as <c>Timestamp [Level Source(EventId)] Message</c> (e.g. <c>12:34:56.789 [WRN MyService(001A)] Retry</c>).
/// </summary>
/// <remarks>
/// The levels are written as DBG, INF, WRN, ERR and FTL. The built-in outputs use this class, and your own <see cref="ILogOutput"/> can use it as well. It is thread-safe.
/// </remarks>
public class SimpleLogFormatter
{
    private const int FormatBufferLength = 64;
    private const int InitialStringBuilderCapacity = 256;
    private const int MaxCachedStringBuilderCapacity = 8 * 1024;

    [ThreadStatic]
    private static StringBuilder? cachedStringBuilder;

    private readonly SimpleLogFormatterOptions options;

    /// <summary>
    /// Initializes a new instance of the <see cref="SimpleLogFormatter"/> class.
    /// </summary>
    /// <param name="options">The options, which specify the format.</param>
    public SimpleLogFormatter(SimpleLogFormatterOptions options)
    {
        this.options = options;
    }

    /// <summary>
    /// Formats a log into a string, with colors if <see cref="SimpleLogFormatterOptions.EnableColor"/> is enabled.
    /// </summary>
    /// <param name="logEvent">The log.</param>
    /// <returns>The text without a line terminator.</returns>
    public string Format(LogEvent logEvent)
    {
        var sb = RentStringBuilder();
        try
        {
            this.Format(sb, logEvent);
            return sb.ToString();
        }
        finally
        {
            ReturnStringBuilder(sb);
        }
    }

    /// <summary>
    /// Formats a log into a <see cref="StringBuilder"/>, with colors if <see cref="SimpleLogFormatterOptions.EnableColor"/> is enabled. No line terminator is appended.
    /// </summary>
    /// <param name="builder">The string builder to which the text is appended.</param>
    /// <param name="logEvent">The log.</param>
    public void Format(StringBuilder builder, LogEvent logEvent)
    {// Timestamp [Level Source(EventId)] Message
        var logLevelColors = GetLogLevelConsoleColors(logEvent.LogLevel);
        var logLevelString = GetLogLevelString(logEvent.LogLevel);

        // Colors
        var sourceColor = this.options.SourceColor;
        var messageColor = this.options.MessageColor;
        if (logEvent.LogLevel <= LogLevel.Debug)
        {
            sourceColor = ConsoleColor.Gray;
            messageColor = ConsoleColor.Gray;
        }
        else if (logEvent.LogLevel >= LogLevel.Error)
        {
            messageColor = ConsoleColor.Red;
        }

        // Timestamp
        var timestampFormat = this.options.TimestampFormat;
        if (timestampFormat != null)
        {
            var dateTime = this.options.UseLocalTimestamp ? logEvent.Timestamp.ToLocalTime() : logEvent.Timestamp;
            Span<char> destination = stackalloc char[FormatBufferLength];
            if (dateTime.TryFormat(destination, out var written, timestampFormat))
            {
                builder.Append(destination.Slice(0, written));
            }
            else
            {
                builder.Append(dateTime.ToString(timestampFormat));
            }

            builder.Append(' ');
        }

        builder.Append('[');

        // Level
        this.WriteColoredMessage(builder, logLevelString, logLevelColors.Background, logLevelColors.Foreground);

        // Source(EventId)
        if (logEvent.LogSourceType != typeof(DefaultLogSource))
        {
            builder.Append(' ');
            this.WriteColoredMessage(builder, logEvent.LogSourceType.Name, ConsoleHelper.DefaultColor, sourceColor);
        }

        if (logEvent.EventId != 0 && this.options.EventIdFormat is { } eventIdFormat)
        {
            Span<char> destination = stackalloc char[FormatBufferLength];
            builder.Append('(');
            if (logEvent.EventId.TryFormat(destination, out var written, eventIdFormat))
            {
                builder.Append(destination.Slice(0, written));
            }
            else
            {
                builder.Append(logEvent.EventId.ToString(eventIdFormat));
            }

            builder.Append(')');
        }

        builder.Append("] ");

        // Message
        this.WriteColoredMessage(builder, logEvent.Message, ConsoleHelper.DefaultColor, messageColor);
    }

    /// <summary>
    /// Formats a log into UTF-8 text, always without colors.
    /// </summary>
    /// <param name="logEvent">The log.</param>
    /// <returns>The text with a line terminator.</returns>
    public byte[] FormatUtf8(LogEvent logEvent)
    {
        using var buffer = Utf8String.CreateWriter(out var writer);
        this.FormatUtf8(ref writer, logEvent);
        writer.Flush();
        return buffer.ToArray();
    }

    /// <summary>
    /// Formats a log into UTF-8 text, always without colors, and appends a line terminator.
    /// </summary>
    /// <param name="writer">The writer to which the text is appended.</param>
    /// <param name="logEvent">The log.</param>
    public void FormatUtf8(ref Utf8StringWriter<ArrayBufferWriter<byte>> writer, LogEvent logEvent)
    {// Timestamp [Level Source(EventId)] Message
        // Timestamp
        var timestampFormat = this.options.TimestampFormat;
        if (timestampFormat != null)
        {
            var dateTime = this.options.UseLocalTimestamp ? logEvent.Timestamp.ToLocalTime() : logEvent.Timestamp;
            writer.AppendFormatted(dateTime, 0, timestampFormat);
            writer.AppendUtf8(" "u8); // Faster than Append(char), which encodes the character.
        }

        // Level
        writer.AppendUtf8(GetLogLevelUtf8Prefix(logEvent.LogLevel));

        // Source(EventId)
        if (logEvent.LogSourceType != typeof(DefaultLogSource))
        {
            writer.AppendUtf8(" "u8);
            writer.AppendLiteral(logEvent.LogSourceType.Name);
        }

        if (logEvent.EventId != 0 && this.options.EventIdFormat is { } eventIdFormat)
        {
            writer.AppendUtf8("("u8);
            writer.AppendFormatted(logEvent.EventId, 0, eventIdFormat);
            writer.AppendUtf8(")"u8);
        }

        writer.AppendUtf8("] "u8);

        // Message
        writer.Append(logEvent.Message);

        writer.AppendLine();
    }

    /// <summary>
    /// Formats the log event and writes it to the console service (a string is allocated only when the cached buffer is too small).
    /// </summary>
    /// <param name="consoleService"><see cref="IConsoleService"/>.</param>
    /// <param name="logEvent"><see cref="LogEvent"/>.</param>
    internal void FormatAndWriteLine(IConsoleService consoleService, in LogEvent logEvent)
    {
        var sb = RentStringBuilder();
        try
        {
            this.Format(sb, logEvent);
            var chunks = sb.GetChunks();
            chunks.MoveNext(); // The text is never empty.
            var text = chunks.Current.Span;
            consoleService.WriteLine(text.Length == sb.Length ? text : sb.ToString()); // A reused builder usually consists of a single chunk, which is written without a copy.
        }
        finally
        {
            ReturnStringBuilder(sb);
        }
    }

    /// <summary>
    /// Rents the cached <see cref="StringBuilder"/> (the field is cleared, so that a reentrant call creates another instance).
    /// </summary>
    /// <returns>The <see cref="StringBuilder"/> to be used.</returns>
    private static StringBuilder RentStringBuilder()
    {
        var sb = cachedStringBuilder;
        if (sb is null)
        {
            return new StringBuilder(InitialStringBuilderCapacity);
        }

        cachedStringBuilder = null;
        sb.Clear();
        return sb;
    }

    private static void ReturnStringBuilder(StringBuilder sb)
    {
        if (sb.Capacity <= MaxCachedStringBuilderCapacity)
        {// A large buffer is not cached.
            cachedStringBuilder = sb;
        }
    }

    private static string GetLogLevelString(LogLevel logLevel)
    {
        return logLevel switch
        {
            LogLevel.Debug => "DBG",
            LogLevel.Information => "INF",
            LogLevel.Warning => "WRN",
            LogLevel.Error => "ERR",
            LogLevel.Fatal => "FTL",
            _ => string.Empty,
        };
    }

    private static ReadOnlySpan<byte> GetLogLevelUtf8Prefix(LogLevel logLevel)
    {
        return logLevel switch
        {
            LogLevel.Debug => "[DBG"u8,
            LogLevel.Information => "[INF"u8,
            LogLevel.Warning => "[WRN"u8,
            LogLevel.Error => "[ERR"u8,
            LogLevel.Fatal => "[FTL"u8,
            _ => "["u8,
        };
    }

    private static ConsoleColorPair GetLogLevelConsoleColors(LogLevel logLevel)
    {
        return logLevel switch
        {
            LogLevel.Debug => new ConsoleColorPair(ConsoleColor.Gray, ConsoleColor.Black),
            LogLevel.Information => new ConsoleColorPair(ConsoleColor.White, ConsoleColor.Black),
            LogLevel.Warning => new ConsoleColorPair(ConsoleColor.Yellow, ConsoleColor.Black),
            LogLevel.Error => new ConsoleColorPair(ConsoleColor.Red, ConsoleColor.Black),
            LogLevel.Fatal => new ConsoleColorPair(ConsoleColor.White, ConsoleColor.DarkRed),
            _ => new ConsoleColorPair(ConsoleHelper.DefaultColor, ConsoleHelper.DefaultColor),
        };
    }

    private void WriteColoredMessage(StringBuilder builder, string message, ConsoleColor background, ConsoleColor foreground)
    {
        if (!this.options.EnableColor)
        {
            builder.Append(message);
            return;
        }

        if (background != ConsoleHelper.DefaultColor)
        {
            builder.Append(ConsoleHelper.GetBackgroundColorEscapeCode(background));
        }

        if (foreground != ConsoleHelper.DefaultColor)
        {
            builder.Append(ConsoleHelper.GetForegroundColorEscapeCode(foreground));
        }

        builder.Append(message);

        if (foreground != ConsoleHelper.DefaultColor)
        {
            builder.Append(ConsoleHelper.DefaultForegroundColorEscapeCode); // reset to default foreground color
        }

        if (background != ConsoleHelper.DefaultColor)
        {
            builder.Append(ConsoleHelper.DefaultBackgroundColorEscapeCode); // reset to the background color
        }
    }
}
