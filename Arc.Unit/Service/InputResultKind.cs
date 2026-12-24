// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// The kinds of <see cref="InputResult"/>.
/// </summary>
public enum InputResultKind : byte
{
    /// <summary>
    /// The input was completed, or the user answered 'Yes'.
    /// </summary>
    Success = 0,

    /// <summary>
    /// The input was canceled by the cancellation token, or by the user (e.g. with the Esc key).
    /// </summary>
    Canceled = 1,

    /// <summary>
    /// No more input can be expected, because the input ended (e.g. the end of a redirected file) or failed, or because the application is terminating.
    /// </summary>
    /// <remarks>
    /// <see cref="ConsoleService"/> returns <see cref="Canceled"/>, not this value, if the token was canceled by a termination request (e.g. Ctrl+C).
    /// </remarks>
    Terminated = 2,

    /// <summary>
    /// The user answered 'No'. <see cref="ConsoleService"/> does not return this value. It is intended for services which ask a yes/no question.
    /// </summary>
    No = 3,
}
