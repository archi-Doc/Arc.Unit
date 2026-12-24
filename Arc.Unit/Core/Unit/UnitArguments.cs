// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Arc.Unit;

/// <summary>
/// The command-line arguments, parsed into options (<c>-name value</c>) and values. Get them from <see cref="IUnitPreConfigurationContext.Arguments"/>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>An argument which starts with <c>-</c> is an option name. The dashes are removed, so <c>-mode</c> and <c>--mode</c> are the same. Names are not case-sensitive.</description></item>
/// <item><description>The argument after an option name is the value of the option, unless it is another option name. All the other arguments are values.</description></item>
/// <item><description>The parser does not know which options take a value: in <c>-verbose file.txt</c>, <c>file.txt</c> becomes the value of <c>verbose</c>.</description></item>
/// <item><description><c>-name=value</c> is not supported, and <c>-5</c> is read as an option name.</description></item>
/// <item><description>If an option is repeated, the first one is used.</description></item>
/// </list>
/// These rules are intended for a few settings which are needed during the build. For the commands of an application, use a command-line parser such as SimpleCommandLine.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// builder.PreConfigure(context =>
/// {
///     if (context.Arguments.TryGetOptionValue("mode", out var mode))
///     {// -mode Test
///         context.UnitName = $"MyUnit ({mode})";
///     }
/// });
/// ]]>
/// </code>
/// </example>
public class UnitArguments
{
    private const char Separator = '|';
    private const char OptionPrefix = '-';
    private const char Quote = '\"';
    private const char OpenBracket = '{'; // '['
    private const char CloseBracket = '}'; // ']'
    private const char SingleQuote = '\'';

    private const StringComparison DefaultStringComparison = StringComparison.OrdinalIgnoreCase;

    #region FieldAndProperty

    private readonly List<string> values = new();
    private readonly List<(string OptionName, string OptionValue)> options = new();
    private readonly string[]? argumentArray;
    private string? rawArguments;
    private string? pendingOption; // The last option name, which is waiting for its value while parsing.

    #endregion

    /// <summary>
    /// Initializes a new instance of the <see cref="UnitArguments"/> class with the specified argument string.
    /// </summary>
    /// <param name="args">The raw argument string to parse.</param>
    internal UnitArguments(string? args)
    {
        if (string.IsNullOrEmpty(args))
        {
            return;
        }

        this.rawArguments = args;
        this.ParseArguments(args);
        this.FlushPendingOption();
    }

    internal UnitArguments(string[]? args)
    {
        this.argumentArray = args is null ? [] : (string[])args.Clone();
        foreach (var token in this.argumentArray)
        {
            ArgumentNullException.ThrowIfNull(token);
            if (token.StartsWith(OptionPrefix))
            {
                this.AddOption(token.Trim(OptionPrefix));
            }
            else
            {
                this.AddValue(token);
            }
        }

        this.FlushPendingOption();
    }

    /// <summary>
    /// Gets the argument string passed to <see cref="UnitBuilder.Build(string?)"/>, or the elements passed to <see cref="UnitBuilder.Build(string[])"/> joined with spaces (for display only).
    /// </summary>
    public string RawArguments => this.rawArguments ??= this.argumentArray is null ? string.Empty : string.Join(' ', this.argumentArray);

    /// <summary>
    /// Gets the value of the specified option.
    /// </summary>
    /// <param name="optionName">The option name without dashes (not case-sensitive).</param>
    /// <param name="optionValue">When this method returns, contains the value of the first option with the name. It is an empty string if the option was specified without a value, and <see langword="null"/> if the option was not specified.</param>
    /// <returns><see langword="true"/> if the option was specified, with or without a value.</returns>
    public bool TryGetOptionValue(string optionName, [MaybeNullWhen(false)] out string optionValue)
    {
        foreach (ref readonly var x in CollectionsMarshal.AsSpan(this.options))
        {
            if (x.OptionName.Equals(optionName, DefaultStringComparison))
            {
                optionValue = x.OptionValue;
                return true;
            }
        }

        optionValue = default;
        return false;
    }

    /// <summary>
    /// Determines whether the specified option exists, with or without a value.
    /// </summary>
    /// <param name="optionName">The option name without dashes (not case-sensitive).</param>
    /// <returns><see langword="true"/> if the option was specified.</returns>
    public bool ContainsOption(string optionName)
        => this.TryGetOptionValue(optionName, out _);

    /// <summary>
    /// Determines whether the specified value exists. Option names and option values are not searched.
    /// </summary>
    /// <param name="value">The value to search for (case-sensitive).</param>
    /// <returns><see langword="true"/> if the value was specified.</returns>
    public bool ContainsValue(string value) => this.values.Contains(value);

    /// <summary>
    /// Gets the values, which are neither option names nor option values, in the order in which they were specified.
    /// </summary>
    /// <returns>The values.</returns>
    public IEnumerable<string> GetValues() => this.values;

    /// <summary>
    /// Gets all the options in the order in which they were specified, including repeated ones.
    /// </summary>
    /// <returns>The names without dashes, and the values (an empty string if the option was specified without a value).</returns>
    public IEnumerable<(string OptionName, string OptionValue)> GetOptions() => this.options;

    private static string RemoveQuotes(ReadOnlySpan<char> value)
    {
        if (value.Length >= 6 && value.StartsWith("\"\"\"", StringComparison.Ordinal) && value.EndsWith("\"\"\"", StringComparison.Ordinal))
        {
            value = value[3..^3];
        }
        else if (value.Length >= 2 && value[0] == value[^1] && (value[0] == Quote || value[0] == SingleQuote))
        {
            value = value[1..^1];
        }

        return value.ToString();
    }

    private void ParseArguments(ReadOnlySpan<char> span)
    {
        var start = 0;
        var position = 0;
        var nextPosition = 0;
        var enclosed = new Stack<char>();
        while (position < span.Length)
        {
            var currentChar = span[position];
            var lastChar = position > 0 ? span[position - 1] : (char)0;
            if (enclosed.Count == 0)
            {
                if (char.IsWhiteSpace(currentChar))
                {// A B
                    nextPosition = position + 1;
                    goto AddString;
                }
                else if (currentChar == Separator)
                {
                    nextPosition = position;
                    goto AddString;
                }
                else if (currentChar == Quote &&
                    (position + 2) < span.Length &&
                    span[position + 1] == Quote &&
                    span[position + 2] == Quote)
                {// """A B"""
                    enclosed.Push('3');
                    nextPosition = position + 3;
                    goto AddString;
                }
                else if (currentChar == OpenBracket ||
                    (currentChar == Quote && lastChar != '\\') ||
                    (currentChar == SingleQuote && lastChar != '\\'))
                {// { or " (not \") or '" (not \')
                    enclosed.Push(currentChar);
                    nextPosition = position + 1;
                    goto AddString;
                }
                else if (currentChar == CloseBracket)
                {// }
                    nextPosition = position + 1;
                    goto AddString;
                }
            }
            else
            {
                var peek = enclosed.Peek();

                if (currentChar == Quote &&
                    (peek == '3' || peek == OpenBracket) &&
                    (position + 2) < span.Length &&
                    span[position + 1] == Quote &&
                    span[position + 2] == Quote)
                {// """
                    var index = 3;
                    while ((position + index) < span.Length &&
                        span[position + index] == Quote)
                    {
                        index++;
                    }

                    if (peek == '3')
                    {// """abc"""
                        enclosed.Pop();
                        if (enclosed.Count == 0)
                        {
                            position += index;
                            nextPosition = position;
                            goto AddString;
                        }

                        position += index - 1; // { """A"""" }: The surplus quote belongs to the value.
                    }
                    else
                    {// { """A
                        enclosed.Push('3');
                        position += 2;
                    }
                }
                else if (currentChar == Quote && lastChar != '\\')
                {// " (not \")
                    if (peek == Quote)
                    {// "-arg {-test "A"} "
                        enclosed.Pop();
                        if (enclosed.Count == 0)
                        {
                            nextPosition = ++position;
                            goto AddString;
                        }
                    }
                    else if (peek == '3' || peek == SingleQuote)
                    {
                    }
                    else
                    {
                        enclosed.Push(currentChar);
                    }
                }
                else if (currentChar == SingleQuote && lastChar != '\\')
                {// ' (not \')
                    if (peek == SingleQuote)
                    {// '-arg {-test "A"} '
                        enclosed.Pop();
                        if (enclosed.Count == 0)
                        {
                            nextPosition = ++position;
                            goto AddString;
                        }
                    }
                    else if (peek == '3' || peek == Quote)
                    {
                    }
                    else
                    {
                        enclosed.Push(currentChar);
                    }
                }
                else if (currentChar == CloseBracket)
                {// }
                    if (peek == OpenBracket)
                    {// {-test "A"}
                        enclosed.Pop();
                        if (enclosed.Count == 0)
                        {
                            nextPosition = ++position;
                            goto AddString;
                        }
                    }
                }
                else if (currentChar == OpenBracket)
                {
                    if (peek == OpenBracket)
                    {
                        enclosed.Push(currentChar);
                    }
                }
            }

            position++;
            continue;

AddString:
            this.AddString(span[start..position]);
            if (currentChar == Separator)
            {
                this.AddString(span.Slice(position, 1));
                position++;
                nextPosition++;
            }

            start = position;
            position = nextPosition;
        }

        this.AddString(span[start..]);
    }

    private void AddString(ReadOnlySpan<char> text)
    {
        text = text.Trim();
        if (text.IsEmpty)
        {
            return;
        }

        if (text[0] == OptionPrefix)
        {// -option
            this.AddOption(text.Trim(OptionPrefix).ToString());
        }
        else
        {// value
            this.AddValue(RemoveQuotes(text));
        }
    }

    private void AddOption(string option)
    {
        this.FlushPendingOption();
        this.pendingOption = option;
    }

    private void AddValue(string value)
    {
        if (this.pendingOption is { } option)
        {// -option value
            this.options.Add((option, value));
            this.pendingOption = null;
        }
        else
        {// value
            this.values.Add(value);
        }
    }

    private void FlushPendingOption()
    {
        if (this.pendingOption is { } option)
        {// -option without a value
            this.options.Add((option, string.Empty));
            this.pendingOption = null;
        }
    }
}
