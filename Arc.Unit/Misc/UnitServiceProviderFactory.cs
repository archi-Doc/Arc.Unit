// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using Microsoft.Extensions.DependencyInjection;

namespace Arc.Unit;

/// <summary>
/// Uses a <see cref="UnitBuilder"/> as the DI container of the .NET Generic Host.
/// </summary>
/// <remarks>
/// The services of the host are added to the unit, and <c>host.Services</c> is the service provider of the unit. They are added last, so they override the registrations of the unit.<br/>
/// The host builds the unit without arguments. It does not send the lifecycle notifications or flush the logs, so the application does this with <see cref="UnitContext"/> and <see cref="LogUnit"/>.
/// Do not use <c>RunAsync()</c> of the host, because it disposes the services before it returns.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// // using Arc.Threading; using Microsoft.Extensions.DependencyInjection; using Microsoft.Extensions.Hosting;
/// var unitBuilder = new UnitBuilder().Configure(context => context.AddSingletonUnit<MyUnit>());
/// using var host = Host.CreateDefaultBuilder(args)
///     .UseServiceProviderFactory(new UnitServiceProviderFactory(unitBuilder))
///     .Build();
///
/// var context = host.Services.GetRequiredService<UnitContext>();
/// context.CreateInstances();
/// await context.SendPrepareAsync();
/// await context.SendStartAsync();
///
/// await host.StartAsync();
/// await host.WaitForShutdownAsync();
///
/// await context.SendStopAsync();
/// await context.SendTerminateAsync();
/// context.ExecutionRoot.RequestTermination();
/// await host.Services.GetRequiredService<LogUnit>().FlushAndTerminateAsync();
/// await context.ExecutionRoot.WaitForTerminationAsync(TerminationOptions.IncludeIndependent);
/// ]]>
/// </code>
/// </example>
public class UnitServiceProviderFactory : IServiceProviderFactory<UnitBuilder>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UnitServiceProviderFactory"/> class.
    /// </summary>
    /// <param name="builder">The builder which creates the unit. It must not be built by the application.</param>
    public UnitServiceProviderFactory(UnitBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        this.builder = builder;
    }

    /// <summary>
    /// Adds the services of the host to the unit builder. This is called by the host.
    /// </summary>
    /// <param name="services">The services registered in the host.</param>
    /// <returns>The unit builder.</returns>
    public UnitBuilder CreateBuilder(IServiceCollection services)
    {
        this.builder.Configure(context =>
        {
            foreach (var x in services)
            {
                context.Services.Add(x);
            }
        });

        return this.builder;
    }

    /// <summary>
    /// Builds the unit, and returns its service provider. This is called by the host.
    /// </summary>
    /// <param name="containerBuilder">The unit builder returned by <see cref="CreateBuilder(IServiceCollection)"/>.</param>
    /// <returns>The service provider of the unit.</returns>
    public IServiceProvider CreateServiceProvider(UnitBuilder containerBuilder)
    {
        var unit = containerBuilder.Build();
        return unit.Context.ServiceProvider;
    }

    private readonly UnitBuilder builder;
}
