// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Diagnostics.CodeAnalysis;

namespace Arc.Unit;

/// <summary>
/// The context of <see cref="UnitBuilder.PreConfigure(Action{IUnitPreConfigurationContext})"/>. Its members are also available in the later phases.
/// </summary>
public interface IUnitPreConfigurationContext
{
    /// <summary>
    /// Gets or sets the unit name. The default is the name of the entry assembly.
    /// </summary>
    /// <remarks>
    /// The final value is available as <see cref="UnitOptions.UnitName"/>. Arc.Unit does not use it for anything else.
    /// </remarks>
    string UnitName { get; set; }

    /// <summary>
    /// Gets or sets the program directory. The default is the current directory, or the directory specified with the <c>-ProgramDirectory</c> command-line option, as an absolute path.
    /// </summary>
    /// <remarks>
    /// The command-line option has already been applied, so an assignment overrides it. To change only the default, check <c>Arguments.ContainsOption("ProgramDirectory")</c> first.<br/>
    /// The final value is available as <see cref="UnitOptions.ProgramDirectory"/>. Setting it does not change the current directory.
    /// </remarks>
    string ProgramDirectory { get; set; }

    /// <summary>
    /// Gets or sets the directory for the data of the application. The default is an empty string, or the directory specified with the <c>-DataDirectory</c> command-line option, as an absolute path.
    /// </summary>
    /// <remarks>
    /// The command-line option has already been applied, so an assignment overrides it. To set a default value, assign it only if this property is empty.<br/>
    /// The final value is available as <see cref="UnitOptions.DataDirectory"/>. Arc.Unit does not use it for its own files. Combine it with the paths yourself (e.g. <see cref="FileLogOutputOptions.FilePath"/>).
    /// </remarks>
    string DataDirectory { get; set; }

    /// <summary>
    /// Gets the command-line arguments passed to <c>Build()</c>.
    /// </summary>
    UnitArguments Arguments { get; }

    /// <summary>
    /// Gets the shared options instance. The first call creates it with the parameterless constructor.
    /// </summary>
    /// <typeparam name="TOptions">The type of the options. A record is convenient, because it can be modified with a <see langword="with"/> expression.</typeparam>
    /// <returns>The shared options instance.</returns>
    /// <remarks>
    /// In the first two phases, the created instance is also registered as a singleton, and can be injected as <typeparamref name="TOptions"/>.
    /// It replaces other registrations of the type, so <c>AddSingleton&lt;TOptions&gt;()</c> is harmless, but an object registered in <see cref="IUnitConfigurationContext.Services"/> is ignored.<br/>
    /// In the post-configuration phase, a registered instance is returned if there is one. Otherwise, the created instance cannot be injected, and is available only from <see cref="UnitContext.GetOptions{TOptions}()"/>.
    /// </remarks>
    TOptions GetOrCreateOptions<TOptions>()
        where TOptions : class, new();

    /// <summary>
    /// Changes the values of the shared options instance.
    /// </summary>
    /// <typeparam name="TOptions">The type of the options.</typeparam>
    /// <param name="options">The object which has the new values.</param>
    /// <remarks>
    /// The shared instance is not replaced. All the fields of <paramref name="options"/> are copied into it, so objects which already have the instance see the new values. Objects referenced by the fields are shared, not cloned.<br/>
    /// Set the options of a log output before the first log is written, because an output reads its options when it is created.
    /// </remarks>
    /// <example>
    /// <code>
    /// <![CDATA[
    /// context.SetOptions(context.GetOrCreateOptions<FileLogOutputOptions>() with
    /// {
    ///     FilePath = "Logs/Log.txt",
    /// });
    /// ]]>
    /// </code>
    /// </example>
    void SetOptions<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TOptions>(TOptions options)
        where TOptions : class, new();

    /// <summary>
    /// Gets the custom context of the specified type, which is shared by all the builders of the unit. It is created by the first call.
    /// </summary>
    /// <typeparam name="TContext">The type of the custom context.</typeparam>
    /// <returns>The shared instance.</returns>
    /// <remarks>
    /// Call this in the first two phases. <see cref="IUnitCustomContext.Configure(IUnitConfigurationContext)"/> is not called for a context which is first requested in the post-configuration phase.
    /// </remarks>
    TContext GetCustomContext<TContext>()
        where TContext : IUnitCustomContext, new();
}
