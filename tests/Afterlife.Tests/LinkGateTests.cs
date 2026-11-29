using Afterlife.Infrastructure;

namespace Afterlife.Tests;

public sealed class LinkGateTests
{
    private const string First = "nxm://cyberpunk2077/mods/107/files/1";
    private const string Second = "nxm://cyberpunk2077/mods/107/files/2";
    private const string Third = "nxm://cyberpunk2077/collections/g14kxi/revisions/2";

    private static LinkGate OpenGate()
    {
        var gate = new LinkGate();
        Assert.Empty(gate.Opened());
        return gate;
    }

    [Fact]
    public void Link_before_the_library_is_open_waits_and_starts_when_it_opens()
    {
        var gate = new LinkGate();
        Assert.Equal(LinkDecision.Wait, gate.Accept(First));
        Assert.Equal(LinkDecision.Wait, gate.Accept(Second));
        Assert.Equal(2, gate.Waiting);

        Assert.Equal(new[] { First, Second }, gate.Opened());
        Assert.Equal(0, gate.Waiting);
        Assert.True(gate.IsOpen);
        Assert.Equal(LinkDecision.Start, gate.Accept(Third));
        Assert.Equal(0, gate.Waiting); // a link that starts is not kept
    }

    [Fact]
    public void Link_during_a_move_waits_and_starts_after_it()
    {
        var gate = OpenGate();
        gate.BeginMove();
        Assert.True(gate.IsMoving);
        Assert.Equal(LinkDecision.Wait, gate.Accept(First));
        Assert.Equal(LinkDecision.Wait, gate.Accept(Second));

        Assert.Equal(new[] { First, Second }, gate.EndMove(libraryOpen: true));
        Assert.False(gate.IsMoving);
        Assert.Equal(0, gate.Waiting);
        Assert.Equal(LinkDecision.Start, gate.Accept(Third));
    }

    [Fact]
    public void Failed_or_cancelled_move_starts_the_links_against_the_library_that_is_open_again()
    {
        var gate = OpenGate();
        gate.BeginMove();
        gate.Accept(First);

        // the gate does not care why the move ended, only whether a library is open afterwards
        Assert.Equal(new[] { First }, gate.EndMove(libraryOpen: true));
        Assert.True(gate.IsOpen);
    }

    [Fact]
    public void Failed_move_with_no_open_library_keeps_the_links()
    {
        var gate = OpenGate();
        gate.BeginMove();
        gate.Accept(First);
        gate.Accept(Second);

        Assert.Empty(gate.EndMove(libraryOpen: false));
        Assert.False(gate.IsOpen);
        Assert.Equal(2, gate.Waiting);
        Assert.Equal("2 Nexus links wait until a library is open.", gate.WaitingText);

        // a link that comes now waits too, and the window is told to say so
        Assert.Equal(LinkDecision.WaitNoLibrary, gate.Accept(Third));
        Assert.Equal(3, gate.Waiting);

        // a library opens later: everything starts, oldest first
        Assert.Equal(new[] { First, Second, Third }, gate.Opened());
        Assert.Equal(LinkDecision.Start, gate.Accept(First));
    }

    [Fact]
    public void Failed_open_at_start_runs_no_drain()
    {
        var gate = new LinkGate();
        gate.Accept(First); // the link AFTERLIFE was started with
        gate.OpenFailed();

        Assert.False(gate.IsOpen);
        Assert.Equal(1, gate.Waiting);
        Assert.Equal("1 Nexus link waits until a library is open.", gate.WaitingText);
        Assert.Equal(LinkDecision.WaitNoLibrary, gate.Accept(Second));
        Assert.Equal(2, gate.Waiting);

        Assert.Equal(new[] { First, Second }, gate.Opened());
    }

    [Fact]
    public void Move_of_a_library_that_never_got_through_its_first_scan_hands_the_links_to_the_opening()
    {
        var gate = new LinkGate();
        gate.Accept(First);
        gate.OpenFailed();

        gate.BeginMove();
        Assert.Equal(LinkDecision.Wait, gate.Accept(Second)); // during the move nothing is said
        Assert.Empty(gate.EndMove(libraryOpen: true)); // the window opens the library next, with the move's message
        Assert.Equal(2, gate.Waiting);

        Assert.Equal(new[] { First, Second }, gate.Opened());
    }

    [Fact]
    public void Failed_start_then_a_new_game_folder_starts_the_waiting_links_once()
    {
        var gate = new LinkGate();
        Assert.False(gate.OpensLater(libraryOpen: true)); // the start still runs: it opens the library itself
        gate.Accept(First);
        gate.OpenFailed(); // the game folder did not exist: the first scan failed
        Assert.True(gate.NoLibrary);

        // REFRESH or a new game folder that failed again: nothing opens, the links keep waiting
        Assert.False(gate.OpensLater(libraryOpen: false));
        Assert.Equal(LinkDecision.WaitNoLibrary, gate.Accept(Second));

        // the right game folder was set: this is the library's opening, the links start oldest first
        Assert.True(gate.OpensLater(libraryOpen: true));
        Assert.Equal(new[] { First, Second }, gate.Opened());
        Assert.Equal(0, gate.Waiting);
        Assert.False(gate.NoLibrary);

        // a second REFRESH starts nothing new: the library is already open
        Assert.False(gate.OpensLater(libraryOpen: true));
        Assert.Equal(LinkDecision.Start, gate.Accept(Third));
        Assert.Equal(0, gate.Waiting);
    }

    [Fact]
    public void Normal_start_never_opens_the_library_again()
    {
        var gate = OpenGate();
        Assert.False(gate.NoLibrary);
        Assert.False(gate.OpensLater(libraryOpen: true));
    }

    [Fact]
    public void Nothing_opens_later_while_a_move_runs()
    {
        var gate = new LinkGate();
        gate.Accept(First);
        gate.OpenFailed();
        gate.BeginMove();

        Assert.False(gate.NoLibrary);
        Assert.False(gate.OpensLater(libraryOpen: true)); // the move hands the links over when it ends

        // the move failed and left the library closed: a later path that opens it is the opening
        Assert.Empty(gate.EndMove(libraryOpen: false));
        Assert.True(gate.OpensLater(libraryOpen: true));
        Assert.Equal(new[] { First }, gate.Opened());
    }

    [Fact]
    public void Library_opened_while_a_move_runs_releases_nothing_until_the_move_ends()
    {
        var gate = new LinkGate();
        gate.Accept(First);
        gate.BeginMove();

        Assert.Empty(gate.Opened());
        Assert.Equal(LinkDecision.Wait, gate.Accept(Second));
        Assert.Equal(new[] { First, Second }, gate.EndMove(libraryOpen: true));
    }
}
