using System.Net.Sockets;
using System.Text;

namespace ChatServer;

/// <summary>
/// One connected user: reads lines from the socket, hands the commands to the
/// hub, and writes whatever the hub sends back. Writing goes through a lock
/// because two rooms can send to the same person at the same time.
/// </summary>
public sealed class ClientSession : IClient
{
    private const string HelpText =
        "/nick <name>  set your name\n" +
        "/join <room>  move to a room (a new one is created if it does not exist)\n" +
        "/rooms        list the rooms\n" +
        "/who          list the people in your room\n" +
        "/me <action>  say what you are doing, like /me waves\n" +
        "/quit         leave the chat";

    private readonly TcpClient _tcp;
    private readonly NetworkStream _stream;
    private readonly StreamWriter _writer;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public ClientSession(TcpClient tcp)
    {
        _tcp = tcp;
        _stream = tcp.GetStream();
        _writer = new StreamWriter(_stream, new UTF8Encoding(false)) { AutoFlush = true };
        Remote = tcp.Client.RemoteEndPoint?.ToString() ?? "unknown";
    }

    public string Nick { get; set; } = string.Empty;

    public string Remote { get; }

    public void Send(string line)
    {
        _writeLock.Wait();
        try
        {
            _writer.WriteLine(line);
        }
        catch (IOException)
        {
            // The other end went away. The read loop will notice and clean up.
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task RunAsync(ChatHub hub, CancellationToken token)
    {
        using var reader = new StreamReader(_stream, Encoding.UTF8, false, 1024, leaveOpen: true);
        Send(Protocol.Notice("Welcome to the chat server. Start with /nick <name>."));

        try
        {
            while (!token.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(token);
                if (line is null)
                {
                    break;
                }

                if (line.Length > Protocol.MaxLineLength)
                {
                    Send(Protocol.Error($"Please keep a line under {Protocol.MaxLineLength} characters."));
                    continue;
                }

                if (!Protocol.TryParseCommand(line, out var command))
                {
                    continue;
                }

                if (command.Verb is "quit" or "exit")
                {
                    Send(Protocol.Notice("Bye."));
                    break;
                }

                Handle(hub, command);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
        }
        finally
        {
            hub.Unregister(this);
        }
    }

    public void Close()
    {
        try
        {
            _tcp.Close();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void Handle(ChatHub hub, Command command)
    {
        switch (command.Verb)
        {
            case "nick":
                if (Nick.Length == 0)
                {
                    if (!hub.TryRegister(this, command.Argument, out var registerError))
                    {
                        Send(Protocol.Error(registerError));
                    }

                    break;
                }

                if (!hub.TryRename(this, command.Argument, out var renameError))
                {
                    Send(Protocol.Error(renameError));
                }

                break;

            case "join":
                if (!hub.TryJoin(this, command.Argument, out var joinError))
                {
                    Send(Protocol.Error(joinError));
                }

                break;

            case "rooms":
                foreach (var line in hub.RoomList())
                {
                    Send(line);
                }

                break;

            case "who":
                foreach (var line in hub.WhoList(this))
                {
                    Send(line);
                }

                break;

            case "me":
                if (command.Argument.Length == 0)
                {
                    Send(Protocol.Error("Say what you are doing, like /me waves."));
                    break;
                }

                hub.Emote(this, command.Argument);
                break;

            case "help":
                foreach (var line in HelpText.Split('\n'))
                {
                    Send(Protocol.Notice(line));
                }

                break;

            case "say":
                hub.Say(this, command.Argument);
                break;

            default:
                Send(Protocol.Error($"I do not know the command /{command.Verb}. Try /help."));
                break;
        }
    }
}
