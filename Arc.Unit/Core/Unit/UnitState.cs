// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// General-purpose states for the objects of an application. Arc.Unit does not set or read them.
/// </summary>
public enum UnitState : byte
{
    /// <summary>
    /// The object has not been activated yet.
    /// </summary>
    Initial,

    /// <summary>
    /// The object is active.
    /// </summary>
    Active,

    /// <summary>
    /// The object has been disposed, and cannot be used again.
    /// </summary>
    Disposed,
}
