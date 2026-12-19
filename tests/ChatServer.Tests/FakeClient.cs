namespace ChatServer.Tests;

/// <summary>
/// Stands in for a socket in the tests: it keeps every line the hub sent it.
/// </summary>
internal sealed class FakeClient : IClient
{
    public string Nick { get; set; } = string.Empty;

    public List<string> Sent { get; } = new();

    public void Send(string line) => Sent.Add(line);

    public bool Received(string fragment) => Sent.Any(line => line.Contains(fragment, StringComparison.OrdinalIgnoreCase));

    public int CountOf(string fragment) => Sent.Count(line => line.Contains(fragment, StringComparison.OrdinalIgnoreCase));
}
