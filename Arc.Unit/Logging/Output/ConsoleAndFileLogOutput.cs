// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// A log output which writes the logs to both <see cref="ConsoleLogOutput"/> and <see cref="FileLogOutput{TOptions}"/> of <see cref="FileLogOutputOptions"/>.
/// </summary>
/// <remarks>
/// It has no options of its own. Set <see cref="ConsoleLogOutputOptions"/> and <see cref="FileLogOutputOptions"/>.
/// </remarks>
public class ConsoleAndFileLogOutput : ILogOutput
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleAndFileLogOutput"/> class.
    /// </summary>
    /// <param name="consoleLogOutput">The console output, which is injected by the DI container.</param>
    /// <param name="fileLogOutput">The file output, which is injected by the DI container.</param>
    public ConsoleAndFileLogOutput(ConsoleLogOutput consoleLogOutput, FileLogOutput<FileLogOutputOptions> fileLogOutput)
    {
        this.consoleLogOutput = consoleLogOutput;
        this.fileLogOutput = fileLogOutput;
    }

    /// <inheritdoc/>
    public void Output(LogEvent logEvent)
    {
        this.fileLogOutput.Output(logEvent); // First, since this only queues the log and is not affected by a console failure.
        this.consoleLogOutput.Output(logEvent);
    }

    private readonly ConsoleLogOutput consoleLogOutput;
    private readonly FileLogOutput<FileLogOutputOptions> fileLogOutput;
}
