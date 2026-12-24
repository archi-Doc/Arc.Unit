// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// The name and the directories of the unit. Inject this class to read them.
/// </summary>
/// <remarks>
/// The values are set during the build through <see cref="IUnitPreConfigurationContext"/>, and are read-only afterwards.
/// </remarks>
public record class UnitOptions
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UnitOptions"/> class. The DI container creates the instance used by the unit.
    /// </summary>
    public UnitOptions()
    {
    }

    internal void CopyFrom(UnitBuilderContext builderContext)
    {
        this.UnitName = builderContext.UnitName;
        this.ProgramDirectory = builderContext.ProgramDirectory;
        this.DataDirectory = builderContext.DataDirectory;
    }

    /// <summary>
    /// Gets the unit name. The default is the name of the entry assembly.
    /// </summary>
    public string UnitName { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the program directory. The default is the current directory at the time of the build.
    /// </summary>
    public string ProgramDirectory { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the directory for the data of the application. The default is an empty string.
    /// </summary>
    public string DataDirectory { get; private set; } = string.Empty;
}
