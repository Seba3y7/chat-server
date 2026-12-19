namespace ChatServer.Tests;

public class ChatHubTests
{
    private static (ChatHub Hub, FakeClient Ammar, FakeClient Sara) TwoPeopleInTheLobby()
    {
        var hub = new ChatHub();
        var ammar = new FakeClient();
        var sara = new FakeClient();
        Assert.True(hub.TryRegister(ammar, "ammar", out _));
        Assert.True(hub.TryRegister(sara, "sara", out _));
        return (hub, ammar, sara);
    }

    [Fact]
    public void Registering_sends_a_welcome_and_puts_the_person_in_the_lobby()
    {
        var hub = new ChatHub();
        var client = new FakeClient();

        Assert.True(hub.TryRegister(client, "ammar", out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal("ammar", client.Nick);
        Assert.True(client.Received("Welcome ammar"));
        Assert.True(client.Received("#lobby"));
    }

    [Fact]
    public void Two_people_cannot_have_the_same_name()
    {
        var (hub, _, _) = TwoPeopleInTheLobby();
        var late = new FakeClient();

        Assert.False(hub.TryRegister(late, "AMMAR", out var error));
        Assert.Contains("already taken", error);
        Assert.Equal(string.Empty, late.Nick);
    }

    [Fact]
    public void A_message_goes_to_everyone_in_the_room_including_the_sender()
    {
        var (hub, ammar, sara) = TwoPeopleInTheLobby();

        hub.Say(ammar, "does this work?");

        Assert.True(ammar.Received("[lobby] ammar: does this work?"));
        Assert.True(sara.Received("[lobby] ammar: does this work?"));
    }

    [Fact]
    public void A_message_stays_inside_its_room()
    {
        var (hub, ammar, sara) = TwoPeopleInTheLobby();
        Assert.True(hub.TryJoin(sara, "music", out _));
        sara.Sent.Clear();

        hub.Say(ammar, "only the lobby should see this");

        Assert.False(sara.Received("only the lobby"));
    }

    [Fact]
    public void Joining_announces_the_move_in_both_rooms()
    {
        var (hub, ammar, sara) = TwoPeopleInTheLobby();
        ammar.Sent.Clear();
        sara.Sent.Clear();

        Assert.True(hub.TryJoin(sara, "Music", out _));

        Assert.True(sara.Received("You are in #music"));
        Assert.True(ammar.Received("sara left #lobby"));
    }

    [Fact]
    public void Joining_the_same_room_twice_is_refused()
    {
        var (hub, _, sara) = TwoPeopleInTheLobby();
        Assert.True(hub.TryJoin(sara, "music", out _));

        Assert.False(hub.TryJoin(sara, "MUSIC", out var error));
        Assert.Contains("already in #music", error);
    }

    [Fact]
    public void A_new_person_sees_what_was_said_before_they_arrived()
    {
        var (hub, ammar, _) = TwoPeopleInTheLobby();
        hub.Say(ammar, "the meeting is at six");

        var late = new FakeClient();
        Assert.True(hub.TryRegister(late, "latecomer", out _));

        Assert.True(late.Received("the meeting is at six"));
    }

    [Fact]
    public void The_history_only_keeps_the_last_twenty_lines()
    {
        var (hub, ammar, _) = TwoPeopleInTheLobby();
        for (var i = 1; i <= 25; i++)
        {
            hub.Say(ammar, $"line {i}");
        }

        var late = new FakeClient();
        Assert.True(hub.TryRegister(late, "latecomer", out _));

        Assert.False(late.Received("line 5"));
        Assert.True(late.Received("line 6"));
        Assert.True(late.Received("line 25"));
        Assert.Equal(20, late.Sent.Count(line => line.Contains("line ")));
    }

    [Fact]
    public void An_action_is_shown_with_a_star()
    {
        var (hub, ammar, sara) = TwoPeopleInTheLobby();

        hub.Emote(ammar, "waves at everyone");

        Assert.True(sara.Received("[lobby] * ammar waves at everyone"));
    }

    [Fact]
    public void Leaving_frees_the_name_for_someone_else()
    {
        var (hub, ammar, _) = TwoPeopleInTheLobby();

        hub.Unregister(ammar);

        var second = new FakeClient();
        Assert.True(hub.TryRegister(second, "ammar", out _));
    }

    [Fact]
    public void Leaving_is_announced_to_the_rest_of_the_room()
    {
        var (hub, ammar, sara) = TwoPeopleInTheLobby();
        sara.Sent.Clear();

        hub.Unregister(ammar);

        Assert.True(sara.Received("ammar left the chat"));
    }

    [Fact]
    public void The_room_list_shows_the_rooms_and_how_many_are_in_them()
    {
        var (hub, _, sara) = TwoPeopleInTheLobby();
        Assert.True(hub.TryJoin(sara, "music", out _));

        var rooms = hub.RoomList();

        Assert.Contains(rooms, line => line.Contains("#lobby (1 in the room)"));
        Assert.Contains(rooms, line => line.Contains("#music (1 in the room)"));
    }

    [Fact]
    public void The_who_list_shows_the_people_in_the_same_room()
    {
        var (hub, ammar, sara) = TwoPeopleInTheLobby();
        ammar.Sent.Clear();

        var who = hub.WhoList(ammar);

        Assert.Single(who);
        Assert.Contains("ammar", who[0]);
        Assert.Contains("sara", who[0]);
    }

    [Fact]
    public void A_name_can_be_changed_and_the_old_one_is_released()
    {
        var (hub, ammar, sara) = TwoPeopleInTheLobby();
        sara.Sent.Clear();

        Assert.True(hub.TryRename(ammar, "ammar2", out _));

        Assert.Equal("ammar2", ammar.Nick);
        Assert.True(sara.Received("ammar is now called ammar2"));

        var reused = new FakeClient();
        Assert.True(hub.TryRegister(reused, "ammar", out _));
    }

    [Fact]
    public void Talking_before_picking_a_name_is_refused()
    {
        var hub = new ChatHub();
        var client = new FakeClient();

        hub.Say(client, "hello");

        Assert.True(client.Received("Pick a name first"));
    }
}
