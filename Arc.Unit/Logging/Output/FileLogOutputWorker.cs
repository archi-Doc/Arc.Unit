// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System;
using System.Buffers;
using System.Globalization;
using System.Runtime.ExceptionServices;
using Arc.Threading;
using Utf8StringInterpolation;

namespace Arc.Unit;

/// <summary>
/// Background worker which writes the buffered logs of <see cref="FileLogOutput{TOptions}"/> to a file, and limits the log capacity.
/// </summary>
internal sealed class FileLogOutputWorker : TaskCore
{
    private const int MaxFlush = 10_000;
    private const int LimitLogThreshold = 10_000;
    private const int LimitLogIntervalInMilliseconds = 10 * 60 * 1_000;
    private const int IntervalInMilliseconds = 1_000;
    private const int MaxIdleBufferCapacity = 1024 * 1024;
    private const int MaxPendingBytes = 4 * 1024 * 1024;
    private const int MaxRetries = 5;
    private const int RetryIntervalInMilliseconds = 50;

    private readonly SimpleLogFormatter formatter;
    private readonly LogEventQueue queue = new();
    private readonly SemaphoreSlim semaphore = new(1, 1);
    private readonly string basePath;
    private readonly string baseFile;
    private readonly string baseExtension;
    private readonly long maxCapacity;
    private readonly Lock pathLock = new();
    private readonly string directoryPath;
    private ArrayBufferWriter<byte> buffer = new();
    private DateTime pathDate;
    private string? currentPath;
    private long nextLimitLogTime; // The first flush limits the log capacity.
    private int limitLogCount;
    private bool isBatchFull;

    public FileLogOutputWorker(ExecutionRoot root, FileLogOutputOptions options)
        : base(LogUnit.GetGroup(root), Process, ExecutionCoreOptions.DelayedStart)
    {
        this.formatter = new(options.FormatterOptions);

        this.maxCapacity = (long)options.MaxLogCapacityInMegabytes * 1_000_000;
        var fullPath = options.FilePath;
        var fileName = Path.GetFileName(fullPath);
        var idx = fileName.LastIndexOf('.'); // "TestLog.txt" -> 7
        if (idx >= 0)
        {
            idx += fullPath.Length - fileName.Length;
            this.basePath = fullPath.Substring(0, idx);
            this.baseExtension = fullPath.Substring(idx);
        }
        else
        {
            this.basePath = fullPath;
            this.baseExtension = string.Empty;
        }

        this.baseFile = Path.GetFileName(this.basePath);
        this.directoryPath = Path.GetDirectoryName(this.basePath) ?? string.Empty;
        if (options.ClearLogsAtStartup)
        {
            this.LimitLogs(true);
        }
    }

    public static Task Process(TaskCore obj)
    {// This method occupies the dedicated thread of TaskCore: Waiting does not allocate.
        var worker = (FileLogOutputWorker)obj;
        bool terminate;
        do
        {
            terminate = worker.queue.WaitForTermination(worker, worker.isBatchFull ? 0 : IntervalInMilliseconds); // True: Flush the remaining logs and exit.
            try
            {
                worker.FlushAsync(terminate).GetAwaiter().GetResult();
            }
            catch
            {// A failed log must not stop the worker. The exception is reported only by an explicit flush.
            }
        }
        while (!terminate);

        return Task.CompletedTask;
    }

    public void Add(in LogEvent logEvent, int maxQueueLength = 0)
    {
        this.queue.Enqueue(in logEvent, maxQueueLength);
    }

    public async Task<int> FlushAsync(bool terminate)
    {
        await this.semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            if (terminate)
            {
                this.queue.Complete();
            }

            var total = 0;
            var retries = terminate ? MaxRetries : 0; // There is no next flush on termination.
            Exception? exception = null;
            while (true)
            {
                var count = this.DequeueUtf8(ref exception);
                total += count;
                this.LimitLogsPeriodically(count, terminate); // Before writing, so that the new logs remain even if the current file is deleted.
                if (!await this.TryWriteBufferAsync().ConfigureAwait(false))
                {// The file is probably being used by another program. The logs remain in the buffer, and are written with the next batch.
                    if (retries > 0)
                    {
                        retries--;
                        await Task.Delay(RetryIntervalInMilliseconds).ConfigureAwait(false);
                        continue;
                    }
                    else if (terminate || this.buffer.WrittenCount > MaxPendingBytes)
                    {// The file might never become writable: Discard the logs to limit the memory usage and the time to terminate.
                        this.buffer = new();
                    }
                }

                if (!terminate || count < MaxFlush)
                {// Flush all the queued logs on termination.
                    break;
                }
            }

            this.isBatchFull = total >= MaxFlush && this.buffer.WrittenCount == 0; // The worker writes the remaining logs without waiting (unless the file is locked).
            if (exception is not null)
            {// The other logs have been written.
                ExceptionDispatchInfo.Throw(exception);
            }

            return total;
        }
        finally
        {
            this.semaphore.Release();
            if (terminate)
            {// The worker must terminate even if the flush fails, otherwise ExecutionRoot.WaitForTerminationAsync() never completes.
                this.RequestTermination();
            }
        }
    }

    internal string GetCurrentPath()
    {// The invariant culture is required, so that the file name does not depend on the current culture/calendar.
        lock (this.pathLock)
        {
            var today = DateTime.UtcNow.Date;
            if (this.currentPath is null || this.pathDate != today)
            {
                Span<char> date = stackalloc char[8];
                today.TryFormat(date, out var written, "yyyyMMdd", CultureInfo.InvariantCulture);
                this.currentPath = string.Concat(this.basePath, date.Slice(0, written), this.baseExtension);
                this.pathDate = today;
            }

            return this.currentPath;
        }
    }

    internal void LimitLogs(bool removeAll)
    {
        this.semaphore.Wait();
        try
        {
            this.LimitLogsCore(removeAll);
        }
        finally
        {
            this.semaphore.Release();
        }
    }

    /// <summary>
    /// Limits the log capacity in the first flush, and then every 10 minutes or 10,000 logs, while the flush semaphore is held.
    /// </summary>
    /// <param name="count">The number of logs to be added.</param>
    /// <param name="terminate"><see langword="true"/> if the worker is terminating. The capacity is not checked when there are no logs to write.</param>
    private void LimitLogsPeriodically(int count, bool terminate)
    {
        this.limitLogCount += count;
        var now = Environment.TickCount64;
        if ((now < this.nextLimitLogTime && this.limitLogCount < LimitLogThreshold) ||
            (terminate && this.buffer.WrittenCount == 0))
        {
            return;
        }

        this.nextLimitLogTime = now + LimitLogIntervalInMilliseconds;
        this.limitLogCount = 0;
        this.LimitLogsCore(false);
    }

    private void LimitLogsCore(bool removeAll)
    {
        long capacity = this.buffer.WrittenCount; // The logs to be written are included.
        List<(string Path, long Size)> files = new();
        try
        {
            foreach (var x in Directory.EnumerateFiles(this.directoryPath, this.baseFile + "*" + this.baseExtension, SearchOption.TopDirectoryOnly))
            {
                var name = Path.GetFileName(x).AsSpan();
                if (name.Length == this.baseFile.Length + 8 + this.baseExtension.Length &&
                    name.StartsWith(this.baseFile, StringComparison.Ordinal) &&
                    name.EndsWith(this.baseExtension, StringComparison.Ordinal) &&
                    DateOnly.TryParseExact(name.Slice(this.baseFile.Length, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                {
                    try
                    {
                        var size = new FileInfo(x).Length;
                        files.Add((x, size));
                        capacity += size;
                    }
                    catch
                    {
                    }
                }
            }
        }
        catch
        {
            return;
        }

        files.Sort(static (left, right) => StringComparer.Ordinal.Compare(left.Path, right.Path));
        foreach (var x in files)
        {// Delete the old logs (the file name contains the date, so the list is sorted in chronological order).
            if (!removeAll && capacity <= this.maxCapacity)
            {
                break;
            }

            if (PathHelper.TryDeleteFile(x.Path))
            {
                capacity -= x.Size;
            }
        }
    }

    /// <summary>
    /// Writes the buffer to the log file and clears it while the flush semaphore is held.
    /// </summary>
    /// <returns><see langword="true"/> if the buffer has been written; <see langword="false"/> if the file could not be written and the logs remain in the buffer.</returns>
    private async Task<bool> TryWriteBufferAsync()
    {
        if (this.buffer.WrittenCount > 0)
        {
            if (this.directoryPath.Length > 0)
            {
                PathHelper.TryCreateDirectory(this.directoryPath);
            }

            if (!await PathHelper.TryAppendAllBytesAsync(this.GetCurrentPath(), this.buffer.WrittenMemory).ConfigureAwait(false))
            {
                return false;
            }
        }

        if (this.buffer.Capacity > MaxIdleBufferCapacity && this.buffer.WrittenCount < this.buffer.Capacity / 4)
        {// Release the large buffer when it is no longer needed (it is reused while many logs are being written).
            this.buffer = new();
        }
        else
        {
            this.buffer.ResetWrittenCount();
        }

        return true;
    }

    /// <summary>
    /// Formats one batch and appends it to the reusable buffer while the flush semaphore is held.
    /// </summary>
    /// <param name="exception">Receives the first formatting exception.</param>
    /// <returns>The number of dequeued logs.</returns>
    private int DequeueUtf8(ref Exception? exception)
    {
        var writer = new Utf8StringWriter<ArrayBufferWriter<byte>>(this.buffer);
        var count = 0;
        while (count < MaxFlush)
        {
            var logs = this.queue.Dequeue(MaxFlush - count);
            if (logs.IsEmpty)
            {
                break;
            }

            count += logs.Length;
            foreach (ref readonly var logEvent in logs)
            {
                try
                {
                    this.formatter.FormatUtf8(ref writer, logEvent);
                }
                catch (Exception ex)
                {// An invalid format string: Complete the line with the message, so that neither this log nor the others are lost.
                    exception ??= ex;
                    writer.Append(logEvent.Message);
                    writer.AppendLine();
                }
            }
        }

        writer.Flush();
        return count;
    }
}
