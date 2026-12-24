// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Reads from and writes to the console. Inject this service instead of using <see cref="Console"/>, so that the console can be replaced (e.g. in tests).
/// </summary>
/// <remarks>
/// The default implementation is <see cref="ConsoleService"/>. To replace it, register another one in <see cref="UnitBuilder.Configure(Action{IUnitConfigurationContext})"/>:
/// <c>context.AddSingleton&lt;IConsoleService, MyConsoleService&gt;()</c>. <see cref="ConsoleLogOutput"/> also writes the logs through this service.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// consoleService.WriteLine("Enter your name", ConsoleColor.Green);
/// var result = await consoleService.ReadLineAsync(cancellationToken);
/// if (result.IsSuccess)
/// {
///     consoleService.WriteLine($"Hello, {result.Text}");
/// }
/// ]]>
/// </code>
/// </example>
public interface IConsoleService
{
    /// <summary>
    /// Writes a message without a line terminator.
    /// </summary>
    /// <param name="message">The message. Nothing is written if it is <see langword="null"/> or empty.</param>
    /// <param name="color">The text color, which is used only for this message. It is ignored if <see cref="EnableColor"/> is <see langword="false"/>.</param>
    public void Write(string? message = default, ConsoleColor color = ConsoleHelper.DefaultColor);

    /// <summary>
    /// Writes a message without a line terminator.
    /// </summary>
    /// <param name="message">The message. Nothing is written if it is empty.</param>
    /// <param name="color">The text color, which is used only for this message. It is ignored if <see cref="EnableColor"/> is <see langword="false"/>.</param>
    public void Write(ReadOnlySpan<char> message, ConsoleColor color = ConsoleHelper.DefaultColor);

    /// <summary>
    /// Writes a message and a line terminator.
    /// </summary>
    /// <param name="message">The message. Only a line terminator is written if it is <see langword="null"/> or empty.</param>
    /// <param name="color">The text color, which is used only for this message. It is ignored if <see cref="EnableColor"/> is <see langword="false"/>.</param>
    public void WriteLine(string? message = default, ConsoleColor color = ConsoleHelper.DefaultColor);

    /// <summary>
    /// Writes a message and a line terminator.
    /// </summary>
    /// <param name="message">The message. Only a line terminator is written if it is empty.</param>
    /// <param name="color">The text color, which is used only for this message. It is ignored if <see cref="EnableColor"/> is <see langword="false"/>.</param>
    public void WriteLine(ReadOnlySpan<char> message, ConsoleColor color = ConsoleHelper.DefaultColor);

    /// <summary>
    /// Reads a line. Check the result before using the text, because this method does not throw when the input ends or is canceled.
    /// </summary>
    /// <param name="cancellationToken">The token which cancels the read operation.</param>
    /// <returns>
    /// A task which returns an <see cref="InputResult"/>:<br/>
    /// <see cref="InputResultKind.Success"/> and the text, which may be empty.<br/>
    /// <see cref="InputResultKind.Canceled"/> if <paramref name="cancellationToken"/> was canceled.<br/>
    /// <see cref="InputResultKind.Terminated"/> if the input has ended or failed.
    /// </returns>
    /// <remarks>
    /// To read in a loop, end the loop at any result other than <see cref="InputResultKind.Success"/>.
    /// </remarks>
    public Task<InputResult> ReadLineAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the next key, and blocks the calling thread until a key is pressed. Check <see cref="KeyAvailable"/> first to avoid blocking.
    /// </summary>
    /// <param name="intercept"><see langword="true"/> to not display the pressed key.</param>
    /// <returns>The pressed key, or the default value if the keyboard is not available (e.g. the input is redirected).</returns>
    public ConsoleKeyInfo ReadKey(bool intercept);

    /// <summary>
    /// Gets a value indicating whether a key press can be read immediately. It is <see langword="false"/> if the keyboard is not available.
    /// </summary>
    public bool KeyAvailable { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the <c>color</c> parameter of the write methods is used.
    /// </summary>
    /// <remarks>
    /// The colors of the logs are set separately with <see cref="SimpleLogFormatterOptions.EnableColor"/>.
    /// </remarks>
    public bool EnableColor { get; set; }
}
