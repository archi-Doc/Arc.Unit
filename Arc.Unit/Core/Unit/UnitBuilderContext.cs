// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace Arc.Unit;

/// <summary>
/// Provides contextual information throughout the entire unit build process (PreConfigure, Configure, PostConfigure).
/// </summary>
internal class UnitBuilderContext : IUnitPreConfigurationContext, IUnitConfigurationContext, IUnitPostConfigurationContext
{
    public const string ProgramDirectoryOptionName = "ProgramDirectory";
    public const string DataDirectoryOptionName = "DataDirectory";

    /// <summary>
    /// Represents the top-level command group used for identifying types in the unit build process.
    /// </summary>
    internal class TopCommand
    {
    }

    /// <summary>
    /// Represents a subcommand group used for identifying types in the unit build process.
    /// </summary>
    internal class SubCommand
    {
    }

    #region FieldAndProperty

    /// <summary>
    /// Gets or sets a unit name.
    /// </summary>
    public string UnitName { get; set; }

    /// <summary>
    /// Gets or sets a program directory.
    /// </summary>
    public string ProgramDirectory { get; set; }

    /// <summary>
    /// Gets or sets a data directory.
    /// </summary>
    public string DataDirectory { get; set; }

    /// <summary>
    /// Gets command-line arguments.
    /// </summary>
    public UnitArguments Arguments { get; private set; }

    /// <summary>
    /// Gets <see cref="IServiceCollection"/>.
    /// </summary>
    public IServiceCollection Services { get; } = new ServiceCollection();

    public IServiceProvider ServiceProvider { get; internal set; } = default!;

    internal HashSet<Type> InstanceCreationSet { get; } = new();

    internal Dictionary<Type, CommandGroup> CommandGroups { get; } = new();

    internal List<LogOutputResolver> LogOutputResolvers { get; } = new();

    internal Dictionary<Type, object> OptionTypeToInstance { get; } = new();

    internal HashSet<UnitBuilder> ProcessedBuilders { get; } = new();

    internal List<IUnitCustomContext> CustomContexts { get; } = new(); // One instance per type, in the order of the first request.

    #endregion

    public UnitBuilderContext(string? args)
        : this(new UnitArguments(args))
    {
    }

    internal UnitBuilderContext(UnitArguments arguments)
    {
        this.UnitName = Assembly.GetEntryAssembly()?.GetName().Name ?? string.Empty;
        this.Arguments = arguments; // Arguments
        this.SetDirectory(); // Directory
    }

    #region IUnitPreConfigurationContext

    TContext IUnitPreConfigurationContext.GetCustomContext<TContext>()
    {
        foreach (var x in this.CustomContexts)
        {
            if (x.GetType() == typeof(TContext))
            {
                return (TContext)x;
            }
        }

        var context = new TContext();
        this.CustomContexts.Add(context);
        return context;
    }

    TOptions IUnitPreConfigurationContext.GetOrCreateOptions<TOptions>()
    {
        var options = this.ServiceProvider?.GetService<TOptions>();
        if (options is not null)
        {
            return options;
        }

        if (this.OptionTypeToInstance.TryGetValue(typeof(TOptions), out var instance))
        {
            return (TOptions)instance;
        }

        options = new();
        this.OptionTypeToInstance.Add(typeof(TOptions), options);
        return options;
    }

    void IUnitPreConfigurationContext.SetOptions<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TOptions>(TOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var baseOptions = ((IUnitPreConfigurationContext)this).GetOrCreateOptions<TOptions>();
        if (!ReferenceEquals(baseOptions, options))
        {// The registered instance cannot be replaced, so the values are copied into it.
            OptionsCopy.Copy(options, baseOptions);
        }
    }

    #endregion

    #region IUnitConfigurationContext

    void IUnitConfigurationContext.ClearLogOutputResolvers() => this.LogOutputResolvers.Clear();

    void IUnitConfigurationContext.AddLogOutputResolver(LogOutputResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        this.LogOutputResolvers.Add(resolver);
    }

    void IUnitConfigurationContext.RegisterInstanceCreation<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>() => this.InstanceCreationSet.Add(typeof(T));

    bool IUnitConfigurationContext.AddCommand([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type commandType, ServiceLifetime lifetime)
    {
        var group = ((IUnitCommandContext)this).GetTopLevelCommandGroup();
        return group.AddCommand(commandType, lifetime);
    }

    bool IUnitConfigurationContext.AddSubcommand([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type commandType, ServiceLifetime lifetime)
    {
        var group = ((IUnitCommandContext)this).GetSubcommandGroup();
        return group.AddCommand(commandType, lifetime);
    }

    #endregion

    #region IUnitCommandContext

    CommandGroup IUnitCommandContext.GetCommandGroup([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type groupType)
    {
        if (!this.CommandGroups.TryGetValue(groupType, out var commandGroup))
        {// The group type is only a key. Registering it here would fix the lifetime of a command added later (TryAdd).
            commandGroup = new(this);
            this.CommandGroups.Add(groupType, commandGroup);
        }

        return commandGroup;
    }

    CommandGroup IUnitCommandContext.GetTopLevelCommandGroup() => ((IUnitCommandContext)this).GetCommandGroup(typeof(TopCommand));

    CommandGroup IUnitCommandContext.GetSubcommandGroup() => ((IUnitCommandContext)this).GetCommandGroup(typeof(SubCommand));

    #endregion

    [MemberNotNull(nameof(ProgramDirectory), nameof(DataDirectory))]
    private void SetDirectory()
    {
        this.ProgramDirectory = GetDirectory(ProgramDirectoryOptionName) ?? Directory.GetCurrentDirectory();
        this.DataDirectory = GetDirectory(DataDirectoryOptionName) ?? string.Empty;

        string? GetDirectory(string optionName)
        {
            if (!this.Arguments.TryGetOptionValue(optionName, out var value))
            {
                return null;
            }

            return Path.IsPathRooted(value) ? value : Path.Combine(Directory.GetCurrentDirectory(), value);
        }
    }
}
