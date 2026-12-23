using System.Collections.Concurrent;

namespace Arc.Unit.Tests;

public sealed class ConsoleInputTests : IDisposable
{
    private readonly TextReader original = Console.In;
    private readonly BlockingReader reader = new();
    private readonly ConsoleService service = new();

    public ConsoleInputTests() => Console.SetIn(this.reader);

    public void Dispose()
    {
        this.reader.Lines.CompleteAdding(); // The pending reads end.
        Console.SetIn(this.original);
    }

    [Fact]
    public async Task CanceledReadDoesNotLoseNextLine()
    {
        using var cts = new CancellationTokenSource();
        var canceled = await this.Start(cts.Token);
        Assert.False(canceled.IsCompleted);
        cts.Cancel();
        Assert.True((await Wait(canceled)).IsCanceled);
        this.reader.Lines.Add("first");
        this.reader.Lines.Add("second");
        Assert.Equal("first", (await Wait(new ConsoleService().ReadLineAsync())).Text); // Takes over the read of the other instance.
        Assert.Equal("second", (await Wait(this.service.ReadLineAsync(CancellationToken.None))).Text);
        Assert.Equal(2, this.reader.Calls);
    }

    [Fact]
    public async Task ConcurrentCallersReceiveDifferentLines()
    {
        var tasks = new List<Task<InputResult>>();
        for (var i = 0; i < 10; i++)
        {
            tasks.Add(await this.Start());
        }

        for (var i = 0; i < 10; i++)
        {
            this.reader.Lines.Add(i.ToString());
        }

        var results = await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(Enumerable.Range(0, 10).Select(x => x.ToString()), results.Select(x => x.Text).Order());
    }

    [Fact]
    public async Task ConcurrentCallersReceiveEachLineExactlyOnce()
    {
        const int Count = 50_000;
        Console.SetIn(new StringReader(string.Join('\n', Enumerable.Range(0, Count))));
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(ReadToEnd))).WaitAsync(TimeSpan.FromSeconds(60));
        Assert.Equal(Enumerable.Range(0, Count), results.SelectMany(x => x).Order());

        async Task<List<int>> ReadToEnd()
        {
            var lines = new List<int>();
            while (await this.service.ReadLineAsync() is { IsSuccess: true } result)
            {
                lines.Add(int.Parse(result.Text));
            }

            return lines;
        }
    }

    [Fact]
    public async Task WaitingCallerReceivesLineOfReplacedReader()
    {
        var first = await this.Start();
        Console.SetIn(new StringReader("new"));
        Assert.Equal("new", (await Wait(this.service.ReadLineAsync())).Text);
        Assert.False(first.IsCompleted);
        this.reader.Lines.Add("old");
        Assert.Equal("old", (await Wait(first)).Text);
    }

    [Fact]
    public async Task ReplacedReaderIsUsedAfterCanceledRead()
    {
        using var cts = new CancellationTokenSource();
        var canceled = await this.Start(cts.Token);
        cts.Cancel();
        Assert.True((await Wait(canceled)).IsCanceled);
        Console.SetIn(new StringReader("new"));
        Assert.Equal("new", (await Wait(this.service.ReadLineAsync())).Text);
        Assert.True((await Wait(this.service.ReadLineAsync())).IsTerminated);
    }

    [Fact]
    public async Task ExceptionsOfReaderAreReportedAsResults()
    {
        Console.SetIn(new ThrowingReader(new OperationCanceledException()));
        Assert.True((await Wait(this.service.ReadLineAsync())).IsCanceled);
        Console.SetIn(new ThrowingReader(new IOException()));
        Assert.True((await Wait(this.service.ReadLineAsync())).IsTerminated);
        Assert.True((await Wait(this.service.ReadLineAsync())).IsTerminated); // The failed read is not reused.
    }

    private static Task<InputResult> Wait(Task<InputResult> task) => task.WaitAsync(TimeSpan.FromSeconds(10));

    /// <summary>
    /// Calls ReadLineAsync() on another thread, so that the test fails instead of hanging if the caller is blocked.
    /// </summary>
    private async Task<Task<InputResult>> Start(CancellationToken cancellationToken = default)
        => await Task.Factory.StartNew(() => this.service.ReadLineAsync(cancellationToken), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).WaitAsync(TimeSpan.FromSeconds(10));

    private sealed class BlockingReader : TextReader
    {
        private int calls;
        public BlockingCollection<string> Lines { get; } = new();
        public int Calls => this.calls;
        public override string? ReadLine()
        {
            Interlocked.Increment(ref this.calls);
            return this.Lines.TryTake(out var line, Timeout.Infinite) ? line : null;
        }
    }

    private sealed class ThrowingReader(Exception exception) : TextReader
    {
        public override string? ReadLine() => throw exception;
    }
}
