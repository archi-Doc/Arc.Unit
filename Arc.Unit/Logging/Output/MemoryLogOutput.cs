// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Keeps the formatted logs in memory as UTF-8 text, for example to check them in a test or to display the recent logs.
/// </summary>
/// <remarks>
/// The oldest logs are removed when the size exceeds <see cref="MemoryLogOutputOptions.MaxRetainedBytes"/>. All the members are thread-safe.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// // In Configure()
/// context.ClearLogOutputResolvers();
/// context.AddLogOutputResolver(x => x.SetOutput<MemoryLogOutput>());
///
/// // After the build
/// var output = product.Context.ServiceProvider.GetRequiredService<MemoryLogOutput>();
/// var text = System.Text.Encoding.UTF8.GetString(output.ToUtf8Array());
/// ]]>
/// </code>
/// </example>
public class MemoryLogOutput : ILogOutput
{
    private readonly MemoryLogOutputOptions options;
    private readonly SimpleLogFormatter formatter;
    private readonly Lock syncObject = new();
    private readonly Queue<int> lengths = new();
    private System.Buffers.ArrayBufferWriter<byte> staging = new();
    private byte[] bytes = [];
    private int head;
    private int used;

    /// <summary>
    /// Initializes a new instance of the <see cref="MemoryLogOutput"/> class.
    /// </summary>
    /// <param name="options">The options.</param>
    public MemoryLogOutput(MemoryLogOutputOptions options)
    {
        this.options = options;
        this.formatter = new(options.FormatterOptions);
    }

    /// <inheritdoc/>
    public void Output(LogEvent logEvent)
    {
        lock (this.syncObject)
        {
            try
            {
                var writer = new Utf8StringInterpolation.Utf8StringWriter<System.Buffers.ArrayBufferWriter<byte>>(this.staging);
                this.formatter.FormatUtf8(ref writer, logEvent);
                writer.Flush();
                var line = this.staging.WrittenSpan;
                var limit = this.options.MaxRetainedBytes <= 0 ? Array.MaxLength : Math.Min(this.options.MaxRetainedBytes, Array.MaxLength);
                while (this.used + (long)line.Length > limit && this.lengths.TryDequeue(out var length))
                {
                    this.head = (int)((this.head + (long)length) % this.bytes.Length);
                    this.used -= length;
                }

                if (line.Length > limit)
                {
                    return;
                }

                this.EnsureCapacity(this.used + line.Length, limit);
                var tail = (int)((this.head + (long)this.used) % this.bytes.Length);
                var first = Math.Min(line.Length, this.bytes.Length - tail);
                line[..first].CopyTo(this.bytes.AsSpan(tail));
                line[first..].CopyTo(this.bytes);
                this.lengths.Enqueue(line.Length);
                this.used += line.Length;
            }
            finally
            {
                if (this.staging.Capacity > 1024 * 1024)
                {
                    this.staging = new();
                }
                else
                {
                    this.staging.ResetWrittenCount();
                }
            }
        }
    }

    /// <summary>
    /// Removes all the logs. The memory is kept, and is used again for new logs.
    /// </summary>
    public void Clear()
    {
        lock (this.syncObject)
        {
            this.lengths.Clear();
            this.head = 0;
            this.used = 0;
        }
    }

    /// <summary>
    /// Copies the logs into an array, from the oldest to the newest. Each log ends with a line terminator.
    /// </summary>
    /// <returns>The UTF-8 text, or an empty array if there are no logs.</returns>
    public byte[] ToUtf8Array()
    {
        lock (this.syncObject)
        {
            if (this.used == 0)
            {
                return Array.Empty<byte>();
            }

            var result = new byte[this.used];
            this.CopyTo(result);
            return result;
        }
    }

    private void EnsureCapacity(int required, long limit)
    {
        if (required <= this.bytes.Length)
        {
            return;
        }

        // required <= limit <= Array.MaxLength: the storage never grows beyond the retained-byte limit.
        var capacity = (int)Math.Min(limit, Math.Max(required, Math.Max(256L, this.bytes.Length * 2L)));
        var replacement = new byte[capacity];
        this.CopyTo(replacement);
        this.bytes = replacement;
        this.head = 0;
    }

    private void CopyTo(Span<byte> destination)
    {
        var first = Math.Min(this.used, this.bytes.Length - this.head);
        this.bytes.AsSpan(this.head, first).CopyTo(destination);
        this.bytes.AsSpan(0, this.used - first).CopyTo(destination[first..]);
    }
}
