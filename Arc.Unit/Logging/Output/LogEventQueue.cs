// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using Arc.Threading;

namespace Arc.Unit;

/// <summary>
/// Passes logs from the producers to a background worker. It reuses the storage, and atomically enforces capacity and completion across producers.
/// </summary>
internal sealed class LogEventQueue
{
    private const int BatchSize = 128;
    private const int MaxWakeupThreshold = 1_000;
    private const int MaxIdleCapacity = 4 * 1024;

    private readonly Lock syncObject = new();
    private readonly Queue<LogEvent> queue = new();
    private readonly LogEvent[] batch = new LogEvent[BatchSize];
    private readonly WaitHandle[] waitHandles = new WaitHandle[2]; // Termination, wakeup
    private readonly AutoResetEvent wakeup = new(false); // Not disposed, since producers may set it at any time.
    private int batchCount;
    private bool completed;

    /// <summary>
    /// Adds a log. The worker is woken up when the queue becomes half full or holds more than 1,000 logs, so that logs are not dropped while it is waiting.
    /// </summary>
    /// <param name="logEvent">The log event.</param>
    /// <param name="maxQueue">The capacity (zero or negative means unlimited). The log is dropped when the queue is full or completed.</param>
    internal void Enqueue(in LogEvent logEvent, int maxQueue)
    {
        lock (this.syncObject)
        {
            var count = this.queue.Count;
            if (this.completed || (maxQueue > 0 && count >= maxQueue))
            {
                return;
            }

            this.queue.Enqueue(logEvent);
            if (count != (maxQueue > 0 ? Math.Min(maxQueue / 2, MaxWakeupThreshold) : MaxWakeupThreshold))
            {
                return;
            }
        }

        this.wakeup.Set();
    }

    /// <summary>
    /// Takes out the oldest logs under a single lock. Only one thread at a time can call this method.
    /// </summary>
    /// <param name="maxCount">The maximum number of logs.</param>
    /// <returns>The logs, which are valid until the next call (empty if there are no logs in the queue).</returns>
    internal ReadOnlySpan<LogEvent> Dequeue(int maxCount)
    {
        int count;
        lock (this.syncObject)
        {
            count = Math.Min(this.queue.Count, Math.Min(maxCount, BatchSize));
            for (var i = 0; i < count; i++)
            {
                this.batch[i] = this.queue.Dequeue();
            }
        }

        if (count < this.batchCount)
        {// Release the previous logs which have not been overwritten.
            Array.Clear(this.batch, count, this.batchCount - count);
        }

        this.batchCount = count;
        return new(this.batch, 0, count);
    }

    internal void Complete()
    {
        lock (this.syncObject)
        {
            this.completed = true;
        }
    }

    /// <summary>
    /// Blocks the dedicated thread of the worker without allocation, until the time elapses, <see cref="Enqueue"/> wakes it up, or the termination is requested.
    /// </summary>
    /// <param name="worker">The worker.</param>
    /// <param name="milliseconds">The time to wait in milliseconds.</param>
    /// <returns><see langword="true"/> if the worker must flush the remaining logs and exit.</returns>
    internal bool WaitForTermination(TaskCore worker, int milliseconds)
    {
        int index;
        try
        {
            this.waitHandles[0] = worker.CancellationToken.WaitHandle;
            this.waitHandles[1] = this.wakeup;
            index = WaitHandle.WaitAny(this.waitHandles, milliseconds);
        }
        catch (ObjectDisposedException)
        {// Another thread disposed the worker while it was writing logs.
            return true;
        }

        if (index == WaitHandle.WaitTimeout && milliseconds > 0)
        {// Only a few logs were added during the interval.
            this.ReleaseLargeStorage();
        }

        return index == 0;
    }

    private void ReleaseLargeStorage()
    {
        lock (this.syncObject)
        {
            if (this.queue.Capacity > MaxIdleCapacity)
            {
                this.queue.TrimExcess();
            }
        }
    }
}
