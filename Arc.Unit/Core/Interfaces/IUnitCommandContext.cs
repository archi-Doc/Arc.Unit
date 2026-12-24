// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Diagnostics.CodeAnalysis;

namespace Arc.Unit;

/// <summary>
/// Provides the command groups. A group is a list of command types, and is identified by a type.
/// </summary>
/// <remarks>
/// Add commands in the configuration phase. Commands which are added in the post-configuration phase are ignored.
/// </remarks>
public interface IUnitCommandContext
{
    /// <summary>
    /// Gets the command group identified by the specified type, or creates it if it does not exist. It is usually used for the child commands of a command.
    /// </summary>
    /// <param name="groupType">The type which identifies the group, usually the parent command. It is only a key: register the parent command itself with <see cref="IUnitConfigurationContext.AddCommand(Type, Microsoft.Extensions.DependencyInjection.ServiceLifetime)"/>.</param>
    /// <returns>The command group. After the build, its commands are available from <see cref="UnitContext.GetCommandTypes(Type)"/>.</returns>
    /// <example>
    /// <code>
    /// <![CDATA[
    /// context.AddCommand(typeof(DatabaseCommand));
    /// context.GetCommandGroup(typeof(DatabaseCommand)).AddCommand(typeof(DatabaseListCommand));
    /// ]]>
    /// </code>
    /// </example>
    CommandGroup GetCommandGroup([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type groupType);

    /// <summary>
    /// Gets the group of the top-level commands, which is used by <see cref="IUnitConfigurationContext.AddCommand(Type, Microsoft.Extensions.DependencyInjection.ServiceLifetime)"/> and <see cref="UnitContext.CommandTypes"/>.
    /// </summary>
    /// <returns>The command group.</returns>
    CommandGroup GetTopLevelCommandGroup();

    /// <summary>
    /// Gets the group of the separate subcommand list, which is used by <see cref="IUnitConfigurationContext.AddSubcommand(Type, Microsoft.Extensions.DependencyInjection.ServiceLifetime)"/> and <see cref="UnitContext.SubcommandTypes"/>.
    /// </summary>
    /// <returns>The command group.</returns>
    CommandGroup GetSubcommandGroup();
}
