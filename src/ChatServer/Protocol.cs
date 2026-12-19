namespace ChatServer;

public readonly record struct Command(string Verb, string Argument);

/// <summary>
/// The line protocol. A client sends one line per command; a line that starts
/// with a slash is a command, anything else is a message for the current room.
/// </summary>
public static class Protocol
{
    public const int MaxLineLength = 512;
    public const int MinNickLength = 2;
    public const int MaxNickLength = 16;
    public const int MinRoomLength = 2;
    public const int MaxRoomLength = 20;

    public static bool TryParseCommand(string? line, out Command command)
    {
        command = default;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        var text = line.Trim();
        if (text.Length > MaxLineLength)
        {
            text = text[..MaxLineLength];
        }

        if (!text.StartsWith('/'))
        {
            command = new Command("say", text);
            return true;
        }

        var space = text.IndexOf(' ');
        var verb = space < 0 ? text[1..] : text[1..space];
        var argument = space < 0 ? string.Empty : text[(space + 1)..].Trim();
        command = new Command(verb.ToLowerInvariant(), argument);
        return true;
    }

    public static bool TryValidateNick(string? nick, out string error)
    {
        var candidate = (nick ?? string.Empty).Trim();
        if (candidate.Length < MinNickLength || candidate.Length > MaxNickLength)
        {
            error = $"A name has to be between {MinNickLength} and {MaxNickLength} characters.";
            return false;
        }

        var letters = 0;
        foreach (var character in candidate)
        {
            if (char.IsLetter(character))
            {
                letters++;
            }
            else if (!char.IsDigit(character) && character != '_' && character != '-')
            {
                error = "A name can only use letters, digits, underscore and dash.";
                return false;
            }
        }

        if (letters == 0)
        {
            error = "A name needs at least one letter in it.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    public static bool TryValidateRoomName(string? name, out string error)
    {
        var candidate = (name ?? string.Empty).Trim().ToLowerInvariant();
        if (candidate.Length < MinRoomLength || candidate.Length > MaxRoomLength)
        {
            error = $"A room name has to be between {MinRoomLength} and {MaxRoomLength} characters.";
            return false;
        }

        foreach (var character in candidate)
        {
            if (!char.IsLetterOrDigit(character) && character != '-' && character != '_')
            {
                error = "A room name can only use letters, digits, dash and underscore.";
                return false;
            }
        }

        error = string.Empty;
        return true;
    }

    public static string Message(string room, string nick, string text) => $"[{room}] {nick}: {text}";

    public static string Action(string room, string nick, string text) => $"[{room}] * {nick} {text}";

    public static string Notice(string text) => $"* {text}";

    public static string Error(string text) => $"! {text}";
}
