// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Base class of a log output which buffers logs and writes them later. Override <see cref="Output(LogEvent)"/> to store a log, and <see cref="FlushAsync(bool)"/> to write the stored logs.
/// </summary>
/// <remarks>
/// <see cref="LogUnit.FlushAsync()"/> and <see cref="LogUnit.FlushAndTerminateAsync()"/> call <see cref="FlushAsync(bool)"/> of all the instances of this class. Writing the logs regularly is the task of the derived class.
/// </remarks>
public abstract class BufferedLogOutput : ILogOutput
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BufferedLogOutput"/> class, and registers it in <see cref="LogUnit"/> to be flushed.
    /// </summary>
    /// <param name="logUnit">The log unit, which is injected by the DI container.</param>
    public BufferedLogOutput(LogUnit logUnit)
    {
        logUnit.RegisterFlushTarget(this);
    }

    /// <summary>
    /// Writes the buffered logs.
    /// </summary>
    /// <param name="terminate"><see langword="false"/> to write the logs which are currently buffered. <see langword="true"/> at the end of the application, to write all the logs, stop the background processing and discard later logs.</param>
    /// <returns>The number of logs taken from the buffer.</returns>
    public abstract Task<int> FlushAsync(bool terminate);

    /// <summary>
    /// Stores a log in the buffer. Always override this method, because the base implementation throws <see cref="NotImplementedException"/>.
    /// </summary>
    /// <param name="logEvent">The log.</param>
    public virtual void Output(LogEvent logEvent)
    {
        throw new NotImplementedException();
    }
}
