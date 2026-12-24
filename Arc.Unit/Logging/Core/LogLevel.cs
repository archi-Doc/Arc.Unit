// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// The importance of a log. The values are ordered, so they can be compared (e.g. <c>logLevel >= LogLevel.Warning</c>).
/// </summary>
public enum LogLevel : byte
{
    /// <summary>
    /// Detailed information for debugging.
    /// </summary>
    Debug,

    /// <summary>
    /// Normal behavior. This is the default level.
    /// </summary>
    Information,

    /// <summary>
    /// Something unexpected happened, but the application can continue.
    /// </summary>
    Warning,

    /// <summary>
    /// A function failed. The application may or may not continue.
    /// </summary>
    Error,

    /// <summary>
    /// A critical error, after which the application cannot continue.
    /// </summary>
    Fatal,
}
