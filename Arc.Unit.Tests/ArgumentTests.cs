namespace Arc.Unit.Tests;

public class ArgumentTests
{
    [Theory]
    [InlineData("a|b", "a,|,b", "")] // The separator is a value.
    [InlineData("-key | -next x", "", "key=|,next=x")]
    [InlineData("a} b }", "a,},b,}", "")] // Unmatched close bracket
    [InlineData("-value {a \"b } c\" d} -next ok", "", "value={a \"b } c\" d},next=ok")] // The bracket in the quotes is ignored.
    [InlineData("-value {a 'b } c' d} -next ok", "", "value={a 'b } c' d},next=ok")]
    [InlineData("-value {a 'b \"c' d} end", "end", "value={a 'b \"c' d}")]
    [InlineData("-value {a \"b 'c\" d} end", "end", "value={a \"b 'c\" d}")]
    [InlineData("-value \"a \\\" b\" end", "end", "value=a \\\" b")] // Escaped quotes
    [InlineData("-value 'a \\' b' end", "end", "value=a \\' b")]
    [InlineData("-value \"\"\"a \"b\" 'c' {d}\"\"\" end", "end", "value=a \"b\" 'c' {d}")]
    [InlineData("\"\"\"a b\"\"\"\" end", "a b\",end", "")] // The surplus quote belongs to the value.
    [InlineData("-value {\"\"\"a } b\"\"\"\"} -next ok", "", "value={\"\"\"a } b\"\"\"\"},next=ok")] // Also in the brackets
    [InlineData("-value {a \"\"\"b\"\"\"\"\" c} end", "end", "value={a \"\"\"b\"\"\"\"\" c}")]
    [InlineData("-value {\"\"\"\"\"\"} end", "end", "value={\"\"\"\"\"\"}")]
    [InlineData("-a -b value --c-- -d", "", "a=,b=value,c=,d=")]
    [InlineData("- x", "", "=x")]
    [InlineData("-value {a b", "", "value={a b")] // Not closed
    [InlineData("-value \"a b", "", "value=\"a b")]
    [InlineData("\"a\"\"b\"", "a,b", "")]
    [InlineData("x\"a b\"y\t\r\nz", "x,a b,y,z", "")]
    public void SpecialCharacters(string text, string values, string options)
    {
        var args = new UnitArguments(text);
        Assert.Equal(values, string.Join(',', args.GetValues()));
        Assert.Equal(options, string.Join(',', args.GetOptions().Select(x => $"{x.OptionName}={x.OptionValue}")));
        Assert.Equal(text, args.RawArguments);
    }

    [Fact]
    public void ArrayOptionsWithoutValuesAreKept()
    {
        var args = new UnitArguments(["-a", "--b--", "value", "", "-c", "-d"]);
        Assert.Equal(new[] { ("a", ""), ("b", "value"), ("c", ""), ("d", "") }, args.GetOptions());
        Assert.Equal(new[] { "" }, args.GetValues());

        args = new((string[]?)null);
        Assert.Empty(args.GetOptions());
        Assert.Empty(args.GetValues());
        Assert.Equal("", args.RawArguments);
        Assert.Throws<ArgumentNullException>(() => new UnitArguments([null!]));
    }
}
