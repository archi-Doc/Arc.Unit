// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// A log output which discards the logs.
/// </summary>
/// <remarks>
/// To disable logs, it is more efficient not to set an output, because <see cref="ILogger.GetWriter(LogLevel)"/> then returns <see langword="null"/> and the messages are not created.
/// </remarks>
public class EmptyLogOutput : ILogOutput
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EmptyLogOutput"/> class.
    /// </summary>
    public EmptyLogOutput()
    {
    }

    /// <inheritdoc/>
    public void Output(LogEvent logEvent)
    {
    }
}
