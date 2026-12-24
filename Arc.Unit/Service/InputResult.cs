// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// The result of <see cref="IConsoleService.ReadLineAsync(CancellationToken)"/>. Use <see cref="Text"/> if <see cref="IsSuccess"/> is <see langword="true"/>.
/// </summary>
public readonly struct InputResult
{
    /// <summary>
    /// The kind of the result.
    /// </summary>
    public readonly InputResultKind Kind;

    /// <summary>
    /// Gets the input text. It is an empty string if the input was not successful, or if the line was empty.
    /// </summary>
    public string Text => this.text ?? string.Empty;

    private readonly string? text;

    /// <summary>
    /// Initializes a new instance of the <see cref="InputResult"/> struct for a successful input.
    /// </summary>
    /// <param name="text">The input text.</param>
    public InputResult(string text)
    {
        this.Kind = InputResultKind.Success;
        this.text = text;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="InputResult"/> struct without text.
    /// </summary>
    /// <param name="kind">The kind of the result.</param>
    public InputResult(InputResultKind kind)
    {
        this.Kind = kind;
    }

    /// <summary>
    /// Gets a value indicating whether the input was successful, and <see cref="Text"/> can be used.
    /// </summary>
    public bool IsSuccess => this.Kind == InputResultKind.Success;

    /// <summary>
    /// Gets a value indicating whether the user answered 'No'.
    /// </summary>
    public bool IsNo => this.Kind == InputResultKind.No;

    /// <summary>
    /// Gets a value indicating whether the input was canceled.
    /// </summary>
    public bool IsCanceled => this.Kind == InputResultKind.Canceled;

    /// <summary>
    /// Gets a value indicating whether the input ended or failed, and no more input can be expected.
    /// </summary>
    public bool IsTerminated => this.Kind == InputResultKind.Terminated;

    /// <summary>
    /// Gets the input text, or the name of <see cref="Kind"/> if the input was not successful.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString()
    {
        if (this.IsSuccess)
        {
            return this.Text;
        }
        else
        {
            return this.Kind.ToString();
        }
    }
}
