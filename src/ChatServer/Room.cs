namespace ChatServer;

/// <summary>
/// One room: the people in it and the last few lines that were said in it, so
/// someone who joins late can see what they missed.
/// </summary>
public sealed class Room
{
    public const int HistorySize = 20;

    private readonly List<IClient> _members = new();
    private readonly Queue<string> _history = new();

    public Room(string name)
    {
        Name = name;
    }

    public string Name { get; }

    public int MemberCount => _members.Count;

    public IReadOnlyList<IClient> Members => _members.ToArray();

    public IReadOnlyList<string> History => _history.ToArray();

    public bool Add(IClient client)
    {
        if (_members.Contains(client))
        {
            return false;
        }

        _members.Add(client);
        return true;
    }

    public bool Remove(IClient client) => _members.Remove(client);

    public void Remember(string line)
    {
        _history.Enqueue(line);
        while (_history.Count > HistorySize)
        {
            _history.Dequeue();
        }
    }
}
