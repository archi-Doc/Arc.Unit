// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// Selects the log output and the filter for a log source and level. Add it with <see cref="IUnitConfigurationContext.AddLogOutputResolver(LogOutputResolver)"/>.
/// </summary>
/// <param name="context">The log source and level, and the methods which set the output and the filter.</param>
/// <remarks>
/// All the resolvers run for the first log of each source and level, and the result is cached. Do not use conditions which change later; use <see cref="ILogFilter"/> for them.<br/>
/// Resolvers may be called from several threads at the same time.
/// </remarks>
public delegate void LogOutputResolver(LogOutputResolverContext context);
