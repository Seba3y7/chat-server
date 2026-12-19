namespace ChatServer;

/// <summary>
/// What the server needs from a connected user. The socket code implements it,
/// and the tests use a fake one, so the room logic can be tested without
/// opening a port.
/// </summary>
public interface IClient
{
    string Nick { get; set; }

    void Send(string line);
}
