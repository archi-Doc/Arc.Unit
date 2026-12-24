// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// The context of <see cref="UnitBuilder.PostConfigure(Action{IUnitPostConfigurationContext})"/>. The service provider is available, and services can no longer be registered.
/// </summary>
public interface IUnitPostConfigurationContext : IUnitPreConfigurationContext, IUnitCommandContext
{
    /// <summary>
    /// Gets the root service provider of the unit.
    /// </summary>
    /// <remarks>
    /// A service which is resolved here is created before the remaining delegates run, so it may read options which have not been set yet.
    /// </remarks>
    IServiceProvider ServiceProvider { get; }
}
