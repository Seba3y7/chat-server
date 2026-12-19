namespace ChatServer;

/// <summary>
/// The part of the server that holds the state: who is connected, which room
/// they are in, and the rooms themselves. Everything that changes that state
/// goes through one lock, and the messages are sent after the lock is released
/// so a slow client cannot block everybody else.
/// </summary>
public sealed class ChatHub
{
    public const string Lobby = "lobby";

    private readonly object _gate = new();
    private readonly Dictionary<string, Room> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IClient> _nicks = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<IClient, Room> _where = new();

    public bool TryRegister(IClient client, string nick, out string error)
    {
        if (!Protocol.TryValidateNick(nick, out error))
        {
            return false;
        }

        var name = nick.Trim();
        Room room;
        List<IClient> others;
        lock (_gate)
        {
            if (_nicks.ContainsKey(name))
            {
                error = $"The name {name} is already taken.";
                return false;
            }

            _nicks[name] = client;
            client.Nick = name;
            room = GetRoom(Lobby);
            room.Add(client);
            _where[client] = room;
            others = room.Members.Where(member => !ReferenceEquals(member, client)).ToList();
        }

        client.Send(Protocol.Notice($"Welcome {name}. You are in #{Lobby}."));
        client.Send(Protocol.Notice("Type /help to see the commands, /rooms to see the other rooms."));
        foreach (var line in room.History)
        {
            client.Send(line);
        }

        Broadcast(others, Protocol.Notice($"{name} joined #{Lobby}"));
        return true;
    }

    public bool TryRename(IClient client, string nick, out string error)
    {
        if (!Protocol.TryValidateNick(nick, out error))
        {
            return false;
        }

        var name = nick.Trim();
        string oldName;
        List<IClient> others;
        lock (_gate)
        {
            oldName = client.Nick;
            if (oldName.Length == 0)
            {
                error = "You are not registered yet.";
                return false;
            }

            if (string.Equals(oldName, name, StringComparison.OrdinalIgnoreCase))
            {
                error = "That is already your name.";
                return false;
            }

            if (_nicks.ContainsKey(name))
            {
                error = $"The name {name} is already taken.";
                return false;
            }

            _nicks.Remove(oldName);
            _nicks[name] = client;
            client.Nick = name;
            others = _where.TryGetValue(client, out var room)
                ? room.Members.Where(member => !ReferenceEquals(member, client)).ToList()
                : new List<IClient>();
        }

        Broadcast(others, Protocol.Notice($"{oldName} is now called {name}"));
        return true;
    }

    public void Unregister(IClient client)
    {
        string? name = null;
        List<IClient> others = new();
        lock (_gate)
        {
            if (_where.TryGetValue(client, out var room))
            {
                room.Remove(client);
                _where.Remove(client);
                others = room.Members.ToList();
                if (room.MemberCount == 0 && !string.Equals(room.Name, Lobby, StringComparison.OrdinalIgnoreCase))
                {
                    _rooms.Remove(room.Name);
                }
            }

            if (client.Nick.Length > 0 && _nicks.TryGetValue(client.Nick, out var owner) && ReferenceEquals(owner, client))
            {
                name = client.Nick;
                _nicks.Remove(client.Nick);
            }
        }

        if (name is not null)
        {
            Broadcast(others, Protocol.Notice($"{name} left the chat"));
        }
    }

    public bool TryJoin(IClient client, string roomName, out string error)
    {
        if (client.Nick.Length == 0)
        {
            error = "Pick a name first with /nick <name>.";
            return false;
        }

        if (!Protocol.TryValidateRoomName(roomName, out error))
        {
            return false;
        }

        var name = roomName.Trim().ToLowerInvariant();
        Room target;
        Room? previous = null;
        List<IClient> oldRoom = new();
        List<IClient> newRoom;
        lock (_gate)
        {
            if (_where.TryGetValue(client, out var current))
            {
                if (string.Equals(current.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    error = $"You are already in #{current.Name}.";
                    return false;
                }

                previous = current;
                current.Remove(client);
                oldRoom = current.Members.ToList();
            }

            target = GetRoom(name);
            target.Add(client);
            _where[client] = target;
            newRoom = target.Members.Where(member => !ReferenceEquals(member, client)).ToList();
        }

        if (previous is not null)
        {
            Broadcast(oldRoom, Protocol.Notice($"{client.Nick} left #{previous.Name}"));
        }

        client.Send(Protocol.Notice($"You are in #{target.Name}."));
        foreach (var line in target.History)
        {
            client.Send(line);
        }

        Broadcast(newRoom, Protocol.Notice($"{client.Nick} joined #{target.Name}"));
        return true;
    }

    public void Say(IClient client, string text)
    {
        BroadcastToRoom(client, (room, name) => Protocol.Message(room, name, text));
    }

    public void Emote(IClient client, string text)
    {
        BroadcastToRoom(client, (room, name) => Protocol.Action(room, name, text));
    }

    public IReadOnlyList<string> RoomList()
    {
        lock (_gate)
        {
            if (_rooms.Count == 0)
            {
                return new[] { Protocol.Notice("There are no rooms yet.") };
            }

            return _rooms.Values
                .OrderBy(room => room.Name, StringComparer.OrdinalIgnoreCase)
                .Select(room => Protocol.Notice($"#{room.Name} ({room.MemberCount} in the room)"))
                .ToList();
        }
    }

    public IReadOnlyList<string> WhoList(IClient client)
    {
        lock (_gate)
        {
            if (!_where.TryGetValue(client, out var room))
            {
                return new[] { Protocol.Error("You are not in a room yet.") };
            }

            var names = room.Members.Select(member => member.Nick).OrderBy(nick => nick, StringComparer.OrdinalIgnoreCase);
            return new[] { Protocol.Notice($"In #{room.Name}: {string.Join(", ", names)}") };
        }
    }

    private void BroadcastToRoom(IClient client, Func<string, string, string> format)
    {
        List<IClient> recipients;
        string line;
        lock (_gate)
        {
            if (!_where.TryGetValue(client, out var room))
            {
                client.Send(Protocol.Error("Pick a name first with /nick <name>."));
                return;
            }

            line = format(room.Name, client.Nick);
            room.Remember(line);
            recipients = room.Members.ToList();
        }

        Broadcast(recipients, line);
    }

    private Room GetRoom(string name)
    {
        if (_rooms.TryGetValue(name, out var existing))
        {
            return existing;
        }

        var room = new Room(name.ToLowerInvariant());
        _rooms[room.Name] = room;
        return room;
    }

    private static void Broadcast(IEnumerable<IClient> recipients, string line)
    {
        foreach (var recipient in recipients)
        {
            recipient.Send(line);
        }
    }
}
