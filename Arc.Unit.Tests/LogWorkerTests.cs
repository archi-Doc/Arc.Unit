using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Arc.Threading;
using Microsoft.Extensions.DependencyInjection;

namespace Arc.Unit.Tests;

public sealed class LogWorkerTests : IDisposable
{
    private static readonly SimpleLogFormatterOptions PlainFormat = new(false) { TimestampFormat = null, EventIdFormat = null };

    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("arc-unit-test-");
    private readonly TestConsole console = new();

    public void Dispose() => this.directory.Delete(true);

    [Fact]
    public async Task BackgroundFlushContinuesAfterFailedLogs()
    {
        using var unit = this.CreateUnit<ConsoleAndFileLogOutput>(PlainFormat with { EventIdFormat = "Q" }); // An invalid format of the file output
        var logger = unit.Context.ServiceProvider.GetRequiredService<ILogger>();
        var path = GetFile(unit).GetCurrentPath();
        foreach (var x in new[] { 1, 2 })
        {// The console rejects 'failed', and the file formatter rejects the event id.
            logger.GetWriter()?.Write("failed", 1);
            logger.GetWriter()?.Write($"written-{x}");
            await WaitUntil(() => this.console.Lines.Count == x && File.Exists(path) && new FileInfo(path).Length > 0 && File.ReadAllLines(path).Length == x * 2);
        }

        Assert.Equal(["[INF] written-1", "[INF] written-2"], this.console.Lines);
        Assert.Equal(["[INF(failed", "[INF] written-1", "[INF(failed", "[INF] written-2"], await File.ReadAllLinesAsync(path));
    }

    [Fact]
    public async Task FailedTerminatingFlushDrainsLogsAndTerminatesWorkers()
    {
        var product = this.CreateUnit<ConsoleAndFileLogOutput>(PlainFormat with { EventIdFormat = "Q" }).Product;
        using var provider = (ServiceProvider)product.Context.ServiceProvider;
        var logger = provider.GetRequiredService<ILogger>();
        logger.GetWriter()?.Write("failed", 1);
        logger.GetWriter()?.Write("written");
        product.Context.ExecutionRoot.RequestTermination();
        await Record.ExceptionAsync(() => provider.GetRequiredService<LogUnit>().FlushAndTerminateAsync()); // No exception if the background workers have already handled the logs.
        Assert.True(await product.Context.ExecutionRoot.WaitForTerminationAsync(TimeSpan.FromSeconds(10), TerminationOptions.IncludeIndependent));
        Assert.Equal(["[INF] written"], this.console.Lines);
        Assert.Equal(["[INF(failed", "[INF] written"], await File.ReadAllLinesAsync(provider.GetRequiredService<FileLogOutput<FileLogOutputOptions>>().GetCurrentPath()));
    }

    [Fact]
    public async Task ExplicitFlushReportsFailureOfEachOutput()
    {
        using var unit = this.CreateUnit<ConsoleAndFileLogOutput>(PlainFormat with { EventIdFormat = "Q" });
        LogUnit.GetGroup(unit.Context.ExecutionRoot).RequestTermination(); // The background workers do not start, so that only the explicit flush handles the logs.
        var logger = unit.Context.ServiceProvider.GetRequiredService<ILogger>();
        logger.GetWriter()?.Write("failed", 1);
        logger.GetWriter()?.Write("failed", 2);
        logger.GetWriter()?.Write("written");
        var task = unit.Context.ServiceProvider.GetRequiredService<LogUnit>().FlushAsync();
        await Assert.ThrowsAnyAsync<Exception>(() => task);
        Assert.Equal([typeof(IOException), typeof(FormatException)], task.Exception!.InnerExceptions.Select(x => x.GetType()));
        Assert.Equal(["[INF] written"], this.console.Lines);
        Assert.Equal(["[INF(failed", "[INF(failed", "[INF] written"], await File.ReadAllLinesAsync(GetFile(unit).GetCurrentPath()));
    }

    [Fact]
    public async Task OutputsCreatedAfterTerminationTerminateTheirWorkers()
    {
        using var unit = this.CreateUnit<ConsoleAndFileLogOutput>(PlainFormat);
        unit.Context.ExecutionRoot.RequestTermination();
        await unit.Context.ServiceProvider.GetRequiredService<LogUnit>().FlushAndTerminateAsync();
        unit.Context.ServiceProvider.GetRequiredService<ILogger>().GetWriter()?.Write("late"); // The outputs are created here.
        Assert.True(await unit.Context.ExecutionRoot.WaitForTerminationAsync(TimeSpan.FromSeconds(10), TerminationOptions.IncludeIndependent));
        Assert.Empty(this.console.Lines);
        Assert.False(File.Exists(GetFile(unit).GetCurrentPath()));
    }

    [Fact]
    public async Task WorkerDisposedWhileWritingFlushesRemainingLogs()
    {
        const int Count = 1_500; // More logs than a normal flush writes.
        using var unit = this.CreateUnit<ConsoleLogOutput>(PlainFormat);
        var logger = unit.Context.ServiceProvider.GetRequiredService<ILogger>();
        logger.GetWriter()?.Write("blocked");
        Assert.True(this.console.Entered.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        for (var i = 0; i < Count; i++)
        {
            logger.GetWriter()?.Write("x");
        }

        var worker = Assert.IsType<ConsoleLogOutputWorker>(Assert.Single(LogUnit.GetGroup(unit.Context.ExecutionRoot).GetChildren()));
        worker.Dispose();
        this.console.Gate.Set();
        await worker.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(1 + Count, this.console.Lines.Count);
    }

    [Fact]
    public async Task ConsoleBacklogIsWrittenWithoutWaitingBetweenBatches()
    {
        const int Count = 200_000; // 200 batches
        using var unit = this.CreateUnit<ConsoleLogOutput>(PlainFormat);
        var logger = unit.Context.ServiceProvider.GetRequiredService<ILogger>();
        logger.GetWriter()?.Write("blocked");
        Assert.True(this.console.Entered.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        for (var i = 0; i < Count; i++)
        {
            logger.GetWriter()?.Write("x");
        }

        var start = Stopwatch.GetTimestamp();
        this.console.Gate.Set();
        await WaitUntil(() => this.console.Lines.Count == 1 + Count);
        Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(4)); // It would take 8 seconds, if the worker waited 40 ms per batch.
    }

    [Fact]
    public async Task FileBacklogIsWrittenWithoutWaitingBetweenBatches()
    {
        const int Count = 100_000; // 10 batches
        var worker = this.CreateFileWorker("Log.txt");
        var path = worker.GetCurrentPath();
        for (var i = 0; i < Count; i++)
        {
            worker.Add(CreateEvent("x"));
        }

        var start = Stopwatch.GetTimestamp();
        worker.SendSignal(ExecutionSignal.Start);
        await WaitUntil(() => new FileInfo(path) is { Exists: true } file && file.Length == Count * (long)("[INF] x" + Environment.NewLine).Length);
        Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(5)); // It would take 9 seconds, if the worker waited a second per batch.
        worker.RequestTermination();
        await worker.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FileWorkerIsWokenUpBeforeQueueIsFull()
    {
        const int Rounds = 40;
        const int Half = 50; // The worker is woken up when the queue holds more logs than this.
        using var unit = this.CreateUnit<FileLogOutput<FileLogOutputOptions>>(PlainFormat, fileQueue: Half * 2);
        var logger = unit.Context.ServiceProvider.GetRequiredService<ILogger>();
        var path = GetFile(unit).GetCurrentPath();
        var stopwatch = Stopwatch.StartNew();
        for (var i = 0; i < Rounds; i++)
        {// At most half of the queue is used here, so that no logs are dropped.
            for (var j = 0; j < Half; j++)
            {
                logger.GetWriter()?.Write("x");
            }

            await WaitUntil(() => i == 0 || (new FileInfo(path) is { Exists: true } file && file.Length >= i * (long)Half * ("[INF] x" + Environment.NewLine).Length));
        }

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(Rounds / 4)); // It would take a second per two rounds, if the worker waited for the interval.
        await unit.Context.ServiceProvider.GetRequiredService<LogUnit>().FlushAndTerminateAsync();
        Assert.Equal(Rounds * Half, (await File.ReadAllLinesAsync(path)).Length);
    }

    [Theory]
    [InlineData(1_000, 501)]
    [InlineData(1, 1)]
    [InlineData(100_000, 1_001)]
    [InlineData(0, 1_001)] // Unlimited
    public void QueueWakesWorkerUpWhenHalfFull(int maxQueue, int count)
    {
        var worker = this.CreateFileWorker("Log.txt");
        var queue = new LogEventQueue();
        for (var i = 0; i < count; i++)
        {
            var stopwatch = Stopwatch.StartNew();
            Assert.False(queue.WaitForTermination(worker, i == 0 ? 50 : 0));
            Assert.True(i != 0 || stopwatch.ElapsedMilliseconds >= 40); // Not woken up yet.
            queue.Enqueue(CreateEvent("x"), maxQueue);
        }

        var start = Stopwatch.GetTimestamp();
        Assert.False(queue.WaitForTermination(worker, 10_000));
        Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(5));
        worker.RequestTermination();
        Assert.True(queue.WaitForTermination(worker, 10_000));
        worker.Dispose();
        Assert.True(queue.WaitForTermination(worker, 10_000));
    }

    [Fact]
    public void QueueReturnsLogsInOrderAndReleasesThem()
    {
        var queue = new LogEventQueue();
        var expected = 0L;
        for (var i = 0; i < 300; i++)
        {
            queue.Enqueue(new(null!, typeof(DefaultLogSource), LogLevel.Information, i, ""), 0);
        }

        foreach (var maxCount in new[] { 1, 0, 200, 50, int.MaxValue, 1 })
        {
            var logs = queue.Dequeue(maxCount);
            Assert.InRange(logs.Length, 0, maxCount);
            foreach (var x in logs)
            {
                Assert.Equal(expected++, x.EventId);
            }
        }

        Assert.Equal(300, expected);
        var message = EnqueueAndDequeue(queue);
        Assert.True(queue.Dequeue(1).IsEmpty);
        GC.Collect();
        Assert.False(message.IsAlive);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference EnqueueAndDequeue(LogEventQueue queue)
        {
            var message = new string('x', 10);
            queue.Enqueue(CreateEvent(message), 0);
            Assert.Same(message, queue.Dequeue(1)[0].Message);
            return new(message);
        }
    }

    [Fact]
    public void LargeQueueStorageIsReleasedWhenIdle()
    {
        var worker = this.CreateFileWorker("Log.txt");
        var queue = new LogEventQueue();
        var storage = (Queue<LogEvent>)typeof(LogEventQueue).GetField("queue", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(queue)!;
        for (var i = 0; i < 10_000; i++)
        {
            queue.Enqueue(CreateEvent("x"), 0);
        }

        while (!queue.Dequeue(int.MaxValue).IsEmpty)
        {
        }

        Assert.False(queue.WaitForTermination(worker, 1)); // Woken up by the logs above.
        Assert.False(queue.WaitForTermination(worker, 0));
        Assert.True(storage.Capacity >= 10_000); // Logs are still being written.
        Assert.False(queue.WaitForTermination(worker, 1));
        Assert.Equal(0, storage.Capacity);
    }

    [Fact]
    public async Task ConsoleServiceCanFlushLogsWhileWriting()
    {
        using var unit = this.CreateUnit<ConsoleLogOutput>(PlainFormat);
        LogUnit.GetGroup(unit.Context.ExecutionRoot).RequestTermination(); // Only the explicit flush handles the logs.
        var logUnit = unit.Context.ServiceProvider.GetRequiredService<LogUnit>();
        var logger = unit.Context.ServiceProvider.GetRequiredService<ILogger>();
        var nested = new List<bool>();
        this.console.Written = _ => nested.Add(logUnit.FlushConsoleAsync().IsCompletedSuccessfully);
        for (var i = 0; i < 300; i++)
        {
            logger.GetWriter()?.Write(i.ToString());
        }

        await logUnit.FlushConsoleAsync();
        Assert.Equal(Enumerable.Range(0, 300).Select(x => $"[INF] {x}"), this.console.Lines);
        Assert.Equal(300, nested.Count(x => x));
    }

    [Fact]
    public async Task ConsoleFailureDoesNotLoseFileLog()
    {
        using var unit = this.CreateUnit<ConsoleAndFileLogOutput>(PlainFormat, buffered: false);
        var logger = unit.Context.ServiceProvider.GetRequiredService<ILogger>();
        Assert.Throws<IOException>(() => logger.GetWriter()?.Write("failed"));
        await GetFile(unit).FlushAsync(false);
        Assert.Equal(["[INF] failed"], await File.ReadAllLinesAsync(GetFile(unit).GetCurrentPath()));
    }

    [Fact]
    public async Task NormalFlushDeletesOldestFilesOverCapacity()
    {
        var worker = this.CreateFileWorker("Log.txt");
        await File.WriteAllBytesAsync(Path.Combine(this.directory.FullName, "Log20200101.txt"), new byte[10]);
        await File.WriteAllBytesAsync(Path.Combine(this.directory.FullName, "Log20200102.txt"), new byte[999_900]);
        await File.WriteAllBytesAsync(Path.Combine(this.directory.FullName, "Log20200103.txt"), new byte[1_000]);
        worker.Add(CreateEvent(new string('x', 200)));
        await worker.FlushAsync(false);
        Assert.Equal(["Log20200103.txt", Path.GetFileName(worker.GetCurrentPath())], this.directory.GetFiles().Select(x => x.Name).Order());
    }

    [Fact]
    public async Task TerminatingFlushDeletesOldestFilesOverCapacity()
    {// The worker of a short-lived process terminates before the first normal flush.
        await File.WriteAllBytesAsync(Path.Combine(this.directory.FullName, "Log20200101.txt"), new byte[1_000_000]);
        await File.WriteAllBytesAsync(Path.Combine(this.directory.FullName, "Log20200102.txt"), new byte[999_990]);
        var worker = this.CreateFileWorker("Log.txt");
        await worker.FlushAsync(true); // No logs
        Assert.Equal(2, this.directory.GetFiles().Length);

        worker = this.CreateFileWorker("Log.txt");
        worker.Add(CreateEvent("last"));
        await worker.FlushAsync(true);
        Assert.Equal([Path.GetFileName(worker.GetCurrentPath())], this.directory.GetFiles().Select(x => x.Name)); // Including the size of the new log
        Assert.Equal(["[INF] last"], await File.ReadAllLinesAsync(worker.GetCurrentPath()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NewLogsRemainWhenCurrentFileIsOverCapacity(bool terminate)
    {
        var worker = this.CreateFileWorker("Log.txt");
        await File.WriteAllBytesAsync(worker.GetCurrentPath(), new byte[1_000_000]);
        worker.Add(CreateEvent("new"));
        Assert.Equal(1, await worker.FlushAsync(terminate));
        Assert.Equal(["[INF] new"], await File.ReadAllLinesAsync(worker.GetCurrentPath()));
    }

    [Fact]
    public async Task LogsAreKeptWhileFileIsLocked()
    {
        var worker = this.CreateFileWorker("Log.txt");
        worker.Add(CreateEvent("1"));
        Assert.Equal(1, await worker.FlushAsync(false));
        var path = worker.GetCurrentPath();
        using (Lock(path))
        {// Another program is using the file.
            worker.Add(CreateEvent("2"));
            Assert.Equal(1, await worker.FlushAsync(false));
            worker.Add(CreateEvent("3"));
            Assert.Equal(1, await worker.FlushAsync(false));
        }

        Assert.Equal(0, await worker.FlushAsync(false)); // Writes the pending logs.
        Assert.Equal(["[INF] 1", "[INF] 2", "[INF] 3"], await File.ReadAllLinesAsync(path));

        Task<int> task;
        using (Lock(path))
        {
            worker.Add(CreateEvent("4"));
            task = worker.FlushAsync(true);
            Assert.False(task.IsCompleted); // Retries, since there is no next flush.
        }

        Assert.Equal(1, await task);
        Assert.Equal(["[INF] 1", "[INF] 2", "[INF] 3", "[INF] 4"], await File.ReadAllLinesAsync(path));
    }

    [Fact]
    public async Task LogsAreDiscardedIfFileRemainsLocked()
    {
        var worker = this.CreateFileWorker("Log.txt");
        worker.Add(CreateEvent("1"));
        await worker.FlushAsync(false);
        var path = worker.GetCurrentPath();
        using (Lock(path))
        {// Exceeds the limit of the pending logs.
            worker.Add(CreateEvent(new string('x', 5_000_000)));
            await worker.FlushAsync(false);
        }

        worker.Add(CreateEvent("2"));
        await worker.FlushAsync(false);
        using (Lock(path))
        {// Terminates even if the file remains locked.
            worker.Add(CreateEvent("3"));
            Assert.Equal(1, await worker.FlushAsync(true));
            Assert.True(worker.IsCancellationRequested);
        }

        Assert.Equal(0, await worker.FlushAsync(true));
        Assert.Equal(["[INF] 1", "[INF] 2"], await File.ReadAllLinesAsync(path));
    }

    [Fact]
    public async Task FileNameWithoutExtension()
    {
        var worker = this.CreateFileWorker(Path.Combine("missing", "Log"));
        worker.LimitLogs(true); // The directory does not exist.
        worker.Add(CreateEvent("message"));
        Assert.Equal(1, await worker.FlushAsync(true));
        Assert.Matches("^Log[0-9]{8}$", Path.GetFileName(worker.GetCurrentPath()));
        Assert.Equal(["[INF] message"], await File.ReadAllLinesAsync(worker.GetCurrentPath()));
        worker.LimitLogs(true);
        Assert.False(File.Exists(worker.GetCurrentPath()));
    }

    [Fact]
    public async Task LargeFileBufferIsReusedUntilIdle()
    {
        var worker = this.CreateFileWorker("Log.txt");
        var field = typeof(FileLogOutputWorker).GetField("buffer", BindingFlags.NonPublic | BindingFlags.Instance)!;
        ArrayBufferWriter<byte>? previous = null;
        for (var i = 0; i < 3; i++)
        {
            worker.Add(CreateEvent(new string('x', 2_000_000)));
            Assert.Equal(1, await worker.FlushAsync(false));
            var buffer = (ArrayBufferWriter<byte>)field.GetValue(worker)!;
            Assert.True(buffer.Capacity >= 2_000_000);
            Assert.True(previous is null || ReferenceEquals(previous, buffer));
            previous = buffer;
        }

        Assert.Equal(0, await worker.FlushAsync(false));
        Assert.NotSame(previous, field.GetValue(worker));
        await worker.FlushAsync(true);
    }

    [Fact]
    public async Task IdleFlushDoesNotAllocate()
    {
        using var unit = this.CreateUnit<ConsoleLogOutput>(PlainFormat);
        var consoleOutput = unit.Context.ServiceProvider.GetRequiredService<ConsoleLogOutput>();
        var worker = this.CreateFileWorker("Log.txt");
        var queue = new LogEventQueue();
        IoAndAllocationTests.AssertNoAllocation(() =>
        {
            Assert.True(consoleOutput.FlushAsync(false).IsCompletedSuccessfully);
            Assert.True(worker.FlushAsync(false).IsCompletedSuccessfully);
            Assert.False(queue.WaitForTermination(worker, 0));
        });
        await worker.FlushAsync(true);
    }

    private static LogEvent CreateEvent(string message) => new(null!, typeof(DefaultLogSource), LogLevel.Information, 0, message);

    private static FileStream Lock(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.None);

    private static FileLogOutput<FileLogOutputOptions> GetFile(TestUnitScope unit)
        => unit.Context.ServiceProvider.GetRequiredService<FileLogOutput<FileLogOutputOptions>>();

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 1_000; i++)
        {
            try
            {
                if (condition())
                {
                    return;
                }
            }
            catch (IOException)
            {// The file is being written.
            }

            await Task.Delay(10);
        }

        Assert.Fail("Timeout");
    }

    private FileLogOutputWorker CreateFileWorker(string file) // The worker is not started, and logs are written only by an explicit flush.
        => new(new ExecutionRoot(), new() { FilePath = Path.Combine(this.directory.FullName, file), FormatterOptions = PlainFormat, MaxLogCapacityInMegabytes = 1 });

    private TestUnitScope CreateUnit<TLogOutput>(SimpleLogFormatterOptions fileFormat, bool buffered = true, int fileQueue = 0)
        where TLogOutput : ILogOutput
        => new(new UnitBuilder().Configure(c =>
        {
            c.Services.AddSingleton<IConsoleService>(this.console);
            c.ClearLogOutputResolvers();
            c.AddLogOutputResolver(x => x.SetOutput<TLogOutput>());
        }).PostConfigure(c =>
        {
            c.SetOptions(new ConsoleLogOutputOptions { EnableBuffering = buffered, FormatterOptions = PlainFormat, MaxQueueLength = 0 });
            c.SetOptions(new FileLogOutputOptions { FilePath = Path.Combine(this.directory.FullName, "Log.txt"), FormatterOptions = fileFormat, MaxLogCapacityInMegabytes = 10, MaxQueueLength = fileQueue });
        }));

    private sealed class TestConsole : IConsoleService
    {
        public ConcurrentQueue<string> Lines { get; } = new();
        public ManualResetEventSlim Entered { get; } = new();
        public ManualResetEventSlim Gate { get; } = new();
        public Action<string>? Written { get; set; }
        public bool EnableColor { get; set; }
        public bool KeyAvailable => false;
        public ConsoleKeyInfo ReadKey(bool intercept) => default;
        public Task<InputResult> ReadLineAsync(CancellationToken cancellationToken = default) => Task.FromResult(new InputResult(""));
        public void Write(string? message = null, ConsoleColor color = ConsoleHelper.DefaultColor) => throw new NotSupportedException();
        public void Write(ReadOnlySpan<char> message, ConsoleColor color = ConsoleHelper.DefaultColor) => throw new NotSupportedException();
        public void WriteLine(string? message = null, ConsoleColor color = ConsoleHelper.DefaultColor) => throw new NotSupportedException();
        public void WriteLine(ReadOnlySpan<char> message, ConsoleColor color = ConsoleHelper.DefaultColor)
        {
            if (message.EndsWith("failed"))
            {
                throw new IOException("test");
            }
            else if (message.EndsWith("blocked"))
            {
                this.Entered.Set();
                this.Gate.Wait();
            }

            this.Lines.Enqueue(message.ToString());
            this.Written?.Invoke(message.ToString());
        }
    }
}
