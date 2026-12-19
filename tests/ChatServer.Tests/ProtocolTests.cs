namespace ChatServer.Tests;

public class ProtocolTests
{
    [Fact]
    public void A_plain_line_is_a_message_for_the_room()
    {
        Assert.True(Protocol.TryParseCommand("hello there", out var command));
        Assert.Equal("say", command.Verb);
        Assert.Equal("hello there", command.Argument);
    }

    [Fact]
    public void A_slash_line_is_a_command_and_keeps_the_rest_as_the_argument()
    {
        Assert.True(Protocol.TryParseCommand("/join  music room ", out var command));
        Assert.Equal("join", command.Verb);
        Assert.Equal("music room", command.Argument);
    }

    [Fact]
    public void Commands_are_case_insensitive_and_a_bare_command_has_no_argument()
    {
        Assert.True(Protocol.TryParseCommand("/WHO", out var command));
        Assert.Equal("who", command.Verb);
        Assert.Equal(string.Empty, command.Argument);
    }

    [Fact]
    public void Empty_lines_are_ignored()
    {
        Assert.False(Protocol.TryParseCommand("   ", out _));
        Assert.False(Protocol.TryParseCommand(null, out _));
    }

    [Fact]
    public void A_very_long_line_is_cut_to_the_limit()
    {
        var line = new string('a', Protocol.MaxLineLength + 100);
        Assert.True(Protocol.TryParseCommand(line, out var command));
        Assert.Equal(Protocol.MaxLineLength, command.Argument.Length);
    }

    [Theory]
    [InlineData("ammar", true)]
    [InlineData("am_mar-7", true)]
    [InlineData("a", false)]
    [InlineData("thisnameiswaytoolong", false)]
    [InlineData("12345", false)]
    [InlineData("am mar", false)]
    [InlineData("am@mar", false)]
    public void Names_are_checked(string nick, bool expected)
    {
        Assert.Equal(expected, Protocol.TryValidateNick(nick, out var error));
        Assert.Equal(expected, error.Length == 0);
    }

    [Theory]
    [InlineData("music", "music", true)]
    [InlineData("  Music  ", "music", true)]
    [InlineData("m", "", false)]
    [InlineData("no spaces", "", false)]
    [InlineData("room!", "", false)]
    public void Room_names_are_lowercased_and_checked(string name, string expectedClean, bool expected)
    {
        Assert.Equal(expected, Protocol.TryValidateRoomName(name, out var error));
        if (expected)
        {
            Assert.Equal(string.Empty, error);
            Assert.Equal(expectedClean, name.Trim().ToLowerInvariant());
        }
        else
        {
            Assert.NotEqual(string.Empty, error);
        }
    }

    [Fact]
    public void The_output_lines_keep_their_shape()
    {
        Assert.Equal("[lobby] ammar: hi", Protocol.Message("lobby", "ammar", "hi"));
        Assert.Equal("[lobby] * ammar waves", Protocol.Action("lobby", "ammar", "waves"));
        Assert.Equal("* ammar joined #lobby", Protocol.Notice("ammar joined #lobby"));
        Assert.Equal("! that name is taken", Protocol.Error("that name is taken"));
    }
}
