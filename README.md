# Arc.Unit

[![NuGet](https://img.shields.io/nuget/v/Arc.Unit)](https://www.nuget.org/packages/Arc.Unit) [![Build, Test and Native AOT](https://github.com/archi-Doc/Arc.Unit/actions/workflows/dotnet.yml/badge.svg)](https://github.com/archi-Doc/Arc.Unit/actions/workflows/dotnet.yml) [![License](https://img.shields.io/github/license/archi-Doc/Arc.Unit)](https://github.com/archi-Doc/Arc.Unit/blob/main/LICENSE)

A small application framework for .NET. It provides dependency injection, configuration, lifecycle notifications, logging, and console access. It is a lightweight alternative to the .NET Generic Host.

## Contents

- [Overview](#overview)
- [Quick Start](#quick-start)
- [Features](#features): [Builder and Phases](#builder-and-phases), [Reusable Units](#reusable-units), [Units and Lifecycle](#units-and-lifecycle), [Options](#options), [Logging](#logging), [Log Outputs](#log-outputs), [Filters and Custom Outputs](#filters-and-custom-outputs), [Command-Line Arguments](#command-line-arguments), [Commands](#commands), [Console Service](#console-service), [Generic Host](#generic-host), [Trimming and NativeAOT](#trimming-and-nativeaot), [Helpers](#helpers)
- [Notes](#notes): [Common Mistakes](#common-mistakes), [Shutdown](#shutdown), [Exceptions](#exceptions), [State and Concurrency](#state-and-concurrency)
- [Other Information](#other-information)

## Overview

**Unit = Builder + Product (Instance) + Function**

| Part | Class | Role |
| --- | --- | --- |
| Builder | `UnitBuilder` | Registers services and sets options. |
| Product | `UnitProduct` | The result of `Build()`. It gives access to the services and the lifecycle methods. |
| Function | Classes derived from `UnitBase` | Do the work, and are notified when the application prepares, starts, stops, and so on. |

A library can provide a unit. An application combines such units with its own services. The features are:

- **Dependency injection** with `Microsoft.Extensions.DependencyInjection`.
- **Builders that can be combined**, and that run in three clear phases.
- **Lifecycle notifications**: prepare, load, start, stop, save, and terminate. The application decides when to send them.
- **Options** that are shared, can be injected, and are easy to change.
- **Logging** to the console, files, and memory. Disabled levels allocate nothing.
- **Console service** that can be replaced, for example in tests.
- **Command-line arguments**, and commands with [SimpleCommandLine](https://github.com/archi-Doc/SimpleCommandLine).
- **Trimming and NativeAOT** support.

The library requires **.NET 11** or later. All types are in the `Arc.Unit` namespace:

| Type | Purpose |
| --- | --- |
| `UnitBuilder`, `UnitBuilder<TProduct>` | Configure and build a unit. **Start here.** |
| `UnitProduct`, `UnitContext` | The built unit: services, options, and lifecycle methods. |
| `UnitBase` | Base class of units. Implement `IUnitPreparable`, `IUnitExecutable`, or `IUnitPersistable` to be notified. |
| `ILogger<TLogSource>` | Writes logs. |
| `LogUnit` | Flushes logs, in particular at the end of the application. |
| `IConsoleService` | Reads from and writes to the console. |

Two other namespaces are often needed: `Arc.Threading` (`ExecutionRoot`, `TaskCore`, `TerminationOptions`) and `Microsoft.Extensions.DependencyInjection` (`GetRequiredService`, `CreateAsyncScope`). Both are installed with the package.

## Quick Start

Create a console application and add the package:

```shell
dotnet new console -n MyApp
cd MyApp
dotnet add package Arc.Unit
```

Replace `Program.cs`:

```csharp
using Arc.Threading;
using Arc.Unit;
using Microsoft.Extensions.DependencyInjection;

// 1. Register the services, and build the unit.
var product = new UnitBuilder()
    .Configure(context => context.AddSingletonUnit<GreetingUnit>())
    .Build(args);

var context = product.Context;
var root = context.ExecutionRoot;
Console.CancelKeyPress += (_, e) =>
{// Ctrl+C
    e.Cancel = true; // Do not end the process immediately.
    root.RequestTermination(); // Cancels root.CancellationToken.
};

try
{
    // 2. Create the units, and notify them.
    context.CreateInstances();
    await context.SendPrepareAsync();
    await context.SendStartAsync();
    try
    {
        // 3. Run the main processing.
        var unit = context.ServiceProvider.GetRequiredService<GreetingUnit>();
        await unit.RunAsync(root.CancellationToken);
    }
    finally
    {
        await context.SendStopAsync();
        await context.SendTerminateAsync();
    }
}
finally
{
    // 4. Write the remaining logs, and release all resources.
    root.RequestTermination();
    await context.ServiceProvider.GetRequiredService<LogUnit>().FlushAndTerminateAsync();
    await root.WaitForTerminationAsync(TerminationOptions.IncludeIndependent);
    await ((IAsyncDisposable)context.ServiceProvider).DisposeAsync();
}

public class GreetingUnit(UnitContext context, ILogger<GreetingUnit> logger, IConsoleService console)
    : UnitBase(context), IUnitPreparable, IUnitExecutable
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        console.Write("Your name: ");
        var result = await console.ReadLineAsync(cancellationToken);
        if (result.IsSuccess)
        {
            console.WriteLine($"Hello, {result.Text}!");
        }
    }

    async Task IUnitPreparable.PrepareAsync(UnitContext unitContext, CancellationToken cancellationToken)
        => logger.GetWriter()?.Write("Prepared");

    async Task IUnitExecutable.StartAsync(UnitContext unitContext, CancellationToken cancellationToken)
        => logger.GetWriter()?.Write("Started");

    async Task IUnitExecutable.StopAsync(UnitContext unitContext, CancellationToken cancellationToken)
        => logger.GetWriter()?.Write("Stopped");

    async Task IUnitExecutable.TerminateAsync(UnitContext unitContext, CancellationToken cancellationToken)
        => logger.GetWriter()?.Write("Terminated");
}
```

Run it:

```console
> dotnet run
12:34:56.789 [INF GreetingUnit] Prepared
12:34:56.790 [INF GreetingUnit] Started
Your name: Ada
Hello, Ada!
12:34:58.123 [INF GreetingUnit] Stopped
12:34:58.124 [INF GreetingUnit] Terminated
```

How it works:

1. `Configure` registers services in the DI container. `AddSingletonUnit` registers a unit: a singleton that also receives the lifecycle notifications. `Build` creates the container, but does not start anything.
2. `CreateInstances` creates the units, and services are injected into their constructors. Each `Send...Async` method then calls the matching method of all units.
3. The main processing is ordinary code. It resolves its services from `context.ServiceProvider`.
4. `FlushAndTerminateAsync` writes the remaining logs. Without it, the last logs of a file are lost. See [Shutdown](#shutdown).

The other examples in this document use the same `using` directives. `builder` is a `UnitBuilder`, and `product` is the result of `Build()`.

## Features

### Builder and Phases

`Build()` runs the registered delegates in three phases:

| Phase | Use it to |
| --- | --- |
| 1. `PreConfigure` | Read the arguments, load settings, set the unit name and the directories, and prepare options. |
| 2. `Configure` | Register services, units, commands, and log outputs. The DI container is created after this phase, so nothing can be registered later. |
| 3. `PostConfigure` | Set the final values of options. Services are available from `context.ServiceProvider`. |

```csharp
var product = new UnitBuilder()
    .PreConfigure(context => context.UnitName = "MyApp")
    .Configure(context =>
    {
        context.AddSingletonUnit<MyUnit>();
        context.AddSingleton<IMyService, MyService>();
        context.Services.AddSingleton(TimeProvider.System);
    })
    .PostConfigure(context =>
    {
        context.SetOptions(context.GetOrCreateOptions<FileLogOutputOptions>() with { FilePath = "Logs/Log.txt" });
    })
    .Build(args);

var service = product.Context.ServiceProvider.GetRequiredService<IMyService>();
```

- Each method can be called several times. All delegates run in the order in which they were added.
- `AddSingleton`, `AddScoped`, and `AddTransient` work as in Microsoft DI: the last registration of a type is injected. `TryAdd...` keeps an existing registration. Use `context.Services` (`IServiceCollection`) for factories, existing objects, and open generic types.
- `Build(string[])` takes the arguments of `Main`, and `Build(string)` splits a command line. `Build()` means no arguments: those of the process are not read automatically.
- A builder can be built only once.

These services can be injected without registration: `UnitContext`, `UnitOptions`, `ILogger<TLogSource>`, `ILogger`, `ILogService`, `LogUnit`, `IConsoleService`, `ExecutionRoot`, `LocalRadio` (CrossChannel), the product, and the log outputs with their options.

### Reusable Units

A reusable unit has its own builder and product, usually as nested classes:

```csharp
public class MyUnit : UnitBase
{
    public class Builder : UnitBuilder<Product>
    {
        public Builder()
        {
            this.Configure(context => context.AddSingletonUnit<MyUnit>());
        }
    }

    public class Product : UnitProduct
    {// Methods for the application
        public Product(UnitContext context)
            : base(context)
        {
        }

        public async Task StartAsync()
        {
            this.Context.CreateInstances();
            await this.Context.SendPrepareAsync();
            await this.Context.SendStartAsync();
        }
    }

    public MyUnit(UnitContext context)
        : base(context)
    {
    }
}
```

Build it directly, or add it to another builder:

```csharp
MyUnit.Product product = new MyUnit.Builder().Build(args);
await product.StartAsync();

UnitProduct application = new UnitBuilder()
    .AddBuilder(new MyUnit.Builder())
    .Configure(context => context.AddSingleton<IMyService, MyService>())
    .Build(args);
```

- In each phase, the delegates of the added builders run first. The application can therefore override their settings.
- The same builder object runs only once, even if several builders add it. Two objects of the same class both run.
- Only the builder that calls `Build()` creates its product. The products of added builders are not registered.
- To share configuration data between builders, implement `IUnitCustomContext` and call `context.GetCustomContext<TContext>()`. Its `Configure` method runs once, after all `Configure` delegates. Request it before `PostConfigure`.

### Units and Lifecycle

| Method of `UnitContext` | Method of the units | When to send it |
| --- | --- | --- |
| `SendPrepareAsync()` | `IUnitPreparable.PrepareAsync` | First, once |
| `SendLoadAsync()` | `IUnitPersistable.LoadAsync` | After preparing, once |
| `SendStartAsync()` | `IUnitExecutable.StartAsync` | Before the main processing |
| `SendStopAsync()` | `IUnitExecutable.StopAsync` | After the main processing. The units can be started again. |
| `SendSaveAsync()` | `IUnitPersistable.SaveAsync` | After stopping, because running units can still change their data. It can also be sent periodically. |
| `SendTerminateAsync()` | `IUnitExecutable.TerminateAsync` | Last, once |

- Arc.Unit does not send anything by itself and does not check the order. Send the notifications you need, in the order of this table.
- Only existing units are notified. Register a unit with `AddSingletonUnit<TUnit>()`, and call `CreateInstances()` once before the first notification.
- Units are called in the order in which they were created, without waiting for each other. This is the order of registration, but a unit that is injected into another one is created first. The returned task completes when all units have completed.
- Make the methods `async`. If a method throws before it returns a task, the units after it are not called, and the units before it are not awaited.
- To inject a unit through an interface, add `context.Services.AddSingleton<IMyUnit>(x => x.GetRequiredService<MyUnit>())`.

`StartAsync` must return soon, so run long processing in a background task:

```csharp
public class PollingUnit(UnitContext context, ILogger<PollingUnit> logger)
    : UnitBase(context), IUnitExecutable
{
    private TaskCore? worker;

    async Task IUnitExecutable.StartAsync(UnitContext unitContext, CancellationToken cancellationToken)
    {
        this.worker = new TaskCore(unitContext.ExecutionRoot, async core =>
        {// Catch and log exceptions here, because they are not reported.
            while (await core.TryDelay(TimeSpan.FromSeconds(1)))
            {// Repeats until StopAsync() or ExecutionRoot.RequestTermination() is called.
                logger.GetWriter()?.Write("Polling");
            }
        });
    }

    async Task IUnitExecutable.StopAsync(UnitContext unitContext, CancellationToken cancellationToken)
    {
        if (this.worker is { } worker)
        {
            worker.RequestTermination();
            await worker.WaitForTerminationAsync();
        }
    }

    async Task IUnitExecutable.TerminateAsync(UnitContext unitContext, CancellationToken cancellationToken)
    {
    }
}
```

### Options

An options type is a class with a parameterless constructor. A record is convenient because of `with`:

```csharp
public record MyOptions
{
    public int Interval { get; init; } = 10;
}

public class MyService(MyOptions options) : IMyService
{
    public int Interval => options.Interval;
}

builder
    .Configure(context => context.AddSingleton<MyOptions>()) // Makes the options injectable.
    .PostConfigure(context =>
    {
        context.SetOptions(context.GetOrCreateOptions<MyOptions>() with { Interval = 5 });
    });
```

- There is one shared object for each options type. `SetOptions` copies all fields into it, so services that already have the object see the new values.
- `GetOrCreateOptions` in `PreConfigure` or `Configure` also makes the options injectable. It is safe to use it together with `AddSingleton<MyOptions>()`: both refer to the same object. Do not register an object of your own, because it is ignored in this case. Use `SetOptions` instead.
- Options that are not registered and are first used in `PostConfigure` are only available from `UnitContext.GetOptions<TOptions>()`.

`UnitOptions` contains the name and the directories of the unit. Set them through the `context` of the builder:

| Property | Default | Command-line option |
| --- | --- | --- |
| `UnitName` | Name of the entry assembly | |
| `ProgramDirectory` | Current directory | `-ProgramDirectory` |
| `DataDirectory` | Empty string | `-DataDirectory` |

The command-line options are applied before `PreConfigure`, so a simple assignment overrides them. To set a default value:

```csharp
builder.PreConfigure(context =>
{
    if (string.IsNullOrEmpty(context.DataDirectory))
    {// -DataDirectory is not specified.
        context.DataDirectory = "Data";
    }
});
```

A relative directory on the command line is combined with the current directory. Apart from this, Arc.Unit only stores the values: it does not change the current directory, and does not put log files in `DataDirectory`.

### Logging

Inject `ILogger<TLogSource>`, get a writer for a level, and write a message:

```csharp
public class Worker(ILogger<Worker> logger)
{
    public void Process(int count)
    {
        logger.GetWriter()?.Write("Started"); // Information
        logger.GetWriter(LogLevel.Warning)?.Write($"Count: {count}", 26); // With an event ID
    }
}
```

```console
12:34:56.789 [INF Worker] Started
12:34:56.790 [WRN Worker(001A)] Count: 3
```

- The levels are `Debug`, `Information` (default), `Warning`, `Error`, and `Fatal`.
- `GetWriter` returns null if such logs are not written. `?.` then skips the call, and the message is not even created.
- **This is not `Microsoft.Extensions.Logging`.** There is no `LogInformation`, no message template, and no exception parameter. Use interpolated strings, and write `exception.ToString()`.
- `ILogger` without a type argument writes logs without a source name. If the source is known only at run time, use `ILogService.GetLogger(Type)`.

By default, all logs, including `Debug`, are written to the console. To change this, add a resolver, which selects the output for each log source and level:

```csharp
builder
    .Configure(context =>
    {
        context.ClearLogOutputResolvers(); // Removes the default resolver.
        context.AddLogOutputResolver(x =>
        {
            if (x.LogLevel >= LogLevel.Information)
            {
                x.SetOutput<ConsoleAndFileLogOutput>();
            }
            else if (x.LogSourceType == typeof(Worker))
            {// Debug logs of Worker. The other debug logs have no output, and are not written.
                x.SetOutput<ConsoleLogOutput>();
            }
        });
    })
    .PostConfigure(context =>
    {
        context.SetOptions(context.GetOrCreateOptions<FileLogOutputOptions>() with
        {
            FilePath = Path.Combine(context.DataDirectory, "Logs/Log.txt"), // Logs/Log20260101.txt
        });
    });
```

- The result is stored for each source and level. Do not use conditions that change at run time; use a [filter](#filters-and-custom-outputs) for them.
- Resolvers run in the order in which they were added, and later ones can change the result of earlier ones.
- Each source and level has one output. `ConsoleAndFileLogOutput` combines two.

### Log Outputs

| Output | Destination |
| --- | --- |
| `ConsoleLogOutput` | The console. Logs are written immediately. |
| `FileLogOutput<FileLogOutputOptions>` | One file per day. A background worker writes the logs every second. |
| `ConsoleAndFileLogOutput` | Both of the above. |
| `MemoryLogOutput` | Memory, for example in tests. `GetRequiredService<MemoryLogOutput>().ToUtf8Array()` returns the UTF-8 text. |
| `EmptyLogOutput` | None. The logs are discarded. |

Set the options in `PostConfigure`:

| Options | Default | Meaning |
| --- | --- | --- |
| **`FileLogOutputOptions`** | | |
| `FilePath` | `Log.txt` | The UTC date is inserted before the extension. The directory is created. A relative path is combined with the current directory. |
| `MaxLogCapacityInMegabytes` | `10` | When the total size exceeds this limit, the oldest files are deleted, including the file of today if necessary. `0` does not mean unlimited: it deletes all files. |
| `ClearLogsAtStartup` | `false` | Deletes the existing log files when the output is created. |
| `MaxQueueLength` | `1_000` | Number of logs waiting to be written. **New logs are discarded while the queue is full**, for example if a loop writes thousands of logs. `0` means unlimited. |
| **`ConsoleLogOutputOptions`** | | |
| `EnableBuffering` | `false` | `true` lets a background worker write the logs every 40 ms. This is faster, but does not keep the order with other console output. |
| `MaxQueueLength` | `1_000` | The same as above. Used only with `EnableBuffering`. |
| **`MemoryLogOutputOptions`** | | |
| `MaxRetainedBytes` | `100_000_000` | The oldest logs are removed when the size exceeds this limit. `0` means unlimited. |

All of them have `FormatterOptions` for the format `Timestamp [Level Source(EventId)] Message`: `TimestampFormat` (null omits it), `UseLocalTimestamp`, `EventIdFormat` (default `X4`, null omits it), `EnableColor`, `SourceColor`, and `MessageColor`.

```csharp
builder.PostConfigure(context =>
{
    var options = context.GetOrCreateOptions<ConsoleLogOutputOptions>();
    context.SetOptions(options with
    {
        FormatterOptions = options.FormatterOptions with { EnableColor = false, TimestampFormat = "HH:mm:ss" },
    });
});
```

- **A second log file**: derive a record from `FileLogOutputOptions`, register it with `AddSingleton<MyFileOptions>()`, set its own `FilePath` in `PostConfigure`, and select `FileLogOutput<MyFileOptions>` in a resolver.
- **File errors are not reported.** If another program has locked the file, the logs are kept and written later. They are discarded if they exceed 4 MB, or if the file is still locked at the end.
- **`LogUnit`** controls the buffered logs. `FlushAsync()` writes them now, `FlushConsoleAsync()` does this only for the console, and `FlushAndTerminateAsync()` also stops the background workers. `LogUnit.SetTimestampOffset(offset)` adjusts the time of all logs in the process.

### Filters and Custom Outputs

A filter is called for each log. It can discard the log, or change its output and level. An output writes the log:

```csharp
public class MyLogFilter : ILogFilter
{
    public LogWriter? Filter(LogFilterContext context)
    {
        if (context.EventId == 1)
        {
            return null; // Discards the log.
        }
        else if (context.LogLevel == LogLevel.Error)
        {
            return context.LogService.GetWriter<Worker>(LogLevel.Fatal); // Uses the output and level of this writer.
        }

        return context.OriginalWriter; // Writes the log normally.
    }
}

public class TraceLogOutput : ILogOutput
{
    private readonly SimpleLogFormatter formatter = new(new SimpleLogFormatterOptions(false));

    public void Output(LogEvent logEvent)
        => System.Diagnostics.Trace.WriteLine(this.formatter.Format(logEvent));
}

builder.Configure(context =>
{
    context.AddSingleton<MyLogFilter>();
    context.AddSingleton<TraceLogOutput>();
    context.AddLogOutputResolver(x => x.SetOutputAndFilter<TraceLogOutput, MyLogFilter>());
});
```

- Register filters and outputs as singletons. They can be called from several threads at the same time.
- Their exceptions reach the code that writes the log, so handle errors inside an output.
- To buffer logs, derive from `BufferedLogOutput`, and override `Output` and `FlushAsync`.

### Command-Line Arguments

`Build(args)` parses the arguments into options (`-name value`) and values. Read them in `PreConfigure`:

```csharp
builder.PreConfigure(context =>
{// -mode Test file.txt --verbose
    if (context.Arguments.TryGetOptionValue("mode", out var mode))
    {
        context.UnitName = $"MyApp ({mode})"; // "Test"
    }

    var verbose = context.Arguments.ContainsOption("verbose"); // true
    var files = context.Arguments.GetValues(); // "file.txt"
});
```

- Option names ignore case and leading dashes. If an option is repeated, the first one is used.
- The argument after an option name is its value, unless it starts with `-`. In `--verbose file.txt`, `file.txt` is the value of `verbose`.
- `-name=value` is not supported, and `-5` is read as an option name.

This parser is intended for a few settings that are needed during the build. For commands, help, and validation, use SimpleCommandLine.

### Commands

[SimpleCommandLine](https://github.com/archi-Doc/SimpleCommandLine) (a separate package) parses the arguments and runs commands, which are created by the DI container:

```csharp
using SimpleCommandLine;

var product = new UnitBuilder()
    .Configure(context => context.AddCommand<GreetCommand, GreetOptions>())
    .Build(args);

// This is the main processing (step 3 of Quick Start). The token lets Ctrl+C cancel the command.
await product.Context.CreateSimpleParser()
    .ParseAndExecute(args, product.Context.ExecutionRoot.CancellationToken); // greet -name Ada

public class GreetOptions
{
    [SimpleOption("name", IsRequired = true)]
    public string Name { get; set; } = string.Empty;
}

[SimpleCommand("greet")]
public class GreetCommand(ILogger<GreetCommand> logger) : ISimpleCommand<GreetOptions>
{
    public async Task Execute(GreetOptions options, string[] args, CancellationToken cancellationToken)
        => logger.GetWriter()?.Write($"Hello, {options.Name}!");
}
```

- The first argument selects the command. If it matches none, the default command runs, which is normally the first registered one. Therefore, put options for the build, such as `-DataDirectory`, after the command name. The command receives them in `args`.
- Register nested options types with `context.AddOptionsType<TOptions>()`.
- Commands are scoped services, but the parser uses the root provider. To use a scope, create it with `CreateAsyncScope()`, and pass `SimpleParserOptions.Standard with { ServiceProvider = scope.ServiceProvider }` to `CreateSimpleParser`.
- The methods of Arc.Unit itself, such as `context.AddCommand(typeof(MyCommand))`, only register and store the types. They are intended for other parsers, which can read `UnitContext.CommandTypes`. SimpleCommandLine requires its own generic methods.

### Console Service

Use `IConsoleService` instead of `Console`, so that the console can be replaced:

```csharp
public class Prompt(IConsoleService console)
{
    public async Task<string?> AskAsync(CancellationToken cancellationToken)
    {
        console.WriteLine("Enter a text.", ConsoleColor.Green);
        var result = await console.ReadLineAsync(cancellationToken);
        return result.IsSuccess ? result.Text : null;
    }
}
```

The interface has these members:

```csharp
void Write(string? message = null, ConsoleColor color = ConsoleHelper.DefaultColor);
void Write(ReadOnlySpan<char> message, ConsoleColor color = ConsoleHelper.DefaultColor);
void WriteLine(string? message = null, ConsoleColor color = ConsoleHelper.DefaultColor);
void WriteLine(ReadOnlySpan<char> message, ConsoleColor color = ConsoleHelper.DefaultColor);
Task<InputResult> ReadLineAsync(CancellationToken cancellationToken = default);
ConsoleKeyInfo ReadKey(bool intercept);
bool KeyAvailable { get; }
bool EnableColor { get; set; }
```

- `ReadLineAsync` does not throw. Its result is `Success` (the text can be empty), `Canceled` (by the token), or `Terminated` (the input has ended or failed). In a loop, stop at any result other than `Success`.
- To replace the console, call `context.AddSingleton<IConsoleService, MyConsoleService>()`. The console logs use it too. `EmptyConsoleService` discards all output, and returns empty lines.
- Colors are written as escape sequences, even if the output is redirected to a file. Set `EnableColor` to `false` to disable them. The colors of logs have [their own setting](#log-outputs).

### Generic Host

`UnitServiceProviderFactory` uses a builder as the DI container of the .NET Generic Host (package `Microsoft.Extensions.Hosting`):

```csharp
using Microsoft.Extensions.Hosting;

var builder = new UnitBuilder().Configure(context => context.AddSingletonUnit<MyUnit>());
using var host = Host.CreateDefaultBuilder(args)
    .UseServiceProviderFactory(new UnitServiceProviderFactory(builder))
    .Build();

var context = host.Services.GetRequiredService<UnitContext>();
context.CreateInstances();
await context.SendPrepareAsync();
await context.SendStartAsync();

await host.StartAsync();
await host.WaitForShutdownAsync(); // Not RunAsync(), which disposes the services before it returns.

await context.SendStopAsync();
await context.SendTerminateAsync();
context.ExecutionRoot.RequestTermination();
await host.Services.GetRequiredService<LogUnit>().FlushAndTerminateAsync();
await context.ExecutionRoot.WaitForTerminationAsync(TerminationOptions.IncludeIndependent);
```

- The host builds the unit without arguments. It does not send the lifecycle notifications or flush the logs, so the application does this.
- The services of the host are added last, so they override those of the unit.
- The Web and Worker SDKs import `Microsoft.Extensions.Logging` in all files, which makes `ILogger` ambiguous. To avoid this, add `<Using Remove="Microsoft.Extensions.Logging" />` to an `ItemGroup` in the project file.

### Trimming and NativeAOT

Applications can be trimmed and published with NativeAOT:

```shell
dotnet publish -c Release -r win-x64 -p:PublishAot=true
```

- Use a class or an interface, not a struct, as the type argument of `ILogger<TLogSource>` and of your own open generic services. With NativeAOT, the DI container cannot create them for structs.
- Register commands with the generic methods of SimpleCommandLine.

### Helpers

- `PathHelper` combines paths (`GetRootedFile`, `GetRootedDirectory`), and has file methods that return a failure instead of throwing (`TryAppendAllBytesAsync`, `TryCreateDirectory`, `TryDeleteFile`, `TryDeleteDirectory`). `IsRunningInContainer` detects a container.
- `ConsoleHelper` provides escape sequences for colors and the cursor.

## Notes

### Common Mistakes

| Mistake | Result | Correct usage |
| --- | --- | --- |
| Registering a unit with `AddSingleton<MyUnit>()` | `CreateInstances()` does not create it, so it misses notifications. | `AddSingletonUnit<MyUnit>()` |
| Not calling `CreateInstances()` | Units that have not been created are not notified. There is no error. | Call it once after `Build`. |
| `AddSingletonUnit<MyUnit>()` and `AddSingleton<IMyUnit, MyUnit>()` | Two objects are created, and both are notified. | `context.Services.AddSingleton<IMyUnit>(x => x.GetRequiredService<MyUnit>())` |
| Exiting without `FlushAndTerminateAsync()` | The last logs of a file are lost. | See [Shutdown](#shutdown). |
| Writing thousands of logs in a short time | Logs over `MaxQueueLength` are discarded. There is no error. | Set `MaxQueueLength` to `0`. See [Log Outputs](#log-outputs). |
| `Build()` without `args` | `Arguments` is empty. | `Build(args)` |
| `Build(string.Join(' ', args))` | Values that contain spaces are split. | `Build(args)` |
| `SetOutput<MyOutput>()` without registration | The logs are discarded. There is no error. | `context.AddSingleton<MyOutput>()` |
| `SetFilter<MyFilter>()` or `SetOutput<FileLogOutput<MyFileOptions>>()` without registering `MyFilter` or `MyFileOptions` | `GetWriter` throws an exception. | Register the type with `context.AddSingleton`. |
| Importing both `Arc.Unit` and `Microsoft.Extensions.Logging` | `ILogger` and `LogLevel` are ambiguous. | Import one of them. See [Generic Host](#generic-host). |
| Enabling `ValidateScopes` with `SetServiceProviderFactory` | Singletons that use `ILogger<T>` cannot be created, because loggers are scoped. | Leave it disabled. |

### Shutdown

Shut down in this order, as in [Quick Start](#quick-start):

1. `SendStopAsync()`, `SendSaveAsync()` if units save data, and `SendTerminateAsync()`. The units can still write logs.
2. `ExecutionRoot.RequestTermination()`. It cancels `ExecutionRoot.CancellationToken` and the tasks of the unit, but not the log workers.
3. `LogUnit.FlushAndTerminateAsync()`. Logs that are written to a file after this are discarded.
4. `ExecutionRoot.WaitForTerminationAsync(TerminationOptions.IncludeIndependent)`. It waits for all tasks. If step 3 is missing, it can wait forever. To limit the time, pass a `TimeSpan` before the options.
5. Dispose the service provider, which disposes the services. The product does not do this.

Quick Start handles only Ctrl+C. Other events, such as `SIGTERM` (for example `docker stop`) and closing the console window, end the process immediately, and the last logs are lost. To handle them as well, add this code after the Ctrl+C handler:

```csharp
using System.Runtime.InteropServices;
using Arc;

using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, x =>
{
    x.Cancel = true; // Do not end the process immediately.
    root.RequestTermination();
});

var completed = new ManualResetEventSlim(); // Call completed.Set() after step 5.
AppCloseHandler.Register(() =>
{// The console window is closed (Windows). The process ends when this delegate returns.
    root.RequestTermination();
    completed.Wait(TimeSpan.FromSeconds(5));
});
```

`AppCloseHandler` uses only the first registered delegate, and also calls it when the process exits normally.

### Exceptions

- `Build` passes on exceptions from the delegates and constructors. The build can then be retried, and all delegates run again. After a successful build, another `Build` throws `InvalidOperationException`.
- `Send...Async` methods fail if a unit fails. If the methods of the units are `async`, the other units are still completed, and `await` throws the first exception.
- An exception in a `TaskCore` ends this background task, but is not reported, and the application continues. It is only stored in the `Task` property.
- `Write` passes on exceptions from filters and custom outputs. The built-in outputs do not throw if the console or the file is not available.

### State and Concurrency

- Configure and build from one thread.
- After the build, `UnitContext`, loggers, and log outputs can be used from any thread. Resolvers, filters, and custom outputs must be thread-safe.
- `SetOptions` is not atomic. Change options during the build, before other threads read them. In particular, do not change the options of a log output after it has been created.
- `UnitContext.IsTerminationRequested` is a flag for the application. Arc.Unit does not use it.

## Other Information

- **API documentation**: all public members have documentation comments. The package contains them in `lib/net11.0/Arc.Unit.xml`, together with those of a few internal types.
- **Status**: work in progress. Public names can still change.
- **Upgrading from 0.47.0 or earlier**: public names changed. See [Arc.Unit Renaming](https://github.com/archi-Doc/Arc.Unit/blob/main/doc/Arc.Unit%20Renaming.md).
- **Samples**: [QuickStart](https://github.com/archi-Doc/Arc.Unit/tree/main/QuickStart) is a console application with commands, a log filter, and a log file. [Playground](https://github.com/archi-Doc/Arc.Unit/tree/main/Playground) tries various features.
- **Dependencies**: `Arc.Collections`, `Arc.CrossChannel`, `Arc.Threading`, `Microsoft.Extensions.DependencyInjection`, and `Utf8StringInterpolation`. To define your own radio services for `UnitContext.Radio`, add a direct reference to `Arc.CrossChannel`, because it contains a source generator.
- **Development**: build with `dotnet build Arc.Unit.slnx`, and test with `dotnet test --project Arc.Unit.Tests/Arc.Unit.Tests.csproj`.
- **License**: MIT. See [LICENSE](https://github.com/archi-Doc/Arc.Unit/blob/main/LICENSE).
