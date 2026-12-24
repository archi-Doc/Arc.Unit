// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System;
using System.Diagnostics.CodeAnalysis;
using Arc.Threading;
using CrossChannel;
using Microsoft.Extensions.DependencyInjection;

namespace Arc.Unit;

/// <summary>
/// A <see cref="UnitBuilder"/> which creates a product of a custom type. Derive from it to define the builder of a reusable unit.
/// </summary>
/// <remarks>
/// <b>Unit = Builder + Product (Instance) + Function</b>: a reusable unit consists of a builder (this class) which registers the services, a product (<see cref="UnitProduct"/>) which is the built instance, and a function (<see cref="UnitBase"/>) which does the work.<br/>
/// See <see cref="UnitBuilder"/> for the build process.
/// </remarks>
/// <typeparam name="TProduct">The type of the product. It is created by the DI container as a singleton, so its public constructor can receive <see cref="UnitContext"/> and other registered services.</typeparam>
/// <example>
/// <code>
/// <![CDATA[
/// public class MyUnit : UnitBase
/// {
///     public class Builder : UnitBuilder<Product>
///     {
///         public Builder()
///         {
///             this.Configure(context => context.AddSingletonUnit<MyUnit>());
///         }
///     }
///
///     public class Product : UnitProduct
///     {
///         public Product(UnitContext context)
///             : base(context)
///         {
///         }
///     }
///
///     public MyUnit(UnitContext context)
///         : base(context)
///     {
///     }
/// }
///
/// MyUnit.Product product = new MyUnit.Builder().Build(args);
/// ]]>
/// </code>
/// </example>
public class UnitBuilder<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TProduct> : UnitBuilder
    where TProduct : UnitProduct
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UnitBuilder{TProduct}"/> class.
    /// </summary>
    public UnitBuilder()
    {
    }

    /// <inheritdoc/>
    public override TProduct Build(string? args = null) => this.Build<TProduct>(args);

    /// <inheritdoc/>
    public override TProduct Build(string[] args) => this.Build<TProduct>(args);

    /// <inheritdoc/>
    public override UnitBuilder<TProduct> AddBuilder(UnitBuilder unitBuilder)
        => (UnitBuilder<TProduct>)base.AddBuilder(unitBuilder);

    /// <inheritdoc/>
    public override UnitBuilder<TProduct> PreConfigure(Action<IUnitPreConfigurationContext> configureDelegate)
        => (UnitBuilder<TProduct>)base.PreConfigure(configureDelegate);

    /// <inheritdoc/>
    public override UnitBuilder<TProduct> Configure(Action<IUnitConfigurationContext> configureDelegate)
        => (UnitBuilder<TProduct>)base.Configure(configureDelegate);

    /// <inheritdoc/>
    public override UnitBuilder<TProduct> PostConfigure(Action<IUnitPostConfigurationContext> configureDelegate)
        => (UnitBuilder<TProduct>)base.PostConfigure(configureDelegate);

    /// <inheritdoc/>
    public override TProduct GetBuiltProduct() => (TProduct)base.GetBuiltProduct();
}

/// <summary>
/// Collects configuration delegates, creates the DI container, and returns a <see cref="UnitProduct"/>. This is the starting point of Arc.Unit.
/// </summary>
/// <remarks>
/// <c>Build()</c> runs the delegates in three phases:
/// <list type="number">
/// <item><description><see cref="PreConfigure(Action{IUnitPreConfigurationContext})"/>: read the arguments, set the unit name and the directories, and prepare options.</description></item>
/// <item><description><see cref="Configure(Action{IUnitConfigurationContext})"/>: register services, units, commands and log outputs. The service provider is created after this phase.</description></item>
/// <item><description><see cref="PostConfigure(Action{IUnitPostConfigurationContext})"/>: set the final values of the options. The service provider is available.</description></item>
/// </list>
/// In each phase, the delegates of the builders added with <see cref="AddBuilder(UnitBuilder)"/> run first, and then the delegates of this builder in the order in which they were added.<br/>
/// A builder can be built only once. It is not thread-safe.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// var product = new UnitBuilder()
///     .Configure(context => context.AddSingletonUnit<MyUnit>())
///     .Build(args);
///
/// product.Context.CreateInstances(); // Creates MyUnit.
/// await product.Context.SendPrepareAsync(); // Calls IUnitPreparable.PrepareAsync() of the units.
/// ]]>
/// </code>
/// </example>
public class UnitBuilder
{
    #region FieldAndProperty

    private static readonly Func<IServiceCollection, IServiceProvider> DefaultServiceProviderFactory =
        static services => ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);

    private readonly List<Action<IUnitPreConfigurationContext>> preConfigureActions = new();
    private readonly List<Action<IUnitConfigurationContext>> configureActions = new();
    private readonly List<Action<IUnitPostConfigurationContext>> postConfigureActions = new();
    private readonly List<UnitBuilder> unitBuilders = new();
    private UnitProduct? builtUnit;
    private int building;
    private Func<IServiceCollection, IServiceProvider> serviceProviderFactory = DefaultServiceProviderFactory;

    #endregion

    /// <summary>
    /// Initializes a new instance of the <see cref="UnitBuilder"/> class.
    /// </summary>
    public UnitBuilder()
    {
    }

    /// <summary>
    /// Gets or sets an additional configuration delegate for a derived builder. It runs after the delegates which were added to this builder with <see cref="Configure(Action{IUnitConfigurationContext})"/>.
    /// </summary>
    protected Action<IUnitConfigurationContext>? CustomConfiguration { get; set; }

    /// <summary>
    /// Builds the unit with the arguments passed to <c>Main(string[] args)</c>.
    /// </summary>
    /// <param name="args">The command-line arguments. Each element is one argument, and its spaces and quotes are preserved. The parsed arguments are available as <see cref="IUnitPreConfigurationContext.Arguments"/>.</param>
    /// <returns>The product. Use its <see cref="UnitProduct.Context"/> to resolve services and to start the units.</returns>
    /// <exception cref="InvalidOperationException">The unit was already built, or another build is in progress.</exception>
    /// <remarks>
    /// This method does not create or start the units. Call <see cref="UnitContext.CreateInstances()"/> and the <c>Send*Async()</c> methods afterwards.<br/>
    /// An exception thrown by a delegate is passed to the caller. The build can then be retried, and all the delegates run again.
    /// </remarks>
    public virtual UnitProduct Build(string[] args) => this.Build<UnitProduct>(args);

    /// <summary>
    /// Builds the unit with an argument string, or without arguments.
    /// </summary>
    /// <param name="args">
    /// The command line, which is split at spaces (e.g. <c>-mode Test "a b"</c>). Text enclosed in <c>"</c>, <c>'</c>, <c>"""</c> (these quotes are removed) or <c>{}</c> is kept together. Outside of them, <c>|</c> is a separate argument.
    /// A quote after a backslash does not end the text, so a quoted path must not end with a backslash.<br/>
    /// If it is omitted, the unit has no arguments. The arguments of the process are not read automatically.
    /// </param>
    /// <returns>The product. Use its <see cref="UnitProduct.Context"/> to resolve services and to start the units.</returns>
    /// <exception cref="InvalidOperationException">The unit was already built, or another build is in progress.</exception>
    /// <remarks>
    /// Use <see cref="Build(string[])"/> for the arguments of <c>Main</c>. Do not join them into a string, since the boundaries of the arguments would be lost.<br/>
    /// This method does not create or start the units. Call <see cref="UnitContext.CreateInstances()"/> and the <c>Send*Async()</c> methods afterwards.
    /// </remarks>
    public virtual UnitProduct Build(string? args = null) => this.Build<UnitProduct>(args);

    /// <summary>
    /// Adds another builder, whose delegates also run when this builder is built.
    /// </summary>
    /// <param name="unitBuilder">The builder to add. It only provides its delegates, and is not built by itself.</param>
    /// <returns>This builder for method chaining.</returns>
    /// <remarks>
    /// In each phase, the added builders run before the delegates of this builder, which can therefore override their settings.<br/>
    /// The same builder object runs only once, even if it is added several times or through several builders. Two objects of the same class both run.
    /// </remarks>
    public virtual UnitBuilder AddBuilder(UnitBuilder unitBuilder)
    {
        ArgumentNullException.ThrowIfNull(unitBuilder);
        this.unitBuilders.Add(unitBuilder);
        return this;
    }

    /// <summary>
    /// Adds a delegate to the pre-configuration phase, which runs first.
    /// </summary>
    /// <param name="configureDelegate">The delegate which pre-configures the unit.</param>
    /// <returns>This builder for method chaining.</returns>
    /// <remarks>
    /// Use this phase to read the arguments, to load settings, to set the unit name and the directories, and to prepare options.<br/>
    /// This method can be called multiple times, and all the delegates run.
    /// </remarks>
    public virtual UnitBuilder PreConfigure(Action<IUnitPreConfigurationContext> configureDelegate)
    {
        ArgumentNullException.ThrowIfNull(configureDelegate);
        this.preConfigureActions.Add(configureDelegate);
        return this;
    }

    /// <summary>
    /// Adds a delegate to the configuration phase, which registers services, units, commands and log outputs.
    /// </summary>
    /// <param name="configureDelegate">The delegate which configures the unit.</param>
    /// <returns>This builder for method chaining.</returns>
    /// <remarks>
    /// The service provider is created after this phase, so services cannot be registered later.<br/>
    /// This method can be called multiple times, and all the delegates run.
    /// </remarks>
    public virtual UnitBuilder Configure(Action<IUnitConfigurationContext> configureDelegate)
    {
        ArgumentNullException.ThrowIfNull(configureDelegate);
        this.configureActions.Add(configureDelegate);
        return this;
    }

    /// <summary>
    /// Adds a delegate to the post-configuration phase, which runs after the service provider has been created.
    /// </summary>
    /// <param name="configureDelegate">The delegate which post-configures the unit.</param>
    /// <returns>This builder for method chaining.</returns>
    /// <remarks>
    /// Use this phase to set the final values of the options (e.g. a log file path which depends on the data directory). Services can be resolved, but not registered.<br/>
    /// This method can be called multiple times, and all the delegates run.
    /// </remarks>
    public virtual UnitBuilder PostConfigure(Action<IUnitPostConfigurationContext> configureDelegate)
    {
        ArgumentNullException.ThrowIfNull(configureDelegate);
        this.postConfigureActions.Add(configureDelegate);
        return this;
    }

    /// <summary>
    /// Gets the product which was returned by <c>Build()</c>.
    /// </summary>
    /// <returns>The product.</returns>
    /// <exception cref="InvalidOperationException">The unit has not been built yet.</exception>
    public virtual UnitProduct GetBuiltProduct()
    {
        if (this.builtUnit == null)
        {
            throw new InvalidOperationException("The unit has not been built yet.");
        }

        return this.builtUnit;
    }

    /// <summary>
    /// Replaces the function which creates the <see cref="IServiceProvider"/> from the registered services. Call this before <c>Build()</c>.
    /// </summary>
    /// <param name="factory">The function which creates the service provider.</param>
    /// <remarks>
    /// The default is <see cref="ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(IServiceCollection)"/>. The factories of the added builders are not used.<br/>
    /// Do not enable <see cref="ServiceProviderOptions.ValidateScopes"/> if singletons (e.g. units) receive <see cref="ILogger{TLogSource}"/>, because loggers are scoped services.
    /// </remarks>
    public void SetServiceProviderFactory(Func<IServiceCollection, IServiceProvider> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        this.serviceProviderFactory = factory;
    }

    internal virtual TUnit Build<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TUnit>(string[] args)
        where TUnit : UnitProduct
        => this.Build<TUnit>(new UnitBuilderContext(new UnitArguments(args)));

    internal virtual TUnit Build<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TUnit>(string? args)
        where TUnit : UnitProduct
        => this.Build<TUnit>(new UnitBuilderContext(args));

    private TUnit Build<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TUnit>(UnitBuilderContext builderContext)
        where TUnit : UnitProduct
    {
        if (Interlocked.CompareExchange(ref this.building, 1, 0) != 0)
        {
            throw new InvalidOperationException("A build is already in progress.");
        }

        try
        {
            if (this.builtUnit is not null)
            {
                throw new InvalidOperationException("The unit has already been built.");
            }

            return this.BuildCore<TUnit>(builderContext);
        }
        finally
        {
            Volatile.Write(ref this.building, 0);
        }
    }

    private TUnit BuildCore<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TUnit>(UnitBuilderContext builderContext)
        where TUnit : UnitProduct
    {
        // Pre-configuration
        this.PreConfigureInternal(builderContext);

        // Configuration: UnitLogger
        LogUnit.Configure(builderContext);

        // Configuration
        builderContext.ProcessedBuilders.Clear();
        this.ConfigureInternal(builderContext);

        // Custom configuration
        for (var i = 0; i < builderContext.CustomContexts.Count; i++)
        {// A custom context may request another custom context, which is appended to the list and configured later in this loop.
            builderContext.CustomContexts[i].Configure(builderContext);
        }

        // Register other services
        builderContext.TryAddSingleton<ExecutionRoot>();
        builderContext.TryAddSingleton<UnitContext>();
        builderContext.TryAddSingleton<UnitOptions>();
        builderContext.TryAddSingleton<TUnit>();
        builderContext.TryAddSingleton<IConsoleService, ConsoleService>();
        builderContext.Services.AddCrossChannel(true); // builderContext.TryAddSingleton<RadioClass>();

        // Options instances
        foreach (var x in builderContext.OptionTypeToInstance)
        {
            builderContext.Services.Add(ServiceDescriptor.Singleton(x.Key, x.Value));
        }

        // Create a service provider
        var serviceProvider = this.serviceProviderFactory(builderContext.Services);
        builderContext.ServiceProvider = serviceProvider;

        UnitContext? unitContext = null;
        try
        {
            // BuilderContext to UnitContext.
            unitContext = serviceProvider.GetRequiredService<UnitContext>();
            unitContext.FromBuilderToUnitContext(serviceProvider, builderContext);

            // Post-configuration
            builderContext.ProcessedBuilders.Clear();
            this.PostConfigureInternal(builderContext);
            unitContext.Options.CopyFrom(builderContext);

            var unit = serviceProvider.GetRequiredService<TUnit>();
            this.builtUnit = unit;
            return unit;
        }
        catch
        {
            unitContext?.ExecutionRoot?.RequestTermination(TerminationOptions.IncludeIndependent);
            try
            {
                (serviceProvider as IDisposable)?.Dispose();
            }
            catch
            {// Best-effort cleanup (e.g. an IAsyncDisposable-only service throws): the original exception must not be replaced.
            }

            throw;
        }
    }

    private void PreConfigureInternal(UnitBuilderContext context)
    {// Pre-configuration
        if (!context.ProcessedBuilders.Add(this))
        {// Already processed.
            return;
        }

        // Unit builders
        foreach (var x in this.unitBuilders)
        {
            x.PreConfigureInternal(context);
        }

        // Actions
        foreach (var x in this.preConfigureActions)
        {
            x(context);
        }
    }

    private void ConfigureInternal(UnitBuilderContext context)
    {// Configuration
        if (!context.ProcessedBuilders.Add(this))
        {// Already processed.
            return;
        }

        // Unit builders
        foreach (var x in this.unitBuilders)
        {
            x.ConfigureInternal(context);
        }

        // Actions
        foreach (var x in this.configureActions)
        {
            x(context);
        }

        // Custom configuration
        this.CustomConfiguration?.Invoke(context);
    }

    private void PostConfigureInternal(UnitBuilderContext context)
    {// Post-configuration
        if (!context.ProcessedBuilders.Add(this))
        {// Already processed.
            return;
        }

        // Unit builders
        foreach (var x in this.unitBuilders)
        {
            x.PostConfigureInternal(context);
        }

        // Actions
        foreach (var x in this.postConfigureActions)
        {
            x(context);
        }
    }
}
