// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using CrossChannel;

namespace Arc.Unit;

/// <summary>
/// Implement this interface in a <see cref="UnitBase"/> class to start, stop and terminate the processing of the unit.
/// </summary>
/// <remarks>
/// The units run concurrently, so do not rely on the result of another unit in the same notification.<br/>
/// Implement the methods as <see langword="async"/>, or return a failed task to report an error. If a method throws before returning a task, the following units are not called.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// public class PollingUnit : UnitBase, IUnitExecutable
/// {
///     private TaskCore? worker; // using Arc.Threading;
///
///     public PollingUnit(UnitContext context)
///         : base(context)
///     {
///     }
///
///     async Task IUnitExecutable.StartAsync(UnitContext unitContext, CancellationToken cancellationToken)
///     {
///         this.worker = new TaskCore(unitContext.ExecutionRoot, async core =>
///         {// Catch and log exceptions here, because they are not reported.
///             while (await core.TryDelay(TimeSpan.FromSeconds(1)))
///             {// Repeats until StopAsync() or ExecutionRoot.RequestTermination() is called.
///             }
///         });
///     }
///
///     async Task IUnitExecutable.StopAsync(UnitContext unitContext, CancellationToken cancellationToken)
///     {
///         if (this.worker is { } worker)
///         {
///             worker.RequestTermination();
///             await worker.WaitForTerminationAsync();
///         }
///     }
///
///     async Task IUnitExecutable.TerminateAsync(UnitContext unitContext, CancellationToken cancellationToken)
///     {
///     }
/// }
/// ]]>
/// </code>
/// </example>
[RadioService]
public interface IUnitExecutable : IRadioService
{
    /// <summary>
    /// Starts the processing of the unit. This is called by <see cref="UnitContext.SendStartAsync(CancellationToken)"/>, and may be called again after <see cref="StopAsync(UnitContext, CancellationToken)"/>.
    /// </summary>
    /// <param name="unitContext">The context of the unit.</param>
    /// <param name="cancellationToken">The token passed to <see cref="UnitContext.SendStartAsync(CancellationToken)"/>.</param>
    /// <returns>A task which completes when the unit has started. The application waits for it, so run long processing in a background task (see the example of <see cref="IUnitExecutable"/>).</returns>
    public Task StartAsync(UnitContext unitContext, CancellationToken cancellationToken);

    /// <summary>
    /// Stops the processing started by <see cref="StartAsync(UnitContext, CancellationToken)"/>. This is called by <see cref="UnitContext.SendStopAsync(CancellationToken)"/>.
    /// </summary>
    /// <remarks>
    /// Keep the data of the unit, because it may be saved or started again after this. Release the resources in <see cref="TerminateAsync(UnitContext, CancellationToken)"/>.
    /// </remarks>
    /// <param name="unitContext">The context of the unit.</param>
    /// <param name="cancellationToken">The token passed to <see cref="UnitContext.SendStopAsync(CancellationToken)"/>.</param>
    /// <returns>A task which completes when the unit has stopped.</returns>
    public Task StopAsync(UnitContext unitContext, CancellationToken cancellationToken);

    /// <summary>
    /// Releases the resources of the unit. This is called by <see cref="UnitContext.SendTerminateAsync(CancellationToken)"/>, once at the beginning of the termination process. Logs can still be written.
    /// </summary>
    /// <param name="unitContext">The context of the unit.</param>
    /// <param name="cancellationToken">The token passed to <see cref="UnitContext.SendTerminateAsync(CancellationToken)"/>.</param>
    /// <returns>A task which completes when the unit has terminated.</returns>
    public Task TerminateAsync(UnitContext unitContext, CancellationToken cancellationToken);
}
