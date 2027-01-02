namespace Afterlife.Infrastructure;

/// <summary>What the window does with a Nexus link that has just arrived.</summary>
public enum LinkDecision
{
    /// <summary>The library is open and nothing moves it: the link starts now.</summary>
    Start,

    /// <summary>The start, the first-run setup or a library move is still running: the link waits and says nothing.</summary>
    Wait,

    /// <summary>No library is open and nothing is opening one: the link waits and the window says so.</summary>
    WaitNoLibrary,
}

/// <summary>
/// Decides whether a Nexus link starts now or waits, and keeps the waiting ones in the order they came. A link waits
/// until the library is open and its first scan is done, and while the library is being moved (a download started
/// then would write into the folder being moved). Not thread safe: the window uses it on the UI thread only.
/// </summary>
public sealed class LinkGate
{
    private readonly Queue<string> _waiting = new();
    private bool _noLibrary;

    /// <summary>The library is open, its first scan is done and its message was shown.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>A library move runs (from before its checks until it ended one way or the other).</summary>
    public bool IsMoving { get; private set; }

    /// <summary>The start or a move ended without a usable library, and nothing is opening one now.</summary>
    public bool NoLibrary => _noLibrary && !IsMoving;

    /// <summary>How many links wait.</summary>
    public int Waiting => _waiting.Count;

    /// <summary>The line for the user while links wait and no library is open.</summary>
    public string WaitingText => _waiting.Count == 1
        ? I18n.Text("1 Nexus link waits until a library is open.")
        : I18n.Format($"{_waiting.Count} Nexus links wait until a library is open.");

    /// <summary>A link arrived: start it now, or keep it (it is in the queue when this returns anything but Start).</summary>
    public LinkDecision Accept(string link)
    {
        if (IsOpen && !IsMoving) return LinkDecision.Start;
        _waiting.Enqueue(link);
        return NoLibrary ? LinkDecision.WaitNoLibrary : LinkDecision.Wait;
    }

    /// <summary>
    /// A path that reads the library and the game again (REFRESH, a new game folder, a rescan) ended without an error;
    /// <paramref name="libraryOpen"/> tells whether a library is open now. True when that makes the library usable for
    /// the first time since the start or a move failed: the window then goes through its opening once and
    /// <see cref="Opened"/> hands over the waiting links. False for a library that is already open, while the start or
    /// a move still runs, and while no library is open.
    /// </summary>
    public bool OpensLater(bool libraryOpen) => libraryOpen && NoLibrary && !IsOpen;

    /// <summary>
    /// The library is open and scanned (normal start, first-run setup, a move that opened it). Returns the links to
    /// start now, oldest first; nothing while a move runs, <see cref="EndMove"/> hands them over then.
    /// </summary>
    public IReadOnlyList<string> Opened()
    {
        IsOpen = true;
        _noLibrary = false;
        return IsMoving ? [] : Drain();
    }

    /// <summary>Opening the library or its first scan failed: links keep waiting until a library opens later.</summary>
    public void OpenFailed()
    {
        IsOpen = false;
        _noLibrary = true;
    }

    /// <summary>A library move is about to begin: from now on every link waits.</summary>
    public void BeginMove() => IsMoving = true;

    /// <summary>
    /// The move ended (done, failed or cancelled). Returns the links to start now: all of them when a library is open
    /// again and was open before; none when <paramref name="libraryOpen"/> is false (they wait for a library) or when
    /// the library never got through its first scan (<see cref="Opened"/> hands them over once it does).
    /// </summary>
    public IReadOnlyList<string> EndMove(bool libraryOpen)
    {
        IsMoving = false;
        if (!libraryOpen)
        {
            OpenFailed();
            return [];
        }
        return IsOpen ? Drain() : [];
    }

    private IReadOnlyList<string> Drain()
    {
        var links = _waiting.ToArray();
        _waiting.Clear();
        return links;
    }
}
