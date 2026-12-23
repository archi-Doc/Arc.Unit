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
        var count = 0;
        while (!worker.queue.WaitForTermination(worker, count < MaxFlush ? BufferingTimeInMilliseconds : 0))
        {// If the batch is full, the remaining logs are written without waiting.
            count = worker.Flush(false, out _);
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
        if (!this.flushLock.IsHeldByCurrentThread)
        {// Otherwise, the console service called this method while writing a log, and the caller writes the remaining logs.
            lock (this.flushLock)
            {
                count = this.WriteLogs(terminate ? int.MaxValue : MaxFlush, ref exception); // Flush all the queued logs on termination.
            }
        }

        if (terminate)
        {
            this.RequestTermination();
        }

        return count;
    }

    private int WriteLogs(int maxCount, ref Exception? exception)
    {
        var formatter = this.consoleLogOutput.Formatter;
        var count = 0;
        while (count < maxCount)
        {
            var logs = this.queue.Dequeue(maxCount - count);
            if (logs.IsEmpty)
            {
                break;
            }

            count += logs.Length;
            foreach (ref readonly var logEvent in logs)
            {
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

        return count;
    }
}
