// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Buffers;

namespace Arc.Unit;

/// <summary>
/// The default <see cref="IConsoleService"/> which reads from and writes to <see cref="Console"/>.<br/>
/// Exceptions are ignored, since console operations may fail after the console window is closed.
/// </summary>
public class ConsoleService : IConsoleService
{
    private static readonly Lock ReadLock = new();
    private static LineRead? lastRead; // Shared by all the instances, since Console.In is process-wide.

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleService"/> class.
    /// </summary>
    public ConsoleService()
    {
        VirtualTerminal.Enable(); // Colors are written as escape sequences.
    }

    /// <inheritdoc/>
    public void Write(string? message = default, ConsoleColor color = ConsoleHelper.DefaultColor)
        => this.Write(message.AsSpan(), color);

    /// <inheritdoc/>
    public void Write(ReadOnlySpan<char> message, ConsoleColor color = ConsoleHelper.DefaultColor)
    {
        if (message.IsEmpty)
        {
            return;
        }
        else if (!this.EnableColor || color == ConsoleHelper.DefaultColor)
        {
            TryWrite(message, false);
            return;
        }

        WriteColored(message, color, false);
    }

    /// <inheritdoc/>
    public void WriteLine(string? message = default, ConsoleColor color = ConsoleHelper.DefaultColor)
        => this.WriteLine(message.AsSpan(), color);

    /// <inheritdoc/>
    public void WriteLine(ReadOnlySpan<char> message, ConsoleColor color = ConsoleHelper.DefaultColor)
    {
        if (message.IsEmpty || !this.EnableColor || color == ConsoleHelper.DefaultColor)
        {
            TryWrite(message, true);
            return;
        }

        WriteColored(message, color, true);
    }

    /// <inheritdoc/>
    /// <remarks>This method does not block the calling thread. The console cannot abort a read in progress,
    /// so a canceled call returns immediately and leaves the read to the next call (the line is not lost).</remarks>
    public async Task<InputResult> ReadLineAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var read = GetOrStartRead();
                await ((Task)read.Line).WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                if (read.Line.IsCompleted && read.TryReceive())
                {// This call receives the line, and the other callers wait for the next one.
                    var text = await read.Line.ConfigureAwait(false);
                    return text is null ? new(InputResultKind.Terminated) : new(text);
                }
            }

            return new(InputResultKind.Canceled);
        }
        catch (OperationCanceledException)
        {
            return new(InputResultKind.Canceled);
        }
        catch
        {
            return new(InputResultKind.Terminated);
        }
    }

    /// <inheritdoc/>
    public ConsoleKeyInfo ReadKey(bool intercept)
    {
        try
        {
            return Console.ReadKey(intercept);
        }
        catch
        {
            return default;
        }
    }

    /// <inheritdoc/>
    public bool KeyAvailable
    {
        get
        {
            try
            {
                return Console.KeyAvailable;
            }
            catch
            {
                return false;
            }
        }
    }

    /// <inheritdoc/>
    public bool EnableColor { get; set; } = true;

    /// <summary>
    /// Gets the read whose line has not been received yet, or starts a new one.
    /// </summary>
    /// <returns>The read.</returns>
    private static LineRead GetOrStartRead()
    {
        var reader = Console.In;
        lock (ReadLock)
        {
            if (lastRead is null || lastRead.IsReceived || lastRead.Reader != reader)
            {// The reader might have been replaced by Console.SetIn().
                lastRead = new(reader);
            }

            return lastRead;
        }
    }

    /// <summary>
    /// Writes the message enclosed in the foreground color escape sequence and the reset sequence.
    /// </summary>
    /// <param name="message">The message to write.</param>
    /// <param name="color">The foreground color.</param>
    /// <param name="newLine"><see langword="true"/> to append a line terminator.</param>
    private static void WriteColored(ReadOnlySpan<char> message, ConsoleColor color, bool newLine)
    {
        var prefix = ConsoleHelper.GetForegroundColorEscapeCode(color).AsSpan();
        var suffix = ConsoleHelper.ResetAttributesSpan;
        var length = prefix.Length + message.Length + suffix.Length;

        char[]? rent = null;
        Span<char> buffer = length <= BaseHelper.StackallocThreshold ?
            stackalloc char[length] : (rent = ArrayPool<char>.Shared.Rent(length));
        buffer = buffer.Slice(0, length); // ArrayPool may return a larger array.

        prefix.CopyTo(buffer);
        message.CopyTo(buffer.Slice(prefix.Length));
        suffix.CopyTo(buffer.Slice(prefix.Length + message.Length));

        try
        {
            TryWrite(buffer, newLine);
        }
        finally
        {
            if (rent is not null)
            {
                ArrayPool<char>.Shared.Return(rent);
            }
        }
    }

    /// <summary>
    /// Writes to the console, ignoring exceptions (Console output might throw after the console window is closed).
    /// </summary>
    /// <param name="message">The message to write.</param>
    /// <param name="newLine"><see langword="true"/> to append a line terminator.</param>
    private static void TryWrite(ReadOnlySpan<char> message, bool newLine)
    {
        try
        {
            if (newLine)
            {
                Console.Out.WriteLine(message);
            }
            else
            {
                Console.Out.Write(message);
            }
        }
        catch
        {
        }
    }

    /// <summary>
    /// Reads a line on the thread pool, since the methods of <see cref="Console.In"/> are synchronous (including ReadLineAsync()).
    /// </summary>
    private sealed class LineRead(TextReader reader)
    {
        private bool received;

        public TextReader Reader { get; } = reader;

        public Task<string?> Line { get; } = Task.Factory.StartNew(static x => ((TextReader)x!).ReadLine(), reader, CancellationToken.None, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);

        public bool IsReceived => Volatile.Read(ref this.received);

        /// <summary>
        /// Claims the line, so that only one caller receives it.
        /// </summary>
        /// <returns><see langword="true"/> for the first caller.</returns>
        public bool TryReceive() => !Interlocked.Exchange(ref this.received, true);
    }
}
