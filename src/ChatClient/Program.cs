using System.Net.Sockets;
using System.Text;

var host = args.Length > 0 ? args[0] : "127.0.0.1";
var port = args.Length > 1 && int.TryParse(args[1], out var parsedPort) ? parsedPort : 5050;

using var tcp = new TcpClient();
try
{
    await tcp.ConnectAsync(host, port);
}
catch (Exception error)
{
    Console.WriteLine($"Could not connect to {host}:{port}. Is the server running? ({error.Message})");
    return;
}

Console.WriteLine($"Connected to {host}:{port}. Type /help for the commands, /quit to leave.");

var stream = tcp.GetStream();
var reader = new StreamReader(stream, Encoding.UTF8);
var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };

// Reading and writing happen at the same time: one task waits for the server
// while the main loop waits for the keyboard.
var receiving = Task.Run(async () =>
{
    try
    {
        while (true)
        {
            var line = await reader.ReadLineAsync();
            if (line is null)
            {
                break;
            }

            Console.WriteLine(line);
        }
    }
    catch (IOException)
    {
    }

    Console.WriteLine("The connection closed.");
});

while (true)
{
    var text = Console.ReadLine();
    if (text is null)
    {
        break;
    }

    try
    {
        await writer.WriteLineAsync(text);
    }
    catch (IOException)
    {
        break;
    }

    if (text.Trim().Equals("/quit", StringComparison.OrdinalIgnoreCase))
    {
        break;
    }
}

await Task.WhenAny(receiving, Task.Delay(2000));
