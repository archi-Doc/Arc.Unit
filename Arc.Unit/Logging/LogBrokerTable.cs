// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Caches the resolved <see cref="LogBroker"/> of each <see cref="LogLevel"/> for a log source type.<br/>
/// Loggers hold this table, so that a writer is obtained without a dictionary lookup.
/// </summary>
internal sealed class LogBrokerTable
{
    private static readonly LogBroker Disabled = new(typeof(DefaultLogSource), default, new EmptyLogOutput(), null); // The level is resolved, but no output is assigned.

    private readonly LogUnit logUnit;
    private readonly Type logSourceType;
    private readonly Lock syncObject = new();
    private LogBroker?[] brokers = new LogBroker?[(int)LogLevel.Fatal + 1]; // Null: Not resolved yet.

    public LogBrokerTable(LogUnit logUnit, Type logSourceType)
    {
        this.logUnit = logUnit;
        this.logSourceType = logSourceType;
    }

    /// <summary>
    /// Gets the cached <see cref="LogBroker"/> for the specified level (resolved by the first call).
    /// </summary>
    /// <param name="logLevel">The log level.</param>
    /// <returns>The resolved <see cref="LogBroker"/>, or <see langword="null"/> if no output is assigned.</returns>
    public LogBroker? GetBroker(LogLevel logLevel)
    {
        var brokers = this.brokers;
        var broker = (int)logLevel < brokers.Length ? brokers[(int)logLevel] : null;
        broker ??= this.ResolveBroker(logLevel);
        return ReferenceEquals(broker, Disabled) ? null : broker;
    }

    private LogBroker ResolveBroker(LogLevel logLevel)
    {
        var broker = this.logUnit.ResolveLogBroker(this.logSourceType, logLevel) ?? Disabled; // Resolvers are user code, so they are called outside the lock.
        lock (this.syncObject)
        {
            if ((int)logLevel >= this.brokers.Length)
            {// A level which is not defined in LogLevel.
                Array.Resize(ref this.brokers, (int)logLevel + 1);
            }

            return this.brokers[(int)logLevel] ??= broker; // The first result is used if the level was resolved concurrently.
        }
    }
}
