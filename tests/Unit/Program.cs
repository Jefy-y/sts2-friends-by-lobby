using FriendsByLobby;
using FriendsByLobby.Tests;
using Steamworks;

int passed = 0;
CheckGrouping();
CheckSteam();
CheckLargeLists();
CheckCaptions();
Console.WriteLine($"{passed} checks passed.");

void Check(bool success, string message)
{
    if (!success) throw new InvalidOperationException(message);
    Console.WriteLine("PASS  " + message);
    passed++;
}

static ulong Room(uint number) => new CSteamID(new AccountID_t(number), 0x40000,
    EUniverse.k_EUniversePublic, EAccountType.k_EAccountTypeChat).m_SteamID;

static ulong Friend(uint number) => new CSteamID(new AccountID_t(number),
    EUniverse.k_EUniversePublic, EAccountType.k_EAccountTypeIndividual).m_SteamID;

// Sequential player IDs map each button back to its input lobby.
static Grouping Example(params ulong[] lobbies)
{
    var players = Enumerable.Range(1, lobbies.Length).Select(i => (ulong)i).ToArray();
    return Grouping.Build(players, player => lobbies[player - 1]);
}

void CheckGrouping()
{
    ulong a = Room(55), b = Room(35), c = Room(17);
    var groups = Example(a, b, 0, a, b, a);
    Check(groups.Lobbies.Length == 2 && groups.Unboxed.SequenceEqual([2]),
        "Two shared lobbies and one unmatched button");
    Check(groups.Lobbies is [[0, 3, 5], [1, 4]],
        "Friends retain their input order within each lobby");
    Check(Example() is { Lobbies: [], Unboxed: [] }, "Empty list");
    Check(Example(a) is { Lobbies: [[0]], Unboxed: [] }, "One visible friend gets a lobby box");
    Check(Example(0) is { Lobbies: [], Unboxed: [0] }, "One missing lobby ID leaves the button unboxed");
    Check(Example(0, 0, 0) is { Lobbies: [], Unboxed: [0, 1, 2] }, "Missing IDs never form a lobby");
    Check(Example(a, b, c).Lobbies is [[0], [1], [2]], "Three different lobbies get three boxes");
    var mixed = Example(0, c, b, 0, b, a, a);
    Check(mixed.Lobbies is [[1], [2, 4], [5, 6]] && mixed.Unboxed is [0, 3],
        "Single-friend and shared lobbies follow first-seen order");
    Check(mixed.DisplayOrder.SequenceEqual([1, 2, 4, 5, 6, 0, 3]),
        "Unboxed buttons keep their original order after the lobbies");
    Check(Example(a, a).Lobbies is [[0, 1]] && Example(a, b).Lobbies is [[0], [1]],
        "Friends who split up get separate boxes");
    Check(Example(a, a, b, b).Lobbies is [[0, 1], [2, 3]], "Two matching pairs form separate groups");

    int reads = 0;
    var duplicates = Grouping.Build([1, 1, 0, 2, 3], _ =>
    {
        reads++;
        return a;
    });
    Check(reads == 3 && duplicates is { Lobbies: [[0, 3, 4]], Unboxed: [1, 2] },
        "Duplicates and zero IDs cannot inflate the friend count");
    Check(Grouping.Build([1, 1], _ => a) is { Lobbies: [[0]], Unboxed: [1] },
        "Only the first button for a duplicated friend appears in the lobby box");
    const ulong highId = 1UL + (1UL << 32);
    Check(Example(1, highId, 1, highId).Lobbies is [[0, 2], [1, 3]], "Grouping compares all 64 bits of a lobby ID");
}

void CheckSteam()
{
    var steam = new MockSteam();
    var lobbies = new SteamLobbies(steam);
    Check(!lobbies.Available && steam.LoginChecks == 0, "Login checks wait for Steam initialization");
    steam.Initialized = true;
    steam.DisconnectToken = new CancellationToken(true);
    Check(!lobbies.Available && steam.LoginChecks == 0, "Login checks stop while Steam is disconnecting");
    steam.DisconnectToken = default;
    steam.Connected = false;
    Check(!lobbies.Available, "Logged-out Steam is unavailable");
    steam.Connected = true;
    Check(lobbies.Available, "Logged-in Steam is available");

    const ulong game = 2868840;
    ulong a = Room(55), b = Room(35);
    steam.Data[Friend(1)] = (game, a);
    steam.Data[Friend(2)] = (game, b);
    steam.Data[Friend(3)] = (game, a);
    steam.Data[Friend(4)] = (game, 0);
    steam.Data[Friend(5)] = (game, Friend(10));
    steam.Data[Friend(6)] = (646570, b);
    steam.Data[Friend(7)] = (game, 1);
    steam.Data[Friend(8)] = (game, b);
    steam.Data[Friend(100)] = (game, a);

    Check(lobbies.Read(0) == 0 && lobbies.Read(a) == 0 && steam.Reads.Count == 0,
        "Invalid and non-player IDs skipped");
    Check(lobbies.Read(Friend(1)) == a, "Direct lobby ID accepted");
    Check(lobbies.Read(Friend(4)) == 0 && lobbies.Read(Friend(7)) == 0,
        "Absent or malformed lobby rejected");
    Check(lobbies.Read(Friend(5)) == 0, "Player ID rejected as lobby");
    Check(lobbies.Read(Friend(6)) == 0, "Different game ignored");
    Check(lobbies.Read(Friend(9)) == 0, "A friend with no reported game activity has no lobby ID");

    steam.Reads.Clear();
    var visible = Enumerable.Range(1, 9).Select(i => Friend((uint)i)).ToArray();
    var grouped = Grouping.Build(visible, lobbies.Read);
    Check(grouped is { Lobbies: [[0, 2], [1, 7]], Unboxed: [3, 4, 5, 6, 8] },
        "Only visible friends with valid lobbies get boxes");
    Check(steam.Reads.SequenceEqual(visible) && !steam.Reads.Contains(Friend(100)),
        "Exactly one lookup per listed account and no hidden entries");
    steam.Data[Friend(3)] = (game, b);
    Check(Grouping.Build(visible, lobbies.Read).Lobbies is [[0], [1, 2, 7]],
        "A lobby keeps its box when only one friend remains after refresh");
}

void CheckLargeLists()
{
    var random = new Random(2026);
    for (int count = 0; count < 300; count++)
    {
        var ids = Enumerable.Range(0, count).Select(_ => (ulong)random.Next(0, 80)).ToArray();
        var actual = Example(ids);
        var expected = ids.Select((id, index) => (id, index))
            .Where(row => row.id != 0)
            .GroupBy(row => row.id)
            .Select(room => room.Select(row => row.index).ToArray())
            .ToArray();
        if (actual.Lobbies.Length != expected.Length
            || !actual.Lobbies.Zip(expected).All(pair => pair.First.SequenceEqual(pair.Second))
            || !actual.DisplayOrder.Order().SequenceEqual(Enumerable.Range(0, count)))
            throw new InvalidOperationException($"Unexpected partition for length {count}.");
    }
    Check(true, "300 varied lists preserve every button exactly once");

    int reads = 0;
    var players = Enumerable.Range(1, 5000).Select(i => (ulong)i).ToArray();
    var large = Grouping.Build(players, player =>
    {
        reads++;
        return Room((uint)(player - 1) / 4 + 1);
    });
    Check(large.Lobbies.Length == 1250 && large.Lobbies.All(room => room.Length == 4) && reads == 5000,
        "5,000 simulated entries need only 5,000 lookups");
}

void CheckCaptions()
{
    foreach (var (language, expected) in CaptionCases.ByLanguage)
    {
        string lobby = $"{expected.Lobby} 7";
        Check(LobbyText.Captions(language, 7, 1) == (lobby, expected.One) &&
              LobbyText.Captions(language, 7, 2) == (lobby, expected.Two),
            $"Lobby number and friend counts for {language}");
    }
    foreach (string? language in new[] { null, "unknown" })
        Check(LobbyText.Captions(language, 7, 1) == ("Lobby 7", "1 friend") &&
              LobbyText.Captions(language, 7, 2) == ("Lobby 7", "2 friends"),
            $"English fallback for {language ?? "uninitialized localization"}");
    foreach (var (count, expected) in new[] { (4, "4 друга"), (5, "5 друзей"), (11, "11 друзей"),
        (12, "12 друзей"), (14, "14 друзей"), (21, "21 друг"), (22, "22 друга"), (111, "111 друзей") })
        Check(LobbyText.Captions("rus", 1, count).Friends == expected, $"Russian plural for {count}");
}
