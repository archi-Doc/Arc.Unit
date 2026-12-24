// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// An <see cref="IConsoleService"/> which discards all the output, and returns an empty line immediately for each read.
/// </summary>
/// <remarks>
/// Register it to run an application without a console: <c>context.AddSingleton&lt;IConsoleService, EmptyConsoleService&gt;()</c>.<br/>
/// A loop which reads until the end of the input does not end, because <see cref="ReadLineAsync(CancellationToken)"/> returns <see cref="InputResultKind.Success"/> until the token is canceled.
/// </remarks>
public sealed class EmptyConsoleService : IConsoleService
{
    private static readonly Task<InputResult> EmptyInput = Task.FromResult(new InputResult(InputResultKind.Success));
    private static readonly Task<InputResult> CanceledInput = Task.FromResult(new InputResult(InputResultKind.Canceled));

    /// <inheritdoc/>
    public bool KeyAvailable => false;

    /// <inheritdoc/>
    public bool EnableColor { get; set; }

    /// <inheritdoc/>
    public ConsoleKeyInfo ReadKey(bool intercept)
    {
        return default;
    }

    /// <inheritdoc/>
    public Task<InputResult> ReadLineAsync(CancellationToken cancellationToken = default)
    {
        return cancellationToken.IsCancellationRequested ? CanceledInput : EmptyInput;
    }

    /// <inheritdoc/>
    public void Write(string? message = null, ConsoleColor color = ConsoleHelper.DefaultColor)
    {
    }

    /// <inheritdoc/>
    public void Write(ReadOnlySpan<char> message, ConsoleColor color = ConsoleHelper.DefaultColor)
    {
    }

    /// <inheritdoc/>
    public void WriteLine(string? message = null, ConsoleColor color = ConsoleHelper.DefaultColor)
    {
    }

    /// <inheritdoc/>
    public void WriteLine(ReadOnlySpan<char> message, ConsoleColor color = ConsoleHelper.DefaultColor)
    {
    }
}
