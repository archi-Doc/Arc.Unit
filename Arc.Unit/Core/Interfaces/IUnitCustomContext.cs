// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Implement this interface to share configuration data between builders, for example in a library which offers its own configuration methods.
/// </summary>
/// <remarks>
/// Get the shared instance with <see cref="IUnitPreConfigurationContext.GetCustomContext{TContext}()"/> in the delegates of the first two phases, and store the data in it.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// public class PluginContext : IUnitCustomContext
/// {
///     public List<Type> PluginTypes { get; } = new();
///
///     void IUnitCustomContext.Configure(IUnitConfigurationContext context)
///     {// Runs once after all the Configure() delegates.
///         foreach (var x in this.PluginTypes)
///         {
///             context.Services.AddSingleton(typeof(IPlugin), x);
///         }
///     }
/// }
///
/// // In the Configure() delegate of any builder
/// context.GetCustomContext<PluginContext>().PluginTypes.Add(typeof(MyPlugin));
/// ]]>
/// </code>
/// </example>
public interface IUnitCustomContext
{
    /// <summary>
    /// Uses the collected data to register services. This is called once, after the configuration delegates of all the builders and before the service provider is created.
    /// </summary>
    /// <param name="context">The configuration context. Another custom context can be requested from it, and is configured later if it is new.</param>
    void Configure(IUnitConfigurationContext context);
}
