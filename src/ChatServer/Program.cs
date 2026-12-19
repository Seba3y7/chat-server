using System.Net;
using System.Net.Sockets;
using ChatServer;

var port = 5050;
for (var i = 0; i < args.Length; i++)
{
    if (args[i] is "--port" or "-p" && i + 1 < args.Length && int.TryParse(args[i + 1], out var parsed))
    {
        port = parsed;
    }
}

using var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    stopping.Cancel();
};

var hub = new ChatHub();
var listener = new TcpListener(IPAddress.Any, port);

try
{
    listener.Start();
}
catch (SocketException error)
{
    Console.WriteLine($"Could not listen on port {port}: {error.Message}");
    return;
}

Console.WriteLine($"Chat server listening on port {port}. Press Ctrl+C to stop.");

while (!stopping.IsCancellationRequested)
{
    TcpClient tcp;
    try
    {
        tcp = await listener.AcceptTcpClientAsync(stopping.Token);
    }
    catch (OperationCanceledException)
    {
        break;
    }
    catch (SocketException)
    {
        break;
    }

    var session = new ClientSession(tcp);
    Console.WriteLine($"{DateTime.Now:HH:mm:ss} connected {session.Remote}");
    _ = Task.Run(async () =>
    {
        try
        {
            await session.RunAsync(hub, stopping.Token);
        }
        finally
        {
            session.Close();
            Console.WriteLine($"{DateTime.Now:HH:mm:ss} disconnected {session.Remote} ({session.Nick})");
        }
    });
}

listener.Stop();
Console.WriteLine("Server stopped.");
