# chat-server

A small chat server in C#: several people connect at the same time, pick a name, talk in rooms, and see the last twenty lines of a room when they join it. There is a console client in the same solution so you can try it with two terminals.

I wrote it to see how a server handles many connections at once without a web framework: plain TCP sockets, one task per connection, and a line-based protocol.

## How to run it

You need the .NET SDK (built with .NET 10).

Start the server:

```
dotnet run --project src/ChatServer
```

It listens on port 5050. `dotnet run --project src/ChatServer -- --port 6000` uses another port.

Then start the client, in a second terminal:

```
dotnet run --project src/ChatClient
```

`dotnet run --project src/ChatClient -- 192.168.1.20 6000` connects to another machine on the network. Run the client a third time and you have two people in the same room.

## The commands

| Command | What it does |
| --- | --- |
| `/nick <name>` | Pick a name. 2 to 16 characters, letters, digits, `_` and `-` |
| `/join <room>` | Move to a room. A room that does not exist yet is created |
| `/rooms` | List the rooms and how many people are in each |
| `/who` | List the people in your room |
| `/me <action>` | Say what you are doing, like `/me waves` |
| `/help` | The same list, inside the client |
| `/quit` | Leave |

Anything that does not start with `/` is a message for the room you are in.

A short session, with two people in two terminals:

```
* Welcome to the chat server. Start with /nick <name>.
/nick ammar
* Welcome ammar. You are in #lobby.
* Type /help to see the commands, /rooms to see the other rooms.
hello
[lobby] ammar: hello
* sara joined #lobby
[lobby] sara: hi
/join music
* You are in #music.
```

Lines from the server start with `[room]` for a message, `*` for a notice and `!` for an error, so the client does not have to guess what it is printing.

## What each file does

- `src/ChatServer/Program.cs`: opens the port, accepts connections, starts one task per connection.
- `src/ChatServer/ClientSession.cs`: one connected person. Reads lines, turns them into commands, writes the replies. Implements `IClient`.
- `src/ChatServer/ChatHub.cs`: the state of the server. Who is connected, which name belongs to whom, which room each person is in, and the rooms themselves.
- `src/ChatServer/Room.cs`: one room: its members and its last twenty lines.
- `src/ChatServer/Protocol.cs`: parsing a line, checking names and room names, and the shape of the lines the server sends.
- `src/ChatServer/IClient.cs`: the small interface the hub needs. The socket class implements it, and so does the fake client in the tests.
- `src/ChatClient/Program.cs`: the console client. One task reads from the server while the main loop reads the keyboard.

## Tests

```
dotnet test
```

33 tests, no sockets involved: the hub talks to `IClient`, so the tests use a fake one that keeps every line it was sent. They cover the protocol parsing and the name and room checks, and the server rules: two people cannot share a name, a message only reaches its own room, joining announces the move in both rooms, a new person sees the history, the history keeps only the last twenty lines, and leaving frees the name.

## Some notes

- Everything is in memory. Restart the server and the rooms and the history are gone.
- There are no accounts and no passwords. A name is taken for as long as the connection is open, and nothing proves it is yours.
- The traffic is plain text on the socket. That is fine on your own machine or a home network, and not fine over the internet without wrapping the stream in TLS.
- The hub takes one lock for every change, then sends the messages after the lock is released. Holding the lock while writing to a socket would let one slow client stop everybody.
- Reading and writing on the same connection happen on different tasks, so the writes on a connection go through their own lock to keep the lines from mixing.
- The history is a fixed queue of 20 lines per room, not a log on disk.

## What I learned

- `async`/`await` on sockets is not hard; the hard part is deciding what has to be protected when two connections touch the same room at the same time.
- Sending inside the lock was my first version, and one slow client was enough to hold up the room. Taking a copy of the recipients and sending after the lock fixed it.
- Keeping the socket code behind a small interface (`IClient`) meant the room rules could be tested without opening a port, and the tests run in a few milliseconds.
- A line protocol is easy to debug by hand: you can connect with anything that can open a socket and type the commands yourself.
