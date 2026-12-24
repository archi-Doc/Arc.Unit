// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Arc.Unit;

/// <summary>
/// A list of command types, which is obtained from <see cref="IUnitCommandContext.GetCommandGroup(Type)"/>.
/// </summary>
/// <remarks>
/// Arc.Unit only stores the types, and a command-line parser runs the commands.
/// </remarks>
public class CommandGroup
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CommandGroup"/> class. Use <see cref="IUnitCommandContext.GetCommandGroup(Type)"/> instead of this constructor.
    /// </summary>
    /// <param name="context">The configuration context, whose DI container receives the commands.</param>
    public CommandGroup(IUnitConfigurationContext context)
    {
        this.context = context;
    }

    /// <summary>
    /// Registers a command in the DI container, and adds it to this group.
    /// </summary>
    /// <param name="commandType">The type of the command. All its members are preserved when the application is trimmed, because a command-line parser may use reflection.</param>
    /// <param name="lifetime">The service lifetime of the command. It is ignored if the type is already registered in the DI container.</param>
    /// <returns><see langword="true"/> if the command was added; <see langword="false"/> if it had already been added to this group.</returns>
    public bool AddCommand([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type commandType, ServiceLifetime lifetime = ServiceLifetime.Scoped)
    {
        ArgumentNullException.ThrowIfNull(commandType);
        if (!this.commandSet.Add(commandType))
        {// Already added.
            return false;
        }

        this.context.Services.TryAdd(ServiceDescriptor.Describe(commandType, commandType, lifetime));
        this.commandList.Add(commandType);
        return true;
    }

    /// <summary>
    /// Copies the command types into an array, in the order in which they were added.
    /// </summary>
    /// <returns>A new array.</returns>
    public Type[] ToArray() => this.commandList.ToArray();

    private readonly IUnitConfigurationContext context;
    private readonly List<Type> commandList = new();
    private readonly HashSet<Type> commandSet = new();
}
