// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace Arc.Unit;

/// <summary>
/// The context of <see cref="UnitBuilder.Configure(Action{IUnitConfigurationContext})"/>, which registers services, units, commands and log outputs.
/// </summary>
/// <remarks>
/// Use the extension methods of <see cref="UnitConfigurationContextExtensions"/> to register services and units (e.g. <c>context.AddSingleton&lt;MyService&gt;()</c>).
/// </remarks>
public interface IUnitConfigurationContext : IUnitPreConfigurationContext, IUnitCommandContext
{
    /// <summary>
    /// Gets the service collection of the DI container. Use it for registrations which have no extension method (e.g. factories, existing instances and open generic types).
    /// </summary>
    IServiceCollection Services { get; }

    /// <summary>
    /// Adds a resolver, which selects the log output and the filter for each log source and level.
    /// </summary>
    /// <param name="resolver">The resolver to add.</param>
    /// <remarks>
    /// The resolvers run in the order in which they were added, and a later one can change the result of the earlier ones.
    /// The default resolver is the first, and writes all the levels to <see cref="ConsoleLogOutput"/>. Call <see cref="ClearLogOutputResolvers()"/> before this method to remove it.
    /// </remarks>
    /// <example>
    /// <code>
    /// <![CDATA[
    /// context.ClearLogOutputResolvers();
    /// context.AddLogOutputResolver(x =>
    /// {
    ///     if (x.LogLevel >= LogLevel.Information)
    ///     {// Debug has no output, and is not written.
    ///         x.SetOutput<ConsoleAndFileLogOutput>();
    ///     }
    /// });
    /// ]]>
    /// </code>
    /// </example>
    void AddLogOutputResolver(LogOutputResolver resolver);

    /// <summary>
    /// Removes all the resolvers which have been added so far, including the default one. No log is written unless another resolver is added.
    /// </summary>
    void ClearLogOutputResolvers();

    /// <summary>
    /// Registers a top-level command in the DI container, and adds it to <see cref="UnitContext.CommandTypes"/>.
    /// </summary>
    /// <param name="commandType">The type of the command. All its members are preserved when the application is trimmed, because a command-line parser may use reflection.</param>
    /// <param name="lifetime">The service lifetime of the command.</param>
    /// <returns><see langword="true"/> if the command was added; <see langword="false"/> if it had already been added.</returns>
    /// <remarks>
    /// Arc.Unit only stores the types, and a command-line parser runs the commands.<br/>
    /// With SimpleCommandLine, use its generic extension methods instead (e.g. <c>context.AddCommand&lt;MyCommand, MyOptions&gt;()</c>), which also register the command for the parser.
    /// </remarks>
    bool AddCommand([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type commandType, ServiceLifetime lifetime = ServiceLifetime.Scoped);

    /// <summary>
    /// Registers a command in the DI container, and adds it to <see cref="UnitContext.SubcommandTypes"/>, a second list which is separate from the top-level commands.
    /// </summary>
    /// <param name="commandType">The type of the command. All its members are preserved when the application is trimmed, because a command-line parser may use reflection.</param>
    /// <param name="lifetime">The service lifetime of the command.</param>
    /// <returns><see langword="true"/> if the command was added; <see langword="false"/> if it had already been added.</returns>
    /// <remarks>
    /// To add child commands to a specific command, use <see cref="IUnitCommandContext.GetCommandGroup(Type)"/>.
    /// </remarks>
    bool AddSubcommand([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type commandType, ServiceLifetime lifetime = ServiceLifetime.Scoped);

    /// <summary>
    /// Adds a type to the types which are created by <see cref="UnitContext.CreateInstances()"/>.
    /// </summary>
    /// <typeparam name="T">The service type. It must also be registered in the DI container.</typeparam>
    /// <remarks>
    /// <see cref="UnitConfigurationContextExtensions.AddSingletonUnit{TUnit}(IUnitConfigurationContext)"/> calls this method. Use this method directly for a unit which is registered in another way, or for a service which must be created at startup.
    /// </remarks>
    void RegisterInstanceCreation<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>();
}
