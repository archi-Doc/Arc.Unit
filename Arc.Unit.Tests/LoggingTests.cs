using System.Text;
using Microsoft.Extensions.DependencyInjection;

namespace Arc.Unit.Tests;

public class LoggingTests
{
    [Fact]
    public void DefaultResolverWritesToConsole()
    {
        using var unit = new TestUnitScope(new UnitBuilder());
        var provider = unit.Context.ServiceProvider;
        var service = provider.GetRequiredService<LogUnit>().RootLogService;
        Assert.Same(provider.GetRequiredService<ILogService>(), service);
        Assert.Equal(typeof(ConsoleLogOutput), service.GetWriter<Source>(LogLevel.Debug)!.Value.OutputType);
        Assert.Equal(typeof(ConsoleLogOutput), provider.GetRequiredService<ILogger>().GetWriter()!.Value.OutputType);
    }

    [Fact]
    public void ResolverRunsOncePerSourceAndLevel()
    {
        var calls = new List<(Type, LogLevel)>();
        using var unit = Create(x =>
        {
            calls.Add((x.LogSourceType, x.LogLevel));
            if (x.LogLevel != LogLevel.Debug)
            {
                x.SetOutput<EmptyLogOutput>();
            }
        });
        var service = unit.Context.ServiceProvider.GetRequiredService<ILogService>();
        LogLevel[] levels = [LogLevel.Debug, LogLevel.Fatal, (LogLevel)255, (LogLevel)5, LogLevel.Information]; // Including undefined levels
        foreach (var level in levels.Concat(levels))
        {
            var writer = service.GetWriter<Source>(level);
            Assert.Equal(level != LogLevel.Debug, writer.HasValue);
            Assert.Equal(writer, service.GetLogger<Source>().GetWriter(level));
            Assert.Equal(writer, service.GetLogger(typeof(Source)).GetWriter(level));
        }

        Assert.Equal(levels.Select(x => (typeof(Source), x)), calls);
        Assert.Throws<ArgumentNullException>(() => service.GetLogger(null!));
    }

    [Fact]
    public void ConcurrentResolutionReturnsSharedResult()
    {
        for (var i = 0; i < 20; i++)
        {
            using var unit = Create(x => x.SetOutput<EmptyLogOutput>());
            var logger = unit.Context.ServiceProvider.GetRequiredService<ILogger<Source>>();
            var writers = new LogWriter?[256];
            Parallel.For(0, writers.Length, x => writers[x] = logger.GetWriter((LogLevel)(x % 16)));
            Assert.All(writers, (x, index) => Assert.Equal(logger.GetWriter((LogLevel)(index % 16)), x));
        }
    }

    [Fact]
    public void TypedLoggerUsesReplacedLogService()
    {
        using var unit = new TestUnitScope(new UnitBuilder().Configure(c => c.AddSingleton<ILogService, CustomLogService>()));
        var logger = unit.Context.ServiceProvider.GetRequiredService<ILogger<Source>>();
        logger.GetWriter(LogLevel.Error)?.Write("discarded");
        Assert.Equal((typeof(Source), LogLevel.Error), Assert.Single(((CustomLogService)unit.Context.ServiceProvider.GetRequiredService<ILogService>()).Calls));
    }

    [Fact]
    public void LoggerIsAvailableToServicesCreatedDuringBuild()
    {
        using var unit = new TestUnitScope(new UnitBuilder().Configure(c =>
        {
            c.AddSingleton<BehaviorTests.CaptureOutput>();
            c.ClearLogOutputResolvers();
            c.AddLogOutputResolver(x => x.SetOutput<BehaviorTests.CaptureOutput>());
            c.Services.AddSingleton(provider =>
            {// Created while UnitContext is being initialized.
                provider.GetRequiredService<ILogger<Source>>().GetWriter()?.Write("root");
                return new Arc.Threading.ExecutionRoot();
            });
        }));
        Assert.Equal("root", Assert.Single(unit.Context.ServiceProvider.GetRequiredService<BehaviorTests.CaptureOutput>().Events).Message);
    }

    [Fact]
    public void TimestampOffsetIsAppliedToNewEvents()
    {
        try
        {
            LogUnit.SetTimestampOffset(TimeSpan.FromDays(1));
            Assert.InRange(new LogEvent(null!, typeof(Source), LogLevel.Information, 0, "").Timestamp - DateTimeOffset.UtcNow, TimeSpan.FromHours(23), TimeSpan.FromHours(25));
        }
        finally
        {
            LogUnit.SetTimestampOffset(TimeSpan.Zero);
        }
    }

    [Fact]
    public void EventsAndFilterContextsAreComparedByEveryField()
    {
        using var unit = Create(x => x.SetOutput<EmptyLogOutput>());
        var writer = unit.Context.ServiceProvider.GetRequiredService<ILogger>().GetWriter()!.Value;
        var log = new LogEvent(null!, typeof(Source), LogLevel.Error, 1, "message");
        Assert.True(log.Equals(new LogEvent(null!, typeof(Source), LogLevel.Error, 1, "message")));
        Assert.False(log.Equals(new LogEvent(null!, typeof(string), LogLevel.Error, 1, "message")));
        Assert.False(log.Equals(new LogEvent(null!, typeof(Source), LogLevel.Fatal, 1, "message")));
        Assert.False(log.Equals(new LogEvent(null!, typeof(Source), LogLevel.Error, 2, "message")));
        Assert.False(log.Equals(new LogEvent(null!, typeof(Source), LogLevel.Error, 1, "other")));
        var context = new LogFilterContext(null!, typeof(Source), LogLevel.Error, 1, writer);
        Assert.True(context.Equals(new LogFilterContext(null!, typeof(Source), LogLevel.Error, 1, writer)));
        Assert.False(context.Equals(new LogFilterContext(null!, typeof(string), LogLevel.Error, 1, writer)));
        Assert.False(context.Equals(new LogFilterContext(null!, typeof(Source), LogLevel.Fatal, 1, writer)));
        Assert.False(context.Equals(new LogFilterContext(null!, typeof(Source), LogLevel.Error, 2, writer)));
        Assert.False(context.Equals(new LogFilterContext(null!, typeof(Source), LogLevel.Error, 1, default)));
    }

    [Fact]
    public void ResolverContextRejectsInvalidTypes()
    {
        var context = new LogOutputResolverContext(typeof(Source), LogLevel.Information);
        context.SetOutputAndFilter<MemoryLogOutput, BehaviorTests.RedirectFilter>();
        Assert.Throws<ArgumentException>("logOutputType", () => context.SetOutput(typeof(Source)));
        Assert.Throws<ArgumentException>("logFilterType", () => context.SetFilter(typeof(Source)));
        context.TrySetOutputAndFilter<EmptyLogOutput, ILogFilter>(); // Already set
        Assert.Equal(typeof(MemoryLogOutput), context.LogOutputType);
        Assert.Equal(typeof(BehaviorTests.RedirectFilter), context.LogFilterType);
        Assert.Throws<ArgumentNullException>("resolver", () => new UnitBuilder().Configure(c => c.AddLogOutputResolver(null!)).Build());
    }

    [Theory]
    [InlineData("yyyy-MM-dd HH:mm:ss.fff K", "X4", false)]
    [InlineData("yyyy-MM-dd HH:mm:ss.fff K", "X4", true)]
    [InlineData("'A timestamp format which exceeds the size of the stack buffer: 'yyyy-MM-dd", "D70", true)]
    [InlineData(null, null, true)]
    public void TimestampAndEventIdFormats(string? timestampFormat, string? eventIdFormat, bool local)
    {
        var formatter = new SimpleLogFormatter(new(false) { TimestampFormat = timestampFormat, EventIdFormat = eventIdFormat, UseLocalTimestamp = local });
        var log = new LogEvent(null!, typeof(DefaultLogSource), LogLevel.Information, 42, "message");
        var timestamp = timestampFormat is null ? "" : (local ? log.Timestamp.ToLocalTime() : log.Timestamp).ToString(timestampFormat) + " ";
        var eventId = eventIdFormat is null ? "" : $"({42.ToString(eventIdFormat)})";
        Assert.Equal($"{timestamp}[INF{eventId}] message", formatter.Format(log));
        Assert.Equal(formatter.Format(log) + Environment.NewLine, Encoding.UTF8.GetString(formatter.FormatUtf8(log)));
    }

    [Theory]
    [InlineData(LogLevel.Debug, "DBG", ConsoleColor.Gray, ConsoleColor.Black, ConsoleColor.Gray, ConsoleColor.Gray)]
    [InlineData(LogLevel.Information, "INF", ConsoleColor.White, ConsoleColor.Black, ConsoleColor.Cyan, ConsoleColor.Blue)]
    [InlineData(LogLevel.Warning, "WRN", ConsoleColor.Yellow, ConsoleColor.Black, ConsoleColor.Cyan, ConsoleColor.Blue)]
    [InlineData(LogLevel.Error, "ERR", ConsoleColor.Red, ConsoleColor.Black, ConsoleColor.Cyan, ConsoleColor.Red)]
    [InlineData(LogLevel.Fatal, "FTL", ConsoleColor.White, ConsoleColor.DarkRed, ConsoleColor.Cyan, ConsoleColor.Red)]
    [InlineData((LogLevel)100, "", ConsoleHelper.DefaultColor, ConsoleHelper.DefaultColor, ConsoleColor.Cyan, ConsoleColor.Red)]
    public void ColorsDependOnLevel(LogLevel level, string label, ConsoleColor levelColor, ConsoleColor levelBackground, ConsoleColor sourceColor, ConsoleColor messageColor)
    {
        var options = new SimpleLogFormatterOptions(true) { TimestampFormat = null, SourceColor = ConsoleColor.Cyan, MessageColor = ConsoleColor.Blue };
        var log = new LogEvent(null!, typeof(Source), level, 0, "message");
        Assert.Equal($"[{Color(label, levelColor, levelBackground)} {Color("Source", sourceColor)}] {Color("message", messageColor)}", new SimpleLogFormatter(options).Format(log));
        Assert.Equal($"[{label} Source] message{Environment.NewLine}", Encoding.UTF8.GetString(new SimpleLogFormatter(options).FormatUtf8(log)));

        static string Color(string text, ConsoleColor foreground, ConsoleColor background = ConsoleHelper.DefaultColor)
        {
            if (foreground != ConsoleHelper.DefaultColor)
            {
                text = ConsoleHelper.GetForegroundColorEscapeCode(foreground) + text + ConsoleHelper.DefaultForegroundColorEscapeCode;
            }

            return background == ConsoleHelper.DefaultColor ? text : ConsoleHelper.GetBackgroundColorEscapeCode(background) + text + ConsoleHelper.DefaultBackgroundColorEscapeCode;
        }
    }

    [Fact]
    public void MemoryLogOutputHandlesOversizedLogs()
    {
        var logOutput = new MemoryLogOutput(new() { MaxRetainedBytes = 100, FormatterOptions = new(false) { TimestampFormat = null } });
        logOutput.Output(new(null!, typeof(DefaultLogSource), LogLevel.Information, 0, "first"));
        logOutput.Output(new(null!, typeof(DefaultLogSource), LogLevel.Information, 0, new string('x', 2_000_000))); // Evicts the previous log and is discarded.
        Assert.Empty(logOutput.ToUtf8Array());
        logOutput.Output(new(null!, typeof(DefaultLogSource), LogLevel.Information, 0, "last"));
        Assert.Equal("[INF] last" + Environment.NewLine, Encoding.UTF8.GetString(logOutput.ToUtf8Array()));
    }

    private static TestUnitScope Create(LogOutputResolver resolver) => new(new UnitBuilder().Configure(c =>
    {
        c.ClearLogOutputResolvers();
        c.AddLogOutputResolver(resolver);
    }));

    public class Source { }

    public class CustomLogService(IConsoleService consoleService) : ILogService
    {
        public List<(Type, LogLevel)> Calls { get; } = new();
        public IConsoleService ConsoleService => consoleService;
        public ILogger<TLogSource> GetLogger<TLogSource>() => throw new NotSupportedException();
        public ILogger GetLogger(Type logSourceType) => throw new NotSupportedException();
        public LogWriter? GetWriter<TLogSource>(LogLevel logLevel = LogLevel.Information)
        {
            this.Calls.Add((typeof(TLogSource), logLevel));
            return default(LogWriter);
        }
    }
}
