// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Arc.Unit;

/// <summary>
/// Parses and stores command-line arguments, supporting both options (prefixed with '-') and values.
/// </summary>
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
    /// Gets the original string, or a space-joined display of pre-split arguments (not a reversible encoding).
    /// </summary>
    public string RawArguments => this.rawArguments ??= this.argumentArray is null ? string.Empty : string.Join(' ', this.argumentArray);

    /// <summary>
    /// Attempts to get the value associated with the specified option name.
    /// </summary>
    /// <param name="optionName">The name of the option to search for.</param>
    /// <param name="optionValue">When this method returns, contains the value associated with the option, if found; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the option was found; otherwise, <c>false</c>.</returns>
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
    /// Determines whether the specified option exists in the argument list.
    /// </summary>
    /// <param name="optionName">The option name to check for.</param>
    /// <returns><c>true</c> if the option exists; otherwise, <c>false</c>.</returns>
    public bool ContainsOption(string optionName)
        => this.TryGetOptionValue(optionName, out _);

    /// <summary>
    /// Determines whether the specified value exists in the argument list.
    /// </summary>
    /// <param name="value">The value to check for.</param>
    /// <returns><c>true</c> if the value exists; otherwise, <c>false</c>.</returns>
    public bool ContainsValue(string value) => this.values.Contains(value);

    /// <summary>
    /// Gets an enumerable collection of all values (non-option arguments).
    /// </summary>
    /// <returns>An enumerable of argument values.</returns>
    public IEnumerable<string> GetValues() => this.values;

    /// <summary>
    /// Gets an enumerable collection of all options and their associated values.
    /// </summary>
    /// <returns>An enumerable of option name and value pairs.</returns>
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
