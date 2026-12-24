// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System;
using Arc.Threading;
using CrossChannel;
using Microsoft.Extensions.DependencyInjection;

namespace Arc.Unit;

/// <summary>
/// The context of a built unit. It provides the services, the options and the registered commands, and sends the lifecycle notifications to the units.
/// </summary>
/// <remarks>
/// One instance is shared by the whole unit. Get it from <see cref="UnitProduct.Context"/> or by constructor injection.<br/>
/// No notification is sent automatically. The application calls the methods, usually in this order: <see cref="CreateInstances()"/>, <see cref="SendPrepareAsync(CancellationToken)"/>,
/// <see cref="SendLoadAsync(CancellationToken)"/>, <see cref="SendStartAsync(CancellationToken)"/>, the main processing, <see cref="SendStopAsync(CancellationToken)"/>,
/// <see cref="SendSaveAsync(CancellationToken)"/> and <see cref="SendTerminateAsync(CancellationToken)"/>.<br/>
/// A notification calls the units in the order in which they were created, without waiting for the previous one to complete. The returned task completes when all the units have completed.
/// If units fail, <see langword="await"/> throws the first exception.<br/>
/// If a unit throws before returning a task, the exception is thrown immediately: the following units are not called, and the previous ones are not awaited. Implement the methods of the units as <see langword="async"/> to avoid this.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// var context = product.Context;
/// context.CreateInstances();
/// await context.SendPrepareAsync();
/// await context.SendLoadAsync();
/// await context.SendStartAsync();
///
/// // Main processing
///
/// await context.SendStopAsync();
/// await context.SendSaveAsync();
/// await context.SendTerminateAsync();
/// ]]>
/// </code>
/// </example>
public sealed class UnitContext
{
    #region FieldAndProperty

    /// <summary>
    /// Gets or sets a value indicating whether the application has requested termination. This is a flag for the application, and Arc.Unit does not use it.
    /// </summary>
    /// <remarks>
    /// It can be accessed from any thread. Setting it does not cancel anything. Call <c>ExecutionRoot.RequestTermination()</c> to cancel the threads and tasks.
    /// </remarks>
    public bool IsTerminationRequested
    {// Usually set by another thread (e.g. a Ctrl+C handler), so the value must not be cached by a polling loop.
        get => Volatile.Read(ref field);
        set => Volatile.Write(ref field, value);
    }

    /// <summary>
    /// Gets the root service provider. Use it to resolve services outside the constructors, or to create a scope.
    /// </summary>
    /// <remarks>
    /// The application disposes it at the end, after <see cref="LogUnit.FlushAndTerminateAsync()"/>.
    /// </remarks>
    public IServiceProvider ServiceProvider { get; private set; } = default!;

    /// <summary>
    /// Gets the root of the threads and tasks of the unit (Arc.Threading). Pass <c>ExecutionRoot.CancellationToken</c> to the main processing.
    /// </summary>
    /// <remarks>
    /// <c>ExecutionRoot.RequestTermination()</c> cancels the token and the tasks attached to the root (e.g. when Ctrl+C is pressed).
    /// The log workers keep running until <see cref="LogUnit.FlushAndTerminateAsync()"/> is called, so logs can be written during the termination.
    /// </remarks>
    public ExecutionRoot ExecutionRoot { get; private set; } = default!;

    /// <summary>
    /// Gets the unit name and the directories. This is the same instance as the injected <see cref="UnitOptions"/>.
    /// </summary>
    public UnitOptions Options { get; private set; } = new();

    /// <summary>
    /// Gets the radio (CrossChannel) which delivers the lifecycle notifications. It can also be used for the radio services of the application.
    /// </summary>
    public LocalRadio Radio { get; private set; } = default!;

    /// <summary>
    /// Gets the types which are created by <see cref="CreateInstances()"/>, in the order in which they were registered.
    /// </summary>
    public Type[] InstanceCreationTypes { get; private set; } = [];

    /// <summary>
    /// Gets the top-level command types, which were added with <see cref="IUnitConfigurationContext.AddCommand(Type, ServiceLifetime)"/>. They are intended for a command-line parser.
    /// </summary>
    public Type[] CommandTypes => this.GetCommandTypes(typeof(UnitBuilderContext.TopCommand));

    /// <summary>
    /// Gets the command types of the separate subcommand list, which were added with <see cref="IUnitConfigurationContext.AddSubcommand(Type, ServiceLifetime)"/>.
    /// </summary>
    public Type[] SubcommandTypes => this.GetCommandTypes(typeof(UnitBuilderContext.SubCommand));

    /// <summary>
    /// Gets the command types of all the groups. The key is the type which identifies the group (e.g. a parent command). Use <see cref="GetCommandTypes(Type)"/> to look up a group.
    /// </summary>
    public Dictionary<Type, Type[]> CommandTypesByGroup { get; private set; } = new();

    /// <summary>
    /// Gets the resolvers added with <see cref="IUnitConfigurationContext.AddLogOutputResolver(LogOutputResolver)"/>, in the order in which they run.
    /// </summary>
    public LogOutputResolver[] LogOutputResolvers { get; private set; } = [];

    private Dictionary<Type, object> optionTypeToInstance = new();

    #endregion

    /// <summary>
    /// Initializes a new instance of the <see cref="UnitContext"/> class. The DI container creates the instance, so applications do not call this constructor.
    /// </summary>
    public UnitContext()
    {
    }

    /// <summary>
    /// Gets an options instance which was registered in the DI container or created during the build.
    /// </summary>
    /// <typeparam name="TOptions">The type of the options.</typeparam>
    /// <returns>The options instance, or <see langword="null"/> if it does not exist.</returns>
    /// <remarks>
    /// Inject the options into the constructor if possible. Unlike injection, this method also finds options which were first used in the post-configuration phase.
    /// </remarks>
    public TOptions? GetOptions<TOptions>()
        where TOptions : class, new()
    {
        var options = this.ServiceProvider?.GetService<TOptions>();
        if (options is not null)
        {
            return options;
        }

        if (this.optionTypeToInstance.TryGetValue(typeof(TOptions), out var instance))
        {
            options = instance as TOptions;
        }

        return options;
    }

    /// <summary>
    /// Gets the command types of the specified group, in the order in which they were added.
    /// </summary>
    /// <param name="groupType">The type which identifies the group, usually the parent command (see <see cref="IUnitCommandContext.GetCommandGroup(Type)"/>).</param>
    /// <returns>The command types, or an empty array if the group does not exist.</returns>
    public Type[] GetCommandTypes(Type groupType)
    {
        if (this.CommandTypesByGroup.TryGetValue(groupType, out var array))
        {
            return array;
        }
        else
        {
            return Array.Empty<Type>();
        }
    }

    /// <summary>
    /// Creates the units registered with <see cref="UnitConfigurationContextExtensions.AddSingletonUnit{TUnit}(IUnitConfigurationContext)"/>, in the order in which they were registered. Call this once after the build, before the first notification.
    /// </summary>
    /// <remarks>
    /// Only existing units are notified. A unit which is created later (e.g. when it is injected) does not receive the notifications sent before.<br/>
    /// Types registered only with <see cref="IUnitConfigurationContext.RegisterInstanceCreation{T}()"/> are ignored if they are not registered in the DI container.
    /// </remarks>
    public void CreateInstances()
    {
        foreach (var x in this.InstanceCreationTypes)
        {
            _ = this.ServiceProvider.GetService(x);
        }
    }

    /// <summary>
    /// Calls <see cref="IUnitPreparable.PrepareAsync(UnitContext, CancellationToken)"/> of all the units. Send this first, once.
    /// </summary>
    /// <param name="cancellationToken">The token which is passed to the units.</param>
    /// <returns>A task which completes when all the units have completed, and fails if a unit fails.</returns>
    public Task SendPrepareAsync(CancellationToken cancellationToken = default)
        => this.Radio.Send<IUnitPreparable>().PrepareAsync(this, cancellationToken);

    /// <summary>
    /// Calls <see cref="IUnitExecutable.StartAsync(UnitContext, CancellationToken)"/> of all the units. This can be sent again after <see cref="SendStopAsync(CancellationToken)"/>.
    /// </summary>
    /// <param name="cancellationToken">The token which is passed to the units.</param>
    /// <returns>A task which completes when all the units have started, and fails if a unit fails.</returns>
    public Task SendStartAsync(CancellationToken cancellationToken = default)
        => this.Radio.Send<IUnitExecutable>().StartAsync(this, cancellationToken);

    /// <summary>
    /// Calls <see cref="IUnitExecutable.StopAsync(UnitContext, CancellationToken)"/> of all the units.
    /// </summary>
    /// <param name="cancellationToken">The token which is passed to the units.</param>
    /// <returns>A task which completes when all the units have stopped, and fails if a unit fails.</returns>
    public Task SendStopAsync(CancellationToken cancellationToken = default)
        => this.Radio.Send<IUnitExecutable>().StopAsync(this, cancellationToken);

    /// <summary>
    /// Calls <see cref="IUnitExecutable.TerminateAsync(UnitContext, CancellationToken)"/> of all the units. Send this once at the end of the application, before the logs are flushed.
    /// </summary>
    /// <param name="cancellationToken">The token which is passed to the units.</param>
    /// <returns>A task which completes when all the units have completed, and fails if a unit fails.</returns>
    public Task SendTerminateAsync(CancellationToken cancellationToken = default)
        => this.Radio.Send<IUnitExecutable>().TerminateAsync(this, cancellationToken);

    /// <summary>
    /// Calls <see cref="IUnitPersistable.LoadAsync(UnitContext, CancellationToken)"/> of all the units. Send this once after <see cref="SendPrepareAsync(CancellationToken)"/>.
    /// </summary>
    /// <param name="cancellationToken">The token which is passed to the units.</param>
    /// <returns>A task which completes when all the units have loaded their data, and fails if a unit fails.</returns>
    public Task SendLoadAsync(CancellationToken cancellationToken = default)
        => this.Radio.Send<IUnitPersistable>().LoadAsync(this, cancellationToken);

    /// <summary>
    /// Calls <see cref="IUnitPersistable.SaveAsync(UnitContext, CancellationToken)"/> of all the units.
    /// </summary>
    /// <remarks>
    /// Send this after <see cref="SendStopAsync(CancellationToken)"/>, because running units can still change their data. It can also be sent multiple times while the units are running (e.g. periodically).
    /// </remarks>
    /// <param name="cancellationToken">The token which is passed to the units.</param>
    /// <returns>A task which completes when all the units have saved their data, and fails if a unit fails.</returns>
    public Task SendSaveAsync(CancellationToken cancellationToken = default)
        => this.Radio.Send<IUnitPersistable>().SaveAsync(this, cancellationToken);

    /// <summary>
    /// Converts <see cref="UnitBuilderContext"/> to <see cref="UnitContext"/>.
    /// </summary>
    /// <param name="serviceProvider">The built service provider.</param>
    /// <param name="builderContext"><see cref="UnitBuilderContext"/>.</param>
    internal void FromBuilderToUnitContext(IServiceProvider serviceProvider, UnitBuilderContext builderContext)
    {
        this.ServiceProvider = serviceProvider;
        this.optionTypeToInstance = builderContext.OptionTypeToInstance;
        this.InstanceCreationTypes = builderContext.InstanceCreationSet.ToArray();
        this.LogOutputResolvers = builderContext.LogOutputResolvers.ToArray(); // Set before a service is created, since LogUnit copies it if the service depends on a logger.

        this.Radio = serviceProvider.GetRequiredService<LocalRadio>();
        this.ExecutionRoot = serviceProvider.GetRequiredService<ExecutionRoot>();
        var options = serviceProvider.GetRequiredService<UnitOptions>();
        options.CopyFrom(builderContext);
        this.Options = options;

        foreach (var x in builderContext.CommandGroups)
        {
            this.CommandTypesByGroup[x.Key] = x.Value.ToArray();
        }
    }

    internal void AddRadio(UnitBase unit)
    {
        if (unit is IUnitPreparable preparable)
        {
            this.Radio.Open(preparable, true);
        }

        if (unit is IUnitExecutable executable)
        {
            this.Radio.Open(executable, true);
        }

        if (unit is IUnitPersistable persistable)
        {
            this.Radio.Open(persistable, true);
        }
    }
}
