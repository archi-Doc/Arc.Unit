// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using CrossChannel;

namespace Arc.Unit;

/// <summary>
/// Implement this interface in a <see cref="UnitBase"/> class to prepare the unit before the application starts.
/// </summary>
/// <remarks>
/// The units run concurrently, so do not rely on the result of another unit in the same notification.<br/>
/// Implement the method as <see langword="async"/>, or return a failed task to report an error. If it throws before returning a task, the following units are not called.
/// </remarks>
[RadioService]
public interface IUnitPreparable : IRadioService
{
    /// <summary>
    /// Prepares the unit. This is called by <see cref="UnitContext.SendPrepareAsync(CancellationToken)"/>, once before the other notifications.
    /// </summary>
    /// <param name="unitContext">The context of the unit.</param>
    /// <param name="cancellationToken">The token passed to <see cref="UnitContext.SendPrepareAsync(CancellationToken)"/>.</param>
    /// <returns>A task which completes when the unit is prepared.</returns>
    public Task PrepareAsync(UnitContext unitContext, CancellationToken cancellationToken);
}
