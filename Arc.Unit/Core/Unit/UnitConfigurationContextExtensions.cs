// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Arc.Unit;

/// <summary>
/// Extension methods which register units and services from <see cref="IUnitConfigurationContext"/> (e.g. <c>context.AddSingleton&lt;MyService&gt;()</c>).
/// </summary>
/// <remarks>
/// These methods have the same meaning as the methods of <see cref="IServiceCollection"/>. If a service type is registered several times with <c>Add*</c>, the last registration is injected.
/// <c>TryAdd*</c> does nothing if the service type is already registered.<br/>
/// Use <see cref="IUnitConfigurationContext.Services"/> for factories, existing instances and open generic types.
/// </remarks>
public static class UnitConfigurationContextExtensions
{
    /// <summary>
    /// Registers a unit as a singleton, and lets <see cref="UnitContext.CreateInstances()"/> create it. This is the standard way to register a unit.
    /// </summary>
    /// <typeparam name="TUnit">The type of the unit.</typeparam>
    /// <param name="context">The configuration context.</param>
    /// <remarks>
    /// To inject the unit also as an interface, forward the interface to the same instance. A second registration such as <c>AddSingleton&lt;IMyUnit, MyUnit&gt;()</c> creates another instance, which is notified as well.
    /// </remarks>
    /// <example>
    /// <code>
    /// <![CDATA[
    /// context.AddSingletonUnit<MyUnit>();
    /// context.Services.AddSingleton<IMyUnit>(x => x.GetRequiredService<MyUnit>());
    /// ]]>
    /// </code>
    /// </example>
    public static void AddSingletonUnit<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TUnit>(this IUnitConfigurationContext context)
        where TUnit : UnitBase
    {
        context.Services.AddSingleton<TUnit>();
        context.RegisterInstanceCreation<TUnit>();
    }

    /// <summary>
    /// Registers <typeparamref name="TService"/> as a singleton (one instance is shared by the whole unit).
    /// </summary>
    /// <typeparam name="TService">The class to register. Its constructor parameters are injected.</typeparam>
    /// <param name="context">The configuration context.</param>
    public static void AddSingleton<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TService>(this IUnitConfigurationContext context)
        where TService : class => context.Services.AddSingleton<TService>();

    /// <summary>
    /// Registers <typeparamref name="TService"/> as a scoped service (one instance is created for each scope).
    /// </summary>
    /// <typeparam name="TService">The class to register. Its constructor parameters are injected.</typeparam>
    /// <param name="context">The configuration context.</param>
    public static void AddScoped<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TService>(this IUnitConfigurationContext context)
        where TService : class => context.Services.AddScoped<TService>();

    /// <summary>
    /// Registers <typeparamref name="TService"/> as a transient service (a new instance is created for each request).
    /// </summary>
    /// <typeparam name="TService">The class to register. Its constructor parameters are injected.</typeparam>
    /// <param name="context">The configuration context.</param>
    public static void AddTransient<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TService>(this IUnitConfigurationContext context)
        where TService : class => context.Services.AddTransient<TService>();

    /// <summary>
    /// Registers a class as a singleton (one instance is shared by the whole unit).
    /// </summary>
    /// <param name="context">The configuration context.</param>
    /// <param name="serviceType">The class to register. Its constructor parameters are injected.</param>
    public static void AddSingleton(this IUnitConfigurationContext context, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type serviceType) => context.Services.AddSingleton(serviceType);

    /// <summary>
    /// Registers a class as a scoped service (one instance is created for each scope).
    /// </summary>
    /// <param name="context">The configuration context.</param>
    /// <param name="serviceType">The class to register. Its constructor parameters are injected.</param>
    public static void AddScoped(this IUnitConfigurationContext context, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type serviceType) => context.Services.AddScoped(serviceType);

    /// <summary>
    /// Registers a class as a transient service (a new instance is created for each request).
    /// </summary>
    /// <param name="context">The configuration context.</param>
    /// <param name="serviceType">The class to register. Its constructor parameters are injected.</param>
    public static void AddTransient(this IUnitConfigurationContext context, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type serviceType) => context.Services.AddTransient(serviceType);

    /// <summary>
    /// Registers <typeparamref name="TService"/> as a singleton (one instance is shared by the whole unit) which is implemented by <typeparamref name="TImplementation"/>.
    /// </summary>
    /// <typeparam name="TService">The type to be injected, usually an interface.</typeparam>
    /// <typeparam name="TImplementation">The class which implements the service. Its constructor parameters are injected.</typeparam>
    /// <param name="context">The configuration context.</param>
    public static void AddSingleton<TService, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>(this IUnitConfigurationContext context)
        where TService : class
        where TImplementation : class, TService => context.Services.AddSingleton<TService, TImplementation>();

    /// <summary>
    /// Registers <typeparamref name="TService"/> as a scoped service (one instance is created for each scope) which is implemented by <typeparamref name="TImplementation"/>.
    /// </summary>
    /// <typeparam name="TService">The type to be injected, usually an interface.</typeparam>
    /// <typeparam name="TImplementation">The class which implements the service. Its constructor parameters are injected.</typeparam>
    /// <param name="context">The configuration context.</param>
    public static void AddScoped<TService, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>(this IUnitConfigurationContext context)
        where TService : class
        where TImplementation : class, TService => context.Services.AddScoped<TService, TImplementation>();

    /// <summary>
    /// Registers <typeparamref name="TService"/> as a transient service (a new instance is created for each request) which is implemented by <typeparamref name="TImplementation"/>.
    /// </summary>
    /// <typeparam name="TService">The type to be injected, usually an interface.</typeparam>
    /// <typeparam name="TImplementation">The class which implements the service. Its constructor parameters are injected.</typeparam>
    /// <param name="context">The configuration context.</param>
    public static void AddTransient<TService, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>(this IUnitConfigurationContext context)
        where TService : class
        where TImplementation : class, TService => context.Services.AddTransient<TService, TImplementation>();

    /// <summary>
    /// Registers <typeparamref name="TService"/> as a singleton (one instance is shared by the whole unit), unless the service type is already registered.
    /// </summary>
    /// <typeparam name="TService">The class to register. Its constructor parameters are injected.</typeparam>
    /// <param name="context">The configuration context.</param>
    public static void TryAddSingleton<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TService>(this IUnitConfigurationContext context)
        where TService : class => context.Services.TryAddSingleton<TService>();

    /// <summary>
    /// Registers <typeparamref name="TService"/> as a scoped service (one instance is created for each scope), unless the service type is already registered.
    /// </summary>
    /// <typeparam name="TService">The class to register. Its constructor parameters are injected.</typeparam>
    /// <param name="context">The configuration context.</param>
    public static void TryAddScoped<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TService>(this IUnitConfigurationContext context)
        where TService : class => context.Services.TryAddScoped<TService>();

    /// <summary>
    /// Registers <typeparamref name="TService"/> as a transient service (a new instance is created for each request), unless the service type is already registered.
    /// </summary>
    /// <typeparam name="TService">The class to register. Its constructor parameters are injected.</typeparam>
    /// <param name="context">The configuration context.</param>
    public static void TryAddTransient<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TService>(this IUnitConfigurationContext context)
        where TService : class => context.Services.TryAddTransient<TService>();

    /// <summary>
    /// Registers a class as a singleton (one instance is shared by the whole unit), unless the service type is already registered.
    /// </summary>
    /// <param name="context">The configuration context.</param>
    /// <param name="serviceType">The class to register. Its constructor parameters are injected.</param>
    public static void TryAddSingleton(this IUnitConfigurationContext context, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type serviceType) => context.Services.TryAddSingleton(serviceType);

    /// <summary>
    /// Registers a class as a scoped service (one instance is created for each scope), unless the service type is already registered.
    /// </summary>
    /// <param name="context">The configuration context.</param>
    /// <param name="serviceType">The class to register. Its constructor parameters are injected.</param>
    public static void TryAddScoped(this IUnitConfigurationContext context, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type serviceType) => context.Services.TryAddScoped(serviceType);

    /// <summary>
    /// Registers a class as a transient service (a new instance is created for each request), unless the service type is already registered.
    /// </summary>
    /// <param name="context">The configuration context.</param>
    /// <param name="serviceType">The class to register. Its constructor parameters are injected.</param>
    public static void TryAddTransient(this IUnitConfigurationContext context, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] Type serviceType) => context.Services.TryAddTransient(serviceType);

    /// <summary>
    /// Registers <typeparamref name="TService"/> as a singleton (one instance is shared by the whole unit) which is implemented by <typeparamref name="TImplementation"/>, unless the service type is already registered.
    /// </summary>
    /// <typeparam name="TService">The type to be injected, usually an interface.</typeparam>
    /// <typeparam name="TImplementation">The class which implements the service. Its constructor parameters are injected.</typeparam>
    /// <param name="context">The configuration context.</param>
    public static void TryAddSingleton<TService, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>(this IUnitConfigurationContext context)
        where TService : class
        where TImplementation : class, TService => context.Services.TryAddSingleton<TService, TImplementation>();

    /// <summary>
    /// Registers <typeparamref name="TService"/> as a scoped service (one instance is created for each scope) which is implemented by <typeparamref name="TImplementation"/>, unless the service type is already registered.
    /// </summary>
    /// <typeparam name="TService">The type to be injected, usually an interface.</typeparam>
    /// <typeparam name="TImplementation">The class which implements the service. Its constructor parameters are injected.</typeparam>
    /// <param name="context">The configuration context.</param>
    public static void TryAddScoped<TService, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>(this IUnitConfigurationContext context)
        where TService : class
        where TImplementation : class, TService => context.Services.TryAddScoped<TService, TImplementation>();

    /// <summary>
    /// Registers <typeparamref name="TService"/> as a transient service (a new instance is created for each request) which is implemented by <typeparamref name="TImplementation"/>, unless the service type is already registered.
    /// </summary>
    /// <typeparam name="TService">The type to be injected, usually an interface.</typeparam>
    /// <typeparam name="TImplementation">The class which implements the service. Its constructor parameters are injected.</typeparam>
    /// <param name="context">The configuration context.</param>
    public static void TryAddTransient<TService, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>(this IUnitConfigurationContext context)
        where TService : class
        where TImplementation : class, TService => context.Services.TryAddTransient<TService, TImplementation>();
}
