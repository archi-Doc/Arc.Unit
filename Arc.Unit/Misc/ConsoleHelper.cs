// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Escape sequences (ANSI/VT100) for the console, and conversion between them and <see cref="ConsoleColor"/>.
/// </summary>
/// <remarks>
/// To write colored text, use the <c>color</c> parameter of <see cref="IConsoleService"/>. Use this class to compose your own sequences (e.g. cursor movement).
/// </remarks>
public static class ConsoleHelper
{
    /// <summary>
    /// The value which means "do not change the color".
    /// </summary>
    public const ConsoleColor DefaultColor = (ConsoleColor)(-1);

    /// <summary>
    /// The escape sequence which resets the foreground color and the bold attribute.
    /// </summary>
    public const string DefaultForegroundColorEscapeCode = "[39m[22m"; // reset to default foreground color

    /// <summary>
    /// The escape sequence which resets the background color.
    /// </summary>
    public const string DefaultBackgroundColorEscapeCode = "[49m"; // reset to the background color

    /// <summary>
    /// Extension properties of <see cref="InputResultKind"/>, which have the same names as the properties of <see cref="InputResult"/>.
    /// </summary>
    /// <param name="inputResultKind">The kind of the result.</param>
    extension(InputResultKind inputResultKind)
    {
        /// <summary>
        /// Gets a value indicating whether the kind is <see cref="InputResultKind.Success"/>.
        /// </summary>
        public bool IsSuccess => inputResultKind == InputResultKind.Success;

        /// <summary>
        /// Gets a value indicating whether the kind is <see cref="InputResultKind.No"/>.
        /// </summary>
        public bool IsNo => inputResultKind == InputResultKind.No;

        /// <summary>
        /// Gets a value indicating whether the kind is <see cref="InputResultKind.Canceled"/>.
        /// </summary>
        public bool IsCanceled => inputResultKind == InputResultKind.Canceled;

        /// <summary>
        /// Gets a value indicating whether the kind is <see cref="InputResultKind.Terminated"/>.
        /// </summary>
        public bool IsTerminated => inputResultKind == InputResultKind.Terminated;
    }

    /// <summary>
    /// Gets the line terminator of the platform (<see cref="Environment.NewLine"/>).
    /// </summary>
    public static ReadOnlySpan<char> NewLineSpan => Environment.NewLine;

    /// <summary>
    /// Gets the escape sequence which erases from the cursor to the end of the line.
    /// </summary>
    public static ReadOnlySpan<char> EraseToEndOfLineSpan => "[K";

    /// <summary>
    /// Gets the escape sequence which erases to the end of the line, followed by a line terminator.
    /// </summary>
    public static ReadOnlySpan<char> EraseToEndOfLineAndNewLineSpan => Environment.NewLine == "\r\n" ? "[K\r\n" : "[K\n";

    /// <summary>
    /// Gets the escape sequence which erases the entire line.
    /// </summary>
    public static ReadOnlySpan<char> EraseEntireLineSpan => "[2K";

    /// <summary>
    /// Gets the escape sequence which erases the entire line, followed by a line terminator.
    /// </summary>
    public static ReadOnlySpan<char> EraseEntireLineAndNewLineSpan => Environment.NewLine == "\r\n" ? "[2K\r\n" : "[2K\n";

    /// <summary>
    /// Gets the escape sequence which resets all the display attributes.
    /// </summary>
    public static ReadOnlySpan<char> ResetAttributesSpan => "[0m";

    /// <summary>
    /// Gets the escape sequence which saves the cursor position.
    /// </summary>
    public static ReadOnlySpan<char> SaveCursorSpan => "[s";

    /// <summary>
    /// Gets the escape sequence which restores the saved cursor position.
    /// </summary>
    public static ReadOnlySpan<char> RestoreCursorSpan => "[u";

    /// <summary>
    /// Gets the escape sequence which hides the cursor.
    /// </summary>
    public static ReadOnlySpan<char> HideCursorSpan => "[?25l";

    /// <summary>
    /// Gets the escape sequence which shows the cursor.
    /// </summary>
    public static ReadOnlySpan<char> ShowCursorSpan => "[?25h";

    /// <summary>
    /// Gets the first part of the sequence which moves the cursor. Append the row and the column, starting from 1: <c>row;columnH</c>.
    /// </summary>
    public static ReadOnlySpan<char> CursorPositionPrefixSpan => "["; // "\e[n;mH

    /// <summary>
    /// Gets the escape sequence which moves the cursor to the upper left corner.
    /// </summary>
    public static ReadOnlySpan<char> MoveCursorHomeSpan => "[0;0H";

    /// <summary>
    /// Gets the escape sequence which sets the foreground color.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>The escape sequence, or <see cref="DefaultForegroundColorEscapeCode"/> for <see cref="DefaultColor"/>.</returns>
    public static string GetForegroundColorEscapeCode(ConsoleColor color)
    {
        return color switch
        {
            ConsoleColor.Black => "[30m",
            ConsoleColor.DarkRed => "[31m",
            ConsoleColor.DarkGray => "[90m",
            ConsoleColor.DarkGreen => "[32m",
            ConsoleColor.DarkYellow => "[33m",
            ConsoleColor.DarkBlue => "[34m",
            ConsoleColor.DarkMagenta => "[35m",
            ConsoleColor.DarkCyan => "[36m",
            ConsoleColor.Gray => "[37m",
            ConsoleColor.Red => "[1m[31m",
            ConsoleColor.Green => "[1m[32m",
            ConsoleColor.Yellow => "[1m[33m",
            ConsoleColor.Blue => "[1m[34m",
            ConsoleColor.Magenta => "[1m[35m",
            ConsoleColor.Cyan => "[1m[36m",
            ConsoleColor.White => "[1m[37m",
            _ => DefaultForegroundColorEscapeCode,
        };
    }

    /// <summary>
    /// Gets the escape sequence which sets the background color.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>The escape sequence, or <see cref="DefaultBackgroundColorEscapeCode"/> for <see cref="DefaultColor"/>.</returns>
    public static string GetBackgroundColorEscapeCode(ConsoleColor color)
    {
        return color switch
        {
            ConsoleColor.Black => "[40m",
            ConsoleColor.DarkRed => "[41m",
            ConsoleColor.DarkGreen => "[42m",
            ConsoleColor.DarkYellow => "[43m",
            ConsoleColor.DarkBlue => "[44m",
            ConsoleColor.DarkMagenta => "[45m",
            ConsoleColor.DarkCyan => "[46m",
            ConsoleColor.Gray => "[47m",
            ConsoleColor.DarkGray => "[100m",
            ConsoleColor.Red => "[101m",
            ConsoleColor.Green => "[102m",
            ConsoleColor.Yellow => "[103m",
            ConsoleColor.Blue => "[104m",
            ConsoleColor.Magenta => "[105m",
            ConsoleColor.Cyan => "[106m",
            ConsoleColor.White => "[107m",
            _ => DefaultBackgroundColorEscapeCode,
        };
    }

    /// <summary>
    /// Converts the parameter of a color sequence (SGR) into a foreground color.
    /// </summary>
    /// <param name="code">The parameter (30-37, 39 or 90-97).</param>
    /// <param name="isBright"><see langword="true"/> if the bold attribute is set, which makes the colors 30-37 bright.</param>
    /// <param name="color">When this method returns, contains the color, or <see langword="null"/> if <paramref name="code"/> is 39 (the default color) or is not a foreground color.</param>
    /// <returns><see langword="true"/> if <paramref name="code"/> is a foreground color.</returns>
    public static bool TryGetForegroundColor(int code, bool isBright, out ConsoleColor? color)
    {
        color = code switch
        {
            30 => isBright ? ConsoleColor.DarkGray : ConsoleColor.Black,
            31 => isBright ? ConsoleColor.Red : ConsoleColor.DarkRed,
            32 => isBright ? ConsoleColor.Green : ConsoleColor.DarkGreen,
            33 => isBright ? ConsoleColor.Yellow : ConsoleColor.DarkYellow,
            34 => isBright ? ConsoleColor.Blue : ConsoleColor.DarkBlue,
            35 => isBright ? ConsoleColor.Magenta : ConsoleColor.DarkMagenta,
            36 => isBright ? ConsoleColor.Cyan : ConsoleColor.DarkCyan,
            37 => isBright ? ConsoleColor.White : ConsoleColor.Gray,
            90 => ConsoleColor.DarkGray,
            91 => ConsoleColor.Red,
            92 => ConsoleColor.Green,
            93 => ConsoleColor.Yellow,
            94 => ConsoleColor.Blue,
            95 => ConsoleColor.Magenta,
            96 => ConsoleColor.Cyan,
            97 => ConsoleColor.White,
            _ => null,
        };

        return color != null || code == 39;
    }

    /// <summary>
    /// Converts the parameter of a color sequence (SGR) into a background color.
    /// </summary>
    /// <param name="code">The parameter (40-47, 49 or 100-107).</param>
    /// <param name="color">When this method returns, contains the color, or <see langword="null"/> if <paramref name="code"/> is 49 (the default color) or is not a background color.</param>
    /// <returns><see langword="true"/> if <paramref name="code"/> is a background color.</returns>
    public static bool TryGetBackgroundColor(int code, out ConsoleColor? color)
    {
        color = code switch
        {
            40 => ConsoleColor.Black,
            41 => ConsoleColor.DarkRed,
            42 => ConsoleColor.DarkGreen,
            43 => ConsoleColor.DarkYellow,
            44 => ConsoleColor.DarkBlue,
            45 => ConsoleColor.DarkMagenta,
            46 => ConsoleColor.DarkCyan,
            47 => ConsoleColor.Gray,
            100 => ConsoleColor.DarkGray,
            101 => ConsoleColor.Red,
            102 => ConsoleColor.Green,
            103 => ConsoleColor.Yellow,
            104 => ConsoleColor.Blue,
            105 => ConsoleColor.Magenta,
            106 => ConsoleColor.Cyan,
            107 => ConsoleColor.White,
            _ => null,
        };

        return color != null || code == 49;
    }
}
