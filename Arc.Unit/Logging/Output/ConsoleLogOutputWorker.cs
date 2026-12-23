// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using Arc.Threading;

namespace Arc.Unit;

/// <summary>
/// Background worker which writes the buffered logs of <see cref="ConsoleLogOutput"/> to the console.
/// </summary>
internal sealed class ConsoleLogOutputWorker : TaskCore
{
    private const int MaxFlush = 1_000;
    private const int BufferingTimeInMilliseconds = 40;

    private readonly ConsoleLogOutput consoleLogOutput;
    private readonly LogEventQueue queue = new();
    private readonly Lock flushLock = new();

    public ConsoleLogOutputWorker(ExecutionRoot root, ConsoleLogOutput consoleLogOutput)
        : base(LogUnit.GetGroup(root), Process, ExecutionCoreOptions.DelayedStart)
    {
        this.consoleLogOutput = consoleLogOutput;
        this.SendSignal(ExecutionSignal.Start);
    }

    public static Task Process(TaskCore obj)
    {// This method occupies the dedicated thread of TaskCore: Waiting does not allocate, and a slow console does not block the thread pool.
        var worker = (ConsoleLogOutputWorker)obj;
        while (!LogUnit.WaitForTermination(worker, BufferingTimeInMilliseconds))
        {
            worker.Flush(false, out _);
        }

        worker.Flush(true, out _); // Flush the remaining logs.
        return Task.CompletedTask;
    }

    public void Add(in LogEvent logEvent, int maxQueueLength)
    {
        this.queue.Enqueue(in logEvent, maxQueueLength);
    }

    public Task<int> FlushAsync(bool terminate)
    {
        var count = this.Flush(terminate, out var exception);
        return exception is null ? Task.FromResult(count) : Task.FromException<int>(exception);
    }

    private int Flush(bool terminate, out Exception? exception)
    {
        if (terminate)
        {
            this.queue.Complete();
        }

        var count = 0;
        exception = null;
        var maxFlush = terminate ? int.MaxValue : MaxFlush; // Flush all the queued logs on termination.
        var formatter = this.consoleLogOutput.Formatter;
        lock (this.flushLock)
        {
            while (count < maxFlush && this.queue.TryDequeue(out var logEvent))
            {
                count++;
                try
                {
                    // Console output might cause unexpected exceptions after the console window is closed (IConsoleService handles them).
                    formatter.FormatAndWriteLine(logEvent.LogService.ConsoleService, in logEvent);
                }
                catch (Exception ex)
                {// Continue with the remaining logs, and report the first exception to the caller.
                    exception ??= ex;
                }
            }
        }

        if (terminate)
        {
            this.RequestTermination();
        }

        return count;
    }
}
