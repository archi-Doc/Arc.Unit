// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

namespace Arc.Unit;

/// <summary>
/// A pair of a foreground color and a background color.
/// </summary>
public readonly record struct ConsoleColorPair
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleColorPair"/> struct.
    /// </summary>
    /// <param name="foreground">The foreground color. Use <see cref="ConsoleHelper.DefaultColor"/> to not change the color.</param>
    /// <param name="background">The background color. Use <see cref="ConsoleHelper.DefaultColor"/> to not change it.</param>
    public ConsoleColorPair(ConsoleColor foreground, ConsoleColor background)
    {
        this.Foreground = foreground;
        this.Background = background;
    }

    /// <summary>
    /// Gets the foreground color.
    /// </summary>
    public ConsoleColor Foreground { get; }

    /// <summary>
    /// Gets the background color.
    /// </summary>
    public ConsoleColor Background { get; }
}
