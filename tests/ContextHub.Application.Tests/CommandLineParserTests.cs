using ContextHub.Application;
using Xunit;

namespace ContextHub.Application.Tests;

public class CommandLineParserTests
{
    [Fact]
    public void Parse_QuotedExecutable_WithArgs()
    {
        var (exe, args) = CommandLineParser.Parse("\"C:\\Program Files\\Cursor\\cursor.exe\" \"%1\"");
        Assert.Equal("C:\\Program Files\\Cursor\\cursor.exe", exe);
        Assert.Equal("\"%1\"", args);
    }

    [Fact]
    public void Parse_BareExecutable_WithArgs()
    {
        var (exe, args) = CommandLineParser.Parse("notepad.exe %1");
        Assert.Equal("notepad.exe", exe);
        Assert.Equal("%1", args);
    }

    [Fact]
    public void Parse_BareExecutable_NoArgs()
    {
        var (exe, args) = CommandLineParser.Parse("notepad.exe");
        Assert.Equal("notepad.exe", exe);
        Assert.Null(args);
    }

    [Fact]
    public void Parse_UnterminatedQuote_IsUnparseable()
    {
        var (exe, args) = CommandLineParser.Parse("\"C:\\broken path\\app.exe");
        Assert.Null(exe);
        Assert.Null(args);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_Empty_ReturnsNulls(string? input)
    {
        var (exe, args) = CommandLineParser.Parse(input);
        Assert.Null(exe);
        Assert.Null(args);
    }

    [Fact]
    public void Parse_NeverThrows_OnArbitraryInput()
    {
        var rng = new Random(12345);
        var chars = "\"' \\%1abcАБ→\t{}[]().exe".ToCharArray();
        for (var i = 0; i < 5000; i++)
        {
            var len = rng.Next(0, 40);
            var buf = new char[len];
            for (var j = 0; j < len; j++)
                buf[j] = chars[rng.Next(chars.Length)];
            var input = new string(buf);

            var ex = Record.Exception(() => CommandLineParser.Parse(input));
            Assert.Null(ex);
        }
    }
}
