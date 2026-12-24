// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using CrossChannel;

namespace Arc.Unit;

/// <summary>
/// Implement this interface in a <see cref="UnitBase"/> class to load and save the data of the unit.
/// </summary>
/// <remarks>
/// The units run concurrently, so do not rely on the result of another unit in the same notification.<br/>
/// Implement the methods as <see langword="async"/>, or return a failed task to report an error. If a method throws before returning a task, the following units are not called.
/// </remarks>
[RadioService]
public interface IUnitPersistable : IRadioService
{
    /// <summary>
    /// Loads the data. This is called by <see cref="UnitContext.SendLoadAsync(CancellationToken)"/>, once after <see cref="IUnitPreparable.PrepareAsync(UnitContext, CancellationToken)"/>.
    /// </summary>
    /// <param name="unitContext">The context of the unit.</param>
    /// <param name="cancellationToken">The token passed to <see cref="UnitContext.SendLoadAsync(CancellationToken)"/>.</param>
    /// <returns>A task which completes when the data has been loaded. To abort the startup, throw an exception (e.g. <see cref="Arc.Threading.PanicException"/>), which is passed to the caller of <see cref="UnitContext.SendLoadAsync(CancellationToken)"/>.</returns>
    public Task LoadAsync(UnitContext unitContext, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the data. This is called by <see cref="UnitContext.SendSaveAsync(CancellationToken)"/>, usually after <see cref="IUnitExecutable.StopAsync(UnitContext, CancellationToken)"/>.
    /// </summary>
    /// <remarks>
    /// It may be called multiple times, and also while the unit is running (e.g. periodically).
    /// </remarks>
    /// <param name="unitContext">The context of the unit.</param>
    /// <param name="cancellationToken">The token passed to <see cref="UnitContext.SendSaveAsync(CancellationToken)"/>.</param>
    /// <returns>A task which completes when the data has been saved.</returns>
    public Task SaveAsync(UnitContext unitContext, CancellationToken cancellationToken);
}
