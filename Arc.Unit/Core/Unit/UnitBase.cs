// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Base class of a unit, a singleton service which receives lifecycle notifications. This is the function part of <b>Unit = Builder + Product (Instance) + Function</b>.
/// </summary>
/// <remarks>
/// <list type="number">
/// <item><description>Derive from this class, and implement <see cref="IUnitPreparable"/>, <see cref="IUnitExecutable"/> or <see cref="IUnitPersistable"/> as needed.</description></item>
/// <item><description>Register the unit with <see cref="UnitConfigurationContextExtensions.AddSingletonUnit{TUnit}(IUnitConfigurationContext)"/>.</description></item>
/// <item><description>After the build, call <see cref="UnitContext.CreateInstances()"/> and send the notifications (e.g. <see cref="UnitContext.SendPrepareAsync(CancellationToken)"/>).</description></item>
/// </list>
/// Units are held by weak references. Do not register them as transient or scoped, or they may be collected and miss notifications.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// public class MyUnit : UnitBase, IUnitPreparable
/// {
///     private readonly ILogger<MyUnit> logger;
///
///     public MyUnit(UnitContext context, ILogger<MyUnit> logger)
///         : base(context)
///     {
///         this.logger = logger;
///     }
///
///     async Task IUnitPreparable.PrepareAsync(UnitContext unitContext, CancellationToken cancellationToken)
///     {
///         this.logger.GetWriter()?.Write("Prepared");
///     }
/// }
/// ]]>
/// </code>
/// </example>
public abstract class UnitBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UnitBase"/> class, and registers it to receive the notifications.
    /// </summary>
    /// <param name="context">The context, which is injected by the DI container.</param>
    public UnitBase(UnitContext context)
    {
        context.AddRadio(this);
    }
}
