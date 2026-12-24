// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// The result of <see cref="UnitBuilder.Build(string[])"/>, which gives access to the built unit through <see cref="Context"/>. This is the product part of <b>Unit = Builder + Product (Instance) + Function</b>.
/// </summary>
/// <remarks>
/// To add methods to the product (e.g. <c>RunAsync()</c>), derive from this class and use <see cref="UnitBuilder{TProduct}"/>.<br/>
/// The product does not manage the shutdown. The application sends the notifications, flushes the logs (<see cref="LogUnit.FlushAndTerminateAsync()"/>) and disposes the service provider.
/// </remarks>
public class UnitProduct
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UnitProduct"/> class.
    /// </summary>
    /// <param name="context">The context, which is injected by the DI container.</param>
    public UnitProduct(UnitContext context)
    {
        this.Context = context;
    }

    /// <summary>
    /// Gets the context, which provides the services, the options and the lifecycle methods of the unit.
    /// </summary>
    public UnitContext Context { get; }
}
